import {installPlacementCull} from './placement-rays.js';
import {cameraWorldPerPixel} from './camera.js';
import {UnitModelSystem} from './unit-models.js';
export const UNIT_HIDE_ZOOM = 2.3;
export const UNIT_SHOW_ZOOM = 2.5;
export const UNIT_ICON_FADE_START = 5.6;
export const UNIT_ICON_FULL_ZOOM = 6;
export const UNIT_APPEARANCE_MS = 200;

const number = (value, fallback = 0) => Number.isFinite(+value) ? +value : fallback;
const clamp = (value, minimum, maximum) => Math.max(minimum, Math.min(maximum, value));
const smoothstep = (minimum, maximum, value) => {
  const t = clamp((number(value) - minimum) / Math.max(.0001, maximum - minimum), 0, 1);
  return t * t * (3 - 2 * t);
};
const safeText = value => String(value == null ? '' : value);

export function unitData(entity) {
  return entity?.unit || {};
}

export function unitColor(entity) {
  const value = safeText(unitData(entity).color).trim();
  return /^#[0-9a-f]{6}$/i.test(value) ? parseInt(value.slice(1), 16) : 0x9aa6ac;
}

export function unitIconMix(zoom) {
  return smoothstep(UNIT_ICON_FADE_START, UNIT_ICON_FULL_ZOOM, zoom);
}

export function unitBlipPixelSize(zoom) {
  return 4 + smoothstep(UNIT_SHOW_ZOOM, UNIT_ICON_FADE_START, zoom) * 3;
}

export function unitPixelSize(zoom, markerScale = 1) {
  const progress = clamp(Math.log2(Math.max(UNIT_ICON_FULL_ZOOM, number(zoom, 1)) /
    UNIT_ICON_FULL_ZOOM) / 4, 0, 1), base = 18 + progress * 14;
  return clamp(base * clamp(number(markerScale, 1), .7, 1.35), 14, 32);
}

export function unitThreatLabel(rank) {
  const value = clamp(Math.round(number(rank)), 0, 4);
  return ['NON-COMBATANT', 'LOW', 'GUARDED', 'DANGEROUS', 'EXTREME'][value];
}

function unitVisualSource(entity) {
  return safeText(entity?.iconRef).trim() ||
    `fallback:${safeText(unitData(entity).catalogKey || entity?.uuid || 'unknown')}`;
}

export function unitVisualKey(entity) {
  return `${unitVisualSource(entity)}|${unitColor(entity).toString(16).padStart(6, '0')}`;
}

export function unitTooltip(entity) {
  const data = unitData(entity), position = entity?.position || {},
    seedName = safeText(data.seedName).trim();
  return {
    title: safeText(entity?.name).trim() || 'Unknown Saved Unit',
    iconRef: safeText(entity?.iconRef).trim(),
    disposition: safeText(data.disposition).trim() || 'UNKNOWN',
    threat: unitThreatLabel(data.threatRank),
    threatRank: clamp(Math.round(number(data.threatRank)), 0, 4),
    exact: data.exactPosition !== false,
    cellX: Number.isFinite(+entity?.cellX) ? +entity.cellX : Math.floor(number(position.x) / 64),
    cellY: Number.isFinite(+entity?.cellY) ? +entity.cellY : Math.floor(number(position.y) / 64),
    uuid: safeText(entity?.uuid).trim() || 'UNKNOWN',
    catalogKey: safeText(data.catalogKey).trim() || 'unit_unknown',
    seedType: safeText(data.seedType).trim(),
    seedName,
    seedTypeResolved: data.seedTypeResolved !== false,
    carries: seedName ? `Carries: ${seedName}` : ''
  };
}

function dispositionGlyph(entity) {
  const disposition = safeText(unitData(entity).disposition).toUpperCase();
  if (disposition === 'FRIENDLY') return 'F';
  if (disposition === 'PASSIVE') return 'P';
  if (disposition === 'NEUTRAL') return 'N';
  if (disposition === 'HOSTILE') return '!';
  return '?';
}

