import {filterPlacementDraw,placementPointInSphere} from './placement-rays.js';
import {TransparentDetailDraws} from './asset-batching.js';
// Render-only instancing/multi-draw facades. Sources remain the owners of streaming,
// picking, decals and materials; they are never replaced in the stored scene.
const DEFAULTS = { maxBytes: 192 * 1024 * 1024, maxSources: 40000, maxInstances: 250000,
  maxGroups: 2048, maxGeometryVertices: 262144, maxGeometryIndices: 786432,
  stableDelay: 180, workMs: 4, streamingThreshold: 2500, streamingStep: 3000, streamingStages: 3 };
const pause = () => new Promise(resolve => setTimeout(resolve, 0));
const now = () => performance.now();
const effectiveVisible = object => { for (let p = object; p; p = p.parent) if (!p.visible) return false; return true; };
const identity = matrix => {
  const e = matrix?.elements;
  return !!e && e[0] === 1 && e[5] === 1 && e[10] === 1 && e[15] === 1 &&
    e[1] === 0 && e[2] === 0 && e[3] === 0 && e[4] === 0 && e[6] === 0 && e[7] === 0 &&
    e[8] === 0 && e[9] === 0 && e[11] === 0 && e[12] === 0 && e[13] === 0 && e[14] === 0;
};
const sameArray = (a, b) => a.length === b.length && a.every((value, i) => value === b[i]);
const DEPTH_ROWS = [2, 6, 10, 14, 3, 7, 11, 15];
const transformWatches = new WeakMap();

// Keep the callbacks on a long-lived facade outside prepare(). Its traversal
// callback and checkpoints close over a full mesh list and the staged changes.
// Sharing their lexical environment with even one surviving draw hook pins
// every retired chunk's textures and projected geometry from that build.
function colorTexture() { return this._colorsTexture; }
// Only r185's secondary refraction cull calls this. These facades have
// placeholder bounding spheres and per-view command buffers. Use the live
// members' identity-space bounds. Never rewrite or reorder the main draw.
export function waterBatchTest(owner) {
  return frustum=>{
    const rows=owner.ordered||owner.records;
    for(let i=0;i<rows.length;i++){
      const r=rows[i];
      if(!r?.pass)continue;
      const m=r.source;
      if(!m?.frustumCulled||!r.sphere||frustum.intersectsSphere(r.sphere)&&
         (!m.scraplabFrustumTest||m.scraplabFrustumTest(frustum)))return true;
    }
    return false;
  };
}
function installCommandWriter(T, batchRecord) {
  const { batch, owners } = batchRecord;
  batch.setCustomSort(list => list.sort((a, b) => {
    const x = owners[a.index], y = owners[b.index];
    return x.record.z - y.record.z || x.record.source.id - y.record.source.id || x.instance - y.instance;
  }));
  const nativeBefore = batch.onBeforeRender;
  const orderedCommands=T.REVISION==='185';
  batch.onBeforeRender = function (...args) {
    if(!batchRecord.dirty)return;
    if(!orderedCommands||!writeSourceCommands(batchRecord,this,batchRecord.records,false))
      nativeBefore.apply(this,args);
    batchRecord.dirty=false;
  };
}

// The prepared roots submit opaque records independently of their source
// parents. Bound the remaining fixed children after the swap. Include hidden
// families so a layer change is safe. A tile's footprint alone would miss
// large props and decals that extend into the view from across the border.
function remainingBounds(T, group, cache, epoch) {
  const rows = group.children, count = rows.length;
  if (!count || group.matrixAutoUpdate || group.matrixWorldNeedsUpdate ||
      !identity(group.matrix) || !identity(group.matrixWorld)) return null;
  const revision = group.scraplabDrawRevision ??= 0;
  const prior = cache.get(rows);
  if (prior && prior.epoch === epoch && prior.revision === revision && prior.count === count) return prior.box;
  const entry = {epoch, revision, count, box: null};
  cache.set(rows, entry);
  const union = new T.Box3(), extent = new T.Box3();
  for (const mesh of rows) {
    const d = mesh.userData;
    if (!mesh.isMesh || mesh.matrixAutoUpdate || mesh.children.length || !mesh.frustumCulled ||
        !identity(mesh.matrix) || !identity(mesh.matrixWorld) ||
        !(d.assetStaticPlacement || d.assetDecal || d.assetFixedProxy || d.assetDecalProxy)) return null;
    const sphere = mesh.boundingSphere === undefined ? mesh.geometry?.boundingSphere : mesh.boundingSphere;
    // An uninitialized sphere may become available after Three's first pass.
    if (!sphere) { cache.delete(rows); return null; }
    const {x, y, z} = sphere.center;
    if (!Number.isFinite(x + y + z + sphere.radius) || sphere.radius < 0) return null;
    union.union(sphere.getBoundingBox(extent));
  }
  entry.box = union.expandByScalar(1e-6);
  return entry.box;
}

// Only the owner-published, immutable models can reuse culling commands.
// Keep the same double precision planes, sphere equation and source order as
// Frustum.intersectsSphere. A packed test avoids chasing Object3D properties
// for every unchanged part on a lateral pan, including hidden edge chunks.
function recull(state, p, depthChanged) {
  const {spheres, flags, points} = state.packed;
  const edge = state.edgePlanes, limit = state.edgeLength;
  const matrix = p.projection.elements;
  const classification = state.frustumState;
  for (let i = 0, offset = 0; i < flags.length; i++, offset += 4) {
    const old = flags[i];
    if (!(old & 1)) continue;
    let pass = classification !== -1, cut = (old & 8) !== 0;
    if (classification === 0) {
      const x = spheres[offset], y = spheres[offset+1], z = spheres[offset+2], min = -spheres[offset+3];
      for (let j = 0; j < limit; j += 4) {
        const distance = edge[j]*x + edge[j+1]*y + edge[j+2]*z + edge[j+3];
        if (distance < min) { pass = false; break; }
        if (distance < -min) cut = true;
      }
    }
    if (pass && classification===0 && cut && (old & 12)) {
      let check = true;
      if (old & 4) {
        // A real member centre was certified inside this source sphere
        // when it became immutable. Planes omitted here already contain
        // the entire parent. A centre inside every remaining half-space
        // passes the exact box test, including mirrored or sheared parts.
        // Otherwise let the original method check the corners and peers.
        const at = i * 3;
        const x = points[at], y = points[at+1], z = points[at+2];
        check = false;
        for(let j = 0; j < limit; j += 4) {
          if (edge[j]*x + edge[j+1]*y + edge[j+2]*z + edge[j+3] < 0) { check = true; break; }
        }
      }
      if (check) pass = state.records[i].source.scraplabFrustumTest(p.frustum);
    }
    const changed = pass !== !!(old & 2);
    if (pass && (changed || depthChanged)) {
      // Match Vector3.applyMatrix4 including reciprocal then multiply. A
      // camera orbit changes depth even if every visibility bit stays set.
      const x = spheres[offset], y = spheres[offset+1], z = spheres[offset+2];
      const w = 1 / (matrix[3]*x + matrix[7]*y + matrix[11]*z + matrix[15]);
      state.records[i].z = (matrix[2]*x + matrix[6]*y + matrix[10]*z + matrix[14])*w;
    }
    if (!changed) continue;
    const r = state.records[i], b = r.batchRecord;
    if (!b.instanced) for (const id of r.ids) b.batch.setVisibleAt(id, pass);
    if (pass) {
      b.visibleSources++; b.visibleInstances += r.count;
    } else { b.visibleSources--; b.visibleInstances -= r.count; }
    r.pass = pass; b.dirty = true; if (b.scenery) updateSceneryPass(b.scenery,r);
    flags[i] = pass ? old|2 : old&~2;
  }
}

function watchedUpdateMatrix(...args) {
  const watch = transformWatches.get(this);
  if (!watch) return Object.getPrototypeOf(this).updateMatrix.apply(this, args);
  watch.batcher.invalidate();
  return watch.original.apply(this, args);
}
function watchedSetMatrixAt(...args) {
  const watch = transformWatches.get(this);
  if (!watch) return Object.getPrototypeOf(this).setMatrixAt.apply(this, args);
  watch.batcher.invalidate();
  return watch.setMatrixAt.apply(this, args);
}
const range = geometry => {
  const total = geometry.index?.count ?? geometry.attributes.position.count;
  const start = Math.max(0, geometry.drawRange.start);
  return { start, end: Math.min(total, start + geometry.drawRange.count) };
};

function materialEligible(T, material, checkShader = true) {
  if (!(material?.isMeshBasicMaterial || material?.isMeshPhongMaterial) || material.transparent ||
      material.transmission > 0 || !material.depthTest || !material.depthWrite || !material.colorWrite ||
      material.depthFunc !== T.LessEqualDepth || material.blending !== T.NormalBlending ||
      material.wireframe || material.clippingPlanes?.length || material.stencilWrite ||
      material.onBeforeRender !== T.Material.prototype.onBeforeRender) return false;
  // These are the map's installed-art shaders. Arbitrary instance-specific
  // shader replacements must continue through the original InstancedMesh path.
  if (checkShader && material.onBeforeCompile !== T.Material.prototype.onBeforeCompile) {
    let key; try { key = material.customProgramCacheKey(); } catch { return false; }
    if (!String(key).startsWith('scraplab-cartographic-texture-v16-') || String(key).includes('block-grid')) return false;
  }
  return true;
}

// Legacy decoded Float32 attributes can omit gpuType. Three's binding path
// treats those exactly like FloatType (only IntType selects integer pointers).
const floatGpuType = (T, attribute) => attribute.gpuType == null && attribute.array instanceof Float32Array ? T.FloatType : attribute.gpuType;
function knownAttributeContract(T, material) {
  if (material.onBeforeCompile === T.Material.prototype.onBeforeCompile) return true;
  let key; try { key = material.customProgramCacheKey(); } catch { return false; }
  return /^scraplab-cartographic-texture-v16-[A-Z0-9_]+-(paint-mask|native)-(solid|cutout)-(asg|diffuse)(\|trim-v1\|detail(none|0|1)\|ao(false|true)(\|gloss-rg)?)?(\|scenery-perspective-v1)?(\|thin-foliage-v1)?$/.test(key);
}
function unusedAttribute(T, material, name) {
  if (!knownAttributeContract(T, material)) return false;
  if (name === 'color') return !material.vertexColors &&
    !(material.defines && ('USE_COLOR' in material.defines || 'USE_COLOR_ALPHA' in material.defines)) &&
    !String(material.customProgramCacheKey()).includes('|aotrue');
  if (name !== 'uv2' || material.defines && 'USE_UV2' in material.defines) return false;
  // Native texture slots select their UV set by channel. Installed trim detail
  // is the only additional sampler and declares its dependencies explicitly.
  for (const value of Object.values(material)) if (value?.isTexture && value.channel === 2) return false;
  for (const texture of material.scraplabTextureDependencies || []) if (texture?.channel === 2) return false;
  return true;
}
function omissionsValid(T, batch) {
  return !batch.omittedAttributes?.length || batch.omittedAttributes.every(name => unusedAttribute(T, batch.material, name));
}
function attributeSchema(T, geometry, omitted = []) {
  if (!geometry?.attributes.position || Object.keys(geometry.morphAttributes || {}).length) return null;
  const names = Object.keys(geometry.attributes).sort(), schema = [];
  for (const name of names) {
    if (omitted.includes(name)) continue;
    const a = geometry.attributes[name];
    if (!a?.array || a.isInterleavedBufferAttribute || a.isInstancedBufferAttribute ||
        a.isFloat16BufferAttribute || floatGpuType(T, a) !== T.FloatType || a.count !== geometry.attributes.position.count) return null;
    schema.push([name, a.itemSize, a.normalized, a.array.constructor.name, floatGpuType(T, a)]);
  }
  const r = range(geometry);
  if (!Number.isInteger(r.start) || !Number.isInteger(r.end) || r.start < 0 || r.end <= r.start ||
      (r.end - r.start) % 3 || r.start % 3) return null;
  return JSON.stringify(schema);
}

function geometrySnapshot(geometry) {
  const names = [...new Set([...Object.keys(geometry.attributes), 'position', 'normal', 'tangent', 'color', 'uv', 'uv1', 'uv2', 'uv3'])];
  const index = geometry.index;
  return { geometry, index: geometry.index, start: geometry.drawRange.start, count: geometry.drawRange.count,
    attributesObject: geometry.attributes,
    // Include absent standard shader inputs so adding e.g. a color/UV channel
    // invalidates as well. Unknown new attributes are unused by eligible shaders.
    names, references: names.map(name => geometry.attributes[name]),
    indexSnapshot: index ? {attribute: index, array: index.array, version: index.version, count: index.count,
      itemSize: index.itemSize, normalized: index.normalized, gpuType: index.gpuType} : null,
    attributes: Object.entries(geometry.attributes).map(([name, attribute]) => ({ name, attribute,
      array: attribute.array, version: attribute.version, count: attribute.count, itemSize: attribute.itemSize,
      normalized: attribute.normalized, gpuType: attribute.gpuType })) };
}
function bufferUnchanged(s) {
  const a=s.attribute;
  return a.array===s.array && a.version===s.version && a.count===s.count &&
    a.itemSize===s.itemSize && a.normalized===s.normalized && a.gpuType===s.gpuType;
}

// Three r185 sorts the entire free list before *each* addInstance. During
// streaming a single batch can refill thousands of slots. Sort once per
// patch and expose just the next lowest id during its synchronous allocation.
// Three still initializes the instance, matrix, color and visibility itself.
function reuseInstance(batch,geometry,slots) {
  if (!slots?.length) return batch.addInstance(geometry);
  const id=slots.pop(),single=batch.scraplabNextId??=[];
  single[0]=id;
  batch._availableInstanceIds=single;
  try { return batch.addInstance(geometry); }
  finally {
    if (single.length) { slots.push(id); single.length=0; }
    batch._availableInstanceIds=slots;
  }
}

function geometryUnchanged(s) {
  const g = s.geometry;
  if (g.index !== s.index || g.drawRange.start !== s.start || g.drawRange.count !== s.count || g.attributes !== s.attributesObject) return false;
  for (let i = 0; i < s.names.length; i++) if (g.attributes[s.names[i]] !== s.references[i]) return false;
  return true;
}
// Model submeshes often share a full attribute buffer and select a tiny
// interval with drawRange. compactGeometry copies at most one vertex per
// referenced corner, even for indexed input. Include a 32-bit index for
// every corner. The exact assembled size is still checked after compaction.
function compactByteLimit(g, omitted) {
  const {start,end}=range(g), corners=end-start;
  let stride=0;
  for(const [name,a] of Object.entries(g.attributes))
    if(!omitted.includes(name))stride+=a.itemSize*a.array.BYTES_PER_ELEMENT;
  return Math.min(g.attributes.position.count,corners)*stride+corners*4;
}

