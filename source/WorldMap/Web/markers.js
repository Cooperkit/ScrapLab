import {installPlacementCull} from './placement-rays.js';
import {cameraWorldPerPixel} from './camera.js';
// One shared atlas and one instanced draw for all navigation markers. These
// symbols identify saved sites and beacon settings, not live quest/loot state.
const STYLES = {
  // Filled 24-unit silhouettes: broad negative space survives an 18px marker.
  workshop: ['#ffc66d', 'M14 2a7 7 0 0 0-4 10L2 20l3 3 9-9a7 7 0 0 0 8-9l-5 5-3-3 5-5Z'],
  warehouse: ['#ff9178', 'M2 9 12 2 22 9v13h-6V12H8v10H2Z M10 15h4v2h-4Z M10 20h4v2h-4Z'],
  packing: ['#c5e887', 'M3 12h18v10H3Z M6 15v4h12v-4Z M11 10C4 10 3 6 4 2c5 0 8 3 7 8Z M13 10c-1-5 2-8 7-8 1 5-2 8-7 8Z'],
  trader: ['#72e0bc', 'M6 8V6a6 6 0 0 1 12 0v2h2l2 14H2L4 8Z M9 8h6V6a3 3 0 0 0-6 0Z M7 12v3h10v-3Z'],
  lab: ['#c5a1ff', 'M20 2C8 1 3 6 4 14l-3 6 3 2 3-6c8 4 16-3 13-14Z M7 14 17 5 10 16Z'],
  chemical: ['#a7e36d', 'M7 2h10v3h-2v4l6 10q2 3-2 3H5q-4 0-2-3L9 9V5H7Z M11 5v5l-3 5h8l-3-5V5Z'],
  oil: ['#8cbbdb', 'M12 2C10 7 4 12 4 16a8 8 0 0 0 16 0c0-4-6-9-8-14Z M7 14q-2 6 5 7v-3q-4 0-3-4Z'],
  ship: ['#83d9ef', 'M12 1q5 4 5 11l5 5v5l-7-4H9l-7 4v-5l5-5q0-7 5-11Z M12 7a2.5 2.5 0 1 0 0 5 2.5 2.5 0 1 0 0-5Z M10 20h4l-2 4Z'],
  camp: ['#e7b688', 'M2 22 12 3 22 22Z M12 11 7 22h10Z'],
  ruin: ['#b9c4ce', 'M2 22V7h5V2h5v6l-3 4 4 3-3 7Z M14 22l2-7-4-3 3-4h7v14Z'],
  quest: ['#f3abc9', 'M3 2h3v21H3Z M8 3h14l-4 5 4 5H8Z'],
  kiosk: ['#f3d8a1', 'M5 2h14l3 7H2Z M3 11h18v11h-6v-7H9v7H3Z'],
  elevator: ['#86b8ff', 'M1 2h22v20H1Z M4 5v14h16V5Z M5 11l3-5 3 5H9v6H7v-6Z M13 13h2V7h2v6h2l-3 5Z'],
  maze: ['#d3c1ad', 'M2 2h20v20H12v-3h7V5H5v14h4v3H2Z M8 8h8v8H8v-3h5v-2H8Z'],
  portal: ['#ffd13e', 'M3 2H21V22H3Z M5 4V20H19V4Z M6 11L9 6 12 11H10V17H8V11Z M12 13H14V7H16V13H18L15 18Z'],
  site: ['#c5ccd6', 'M12 2 22 12 12 22 2 12Z M12 7 7 12 12 17 17 12Z']
};

