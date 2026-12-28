// A tab observes the window-owned scan; it never starts or cancels one.
export class MapSession {
  constructor({request = (...args) => fetch(...args), changed = () => {}, hidden = () => document.hidden,
    schedule = (...args) => setTimeout(...args), unschedule = id => clearTimeout(id), timeout = 5000} = {}) {
    Object.assign(this, {request, changed, hidden, schedule, unschedule, timeout});
    this.state = 'connecting'; this.failures = 0; this.timer = null;
    this.pending = null; this.controller = null; this.disposed = false; this.operationId = null;
  }
  publish(state) { if (state !== this.state) { this.state = state; this.changed(state); } }
  later(delay) {
    this.unschedule(this.timer);
    if (!this.disposed) this.timer = this.schedule(() => this.check().catch(() => {}), delay);
  }
  check() {
    if (this.disposed) return Promise.reject(new Error('Map session closed.'));
    if (this.pending) return this.pending;
    if (this.state === 'expired') return Promise.reject(new Error('This map link is no longer valid. Open a new link from ScrapLab.'));
    this.unschedule(this.timer);
    const controller = new AbortController(); this.controller = controller;
    const timer = this.schedule(() => controller.abort(), this.timeout);
    this.pending = Promise.resolve().then(async () => {
      try {
        const response = await this.request('api/status', {cache:'no-store', signal:controller.signal});
        if (this.disposed) throw new Error('Map session closed.');
        if ([403,404,410].includes(response.status)) {
          this.publish('expired'); throw new Error('This map link is no longer valid. Open a new link from ScrapLab.');
        }
        if (!response.ok) throw new Error('ScrapLab is temporarily unavailable.');
        const status = await response.json(); controller.signal.throwIfAborted();
        const id = status.operationId ?? status.OperationId;
        if (!id || (status.success ?? status.Success) === false) throw new Error(status.error ?? status.Error ?? 'The map session is unavailable.');
        if (this.operationId && id !== this.operationId) { this.publish('expired'); throw new Error('The map session changed. Open a new link from ScrapLab.'); }
        if (this.disposed) throw new Error('Map session closed.');
        this.operationId = id; this.status = status; this.failures = 0; this.publish('connected');
        this.later(this.hidden() ? 30000 : (status.terminal ?? status.Terminal) ? 10000 : 1000);
        return status;
      } catch (error) {
        if (!this.disposed && this.state !== 'expired') {
          this.failures++;
          this.publish(this.failures >= 5 ? 'unavailable' : 'reconnecting');
          if (this.failures < 5) this.later(Math.min(15000, 1000 * 2 ** (this.failures - 1)));
        }
        throw error;
      } finally { this.unschedule(timer); this.pending = null; this.controller = null; }
    });
    return this.pending;
  }
  retry() { if (this.state === 'expired' || this.disposed) return Promise.resolve(null); this.failures = 0; return this.check(); }
  dispose() { this.disposed = true; this.unschedule(this.timer); this.controller?.abort(); }
}

export function sessionNotice(state, loaded = true) {
  if (state === 'expired') return {title:'MAP LINK ENDED', text:'Open this save’s map in ScrapLab and use its new browser link. This tab keeps any map already loaded.'};
  if (state === 'unavailable') return {title:'SCRAPLAB IS UNAVAILABLE', text:'Keep the desktop map window open, then try reconnecting. If you closed it, open a new browser link from ScrapLab.'};
  return {title:'RECONNECTING TO SCRAPLAB', text:loaded ? 'Your loaded map is still available. New detail and search need the desktop map window to remain open.' : 'Loading will resume when ScrapLab is available. Keep the desktop map window open.'};
}