function roundedRectPath(context, x, y, width, height, radius) {
  const right = x + width, bottom = y + height, corner = Math.min(radius, width / 2, height / 2);
  context.beginPath();
  context.moveTo(x + corner, y);
  context.lineTo(right - corner, y);
  context.quadraticCurveTo(right, y, right, y + corner);
  context.lineTo(right, bottom - corner);
  context.quadraticCurveTo(right, bottom, right - corner, bottom);
  context.lineTo(x + corner, bottom);
  context.quadraticCurveTo(x, bottom, x, bottom - corner);
  context.lineTo(x, y + corner);
  context.quadraticCurveTo(x, y, x + corner, y);
  context.closePath();
}

function paintPlate(canvas, entity, image = null) {
  const context = canvas.getContext('2d', { willReadFrequently: true }), size = canvas.width,
    color = `#${unitColor(entity).toString(16).padStart(6, '0')}`;
  context.clearRect(0, 0, size, size);
  const glow = context.createRadialGradient(size / 2, size / 2, size * .28,
    size / 2, size / 2, size * .5);
  glow.addColorStop(0, `${color}44`);
  glow.addColorStop(.72, `${color}18`);
  glow.addColorStop(1, `${color}00`);
  context.fillStyle = glow;
  context.fillRect(0, 0, size, size);
  context.beginPath();
  context.arc(size / 2, size / 2, size * .395, 0, Math.PI * 2);
  context.fillStyle = 'rgba(9,14,17,.92)';
  context.fill();
  context.lineWidth = size * .035;
  context.strokeStyle = color;
  context.stroke();
  context.beginPath();
  context.arc(size / 2, size / 2, size * .32, 0, Math.PI * 2);
  context.strokeStyle = 'rgba(255,255,255,.13)';
  context.lineWidth = size * .012;
  context.stroke();
  if (!image) {
    context.fillStyle = color;
    context.font = `900 ${Math.round(size * .36)}px "Arial Narrow",Arial,sans-serif`;
    context.textAlign = 'center';
    context.textBaseline = 'middle';
    context.fillText(dispositionGlyph(entity), size / 2, size * .51);
    return;
  }
  const inset = Math.round(size * .17), drawSize = size - inset * 2;
  context.save();
  context.beginPath();
  context.arc(size / 2, size / 2, size * .365, 0, Math.PI * 2);
  context.clip();
  roundedRectPath(context, inset, inset, drawSize, drawSize, drawSize * .26);
  context.clip();
  context.imageSmoothingEnabled = true;
  context.imageSmoothingQuality = 'high';
  context.drawImage(image, inset, inset, drawSize, drawSize);
  context.restore();
}

function makeBlipTexture(THREE) {
  const canvas = document.createElement('canvas'), context = canvas.getContext('2d');
  canvas.width = canvas.height = 64;
  const gradient = context.createRadialGradient(32, 32, 4, 32, 32, 31);
  gradient.addColorStop(0, 'rgba(255,255,255,1)');
  gradient.addColorStop(.42, 'rgba(255,255,255,1)');
  gradient.addColorStop(.58, 'rgba(255,255,255,.55)');
  gradient.addColorStop(1, 'rgba(255,255,255,0)');
  context.fillStyle = gradient;
  context.fillRect(0, 0, 64, 64);
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.needsUpdate = true;
  return texture;
}

export class UnitSystem {
  constructor(THREE, parent, terrain, notify = () => {}) {
    this.THREE = THREE;
    this.terrain = terrain;
    this.notify = notify;
    this.parent = parent;
    this.root = new THREE.Group();
    this.root.name = 'saved-unit-zoom-aware-layer';
    this.blipRoot = new THREE.Group();
    this.blipRoot.name = 'saved-unit-regional-blips';
    this.iconRoot = new THREE.Group();
    this.iconRoot.name = 'saved-unit-close-icons';
    this.pickRoot = new THREE.Group();
    this.pickRoot.name = 'saved-unit-hit-areas';
    this.root.add(this.blipRoot, this.iconRoot, this.pickRoot);
    parent.add(this.root);
    this.textureCache = new Map();
    this.iconBatches = new Map();
    this.visualKeys = new Map();
    this.blipBatches = new Map();
    this.instances = new Map();
    this.hoveredId = '';
    this.selectedId = '';
    this.visibleCount = 0;
    this.lastUnitCount = 0;
    this.blipCount = 0;
    this.iconInstanceCount = 0;
    this.iconMix = 0;
    this.iconScale = 1;
    this.fallbackCount = 0;
    this.iconCount = 0;
    this.lastZoom = 1;
    this.active = false;
    this.layerRequested = true;
    this.visibilityAlpha = 0;
    this.transitionFrom = 0;
    this.transitionTarget = 0;
    this.transitionStarted = 0;
    this.reducedMotion = false;
    this.seedbotsDecoded = 0;
    this.seedbotsDefaulted = 0;
    this.seedbotsUnresolved = 0;
    this.dummy = new THREE.Object3D();
    this.geometry = new THREE.PlaneGeometry(1, 1);
    this.blipTexture = makeBlipTexture(THREE);
    this.pickBatch = null;
    this.models = new UnitModelSystem(THREE,this.root,()=>this.notify('Nearby unit detail ready.'));
  }