function copiedBytes(geometries, instances) {
  const vertices = geometries.reduce((n, g) => n + g.attributes.position.count, 0);
  const matrixEdge = Math.max(4, 4 * Math.ceil(Math.sqrt(4 * instances) / 4));
  const indirectEdge = Math.ceil(Math.sqrt(instances));
  return geometries.reduce((n, g) => n + Object.values(g.attributes).reduce((sum, a) => sum + a.array.byteLength, 0) +
    g.index.count * (vertices > 65535 ? 4 : 2), 0) + matrixEdge * matrixEdge * 16 + indirectEdge * indirectEdge * 4 + instances * 8;
}

// Geometry identity/draw ranges do not select a WebGL program. These are the
// object/attribute inputs read by the bundled Three getParameters implementation.
function warmGeometryKey(mesh) {
  const geometry = mesh.geometry;
  return JSON.stringify([
    !!mesh.isInstancedMesh, !!mesh.instanceColor, !!mesh.morphTexture,
    !!mesh.isBatchedMesh, !!mesh._colorsTexture, !!mesh.isSkinnedMesh,
    !!mesh.isPoints, !!mesh.isLine, !!mesh.isSprite,
    Object.keys(geometry.attributes).sort().map(name => [name, geometry.attributes[name].itemSize]),
    Object.keys(geometry.morphAttributes || {}).sort().map(name => [name, geometry.morphAttributes[name].length])
  ]);
}

async function compactGeometry(T, geometry, checkpoint, omitted = []) {
  const { start, end } = range(geometry), vertices = [], remap = new Map(), indices = new Uint32Array(end - start);
  for (let i = start; i < end; i++) {
    const source = geometry.index ? geometry.index.getX(i) : i;
    if (!Number.isInteger(source) || source < 0 || source >= geometry.attributes.position.count) throw Error('Invalid source index');
    let dest = remap.get(source);
    if (dest === undefined) { dest = vertices.length; remap.set(source, dest); vertices.push(source); }
    indices[i - start] = dest;
    if ((i & 4095) === 0) await checkpoint();
  }
  const result = new T.BufferGeometry();
  try {
    for (const [name, source] of Object.entries(geometry.attributes)) {
      if (omitted.includes(name)) continue;
      const data = new source.array.constructor(vertices.length * source.itemSize);
      let dest = 0;
      for (let i = 0; i < vertices.length; i++) {
        const offset = vertices[i] * source.itemSize;
        for (let c = 0; c < source.itemSize; c++) data[dest++] = source.array[offset + c];
        if ((i & 4095) === 0) await checkpoint();
      }
      const attribute = new T.BufferAttribute(data, source.itemSize, source.normalized); attribute.gpuType = floatGpuType(T, source);
      result.setAttribute(name, attribute);
    }
    result.setIndex(new T.BufferAttribute(vertices.length > 65535 ? indices : new Uint16Array(indices), 1));
    result.computeBoundingBox(); result.computeBoundingSphere(); return result;
  } catch (error) { result.dispose(); throw error; }
}


// Three r185 sorts opaque objects by group, render order, then material ID.
// Each installed scenery material is immediately followed by its draw-only
// overhead variant. Consecutive pairs therefore form an uninterrupted run:
// no intervening object, including a late-loaded one, can sort between them.
// Preserve ascending material order as well as the normal per-material
// depth/source/instance order. Perspective and unproven runs use the originals.
function plainMap(texture) {
  return texture?.isTexture && !texture.isVideoTexture && !texture.isCompressedTexture &&
    texture.channel === 0 && texture.matrixAutoUpdate && texture.rotation === 0 &&
    texture.offset.x === 0 && texture.offset.y === 0 && texture.repeat.x === 1 && texture.repeat.y === 1 &&
    texture.center.x === 0 && texture.center.y === 0;
}

function sceneryInput(T, b) {
  const m=b.material, overhead=m.scraplabOverhead;
  if (!overhead || overhead.id!==m.id+1 || !m.visible || m.opacity<.999 || m.transparent ||
      (m.side!==T.DoubleSide && m.side!==T.FrontSide) || m.side!==overhead.side || !m.depthWrite || !m.depthTest || m.polygonOffset || m.wireframe ||
      m.map!==overhead.map || m.alphaMap!==overhead.alphaMap || m.alphaTest!==overhead.alphaTest ||
      m.onBeforeCompile!==overhead.sourceCompile || !plainMap(m.map) || m.alphaMap&&!plainMap(m.alphaMap) ||
      !b.records.every(r=>r.source.userData.assetStaticPlacement)) return null;
  const color=overhead.scraplabPaintColor||m.color;
  return {b,m,overhead,side:m.side,diffuse:m.map,mask:m.alphaMap,red:!!m.userData.scraplabAsgMask,alpha:m.alphaTest,
    paint:!!overhead.scraplabPaintColor,color,r:color.r,g:color.g,bv:color.b};
}

function sharedSceneryMaterial(T, slots) {
  // A mixed run preserves the native front-face rule per sampler slot.
  // Every source shares the same identity model transform.
  const mixed=slots.some(slot=>slot.side!==slots[0].side);
  const material=new T.MeshBasicMaterial({side:mixed?T.DoubleSide:slots[0].side});
  const capacity=slots.length<=2?2:slots.length<=4?4:6;
  material.customProgramCacheKey=()=>'scraplab-overhead-run-2-'+capacity+(mixed?'-mixed':'');
  material.onBeforeCompile=shader=>{
    const decl=['flat in vec4 scrapStyle;', 'varying vec2 scrapUv;'],parts=[];
    for (let i=0;i<capacity;i++) {
      const slot=slots[i]||slots[0],s='scrapSurface'+i;
      decl.push('uniform sampler2D '+s+'D,'+s+'A; uniform vec4 '+s+'P;');
      shader.uniforms[s+'D']={value:slot.diffuse};
      shader.uniforms[s+'A']={value:slot.mask||slot.diffuse};
      shader.uniforms[s+'P']={value:new T.Vector4(slot.paint?1:0,slot.mask?(slot.red?2:1):0,slot.alpha,slot.side===T.FrontSide?1:0)};
      parts.push('if(int(scrapStyle.w)=='+i+'){',
        mixed?' if (!gl_FrontFacing && '+s+'P.w > 0.5) discard;':'',
        ' vec4 texel=texture2D('+s+'D,scrapUv); vec3 params='+s+'P.xyz;',
        ' diffuseColor.rgb=params.x>.5?mix(scrapStyle.rgb,texel.rgb,texel.a):scrapStyle.rgb*texel.rgb;',
        ' diffuseColor.a=opacity;',
        ' if(params.y>.5){vec4 a=texture2D('+s+'A,scrapUv);diffuseColor.a*=params.y>1.5?a.r:a.g;}',
        ' else if(params.z>0.0&&params.x<.5)diffuseColor.a*=texel.a;',
        ' if(diffuseColor.a<params.z)discard;',
        '}');
    }
    shader.vertexShader=shader.vertexShader
      .replace('#include <common>','#include <common>\nflat out vec4 scrapStyle; varying vec2 scrapUv;')
      .replace('#include <color_vertex>','scrapStyle=getBatchingColor(getIndirectIndex(gl_DrawID)); scrapUv=uv;');
    shader.fragmentShader=shader.fragmentShader
      .replace('#include <common>','#include <common>\n'+decl.join('\n'))
      .replace('#include <color_fragment>','')
      .replace('#include <map_fragment>',parts.join('\n'));
  };
  return material;
}

// Trim sheets can have several material IDs for the same four sampled
// images. Keep the native Phong, ASG, dual-UV detail and vertex AO shader.
// Only the uniform paint color moves into the per-instance color texture.
function sameTrimTexture(x,y) {
  if (x===y) return true;
  return !!x && !!y && x.source===y.source && x.channel===y.channel &&
    x.matrixAutoUpdate && y.matrixAutoUpdate && !x.isVideoTexture && !y.isVideoTexture &&
    x.mapping===y.mapping && x.colorSpace===y.colorSpace && x.flipY===y.flipY &&
    x.wrapS===y.wrapS && x.wrapT===y.wrapT && x.minFilter===y.minFilter && x.magFilter===y.magFilter &&
    x.anisotropy===y.anisotropy && x.offset.equals(y.offset) && x.repeat.equals(y.repeat) &&
    x.center.equals(y.center) && x.rotation===y.rotation;
}
function trimInput(T,b){
  const m=b.material, color=m.scraplabTrimPaint;
  if (!color || !m.visible || !m.isMeshPhongMaterial || !m.map || !m.normalMap ||
      m.alphaMap || m.alphaTest || m.polygonOffset || m.transparent || m.opacity<.999 ||
      !m.depthTest || !m.depthWrite || m.wireframe || !knownAttributeContract(T,m) ||
      !b.records.every(r=>r.source.userData.assetStaticPlacement)) return null;
  let schema;
  for (const {geometry} of b.geometrySnapshots) {
    const value=attributeSchema(T,geometry);
    if(!value||schema&&schema!==value||!geometry.attributes.normal)return null;
    schema=value;
  }
  return {b,m,trim:true,key:m.customProgramCacheKey(),schema,detail:m.scraplabTextureDependencies?.[0],
    diffuse:m.map,normal:m.normalMap,specular:m.specularMap,color,r:color.r,g:color.g,bv:color.b};
}
function sameTrim(x,y) {
  return x.schema===y.schema && x.key===y.key && x.m.vertexColors===y.m.vertexColors &&
    x.m.shininess===y.m.shininess && x.m.normalScale.equals(y.m.normalScale) &&
    x.m.specular.equals(y.m.specular) && sameTrimTexture(x.diffuse,y.diffuse) &&
    sameTrimTexture(x.normal,y.normal) && sameTrimTexture(x.specular,y.specular) &&
    sameTrimTexture(x.detail,y.detail);
}
function combinedTrim(T,entry){
  const m=entry.m;
  const material=new T.MeshPhongMaterial({map:m.map,normalMap:m.normalMap,normalScale:m.normalScale,
    specularMap:m.specularMap,specular:m.specular,shininess:m.shininess,side:m.side,vertexColors:m.vertexColors});
  if(m.defines)material.defines={...m.defines};
  material.scraplabTextureDependencies=m.scraplabTextureDependencies;
  material.customProgramCacheKey=()=>entry.key+'|trim-paint-run-v1';
  material.onBeforeCompile=(shader,renderer)=>{
    m.onBeforeCompile(shader,renderer);
    // Three's color_vertex normally multiplies AO by batching color. Keep
    // the original vertex channel separate so painted parts retain their AO.
    const vertex=T.ShaderChunk.color_vertex.replace(
      'vColor *= getBatchingColor( getIndirectIndex( gl_DrawID ) );',
      'scraplabPaintColor = getBatchingColor( getIndirectIndex( gl_DrawID ) ).rgb;');
    shader.vertexShader='flat out vec3 scraplabPaintColor;\n'+shader.vertexShader.replace('#include <color_vertex>',vertex);
    shader.fragmentShader=shader.fragmentShader.replace('uniform vec3 scraplabPaintColor;', 'flat in vec3 scraplabPaintColor;');
    delete shader.uniforms.scraplabPaintColor;
  };
  return material;
}

function sceneryRuns(T, batches, checkedOrder, opaque) {
  // Split at visible barriers when planning. A later visibility change is
  // still handled by the final order check after sorting.
  const blockers=[];let cursor=0;
  if(checkedOrder&&opaque)for(const item of opaque)
    if(!item.object.userData.scraplabRenderFacade && item.groupOrder===0 && item.renderOrder===0)blockers.push(item.material.id);
  const runs=[];
  let members=[],slots=[],previous=-1,instances=0,checkOrder=false;
  const finish=()=>{
    if (members.length>1) runs.push({members,slots,instances,checkOrder});
    members=[]; slots=[]; instances=0; checkOrder=false;
  };
  const match=(a,b)=>a.diffuse===b.diffuse&&a.mask===b.mask&&a.red===b.red&&a.alpha===b.alpha&&a.paint===b.paint&&a.side===b.side;
  for (const b of batches.slice().sort((a,b)=>a.material.id-b.material.id)) {
    const input=!b.scenery && (sceneryInput(T,b)||trimInput(T,b));
    if (!input) { finish(); continue; }
    const lead=members[0];
    const gap=lead && input.m.id!==previous+(lead.trim?1:2);
    while(cursor<blockers.length&&blockers[cursor]<=previous)cursor++;
    if (lead && (gap&&(!checkedOrder||blockers[cursor]<input.m.id) || input.trim!==lead.trim ||
        (input.trim&&input.m.side!==lead.m.side) || instances+b.instances>12000 ||
        (input.trim?!sameTrim(lead,input):slots.length>=6&&!slots.some(s=>match(s,input))))) finish();
    if(members.length&&gap)checkOrder=true;
    let slot=input.trim&&slots.length?0:slots.findIndex(s=>match(s,input));
    if (slot<0) {slot=slots.length;slots.push(input)}
    input.slot=slot; members.push(input);instances+=b.instances;previous=input.m.id;
  }
  finish();
  return runs;
}

