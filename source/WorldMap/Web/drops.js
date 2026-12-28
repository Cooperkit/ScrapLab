import {cameraWorldPerPixel} from './camera.js';
export const DROP_ICON_ZOOM = 1.45;
export const DROP_FORCE_DECLUSTER_ZOOM = 128;
export const EXPIRED_ICON_TINT_ALPHA = .35;
export const DROP_CLUSTER_SETTLE_MS = 180;
export const DROP_CLUSTER_SPLIT_MARGIN = .12;
export const DROP_CLUSTER_BANDS = Object.freeze([.45, 1, 2, 4, 8, 16, 32,
  64, 96, 128]);

const STATE_COLORS = {
  STANDARD: 0x5de8df,
  VALUABLE: 0xffc83d,
  EPIC: 0xe879f9,
  QUEST: 0xffdc62,
  EXPIRED: 0xff5a45,
  EXPIRING: 0xff9d35
};

const number = (value, fallback = 0) => Number.isFinite(+value) ? +value : fallback;
const clamp = (value, minimum, maximum) => Math.max(minimum,
  Math.min(maximum, value));
const safeText = value => String(value == null ? '' : value);
const dropData = entity => entity?.droppedItem || entity?.drop || {};
const membersOf = entity => entity?.clusterMembers?.length ?
  entity.clusterMembers : [entity];
const visualEntity = entity => entity?.representative || entity;

export function droppedItemRarityRank(entity) {
  const data = dropData(visualEntity(entity));
  if (data.questItem) return 9;
  if (safeText(data.limitedLoot).trim()) return 8;
  if (data.epic) return 7;
  const tier = safeText(data.valueTier).trim().toUpperCase();
  if (tier.includes('CRITICAL')) return 6;
  if (tier.includes('HIGH')) return 5;
  if (tier.includes('VALUABLE')) return 4;
  if (tier.includes('USEFUL')) return 3;
  if (tier.includes('STANDARD')) return 2;
  return 1;
}

export function droppedItemPriority(entity) {
  const source = visualEntity(entity), data = dropData(source);
  return {
    recoverable: data.expired ? 0 : 1,
    rarity: droppedItemRarityRank(source),
    score: number(data.valueScore),
    stableId: safeText(source?.stableId || entity?.stableId)
  };
}

export function compareDroppedItemPriority(left, right) {
  const a = droppedItemPriority(left), b = droppedItemPriority(right);
  return b.recoverable - a.recoverable || b.rarity - a.rarity ||
    a.stableId.localeCompare(b.stableId);
}

export function selectDroppedItemRepresentative(members) {
  return [...(members || [])].sort(compareDroppedItemPriority)[0] || null;
}

export function selectDroppedItemFanMembers(members, limit = 3) {
  const ordered = [...(members || [])].sort(compareDroppedItemPriority),
    selected = [], selectedIds = new Set(), types = new Set();
  for (const item of ordered) {
    const type = safeText(item?.uuid || item?.name).trim().toLowerCase();
    if (types.has(type)) continue;
    selected.push(item);
    selectedIds.add(item.stableId);
    types.add(type);
    if (selected.length >= limit) return selected;
  }
  for (const item of ordered) {
    if (selectedIds.has(item.stableId)) continue;
    selected.push(item);
    if (selected.length >= limit) break;
  }
  return selected;
}

export function droppedItemClusterBand(zoom, currentBand = null) {
  const value = Math.max(DROP_CLUSTER_BANDS[0], number(zoom, 1));
  if (value >= DROP_FORCE_DECLUSTER_ZOOM) return DROP_FORCE_DECLUSTER_ZOOM;
  if (currentBand == null || !DROP_CLUSTER_BANDS.includes(currentBand) ||
    currentBand === DROP_FORCE_DECLUSTER_ZOOM) {
    let initial = DROP_CLUSTER_BANDS[0];
    for (const band of DROP_CLUSTER_BANDS) {
      if (band >= DROP_FORCE_DECLUSTER_ZOOM || band > value) break;
      initial = band;
    }
    return initial;
  }
  let index = DROP_CLUSTER_BANDS.indexOf(currentBand);
  while (index + 1 < DROP_CLUSTER_BANDS.length - 1 &&
    value >= DROP_CLUSTER_BANDS[index + 1] *
      (1 + DROP_CLUSTER_SPLIT_MARGIN / 2)) index++;
  while (index > 0 && value < DROP_CLUSTER_BANDS[index] *
    (1 - DROP_CLUSTER_SPLIT_MARGIN / 2)) index--;
  return DROP_CLUSTER_BANDS[index];
}

export function droppedItemState(entity) {
  const source = visualEntity(entity), data = dropData(source),
    tier = safeText(data.valueTier).toUpperCase();
  let key;
  if (data.expired) key = 'EXPIRED';
  else if (data.questItem) key = 'QUEST';
  else if (data.epic || safeText(data.limitedLoot).trim()) key = 'EPIC';
  else if (number(data.remainingSeconds) > 0 &&
    number(data.remainingSeconds) <= 300) key = 'EXPIRING';
  else if (number(data.valueScore) >= 2500 ||
    /VALUABLE|HIGH|CRITICAL|RARE|EPIC|LEGENDARY|QUEST/.test(tier))
    key = 'VALUABLE';
  else key = 'STANDARD';
  return { key, color: STATE_COLORS[key] };
}

export function aggregateDroppedItem(entity) {
  const members = membersOf(entity);
  let quantity = 0;
  for (const member of members)
    quantity += Math.max(0, number(dropData(member).quantity, 1));
  return { members: members.length, quantity, state: droppedItemState(entity) };
}

export function droppedItemLod(zoom) {
  return number(zoom, 1) < DROP_ICON_ZOOM ? 'DOT' : 'ICON';
}