  anchorFor(entity, model=this.models?.marker(entity), out={}) {
    const x = number(entity?.position?.x), y = number(entity?.position?.y),
      saved = number(entity?.position?.z);
    if(this.camera?.isPerspectiveCamera){
      out.x=x;out.y=model?.height??saved;out.z=-y;
    }else{
      const surface=number(this.terrain?.heightAt?.(x,y),saved);
      out.x=x+(model?.mapX||0);out.y=Math.max(saved,surface)+10;out.z=-y+(model?.mapZ||0);
    }
    return out;
  }

  // Icon references can be large embedded images. Hash the immutable source
  // separately so a pan never flattens another source + color string for
  // every unit. One entry per icon batch, shared by all matching entities.
  visualKey(entity) {
    const source = unitVisualSource(entity), color = unitColor(entity);
    const images = this.visualKeys ??= new Map();
    let colors = images.get(source);
    if (!colors) images.set(source, colors = new Map());
    let key = colors.get(color);
    if (key === undefined) {
      key = `${source}|${color.toString(16).padStart(6, '0')}`;
      colors.set(color, key);
    }
    return key;
  }

  textureFor(entity) {
    const key = this.visualKey(entity);
    if (this.textureCache.has(key)) return this.textureCache.get(key);
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 128;
    paintPlate(canvas, entity);
    const texture = new this.THREE.CanvasTexture(canvas);
    texture.colorSpace = this.THREE.SRGBColorSpace;
    texture.needsUpdate = true;
    const record = { texture, canvas, loaded: false, failed: false };
    this.textureCache.set(key, record);
    if (entity.iconRef) {
      const image = new Image();
      image.decoding = 'async';
      image.onload = () => {
        paintPlate(canvas, entity, image);
        texture.needsUpdate = true;
        record.loaded = true;
        this.notify('Saved-unit game icons ready.');
      };
      image.onerror = () => {
        record.failed = true;
        this.notify('A saved unit is using its safe tactical fallback.');
      };
      image.src = entity.iconRef;
    }
    return record;
  }

  ensureBatch(kind, entity, capacity) {
    const key = kind === 'icon' ? this.visualKey(entity) :
      unitColor(entity).toString(16).padStart(6, '0'),
      batches = kind === 'icon' ? this.iconBatches : this.blipBatches,
      root = kind === 'icon' ? this.iconRoot : this.blipRoot,
      existing = batches.get(key);
    if (existing && existing.capacity >= capacity) return existing;
    if (existing) {
      root.remove(existing.mesh);
      existing.mesh.dispose();
      existing.material.dispose();
    }
    let allocated = 8;
    while (allocated < capacity) allocated *= 2;
    const texture = kind === 'icon' ? this.textureFor(entity) : { texture: this.blipTexture },
      material = new this.THREE.MeshBasicMaterial({
        map: texture.texture,
        color: kind === 'icon' ? 0xffffff : unitColor(entity),
        transparent: true,
        opacity: 0,
        alphaTest: kind === 'icon' ? .015 : 0,
        depthTest: false,
        depthWrite: false,
        toneMapped: false
      }), mesh = new this.THREE.InstancedMesh(this.geometry, material, allocated);
    mesh.instanceMatrix.setUsage(this.THREE.DynamicDrawUsage);
    installPlacementCull(mesh,true);
    mesh.frustumCulled = false;
    mesh.renderOrder = (kind === 'icon' ? 9000 : 8950) +
      clamp(Math.round(number(unitData(entity).threatRank)), 0, 4) * 10;
    mesh.userData = { unitBatch: true, unitEntities: [] };
    root.add(mesh);
    const batch = { key, kind, mesh, material, texture, capacity: allocated, count: 0 };
    batches.set(key, batch);
    return batch;
  }