export function landmarkStyle(entity) {
  const type = String(entity?.subtype || '').toUpperCase();
  if (entity?.layer === 'portals') return type==='NO SAVED EXIT'?'elevator':'portal';
  // Most specific registrations win; a grow lab in a ruined biome is a lab.
  if (type.includes('GROWLAB')) return 'lab';
  if (type.includes('MECHANICSTATION') || type.includes('SCHEMATICSTATION')) return 'workshop';
  if (type.includes('WAREHOUSE')) return 'warehouse';
  if (type.includes('PACKINGSTATION')) return 'packing';
  if (type.includes('HIDEOUT')) return 'trader';
  if (type.includes('CHEM')) return 'chemical';
  if (type.includes('OILLAKE') || type.includes('OILPOOL')) return 'oil';
  if (type.includes('CRASH')) return 'ship';
  if (type.includes('KIOSK')) return 'kiosk';
  if (type.includes('ELEVATOR')) return 'elevator';
  if (type.includes('LABYRINTH')) return 'maze';
  if (type.includes('QUEST')) return 'quest';
  if (type.includes('CAMP')) return 'camp';
  if (type.includes('RUIN') || type.includes('SCRAPYARD')) return 'ruin';
  return 'site';
}
export const isNavigationMarker = entity => entity?.layer === 'beacons' || entity?.layer === 'landmarks' || entity?.layer === 'portals';
const get = (o, key) => o?.[key] ?? o?.[key[0].toUpperCase() + key.slice(1)];
export function normalizeBeacon(raw) {
  if (!raw) return null;
  const result = {};
  for (const key of ['iconIndex','colorIndex','color','iconAvailable','iconX','iconY','iconWidth','iconHeight']) result[key] = get(raw, key);
  return result;
}
export function markerColor(entity) {
  return entity?.layer === 'beacons'
    ? /^#[0-9a-f]{6}$/i.test(entity.beacon?.color || '') ? entity.beacon.color : '#c5ccd6'
    : STYLES[landmarkStyle(entity)][0];
}
export function markerVisualKey(entity) {
  const b = entity.beacon;
  return entity.layer === 'beacons'
    ? `beacon|${entity.iconRef || ''}|${b?.iconIndex}|${b?.iconX},${b?.iconY},${b?.iconWidth},${b?.iconHeight}|${markerColor(entity)}`
    : `landmark|${landmarkStyle(entity)}`;
}
export function markerPixels(entity, zoom) {
  if (entity.layer === 'portals') return 18 + 11 * zoomBlend(1, 10, zoom) - 6 * zoomBlend(60, 190, zoom);
  if (entity.layer === 'beacons') return 24 + Math.min(4, Math.max(0, Math.log2(Math.max(1, zoom))));
  return 20 + 6 * zoomBlend(1, 8, zoom) - 8 * zoomBlend(16, 48, zoom);
}
function zoomBlend(start, end, zoom) {
  const t = Math.max(0, Math.min(1, Math.log2(Math.max(.01, zoom) / start) / Math.log2(end / start)));
  return t * t * (3 - 2 * t);
}
export function landmarkZoomTier(entity) {
  const style = landmarkStyle(entity);
  if (['workshop','warehouse','packing','trader','lab','ship'].includes(style) ||
      String(entity.subtype || '').includes('RUINCITY')) return 0;
  return ['camp','ruin','site'].includes(style) ? 2 : 1;
}
export function markerOpacity(entity, zoom, selected = false) {
  // Major destinations orient the overview; common sites need regional space.
  // Search/selection keeps its exact destination visible at every zoom.
  if (entity.layer === 'beacons' || selected) return 1;
  if (entity.layer === 'portals') return entity.subtype==='NO SAVED EXIT'?.65:.98;
  const tier = landmarkZoomTier(entity), reveal = tier === 0 ? 1 :
    tier === 1 ? zoomBlend(2, 3, zoom) : zoomBlend(4, 6, zoom);
  return reveal * (1 - zoomBlend(24, 48, zoom));
}