export function droppedItemPixelSize(zoom, clustered = false) {
  if (droppedItemLod(zoom) === 'DOT') return clustered ? 7 : 5;
  const progress = clamp(Math.log2(Math.max(DROP_ICON_ZOOM, number(zoom, 1)) /
    DROP_ICON_ZOOM) / Math.log2(8 / DROP_ICON_ZOOM), 0, 1);
  return 18 + progress * 10;
}

export function droppedItemWorldSize(worldPerPixel, zoom, clustered = false) {
  return clamp(Math.max(.001, number(worldPerPixel, 1)) *
    droppedItemPixelSize(zoom, clustered), .05, 400);
}

export function formatDroppedItemExpiry(entity) {
  const members = membersOf(entity);
  if (members.some(member => !!dropData(member).expired)) {
    if (members.length > 1 && members.some(member => !dropData(member).expired))
      return 'EXPIRED ITEM PRESENT';
    return members.length > 1 ? 'ALL ITEMS EXPIRED' : 'EXPIRED';
  }
  const remaining = members.map(member => number(dropData(member).remainingSeconds))
    .filter(value => value > 0).sort((left, right) => left - right)[0];
  if (!remaining) return 'NO EXPIRY RECORDED';
  let duration;
  if (remaining >= 86400) {
    const days = Math.floor(remaining / 86400), hours = Math.floor(
      (remaining % 86400) / 3600);
    duration = `${days}D${hours ? ` ${hours}H` : ''}`;
  } else if (remaining >= 3600) {
    const hours = Math.floor(remaining / 3600), minutes = Math.floor(
      (remaining % 3600) / 60);
    duration = `${hours}H${minutes ? ` ${minutes}M` : ''}`;
  } else if (remaining >= 60) duration = `${Math.floor(remaining / 60)}M`;
  else duration = `${Math.floor(remaining)}S`;
  return `${members.length > 1 ? 'NEXT EXPIRY' : 'EXPIRES IN'} ${duration}`;
}

export function droppedItemTooltip(entity) {
  const members = membersOf(entity), aggregate = aggregateDroppedItem(entity),
    clustered = members.length > 1, representative = visualEntity(entity),
    preview = selectDroppedItemFanMembers(members).map(member =>
      safeText(member?.name).trim() || 'Unknown Item'),
    types = new Set(members.map(member => safeText(member?.uuid || member?.name)
      .trim().toLowerCase()).filter(Boolean)), position = entity?.position || {},
    fallbackCellX = Math.floor(number(position.x) / 64),
    fallbackCellY = Math.floor(number(position.y) / 64);
  return {
    clustered,
    title: clustered ? 'DROPPED ITEM PILE' :
      (safeText(entity?.name).trim() || 'UNKNOWN DROPPED ITEM'),
    iconRef: safeText(representative?.iconRef),
    representativeName: safeText(representative?.name).trim(),
    previewNames: preview,
    additionalTypes: Math.max(0, types.size - preview.length),
    quantity: aggregate.quantity,
    stacks: aggregate.members,
    distinctTypes: Math.max(1, types.size),
    state: aggregate.state.key,
    expiry: formatDroppedItemExpiry(entity),
    cellX: clustered || !Number.isFinite(+entity?.cellX) ? fallbackCellX :
      +entity.cellX,
    cellY: clustered || !Number.isFinite(+entity?.cellY) ? fallbackCellY :
      +entity.cellY
  };
}

function stableHash(values) {
  let hash = 0x811c9dc5;
  for (const character of values.join('\u001f')) {
    hash ^= character.charCodeAt(0);
    hash = Math.imul(hash, 0x01000193);
  }
  return (hash >>> 0).toString(36);
}

function hierarchySignature(ordered) {
  return ordered.map(item => `${safeText(item.stableId)}\u001d` +
    `${number(item.position?.x)}\u001d${number(item.position?.y)}`)
    .join('\u001e');
}

function buildCompleteLinkHierarchy(ordered, existing = null) {
  const signature = hierarchySignature(ordered);
  if (existing?.signature === signature && existing?.count === ordered.length)
    return existing;
  const count = ordered.length, distances = Array.from({ length: count },
    () => new Float64Array(count));
  for (let left = 0; left < count; left++) for (let right = left + 1;
    right < count; right++) {
    const distance = Math.hypot(
      number(ordered[left].position?.x) - number(ordered[right].position?.x),
      number(ordered[left].position?.y) - number(ordered[right].position?.y));
    distances[left][right] = distance;
    distances[right][left] = distance;
  }
  let nodes = ordered.map((item, index) => ({ members: [index], diameter: 0,
    minimumCrossDistance: Infinity, left: null, right: null,
    key: safeText(item.stableId) }));
  while (nodes.length > 1) {
    let best = null;
    for (let left = 0; left < nodes.length; left++) for (let right = left + 1;
      right < nodes.length; right++) {
      const a = nodes[left], b = nodes[right];
      let maximumCrossDistance = 0, minimumCrossDistance = Infinity;
      for (const ai of a.members) for (const bi of b.members) {
        const distance = distances[ai][bi];
        maximumCrossDistance = Math.max(maximumCrossDistance, distance);
        minimumCrossDistance = Math.min(minimumCrossDistance, distance);
      }
      const diameter = Math.max(a.diameter, b.diameter,
        maximumCrossDistance), key = a.key < b.key ?
          `${a.key}\u001f${b.key}` : `${b.key}\u001f${a.key}`;
      if (!best || diameter < best.diameter - 1e-9 ||
        Math.abs(diameter - best.diameter) <= 1e-9 && key < best.key)
        best = { left, right, diameter, minimumCrossDistance, key };
    }
    const left = nodes[best.left], right = nodes[best.right], merged = {
      members: [...left.members, ...right.members].sort((a, b) => a - b),
      diameter: best.diameter,
      minimumCrossDistance: best.minimumCrossDistance,
      left,
      right,
      key: best.key
    };
    nodes = nodes.filter((_, index) => index !== best.left &&
      index !== best.right);
    nodes.push(merged);
  }
  return { signature, count, root: nodes[0] || null };
}