  ensurePickBatch(capacity) {
    if (this.pickBatch && this.pickBatch.capacity >= capacity) return this.pickBatch;
    if (this.pickBatch) {
      this.pickRoot.remove(this.pickBatch.mesh);
      this.pickBatch.mesh.dispose();
      this.pickBatch.material.dispose();
    }
    let allocated = 8;
    while (allocated < capacity) allocated *= 2;
    const material = new this.THREE.MeshBasicMaterial({
      transparent: true, opacity: 0, depthTest: false, depthWrite: false,
      colorWrite: false, toneMapped: false
    }), mesh = new this.THREE.InstancedMesh(this.geometry, material, allocated);
    mesh.instanceMatrix.setUsage(this.THREE.DynamicDrawUsage);
    installPlacementCull(mesh,true);
    mesh.frustumCulled = false;
    mesh.renderOrder = 9200;
    mesh.userData = { unitHitArea: true, unitEntities: [] };
    this.pickRoot.add(mesh);
    this.pickBatch = { mesh, material, capacity: allocated, count: 0, kind: 'pick' };
    return this.pickBatch;
  }

  // An entity can have an icon, a blip and a separate pick surface. Keep
  // this small list only while it is in view. Refreshing hover never grows it.
  instanceRecord(batch, index, entity, worldPerPixel, kind) {
    let rows = this.instances.get(entity.stableId);
    if (!rows) {
      rows = [];
      rows.used = 0;
      this.instances.set(entity.stableId, rows);
    }
    const r = rows[rows.used++] ??= {};
    r.batch=batch; r.index=index; r.entity=entity; r.worldPerPixel=worldPerPixel; r.kind=kind;
    return rows;
  }

  // Icon, blip and hit plane share a basis in one synchronous update.
  // Compute it with Three to keep the exact projection, including near-zero
  // rotation components. Hover and selection can change between updates.
  markerBasis() {
    const dummy = this.dummy;
    if(this.camera?.isPerspectiveCamera)dummy.quaternion.copy(this.camera.quaternion);
    else dummy.rotation.set(-Math.PI / 2, 0, 0);
    dummy.scale.setScalar(1);
    dummy.updateMatrix();
    const basis = this.markerAxes ??= new Float64Array(12);
    for(let i=0;i<12;i++)basis[i]=dummy.matrix.elements[i];
    return basis;
  }

  setInstance(batch, index, entity, worldPerPixel, kind, existing = false, basis = null) {
    const rows = !existing && this.instanceRecord(batch, index, entity, worldPerPixel, kind);
    const same = basis && rows?.used > 1 && rows.anchorEntity === entity;
    const model = same ? rows.model : this.models?.marker(entity) ?? null;
    const anchor = same ? rows.anchor : this.anchorFor(entity, model,
      basis && rows ? rows.anchor ??= {} : this.markerAnchor ??= {});
    if (basis && rows && !same) {
      rows.model=model; rows.anchorEntity=entity;
    }
    const data = unitData(entity), selected =
      entity.stableId === this.selectedId, hovered = entity.stableId === this.hoveredId,
      factor = selected ? 1.22 : hovered ? 1.12 : 1,
      basePixels = kind === 'blip' ? unitBlipPixelSize(this.lastZoom) :
        this.iconMix > .5 || kind === 'icon' ? unitPixelSize(this.lastZoom, data.markerScale) :
          unitBlipPixelSize(this.lastZoom),
      scaledPixels = basePixels * this.iconScale * (model?.scale||1),
      pixels = kind === 'pick' ? Math.max(12, scaledPixels) : scaledPixels,
      size = Math.max(.02, cameraWorldPerPixel(this.camera,anchor,this.viewportHeight,number(worldPerPixel,1)) * pixels * (kind === 'pick' ? 1 : factor));
    // Overhead, a badge above the model in world Y would cover its silhouette.
    // Put the badge just north of its bounds, with the hit area at the same place.
    const mapBadgeGap=this.camera?.isOrthographicCamera&&model?number(worldPerPixel,1)*(scaledPixels*factor*.5+4):0;
    const axes=basis||this.markerBasis(),m=this.dummy.matrix.elements;
    for(let i=0;i<12;i+=4){
      m[i]=axes[i]*size;m[i+1]=axes[i+1]*size;m[i+2]=axes[i+2]*size;
    }
    m[12]=anchor.x;
    m[13]=anchor.y + (this.camera?.isPerspectiveCamera ? 0 : selected ? 4 : hovered ? 2 : 0);
    m[14]=anchor.z-mapBadgeGap;
    batch.mesh.setMatrixAt(index, this.dummy.matrix);
    batch.mesh.userData.unitEntities[index] = entity;
  }

