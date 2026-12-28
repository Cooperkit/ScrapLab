import {installPlacementCull} from './placement-rays.js';
import {cameraWorldPerPixel} from './camera.js';
export const RAID_BEACON_FADE_START = 2.2;
export const RAID_BEACON_FULL_ZOOM = 2.8;
export const RAID_CLOSE_ZOOM = 7;
export const RAID_FORCE_DECLUSTER_ZOOM = 24;

const number = (value, fallback = 0) => Number.isFinite(+value) ? +value : fallback;
const clamp = (value, minimum, maximum) => Math.max(minimum, Math.min(maximum, value));
const safeText = value => String(value == null ? '' : value);
const smoothstep = (minimum, maximum, value) => {
  const t = clamp((number(value) - minimum) /
    Math.max(.0001, maximum - minimum), 0, 1);
  return t * t * (3 - 2 * t);
};

export function raidData(entity) {
  const data = entity?.raid || {}, name = safeText(entity?.name),
    tierMatch = name.match(/TIER\s+(\d+)/i);
  return {
    state: safeText(data.state || entity?.subtype || 'UNKNOWN'),
    tier: Math.max(0, Math.round(number(data.tier,
      tierMatch ? number(tierMatch[1]) : 0))),
    threatValue: Math.max(0, number(data.threatValue)),
    maximumThreatValue: Math.max(0, number(data.maximumThreatValue)),
    plannedEnemyCount: Math.max(0, Math.round(number(data.plannedEnemyCount))),
    spawnGroups: Math.max(0, Math.round(number(data.spawnGroups))),
    liveRaiderReferences: Math.max(0, Math.round(number(data.liveRaiderReferences))),
    trackedCrops: Math.max(0, Math.round(number(data.trackedCrops))),
    needsSpawnPoints: !!data.needsSpawnPoints,
    looksStuck: !!data.looksStuck,
    hasStoredTimeout: !!data.hasStoredTimeout,
    storedTimeoutSeconds: Math.max(0, Math.round(number(data.storedTimeoutSeconds))),
    enemies: Array.isArray(data.enemies) ? data.enemies : [],
    crops: Array.isArray(data.crops) ? data.crops : []
  };
}

export function raidStateKey(entity) {
  const data = raidData(entity), state = data.state.toUpperCase();
  if (state.includes('ACTIVE') || data.liveRaiderReferences > 0) return 'ACTIVE';
  if (data.looksStuck) return 'STUCK';
  if (state.includes('PREPAR')) return 'PREPARING';
  if (state.includes('SCHEDULE')) return 'SCHEDULED';
  if (state.includes('TRACK')) return 'TRACKING';
  return 'UNKNOWN';
}

export function raidColor(entity) {
  return {
    ACTIVE: 0xff493d,
    PREPARING: 0xff7a2f,
    SCHEDULED: 0xffbf32,
    TRACKING: 0xbf80f8,
    STUCK: 0xff4fa7,
    UNKNOWN: 0xa8b3b6
  }[raidStateKey(entity)];
}

export function raidThreatRank(entity) {
  const data = raidData(entity), stateBoost = raidStateKey(entity) === 'ACTIVE' ? 2 :
    raidStateKey(entity) === 'STUCK' ? 1 : 0;
  return clamp(Math.max(data.tier, Math.ceil(data.maximumThreatValue / 10)) +
    stateBoost, 0, 12);
}

export function raidThreatLabel(entity) {
  const rank = raidThreatRank(entity);
  return rank >= 10 ? 'EXTREME' : rank >= 7 ? 'DANGEROUS' :
    rank >= 4 ? 'ELEVATED' : rank >= 1 ? 'LOW' : 'UNKNOWN';
}

const enemyRank = name => {
  const value = safeText(name).toUpperCase();
  if (value.includes('FARMBOT')) return 7;
  if (value.includes('RED TAPEBOT')) return 6;
  if (value.includes('TAPEBOT')) return 5;
  if (value.includes('HAYBOT')) return 3;
  if (value.includes('TOTEBOT')) return 2;
  return 0;
};