function samePreviousGroup(previousMembership, members, ordered) {
  if (!previousMembership?.get || members.length < 2) return false;
  const first = previousMembership.get(ordered[members[0]].stableId);
  return !!first && members.every(index =>
    previousMembership.get(ordered[index].stableId) === first);
}

function containsPoint(circle, point) {
  return !!circle && Math.hypot(point.x - circle.x, point.y - circle.y) <=
    circle.radius + Math.max(1e-7, circle.radius * 1e-9);
}

function pairCircle(left, right) {
  const x = (left.x + right.x) / 2, y = (left.y + right.y) / 2;
  return { x, y, radius: Math.hypot(left.x - right.x,
    left.y - right.y) / 2 };
}

function threePointCircle(a, b, c) {
  const candidates = [pairCircle(a, b), pairCircle(a, c), pairCircle(b, c)]
    .filter(circle => containsPoint(circle, a) && containsPoint(circle, b) &&
      containsPoint(circle, c));
  const determinant = 2 * (a.x * (b.y - c.y) + b.x * (c.y - a.y) +
    c.x * (a.y - b.y));
  if (Math.abs(determinant) > 1e-10) {
    const aa = a.x * a.x + a.y * a.y,
      bb = b.x * b.x + b.y * b.y,
      cc = c.x * c.x + c.y * c.y,
      x = (aa * (b.y - c.y) + bb * (c.y - a.y) +
        cc * (a.y - b.y)) / determinant,
      y = (aa * (c.x - b.x) + bb * (a.x - c.x) +
        cc * (b.x - a.x)) / determinant;
    candidates.push({ x, y, radius: Math.hypot(x - a.x, y - a.y) });
  }
  return candidates.sort((left, right) => left.radius - right.radius)[0] ||
    { x: a.x, y: a.y, radius: 0 };
}

function enclosingCircle(members) {
  const points = members.map(item => ({ x: number(item.position?.x),
    y: number(item.position?.y) }));
  let circle = null;
  for (let left = 0; left < points.length; left++) {
    const a = points[left];
    if (containsPoint(circle, a)) continue;
    circle = { x: a.x, y: a.y, radius: 0 };
    for (let right = 0; right < left; right++) {
      const b = points[right];
      if (containsPoint(circle, b)) continue;
      circle = pairCircle(a, b);
      for (let third = 0; third < right; third++) {
        const c = points[third];
        if (!containsPoint(circle, c)) circle = threePointCircle(a, b, c);
      }
    }
  }
  return circle || { x: 0, y: 0, radius: 0 };
}

function buildCluster(members, diameterWorld = 0) {
  const ordered = [...members].sort((left, right) =>
    safeText(left.stableId).localeCompare(safeText(right.stableId)));
  const representative = selectDroppedItemRepresentative(ordered),
    containsExpired = ordered.some(item => !!dropData(item).expired),
    allExpired = ordered.every(item => !!dropData(item).expired),
    centroid = ordered.reduce((result, item) => ({
      x: result.x + number(item.position?.x),
      y: result.y + number(item.position?.y),
      z: Math.max(result.z, number(item.position?.z))
    }), { x: 0, y: 0, z: -Infinity });
  centroid.x /= ordered.length;
  centroid.y /= ordered.length;
  if (!Number.isFinite(centroid.z)) centroid.z = 0;
  const envelope = enclosingCircle(ordered), centerMember = [...ordered].sort(
    (left, right) => Math.hypot(number(left.position?.x) - envelope.x,
      number(left.position?.y) - envelope.y) - Math.hypot(
      number(right.position?.x) - envelope.x,
      number(right.position?.y) - envelope.y) || safeText(left.stableId)
      .localeCompare(safeText(right.stableId)))[0], position = {
      x: envelope.x, y: envelope.y, z: centroid.z };
  const memberIds = ordered.map(item => safeText(item.stableId)),
    aggregateQuantity = ordered.reduce((total, item) => total +
      Math.max(0, number(dropData(item).quantity, 1)), 0);
  return {
    ...representative,
    stableId: `cluster:drops:${stableHash(memberIds)}:${ordered.length}`,
    name: 'Dropped Item Pile',
    position,
    centroid,
    anchorMemberId: centerMember.stableId,
    clusterRadiusWorld: envelope.radius,
    clusterDiameterWorld: diameterWorld,
    cellX: Math.floor(position.x / 64),
    cellY: Math.floor(position.y / 64),
    clusterMembers: ordered,
    clusterMemberIds: memberIds,
    representative,
    fanMembers: selectDroppedItemFanMembers(ordered),
    aggregateQuantity,
    containsExpired,
    allExpired,
    computedPriority: droppedItemPriority(representative),
    description: 'Stable dropped-item pile. Zoom in to inspect its members.'
  };
}