  setTransitionTarget(target, now, reducedMotion) {
    if (target === this.transitionTarget) return;
    this.transitionFrom = this.visibilityAlpha;
    this.transitionTarget = target;
    this.transitionStarted = now;
    if (reducedMotion) this.visibilityAlpha = target;
  }

  applyOpacity() {
    const iconOpacity = this.visibilityAlpha * this.iconMix,
      blipOpacity = this.visibilityAlpha * (1 - this.iconMix);
    for (const batch of this.iconBatches.values()) batch.material.opacity = iconOpacity;
    for (const batch of this.blipBatches.values()) batch.material.opacity = blipOpacity;
    this.iconRoot.visible = iconOpacity > .01;
    this.blipRoot.visible = blipOpacity > .01;
    this.pickRoot.visible = this.active && this.visibilityAlpha > .35;
    this.root.visible = this.layerRequested &&
      (this.transitionTarget > 0 || this.visibilityAlpha > .001 || this.models.presented.size>0);
  }

  animate(now = performance.now(), reducedMotion = this.reducedMotion) {
    this.models?.animate(now,reducedMotion);
    const previous = this.visibilityAlpha;
    if (reducedMotion) this.visibilityAlpha = this.transitionTarget;
    else if (Math.abs(this.visibilityAlpha - this.transitionTarget) > .001) {
      const elapsed = Math.max(0, number(now) - this.transitionStarted),
        progress = clamp(elapsed / UNIT_APPEARANCE_MS, 0, 1),
        eased = progress * progress * (3 - 2 * progress);
      this.visibilityAlpha = this.transitionFrom +
        (this.transitionTarget - this.transitionFrom) * eased;
      if (progress >= 1) this.visibilityAlpha = this.transitionTarget;
    }
    this.applyOpacity();
    return Math.abs(previous - this.visibilityAlpha) > .0001;
  }