export function dominantRaidEnemy(entity) {
  const enemies = raidData(entity).enemies.map(item => ({
    name: safeText(item?.name || item?.Name || 'Unknown robot'),
    uuid: safeText(item?.uuid || item?.Uuid),
    quantity: Math.max(0, Math.round(number(item?.quantity ?? item?.Quantity)))
  }));
  enemies.sort((left, right) => enemyRank(right.name) - enemyRank(left.name) ||
    right.quantity - left.quantity || left.name.localeCompare(right.name));
  return enemies[0] || { name: 'Unknown robot', uuid: '', quantity: 0 };
}

export function raidEnemyKind(entity) {
  const name = dominantRaidEnemy(entity).name.toUpperCase();
  if (name.includes('FARMBOT')) return 'FARMBOT';
  if (name.includes('TAPEBOT')) return 'TAPEBOT';
  if (name.includes('HAYBOT')) return 'HAYBOT';
  if (name.includes('TOTEBOT')) return 'TOTEBOT';
  return 'UNKNOWN';
}

export function raidBeaconMix(zoom) {
  return smoothstep(RAID_BEACON_FADE_START, RAID_BEACON_FULL_ZOOM, zoom);
}

export function raidBlipPixelSize(zoom) {
  return 4.5 + smoothstep(.5, RAID_BEACON_FULL_ZOOM, zoom) * 2.5;
}

export function raidBeaconPixelSize(zoom) {
  const regional = 21 + smoothstep(RAID_BEACON_FULL_ZOOM, RAID_CLOSE_ZOOM, zoom) * 8,
    close = smoothstep(RAID_CLOSE_ZOOM, RAID_FORCE_DECLUSTER_ZOOM, zoom) * 9;
  return clamp(regional + close, 21, 38);
}

export function raidClusterRadiusPixels(zoom) {
  if (number(zoom) >= RAID_FORCE_DECLUSTER_ZOOM) return 0;
  const regional = 36 - smoothstep(3, 12, zoom) * 10,
    close = smoothstep(12, RAID_FORCE_DECLUSTER_ZOOM, zoom) * 18;
  return Math.max(8, regional - close);
}

function centroid(members) {
  return members.reduce((sum, entity) => ({
    x: sum.x + number(entity?.position?.x) / members.length,
    y: sum.y + number(entity?.position?.y) / members.length,
    z: sum.z + number(entity?.position?.z) / members.length
  }), { x: 0, y: 0, z: 0 });
}

function clusterKey(members) {
  return members.map(item => safeText(item.stableId)).sort().join('|');
}

function memberDistancePixels(left, right, worldPerPixel) {
  return Math.hypot(number(left?.position?.x) - number(right?.position?.x),
    number(left?.position?.y) - number(right?.position?.y)) /
    Math.max(.000001, number(worldPerPixel, 1));
}

function canMergeRaidClusters(left, right, radius, worldPerPixel) {
  const combined = [...left, ...right], center = centroid(combined),
    maxRadius = Math.max(...combined.map(item => Math.hypot(
      number(item?.position?.x) - center.x, number(item?.position?.y) - center.y) /
      Math.max(.000001, number(worldPerPixel, 1)))),
    nearest = Math.min(...left.flatMap(a => right.map(b =>
      memberDistancePixels(a, b, worldPerPixel))));
  return nearest <= radius && maxRadius <= radius * .72;
}

function mergeRoster(members, field) {
  const aggregate = new Map();
  for (const entity of members) for (const raw of raidData(entity)[field]) {
    const name = safeText(raw?.name || raw?.Name || 'Unknown'),
      uuid = safeText(raw?.uuid || raw?.Uuid), key = uuid || name.toLowerCase(),
      quantity = Math.max(0, Math.round(number(raw?.quantity ?? raw?.Quantity)));
    if (!aggregate.has(key)) aggregate.set(key, { name, uuid, quantity: 0 });
    aggregate.get(key).quantity += quantity;
  }
  return [...aggregate.values()].sort((left, right) => right.quantity - left.quantity ||
    left.name.localeCompare(right.name));
}