export function clusterDroppedItems(items, options = {}) {
  const zoom = Math.max(.01, number(options.zoom, 1)),
    worldPerPixel = Math.max(.000001, number(options.worldPerPixel, 1)),
    sensitivity = clamp(number(options.sensitivity, 1), .1, 1.8),
    iconScale = clamp(number(options.iconScale, 1), .75, 2),
    ordered = [...new Map((items || []).filter(Boolean).map(item =>
      [safeText(item.stableId), item])).values()].sort((left, right) =>
      safeText(left.stableId).localeCompare(safeText(right.stableId)));
  if (zoom >= DROP_FORCE_DECLUSTER_ZOOM || ordered.length < 2) {
    return { entities: ordered, membership: new Map(), clusterCount: 0,
      largestCluster: ordered.length ? 1 : 0,
      forcedDecluster: zoom >= DROP_FORCE_DECLUSTER_ZOOM,
      maxClusterRadiusPixels: 0, maxClusterDiameterPixels: 0,
      rejectedBridgeMerges: 0, hierarchy: options.hierarchy || null };
  }

  const markerSize = droppedItemPixelSize(zoom, false) * iconScale,
    iconReveal = Math.min(1, zoom / DROP_ICON_ZOOM), collisionRadius = Math.max(
      markerSize + 3 * sensitivity,
      (droppedItemPixelSize(DROP_ICON_ZOOM, false) * iconScale + 3) *
        iconReveal * sensitivity), densityRadius = Math.max(collisionRadius,
      18 * iconScale * sensitivity, markerSize * 1.25 * sensitivity,
      droppedItemPixelSize(DROP_ICON_ZOOM, false) * iconScale * 1.25 *
        iconReveal * sensitivity),
    collisionWorld = collisionRadius * worldPerPixel,
    densityWorld = densityRadius * worldPerPixel,
    hierarchy = buildCompleteLinkHierarchy(ordered, options.hierarchy),
    accepted = [];
  let rejectedBridgeMerges = 0;
  const visit = node => {
    if (!node) return;
    if (node.members.length === 1) {
      accepted.push(node);
      return;
    }
    const retained = samePreviousGroup(options.previousMembership,
      node.members, ordered), hysteresis = retained ?
        1 + DROP_CLUSTER_SPLIT_MARGIN : 1, limit =
          (node.members.length >= 3 ? densityWorld : collisionWorld) *
            hysteresis;
    if (node.diameter <= limit + 1e-9) {
      accepted.push(node);
      return;
    }
    if (node.members.length >= 3 &&
      node.minimumCrossDistance <= densityWorld * hysteresis + 1e-9)
      rejectedBridgeMerges++;
    visit(node.left);
    visit(node.right);
  };
  visit(hierarchy.root);
  const entities = [], membership = new Map();
  let clusterCount = 0, largestCluster = ordered.length ? 1 : 0,
    maxClusterRadiusPixels = 0, maxClusterDiameterPixels = 0;
  for (const node of accepted) {
    const members = node.members.map(index => ordered[index]);
    if (members.length === 1) {
      entities.push(members[0]);
      continue;
    }
    const cluster = buildCluster(members, node.diameter);
    entities.push(cluster);
    clusterCount++;
    largestCluster = Math.max(largestCluster, members.length);
    for (const member of members) membership.set(member.stableId, cluster.stableId);
    maxClusterRadiusPixels = Math.max(maxClusterRadiusPixels,
      cluster.clusterRadiusWorld / worldPerPixel);
    maxClusterDiameterPixels = Math.max(maxClusterDiameterPixels,
      cluster.clusterDiameterWorld / worldPerPixel);
  }
  entities.sort(compareDroppedItemPriority);
  return { entities, membership, clusterCount, largestCluster,
    forcedDecluster: false, maxClusterRadiusPixels,
    maxClusterDiameterPixels, rejectedBridgeMerges, hierarchy };
}

export function nextDroppedItemSplitZoom(entity, currentZoom, currentWorldPerPixel,
  currentBand = null, options = {}) {
  const members = membersOf(entity);
  if (members.length < 2) return clamp(number(currentZoom, 1),
    .01, DROP_FORCE_DECLUSTER_ZOOM);
  const startZoom = Math.max(.01, number(currentZoom, 1)),
    startWorldPerPixel = Math.max(.000001, number(currentWorldPerPixel, 1)),
    previousMembership = new Map(members.map(member =>
      [member.stableId, entity.stableId])), activeBand = currentBand ??
        droppedItemClusterBand(startZoom), activeIndex = Math.max(0,
          DROP_CLUSTER_BANDS.indexOf(activeBand));
  for (let index = activeIndex + 1; index < DROP_CLUSTER_BANDS.length; index++) {
    const band = DROP_CLUSTER_BANDS[index];
    if (band >= DROP_FORCE_DECLUSTER_ZOOM) return DROP_FORCE_DECLUSTER_ZOOM;
    const result = clusterDroppedItems(members, { zoom: band,
      worldPerPixel: startWorldPerPixel * startZoom / band,
      previousMembership, sensitivity: options.sensitivity,
      iconScale: options.iconScale });
    if (result.entities.length > 1)
      return Math.min(DROP_FORCE_DECLUSTER_ZOOM,
        band * (1 + DROP_CLUSTER_SPLIT_MARGIN / 2) + .001);
  }
  return DROP_FORCE_DECLUSTER_ZOOM;
}

export class DroppedItemOverlapCycler {
  constructor() { this.reset(); }

  reset() {
    this.x = NaN;
    this.y = NaN;
    this.zoom = NaN;
    this.signature = '';
    this.index = -1;
    this.time = -Infinity;
  }

  choose(entities, options = {}) {
    const ordered = [...new Map((entities || []).filter(Boolean).map(entity =>
      [safeText(entity.stableId), entity])).values()].sort(
        compareDroppedItemPriority);
    if (!ordered.length) { this.reset(); return null; }
    const x = number(options.x), y = number(options.y),
      zoom = number(options.zoom, 1), now = number(options.now,
        typeof performance === 'undefined' ? Date.now() : performance.now()),
      signature = ordered.map(entity => entity.stableId).join('\u001f'),
      continuing = zoom >= DROP_FORCE_DECLUSTER_ZOOM && ordered.length > 1 &&
        Math.hypot(x - this.x, y - this.y) <= 8 && now - this.time <= 1200 &&
        Math.abs(zoom - this.zoom) < 1e-9 && signature === this.signature;
    this.index = continuing ? (this.index + 1) % ordered.length : 0;
    this.x = x;
    this.y = y;
    this.zoom = zoom;
    this.signature = signature;
    this.time = now;
    return ordered[this.index];
  }
}

function canvasTexture(THREE, width, height, draw) {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const context = canvas.getContext('2d');
  draw(context, canvas);
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.needsUpdate = true;
  return { texture, canvas, context };
}