async function assembleScenery(T, run, remaining, checkpoint) {
  const {members,slots,instances}=run,ids=new Map(),sources=[];
  // Reserve addition-only space for the next guard ring. Geometry remains
  // immutable. If growth exceeds the reservation, keep the original batches.
  const trim=members[0].trim;
  const capacity=Math.max(instances+64,Math.ceil(instances*1.5));
  let bytes=capacity*128;
  for (const {b} of members) for (const r of b.records) {
    const g=r.geometry;
    if (ids.has(g)) continue;
    const pos=g.attributes.position,uv=g.attributes.uv;
    if (!uv || uv.itemSize!==2 || pos.itemSize!==3 || uv.normalized || pos.normalized ||
        !(pos.array instanceof Float32Array) || !(uv.array instanceof Float32Array)) return;
    // As for individual batches, a view owns only its indexed range.
    // Counting the whole shared building here can preclude even a tiny run.
    const omit=trim?[]:Object.keys(g.attributes).filter(k=>k!=='position'&&k!=='uv');
    bytes+=compactByteLimit(g,omit);
    ids.set(g,sources.length);sources.push(g);
  }
  if (bytes*2>remaining) return;
  const copies=[],ordered=[],matrix=new T.Matrix4(),style=new T.Vector4();
  let batch,material,accepted=false;
  try {
    for (const g of sources) {
      const omit=trim?[]:Object.keys(g.attributes).filter(k=>k!=='position'&&k!=='uv');
      copies.push(await compactGeometry(T,g,checkpoint,omit));
      await checkpoint();
    }
    const vertices=copies.reduce((n,g)=>n+g.attributes.position.count,0);
    const indices=copies.reduce((n,g)=>n+g.index.count,0);
    material=trim?combinedTrim(T,members[0]):sharedSceneryMaterial(T,slots);
    batch=new T.BatchedMesh(capacity,vertices,indices,material);
    batch.name=trim?'Ordered painted trim':'Ordered overhead scenery';batch.matrixAutoUpdate=false;
    batch.frustumCulled=batch.perObjectFrustumCulled=false;
    batch.boundingSphere=new T.Sphere(new T.Vector3(),1);
    batch.userData.scraplabRenderFacade=true;
    Object.defineProperty(batch,'colorTexture',{get(){return this._colorsTexture}});
    for (let i=0;i<copies.length;i++) {
      ids.set(sources[i],batch.addGeometry(copies[i]));await checkpoint();
    }
    for (const entry of members) {
      style.set(entry.r,entry.g,entry.bv,entry.slot);
      for (const rec of entry.b.records) {
        ordered.push(rec);
        const geometry=ids.get(rec.geometry);
        for (let i=0;i<rec.count;i++) {
          const id=batch.addInstance(geometry);
          rec.source.getMatrixAt(i,matrix);
          batch.setMatrixAt(id,matrix);batch.setColorAt(id,style);
          if ((id&1023)===0)await checkpoint();
        }
      }
    }
    // IDs are assigned in ascending material order, then by source record.
    // Only the order within each material changes with camera depth.
    const owner=[];
    for (const r of ordered)for(let i=0;i<r.count;i++)owner.push(r);
    batch.setCustomSort(list=>list.sort((a,b)=>{
      const x=owner[a.index],y=owner[b.index];
      return x.material.id-y.material.id||x.z-y.z||x.source.id-y.source.id||a.index-b.index;
    }));
    // At most one four-word command per source, bounded by instance capacity.
    const cost=copiedBytes(copies,capacity)+batch._colorsTexture.image.data.byteLength+capacity*16;
    if (cost>remaining) return;
    accepted=true;
    return {members,batch,ordered,owner,ids,capacity,material,checkOrder:run.checkOrder,bytes:cost,dirty:true,retired:false};
  } finally {
    for(const copy of copies)copy.dispose();
    if(!accepted){batch?.dispose();material?.dispose()}
  }
}

function retireScenery(p, run) {
  if (!run || run.retired) return;
  run.retired=true; run.batch.removeFromParent();
  run.batch.dispose();run.material.dispose();
  for(const {b} of run.members)if(b.scenery===run)b.scenery=null;
  if(p?.scenery?.delete(run)){p.bytes-=run.bytes;p.sceneryPlanned=false}
}

function appendScenery(p,b,record,matrix,style) {
  const run=b.scenery;
  if(!run)return;
  const id=run.ids.get(record.geometry),input=run.members.find(v=>v.b===b);
  if(!input||id===undefined||!record.source.userData.assetStaticPlacement||
     run.owner.length+record.count>run.capacity) {
    retireScenery(p,run);
    return;
  }
  style.set(input.r,input.g,input.bv,input.slot);
  for(let i=0;i<record.count;i++){
    const instance=run.batch.addInstance(id);
    record.source.getMatrixAt(i,matrix);
    run.batch.setMatrixAt(instance,matrix);run.batch.setColorAt(instance,style);
    run.owner.push(record);
  }
  resetSceneryOrder(run);record.sceneryStart=run.owner.length-record.count;
  record.runSlot=run.ordered.length;
  run.ordered.push(record);updateSceneryPass(run,record);
}

// Our private BatchedMesh facades already have a final frustum decision
// and a depth per source. Three's general path recomputes a transformed
// sphere for every instance and then sorts those instances by the *source*
// key supplied to setCustomSort. Emit that exact sequence once per dirty
// batch. Keep the Three path for any other renderer or storage layout.
function writeSourceCommands(state,batch,records,scenery,p){
  const info=batch._geometryInfo,instances=batch._instanceInfo;
  const starts=batch._multiDrawStarts,counts=batch._multiDrawCounts;
  const indirect=batch._indirectTexture,ids=indirect?.image?.data;
  const stride=batch.geometry.index?.array?.BYTES_PER_ELEMENT;
  if(!info||!instances||!starts||!counts||!ids||!stride||batch.material.wireframe||
      batch.perObjectFrustumCulled||!batch.sortObjects)return false;
  if(scenery&&records.length>=32){
    // During streaming, one-off draws need only the visible subset. Build
    // a table on the second change with a stable membership and depth axis.
    if(state.repeated&&!state.commands)
      state.commands=sceneryOrder(state,p,info,instances,stride,Math.min(starts.length,counts.length,ids.length));
    state.repeated=true;
    if(state.commands){
      batch._multiDrawCount=emitScenery(state.commands,starts,counts,ids,state.owner);
      indirect.needsUpdate=true;
      batch._visibilityChanged=false;
      return true;
    }
  }
  const list=state.commandOrder??=[];
  let n=0;
  for(let i=0;i<records.length;i++)if(records[i].pass)list[n++]=records[i];
  list.length=n;
  list.sort(byDrawOrder);
  let cursor=0;
  for(let i=0;i<n;i++){
    const rec=list[i],first=scenery?rec.sceneryStart:rec.ids[0];
    if(!rec.count)continue;
    const range=info[instances[first]?.geometryIndex];
    if(!range||!range.active||cursor+rec.count>starts.length)return false;
    const begin=range.start*stride,size=range.count;
    const length=rec.members?rec.memberCount:rec.count;
    for(let j=0;j<length;j++){
      const slot=rec.members?rec.members[j]:j;
      starts[cursor]=begin;counts[cursor]=size;
      ids[cursor++]=scenery?first+slot:rec.ids[slot];
    }
  }
  batch._multiDrawCount=cursor;
  indirect.needsUpdate=true;
  batch._visibilityChanged=false;
  return true;
}
function byDrawOrder(a,b){
  return a.material.id-b.material.id||(a.z<b.z?-1:a.z>b.z?1:0)||a.source.id-b.source.id;
}

// Scenery facades use contiguous, append-only instance ranges. Stable
// slots whose chunk left the map remain invisible until the original
// capacity is exhausted. Both command emitters skip them. Empty material
// groups, individual mesh edits or unsupported additions retire the facade.
function updateSceneryPass(run,r){
  const pass=!!r.pass;
  for(let k=0;k<r.count;k++)run.batch.setVisibleAt(r.sceneryStart+k,pass);
  if(run.commands)run.commands[r.scenerySlot]=pass?r.count:0;
  run.dirty=true;
}

function resetSceneryOrder(run){
  run.commands=null;
  run.repeated=false;
  run.dirty=true;
}

// The order of projected depths stays fixed while the camera translates
// sideways. Sort all sources (including those currently out of view) once.
// Subsequent commands filter that same total order by the current frustum.
function sceneryOrder(run,p,info,instances,stride,limit){
  const order=run.ordered.slice(),table=new Uint32Array(order.length*4);
  for(const r of order)if(!r.pass)r.z=p.point.copy(r.sphere.center).applyMatrix4(p.projection).z;
  order.sort(byDrawOrder);
  let total=0;
  for(let i=0,j=0;i<order.length;i++,j+=4){
    const r=order[i],first=r.sceneryStart,range=info[instances[first]?.geometryIndex];
    if(!range?.active||!(r.count>0))return null;
    r.scenerySlot=j;
    table[j]=r.pass?r.count:0;
    table[j+1]=first;
    table[j+2]=range.start*stride;
    table[j+3]=range.count;
    total+=r.count;
  }
  return total<=limit?table:null;
}

function emitScenery(table,starts,counts,ids,owner){
  let cursor=0;
  for(let i=0;i<table.length;i+=4){
    const count=table[i];
    if(!count)continue;
    const first=table[i+1],end=first+count,start=table[i+2],n=table[i+3];
    const record=owner[first];
    if(record?.members){
      for(let j=0;j<record.memberCount;j++){
        starts[cursor]=start;counts[cursor]=n;ids[cursor++]=first+record.members[j];
      }
      continue;
    }
    for(let id=first;id<end;id++){
      starts[cursor]=start;counts[cursor]=n;ids[cursor++]=id;
    }
  }
  return cursor;
}

function publishScenery(p, run) {
  let at=0,slot=0;
  for(const r of run.ordered){
    r.runSlot=slot++;
    r.sceneryStart=at;at+=r.count;
    if(!r.pass)updateSceneryPass(run,r);
  }
  const {batch,members}=run;
  // The leader supplies the original sort id. Only the final draw sees the
  // packed material. The source materials and pick meshes are never mutated.
  batch.material=members[0].m;
  batch.scraplabWaterTest=waterBatchTest(run);
  batch.scraplabSceneryDraw=run.material;
  run.material.scraplabStaticUV=true;
  const before=batch.onBeforeRender;
  batch.onBeforeRender=function(...args){
    if (!run.dirty) return;
    if(!writeSourceCommands(run,this,run.ordered,true,p))before.apply(this,args);
    run.dirty=false;
  };
  for(const {b} of members)b.scenery=run;
  batch.visible=false;
  (p.scenery??=new Set()).add(run);p.bytes+=run.bytes;
  p.root.add(batch);
}


// Reserve each candidate's material-ID interval until the other opaque
// objects have been culled. r185 orders by group, order, material, depth,
// object ID. A visible item in the same group/order inside that interval
// (including the endpoints) vetoes the entire merge. This also covers new
// objects loaded after planning. Project the selected objects normally.
function projectOrderedOpaque(runs, opaque, camera, project, sort, ordinary, stats) {
  if(sort&&ordinary){
    runs.sort(byMaterialRange);
    let last=null;
    for(const r of runs){
      r.blocked=false;
      if(last&&last.endId>=r.startId)r.blocked=last.blocked=true;
      if(!last||last.endId<r.endId)last=r;
    }
    for(let i=0;i<opaque.length;i++){
      const item=opaque[i];
      if(item.groupOrder!==0||item.renderOrder!==0)continue;
      const id=item.material.id;
      let low=0,high=runs.length;
      while(low<high){
        const mid=(low+high)>>>1;
        if(runs[mid].startId<=id)low=mid+1;
        else high=mid;
      }
      if(low&&runs[low-1].endId>=id)runs[low-1].blocked=true;
    }
  }
  for(const run of runs){
    if(sort&&ordinary&&!run.blocked){
      run.batch.visible=true;
      project(run.batch,camera,0,sort);
      stats.scenerySavings+=run.saving;
      stats.orderedSavings+=run.saving;
    }else{
      for(const entry of run.members)if(entry.b.batch.visible)project(entry.b.batch,camera,0,sort);
    }
  }
}
function byMaterialRange(a,b){return a.startId-b.startId}

function selectScenery(p, camera, stats) {
  stats.scenerySavings=stats.orderedSavings=0;
  if(p.checkedRuns)p.checkedRuns.length=0;
  p.deferred?.clear();
  if (!p.scenery) return;
  for (const run of p.scenery) {
    const {members,batch}=run;
    batch.visible=false;
    if(!camera.isOrthographicCamera)continue;
    let count=0;
    const opacity=members[0].m.opacity;
    for(const state of members) {
      const {m,overhead,b,color}=state;
      if(state.trim) {
        if(!m.visible||m.opacity!==opacity||opacity<.999||m.transparent||m.side!==run.material.side||
           m.map!==state.diffuse||m.normalMap!==state.normal||m.specularMap!==state.specular||
           m.scraplabTextureDependencies?.[0]!==state.detail||m.vertexColors!==run.material.vertexColors||
           m.scraplabTrimPaint!==color||color.r!==state.r||color.g!==state.g||color.b!==state.bv||
           m.alphaTest||m.alphaMap||m.polygonOffset||!sameTrim(members[0],state)){count=0;break}
      } else if(!m.visible||m.opacity!==opacity||opacity<.999||m.transparent||m.side!==overhead.side||m.side!==state.side||
          m.onBeforeCompile!==overhead.sourceCompile||m.alphaTest!==state.alpha||m.map!==state.diffuse||
          m.alphaMap!==state.mask||!!m.userData.scraplabAsgMask!==state.red||color.r!==state.r||color.g!==state.g||color.b!==state.bv||
          !plainMap(m.map)||m.alphaMap&&!plainMap(m.alphaMap)) {count=0;break}
      if(b.batch.visible)count++;
    }
    if(count<2)continue;
    run.material.opacity=opacity;
    if(run.checkOrder){
      if(!batch.layers.test(camera.layers)||!identity(batch.matrixWorld))continue;
      run.saving=count-1;
      run.startId=members[0].m.id;
      run.endId=members[members.length-1].m.id;
      (p.checkedRuns??=[]).push(run);
      const deferred=p.deferred??=new Set();
      for(const entry of members)if(entry.b.batch.visible)deferred.add(entry.b.batch);
      continue;
    }
    for(const {b} of members)b.batch.visible=false;
    batch.visible=true;stats.scenerySavings+=count-1;
  }
}

export class AssetRenderBatcher {
  constructor(T, owner, options = {}) {
    this.T = T; this.owner = owner; this.options = { ...DEFAULTS, ...options };
    this.streamingWave = 0; this.nextStreaming = this.options.streamingThreshold;
    this.revision = 1; this.dirtySince = now(); this.state = 'WAITING'; this.disposed = false;
    this.prepared = null; this.building = null; this.active = false; this.pendingDispose = false;
    this.context = null; this.extensionRenderer = null; this.extensionAvailable = false;
    this.dirtyParents = new Set(); this.dirtySources = new Set(); this.membershipDirty = false; this.needsRebuild = true;
    this.warmCache = new WeakMap(); this.warmEpoch = 0; this.warmTail = Promise.resolve();
    this.warmInitializedPrograms = new WeakSet();
    this.stopWarmup = null;
    this.stats = { builds: 0, streamingBuilds: 0, cancellations: 0, fallbacks: 0, renderUses: 0, copiedBytes: 0,
      sourceMeshes: 0, batches: 0, instancedBatches: 0, multiDrawBatches: 0, instances: 0,
      lastSourceDraws: 0, lastInstanceDraws: 0, retainedInvalidations: 0, retiredBatches: 0,
      shaderWarmups: 0, shaderWarmupPrograms: 0, shaderWarmupMs: 0, shaderWarmupFailures: 0,
      patchedBatches: 0, patchedSources: 0, instanceCapacityGrows: 0, persistentFallbacks: 0, failure: '' };
  }