  update(units, options = {}) {
    this.models.connect(options.assets);
    this.models.update(units,{...options,selectedId:this.selectedId});
    this.camera=options.camera;this.viewportHeight=options.viewportHeight;
    this.layerRequested = options.visible !== false;
    this.reducedMotion = !!options.reducedMotion;
    this.lastZoom = number(options.zoom, 1);
    this.iconScale = clamp(number(options.iconScale, 1), .5, 2.5);
    if (!this.layerRequested) this.active = false;
    else if (this.models.presented.size>0) this.active = true;
    else if (this.active && this.lastZoom <= UNIT_HIDE_ZOOM) this.active = false;
    else if (!this.active && this.lastZoom >= UNIT_SHOW_ZOOM) this.active = true;
    this.setTransitionTarget(this.active && this.layerRequested ? 1 : 0,
      performance.now(), this.reducedMotion);
    this.iconMix = this.models.presented.size>0?1:unitIconMix(this.lastZoom);
    this.lastUnitCount = units?.length || 0;
    // Only the app's published snapshot owns immutable entities. Lateral
    // motion in Map mode doesn't change their world-space badge matrices.
    // Always run the model lifecycle above. A badge tracking a model or a
    // perspective camera has a live offset/scale and takes the full path.
    const reusable = this.active && options.publication != null && units?.length &&
      this.camera?.isOrthographicCamera && !this.models.presented.size;
    const old = this.badgeFrame;
    this.badgeFrame = null;
    if (reusable && old && old.publication === options.publication &&
        old.units.length === units.length && old.terrain === this.terrain &&
        old.height === this.terrain?.closeProfileRevision && old.models === this.models.revision &&
        old.worldPerPixel === options.worldPerPixel && old.zoom === this.lastZoom &&
        old.iconScale === this.iconScale && old.iconMix === this.iconMix) {
      let i = 0;
      while (i < units.length && old.units[i] === units[i]) i++;
      if (i === units.length) {
        this.badgeFrame = old;
        this.countTextures();
        this.applyOpacity();
        return;
      }
    }
    for (const rows of this.instances.values()) rows.used = 0;
    for (const batch of [...this.iconBatches.values(), ...this.blipBatches.values()]) {
      batch.count = 0;
      batch.mesh.count = 0;
      batch.mesh.userData.unitEntities.length = 0;
    }
    if (this.pickBatch) {
      this.pickBatch.count = 0;
      this.pickBatch.mesh.count = 0;
      this.pickBatch.mesh.userData.unitEntities.length = 0;
    }
    const sourceUnits = units || [];
    this.seedbotsDecoded = this.seedbotsDefaulted = this.seedbotsUnresolved = 0;
    for (const entity of sourceUnits) {
      const data=unitData(entity);
      if (!data.seedType) continue;
      if (data.seedTypeResolved===false) this.seedbotsUnresolved++;
      else if (data.seedTypeDefaulted) this.seedbotsDefaulted++;
      else this.seedbotsDecoded++;
    }
    if (!this.active && this.visibilityAlpha <= .001) {
      this.instances.clear();
      for (const batch of this.iconBatches.values()) batch.mesh.visible = false;
      for (const batch of this.blipBatches.values()) batch.mesh.visible = false;
      if (this.pickBatch) this.pickBatch.mesh.visible = false;
      this.visibleCount = 0;
      this.blipCount = 0;
      this.iconInstanceCount = 0;
      this.applyOpacity();
      return;
    }
    const ordered = [...sourceUnits].sort((left, right) =>
      number(unitData(left).threatRank) - number(unitData(right).threatRank) ||
      safeText(left.stableId).localeCompare(safeText(right.stableId)));
    if (ordered.length) {
      const basis=this.markerBasis();
      if (1 - this.iconMix > .01) {
        const grouped = new Map();
        for (const entity of ordered) {
          const key = unitColor(entity).toString(16).padStart(6, '0');
          if (!grouped.has(key)) grouped.set(key, []);
          grouped.get(key).push(entity);
        }
        for (const members of grouped.values()) {
          const batch = this.ensureBatch('blip', members[0], members.length);
          batch.count = members.length;
          batch.mesh.count = members.length;
          members.forEach((entity, index) => this.setInstance(batch, index, entity,
            options.worldPerPixel, 'blip', false, basis));
          batch.mesh.instanceMatrix.needsUpdate = true;
          batch.mesh.visible = true;
        }
      }
      if (this.iconMix > .01) {
        const grouped = new Map();
        for (const entity of ordered) {
          const key = this.visualKey(entity);
          if (!grouped.has(key)) grouped.set(key, []);
          grouped.get(key).push(entity);
        }
        for (const members of grouped.values()) {
          const batch = this.ensureBatch('icon', members[0], members.length);
          batch.count = members.length;
          batch.mesh.count = members.length;
          members.forEach((entity, index) => this.setInstance(batch, index, entity,
            options.worldPerPixel, 'icon', false, basis));
          batch.mesh.instanceMatrix.needsUpdate = true;
          batch.mesh.visible = true;
        }
      }
      const pick = this.ensurePickBatch(ordered.length);
      pick.count = ordered.length;
      pick.mesh.count = ordered.length;
      ordered.forEach((entity, index) => this.setInstance(pick, index, entity,
        options.worldPerPixel, 'pick', false, basis));
      pick.mesh.instanceMatrix.needsUpdate = true;
      pick.mesh.visible = true;
    }
    for (const [id,rows] of this.instances) {
      if (!rows.used) this.instances.delete(id);
      else if (rows.length !== rows.used) rows.length = rows.used;
    }
    for (const batch of this.iconBatches.values()) if (!batch.count) batch.mesh.visible = false;
    for (const batch of this.blipBatches.values()) if (!batch.count) batch.mesh.visible = false;
    if (reusable) this.badgeFrame = {publication:options.publication,
      units:units.slice(), terrain:this.terrain, height:this.terrain?.closeProfileRevision,
      models:this.models.revision, worldPerPixel:options.worldPerPixel,
      zoom:this.lastZoom, iconScale:this.iconScale, iconMix:this.iconMix};
    this.countTextures();
    this.visibleCount = this.active ? ordered.length : 0;
    this.blipCount = this.active && 1 - this.iconMix > .01 ? ordered.length : 0;
    this.iconInstanceCount = this.active && this.iconMix > .01 ? ordered.length : 0;
    this.applyOpacity();
  }