export function paintMarker(canvas, entity, image = null) {
  const c = canvas.getContext('2d'), color = markerColor(entity);
  c.clearRect(0, 0, canvas.width, canvas.height);
  c.save(); c.scale(canvas.width / 64, canvas.height / 64);
  if (entity.layer === 'beacons') {
    // Preserve the game's rounded-square silhouette and negative-space glyph.
    // Source-in reproduces MyGUI setColor; physical shape paint is unrelated.
    c.fillStyle = '#071013'; c.beginPath(); c.roundRect(5, 5, 54, 54, 10); c.fill();
    const b = entity.beacon;
    if (image && b?.iconAvailable && b.iconWidth > 0 && b.iconHeight > 0) {
      c.clearRect(0, 0, 64, 64);
      c.drawImage(image, b.iconX, b.iconY, b.iconWidth, b.iconHeight, 8, 8, 48, 48);
      c.globalCompositeOperation = 'source-in'; c.fillStyle = color; c.fillRect(0, 0, 64, 64);
      c.globalCompositeOperation = 'destination-over'; c.fillStyle = '#071013';
      c.beginPath(); c.roundRect(5, 5, 54, 54, 10); c.fill();
    } else {
      c.strokeStyle = color; c.lineWidth = 2; c.beginPath(); c.roundRect(8, 8, 48, 48, 8); c.stroke();
      c.fillStyle = color; c.font = 'bold 34px Arial'; c.textAlign = 'center'; c.fillText('?', 32, 44);
    }
  } else {
    // A quiet, consistent frame gives the larger silhouette room to read.
    const outline = new Path2D('M17 5H47L57 15V42L47 52H38L32 59L26 52H17L7 42V15Z');
    c.fillStyle = '#081216'; c.fill(outline); c.strokeStyle = '#071013'; c.lineWidth = 6; c.stroke(outline);
    c.strokeStyle = color; c.lineWidth = 3; c.lineJoin = 'round'; c.stroke(outline);
    c.translate(11, 8); c.scale(1.75, 1.75); c.fillStyle = color;
    c.fill(new Path2D(STYLES[landmarkStyle(entity)][1]), 'evenodd');
  }
  c.restore();
}

export function markerMaterial(T, map) {
  const material = new T.MeshBasicMaterial({map, transparent:true, alphaTest:.02, depthTest:false, depthWrite:false, toneMapped:false, fog:false});
  material.onBeforeCompile = shader => {
    shader.vertexShader = 'attribute vec4 markerRect;\nattribute float markerAlpha;\nvarying float vMarkerAlpha;\n' + shader.vertexShader;
    shader.vertexShader = shader.vertexShader.replace('#include <uv_vertex>', '#include <uv_vertex>\nvMapUv = vMapUv * markerRect.zw + markerRect.xy;\nvMarkerAlpha = markerAlpha;');
    shader.fragmentShader = 'varying float vMarkerAlpha;\n' + shader.fragmentShader;
    shader.fragmentShader = shader.fragmentShader.replace('#include <alphatest_fragment>', 'diffuseColor.a *= vMarkerAlpha;\n#include <alphatest_fragment>');
  };
  material.customProgramCacheKey = () => 'navigation-atlas-v2-zoom';
  return material;
}