function makeRaidCluster(members) {
  const ordered = [...members].sort((left, right) =>
    raidThreatRank(right) - raidThreatRank(left) ||
    safeText(left.stableId).localeCompare(safeText(right.stableId))),
    position = centroid(ordered), states = ordered.map(raidStateKey),
    state = states.includes('ACTIVE') ? 'ACTIVE' : states.includes('STUCK') ? 'STUCK' :
      states.includes('PREPARING') ? 'PREPARING' : states.includes('SCHEDULED') ?
        'SCHEDULED' : states.includes('TRACKING') ? 'TRACKING' : 'UNKNOWN',
    data = ordered.map(raidData);
  return {
    stableId: `raid-cluster:${clusterKey(ordered)}`,
    layer: 'raids', family: 'RAID CLUSTER', subtype: state,
    name: 'Multiple Raid Sites', position,
    rotation: { x: 0, y: 0, z: 0, w: 1 }, scale: { x: 1, y: 1, z: 1 },
    bounds: { x: 1, y: 1, z: 1 }, worldId: ordered[0]?.worldId || 1,
    cellX: Math.floor(position.x / 64), cellY: Math.floor(position.y / 64),
    source: 'RAID MANAGER', confidence: 'DECODED RAID CENTERS',
    lifecycle: 'OFFLINE SNAPSHOT', clusterMembers: ordered,
    raid: {
      state, tier: Math.max(...data.map(item => item.tier)),
      threatValue: data.reduce((sum, item) => sum + item.threatValue, 0),
      maximumThreatValue: data.reduce((sum, item) => sum + item.maximumThreatValue, 0),
      plannedEnemyCount: data.reduce((sum, item) => sum + item.plannedEnemyCount, 0),
      spawnGroups: data.reduce((sum, item) => sum + item.spawnGroups, 0),
      liveRaiderReferences: data.reduce((sum, item) => sum + item.liveRaiderReferences, 0),
      trackedCrops: data.reduce((sum, item) => sum + item.trackedCrops, 0),
      needsSpawnPoints: data.some(item => item.needsSpawnPoints),
      looksStuck: data.some(item => item.looksStuck),
      hasStoredTimeout: false, storedTimeoutSeconds: 0,
      enemies: mergeRoster(ordered, 'enemies'), crops: mergeRoster(ordered, 'crops')
    }
  };
}

export function clusterRaids(items, options = {}) {
  const source = [...(items || [])].sort((left, right) =>
    safeText(left.stableId).localeCompare(safeText(right.stableId))),
    radius = raidClusterRadiusPixels(options.zoom),
    worldPerPixel = Math.max(.000001, number(options.worldPerPixel, 1));
  if (!radius || source.length < 2) return source;
  const clusters = source.map(item => [item]);
  for (;;) {
    let choice = null;
    for (let left = 0; left < clusters.length; left++) for (let right = left + 1;
      right < clusters.length; right++) {
      if (!canMergeRaidClusters(clusters[left], clusters[right], radius, worldPerPixel))
        continue;
      const a = centroid(clusters[left]), b = centroid(clusters[right]),
        distance = Math.hypot(a.x - b.x, a.y - b.y) / worldPerPixel,
        key = `${clusterKey(clusters[left])}|${clusterKey(clusters[right])}`;
      if (!choice || distance < choice.distance - .0001 ||
        Math.abs(distance - choice.distance) <= .0001 && key < choice.key)
        choice = { left, right, distance, key };
    }
    if (!choice) break;
    const merged = [...clusters[choice.left], ...clusters[choice.right]];
    clusters.splice(choice.right, 1);
    clusters.splice(choice.left, 1, merged);
  }
  return clusters.map(members => members.length > 1 ? makeRaidCluster(members) : members[0]);
}