  setWarmContext(renderer, scene, camera) {
    if (!renderer || !scene || !camera) return;
    if (this.warmLossTarget !== renderer.domElement) {
      this.warmLossTarget?.removeEventListener?.('webglcontextlost',this.onWarmContextLost);
      this.warmLossTarget = renderer.domElement;
      this.onWarmContextLost ??= () => {
        if (this.disposed) return;
        // Dispose private facade buffers while GL is still lost. Three's old
        // InstancedMesh disposal listeners otherwise retain pre-loss handles;
        // dispatching them during a later resize can delete invalid objects in
        // the restored context. Source meshes/resources stay authoritative.
        this.invalidate();this.warmLinearTarget?.dispose();this.warmLinearTarget=null;
        this.warmCache=new WeakMap();this.warmInitializedPrograms=new WeakSet();this.warmLighting=null;this.warmEpoch++;
      };
      this.warmLossTarget?.addEventListener?.('webglcontextlost',this.onWarmContextLost);
    }
    const lost = !!renderer.getContext?.()?.isContextLost?.();
    this.warmClipCount=this.owner?.terrain?.planes?.length||0;
    const key = [this.warmClipCount, renderer.outputColorSpace, renderer.toneMapping, renderer.shadowMap?.enabled,
      renderer.shadowMap?.type, camera.layers?.mask, !!scene.fog, scene.fog?.isFogExp2, scene.environment?.uuid].join('|');
    if (this.warmContext?.renderer !== renderer || this.warmContext?.scene !== scene || this.warmKey !== key || lost !== this.warmContextLost ||
      this.warmRendererProperties !== renderer.properties || this.warmRendererPrograms !== renderer.info?.programs) {
      this.warmCache = new WeakMap(); this.warmEpoch++; this.warmKey = key; this.warmLighting = null;
      this.warmInitializedPrograms = new WeakSet(); this.warmContextLost = lost;
      this.warmRendererProperties = renderer.properties; this.warmRendererPrograms = renderer.info?.programs;
    }
    this.warmContext = {renderer, scene, camera};
  }

  setLightPool(root) {
    if (this.warmLightPool === root) return;
    this.warmLightPool = root; this.warmLighting = null;
    this.warmCache = new WeakMap(); this.warmEpoch++;
  }

  warmLightingScene(scene) {
    if (!this.warmLighting) {
      const small = new this.T.Scene(), lights = [];
      // Once per scene/pool generation, never once per frame or streamed mesh.
      scene.traverse(source => {
        if (!source.isLight) return;
        let pooled = false; for (let p = source; p; p = p.parent) if (p === this.warmLightPool) pooled = true;
        const light = source.clone(false); small.add(light); lights.push({source, light, pooled});
      });
      this.warmLighting = {scene:small, lights};
    }
    const lighting = this.warmLighting;
    lighting.scene.fog = scene.fog; lighting.scene.environment = scene.environment;
    lighting.scene.environmentRotation.copy(scene.environmentRotation);
    for (const {source, light, pooled} of lighting.lights) {
      light.layers.mask = source.layers.mask; light.castShadow = source.castShadow;
      light.visible = !pooled && effectiveVisible(source);
    }
    return lighting;
  }

  warmSignature(lighting) {
    return lighting.lights.filter(item=>!item.pooled).map(({source})=>
      [source.type, effectiveVisible(source), source.castShadow, source.layers.mask].join(':')).join('|');
  }

  readyForDraw(meshes) {
    // Read the source lights without touching an in-progress compilation's
    // copy of the pooled lights. A different variant must go back in the queue.
    if (!this.warmLighting || this.disposed || this.warmContextLost ||
        !this.warmContext || this.warmClipCount!==(this.owner.terrain.planes?.length||0)) return false;
    const lights=this.warmSignature(this.warmLighting);
    for (const mesh of meshes) {
      const m=mesh.material;
      if (!mesh.geometry || !m || Array.isArray(m) || !this.warmCache.has(m)) return false;
      const key=lights+warmGeometryKey(mesh)+(mesh.userData?.layer?'|overlay':'');
      if (this.warmCache.get(m).get(key)!==m.version) return false;
      const overhead=m.scraplabOverhead;
      if (overhead && this.warmCache.get(overhead)?.get(key)!==overhead.version) return false;
    }
    return true;
  }

  warmup(meshes,{isolated=false,screen=false}={}) {
    if (!isolated && this.owner?.terrain?.indoor && this.readyForDraw(meshes)) return Promise.resolve();
    // Keep proxies/previous exact meshes until shader linkage is ready. The
    // first visible draw must not synchronously wait on a newly streamed shader.
    const task = this.warmTail.then(async () => {
      const context = this.warmContext;
      if (this.disposed || !context || !meshes.length) return;
      const {renderer, scene, camera} = context, epoch = this.warmEpoch;
      const gl = renderer.getContext?.();
      if (!renderer.compileAsync || gl?.isContextLost?.() || !gl?.getExtension('KHR_parallel_shader_compile')) return;
      // Bloom downsampling and its composite use different outputs, both
      // without world lighting. These variants cannot share readiness.
      const lighting = isolated ? {scene:new this.T.Scene(),lights:[]} : this.warmLightingScene(scene);
      const lightingKey = isolated ? (screen ? 'isolated-screen' : 'isolated-linear') : this.warmSignature(lighting);
      const selected = [], seen = new Map();
      const select = (mesh,material,key) => {
        if (!material || this.warmCache.get(material)?.get(key) === material.version) return;
        let keys = seen.get(material); if (!keys) seen.set(material, keys = new Set());
        if (keys.has(key)) return;
        keys.add(key); selected.push({mesh, material, key, version:material.version});
      };
      for (const mesh of meshes) {
        if (!mesh.geometry || !mesh.material || Array.isArray(mesh.material)) continue;
        const key = lightingKey + warmGeometryKey(mesh) + (mesh.userData?.layer ? '|overlay' : '');
        select(mesh,mesh.material,key);
        select(mesh,mesh.material.scraplabOverhead,key);
      }
      if (!selected.length) return;
      // Three r185's compileAsync starts a timer for each call. Its timer
      // dereferences material.currentProgram even if the material has
      // already been disposed. Issue the same links and let this owner's
      // cancellable poll cover all variants, including earlier targets.
      const ownPoll = this.T.REVISION === '185' && renderer.isWebGLRenderer &&
        typeof renderer.compile === 'function' && typeof renderer.properties?.get === 'function';
      const group = new this.T.Group(), start = now();
      const deadline = start + Math.max(1, this.options.warmupTimeoutMs ?? 1500);
      const checkReady = () => {
        if (gl.isContextLost?.()) {
          this.warmCache = new WeakMap(); this.warmInitializedPrograms = new WeakSet(); this.warmEpoch++;
          throw Error('Shader warmup context lost');
        }
        if (now() >= deadline) throw Error('Shader warmup timed out');
      };
      const waitReady = async promise => {
        checkReady(); let timer;
        // warmTail serializes these waits. A shared pending shutdown
        // promise can keep a reaction for each completed compilation
        // until the whole map closes.
        const interrupted = new Promise((resolve, reject) => {
          if (this.disposed) { resolve(); return; }
          this.stopWarmup = resolve;
          const check = () => {
            try { checkReady(); timer = setTimeout(check, Math.min(25, Math.max(1, deadline - now()))); }
            catch (error) { reject(error); }
          };
          timer = setTimeout(check, Math.min(25, Math.max(1, deadline - now())));
        });
        try { await Promise.race([promise, interrupted]); }
        finally { this.stopWarmup = null; clearTimeout(timer); }
      };
      try {
        // Main output and water/soft-depth captures use different output color
        // spaces. Compile both; restore the target synchronously before yielding.
        this.warmLinearTarget ??= new this.T.WebGLRenderTarget(1, 1, {depthBuffer:false, stencilBuffer:false});
        const pooled = lighting.lights.filter(item => item.pooled), compiledVersions = new Map(), compiles = [];
        // Both compilation paths walk children and construct program keys
        // synchronously. Bound that work across BOTH output and light variants.
        // Keep all pending drivers in flight. Never yield with a target bound.
        const pageSize = 6;
        const outputs = isolated ? [screen ? null : this.warmLinearTarget] : [null, this.warmLinearTarget];
        for (let at = 0; at < selected.length; at += pageSize) {
          // A series of small publication jobs can share one event-loop turn.
          // Charge the issue cost across jobs, including the first page, but
          // never charge a later job for time spent awaiting the driver.
          const tick = now(), limit = tick < this.owner?.refinementMotionUntil ? .9 : 1.9;
          if (!this.warmPageEnd || tick - this.warmPageEnd > 4) this.warmPageWork = 0;
          if (this.warmPageWork >= Math.min(limit, this.options.workMs)) {
            await pause();
            if (this.disposed || epoch !== this.warmEpoch) return;
            checkReady();
            this.warmPageWork = 0;
          }
          const issued = now();
          group.clear();
          const page=selected.slice(at,at+pageSize);
          for (const {mesh,material} of page) {
            // Compile-only carriers share inputs, without reparenting source/facade
            // objects or allocating/copying their large instance buffers.
            const carrier = new this.T.Mesh(mesh.geometry, material);
            if (renderer.scraplabSectioned) {
              const count = this.owner?.terrain?.planes?.length || 0;
              carrier.scraplabCompilePlanes = count && renderer.scraplabSectioned(material,mesh) ? count : 0;
            }
            for (const key of ['isInstancedMesh', 'isBatchedMesh', 'isSkinnedMesh', 'isPoints', 'isLine', 'isSprite',
              'instanceColor', 'morphTexture', '_colorsTexture']) carrier[key] = mesh[key];
            group.add(carrier);
          }
          for (const localLights of pooled.length ? [false, true] : [false]) for (const target of outputs) {
            if (this.disposed || epoch !== this.warmEpoch) return;
            for (const {light} of pooled) light.visible = localLights;
            const previous = renderer.getRenderTarget?.();
            try {
              renderer.setRenderTarget?.(target);
              if (ownPoll) renderer.compile(group, camera, lighting.scene);
              else {
                const pending = Promise.resolve(renderer.compileAsync(group, camera, lighting.scene));
                pending.catch(() => {}); compiles.push(pending);
              }
              for (const {material} of page) compiledVersions.set(material, material.version);
            }
            finally { renderer.setRenderTarget?.(previous); }
          }
          this.warmPageEnd = now();
          this.warmPageWork += this.warmPageEnd - issued;
        }
        if (compiles.length) await waitReady(Promise.all(compiles));
        if (this.disposed || epoch !== this.warmEpoch) return;
        const programs = new Set();
        for (const {material} of selected) for (const program of renderer.properties?.get(material)?.programs?.values() || [])
          if (!this.warmInitializedPrograms.has(program)) programs.add(program);
        // compileAsync checks only each material's latest program. Explicitly
        // wait for every variant, including earlier parallel links.
        const released = program => ownPoll && !program.program;
        while ([...programs].some(program => !released(program) && !program.isReady())) {
          await waitReady(new Promise(resolve => setTimeout(resolve, 10)));
          if (this.disposed || epoch !== this.warmEpoch) return;
        }
        let checkpoint = now();
        for (const program of programs) {
          checkReady();
          if (released(program)) continue;
          program.getUniforms(); program.getAttributes(); this.warmInitializedPrograms.add(program);
          this.stats.shaderWarmupPrograms++;
          if (now() - checkpoint > this.options.workMs) { await pause(); checkpoint = now(); }
          if (this.disposed || epoch !== this.warmEpoch) return;
        }
        if (this.disposed || epoch !== this.warmEpoch) return;
        // A disposed/reused material can retain its version. Do not
        // publish a ready stamp from an interrupted resource lifetime.
        if (ownPoll && [...programs].some(released)) return;
        for (const {material, key} of selected) {
          // Three increments version internally for transparent DoubleSide
          // passes; record the completed version, never the precompile value.
          if (material.version !== compiledVersions.get(material)) continue;
          let cache = this.warmCache.get(material); if (!cache) this.warmCache.set(material, cache = new Map());
          cache.set(key, material.version);
        }
        this.stats.shaderWarmups += selected.length;
      } catch (error) {
        // Preserve the original renderer's fallback/error behavior if a driver
        // cannot warm a variant. No source model is dropped by this optimization.
        this.stats.shaderWarmupFailures++;
      } finally { group.clear(); this.stats.shaderWarmupMs += now() - start; }
    });
    this.warmTail = task.catch(() => {}); return task;
  }

  // The immutable placement contract in validateFrame applies here too.
  // A projection refresh can change geometry without changing membership.
  forgetDrawBounds(group) {
    if (group?.scraplabDrawRevision !== undefined) group.scraplabDrawRevision++;
  }

  cullRemaining(p, hidden) {
    const owner = this.owner;
    if (!owner.chunks || !owner.chunkDrawUpdate || owner.root.matrixAutoUpdate ||
        !identity(owner.root.matrix) || !identity(owner.root.matrixWorld)) return;
    // The normal and draw-only child arrays can coexist. Key by actual list,
    // allowing a retired list to be collected immediately.
    const cache = this.remainingBounds ??= new WeakMap();
    for (const chunk of owner.chunks.values()) {
      const parent = chunk.group;
      if (chunk.disposed || !parent?.visible || parent.parent !== owner.root ||
          parent.updateMatrixWorld !== owner.chunkDrawUpdate) continue;
      const box = remainingBounds(this.T, parent, cache, this.transformRevision);
      if (box && !p.frustum.intersectsBox(box)) {
        hidden.push(parent);
        parent.visible = false;
      }
    }
  }

  // The owner is retiring every source in this group. Unbatched meshes
  // cannot change another material's membership by disappearing. Removing
  // the group also removes its borrowed child list, so notify once, retaining
  // only its known source records. Staged candidates still validate parents.
  retireChunk(parent) {
    if (this.disposed || !parent || this.active) return false;
    parent.scraplabRetired = true;
    this.forgetDrawBounds(parent);
    this.revision++; this.dirtySince=now(); this.state='WAITING'; this.needsRebuild=true;
    if (!this.staging) this.cancelPreparation?.();
    if (this.prepared) {
      const rows=this.prepared.parentIndex.get(parent)?.records;
      if (rows) {
        this.dirtyParents.add(parent);
        this.stats.retainedInvalidations+=rows.length;
      }
      this.membershipDirty=true;
    }
    return true;
  }

