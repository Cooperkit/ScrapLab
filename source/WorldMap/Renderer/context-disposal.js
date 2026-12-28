// Each r185 GL resource factory registers a shared dispose callback on
// many scene objects. Those objects outlive the context, but the handles
// and caches inside each callback belong to just one context generation.
// Drop the old closure on loss. A later dispose event can then remove the
// stale listener without deleting a handle from a different GL generation.
function mapContextDisposal(gl, action) {
  if (!gl.canvas?.addEventListener) return action;
  gl.canvas.addEventListener('webglcontextlost', () => { action = null; }, { once: true });
  return function mapDispose(event) {
    if (action) return action(event);
    event.target.removeEventListener('dispose', mapDispose);
  };
}