export function raidTooltip(entity) {
  const data = raidData(entity), members = entity?.clusterMembers || [],
    clustered = members.length > 1, enemy = dominantRaidEnemy(entity),
    cropNames = data.crops.map(item => safeText(item?.name || item?.Name))
      .filter(Boolean).slice(0, 3);
  return {
    clustered,
    title: clustered ? `${members.length} RAID SITES` :
      safeText(entity?.name || 'Raid Site'),
    state: raidStateKey(entity), color: raidColor(entity), tier: data.tier,
    threat: raidThreatLabel(entity), threatValue: data.threatValue,
    maximumThreatValue: data.maximumThreatValue,
    plannedEnemyCount: data.plannedEnemyCount, spawnGroups: data.spawnGroups,
    liveRaiders: data.liveRaiderReferences, dominantEnemy: enemy.name,
    dominantQuantity: enemy.quantity, enemyKind: raidEnemyKind(entity),
    trackedCrops: data.trackedCrops, cropNames,
    hasStoredTimeout: data.hasStoredTimeout,
    storedTimeoutSeconds: data.storedTimeoutSeconds,
    cellX: Number.isFinite(+entity?.cellX) ? +entity.cellX :
      Math.floor(number(entity?.position?.x) / 64),
    cellY: Number.isFinite(+entity?.cellY) ? +entity.cellY :
      Math.floor(number(entity?.position?.y) / 64),
    looksStuck: data.looksStuck
  };
}

function hexColor(value) {
  return `#${value.toString(16).padStart(6, '0')}`;
}

function drawSilhouette(context, kind, size, scale = 1) {
  const center = size / 2, unit = size / 100 * scale;
  context.save();
  context.translate(center, center + unit * 2);
  context.fillStyle = '#f4f8f4';
  context.strokeStyle = '#f4f8f4';
  context.lineWidth = unit * 4;
  context.lineCap = 'round';
  if (kind === 'FARMBOT') {
    context.fillRect(-18 * unit, -16 * unit, 36 * unit, 29 * unit);
    context.fillRect(-25 * unit, -25 * unit, 50 * unit, 10 * unit);
    context.fillRect(-23 * unit, 12 * unit, 10 * unit, 17 * unit);
    context.fillRect(13 * unit, 12 * unit, 10 * unit, 17 * unit);
    context.beginPath();context.moveTo(-24 * unit, -21 * unit);
    context.lineTo(-32 * unit, -31 * unit);context.moveTo(24 * unit, -21 * unit);
    context.lineTo(32 * unit, -31 * unit);context.stroke();
  } else if (kind === 'TAPEBOT') {
    context.fillRect(-20 * unit, -20 * unit, 36 * unit, 38 * unit);
    context.beginPath();context.arc(-8 * unit, -7 * unit, 6 * unit, 0, Math.PI * 2);
    context.arc(8 * unit, -7 * unit, 6 * unit, 0, Math.PI * 2);context.fillStyle='#11181b';context.fill();
    context.fillStyle='#f4f8f4';context.fillRect(15 * unit, -7 * unit, 18 * unit, 8 * unit);
    context.fillRect(-14 * unit, 17 * unit, 8 * unit, 12 * unit);
    context.fillRect(6 * unit, 17 * unit, 8 * unit, 12 * unit);
  } else if (kind === 'HAYBOT') {
    context.beginPath();context.moveTo(0, -28 * unit);context.lineTo(20 * unit, -8 * unit);
    context.lineTo(14 * unit, 20 * unit);context.lineTo(-14 * unit, 20 * unit);
    context.lineTo(-20 * unit, -8 * unit);context.closePath();context.fill();
    context.beginPath();context.moveTo(-17 * unit, 3 * unit);context.lineTo(-30 * unit, 17 * unit);
    context.moveTo(17 * unit, 3 * unit);context.lineTo(30 * unit, 17 * unit);
    context.moveTo(-8 * unit, 19 * unit);context.lineTo(-13 * unit, 29 * unit);
    context.moveTo(8 * unit, 19 * unit);context.lineTo(13 * unit, 29 * unit);context.stroke();
  } else if (kind === 'TOTEBOT') {
    context.beginPath();context.arc(0, 1 * unit, 21 * unit, 0, Math.PI * 2);context.fill();
    context.beginPath();context.moveTo(0, -20 * unit);context.lineTo(0, -31 * unit);
    context.moveTo(-18 * unit, 13 * unit);context.lineTo(-26 * unit, 24 * unit);
    context.moveTo(18 * unit, 13 * unit);context.lineTo(26 * unit, 24 * unit);context.stroke();
    context.beginPath();context.arc(0, -34 * unit, 4 * unit, 0, Math.PI * 2);context.fill();
  } else {
    context.font = `900 ${Math.round(size * .42)}px Arial,sans-serif`;
    context.textAlign = 'center';context.textBaseline = 'middle';context.fillText('!', 0, 0);
  }
  context.restore();
}