function colorCss(hex, alpha = 1) {
  const value = Number(hex), red = value >> 16 & 255,
    green = value >> 8 & 255, blue = value & 255;
  return alpha >= 1 ? `rgb(${red},${green},${blue})` :
    `rgba(${red},${green},${blue},${alpha})`;
}

function initialFor(entity) {
  const text = safeText(visualEntity(entity)?.name).trim();
  return (text[0] || '?').toUpperCase();
}

function drawFallbackIcon(context, entity, color) {
  context.beginPath();
  context.arc(64, 64, 42, 0, Math.PI * 2);
  context.fillStyle = 'rgba(7,16,19,.9)';
  context.fill();
  context.lineWidth = 3;
  context.strokeStyle = colorCss(color, .82);
  context.stroke();
  context.fillStyle = '#eafcff';
  context.font = '700 48px Bahnschrift, sans-serif';
  context.textAlign = 'center';
  context.textBaseline = 'middle';
  context.fillText(initialFor(entity), 64, 65);
}

function applyExpiredWash(context) {
  context.save();
  context.globalCompositeOperation = 'source-atop';
  context.fillStyle = `rgba(255,38,34,${EXPIRED_ICON_TINT_ALPHA})`;
  context.fillRect(0, 0, 128, 128);
  context.restore();
}

function makeIconTexture(THREE, entity) {
  const source = visualEntity(entity), state = droppedItemState(source),
    expired = !!dropData(source).expired, result = canvasTexture(THREE,
      128, 128, context => {
        context.clearRect(0, 0, 128, 128);
        drawFallbackIcon(context, source, state.color);
        if (expired) applyExpiredWash(context);
      }), iconRef = safeText(source?.iconRef);
  if (iconRef && typeof Image !== 'undefined') {
    const image = new Image();
    image.onload = () => {
      const context = result.context;
      context.clearRect(0, 0, 128, 128);
      context.save();
      context.shadowColor = colorCss(expired ? STATE_COLORS.EXPIRED :
        state.color, .68);
      context.shadowBlur = 7;
      context.shadowOffsetX = 0;
      context.shadowOffsetY = 2;
      context.drawImage(image, 12, 12, 104, 104);
      context.restore();
      if (expired) applyExpiredWash(context);
      result.texture.needsUpdate = true;
    };
    image.src = iconRef;
  }
  return result.texture;
}

function makeDotTexture(THREE, color) {
  return canvasTexture(THREE, 64, 64, context => {
    const glow = context.createRadialGradient(32, 32, 4, 32, 32, 30);
    glow.addColorStop(0, colorCss(color, 1));
    glow.addColorStop(.38, colorCss(color, .95));
    glow.addColorStop(.62, colorCss(color, .34));
    glow.addColorStop(1, colorCss(color, 0));
    context.fillStyle = glow;
    context.fillRect(0, 0, 64, 64);
    context.beginPath();
    context.arc(32, 32, 12, 0, Math.PI * 2);
    context.fillStyle = colorCss(color);
    context.fill();
    context.lineWidth = 4;
    context.strokeStyle = 'rgba(5,15,18,.9)';
    context.stroke();
  }).texture;
}

function makeHaloTexture(THREE, color) {
  return canvasTexture(THREE, 64, 64, context => {
    const glow = context.createRadialGradient(32, 32, 7, 32, 32, 31);
    glow.addColorStop(0, colorCss(color, .46));
    glow.addColorStop(.45, colorCss(color, .24));
    glow.addColorStop(1, colorCss(color, 0));
    context.fillStyle = glow;
    context.fillRect(0, 0, 64, 64);
  }).texture;
}

function disposeRecord(record) {
  if (!record) return;
  record.group?.parent?.remove(record.group);
  for (const dot of record.dots || [record.dot]) dot?.material?.dispose?.();
  record.halo?.material?.dispose?.();
  for (const icon of record.icons || [record.icon]) icon?.material?.dispose?.();
  record.hit?.material?.dispose?.();
}

export class DroppedItemSystem {
  constructor(THREE, parent, terrain, status) {
    this.THREE = THREE;
    this.terrain = terrain;
    this.status = status || (() => {});
    this.root = new THREE.Group();
    this.root.name = 'Adaptive dropped item markers';
    parent.add(this.root);
    this.records = new Map();
    this.retiringRecords = new Set();
    this.iconTextureCache = new Map();
    this.dotTextureCache = new Map();
    this.haloTextureCache = new Map();
    this.visibleEntities = [];
    this.clusterMembership = new Map();
    this.clusterHierarchy = null;
    this.overlapCycler = new DroppedItemOverlapCycler();
    this.hoveredId = '';
    this.selectedId = '';
    this.lastWorldPerPixel = 1;
    this.lastZoom = 1;
    this.clusterSensitivity = 1;
    this.iconScale = 1;
    this.reducedMotion = false;
    this.lastAnimationTime = 0;
    this.activeClusterBand = null;
    this.pendingClusterBand = null;
    this.lastZoomActivity = -Infinity;
    this.stats = { icons: 0, dots: 0, clusters: 0,
      rawPickupCount: 0, displayedMarkerCount: 0, visibleMarkerCount: 0,
      largestCluster: 0,
      overlapCycleCandidateCount: 0, forcedDecluster: false,
      clusterBand: 0, pendingClusterBand: 0, settling: false,
      maxClusterRadiusPixels: 0, maxClusterDiameterPixels: 0,
      rejectedBridgeMerges: 0,
      threeDimensionalVisuals: 0 };
  }

  anchorFor(entity) {
    if(this.camera?.isPerspectiveCamera)return new this.THREE.Vector3(number(entity.position.x),number(entity.position.z),-number(entity.position.y));
    const height = number(this.terrain?.heightAt?.(
        entity.position.x, entity.position.y), entity.position.z);
    return new this.THREE.Vector3(number(entity.position.x),
      Math.max(number(entity.position.z), height) + .08,
      -number(entity.position.y));
  }