export class NavigationMarkerSystem {
  constructor(THREE, parent, terrain) {
    this.THREE = THREE; this.parent = parent; this.terrain = terrain;
    this.root = new THREE.Group(); this.root.name = 'landmarks-and-saved-beacons'; parent.add(this.root);
    this.root.matrixAutoUpdate = false;
    this.canvas = document.createElement('canvas'); this.canvas.width = this.canvas.height = 1024;
    this.tile = document.createElement('canvas'); this.tile.width = this.tile.height = 64;
    this.texture = new THREE.CanvasTexture(this.canvas); this.texture.colorSpace = THREE.SRGBColorSpace;
    this.texture.generateMipmaps = true; this.texture.minFilter = THREE.LinearMipmapLinearFilter;
    this.slots = new Map(); this.images = new Map(); this.members = []; this.indices = new Map();
    this.rects = []; this.landmarkSlots = 0; this.beaconSlots = 0;
    this.dummy = new THREE.Object3D(); this.selectedId = ''; this.hoveredId = ''; this.disposed = false;
    // A reserved honest fallback bounds GPU atlas growth, even with modded data.
    this.slotFor({layer:'landmarks',subtype:'UNKNOWN'});
  }
  paintSlot(record, image) {
    if (this.disposed) return;
    if (this.tile.width !== record.size) this.tile.width = this.tile.height = record.size;
    paintMarker(this.tile, record.entity, image);
    const {x,y,size} = record, c = this.canvas.getContext('2d');
    c.clearRect(x, y, size, size); c.drawImage(this.tile, x, y); this.texture.needsUpdate = true;
  }
  slotFor(entity) {
    const key = markerVisualKey(entity); if (this.slots.has(key)) return this.slots.get(key).slot;
    // 16 large landmark tiles occupy the top-left quarter. The other quarters
    // hold all 24 game beacon icons in all 8 colors, without enlarging the atlas.
    const beacon = entity.layer === 'beacons';
    if (beacon ? this.beaconSlots >= 192 : this.landmarkSlots >= 16) return 0;
    const n = beacon ? this.beaconSlots++ : this.landmarkSlots++, size = beacon ? 64 : 128;
    const x = beacon ? (n < 128 ? 8 + n % 8 : (n - 128) % 8) * 64 : n % 4 * 128;
    const y = beacon ? (n < 128 ? Math.floor(n / 8) : 8 + Math.floor((n - 128) / 8)) * 64 : Math.floor(n / 4) * 128;
    const record = {slot:this.slots.size, entity, x, y, size}; this.slots.set(key, record); this.rects.push(record);
    const route = entity.layer === 'beacons' && entity.beacon?.iconAvailable && entity.iconRef;
    this.paintSlot(record, this.images.get(route)?.loaded ? this.images.get(route).image : null);
    if (route && !this.images.has(route)) {
      const image = new Image(), state = {image, loaded:false, failed:false}; this.images.set(route, state);
      image.onload = () => {
        if (this.disposed) return; state.loaded = true;
        for (const item of this.slots.values()) if (item.entity.iconRef === route) this.paintSlot(item, image);
      };
      image.onerror = () => { if (!this.disposed) state.failed = true; };
      image.decoding = 'async'; image.src = route;
    }
    return record.slot;
  }
  ensureCapacity(count) {
    if (this.mesh && this.capacity >= count) return;
    if (this.mesh) { this.root.remove(this.mesh); this.mesh.dispose(); this.mesh.geometry.dispose(); this.mesh.material.dispose(); }
    this.capacity = Math.max(8, 2 ** Math.ceil(Math.log2(Math.max(1, count))));
    const T = this.THREE, geometry = new T.PlaneGeometry(1, 1);
    this.uvRects = new T.InstancedBufferAttribute(new Float32Array(this.capacity * 4), 4); geometry.setAttribute('markerRect', this.uvRects);
    this.alphas = new T.InstancedBufferAttribute(new Float32Array(this.capacity), 1); geometry.setAttribute('markerAlpha', this.alphas);
    const material = markerMaterial(T, this.texture);
    this.mesh = new T.InstancedMesh(geometry, material, this.capacity);
    this.mesh.instanceMatrix.setUsage(T.DynamicDrawUsage); this.mesh.matrixAutoUpdate = false;
    installPlacementCull(this.mesh,true);
    this.mesh.frustumCulled = false; this.mesh.renderOrder = 9300; this.mesh.userData.navigationMarker = true;
    this.root.add(this.mesh);
  }
  setMatrix(entity, i) {
    const p = entity.position;
    const selected = entity.stableId === this.selectedId, hovered = entity.stableId === this.hoveredId;
    this.dummy.position.set(p.x, this.camera?.isPerspectiveCamera ? (p.z || 0) : Math.max(p.z || 0, (this.terrain?.heightAt?.(p.x,p.y)??p.z) || 0) + 12, -p.y);
    if(this.camera?.isPerspectiveCamera)this.dummy.quaternion.copy(this.camera.quaternion);else this.dummy.rotation.set(-Math.PI / 2, 0, 0);
    this.dummy.scale.setScalar(cameraWorldPerPixel(this.camera,this.dummy.position,this.viewportHeight,this.worldPerPixel) * markerPixels(entity, this.zoom) * (selected ? 1.2 : hovered ? 1.12 : 1));
    this.dummy.updateMatrix(); this.mesh.setMatrixAt(i, this.dummy.matrix);
    this.alphas.setX(i, markerOpacity(entity, this.zoom, selected));
  }
  update(entities, {worldPerPixel = 1, zoom = 1, camera = null, viewportHeight = 1} = {}) {
    this.camera=camera;this.viewportHeight=viewportHeight;
    if (this.disposed) return;
    this.worldPerPixel = worldPerPixel; this.zoom = zoom; this.indices.clear();
    const portals=new Set();
    const unique=e=>{
      if(e.layer!=='portals'||!e.position||e.confidence!=='VERIFIED SAVED XYZ')return true;
      const key=[e.position.x,e.position.y,e.position.z].map(n=>n.toFixed(2)).join(',');
      if(portals.has(key))return false;
      portals.add(key);return true;
    };
    this.members = entities.filter(unique).filter(e => markerOpacity(e, zoom, e.stableId === this.selectedId) > .025)
      .sort((a,b) => (a.layer === 'beacons') - (b.layer === 'beacons') || a.stableId.localeCompare(b.stableId));
    this.root.visible = this.members.length > 0;
    if (!this.members.length) { if (this.mesh) this.mesh.count = 0; return; }
    this.ensureCapacity(this.members.length); this.mesh.count = this.members.length;
    this.members.forEach((entity, i) => {
      const {x,y,size} = this.rects[this.slotFor(entity)]; this.indices.set(entity.stableId, i); this.setMatrix(entity, i);
      this.uvRects.setXYZW(i, x / 1024, 1 - (y + size) / 1024, size / 1024, size / 1024);
    });
    this.mesh.instanceMatrix.needsUpdate = true; this.uvRects.needsUpdate = true; this.alphas.needsUpdate = true;
    // Raycasting needs fresh bounds after a pan or capacity change.
    this.mesh.computeBoundingSphere();
  }
  highlight(field, id) {
    if (this[field] === id) return;
    const previous = this[field]; this[field] = id || '';
    for (const key of [previous, this[field]]) { const i = this.indices.get(key); if (i != null) this.setMatrix(this.members[i], i); }
    if (this.mesh) { this.mesh.instanceMatrix.needsUpdate = true; this.alphas.needsUpdate = true; this.mesh.computeBoundingSphere(); }
  }
  setHovered(id) { this.highlight('hoveredId', id); }
  setSelected(id) { this.highlight('selectedId', id); }
  pickables() { return this.root.visible && this.mesh?.count ? [this.mesh] : []; }
  isPickable(id) { const i = this.indices.get(id); return i != null && this.alphas.getX(i) >= .35; }
  entityAt(hits) {
    // Match the last-drawn marker in overlaps; beacons draw above landmarks.
    let top = -1;
    for (const hit of hits) if (hit.object === this.mesh && hit.instanceId != null && hit.instanceId > top &&
      this.alphas.getX(hit.instanceId) >= .35) top = hit.instanceId;
    return this.members[top] || null;
  }
  presentCount() { return this.members.length; }
  diagnostics() { return {markers:this.members.length, draws:this.mesh?.count ? 1 : 0, atlasSlots:this.slots.size,
    installedSheets:[...this.images.values()].filter(x=>x.loaded).length, failedSheets:[...this.images.values()].filter(x=>x.failed).length}; }
  dispose() {
    if (this.disposed) return; this.disposed = true; this.parent.remove(this.root);
    for (const {image} of this.images.values()) { image.onload = image.onerror = null; image.removeAttribute('src'); }
    if (this.mesh) { this.mesh.dispose(); this.mesh.geometry.dispose(); this.mesh.material.dispose(); }
    this.texture.dispose(); this.images.clear(); this.slots.clear(); this.rects = []; this.members = []; this.indices.clear(); this.root.clear();
  }
}