function drawBrokenRing(context, x, y, radius, color, width) {
  context.strokeStyle = color;context.lineWidth = width;context.lineCap = 'square';
  for (let index = 0; index < 4; index++) {
    const start = index * Math.PI / 2 + .14;
    context.beginPath();context.arc(x, y, radius, start, start + Math.PI / 2 - .38);
    context.stroke();
  }
}

function paintBeacon(canvas, entity) {
  const context = canvas.getContext('2d'), size = canvas.width, center = size / 2,
    color = hexColor(raidColor(entity)), data = raidData(entity),
    cluster = (entity?.clusterMembers?.length || 0) > 1;
  context.clearRect(0, 0, size, size);
  const glow = context.createRadialGradient(center, center, size * .13,
    center, center, size * .49);
  glow.addColorStop(0, `${color}42`);glow.addColorStop(.67, `${color}18`);
  glow.addColorStop(1, `${color}00`);context.fillStyle = glow;
  context.fillRect(0, 0, size, size);
  if (cluster) {
    for (const [x, y] of [[.42,.54],[.58,.43],[.61,.61]]) {
      context.beginPath();context.arc(size*x,size*y,size*.215,0,Math.PI*2);
      context.fillStyle='rgba(8,14,17,.9)';context.fill();
      drawBrokenRing(context,size*x,size*y,size*.225,color,size*.035);
    }
    context.beginPath();context.moveTo(center,size*.28);context.lineTo(size*.73,size*.69);
    context.lineTo(size*.27,size*.69);context.closePath();context.fillStyle='rgba(8,14,17,.96)';context.fill();
    context.strokeStyle=color;context.lineWidth=size*.025;context.stroke();
    drawSilhouette(context,raidEnemyKind(entity),size,.72);
    return;
  }
  context.beginPath();context.arc(center,center,size*.31,0,Math.PI*2);
  context.fillStyle='rgba(8,14,17,.95)';context.fill();
  drawBrokenRing(context,center,center,size*.38,color,size*.045);
  context.strokeStyle='rgba(255,255,255,.22)';context.lineWidth=size*.01;
  context.beginPath();context.arc(center,center,size*.305,0,Math.PI*2);context.stroke();
  const spikes=clamp(data.tier,1,10);
  context.strokeStyle=color;context.lineWidth=size*.025;
  for(let index=0;index<spikes;index++){
    const angle=-Math.PI/2+index*Math.PI*2/10,
      inner=size*.415,outer=size*(.445+(index%2?.005:.018));
    context.beginPath();context.moveTo(center+Math.cos(angle)*inner,center+Math.sin(angle)*inner);
    context.lineTo(center+Math.cos(angle)*outer,center+Math.sin(angle)*outer);context.stroke();
  }
  drawSilhouette(context,raidEnemyKind(entity),size,.82);
}

function makeBlipTexture(THREE) {
  const canvas=document.createElement('canvas'),context=canvas.getContext('2d');
  canvas.width=canvas.height=64;context.translate(32,32);context.rotate(Math.PI/4);
  const gradient=context.createRadialGradient(0,0,2,0,0,28);
  gradient.addColorStop(0,'rgba(255,255,255,1)');gradient.addColorStop(.5,'rgba(255,255,255,.95)');
  gradient.addColorStop(.7,'rgba(255,255,255,.35)');gradient.addColorStop(1,'rgba(255,255,255,0)');
  context.fillStyle=gradient;context.fillRect(-28,-28,56,56);
  const texture=new THREE.CanvasTexture(canvas);texture.colorSpace=THREE.SRGBColorSpace;
  texture.needsUpdate=true;return texture;
}

function makeHaloTexture(THREE) {
  const canvas=document.createElement('canvas'),context=canvas.getContext('2d');
  canvas.width=canvas.height=128;const gradient=context.createRadialGradient(64,64,33,64,64,63);
  gradient.addColorStop(0,'rgba(255,255,255,0)');gradient.addColorStop(.54,'rgba(255,255,255,0)');
  gradient.addColorStop(.72,'rgba(255,255,255,.72)');gradient.addColorStop(1,'rgba(255,255,255,0)');
  context.fillStyle=gradient;context.fillRect(0,0,128,128);
  const texture=new THREE.CanvasTexture(canvas);texture.needsUpdate=true;return texture;
}