  invalidate(source, parent = source?.parent, publication = false) {
    this.forgetDrawBounds(parent);
    if (this.disposed) return;
    if (!source) this.transformRevision = (this.transformRevision || 0) + 1;
    this.revision++; this.dirtySince = now(); this.state = 'WAITING'; this.needsRebuild = true;
    // Pending cohorts borrow only sources absent from the retained cohorts.
    // Forward publications to both. Keep drawing the live set until a new
    // cohort can be validated, or cancel on a renderer or transform edit.
    if (this.staging && publication && source?.isMesh && !this.active) {
      this.staging.changed.add(source);
      if (!this.prepared) return;
    } else {
      this.staging = null;
      this.cancelPreparation?.();
    }
    // A streamed mesh changes only its complete opaque material cohort. Keep
    // unrelated cohorts live while nearby chunks fetch/decode/refine. Defer the
    // bookkeeping to the next frame so a page of additions is processed once.
    if (source?.isMesh && this.prepared && !this.active) {
      this.dirtySources.add(source);
      if (parent) this.dirtyParents.add(parent);
      else this.dirtyParents.add(null);
      this.membershipDirty = true; this.stats.retainedInvalidations++; return;
    }
    if (this.active) this.pendingDispose = true; else this.releasePrepared();
  }

  releasePrepared() {
    const p = this.prepared; this.prepared = null;
    this.dirtyParents.clear(); this.dirtySources.clear(); this.membershipDirty = false;
    if (p) this.destroy(p);
    this.stats.copiedBytes = this.stats.sourceMeshes = this.stats.batches = this.stats.instances = 0;
    this.stats.instancedBatches = this.stats.multiDrawBatches = 0;
  }
  unwatch(record, prepared) {
    const watch = transformWatches.get(record.source);
    if (watch?.prepared !== prepared) return;
    if (record.source.updateMatrix === watchedUpdateMatrix) record.source.updateMatrix = watch.original;
    if (record.source.setMatrixAt === watchedSetMatrixAt) record.source.setMatrixAt = watch.setMatrixAt;
    transformWatches.delete(record.source);
  }
  watch(record, prepared) {
    if (transformWatches.get(record.source)?.prepared === prepared) return;
    transformWatches.set(record.source, {batcher:this, prepared, original:record.source.updateMatrix, setMatrixAt:record.source.setMatrixAt});
    record.source.updateMatrix = watchedUpdateMatrix; record.source.setMatrixAt = watchedSetMatrixAt;
  }
  updatePreparedStats() {
    const p = this.prepared;
    this.stats.copiedBytes = p?.bytes || 0; this.stats.sourceMeshes = p?.records.length || 0;
    this.stats.batches = p?.batches.length || 0; this.stats.instances = p?.instances || 0;
    this.stats.instancedBatches = p?.batches.filter(b => b.instanced).length || 0;
    this.stats.multiDrawBatches = this.stats.batches - this.stats.instancedBatches;
  }
  indexPrepared(p) {
    const T = this.T, sourceSet = new Set(p.records.map(r => r.source)), ancestorSet = new Set();
    p.sourceSet = sourceSet;
    p.recordIndex = new Map(p.records.map(record => [record.source, record]));
    p.parents = [];
    for (const parent of new Set(p.records.map(r => r.parent))) {
      const swappable = !parent.matrixAutoUpdate && parent.children.every(child =>
        child.onBeforeRender === T.Object3D.prototype.onBeforeRender && child.onAfterRender === T.Object3D.prototype.onAfterRender);
      p.parents.push({parent, children:parent.children, members:[...parent.children],
        bounds:[Infinity,Infinity,Infinity,-Infinity,-Infinity,-Infinity], frustumState:0,
        records:[], wasVisible:null, renderChildren:parent.children.filter(child => !sourceSet.has(child)), swappable, saved:null});
      for (let a = parent; a; a = a.parent) ancestorSet.add(a);
    }
    p.ancestorSet = ancestorSet;
    p.ancestors = [...ancestorSet].map(object => ({object, parent:object.parent, order:object.renderOrder}));
    const geometries = new Set(p.records.map(r => r.geometry)), unique = new Set();
    const snapshots = p.geometries.concat(...p.batches.map(b => b.geometrySnapshots || []));
    p.geometries = snapshots.filter(s => geometries.has(s.geometry) && !unique.has(s.geometry) && unique.add(s.geometry));
    const buffers = new Map();
    for (const geometry of p.geometries) {
      for (const attribute of geometry.attributes) if (!buffers.has(attribute.attribute)) buffers.set(attribute.attribute, attribute);
      if (geometry.index && !buffers.has(geometry.index)) buffers.set(geometry.index, geometry.indexSnapshot);
    }
    p.buffers = [...buffers.values()];
    p.geometryIndex=unique;p.bufferIndex=new Set(buffers.keys());
    const parents = new Map(p.parents.map(state => [state.parent, state]));
    p.parentIndex = parents;
    for (const batch of p.batches) {
      batch.visibleSources = batch.visibleInstances = 0;
      let slot=0;
      for (const record of batch.records) {
        record.batchSlot=slot++;record.batchRecord = batch;
        if (record.pass) { batch.visibleSources++; batch.visibleInstances += record.count; }
      }
    }
    for (let i=0;i<p.records.length;i++) {
      const record=p.records[i];
      record.rosterSlot=i;
      this.addToParent(parents.get(record.parent),record);
    }
    p.parentBoundsDirty = true;
    p.hiddenRecords = p.records.filter(r => !r.parentState.swappable);
  }
  addToParent(state, record) {
    state.packed = null;
    if (!record.source.userData.assetStaticPlacement || !record.source.frustumCulled) state.dynamic = true;
    record.parentState = state;
    state.records.push(record);
    const b = state.bounds, s = record.sphere;
    b[0] = Math.min(b[0],s.center.x-s.radius); b[1] = Math.min(b[1],s.center.y-s.radius); b[2] = Math.min(b[2],s.center.z-s.radius);
    b[3] = Math.max(b[3],s.center.x+s.radius); b[4] = Math.max(b[4],s.center.y+s.radius); b[5] = Math.max(b[5],s.center.z+s.radius);
  }

  // Extending a known geometry changes membership and conservative bounds
  // only. The cohort already owns the validated geometry/buffer snapshots.
  appendRecords(p, additions) {
    for (const r of additions) {
      const parent = r.parent;
      let state = p.parentIndex.get(parent);
      if (!state) {
        state = {parent, bounds:[Infinity,Infinity,Infinity,-Infinity,-Infinity,-Infinity],
          frustumState:0, records:[], wasVisible:null, saved:null};
        p.parentIndex.set(parent, state);
        p.parents.push(state);
        for (let a = parent; a && !p.ancestorSet.has(a); a = a.parent) {
          p.ancestorSet.add(a);
          p.ancestors.push({object:a, parent:a.parent, order:a.renderOrder});
        }
      }
      p.sourceSet.add(r.source);
      p.recordIndex.set(r.source, r);
      r.rosterSlot=p.records.length;
      p.records.push(r);
      this.addToParent(state, r);
      this.dirtyParents.add(parent);
    }
    if (additions.length) p.parentBoundsDirty = true;
  }

  // Crossing a cache boundary typically detaches a handful of parents from
  // a prepared set with thousands of sources. Preserve all unrelated records,
  // culling arrays and transform watches, including on a partial fallback.
  removeRecords(p, changes) {
    const removed = changes.removals;
    if (!removed.size) return;
    const affected = new Set();
    for (const r of removed) {
      p.recordIndex.delete(r.source);
      p.sourceSet.delete(r.source);
      affected.add(r.parentState);
      this.dirtyParents.add(r.parent);
      const b = r.batchRecord;
      if (r.pass) { b.visibleSources--; b.visibleInstances -= r.count; }
      b.commandOrder = null;
      // The flat roster is only for ownership and validation. Opaque and
      // transparent order come from the independent material/source lists.
      const last=p.records.pop();
      if(last!==r){
        p.records[r.rosterSlot]=last;
        last.rosterSlot=r.rosterSlot;
      }
      r.rosterSlot=-1;
    }
    for (const state of affected) {
      const records = state.records;
      state.records = [];
      if (state.parent.scraplabRetired && !state.parent.parent) {
        p.parentIndex.delete(state.parent);
        continue;
      }
      state.dynamic = false;
      state.bounds = [Infinity,Infinity,Infinity,-Infinity,-Infinity,-Infinity];
      for (const r of records) if (!removed.has(r)) this.addToParent(state, r);
      if (!state.records.length) p.parentIndex.delete(state.parent);
    }
    if (p.parents.length !== p.parentIndex.size) {
      p.parents = p.parents.filter(s => s.records.length);
      const keep = new Set();
      for (const s of p.parents) {
        for (let a = s.parent; a && !keep.has(a); a = a.parent) keep.add(a);
      }
      p.ancestors = p.ancestors.filter(a => keep.has(a.object));
      p.ancestorSet = new Set(p.ancestors.map(a => a.object));
    }
    p.parentBoundsDirty = true;
    // A still-live cohort can reuse even its currently offscreen geometry.
    // Drop its validation inputs only when that cohort is actually retired.
    if (changes.retired) {
      const keep = new Set(), buffers = new Set();
      for (const b of p.batches) for (const input of b.geometrySnapshots) {
        if (keep.has(input.geometry)) continue;
        keep.add(input.geometry);
        for (const a of input.attributes) buffers.add(a.attribute);
        if (input.index) buffers.add(input.index);
      }
      p.geometries = p.geometries.filter(g => keep.has(g.geometry));
      p.buffers = p.buffers.filter(a => buffers.has(a.attribute));
      p.geometryIndex = keep;
      p.bufferIndex = buffers;
    }
  }

  refreshParentLists(p,states) {
    for (const s of states) {
      s.children=s.parent.children;s.members=[...s.children];
      s.renderChildren=s.children.filter(child=>!p.sourceSet.has(child));
      s.swappable=!s.parent.matrixAutoUpdate&&s.children.every(child=>
        child.onBeforeRender===this.T.Object3D.prototype.onBeforeRender&&child.onAfterRender===this.T.Object3D.prototype.onAfterRender);
    }
    p.hiddenRecords=p.parents.filter(s=>!s.swappable).flatMap(s=>s.records);
  }

  // Both sets have passed validation and their materials are disjoint. Keep
  // the live root, watches, culling arrays and indexes. Merging a small wave
  // must not rebuild every retained parent and buffer in one promise callback.
  mergePrepared(live,addition) {
    this.appendRecords(live,addition.records);
    for(const b of addition.batches)live.root.add(b.batch);
    live.batches.push(...addition.batches);
    for(const g of addition.geometries)if(!live.geometryIndex.has(g.geometry)){
      live.geometryIndex.add(g.geometry);live.geometries.push(g);
    }
    for(const b of addition.buffers)if(!live.bufferIndex.has(b.attribute)){
      live.bufferIndex.add(b.attribute);live.buffers.push(b);
    }
    live.instances+=addition.instances;live.bytes+=addition.bytes;
    live.revision=addition.revision;live.sceneryPlanned=false;
    for(const r of addition.records)this.watch(r,live);
    this.refreshParentLists(live,addition.parents.map(s=>live.parentIndex.get(s.parent)));
    this.dirtyParents.clear();
    addition.root.clear();addition.batches=[];addition.records=[];
    return live;
  }