  countTextures() {
    let loaded=0;
    for (const entry of this.textureCache.values()) if(entry.loaded) loaded++;
    this.iconCount=loaded;
    this.fallbackCount=this.textureCache.size-loaded;
  }

  refreshInstance(stableId) {
    const records = this.instances.get(stableId);
    if (!records) return;
    for (const record of records) {
      this.setInstance(record.batch, record.index, record.entity,
        record.worldPerPixel, record.kind, true);
      record.batch.mesh.instanceMatrix.needsUpdate = true;
    }
  }

  setHovered(stableId) {
    const next = safeText(stableId);
    if (next === this.hoveredId) return;
    const previous = this.hoveredId;
    this.hoveredId = next;
    this.refreshInstance(previous);
    this.refreshInstance(next);
  }

  setSelected(stableId) {
    const next = safeText(stableId);
    if (next === this.selectedId) return;
    const previous = this.selectedId;
    this.selectedId = next;
    this.refreshInstance(previous);
    this.refreshInstance(next);
  }

  pickables() {
    if (!this.root.visible) return [];
    const icons=this.active&&this.visibilityAlpha>.35&&this.pickBatch?.mesh.visible?[this.pickBatch.mesh]:[];
    return [...icons,...this.models.pickables()];
  }

  entityAt(hit) {
    return hit?.instanceId == null ? null :
      hit.object?.userData?.unitEntities?.[hit.instanceId] || null;
  }

  presentCount() {
    return this.active && this.root.visible ? this.visibleCount : 0;
  }

  diagnostics() {
    const displayMode = !this.active ? 'HIDDEN' : this.iconMix >= .999 ? 'ICONS' :
      this.iconMix <= .001 ? 'BLIPS' : 'TRANSITION';
    return {
      rawUnits: this.lastUnitCount,
      visibleUnits: this.visibleCount,
      visibleBlips: this.blipCount,
      visibleIcons: this.iconInstanceCount,
      displayMode,
      iconMix: this.iconMix,
      iconScale: this.iconScale,
      installedIconTextures: this.iconCount,
      fallbackTextures: this.fallbackCount,
      sharedBatches: this.iconBatches.size + this.blipBatches.size,
      seedbotsDecoded: this.seedbotsDecoded,
      seedbotsDefaulted: this.seedbotsDefaulted,
      seedbotsUnresolved: this.seedbotsUnresolved,
      clustered: false,
      models:this.models.diagnostics()
    };
  }

  dispose() {
    this.badgeFrame = null;
    this.models.dispose();
    this.parent.remove(this.root);
    for (const batch of [...this.iconBatches.values(), ...this.blipBatches.values()]) {
      batch.mesh.dispose();
      batch.material.dispose();
    }
    if (this.pickBatch) { this.pickBatch.mesh.dispose(); this.pickBatch.material.dispose(); }
    for (const record of this.textureCache.values()) record.texture.dispose();
    this.blipTexture.dispose();
    this.geometry.dispose();
    this.iconBatches.clear();
    this.visualKeys?.clear();
    this.blipBatches.clear();
    this.textureCache.clear();
    this.instances.clear();
  }
}