  textureFor(cache, key, color, factory) {
    if (!cache.has(key)) cache.set(key, factory(this.THREE, color));
    return cache.get(key);
  }

  noteZoomActivity(now = null) {
    this.lastZoomActivity = number(now,
      typeof performance === 'undefined' ? Date.now() : performance.now());
  }

  // The app passes the immutable membership array of one save publication.
  // Always run the band/settling state machine, including the split margin.
  // Two evaluations can differ for the same zoom while membership settles.
  stableCluster(items, snapshot, band, worldPerPixel) {
    const previous = this.clusterMembership, cached = this.lastCluster;
    if (snapshot && cached?.snapshot === snapshot && cached.band === band &&
        cached.worldPerPixel === worldPerPixel && cached.sensitivity === this.clusterSensitivity &&
        cached.iconScale === this.iconScale && cached.result.membership === previous &&
        cached.items.length === items.length) {
      let i=0;
      while (i<items.length && items[i]===cached.items[i]) i++;
      if (i===items.length) return cached.result;
    }
    this.lastCluster = null;
    const result = clusterDroppedItems(items, { zoom: band, worldPerPixel,
      previousMembership: previous, sensitivity: this.clusterSensitivity,
      iconScale: this.iconScale, hierarchy: this.clusterHierarchy });
    if (snapshot && previous.size === result.membership.size) {
      for (const [id, group] of result.membership)
        if (previous.get(id) !== group) return result;
      this.lastCluster = {snapshot, items:items.slice(), band, worldPerPixel,
        sensitivity:this.clusterSensitivity, iconScale:this.iconScale, result};
    }
    return result;
  }

  cluster(items, options = {}) {
    const zoom = Math.max(.01, number(options.zoom, 1)), now = number(
      options.now, typeof performance === 'undefined' ? Date.now() :
        performance.now()), sensitivity = clamp(number(options.sensitivity,
          this.clusterSensitivity), .1, 1.8), iconScale = clamp(number(
          options.iconScale, this.iconScale), .75, 2), tuningChanged =
            Math.abs(sensitivity - this.clusterSensitivity) > 1e-9 ||
            Math.abs(iconScale - this.iconScale) > 1e-9, targetBand = droppedItemClusterBand(zoom,
          this.activeClusterBand), forcedBoundary = zoom >=
            DROP_FORCE_DECLUSTER_ZOOM || this.activeClusterBand ===
              DROP_FORCE_DECLUSTER_ZOOM;
    if (tuningChanged) this.clusterMembership = new Map();
    this.clusterSensitivity = sensitivity;
    this.iconScale = iconScale;
    if (this.activeClusterBand == null || forcedBoundary) {
      this.activeClusterBand = targetBand;
      this.pendingClusterBand = null;
    } else if (targetBand !== this.activeClusterBand) {
      this.pendingClusterBand = targetBand;
      if (now - this.lastZoomActivity >= DROP_CLUSTER_SETTLE_MS) {
        this.activeClusterBand = targetBand;
        this.pendingClusterBand = null;
      }
    } else this.pendingClusterBand = null;
    const band = this.activeClusterBand, referenceWorldPerPixel = Math.max(
      .000001, number(options.worldPerPixel, 1) * zoom / band), result =
      this.stableCluster(items || [], options.snapshot, band, referenceWorldPerPixel);
    this.clusterHierarchy = result.hierarchy || this.clusterHierarchy;
    this.clusterMembership = result.membership;
    this.stats.rawPickupCount = (items || []).length;
    this.stats.displayedMarkerCount = result.entities.length;
    this.stats.clusters = result.clusterCount;
    this.stats.largestCluster = result.largestCluster;
    this.stats.forcedDecluster = result.forcedDecluster;
    this.stats.clusterBand = band;
    this.stats.pendingClusterBand = this.pendingClusterBand || 0;
    this.stats.settling = this.pendingClusterBand != null;
    this.stats.maxClusterRadiusPixels = result.maxClusterRadiusPixels || 0;
    this.stats.maxClusterDiameterPixels = result.maxClusterDiameterPixels || 0;
    this.stats.rejectedBridgeMerges = result.rejectedBridgeMerges || 0;
    return result.entities;
  }

  nextSplitZoom(entity) {
    return nextDroppedItemSplitZoom(entity, this.lastZoom,
      this.lastWorldPerPixel, this.activeClusterBand, {
        sensitivity: this.clusterSensitivity, iconScale: this.iconScale });
  }

  update(renderList, options = {}) {
    this.camera=options.camera;this.viewportHeight=options.viewportHeight;
    const visible = options.visible !== false;
    this.visibleEntities = visible ? renderList : [];
    this.lastWorldPerPixel = Math.max(.001, number(options.worldPerPixel, 1));
    this.lastZoom = Math.max(.01, number(options.zoom, 1));
    this.iconScale = clamp(number(options.iconScale, this.iconScale), .75, 2);
    this.reducedMotion = !!options.reducedMotion;
    this.root.visible = visible && renderList.length > 0;
    this.reconcile(this.visibleEntities);
    const dotMode = droppedItemLod(this.lastZoom) === 'DOT';
    this.stats.icons = dotMode ? 0 : this.visibleEntities.length;
    this.stats.dots = dotMode ? this.visibleEntities.length : 0;
    this.stats.visibleMarkerCount = this.visibleEntities.length;
  }