  patchKnownInstances(p, b, sourceCount, changes) {
    // Keep complete material cohorts live when streaming only changes instances
    // of geometry already uploaded by that cohort. No asynchronous full-scene
    // rebuild, geometry compaction or new shader variant is required here.
    const T = this.T, remove = [], add = [], material = b.material;
    if (!materialEligible(T, material) || material.onBeforeCompile !== b.compile || material.customProgramCacheKey !== b.cacheKey || !omissionsValid(T, b)) return false;
    const {chunkParents, matrix} = changes;
    for (const source of changes.byMaterial.get(material) || []) {
      const record = p.recordIndex.get(source);
      if (record?.material === material) {
        if (source.parent !== record.parent) { remove.push(record); if (!source.parent) continue; }
        else {
          // A notified mutation of an existing source is deliberately handled
          // by the original conservative retirement path. Removal/re-attachment
          // below is the only source update this fast path accepts.
          return false;
        }
      }
      const materials = Array.isArray(source.material) ? source.material : [source.material];
      if (!materials.includes(material) || !source.parent) continue;
      if (materials.length !== 1 || !source.isInstancedMesh || !source.userData?.assetExact || !source.userData?.assetSharedGeometry ||
        !chunkParents.has(source.parent) || source.matrixAutoUpdate || !identity(source.matrix) || !identity(source.matrixWorld) ||
        source.layers.mask !== 1 || source.renderOrder !== 0 || source.castShadow || source.receiveShadow ||
        source.onBeforeRender !== T.Object3D.prototype.onBeforeRender || source.onAfterRender !== T.Object3D.prototype.onAfterRender ||
        source.instanceColor || source.morphTexture || !Number.isInteger(source.count) || source.count < 1 || source.count > source.instanceMatrix.count ||
        source.updateMatrix !== T.Object3D.prototype.updateMatrix || source.setMatrixAt !== T.InstancedMesh.prototype.setMatrixAt ||
        (b.instanced ? source.geometry !== b.batch.geometry : !b.geometryIds.has(source.geometry))) return false;
      for (let a = source.parent; a; a = a.parent) if (a.matrixAutoUpdate || !identity(a.matrix) || !identity(a.matrixWorld) || a.renderOrder !== 0) return false;
      for (let i = 0; i < source.count; i++) { source.getMatrixAt(i, matrix); if (!matrix.elements.every(Number.isFinite) || matrix.determinant() <= 0) return false; }
      if (record?.batchRecord !== b || remove.includes(record)) add.push(source);
    }
    if (!remove.length && !add.length) return true;
    // invalidate() cancels preparation synchronously, but its staged buffers
    // survive until the next asynchronous checkpoint. Do not grow retained
    // cohorts or consume its source/instance reservation during that interval.
    const growth=this.staging?.liveLimit;
    if (add.length && this.building && !growth) return false;
    const limit=growth||this.options;
    // Source geometry is immutable between explicit invalidations. Check its
    // compact-copy inputs before extending an existing GPU allocation.
    for (const snapshot of b.geometrySnapshots) {
      if (!geometryUnchanged(snapshot)) return false;
      if (snapshot.indexSnapshot && !bufferUnchanged(snapshot.indexSnapshot)) return false;
      for (const attr of snapshot.attributes) if (!bufferUnchanged(attr)) return false;
    }
    const removedCount = remove.reduce((sum,r) => sum+r.count, 0), addedCount = add.reduce((sum,s) => sum+s.count, 0),
      count = b.instances-removedCount+addedCount;
    if (sourceCount-remove.length+add.length > limit.maxSources || p.instances-removedCount+addedCount > limit.maxInstances) return false;
    let capacity = b.capacity, bytes = b.bytes;
    const capacityBytes = size => {
      if (b.instanced) return size*64;
      const matrixEdge = Math.max(4,4*Math.ceil(Math.sqrt(4*size)/4)), indirectEdge = Math.ceil(Math.sqrt(size));
      return b.geometryBytes + matrixEdge*matrixEdge*16 + indirectEdge*indirectEdge*4 + size*8;
    };
    if (count > capacity) {
      capacity = Math.max(count, capacity+32, Math.ceil(capacity*1.5)); bytes = capacityBytes(capacity);
      // Count the transient old allocation as well as its replacement. If the
      // growth reserve does not fit, attempt exact capacity before falling back.
      if (p.bytes+bytes > limit.maxBytes) { capacity=count; bytes=capacityBytes(capacity); }
      if (p.bytes+bytes > limit.maxBytes) return false;
    }
    // All validation and budget decisions precede the first mutation.
    if (capacity !== b.capacity) {
      if (b.instanced) {
        const next = new T.InstancedBufferAttribute(new Float32Array(capacity*16),16).setUsage(T.DynamicDrawUsage);
        next.array.set(b.batch.instanceMatrix.array);
        // InstancedMesh disposal releases only its instance attributes/VAOs;
        // shared source geometry and material remain owned by the asset cache.
        b.batch.dispose(); b.batch.instanceMatrix = next;
      } else b.batch.setInstanceCount(capacity);
      p.bytes += bytes-b.bytes; b.bytes=bytes; b.capacity=capacity; this.stats.instanceCapacityGrows++;
    }
    if (remove.length) retireScenery(p,b.scenery);
    for (const r of remove) {
      changes.removals.add(r);
      this.unwatch(r,p);
      if (!b.instanced) for (const id of r.ids) { b.batch.deleteInstance(id); b.owners[id]=null; }
    }
    if (remove.length) {
      b.records = b.records.filter(r => !changes.removals.has(r));
      for(let i=0;i<b.records.length;i++)b.records[i].batchSlot=i;
    }
    const ids=b.batch._availableInstanceIds;
    const slots=!b.instanced && T.REVISION==='185' && addedCount>1 && Array.isArray(ids) &&
      ids.length>=16 && b.batch.addInstance===T.BatchedMesh.prototype.addInstance ?
      ids.sort((a,b)=>b-a) : null;
    for (const source of add) {
      if (source.boundingSphere === null) source.computeBoundingSphere();
      const r = {source,material,geometry:source.geometry,parent:source.parent,instanceMatrix:source.instanceMatrix,
        instanceArray:source.instanceMatrix.array,instanceVersion:source.instanceMatrix.version,count:source.count,first:0,ids:[],z:0,pass:null,visible:false,
        sphere:source.boundingSphere,sphereValues:[...source.boundingSphere.center.toArray(),source.boundingSphere.radius],
        before:source.onBeforeRender,after:source.onAfterRender,updateMatrix:source.updateMatrix,setMatrixAt:source.setMatrixAt};
      if (!b.instanced) for (let i=0;i<source.count;i++) {
        const id=reuseInstance(b.batch,b.geometryIds.get(source.geometry),slots);source.getMatrixAt(i,matrix);b.batch.setMatrixAt(id,matrix);
        r.ids.push(id);b.owners[id]={record:r,instance:i};
      }
      r.batchRecord = b;
      if (b.scenery) appendScenery(p,b,r,matrix,changes.style??=new T.Vector4());
      changes.additions.push(r);
      r.batchSlot=b.records.length;
      b.records.push(r);this.watch(r,p);
    }
    p.instances += count-b.instances;b.instances=count;b.dirty=true;b.commandRecords=null;
    this.stats.patchedBatches++;this.stats.patchedSources+=remove.length+add.length;
    return true;
  }
  detachSources(p,b,departures,changes) {
    const run=b.scenery;
    let n=0;
    for(const r of departures){
      changes.removals.add(r);
      this.unwatch(r,p);
      if(!b.instanced)for(const id of r.ids){b.batch.deleteInstance(id);b.owners[id]=null}
      if(run){
        for(let id=r.sceneryStart,end=id+r.count;id<end;id++){
          run.batch.setVisibleAt(id,false);
          run.owner[id]=null;
        }
        const last=run.ordered.pop();
        if(last!==r){
          run.ordered[r.runSlot]=last;
          last.runSlot=r.runSlot;
        }
      }
      const last=b.records.pop();
      if(last!==r){
        b.records[r.batchSlot]=last;
        last.batchSlot=r.batchSlot;
      }
      n+=r.count;
    }
    if(run){run.commandOrder=null;resetSceneryOrder(run)}
    p.instances-=n;b.instances-=n;
    b.dirty=true;b.commandRecords=null;
    this.stats.patchedBatches++;this.stats.patchedSources+=departures.length;
  }
  flushInvalidations() {
    const p = this.prepared;
    if (!p) { this.dirtyParents.clear(); this.dirtySources.clear(); this.membershipDirty = false; return; }
    if (!this.membershipDirty) return;
    const changes = {byMaterial:new Map(), additions:[], removals:new Set(), retired:false, matrix:new this.T.Matrix4(),
      chunkParents:new Set([...this.owner.chunks.values()].filter(c => !c.disposed).map(c => c.group))};
    const enqueue = (material, source) => {
      let set = changes.byMaterial.get(material);
      if (!set) changes.byMaterial.set(material, set = new Set());
      set.add(source);
    };
    for (const source of this.dirtySources) {
      const previous = p.recordIndex.get(source);
      if (previous) enqueue(previous.material, source);
      if (!source.parent) continue;
      if (Array.isArray(source.material)) for (const m of source.material) enqueue(m, source);
      else enqueue(source.material, source);
    }
    // Whole retiring parents are already partitioned into source records.
    // Avoid re-hashing their meshes three times and repeating geometry
    // validation for removals from an otherwise immutable GPU allocation.
    for (const parent of this.dirtyParents) {
      if (!parent?.scraplabRetired) continue;
      const state=p.parentIndex.get(parent);
      if (!state) continue;
      for (const r of state.records) {
        const b=r.batchRecord;
        if (r.source.parent) {
          enqueue(r.material,r.source);
          if (r.material!==r.source.material) enqueue(r.source.material,r.source);
        } else (b.departures??=[]).push(r);
      }
    }
    let sourceCount = p.records.length;
    p.batches = p.batches.filter(b => {
      const departures=b.departures;
      if (!departures && !changes.byMaterial.has(b.material)) return true;
      if (departures) {
        b.departures=null;
        if(!changes.byMaterial.has(b.material)){
          this.detachSources(p,b,departures,changes);
          sourceCount-=departures.length;
          if(b.records.length)return true;
          retireScenery(p,b.scenery);changes.retired=true;
          b.batch.removeFromParent();b.batch.dispose();p.bytes-=b.bytes;
          this.stats.retiredBatches++;
          return false;
        }
        for (const r of departures) enqueue(b.material,r.source);
      }
      const previousSources = b.records.length, patched = this.patchKnownInstances(p,b,sourceCount,changes);
      if (patched) sourceCount += b.records.length-previousSources;
      if (patched && b.records.length) return true;
      retireScenery(p,b.scenery);
      if (!patched) this.stats.persistentFallbacks++;
      changes.retired = true;
      for (const r of b.records) { changes.removals.add(r); this.unwatch(r, p); }
      sourceCount -= b.records.length;
      b.batch.removeFromParent(); b.batch.dispose(); p.bytes -= b.bytes; p.instances -= b.instances;
      this.stats.retiredBatches++; return false;
    });
    this.membershipDirty = false;
    if (!p.batches.length) { this.releasePrepared(); return; }
    // Include newly attached unbatched children in each borrowed child list;
    // otherwise keeping the old list would silently hide arriving map content.
    this.removeRecords(p, changes);
    {
      this.appendRecords(p, changes.additions);
      // Most arriving decals/proxies use unrelated materials. Refresh only
      // their owning chunk's borrowed child list, not every resident geometry,
      // source record and buffer index. Unknown owners retain the safe scan.
      const states = this.dirtyParents.has(null) ? p.parents : [...this.dirtyParents].map(parent => p.parentIndex.get(parent)).filter(Boolean);
      this.refreshParentLists(p,states);
    }
    this.dirtyParents.clear(); this.dirtySources.clear(); p.revision = this.revision; this.updatePreparedStats();
  }
  destroy(p) {
    p.details?.dispose();
    if(p.scenery)for(const run of p.scenery)retireScenery(p,run);
    p.root.removeFromParent(); p.root.visible = false;
    for (const record of p.batches) record.batch.dispose();
    for (const r of p.records) this.unwatch(r, p);
    p.root.clear(); p.batches.length = 0;
  }

  supported(renderer, scene, camera) {
    if (!renderer?.sortObjects || !camera || camera.isArrayCamera || !scene?.isScene || scene.matrixAutoUpdate ||
        scene.onBeforeRender !== this.T.Object3D.prototype.onBeforeRender || scene.onAfterRender !== this.T.Object3D.prototype.onAfterRender ||
        !identity(scene.matrix) || !identity(scene.matrixWorld)) return false;
    if (this.extensionRenderer !== renderer) {
      this.extensionRenderer = renderer;
      try { this.extensionAvailable = !!renderer.getContext()?.getExtension('WEBGL_multi_draw'); } catch { this.extensionAvailable = false; }
    }
    return this.extensionAvailable && !renderer.getContext()?.isContextLost?.();
  }

  settled() {
    const o = this.owner;
    return !this.disposed && !o?.disposed && o?.streamingActive && o.root?.visible &&
      o.transitionTarget === 1 && o.visibilityAlpha >= .999 &&
      !o.fetching && !o.refining && !o.fetchQueue?.length && !o.refineQueue?.length;
  }

  prepareScenery(p,renderer,camera) {
    if (this.sceneryTask||this.building||this.needsRebuild||p.sceneryPlanned||!this.settled()||
        !camera.isOrthographicCamera||!renderer.scraplabOverhead||this.T.REVISION!=='185')return;
    p.sceneryPlanned=true;
    const revision=this.revision,valid=()=>this.prepared===p&&revision===this.revision&&!this.disposed;
    let deadline=now()+2;
    const checkpoint=async()=>{
      if (now()>=deadline){await pause();deadline=now()+2}
      if(!valid())throw Error('Cancelled scenery preparation');
    };
    const work=async()=>{
      const plans=sceneryRuns(this.T,p.batches,renderer.scraplabOrderedOpaque===null,
        renderer.renderLists?.get(this.context.scene,0).opaque);
      for(const plan of plans){
        const run=await assembleScenery(this.T,plan,this.options.maxBytes-p.bytes,checkpoint);
        if(!run)continue;
        try{
          if(!valid())return;
          await this.warmup([run.batch]);
          if(!valid())return;
          publishScenery(p,run);
          this.stats.copiedBytes=p.bytes;
        }finally{if(!p.scenery?.has(run))retireScenery(null,run)}
        await checkpoint();
      }
    };
    this.sceneryTask=work().catch(error=>{
      if(valid())this.stats.sceneryFailure=error.message;
    }).finally(()=>{this.sceneryTask=null;if(!valid())p.sceneryPlanned=false});
  }

  startPreparation(renderer, scene, camera) {
    if (this.prepared && !this.needsRebuild || this.building || this.sceneryTask || this.state === 'UNBATCHABLE') return;
    const o = this.owner, early = !this.settled();
    if (early) {
      if (this.streamingWave >= this.options.streamingStages || !o.streamingActive || !o.root.visible ||
          o.transitionTarget !== 1 || o.visibilityAlpha < .999 || !(o.stats?.models >= this.nextStreaming)) return;
      this.streamingWave++;
      this.nextStreaming = o.stats.models + this.options.streamingStep;
    } else if (now() - this.dirtySince < this.options.stableDelay) return;
    const stage = this.staging = early ? {changed:new Set(),retained:this.prepared} : null;
    const revision = this.revision; this.state = 'PREPARING';
    const cancelled = new Promise(resolve => { this.cancelPreparation = resolve; });
    const task = this.prepare(renderer, scene, camera, revision, cancelled, stage).then(prepared => {
      if (!prepared) return;
      if (stage && this.staging === stage) {
        // Refresh borrowed child lists before validation. Any removed/replaced
        // snapshot source will fail parent/geometry validation. No partial
        // cohort is rendered before additions have passed flushInvalidations.
        if (stage.retained) this.flushInvalidations();
        const live = this.prepared, limit = this.options;
        if (stage.retained !== live || live && (!this.validateFrame(live) ||
            live.bytes + prepared.bytes > limit.maxBytes || live.instances + prepared.instances > limit.maxInstances ||
            live.records.length + prepared.records.length > limit.maxSources ||
            live.batches.length + prepared.batches.length > limit.maxGroups)) {
          this.destroy(prepared); this.stats.cancellations++; this.state = 'WAITING'; return;
        }
        prepared.revision = this.revision;
        this.refreshParentLists(prepared,prepared.parents);
      }
      if (this.disposed || this.owner.disposed || prepared.revision !== this.revision || !this.validate(prepared)) {
        if (stage) this.stats.streamingRejection = stage === this.staging ? 'publication validation' : 'superseded';
        this.destroy(prepared); this.stats.cancellations++;
        if (!this.disposed && (stage || revision === this.revision)) { this.state = 'WAITING'; this.dirtySince = now(); }
        return;
      }
      if (stage && !prepared.batches.length) { this.destroy(prepared); this.state = 'WAITING'; return; }
      if (!prepared.batches.length) { this.destroy(prepared); this.state = this.prepared ? 'READY' : 'UNBATCHABLE'; this.needsRebuild = false; return; }
      const retained = this.prepared;
      if(retained)prepared=this.mergePrepared(retained,prepared);
      // Finalized model matrices are immutable in the owner. Its explicit
      // updateMatrix path invalidates before any transform change. Future raw
      // matrix-element writes must call owner.renderBatcher.invalidate first.
      // Watching the method avoids comparing 32 matrix elements per source on
      // every frame, and does not alter the renderer's static-matrix traversal.
      if(!retained){
        for (const record of prepared.records) this.watch(record,prepared);
        prepared.watched=true;
        this.prepared=prepared;scene.add(prepared.root);
      }
      this.state='READY'; this.needsRebuild = false; this.stats.builds++;
      if (stage) {
        for (const mesh of stage.changed) if (mesh.parent && !prepared.sourceSet.has(mesh)) {
          this.dirtySources.add(mesh); this.dirtyParents.add(mesh.parent); this.membershipDirty = true;
        }
        this.stats.streamingBuilds++;
        this.needsRebuild = true;
        this.state = 'WAITING';
      }
      this.updatePreparedStats();
    }).catch(error => {
      if (stage) this.stats.streamingRejection = error.message;
      if (stage || revision !== this.revision || this.disposed) { this.stats.cancellations++; if (!this.disposed) this.state = 'WAITING'; }
      else { this.stats.failure = error?.message || String(error); this.state = 'UNBATCHABLE'; }
    }).finally(() => { if (this.building === task) { this.building = null; this.cancelPreparation = null; this.staging = null; } });
    this.building = task;
  }