function visualKey(entity) {
  return `${raidStateKey(entity)}|${clamp(raidData(entity).tier,0,10)}|${raidEnemyKind(entity)}|${entity?.clusterMembers?.length>1?'CLUSTER':'SINGLE'}`;
}

export class RaidSystem {
  constructor(THREE,parent,terrain,notify=()=>{}) {
    this.THREE=THREE;this.parent=parent;this.terrain=terrain;this.notify=notify;
    this.root=new THREE.Group();this.root.name='raid-tactical-beacon-layer';
    this.haloRoot=new THREE.Group();this.blipRoot=new THREE.Group();
    this.iconRoot=new THREE.Group();this.pickRoot=new THREE.Group();
    this.root.add(this.haloRoot,this.blipRoot,this.iconRoot,this.pickRoot);parent.add(this.root);
    this.geometry=new THREE.PlaneGeometry(1,1);this.blipTexture=makeBlipTexture(THREE);
    this.haloTexture=makeHaloTexture(THREE);this.textureCache=new Map();this.batches=new Map();
    this.pickBatch=null;this.instances=new Map();this.hoveredId='';this.selectedId='';
    this.lastZoom=1;this.lastWorldPerPixel=1;this.iconMix=0;this.rawCount=0;
    this.displayCount=0;this.clusterCount=0;this.largestCluster=0;this.reducedMotion=false;
    this.dummy=new THREE.Object3D();
  }
  anchorFor(entity){const x=number(entity?.position?.x),y=number(entity?.position?.y),
    saved=number(entity?.position?.z);return{x,y:this.camera?.isPerspectiveCamera?saved:Math.max(saved,number(this.terrain?.heightAt?.(x,y),saved))+16,z:-y}}
  textureFor(entity){const key=visualKey(entity);if(this.textureCache.has(key))return this.textureCache.get(key);
    const canvas=document.createElement('canvas');canvas.width=canvas.height=160;paintBeacon(canvas,entity);
    const texture=new this.THREE.CanvasTexture(canvas);texture.colorSpace=this.THREE.SRGBColorSpace;
    texture.needsUpdate=true;this.textureCache.set(key,texture);return texture}
  ensureBatch(kind,key,entity,capacity){const batchKey=`${kind}|${key}`,existing=this.batches.get(batchKey);
    if(existing&&existing.capacity>=capacity)return existing;if(existing){existing.root.remove(existing.mesh);existing.mesh.dispose();existing.material.dispose()}
    let allocated=8;while(allocated<capacity)allocated*=2;const root=kind==='icon'?this.iconRoot:kind==='blip'?this.blipRoot:this.haloRoot,
      map=kind==='icon'?this.textureFor(entity):kind==='blip'?this.blipTexture:this.haloTexture,
      material=new this.THREE.MeshBasicMaterial({map,color:kind==='icon'?0xffffff:raidColor(entity),transparent:true,
        opacity:1,alphaTest:kind==='icon'?.01:0,depthTest:false,depthWrite:false,toneMapped:false}),
      mesh=new this.THREE.InstancedMesh(this.geometry,material,allocated);mesh.instanceMatrix.setUsage(this.THREE.DynamicDrawUsage);
    installPlacementCull(mesh,true);
    mesh.frustumCulled=false;mesh.renderOrder=(kind==='halo'?9280:kind==='blip'?9300:9320)+raidThreatRank(entity);
    mesh.userData={raidEntities:[],raidBatch:true};root.add(mesh);const batch={kind,key,mesh,material,root,capacity:allocated,count:0,state:raidStateKey(entity)};
    this.batches.set(batchKey,batch);return batch}
  ensurePickBatch(capacity){if(this.pickBatch&&this.pickBatch.capacity>=capacity)return this.pickBatch;
    if(this.pickBatch){this.pickRoot.remove(this.pickBatch.mesh);this.pickBatch.mesh.dispose();this.pickBatch.material.dispose()}
    let allocated=8;while(allocated<capacity)allocated*=2;const material=new this.THREE.MeshBasicMaterial({transparent:true,
      opacity:0,depthTest:false,depthWrite:false,colorWrite:false}),mesh=new this.THREE.InstancedMesh(this.geometry,material,allocated);
    mesh.instanceMatrix.setUsage(this.THREE.DynamicDrawUsage);mesh.frustumCulled=false;mesh.renderOrder=9400;
    mesh.userData={raidEntities:[],raidHitArea:true};this.pickRoot.add(mesh);this.pickBatch={mesh,material,capacity:allocated,count:0};return this.pickBatch}
  addRecord(entity,record){if(!this.instances.has(entity.stableId))this.instances.set(entity.stableId,[]);this.instances.get(entity.stableId).push(record)}
  setInstance(batch,index,entity,kind,worldPerPixel){const anchor=this.anchorFor(entity),selected=entity.stableId===this.selectedId,
    hovered=entity.stableId===this.hoveredId,factor=selected?1.26:hovered?1.16:1,
    visiblePixels=raidBlipPixelSize(this.lastZoom)*(1-this.iconMix)+raidBeaconPixelSize(this.lastZoom)*this.iconMix,
    base=kind==='blip'?raidBlipPixelSize(this.lastZoom):kind==='icon'?raidBeaconPixelSize(this.lastZoom):visiblePixels,
    pixels=kind==='pick'?Math.max(16,base):kind==='halo'?base*1.72:base,
    size=Math.max(.02,cameraWorldPerPixel(this.camera,anchor,this.viewportHeight,number(worldPerPixel,1))*pixels*(kind==='pick'||kind==='halo'?1:factor));
    this.dummy.position.set(anchor.x,anchor.y+(this.camera?.isPerspectiveCamera?0:selected?5:hovered?2:kind==='halo'?-1:0),anchor.z);
    if(this.camera?.isPerspectiveCamera)this.dummy.quaternion.copy(this.camera.quaternion);else this.dummy.rotation.set(-Math.PI/2,0,0);this.dummy.scale.setScalar(size);this.dummy.updateMatrix();
    batch.mesh.setMatrixAt(index,this.dummy.matrix);batch.mesh.userData.raidEntities[index]=entity;
    this.addRecord(entity,{batch,index,entity,kind,worldPerPixel})}
  update(raids,options={}){this.camera=options.camera;this.viewportHeight=options.viewportHeight;const visible=options.visible!==false;this.reducedMotion=!!options.reducedMotion;
    this.lastZoom=number(options.zoom,1);this.lastWorldPerPixel=Math.max(.000001,number(options.worldPerPixel,1));
    this.rawCount=raids?.length||0;this.iconMix=raidBeaconMix(this.lastZoom);const displayed=visible?
      clusterRaids(raids,{zoom:this.lastZoom,worldPerPixel:this.lastWorldPerPixel}):[];
    this.displayCount=displayed.length;this.clusterCount=displayed.filter(item=>item.clusterMembers?.length>1).length;
    this.largestCluster=Math.max(0,...displayed.map(item=>item.clusterMembers?.length||1));this.instances.clear();
    for(const batch of this.batches.values()){batch.count=0;batch.mesh.count=0;batch.mesh.userData.raidEntities.length=0}
    if(this.pickBatch){this.pickBatch.count=0;this.pickBatch.mesh.count=0;this.pickBatch.mesh.userData.raidEntities.length=0}
    this.root.visible=visible&&displayed.length>0;if(!this.root.visible){for(const batch of this.batches.values())batch.mesh.visible=false;if(this.pickBatch)this.pickBatch.mesh.visible=false;return}
    const kinds=[];if(1-this.iconMix>.01)kinds.push('blip');if(this.iconMix>.01)kinds.push('icon');kinds.push('halo');
    for(const kind of kinds){const groups=new Map();for(const entity of displayed){const key=kind==='icon'?visualKey(entity):raidStateKey(entity);
      if(!groups.has(key))groups.set(key,[]);groups.get(key).push(entity)}for(const[key,members]of groups){const batch=this.ensureBatch(kind,key,members[0],members.length);
      batch.count=members.length;batch.mesh.count=members.length;members.forEach((entity,index)=>this.setInstance(batch,index,entity,kind,this.lastWorldPerPixel));
      batch.mesh.instanceMatrix.needsUpdate=true;batch.mesh.visible=true}}
    const pick=this.ensurePickBatch(displayed.length);pick.count=displayed.length;pick.mesh.count=displayed.length;
    displayed.forEach((entity,index)=>this.setInstance(pick,index,entity,'pick',this.lastWorldPerPixel));
    pick.mesh.instanceMatrix.needsUpdate=true;pick.mesh.visible=true;
    for(const batch of this.batches.values())if(!batch.count)batch.mesh.visible=false;this.applyOpacity(performance.now())}
  applyOpacity(now){const pulse=this.reducedMotion ? .45 : .32+.18*(.5+.5*Math.sin(number(now)/420)),haloMix=.12+.88*this.iconMix;
    for(const batch of this.batches.values()){if(batch.kind==='icon')batch.material.opacity=this.iconMix;
      else if(batch.kind==='blip')batch.material.opacity=1-this.iconMix;
      else batch.material.opacity=(batch.state==='ACTIVE'?pulse:batch.state==='STUCK'?.34:.18)*haloMix}
    this.iconRoot.visible=this.iconMix>.01;this.blipRoot.visible=1-this.iconMix>.01;this.haloRoot.visible=true}
  animate(now=performance.now(),reducedMotion=this.reducedMotion){this.reducedMotion=!!reducedMotion;if(this.root.visible)this.applyOpacity(now)}
  refreshInstance(stableId){const records=this.instances.get(stableId)||[];this.instances.set(stableId,[]);
    for(const record of records){this.setInstance(record.batch,record.index,record.entity,record.kind,record.worldPerPixel);record.batch.mesh.instanceMatrix.needsUpdate=true}}
  setHovered(stableId){const next=safeText(stableId);if(next===this.hoveredId)return;const previous=this.hoveredId;this.hoveredId=next;this.refreshInstance(previous);this.refreshInstance(next)}
  setSelected(stableId){const next=safeText(stableId);if(next===this.selectedId)return;const previous=this.selectedId;this.selectedId=next;this.refreshInstance(previous);this.refreshInstance(next)}
  pickables(){return this.root.visible&&this.pickBatch?.mesh.visible?[this.pickBatch.mesh]:[]}
  entityAt(hit){return hit?.instanceId==null?null:hit.object?.userData?.raidEntities?.[hit.instanceId]||null}
  presentCount(){return this.root.visible?this.displayCount:0}
  nextSplitZoom(entity){const members=entity?.clusterMembers||[];if(members.length<2)return this.lastZoom;
    for(let zoom=Math.max(this.lastZoom*1.2,this.lastZoom+.25);zoom<RAID_FORCE_DECLUSTER_ZOOM;zoom*=1.25){const worldPerPixel=this.lastWorldPerPixel*this.lastZoom/zoom;
      if(clusterRaids(members,{zoom,worldPerPixel}).length>1)return Math.min(RAID_FORCE_DECLUSTER_ZOOM,zoom*1.08)}return RAID_FORCE_DECLUSTER_ZOOM}
  diagnostics(){return{rawRaids:this.rawCount,displayedMarkers:this.displayCount,clusters:this.clusterCount,
    largestCluster:this.largestCluster,displayMode:this.iconMix>=.999?'BEACONS':this.iconMix<=.001?'BLIPS':'TRANSITION',
    beaconTextures:this.textureCache.size,forcedDecluster:this.lastZoom>=RAID_FORCE_DECLUSTER_ZOOM}}
  dispose(){this.parent.remove(this.root);for(const batch of this.batches.values()){batch.mesh.dispose();batch.material.dispose()}
    if(this.pickBatch){this.pickBatch.mesh.dispose();this.pickBatch.material.dispose()}for(const texture of this.textureCache.values())texture.dispose();
    this.blipTexture.dispose();this.haloTexture.dispose();this.geometry.dispose();this.batches.clear();this.textureCache.clear();this.instances.clear()}
}