  reconcile(renderList) {
    const wanted = new Set(renderList.map(entity => entity.stableId)),
      dotMode = droppedItemLod(this.lastZoom) === 'DOT',
      priorityOrder = [...renderList].sort(compareDroppedItemPriority),
      baseOrders = new Map(priorityOrder.map((entity, index) =>
        [entity.stableId, 1200 + (priorityOrder.length - index) * 8])),
      retire = record => {
        if (this.reducedMotion) disposeRecord(record);
        else {
          record.retiring = true;
          record.hit.visible = false;
          this.retiringRecords.add(record);
        }
      };
    for (const [id, record] of this.records) {
      if (wanted.has(id)) continue;
      this.records.delete(id);
      retire(record);
    }
    for (const entity of renderList) {
      const clustered = membersOf(entity).length > 1,
        source = visualEntity(entity), state = droppedItemState(source),
        warning =
          !!entity.containsExpired && !entity.allExpired,
        haloState = warning ? { key: 'EXPIRED', color: STATE_COLORS.EXPIRED } :
          state, fanMembers = clustered ?
            (entity.fanMembers || selectDroppedItemFanMembers(membersOf(entity))) :
            [source];
      let record = this.records.get(entity.stableId);
      // A single iconRef can be a long inline image. Keep the original
      // fields and compare the ordered fan directly, even on in-place edits.
      let reuse = record && record.haloKey === haloState.key &&
        record.appearance.length === fanMembers.length;
      for (let i = 0; reuse && i < fanMembers.length; i++) {
        const item = fanMembers[i], old = record.appearance[i];
        reuse = old.uuid === item?.uuid && old.icon === item?.iconRef &&
          old.state === droppedItemState(item).key && old.initial === initialFor(item) &&
          old.expired === !!dropData(item).expired && old.rank === droppedItemRarityRank(item);
      }
      if (!reuse) {
        const appearance = fanMembers.map(item => ({
          uuid: item?.uuid, icon: item?.iconRef, initial: initialFor(item),
          rank: droppedItemRarityRank(item), state: droppedItemState(item).key,
          expired: !!dropData(item).expired
        }));
        const iconKeys = appearance.map(a =>
          `${a.uuid || ''}|${a.icon || ''}|${a.initial}|R${a.rank}|${a.state}|${a.expired ? 'EXPIRED' : 'ACTIVE'}`);
        if (record) {
          this.records.delete(entity.stableId);
          retire(record);
        }
        for (let index = 0; index < fanMembers.length; index++) {
          if (!this.iconTextureCache.has(iconKeys[index]))
            this.iconTextureCache.set(iconKeys[index], makeIconTexture(
              this.THREE, fanMembers[index]));
        }
        const haloTexture = this.textureFor(
            this.haloTextureCache, haloState.key, haloState.color,
            makeHaloTexture), group = new this.THREE.Group(), halo =
          new this.THREE.Sprite(new this.THREE.SpriteMaterial({ map: haloTexture,
            transparent: true, opacity: .18, depthTest: false,
            depthWrite: false })), icons = iconKeys.map(key =>
              new this.THREE.Sprite(new this.THREE.SpriteMaterial({
                map: this.iconTextureCache.get(key), transparent: true,
                depthTest: false, depthWrite: false }))), dots =
          fanMembers.map(item => {
            const itemState = droppedItemState(item), texture = this.textureFor(
              this.dotTextureCache, itemState.key, itemState.color,
              makeDotTexture);
            return new this.THREE.Sprite(new this.THREE.SpriteMaterial({
              map: texture, transparent: true, depthTest: false,
              depthWrite: false }));
          }), hit =
          new this.THREE.Sprite(new this.THREE.SpriteMaterial({ color: 0xffffff,
            transparent: true, opacity: 0, depthTest: false,
            depthWrite: false }));
        for (const dot of dots)
          dot.userData = { dropEntity: entity, dropRole: 'DOT' };
        for (const icon of icons)
          icon.userData = { dropEntity: entity, dropRole: 'ICON' };
        hit.userData = { dropEntity: entity, dropRole: 'HIT_TARGET' };
        group.add(halo, ...icons.slice(1), icons[0], ...dots, hit);
        this.root.add(group);
        record = { group, dots, dot: dots[0], halo, icons, icon: icons[0],
          hit, entity, appearance, haloKey: haloState.key,
          clustered, warning, hoverMix: 0, baseSize: 1, dotMode,
          baseRenderOrder: 1200, transitionMix: this.reducedMotion ? 1 : 0,
          retiring: false };
        this.records.set(entity.stableId, record);
      }
      record.entity = entity;
      record.clustered = clustered;
      record.warning = warning;
      record.dotMode = dotMode;
      record.baseRenderOrder = baseOrders.get(entity.stableId) || 1200;
      record.retiring = false;
      for (const dot of record.dots) dot.userData.dropEntity = entity;
      for (const icon of record.icons) icon.userData.dropEntity = entity;
      record.hit.userData.dropEntity = entity;
      record.hit.visible = true;
      record.group.position.copy(this.anchorFor(entity));
      const pixelScale=cameraWorldPerPixel(this.camera,record.group.position,this.viewportHeight,this.lastWorldPerPixel);
      record.baseSize = droppedItemWorldSize(pixelScale,
        this.lastZoom, clustered) * this.iconScale;
      record.hitSize = pixelScale * Math.max(16,
        droppedItemPixelSize(this.lastZoom, clustered) * this.iconScale + 8);
      for (const dot of record.dots) dot.visible = dotMode;
      for (const icon of record.icons) icon.visible = !dotMode;
      record.halo.visible = !dotMode || warning;
      this.applyPresentation(record, this.reducedMotion);
    }
  }

  isSelected(record) {
    return record.entity?.stableId === this.selectedId ||
      record.entity?.clusterMemberIds?.includes?.(this.selectedId);
  }