  async prepare(renderer, scene, camera, revision, cancelled, stage = null) {
    const T = this.T, o = this.owner, retained = this.prepared, retainedMaterials = new Set(retained?.batches.map(b => b.material) || []),
      limit = { ...this.options, maxBytes:this.options.maxBytes-(retained?.bytes || 0),
        maxSources:this.options.maxSources-(retained?.records.length || 0),
        maxInstances:this.options.maxInstances-(retained?.instances || 0), maxGroups:this.options.maxGroups-(retained?.batches.length || 0) };
    if (stage && retained) {
      // Split unused capacity up front. Live appends may grow between
      // checkpoints but cannot consume the staged build's reservation.
      const live = stage.liveLimit = {};
      for (const key of ['maxBytes','maxSources','maxInstances']) {
        limit[key]=Math.floor(limit[key]*.75);
        live[key]=this.options[key]-limit[key];
      }
    }
    let deadline = now() + limit.workMs;
    const checkpoint = async () => {
      if (this.disposed || o.disposed || (stage ? this.staging !== stage : revision !== this.revision)) throw Error('Batch preparation cancelled');
      if (now() >= deadline) { await pause(); deadline = now() + limit.workMs; }
      if (this.disposed || o.disposed || (stage ? this.staging !== stage : revision !== this.revision)) throw Error('Batch preparation cancelled');
    };
    await pause(); await checkpoint();
    const p = { root: new T.Group(), records: [], parents: [], ancestors: [], geometries: [], buffers: [], batches: [], bytes: 0,
      instances: 0, cameraSignature: [], revision, scene, ownerRoot: o.root };
    p.root.name = 'Opaque installed-asset draw batches'; p.root.visible = false; p.root.matrixAutoUpdate = false;
    const seenGeometries = new Set();
    const groups = new Map(), blocked = new Set(), chunkParents = new Set([...o.chunks.values()].filter(c => !c.disposed).map(c => c.group));
    const matrix = new T.Matrix4(), raw = [];
    try {
      // Include hidden resident chunks too: ordinary pan/layer visibility can
      // reuse the same copies without another build or new detail filtering.
      scene.traverse(object => {
        if (object.isMesh && !object.userData.scraplabRenderFacade) raw.push(object);
      });
      if (raw.length > this.options.maxSources * 3) return p;
      for (const mesh of raw) {
        const materials = Array.isArray(mesh.material) ? mesh.material : [mesh.material];
        if (materials.length === 1 && retainedMaterials.has(materials[0])) continue;
        if (materials.length !== 1) { for (const m of materials) blocked.add(m); continue; }
        const material = materials[0], schema = attributeSchema(T, mesh.geometry), r = mesh.geometry?.attributes.position ? range(mesh.geometry) : null;
        let allowed = mesh.isInstancedMesh && mesh.userData?.assetExact && mesh.userData?.assetSharedGeometry &&
          chunkParents.has(mesh.parent) && !mesh.matrixAutoUpdate && identity(mesh.matrix) && identity(mesh.matrixWorld) &&
          mesh.layers.mask === 1 && mesh.renderOrder === 0 && !mesh.castShadow && !mesh.receiveShadow &&
          mesh.onBeforeRender === T.Object3D.prototype.onBeforeRender && mesh.onAfterRender === T.Object3D.prototype.onAfterRender &&
          mesh.updateMatrix === T.Object3D.prototype.updateMatrix &&
          mesh.setMatrixAt === T.InstancedMesh.prototype.setMatrixAt &&
          !mesh.instanceColor && !mesh.morphTexture && schema && materialEligible(T, material) &&
          Number.isInteger(mesh.count) && mesh.count > 0 && mesh.count <= mesh.instanceMatrix.count &&
          mesh.geometry.attributes.position.count <= limit.maxGeometryVertices && r.end - r.start <= limit.maxGeometryIndices;
        if (allowed) for (let parent = mesh.parent; parent; parent = parent.parent) {
          if (parent.matrixAutoUpdate || !identity(parent.matrix) || !identity(parent.matrixWorld) || parent.renderOrder !== 0) { allowed = false; break; }
        }
        if (allowed) for (let i = 0; i < mesh.count; i++) {
          mesh.getMatrixAt(i, matrix);
          if (!matrix.elements.every(Number.isFinite) || matrix.determinant() <= 0) { allowed = false; break; }
        }
        if (!allowed) blocked.add(material);
        else {
          let group = groups.get(material);
          if (!group) groups.set(material, group = { material, meshes: [], schemas: new Set() });
          group.meshes.push(mesh); group.schemas.add(schema);
        }
        await checkpoint();
      }
      for (const group of groups.values()) {
        if (blocked.has(group.material) || p.batches.length >= limit.maxGroups) continue;
        if (group.meshes.length<2 && !(renderer.scraplabOrderedOpaque===null && group.material.scraplabOverhead &&
            group.meshes[0].userData.assetStaticPlacement)) continue;
        // Do not split a material cohort: that would reorder coplanar sources.
        // Some installed FBX parts differ only by attributes their shader never
        // reads. Normalize only those mismatched cohorts in private copies;
        // sources and their full invalidation snapshots remain authoritative.
        const omittedAttributes = [];
        if (group.schemas.size !== 1) {
          for (const name of ['color', 'uv2']) if (unusedAttribute(T, group.material, name)) omittedAttributes.push(name);
          const schemas = new Set(group.meshes.map(mesh => attributeSchema(T, mesh.geometry, omittedAttributes)));
          if (schemas.size !== 1 || schemas.has(null)) continue;
        }
        const count = group.meshes.reduce((n, mesh) => n + mesh.count, 0), sources = [...new Set(group.meshes.map(mesh => mesh.geometry))];
        if (p.records.length + group.meshes.length > limit.maxSources || p.instances + count > limit.maxInstances) continue;
        const instanced = sources.length === 1;
        const rough = instanced ? 0 : sources.reduce((n, g) => n + compactByteLimit(g, omittedAttributes), 0);
        if (p.bytes + (instanced ? count * 64 : rough * 2 + count * 96) > limit.maxBytes) continue;
        const sourceSnapshots = sources.map(geometrySnapshot);
        const geometries = [];
        let batch = null;
        try {
          // One geometry/material cohort can use hardware instancing directly:
          // no geometry copy and no per-placement multi-draw command or matrix
          // texture fetches. Mixed geometries still preserve exact source order
          // in a BatchedMesh instead of reordering them by geometry.
          if (!instanced) for (const source of sources) { geometries.push(await compactGeometry(T, source, checkpoint, omittedAttributes)); await checkpoint(); }
          const bytes = instanced ? count * 64 : copiedBytes(geometries, count);
          if (p.bytes + bytes + rough > limit.maxBytes) continue;
          const vertices = geometries.reduce((n, g) => n + g.attributes.position.count, 0), indices = geometries.reduce((n, g) => n + g.index.count, 0);
          batch = instanced ? new T.InstancedMesh(sources[0], group.material, count) : new T.BatchedMesh(count, vertices, indices, group.material);
          batch.name = 'Installed opaque material batch'; batch.matrixAutoUpdate = false;
          batch.userData.scraplabRenderFacade = true;
          batch.frustumCulled = false;
          if (instanced) {
            batch.instanceMatrix.setUsage(T.DynamicDrawUsage);
            // Source spheres govern culling. This facade is the only rendered
            // object with its material, so its own opaque sort sphere is unused.
            batch.boundingSphere = new T.Sphere(new T.Vector3(), 1);
          } else {
            batch.perObjectFrustumCulled = false;
            // Three r185's renderer checks colorTexture while BatchedMesh owns
            // _colorsTexture. Undefined otherwise causes a program-cache miss
            // every draw. Keep the alias local and preserve any future native API.
            if (!('colorTexture' in batch) && '_colorsTexture' in batch) Object.defineProperty(batch, 'colorTexture', {
              configurable: true, get: colorTexture
            });
          }
          const geometryIds = new Map(), owners = [], records = [];
          if (!instanced) for (let i = 0; i < sources.length; i++) { geometryIds.set(sources[i], batch.addGeometry(geometries[i])); await checkpoint(); }
          let instanceOffset = 0;
          for (const source of group.meshes) {
            if (source.boundingSphere === null) source.computeBoundingSphere();
            const record = { source, material: group.material, geometry: source.geometry, parent: source.parent,
              instanceMatrix: source.instanceMatrix, instanceArray: source.instanceMatrix.array, instanceVersion: source.instanceMatrix.version,
              count: source.count, first: instanceOffset, ids: [], z: 0, pass: null, visible: false,
              sphere: source.boundingSphere, sphereValues: [...source.boundingSphere.center.toArray(), source.boundingSphere.radius],
              before: source.onBeforeRender, after: source.onAfterRender, updateMatrix: source.updateMatrix, setMatrixAt: source.setMatrixAt };
            records.push(record);
            if (instanced) batch.instanceMatrix.array.set(source.instanceMatrix.array.subarray(0, source.count * 16), instanceOffset * 16);
            else for (let i = 0; i < source.count; i++) {
                const id = batch.addInstance(geometryIds.get(source.geometry)); source.getMatrixAt(i, matrix); batch.setMatrixAt(id, matrix);
                record.ids.push(id);
                owners[id] = { record, instance: i };
                if ((i & 1023) === 0) await checkpoint();
              }
            instanceOffset += source.count;
            await checkpoint();
          }
          const batchRecord = { batch, records, instanced, bytes, instances:count, capacity:count, geometryIds, owners, geometrySnapshots:sourceSnapshots,
            geometryBytes:instanced?0:bytes-copiedBytes([],count), commandRecords: null, dirty: true, material: group.material,
            compile: group.material.onBeforeCompile, cacheKey: group.material.customProgramCacheKey, omittedAttributes };
          batch.scraplabWaterTest=waterBatchTest(batchRecord);
          if (!instanced) {
            installCommandWriter(T, batchRecord);
          }
          p.batches.push(batchRecord); p.root.add(batch); batch = null;
          p.records.push(...records); p.bytes += bytes; p.instances += count;
          for (const snapshot of sourceSnapshots) if (!seenGeometries.has(snapshot.geometry)) {
            seenGeometries.add(snapshot.geometry);
            p.geometries.push(snapshot);
          }
        } finally { batch?.dispose(); for (const geometry of geometries) geometry.dispose(); }
        await checkpoint();
      }
      this.indexPrepared(p);
      p.frustum = new T.Frustum(); p.projection = new T.Matrix4(); p.point = new T.Vector3();
      await checkpoint();
      // During first-load staging the child lists can grow even across this
      // checkpoint. Publication rebuilds those lists, then validates every
      // source and buffer synchronously before any facade becomes visible.
      if (!stage && !this.validate(p)) throw Error('Source scene changed during batch preparation');
      // Facades introduce batching shader variants too. Use the same complete
      // light/output warmup without reparenting or exposing the prepared root.
      if (p.batches.length && typeof renderer.compileAsync === 'function') {
        this.setWarmContext(renderer, scene, camera);
        const compile = this.warmup(p.batches.map(value => value.batch));
        let timeout;
        try { await Promise.race([compile, cancelled, new Promise(resolve => { timeout = setTimeout(resolve, 1500); })]); }
        finally { clearTimeout(timeout); }
        await checkpoint();
      }
      return p;
    } catch (error) { this.destroy(p); throw error; }
  }

  validate(p) {
    const T = this.T;
    if (this.disposed || this.owner.disposed || p.revision !== this.revision || p.ownerRoot !== this.owner.root) return false;
    for (const a of p.ancestors) if (a.object.parent !== a.parent || a.object.renderOrder !== a.order || a.object.matrixAutoUpdate ||
      !identity(a.object.matrix) || !identity(a.object.matrixWorld)) return false;
    for (const s of p.parents) if (s.parent.children !== s.children || !sameArray(s.parent.children, s.members)) return false;
    for (const b of p.batches) if (!materialEligible(T, b.material, false) || b.material.onBeforeCompile !== b.compile || b.material.customProgramCacheKey !== b.cacheKey || !omissionsValid(T, b)) return false;
    for (const g of p.geometries) if (!geometryUnchanged(g)) return false;
    for (const b of p.buffers) if (!bufferUnchanged(b)) return false;
    for (const r of p.records) {
      const s = r.source, sphere = s.boundingSphere;
      if (s.parent !== r.parent || s.material !== r.material || s.geometry !== r.geometry || s.count !== r.count ||
          s.instanceMatrix !== r.instanceMatrix || s.instanceMatrix.array !== r.instanceArray || s.instanceMatrix.version !== r.instanceVersion ||
          s.matrixAutoUpdate || s.updateMatrix !== (p.watched ? watchedUpdateMatrix : r.updateMatrix) ||
          s.setMatrixAt !== (p.watched ? watchedSetMatrixAt : r.setMatrixAt) ||
          (!p.watched && (!identity(s.matrix) || !identity(s.matrixWorld))) || s.instanceColor || s.morphTexture ||
          s.layers.mask !== 1 || s.renderOrder !== 0 || s.castShadow || s.receiveShadow ||
          s.onBeforeRender !== r.before || s.onAfterRender !== r.after || sphere !== r.sphere ||
          sphere.center.x !== r.sphereValues[0] || sphere.center.y !== r.sphereValues[1] ||
          sphere.center.z !== r.sphereValues[2] || sphere.radius !== r.sphereValues[3]) return false;
    }
    return true;
  }

  validateFrame(p) {
    // The owner invalidates synchronously before adding/removing any mesh or
    // disposing its resources. Eligible model geometry/count/buffer schemas
    // are finalized before attachExact and immutable afterward. Any future
    // raw count/geometry/buffer/local-matrix mutation MUST invalidate first;
    // updateMatrix and setMatrixAt already do so through reversible watches.
    // A full audit remains at preparation/publication. Repeating that audit
    // over 14,000 immutable sources each frame costs more than the draw savings.
    if (this.disposed || this.owner.disposed || p.revision !== this.revision || p.ownerRoot !== this.owner.root) return false;
    for (const a of p.ancestors) if (a.object.parent !== a.parent || a.object.renderOrder !== a.order || a.object.matrixAutoUpdate ||
      !identity(a.object.matrix) || !identity(a.object.matrixWorld)) return false;
    for (const b of p.batches) if (!materialEligible(this.T, b.material, false) ||
      b.material.onBeforeCompile !== b.compile || b.material.customProgramCacheKey !== b.cacheKey || !omissionsValid(this.T, b)) return false;
    return true;
  }