  applyPresentation(record, immediate = false) {
    const hovered = !record.retiring &&
      record.entity?.stableId === this.hoveredId,
      selected = !record.retiring && this.isSelected(record),
      target = hovered ? 1 : 0;
    if (immediate) record.hoverMix = target;
    const emphasis = 1 + record.hoverMix * .18 + (selected ? .08 : 0),
      size = record.baseSize * emphasis,
      interactionBoost = hovered ? 20000 : selected ? 10000 : 0,
      order = record.baseRenderOrder + interactionBoost,
      mix = clamp(number(record.transitionMix, 1), 0, 1), count =
        record.icons.length;
    for (let index = 0; index < record.icons.length; index++) {
      const icon = record.icons[index], front = index === 0,
        factor = count === 1 ? 1 : front ? .76 : .66,
        x = count === 1 ? 0 : count === 2 ? (front ? .11 : -.15) :
          front ? 0 : index === 1 ? -.19 : .19,
        z = count === 1 ? 0 : count === 2 ? (front ? .05 : -.09) :
          front ? .08 : -.12;
      if(this.camera?.isPerspectiveCamera)icon.position.set(size*x,-size*z,0).applyQuaternion(this.camera.quaternion);else icon.position.set(size * x, 0, size * z);
      icon.scale.set(size * factor, size * factor, 1);
      icon.renderOrder = order + (front ? 3 : index);
      icon.material.opacity = mix;
    }
    for (let index = 0; index < record.dots.length; index++) {
      const dot = record.dots[index], factor = count === 1 ? 1 :
        count === 2 ? .62 : .56, x = count === 1 ? 0 : count === 2 ?
          (index ? .19 : -.19) : index === 0 ? 0 : index === 1 ? -.22 : .22,
        z = count === 1 ? 0 : count === 2 ? 0 : index === 0 ? .22 : -.15;
      if(this.camera?.isPerspectiveCamera)dot.position.set(size*x,-size*z,0).applyQuaternion(this.camera.quaternion);else dot.position.set(size * x, 0, size * z);
      dot.scale.set(size * factor, size * factor, 1);
      dot.renderOrder = order + index;
      dot.material.opacity = (.78 + record.hoverMix * .22) * mix;
    }
    record.halo.scale.set(size * (record.warning ? 1.68 : 1.46),
      size * (record.warning ? 1.68 : 1.46), 1);
    record.hit.scale.set(Math.max(record.hitSize, size),
      Math.max(record.hitSize, size), 1);
    record.halo.renderOrder = order - 1;
    record.hit.renderOrder = order + 1;
    record.halo.material.opacity = ((record.warning ? .28 : .14) +
      record.hoverMix * .42 + (selected ? .15 : 0)) * mix;
  }

  setHovered(stableId) {
    this.hoveredId = safeText(stableId);
    if (this.reducedMotion)
      for (const record of this.records.values())
        this.applyPresentation(record, true);
  }

  setSelected(stableId) {
    this.selectedId = safeText(stableId);
    for (const record of this.records.values())
      this.applyPresentation(record, this.reducedMotion);
  }

  animate(now, reducedMotion = this.reducedMotion) {
    const elapsed = this.lastAnimationTime ? Math.min(50,
      Math.max(0, number(now) - this.lastAnimationTime)) : 16;
    this.lastAnimationTime = number(now);
    const step = reducedMotion ? 1 : 1 - Math.exp(-elapsed / 70),
      transitionStep = reducedMotion ? 1 : 1 - Math.exp(-elapsed / 85);
    for (const record of this.records.values()) {
      const target = record.entity?.stableId === this.hoveredId ? 1 : 0;
      record.hoverMix += (target - record.hoverMix) * step;
      if (Math.abs(target - record.hoverMix) < .001) record.hoverMix = target;
      record.transitionMix += (1 - record.transitionMix) * transitionStep;
      if (record.transitionMix > .999) record.transitionMix = 1;
      this.applyPresentation(record, false);
    }
    for (const record of [...this.retiringRecords]) {
      record.transitionMix += (0 - record.transitionMix) * transitionStep;
      this.applyPresentation(record, false);
      if (record.transitionMix < .01) {
        disposeRecord(record);
        this.retiringRecords.delete(record);
      }
    }
    return this.pendingClusterBand != null && number(now) -
      this.lastZoomActivity >= DROP_CLUSTER_SETTLE_MS;
  }

  pickables() {
    if (!this.root.visible) return [];
    return [...this.records.values()].map(record => record.hit);
  }

  entityAt(hit) { return hit?.object?.userData?.dropEntity || null; }

  hitInfo(hits) {
    const entities = [...new Map((hits || []).map(hit => this.entityAt(hit))
      .filter(Boolean).map(entity => [entity.stableId, entity])).values()]
      .sort(compareDroppedItemPriority);
    this.stats.overlapCycleCandidateCount = entities.length;
    return { entities, top: entities[0] || null, count: entities.length };
  }

  cycleHit(hits, options) {
    const info = this.hitInfo(hits);
    return this.overlapCycler.choose(info.entities, options);
  }

  resetCycle() {
    this.overlapCycler.reset();
    this.stats.overlapCycleCandidateCount = 0;
  }

  presentCount() { return this.root.visible ? this.visibleEntities.length : 0; }

  diagnostics() {
    return { ...this.stats, lod: droppedItemLod(this.lastZoom),
      clusterSensitivity: this.clusterSensitivity,
      iconScale: this.iconScale,
      cachedIconTextures: this.iconTextureCache.size,
      cachedDotTextures: this.dotTextureCache.size,
      cachedHaloTextures: this.haloTextureCache.size,
      visible: this.root.visible };
  }

  dispose() {
    for (const record of this.records.values()) disposeRecord(record);
    this.records.clear();
    for (const record of this.retiringRecords) disposeRecord(record);
    this.retiringRecords.clear();
    for (const cache of [this.iconTextureCache, this.dotTextureCache,
      this.haloTextureCache]) {
      for (const texture of cache.values()) texture.dispose?.();
      cache.clear();
    }
    this.overlapCycler.reset();
    this.clusterHierarchy = this.lastCluster = null;
    this.root.parent?.remove(this.root);
  }
}