  updateCommands(p, camera) {
    camera.updateWorldMatrix(true, false);
    p.projection.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse);
    const elements = p.projection.elements, moved = !sameArray(elements, p.cameraSignature);
    // The section slider moves independently of the camera. Re-evaluate
    // whole-source visibility even for packed parents on a stationary frame.
    const renderer=this.context?.renderer, planes=renderer?.worldPlanes;
    const top=planes?.[0]?.constant, bottom=planes?.[1]?.constant;
    const upper=planes?.[0]?.normal,lower=planes?.[1]?.normal;
    const section=!!(this.owner.terrain?.indoor&&renderer?.scraplabSectioned&&
      upper?.y===-1&&upper.x===0&&upper.z===0&&lower?.y===1&&lower.x===0&&lower.z===0&&
      Number.isFinite(top)&&Number.isFinite(bottom));
    const sectionChanged=p.clipTop!==top||p.clipBottom!==bottom||section!==!!p.memberSection;
    if (sectionChanged) {
      p.memberSection=section;
      p.clipTop=top; p.clipBottom=bottom;
      p.visibilityRevision=(p.visibilityRevision||0)+1;
    }
    // Projected source Z depends only on the Z/W rows. A lateral pan or zoom
    // can change the frustum without changing any source's depth ordering.
    // Use exact equality, including W for perspective projection: no tolerance
    // or assumed camera orientation may conceal an actual ordering change.
    const depthChanged = moved && (p.cameraSignature.length !== 16 || DEPTH_ROWS.some(index => elements[index] !== p.cameraSignature[index]));
    if (moved) { p.cameraSignature = elements.slice(); p.frustum.setFromProjectionMatrix(p.projection, camera.coordinateSystem, camera.reversedDepth); }
    this.stats.lastSourceDraws = this.stats.lastInstanceDraws = 0;
    for (const b of p.batches) {
      if (depthChanged) {
        if (b.visibleSources>1) b.dirty = true;
        if (b.scenery) resetSceneryOrder(b.scenery);
      }
      if (b.materialVisible !== b.material.visible) {
        p.visibilityRevision = (p.visibilityRevision || 0) + 1;
        b.materialVisible = b.material.visible;
      }
    }
    // Every source is a direct chunk child. Read changing ancestor visibility
    // once per chunk, instead of walking that same chain for every model part.
    for (const state of p.parents) {
      const previousClass = state.frustumState;
      state.visible = effectiveVisible(state.parent);
      if (state.visible && (moved || p.parentBoundsDirty || !state.wasVisible)) {
        // Sources have immutable identity world transforms. This conservative
        // union contains every source sphere: fully interior/exterior chunks
        // need one plane test per chunk, not another six per model part.
        const b = state.bounds; let classification = 1;
        let edge = state.edgePlanes, length = 0;
        for (const plane of p.frustum.planes) {
          const n = plane.normal;
          const min = n.x*(n.x>=0?b[0]:b[3])+n.y*(n.y>=0?b[1]:b[4])+n.z*(n.z>=0?b[2]:b[5])+plane.constant;
          if (min >= 1e-7) continue;
          const max = n.x*(n.x>=0?b[3]:b[0])+n.y*(n.y>=0?b[4]:b[1])+n.z*(n.z>=0?b[5]:b[2])+plane.constant;
          if (max < -1e-7) { classification = -1; break; }
          classification = 0;
          // A positive minimum distance already cleared the whole parent
          // at the continue above. Only these remaining planes can cut
          // a child sphere. Keep Three's plane order and full precision.
          if (!state.dynamic) {
            if (!edge) state.edgePlanes = edge = new Float64Array(24);
            edge[length++] = n.x; edge[length++] = n.y;
            edge[length++] = n.z; edge[length++] = plane.constant;
          }
        }
        state.edgeLength = length;
        state.frustumState = classification;
      }
      // Changes below an invisible chunk cannot affect its commands. Clear its
      // former contribution once, then sample all current source flags again
      // when it becomes visible. Foreign or mutable sources always poll all
      // flags. Published model visibility changes are versioned at the owner.
      if (!state.visible && state.wasVisible === false) continue;
      let packed = state.packed;
      if (!state.dynamic && state.visible) {
        if (packed && state.wasVisible &&
            packed.materials === p.visibilityRevision && packed.layers === this.owner.modelVisibilityRevision) {
          if (moved && (!state.frustumState || previousClass !== state.frustumState ||
              (depthChanged && state.frustumState===1))) recull(state, p, depthChanged);
          continue;
        }
        if (!packed) {
          const spheres = new Float64Array(state.records.length * 4);
          const flags = new Uint8Array(state.records.length);
          const points = new Float64Array(state.records.length * 3);
          let offset = 0, index = 0;
          for (const r of state.records) {
            const s = r.sphere;
            // 1 visible layer, 2 drawn, 4 test members on a cut, 8 always
            // test members. Keep custom tests even on interior spheres.
            flags[index] = !r.source.scraplabFrustumTest ? 0 :
              placementPointInSphere(r.source, s, points, 3 * index) ? 4 : 8;
            index++;
            spheres[offset++] = s.center.x; spheres[offset++] = s.center.y;
            spheres[offset++] = s.center.z; spheres[offset++] = s.radius;
          }
          state.packed = packed = {spheres, flags, points};
        }
        packed.materials = p.visibilityRevision;
        packed.layers = this.owner.modelVisibilityRevision;
      }
      let flagIndex = 0;
      for (const r of state.records) {
        const b = r.batchRecord, fresh = r.pass === null, previousPass = r.pass;
        const visible = state.visible && r.source.visible && r.material.visible &&
          (!planes || !renderer.scraplabHiddenBySection?.(r.material,r.source));
        if (moved || visible !== r.visible || r.pass === null || r.frustumCulled !== r.source.frustumCulled) {
          // Eligibility/validation require an identity source world matrix.
          // Its finalized instance sphere is already in world coordinates;
          // avoid copying and transforming it again for every camera frame.
          const pass = visible && (!r.source.frustumCulled || r.parentState.frustumState === 1 ||
            r.parentState.frustumState !== -1 && p.frustum.intersectsSphere(r.sphere) &&
              (!r.source.scraplabFrustumTest||r.source.scraplabFrustumTest(p.frustum)));
          if (pass !== r.pass) {
            if (!b.instanced) for (const id of r.ids) b.batch.setVisibleAt(id, pass);
            if (pass) { b.visibleSources++; b.visibleInstances += r.count; }
            else if (r.pass) { b.visibleSources--; b.visibleInstances -= r.count; }
            r.pass = pass; b.dirty = true; if(b.scenery)updateSceneryPass(b.scenery,r);
          }
          r.frustumCulled = r.source.frustumCulled;
        }
        r.visible = visible;
        if (packed) {
          packed.flags[flagIndex] = (packed.flags[flagIndex]&12) | (visible ? 1 : 0) | (r.pass ? 2 : 0);
          flagIndex++;
        }
        // Invisible records never participate in the depth sort. Refresh on
        // re-entry even if the camera stopped moving while their parent hid.
        if (r.pass && (depthChanged || fresh || !previousPass)) r.z = p.point.copy(r.sphere.center).applyMatrix4(p.projection).z;
      }
      state.wasVisible = state.visible;
    }
    p.parentBoundsDirty = false;
    for (const b of p.batches) {
      // Section changes need no camera motion. Also forget a previous cut
      // on hidden records if the renderer no longer has the same contract.
      if ((section||sectionChanged)&&(moved||sectionChanged||b.dirty)) {
        let skipped=0,empty=0;
        for(const r of b.records){
          if(r.count<2||(!r.pass&&section))continue;
          const clip=section&&renderer.scraplabSectioned(r.material,r.source);
          // A height test is sufficient for cheap parts. Revisit expensive
          // models against the actual camera as well, including on re-entry.
          const fine=clip&&(r.geometry.index||r.geometry.attributes.position).count>=768;
          const high=clip?top:Infinity,low=clip?-bottom:-Infinity;
          if(fine||r.memberTop!==high||r.memberBottom!==low){
            r.memberTop=high;r.memberBottom=low;
            if(filterPlacementDraw(r,fine?p.frustum:null,high,low)){
              b.dirty=true;
              if(b.instanced)b.repack=true;
              if(b.scenery)b.scenery.dirty=true;
            }
          }
          if(r.members&&r.pass){
            skipped+=r.count-r.memberCount;
            if(!r.memberCount)empty++;
          }
        }
        b.skipped=skipped;b.empty=empty;
      }
      this.stats.lastSourceDraws += b.visibleSources-(b.empty||0);
      this.stats.lastInstanceDraws += b.visibleInstances-(b.skipped||0);
      // BatchedMesh's zero-command early return happens after Three has bound
      // its program, uniforms, textures and VAO. Hide empty private facades
      // before traversal so offscreen material cohorts incur none of that work.
      b.batch.visible = b.visibleSources > (b.empty||0);
      if (b.instanced && b.dirty) {
        const ordered = b.commandOrder??=[];
        let n=0;
        if(b.visibleSources)for(const r of b.records)if(r.pass)ordered[n++]=r;
        ordered.length=n;
        if(n>1)ordered.sort(byDrawOrder);
        // Camera motion can leave source order and visibility unchanged. Keep
        // the existing GPU buffer in that case; upload only a changed command.
        if (b.repack || !b.commandRecords || !sameArray(ordered, b.commandRecords)) {
          b.repack=false;
          const array = b.batch.instanceMatrix.array;
          let offset = 0;
          for (const record of ordered) {
            const from=record.source.instanceMatrix.array;
            if(record.members){
              for(let j=0;j<record.memberCount;j++){
                const start=record.members[j]*16;
                for(let k=0;k<16;k++)array[offset+k]=from[start+k];
                offset+=16;
              }
            }else{
              const count=record.count*16;
              array.set(from.subarray(0,count),offset);
              offset+=count;
            }
          }
          b.batch.count = offset / 16;
          b.batch.visible = b.batch.count > 0;
          b.batch.instanceMatrix.needsUpdate = true;
          b.commandOrder = b.commandRecords;
          b.commandRecords = ordered;
        }
        b.dirty = false;
      }
    }
  }

  render(renderer, scene, camera, drawNormal) {
    if (this.disposed || this.active || this.owner?.disposed || !this.supported(renderer, scene, camera)) return drawNormal();
    if (this.context && (this.context.renderer !== renderer || this.context.scene !== scene)) this.invalidate();
    this.context = { renderer, scene };
    this.flushInvalidations();
    if (this.prepared && !this.validateFrame(this.prepared)) { this.stats.fallbacks++; this.invalidate(); }
    this.startPreparation(renderer, scene, camera);
    const p = this.prepared;
    if (!p || !this.owner.root.visible || !this.owner.streamingActive) return drawNormal();
    this.prepareScenery(p,renderer,camera);
    this.updateCommands(p, camera);
    selectScenery(p,camera,this.stats);
    const detail=!p.detailFailed&&renderer.scraplabDetailOrder===null&&!scene.overrideMaterial&&this.T.REVISION==='185';
    if(detail){
      p.detailCamera=camera;
      renderer.scraplabDetailOrder=p.detailHook??=((list,root,eye,buffers,ordinary)=>{
        if(root!==scene||eye!==p.detailCamera||!ordinary||!renderer.sortObjects||renderer.scraplabDepthTarget)return;
        const details=p.details??=new TransparentDetailDraws(this.T);
        try{details.fold(list,buffers,this.options.maxBytes-p.bytes)}
        catch(error){
          details.dispose();p.detailFailed=true;
          console.warn('Transparent detail kept the original draw order and individual meshes.',error);
          return;
        }
        this.stats.detailSavings=details.saved;this.stats.detailBuilds=details.builds;
      });
    }
    const checked=p.checkedRuns?.length && renderer.scraplabOrderedOpaque===null && !scene.overrideMaterial;
    if(checked){
      p.orderedCamera=camera;
      renderer.scraplabOrderedOpaque=p.opaqueHook??=((list,root,eye,project,sort,ordinary)=>{
        if(root===scene)projectOrderedOpaque(p.checkedRuns,list,eye,project,sort,ordinary&&eye===p.orderedCamera,this.stats);
      });
    }
    // Private draw-only meshes have no animation or children. Hidden
    // variants still cost a full matrix tree walk on every Three pass.
    const all = p.root.children, active = p.drawChildren ??= [];
    for (let i = 0; i < all.length; i++) if (all[i].visible && (!checked||!p.deferred.has(all[i]))) active.push(all[i]);
    const hidden = this.culledParents ??= [];
    this.active = true;
    try {
      for (const s of p.parents) if (s.swappable) { s.saved = s.parent.children; s.parent.children = s.renderChildren; }
      for (const r of p.hiddenRecords) { r.ownVisible = r.source.visible; r.source.visible = false; }
      this.cullRemaining(p, hidden);
      p.root.children = active;
      p.root.visible = true; this.stats.renderUses++; return drawNormal();
    } finally {
      if(checked){renderer.scraplabOrderedOpaque=null;p.orderedCamera=null}
      if(detail){renderer.scraplabDetailOrder=null;p.detailCamera=null}
      for (const group of hidden) group.visible = true;
      hidden.length = 0;
      p.root.visible = false;
      p.root.children = all; active.length = 0;
      for (const r of p.hiddenRecords) r.source.visible = r.ownVisible;
      for (const s of p.parents) if (s.saved) { s.parent.children = s.saved; s.saved = null; }
      this.active = false;
      if (this.pendingDispose) { this.pendingDispose = false; this.releasePrepared(); }
    }
  }

  diagnostics() { return { ...this.stats, state: this.disposed ? 'DISPOSED' : this.state, preparing: !!(this.building||this.sceneryTask), sceneryGroups:this.prepared?.scenery?.size||0,
    supported: this.extensionAvailable, maxBytes: this.options.maxBytes }; }
  dispose() {
    if (this.disposed) return;
    this.disposed = true; this.revision++;
    this.warmLossTarget?.removeEventListener?.('webglcontextlost',this.onWarmContextLost);this.warmLossTarget=null;
    for(const input of this.initialInputs||[])input.material.dispose();
    this.initialInputs=null;
    this.stopWarmup?.(); this.stopWarmup = null; this.warmLinearTarget?.dispose(); this.warmLinearTarget = null; this.warmCache = new WeakMap(); this.warmContext = null;
    this.warmLighting = null; this.warmLightPool = null; this.warmInitializedPrograms = new WeakSet();
    this.cancelPreparation?.();
    if (this.active) this.pendingDispose = true; else this.releasePrepared();
  }
}
