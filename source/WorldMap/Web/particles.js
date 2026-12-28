import {mapJson} from './view.js';
import {eligible,componentRotation,emitterCenter,areaScale} from './effect-data.js';
import {ParticleContacts,attachContacts} from './particle-contact.js';
import {EmissionSurfaces,sampleSurface} from './particle-spawn.js';
import {WorldEffects} from './world-effects.js';
import {attachBirth,addTracks,rebasePaths,advanceClocks,advanceTracks,retimeSlots,PATH_VERTEX} from './particle-path.js';
import {PARTICLE_LIMITS,CURVE_SAMPLES,PARTICLE_STRIDE,normalizeEmitters,associatedSheet,sampleCylinder,seededRandom,particleOrder,clamp,emitterMatchesHealth,sampleCurve,curvePoints} from './particle-data.js';

const mixedFlags=new WeakMap();
function associated(texture){
 if(!mixedFlags.has(texture))mixedFlags.set(texture,associatedSheet(texture.image?.data));
 return mixedFlags.get(texture);
}
export const PARTICLE_VERTEX=`
#include <clipping_planes_pars_vertex>
attribute float slot;
uniform sampler2D uData,uCurves;
uniform float uDataRows,uCurveRows,uTime,uFade;
${PATH_VERTEX}
uniform vec3 uLightDirection,uLightColor;
varying vec2 vUv;
varying vec4 vColor,vAtlas,vRules;
varying vec3 vView,vNormalLight,vEnvironment;
varying vec2 vGlow;
varying float vTexture,vSoft,vBlend,vCut,vCutFade,vCutLength,vNormalRange,vUnlit;
vec4 record(float column){return texture2D(uData,vec2((column+.5)/16.,(slot+.5)/uDataRows));}
vec4 curve(float row,float age){return texture2D(uCurves,vec2((clamp(age,0.,1.)*127.+.5)/128.,(row+.5)/float(textureSize(uCurves,0).y)));}
vec3 rotateQ(vec4 q,vec3 v){return v+2.*cross(q.xyz,cross(q.xyz,v)+q.w*v);}
void main(){
 vec4 p=record(0.),vel=record(1.),force=record(2.),size=record(3.),tint=record(4.),meta=record(5.),axis=record(6.),atlas=record(7.),anim=record(8.),q=record(9.),scale=record(10.),extra=record(11.),distanceFade=record(14.),lighting=record(15.);
 float age=mod(uTime+vel.w,force.w),t=clamp(age/p.w,0.,1.);
 #ifndef SUBTRACT_PASS
 if(extra.y>2.5){gl_Position=vec4(2.,2.,2.,1.);return;}
 #endif
 // A lifetime gap has no visible contribution. Clip the whole instance before
 // rasterization instead of shading a large transparent smoke rectangle.
 if(age>=p.w||(extra.x<0.&&age>=-extra.x)||uFade<=0.){gl_Position=vec4(2.,2.,2.,1.);return;}
 float tc=t,ts=t,tk=t;
 bool fixedPlane=meta.z>=4.;
 if(fixedPlane)meta.z-=4.;
 if(meta.z>=2.){
  meta.z-=2.;
  vec3 rates=record(12.).yzw;
  if(rates.x>0.)tc=fract(age*rates.x);
  if(rates.y>0.)ts=fract(age*rates.y);
  if(rates.z>0.)tk=fract(age*rates.z);
 }
 vec4 c=curve(meta.x*4.,tc),shape=curve(meta.x*4.+1.,ts),motion=curve(meta.x*4.+2.,t),rules=curve(meta.x*4.+3.,t);
 if(tk!=ts)shape.z=curve(meta.x*4.+1.,tk).z;
 if(!emitted(anim.z,rules.y,floor((uTime+vel.w)/force.w))){gl_Position=vec4(2.,2.,2.,1.);return;}
 float drag=max(0.,axis.w),decay=drag>.0001?(1.-exp(-drag*age))/drag:age,acc=drag>.0001?(age-decay)/drag:.5*age*age;
 vec3 center=p.xyz+vel.xyz*decay+force.xyz*acc+rotateQ(q,motion.xyz*p.w*scale.xyz);
 if(distanceFade.z>1.5){
  // The camera-distance graph uses only X. Spare channels carry the
  // unrotated part of the velocity integral, indexed by lifetime.
  center+=curve(uCurveRows*.8+meta.x,t).yzw*p.w*scale.xyz;
  distanceFade.z-=2.;
 }
 vec4 path=trackAt(record(13.).w,age);
 if(path.a<=0.){gl_Position=vec4(2.,2.,2.,1.);return;}
 center+=path.xyz;
 vec4 view=modelViewMatrix*vec4(center,1.);
 vec3 right=vec3(viewMatrix[0][0],viewMatrix[1][0],viewMatrix[2][0]),up=vec3(viewMatrix[0][1],viewMatrix[1][1],viewMatrix[2][1]);
 if(fixedPlane){
  // Use the emitter's own reference up, even if the whole placement
  // is mirrored in plan or mounted at an angle.
  vec3 ref=rotateQ(q,vec3(0.,1.,0.));
  if(abs(dot(ref,axis.xyz))>.9999)ref=rotateQ(q,vec3(0.,0.,-1.));
  right=normalize(cross(ref,axis.xyz));up=cross(axis.xyz,right);
 }else if(meta.z>.5){vec3 look=normalize(cameraPosition-center);vec3 side=cross(axis.xyz,look);if(length(side)>.05){right=normalize(side);up=normalize(axis.xyz);}}
 float angle=size.z+size.w*age,cs=cos(angle),sn=sin(angle);vec2 local=vec2(position.x,position.y+meta.w)*size.xy*shape.xy;
 vec3 light=normalize(uLightDirection);
 vec2 lightXY=vec2(dot(light,right),dot(light,up));
 vNormalLight=vec3(mat2(cs,sn,-sn,cs)*lightXY,abs(dot(light,normalize(cross(right,up)))));
 vNormalLight.xy*=vec2(anim.z<0.?-1.:1.,anim.w<0.?-1.:1.);
 local=mat2(cs,-sn,sn,cs)*local;vec3 world=center+right*local.x+up*local.y;
 gl_Position=projectionMatrix*modelViewMatrix*vec4(world,1.);
 vec4 mvPosition=modelViewMatrix*vec4(world,1.);
 #include <clipping_planes_vertex>
 vView=(modelViewMatrix*vec4(world,1.)).xyz;
 // Native particles interpolate the surface normal from the billboard offset
 // toward the eye using flatness, with a soft directional floor/translucency.
 vec3 surface=mix(vView-view.xyz,-vView,lighting.z);
 surface=dot(surface,surface)>.000001?normalize(surface):vec3(0.,0.,1.);
 vec3 lightView=normalize(mat3(viewMatrix)*light);
 float diffuse=max(.35,clamp(.5*dot(surface,lightView)+.9+lighting.w,0.,1.));
 vEnvironment=uLightColor*diffuse;vGlow=lighting.xy;vUnlit=extra.w;
 vUv=uv;vUv.x=anim.z<0.?1.-vUv.x:vUv.x;vUv.y=anim.w<0.?1.-vUv.y:vUv.y;
 // Authored sprite V runs down the oriented plane. Keep the geometric
 // origin at the mounting point for top- and bottom-anchored effects.
 if(fixedPlane){vUv.y=1.-vUv.y;vNormalLight.y=-vNormalLight.y;}
 float frames=max(1.,atlas.w-atlas.z),frame=floor(age*anim.x);frame=anim.y>.5?mod(frame,frames):min(frame,frames-1.);frame+=atlas.z;
 vAtlas=vec4(atlas.xy,mod(frame,atlas.x),floor(frame/atlas.x));
 vColor=tint*c;vColor.a*=uFade*(age<p.w?1.:0.);
 if(distanceFade.z>.5){float span=distanceFade.y-distanceFade.x;float progress=abs(span)>.00001?(length(view.xyz)-distanceFade.x)/span:step(length(view.xyz),distanceFade.x);vColor.a*=curve(uCurveRows*.8+meta.x,progress).x;}
 if(vColor.a<=0.){gl_Position=vec4(2.,2.,2.,1.);return;}
 vTexture=meta.y;vSoft=scale.w;vBlend=extra.y;vCut=shape.z;vCutFade=shape.w;vCutLength=motion.w;vRules=rules;vNormalRange=distanceFade.w;
}`;
const TEXTURE_SAMPLE=Array.from({length:12},(_,i)=>`${i?'else ':''}if(vTexture<${i+.5}){vec2 inset=.5*uMapTexels[${i}].xy*vAtlas.xy;associated=uMapTexels[${i}].z;vec2 atlasUv=(clamp(vUv,inset,1.-inset)+vec2(vAtlas.z,vAtlas.y-1.-vAtlas.w))/vAtlas.xy;texel=texture2D(uMaps[${i}],atlasUv);}`).join('\n');
const FRAGMENT=`
#include <clipping_planes_pars_fragment>
uniform sampler2D uMaps[12],uDepth,uMovingDepth;
uniform vec2 uResolution;
uniform vec3 uMapTexels[12];
uniform float uNear,uFar,uPerspective,uDepthReady,uGlowPass;
varying vec2 vUv;
varying vec4 vColor,vAtlas,vRules;
varying vec3 vView,vNormalLight,vEnvironment;
varying vec2 vGlow;
varying float vTexture,vSoft,vBlend,vCut,vCutFade,vCutLength,vNormalRange,vUnlit;
float distanceAt(float depth){return uPerspective>.5?uNear*uFar/(uFar-depth*(uFar-uNear)):uNear+depth*(uFar-uNear);}
void main(){
 #include <clipping_planes_fragment>
 // Keep bilinear taps inside the selected native flipbook frame.
 // Per-texture half texels also protect asymmetric native atlases.
 float associated=0.;vec4 texel=vec4(0.);${TEXTURE_SAMPLE}
 if(texel.a<=0.)discard;
 float fade=1.;if(uDepthReady>.5){vec2 point=gl_FragCoord.xy/uResolution;float z=texture2D(uDepth,point).x;
if(uDepthReady>1.5)z=min(z,texture2D(uMovingDepth,point).x);
float scene=distanceAt(z);fade=clamp((scene+vView.z)/max(.001,vSoft),0.,1.);}
 // Native main_particles CUTOFF tests the texture's alpha contour. UV bands
 // slice flames into rectangles and cannot reproduce the authored dissolve.
 float cutoff=1.;if(vRules.x>.5)cutoff=max(0.,1.-clamp(abs(texel.a-vCut)-vCutLength*.5,0.,1.)/max(vCutFade,.00001));
 float opacity=clamp(vColor.a*fade*cutoff,0.,1.),alpha=texel.a*opacity;
 if(opacity<=0.)discard;
 vec3 rgb=texel.rgb*vColor.rgb,illumination=vEnvironment;
 if(vRules.z>.5){
  // Native NORMALS sheets pack signed normal XY in RG and grayscale albedo
  // in B. Reconstruct Z; blue is brightness, never the third normal axis.
  vec2 xy=texel.rg*(508./255.)-1.;
  vec3 normal=normalize(vec3(xy,sqrt(max(0.,1.-dot(xy,xy)))));
  float diffuse=dot(normal,normalize(vNormalLight))*.5+.5;
  rgb=vColor.rgb*texel.b;illumination*=mix(1.,diffuse,vNormalRange);
 }
 // Mixed contribution interpolates from additive to alpha at source
 // coverage, independently of depth/distance and contour attenuation.
 float colorWeight=alpha;
 if(vBlend>1.5&&vBlend<2.5){
  float a=clamp(texel.a*vColor.a,0.,1.);
  if(associated>.5&&vRules.z<.5)colorWeight=opacity;
  colorWeight*=1.-a+a*a;
  alpha*=a;
 }
 float strength=vGlow.x;
 if(vGlow.y>.5){vec3 covered=rgb*colorWeight;strength*=pow(max(max(covered.r,covered.g),covered.b),4.);}
 if(vUnlit>.5)illumination=vec3(1.);
 rgb*=mix(illumination,vec3(1.),clamp(strength*2.,0.,1.));
 if(vBlend>.5&&vBlend<1.5)alpha=0.;
 if(uGlowPass>.5){
  // Separate linear emission, using the native glow response. Non-glowing
  // smoke keeps black RGB and its alpha so it occludes fire behind it.
  float g=clamp(strength,0.,1.),glow=min(g*2.00803,1.);
  gl_FragColor=vec4(rgb*glow*colorWeight,alpha);return;
 }
 if(max(max(rgb.r,rgb.g),rgb.b)<.0001&&alpha<.0001)discard;
 gl_FragColor=vec4(rgb,alpha);
 #include <colorspace_fragment>
 // Convert straight RGB before premultiplication: gamma-encoding an already
 // premultiplied value makes low-alpha smoke emit light and turn white.
 gl_FragColor.rgb*=colorWeight;
}`;
const field=(o,k)=>o?.[k]??o?.[k[0].toUpperCase()+k.slice(1)];
const toVector=p=>[+field(p,'x')||0,+field(p,'y')||0,+field(p,'z')||0];
const unitQuality=e=>e.quality==='high'?2:e.quality==='medium'?1:0;

export function particleMaterial(T,uniforms){
 return new T.ShaderMaterial({clipping:true,uniforms,vertexShader:PARTICLE_VERTEX,fragmentShader:FRAGMENT,transparent:true,depthWrite:false,depthTest:true,side:T.DoubleSide,toneMapped:false,blending:T.CustomBlending,blendSrc:T.OneFactor,blendDst:T.OneMinusSrcAlphaFactor,blendEquation:T.AddEquation});
}
// A true subtractive blend requires a separate fixed GPU equation. Share
// the full data set and texture table. Only the relevant slot IDs are drawn.
export function subtractPass(T,draw){
 const ids=[];
 for(let i=0;i<draw.count;i++)if(draw.data[i*PARTICLE_STRIDE+45]===3)ids.push(i);
 if(!ids.length)return;
 const geometry=draw.mesh.geometry.clone();
 geometry.setAttribute('slot',new T.InstancedBufferAttribute(Float32Array.from(ids),1));
 geometry.instanceCount=ids.length;
 const material=particleMaterial(T,draw.uniforms);
 material.defines.SUBTRACT_PASS=1;
 material.blendEquation=T.ReverseSubtractEquation;
 material.blendDst=T.OneFactor;
 material.blendEquationAlpha=T.AddEquation;material.blendSrcAlpha=T.ZeroFactor;material.blendDstAlpha=T.OneFactor;
 material.forceSinglePass=true;material.userData.scraplabParticles=true;
 const pass=new T.Mesh(geometry,material);
 pass.userData.scraplabParticles=true;pass.raycast=()=>{};pass.frustumCulled=false;
 pass.matrixAutoUpdate=false;pass.renderOrder=22;
 draw.mesh.add(pass);draw.subtract=pass;
 const release=draw.dispose;
 draw.dispose=keep=>{geometry.dispose();material.dispose();pass.removeFromParent();release(keep)};
}
export class ParticleSystem{
 constructor(T,parent,assets){this.T=T;this.parent=parent;this.assets=assets;this.surfaces=new EmissionSurfaces(T,assets);this.contacts=new ParticleContacts(this);this.pool=assets.decodePool;this.root=new T.Group();this.root.name='Persistent environmental particles';this.root.userData.scraplabParticles=true;this.root.matrixAutoUpdate=false;parent.add(this.root);this.cells=new Map();this.definitions=new Map();this.requests=new Map();this.controllers=new Set();this.activeKey='';this.revision=0;this.elapsed=17;this.lastTime=null;this.lastOrder=-Infinity;this.stats={slots:0,emitters:0,draws:0,textureBytes:0,bufferBytes:0,errors:0,sorts:0,skipped:0};this.ownership={textureKeys:new Set()};this.visible=false;this.disposed=false;this.error='';this.textureFailures=new Map();this.lastSelect=-Infinity;this.enabled=true}
 async initialize({signal,manifest}={}){
  this.api=this.assets?.api||'api/';
  manifest??=await mapJson(this.api+'particles/manifest',{signal});if(!field(manifest,'success'))throw Error(field(manifest,'error')||'Particle manifest unavailable');
  this.generation=field(manifest,'generation');this.manifest=new Map((field(manifest,'cells')||[]).map(c=>[field(c,'key'),+field(c,'count')]));this.coverage=field(manifest,'diagnostics')||[];this.effectCoverage=field(manifest,'coverage')||[];
  signal?.throwIfAborted();
  const entries=Object.entries(field(manifest,'definitions')||{});
  const values=await normalizeEmitters(this.pool,entries.flatMap(([,items])=>items),signal);
  let index=0;
  for(const [name,raw] of entries){this.definitions.set(name,values.slice(index,index+raw.length));index+=raw.length}
  this.effects=new WorldEffects(this.T,this);await this.effects.initialize(manifest,signal);
  this.componentCoverage=field(manifest,'componentCoverage')||[];
  this.placementCount=[...this.manifest.values()].reduce((a,b)=>a+b,0);this.ready=true;
 }
 async loadCell(key){
  if(this.cells.has(key)||this.requests.has(key)||this.requests.size>=2||this.disposed)return;
  const controller=new AbortController();this.controllers.add(controller);const request=(async()=>{try{const items=[];for(let page=0;page<Math.ceil((this.manifest.get(key)||0)/128);page++){const reply=await mapJson(`${this.api}particles/cell?generation=${encodeURIComponent(this.generation)}&cell=${encodeURIComponent(key)}&page=${page}`,{signal:controller.signal});if(!field(reply,'success')||field(reply,'generation')!==this.generation)throw Error(field(reply,'error')||'Particle cell generation mismatch');items.push(...(field(reply,'placements')||[]))}if(!this.disposed){this.cells.set(key,items);this.dirty=true}}catch(error){if(!controller.signal.aborted){this.error=error.message;this.stats.errors++;this.retryAt=performance.now()+5000}}finally{this.requests.delete(key);this.controllers.delete(controller)}})();this.requests.set(key,request);return request;
 }
 update(bounds,zoom,quality,layers,{camera,worldPerPixel=1,reducedMotion=false,time=.5,focus=null,section=null}={}){
  if(this.ready&&this.enabled&&zoom>=3.5)this.contacts.update(performance.now());
  this.effects?.update(bounds,zoom,quality,layers,{camera,worldPerPixel,time,focus,section});
  if(time!==this.sceneTime){this.sceneTime=time;this.dirty=true}
  this.quality=quality;this.reducedMotion=reducedMotion;const visible=this.enabled&&layers.has('ground')&&layers.has('terrain')&&zoom>=3.5;
  this.visible=visible;this.root.visible=visible;this.fade=clamp((zoom-3.5)/2,0,1);
  const now=performance.now();if(!visible){this.hiddenAt??=now;if(now-this.hiddenAt>3000&&(this.draw||this.pendingKey||this.surfaces.bytes||this.contacts.used))this.clear();return}this.hiddenAt=null;
  if(!this.ready||!camera||now-this.lastSelect<180&&!this.dirty)return;
  const viewKey=[this.contacts.revision,bounds.x0,bounds.x1,bounds.y0,bounds.y1,zoom,quality,worldPerPixel,focus?.x,focus?.y,focus?.z,section?.low,section?.high,camera.uuid,...camera.matrixWorld.elements,...camera.projectionMatrix.elements].join(',');
  if(this.retryAt&&now>=this.retryAt){this.retryAt=0;this.dirty=true}
  if(viewKey===this.viewKey&&!this.dirty&&this.draw)return;
  this.viewKey=viewKey;this.lastSelect=now;this.dirty=false;this.camera=camera;
  const padding=96,keys=[],cx=focus?.x??(bounds.x0+bounds.x1)/2,cy=focus?-focus.z:(bounds.y0+bounds.y1)/2;
  for(let y=Math.floor((bounds.y0-padding)/64);y<=Math.floor((bounds.y1+padding)/64);y++){
   for(let x=Math.floor((bounds.x0-padding)/64);x<=Math.floor((bounds.x1+padding)/64);x++){
    const key=`${x}:${y}`;
    if(this.manifest.has(key))keys.push({key,distance:Math.hypot(x*64-cx,y*64-cy)});
   }
  }
  keys.sort((a,b)=>a.distance-b.distance);
  const wanted=new Set();
  for(let i=0;i<keys.length&&i<128;i++)wanted.add(keys[i].key);
  for(const key of this.cells.keys())if(!wanted.has(key))this.cells.delete(key);
  if(!(now<this.retryAt))for(const key of wanted)if(this.requests.size<2)this.loadCell(key);
  const budget=PARTICLE_LIMITS[quality]||PARTICLE_LIMITS.BALANCED,q=quality==='HIGH'?2:quality==='BALANCED'?1:0;
  camera.updateMatrixWorld();this.frustum??=new this.T.Frustum();this.matrix??=new this.T.Matrix4();this.frustum.setFromProjectionMatrix(this.matrix.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse));this.sphere??=new this.T.Sphere();
  const candidates=[];
  for(const key of wanted){
   const cell=this.cells.get(key);
   if(!cell)continue;
   for(const p of cell){
    if(!eligible(p,time))continue;
    const emitters=this.definitions.get(field(p,'effect'));
    if(!emitters?.length)continue;
    const pos=field(p,'position'),s=field(p,'scale'),health=field(p,'health');
    const x=+(pos?.x??pos?.X)||0,y=+(pos?.y??pos?.Y)||0,z=+(pos?.z??pos?.Z)||0;
    const maxScale=Math.max(+(s?.x??s?.X)||0,+(s?.y??s?.Y)||0,+(s?.z??s?.Z)||0);
    for(const e of emitters){
     if(!e.slots||e.water_mask==='under_water'&&this.contacts.water===false||unitQuality(e)>q||!emitterMatchesHealth(e,health))continue;
     const size=Math.max(e.width[0],e.height[0]);
     const at=emitterCenter(this.T,this.sphere.center,p,e,x,y,z);
     const emitterScale=e.areaHandle?Math.max(...areaScale(e,toVector(s))):maxScale;
     this.sphere.radius=Math.min(150,(e.extent??size)*emitterScale+8);
     if(!this.frustum.intersectsSphere(this.sphere)||size*emitterScale/worldPerPixel<.45)continue;
     if(section&&(at.y-this.sphere.radius>section.high||at.y+this.sphere.radius<section.low))continue;
     const score=Math.hypot(at.x-cx,-at.z-cy,focus?at.y-focus.y:0);
     candidates.push({p,e,score});
    }
   }
  }
  candidates.sort((a,b)=>a.score-b.score||String(field(a.p,'id')).localeCompare(String(field(b.p,'id')))||String(a.e.id).localeCompare(String(b.e.id)));
  let slots=0,bytes=0;const textures=new Set(),selected=[];for(const c of candidates){if(selected.length>=budget.emitters||slots>=budget.slots)break;const e=c.e;if((this.textureFailures.get(e.diffuse)||0)>now)continue;if(!textures.has(e.textureKey)){if(textures.size>=budget.textures||bytes+e.texture_bytes>budget.bytes)continue;textures.add(e.textureKey);bytes+=e.texture_bytes}c.count=Math.min(e.slots,budget.slots-slots);slots+=c.count;selected.push(c)}
  this.stats.skipped=candidates.length-selected.length;selected.sort((a,b)=>String(field(a.p,'id')).localeCompare(String(field(b.p,'id')))||String(a.e.id).localeCompare(String(b.e.id)));const key=quality+'|'+(selected.some(c=>c.e.contact)?this.contacts.revision:'')+'|'+selected.map(c=>field(c.p,'id')+'/'+c.e.id+':'+c.count).join('|');if(key===this.pendingKey)return;
  if(key===this.activeKey){
   // Returning to a previous time while its replacement acquires images
   // must cancel that work, or the stale time can win the async race.
   if(this.pendingKey){this.pendingKey='';this.revision++}
   return;
  }
  this.rebuild(selected,key,true).catch(error=>{if(!this.disposed){this.error=error.message;this.stats.errors++;this.retryAt=performance.now()+5000;this.pendingKey=''}});
 }
 async rebuild(selected,key,fromCells=false){
  this.pendingKey=key;const ticket=++this.revision,ownership={textureKeys:new Set()},routes=[...new Set(selected.map(c=>c.e.textureKey))],textures=[];
  try{for(const route of routes){try{const emitter=selected.find(c=>c.e.textureKey===route).e,texture=await this.assets.acquireTexture(emitter.diffuse,!emitter.normalTexture,'clamp',ownership);if(texture.generateMipmaps!==false||texture.minFilter!==this.T.LinearFilter){texture.generateMipmaps=false;texture.minFilter=this.T.LinearFilter;texture.needsUpdate=true}textures.push(texture)}catch(error){if(this.disposed||this.revision!==ticket)return;this.textureFailures.set(selected.find(c=>c.e.textureKey===route).e.diffuse,performance.now()+5000);throw error}if(this.disposed||ticket!==this.revision)return}
   for(const c of selected)if(c.e.blend===2&&!c.e.normalTexture)associated(textures[routes.indexOf(c.e.textureKey)]);
   if(textures.some(t=>t.image?.data?.byteLength>=1048576)&&this.assets.prepareEffectTextures){
    await this.assets.prepareEffectTextures(textures,()=>!this.disposed&&ticket===this.revision);
    if(this.disposed||ticket!==this.revision)return;
   }
   if(selected.some(s=>s.e.type==='mesh')){
    await this.surfaces.prepare(selected,()=>!this.disposed&&ticket===this.revision);
    if(this.disposed||ticket!==this.revision)return;
   }
   if(selected.some(s=>s.e.contact)){
    await this.contacts.prepare(selected,()=>!this.disposed&&ticket===this.revision);
    if(this.disposed||ticket!==this.revision)return;
   }
   const compiled=this.compile(selected,routes,textures,fromCells);if(this.disposed||ticket!==this.revision){compiled.dispose();return}
   // Emitter membership changes data, not the shader. Keep the initialized
   // material (including its screen/glow program variants) alive across swaps.
   // Update the existing uniform descriptors: Three caches their owning map.
   const previous=this.draw,batcher=this.assets.renderBatcher;
   // The selector can publish zero slots before the first cell response.
   // Three initializes a visible material even for instanceCount === 0.
   compiled.mesh.visible=compiled.count>0;
   if(compiled.mesh.visible&&batcher?.warmup&&(!previous?.readyProgram||previous.linkEpoch!==batcher.warmEpoch)){
    const epoch=batcher.warmEpoch;
    try{await batcher.warmup([previous?.mesh||compiled.mesh])}
    catch(error){compiled.dispose();throw error}
    if(this.disposed||ticket!==this.revision||this.draw!==previous){compiled.dispose();return}
    compiled.readyProgram=true;compiled.linkEpoch=epoch;
   }else if(previous){
    compiled.readyProgram=previous.readyProgram;compiled.linkEpoch=previous.linkEpoch;
   }
   if(previous){
    const material=previous.mesh.material,uniforms=previous.uniforms;
    compiled.mesh.material.dispose();
    for(const name of Object.keys(compiled.uniforms))uniforms[name].value=compiled.uniforms[name].value;
    compiled.mesh.material=compiled.ownedMaterial=material;compiled.uniforms=uniforms;material.uniformsNeedUpdate=true;
    compiled.glowMaterial=previous.glowMaterial;
    this.stats.retainedMaterials=(this.stats.retainedMaterials||0)+1;
   }
   subtractPass(this.T,compiled);
   this.releaseDraw(!!previous);this.assets.releaseTextureKeys(this.ownership.textureKeys);this.ownership=ownership;this.draw=compiled;this.root.add(compiled.mesh);this.activeKey=key;this.pendingKey='';this.error='';this.lastOrder=-Infinity;this.stats.rebuilds=(this.stats.rebuilds||0)+1;this.pruneTextures();
   this.stats.slots=compiled.count;this.stats.emitters=selected.length;this.stats.draws=compiled.count?(compiled.subtract?2:1):0;this.stats.textureBytes=routes.reduce((sum,r)=>sum+(selected.find(c=>c.e.textureKey===r)?.e.texture_bytes||0),0);this.stats.bufferBytes=compiled.data.byteLength+compiled.curves.byteLength+compiled.count*4+(compiled.paths?.byteLength||0);
  }catch(error){
   if(!this.disposed&&ticket===this.revision)throw error;
  }finally{if(ownership!==this.ownership){this.assets.releaseTextureKeys(ownership.textureKeys);this.pruneTextures()}}
 }
 compile(selected,routes,textures,fromCells=false,sampleOnly=false){
  const trackRows=[];
  const T=this.T,defs=[...new Set(selected.map(c=>c.e))],curveRows=Math.max(1,defs.length)*5,curves=new Float32Array(curveRows*CURVE_SAMPLES*4),count=selected.reduce((s,c)=>s+c.count,0),data=new Float32Array(Math.max(1,count)*PARTICLE_STRIDE);
  defs.forEach((e,i)=>{
   curves.set(e.curve,i*CURVE_SAMPLES*16);
   const w=e.worldMotion;
   for(let j=0;j<CURVE_SAMPLES;j++){
    const k=((defs.length*4+i)*CURVE_SAMPLES+j)*4;
    curves[k]=e.cameraFade?.curve[j]??1;
    if(w){curves[k+1]=w[3*j];curves[k+2]=w[3*j+1];curves[k+3]=w[3*j+2]}
   }
  });
  const convert=new T.Quaternion().setFromAxisAngle(new T.Vector3(1,0,0),-Math.PI/2),unit=new T.Vector3(0,0,1);let index=0;
   const local=new T.Vector3(),heading=new T.Vector3(),aux=new T.Vector3(),spreadRotation=new T.Quaternion();
   // Each emitter has its own deterministic seed. Stamp the invariant fields
   // once and write the varying fields in the original random sample order.
   // Keep all geometric math in doubles until it reaches the GPU data texture.
   const template=new Float32Array(PARTICLE_STRIDE);
   // Only private, immutable manifest and cell records are eligible. Copy
   // straight from the last published texture, never retain a second buffer.
   // A camera move can change the curve and atlas slots of a surviving row.
   const spans=fromCells?new Map():null,previous=fromCells&&this.draw?.spans;
   for(const {p,e,count:n,surface,contacts} of selected){
    if(spans&&!e.birth&&!e.contact){
     let group=spans.get(p);
     if(!group)spans.set(p,group=new Map());
     group.set(e,{index,n});
     const old=previous&&previous.get(p)?.get(e);
     if(old&&old.n===n){
      const start=old.index*PARTICLE_STRIDE,end=start+n*PARTICLE_STRIDE;
      data.set(this.draw.data.subarray(start,end),index*PARTICLE_STRIDE);
      const curve=defs.indexOf(e),route=routes.indexOf(e.textureKey);
      if(data[index*PARTICLE_STRIDE+20]!==curve||data[index*PARTICLE_STRIDE+21]!==route){
       for(let j=index*PARTICLE_STRIDE+20,stop=j+n*PARTICLE_STRIDE;j<stop;j+=PARTICLE_STRIDE){
        data[j]=curve;data[j+1]=route;
       }
      }
      index+=n;
      continue;
     }
    }
    const seed=field(p,'id')+'/'+e.id,probability=e.chance<1?seededRandom(seed+'/spawn'):null;
    const rng=seededRandom(seed),sample=d=>d[0]+(rng()*2-1)*d[1];
    const pos=toVector(field(p,'position')),sc=areaScale(e,toVector(field(p,'scale'))).map(x=>Math.max(.001,Math.abs(x))),rot=field(p,'rotation')||{};
    const pq=new T.Quaternion(+field(rot,'x')||0,+field(rot,'y')||0,+field(rot,'z')||0,field(rot,'w')??1).normalize();
    const eq=componentRotation(T,e.euler,e.effectDirection);
    const worldQ=pq.clone().multiply(eq),renderQ=convert.clone().multiply(worldQ).multiply(convert.clone().invert());
    const scale=new T.Vector3(...sc),base=new T.Vector3(...e.offset).multiply(scale).applyQuaternion(pq).add(new T.Vector3(...pos));
    const f=new T.Vector3(...e.force).multiply(scale).applyQuaternion(worldQ),axis=unit.clone().applyQuaternion(worldQ);
    const sizeScale=Math.max(sc[0],sc[1]),flips=e.random_flip||[0,0];
    const randomTint=e.start_color==='random',gradient=randomTint?curvePoints(e.gradient,true):null;
    const spread=e.emissionAngle?.some(v=>v!==0);
    const shape=e.shape_rotation?.some?.(v=>v!==0)?new T.Quaternion().setFromEuler(new T.Euler(...e.shape_rotation.map(x=>x*Math.PI/180))):null;
    const shift=shape?new T.Vector3(...e.pos):null;
    template.fill(0);
    template.set([f.x,f.z,-f.y],8);
    template.set(e.tint,16);
    template.set([defs.indexOf(e),routes.indexOf(e.textureKey),e.billboard,e.origin,axis.x,axis.z,-axis.y],20);
    template.set([e.cols,e.rows,e.start,e.end,e.fps,e.repeat?1:0],28);
    renderQ.toArray(template,36);
    template.set([sc[0],sc[2],sc[1],e.soft,e.near,e.blend,Number(e.sort_offset)||0,e.unlit?1:0],40);
    // Bit 0 is camera-facing axial. Bit 1 marks independent curve
    // rates and bit 2 holds the sprite in the authored plane.
    if(e.curveRates){template[22]+=2;template.set(e.curveRates,49)}
    else template.set(e.mesh_size||[1,1,1],49);
    template.set(e.rotation_axis||[0,1,0],52);
    template[55]=Number(e.mesh_type==='projectile');
    template.set([e.cameraFade?.startDistance||0,e.cameraFade?.endDistance||0,(e.cameraFade?1:0)+(e.worldMotion?2:0),clamp(Number(e.normal_range??.5),0,1)],56);
    template.set([e.glowStrength||0,e.glowMasked?1:0,e.flatness??.01,e.translucency??.08],60);
    for(let j=0;j<n;j++,index++){
     local.fromArray(e.pos);heading.fromArray(e.dir).normalize();
     const theta=rng()*Math.PI*2,z=rng()*2-1;
     if(surface)sampleSurface(surface,local,e.direction_type==='shape'?heading:null,rng);
     else if(e.type==='box')local.add(aux.set((rng()-.5)*e.box[0],(rng()-.5)*e.box[1],(rng()-.5)*e.box[2]));
     else if(e.type==='sphere'){
      const r=Math.sqrt(Math.max(0,1-z*z));
      local.addScaledVector(aux.set(Math.cos(theta)*r,Math.sin(theta)*r,z),(e.sphere_radius||.5)*Math.cbrt(rng()));
     }else if(e.type==='cylinder'){
      const [radius,height,slope]=sampleCylinder(e,rng(),rng());
      local.add(aux.set(Math.cos(theta)*radius,Math.sin(theta)*radius,height));
      if(e.direction_type==='shape')heading.set(Math.cos(theta),Math.sin(theta),-slope/Math.max(.001,e.cylinder_height)).normalize();
     }else if(e.type==='cone'||e.type==='circle'){
      const radius=(e.type==='cone'?e.cone_radius:e.radius)||0,rr=Math.sqrt(rng())*radius;
      local.add(aux.set(Math.cos(theta)*rr,Math.sin(theta)*rr,0));
      if(e.direction_type==='shape'){
       const angle=(e.type==='cone'?(e.cone_angle||0)*rng():e.circleAngle)*Math.PI/180;
       heading.set(Math.cos(theta)*Math.sin(angle),Math.sin(theta)*Math.sin(angle),Math.cos(angle));
      }
     }
     if(shape){
      local.sub(shift).applyQuaternion(shape).add(shift);
      if(e.direction_type==='shape')heading.applyQuaternion(shape);
     }
     if(spread){
      const angle=sample(e.emissionAngle)*Math.PI/180,azimuth=rng()*Math.PI*2;
      aux.set(Math.cos(azimuth)*Math.sin(angle),Math.sin(azimuth)*Math.sin(angle),Math.cos(angle));
      heading.copy(aux.applyQuaternion(spreadRotation.setFromUnitVectors(unit,heading)));
     }
     const start=local.multiply(scale).applyQuaternion(worldQ).add(base);
     // Read the final direction before scaling it by speed. Static
     // doorways and wings have zero speed and a nonzero normal.
     if(e.billboard===4){
      aux.copy(heading).normalize().applyQuaternion(worldQ);
      if(aux.lengthSq()<.001)aux.copy(axis);
      template[24]=aux.x;template[25]=aux.z;template[26]=-aux.y;
     }
     const velocity=heading.multiplyScalar(sample(e.velocity)).multiply(scale).applyQuaternion(worldQ);
     const life=clamp(sample(e.life),.02,e.maxLife||120),cycle=e.burst?e.period*e.cohorts:Math.max(life,n/Math.max(.01,e.rate)),offset=index*PARTICLE_STRIDE;
     data.set(template,offset);
     data[offset]=start.x;data[offset+1]=start.z;data[offset+2]=-start.y;data[offset+3]=life;
     data[offset+4]=velocity.x;data[offset+5]=velocity.z;data[offset+6]=-velocity.y;
     data[offset+7]=(e.burst?cycle-(Math.floor(j/Math.max(1,e.perBurst))*e.period+(j%Math.max(1,e.perBurst)+.5)/Math.max(.01,e.rate)):cycle*(j+.5)/n)-Number(e.effect_delay||0)-Number(e.delay||0);
     data[offset+11]=cycle;
     data[offset+12]=Math.max(.001,sample(e.width))*sizeScale;
     data[offset+13]=Math.max(.001,sample(e.height))*sc[2];
     data[offset+14]=sample(e.rotation)*Math.PI/180;data[offset+15]=sample(e.spin)*Math.PI/180;
     if(randomTint)data.set(sampleCurve(gradient,rng(),e.tint),offset+16);
     data[offset+27]=Math.max(0,sample(e.friction));
     data[offset+34]=rng()<(flips[0]||0)?-1:1;data[offset+35]=rng()<(flips[1]||0)?-1:1;
     if(probability)data[offset+34]*=1+Math.floor(probability()*16777216);
     data[offset+48]=Math.max(.001,sample(e.depth))*sc[1];
     if(e.frameMode==='random_still_frame'){
      const frame=e.start+Math.floor(rng()*Math.max(1,e.end-e.start));
      data[offset+30]=frame;data[offset+31]=frame+1;data[offset+32]=0;
     }
    }
    const firstTrack=trackRows.length;
    if(e.birth)attachBirth(this,trackRows,data,index-n,n,p,e);
    else if(contacts&&!sampleOnly)attachContacts(trackRows,data,index-n,contacts);
    const rate=e.clockRate||1,meshClock=e.particle==='mesh'||e.particle==='debris';
    if(!sampleOnly&&!meshClock&&rate!==1)
     retimeSlots(data,index-n,n,trackRows,firstTrack,rate);
    if(this.timeOffset&&!sampleOnly){
     const dt=this.timeOffset*(meshClock?rate:1);
     advanceClocks(data,index-n,n,dt,curves);
     for(let i=firstTrack;i<trackRows.length;i++)advanceTracks(trackRows[i],dt);
    }
   }
  if(sampleOnly)return {data,curves,rows:curveRows};
  const {packed,paths}=addTracks(curves,trackRows);
  const dataTexture=new T.DataTexture(data,16,Math.max(1,count),T.RGBAFormat,T.FloatType);dataTexture.needsUpdate=true;
  const curveTexture=new T.DataTexture(packed,CURVE_SAMPLES,packed.length/(CURVE_SAMPLES*4),T.RGBAFormat,T.FloatType);curveTexture.minFilter=curveTexture.magFilter=T.LinearFilter;curveTexture.needsUpdate=true;
  const geometry=new T.InstancedBufferGeometry(),quad=new T.PlaneGeometry(1,1);geometry.index=quad.index;geometry.attributes.position=quad.attributes.position;geometry.attributes.uv=quad.attributes.uv;geometry.setAttribute('slot',new T.InstancedBufferAttribute(Float32Array.from({length:Math.max(1,count)},(_,i)=>i),1).setUsage(T.DynamicDrawUsage));geometry.instanceCount=count;
  const neutral=new T.DataTexture(new Uint8Array([255,255,255,255]),1,1);neutral.needsUpdate=true;const maps=[...textures];while(maps.length<12)maps.push(neutral);
  const uniforms={uData:{value:dataTexture},uCurves:{value:curveTexture},uDataRows:{value:Math.max(1,count)},uCurveRows:{value:curveRows},uTime:{value:this.elapsed},uFade:{value:this.fade??1},uMaps:{value:maps},uMapTexels:{value:maps.map(t=>new T.Vector3(1/(t.image?.width||1),1/(t.image?.height||1),mixedFlags.get(t)?1:0))},uDepth:{value:neutral},uMovingDepth:{value:neutral},uResolution:{value:new T.Vector2(1,1)},uNear:{value:.1},uFar:{value:12000},uPerspective:{value:0},uDepthReady:{value:0}};
  this.lightDirection??=new T.Vector3(-1800,3500,-2200).normalize();this.lightColor??=new T.Color(1,1,1);
  Object.assign(uniforms,{uLightDirection:{value:this.lightDirection},uLightColor:{value:this.lightColor},uGlowPass:{value:0}});
  const material=particleMaterial(T,uniforms);
  material.userData.scraplabParticles=true;const mesh=new T.Mesh(geometry,material);mesh.frustumCulled=false;mesh.matrixAutoUpdate=false;mesh.renderOrder=21;mesh.raycast=()=>{};mesh.userData.scraplabParticles=true;
  const glowSlots=selected.reduce((total,c)=>total+(c.e.glowStrength>0?c.count:0),0);
  // Mesh effects borrow these data textures and can replace mesh.material or
  // call the captured disposer without a receiver. Track the owned shader
  // separately and keep disposal independent of its call-site binding.
  const draw={mesh,uniforms,neutral,ownedMaterial:material,count,data,curves,paths,spans,glowSlots,rows:curveRows,dispose(keepMaterial=false){draw.spans=null;geometry.dispose();if(!keepMaterial){draw.ownedMaterial.dispose();draw.glowMaterial?.dispose()}dataTexture.dispose();curveTexture.dispose();neutral.dispose();draw.glowScene?.clear()}};
  return draw;
 }
 animate(now,reducedMotion=false){
  const start=performance.now(),paused=!this.visible||globalThis.document?.hidden||reducedMotion;
  if(this.lastTime!==null&&!paused)this.elapsed+=Math.min(.1,Math.max(0,(now-this.lastTime)/1000));this.lastTime=now;
  if(this.elapsed>4096){
   const dt=4096;
   this.elapsed-=dt;this.timeOffset=(this.timeOffset||0)+dt;this.effects?.rebase(dt);
   if(this.draw){
    this.draw.spans=null;rebasePaths(this.draw,dt);
    advanceClocks(this.draw.data,0,this.draw.count,dt,this.draw.curves);
    this.draw.uniforms.uData.value.needsUpdate=true;
   }
  }
  this.effects?.animate(this.elapsed);
  if(this.draw){this.draw.uniforms.uTime.value=this.elapsed;this.draw.uniforms.uFade.value=this.fade??1}
  const sortKey=this.camera?[this.elapsed,...this.camera.matrixWorldInverse.elements].join(","):"";
  if(this.visible&&sortKey!==this.sortedKey&&this.draw?.count&&this.camera&&!this.sorting&&now-this.lastOrder>=125&&this.pool.queue.length<4){this.lastOrder=now;this.sortedKey=sortKey;this.sorting=true;const draw=this.draw,ticket=this.revision,payload={data:draw.data,curves:draw.curves,paths:draw.paths,rows:draw.rows,count:draw.count,time:this.elapsed,view:this.camera.matrixWorldInverse.toArray()};this.pool.run('particle-order',payload,()=>particleOrder(payload)).then(order=>{if(!this.disposed&&ticket===this.revision&&draw===this.draw){draw.mesh.geometry.attributes.slot.array.set(order);draw.mesh.geometry.attributes.slot.needsUpdate=true;this.stats.sorts++}}).catch(error=>{if(!this.disposed)this.error=error.message}).finally(()=>{this.sorting=false})}
  this.cpuMs=performance.now()-start;
 }
 setDepth(target,renderer,camera,moving=null){if(!this.draw)return;const u=this.draw.uniforms;
  u.uDepthReady.value=target?.depthTexture?(moving?.depthTexture?2:1):0;
  u.uDepth.value=target?.depthTexture||this.draw.neutral;
  u.uMovingDepth.value=moving?.depthTexture||this.draw.neutral;
  renderer.getDrawingBufferSize(u.uResolution.value);u.uNear.value=camera.near;u.uFar.value=camera.far;u.uPerspective.value=camera.isPerspectiveCamera?1:0}
 setEnvironment(sun){
  if(!sun)return;const T=this.T;this.lightDirection??=new T.Vector3();this.lightColor??=new T.Color();this.lightTarget??=new T.Vector3();
  sun.getWorldPosition(this.lightDirection);sun.target.getWorldPosition(this.lightTarget);this.lightDirection.sub(this.lightTarget).normalize();
  this.lightColor.copy(sun.color).multiplyScalar(Math.max(0,sun.intensity));
 }
 hasGlow(){return !!(this.visible&&this.root.visible&&(this.fade??1)>0&&this.draw?.glowSlots)}
 renderGlow(renderer,camera,target,width,height){
  const draw=this.draw;if(!draw?.count||!target?.depthTexture)return;
  // Hold the linear program separately from the screen program. Share
  // the sorted batch, all texture bindings and every uniform descriptor.
  // Switching targets then needs no new linkage or program-key lookup.
  if(!draw.glowScene){
   draw.glowScene=new this.T.Scene();
   draw.glowMaterial??=particleMaterial(this.T,draw.uniforms);
   draw.glowMesh=new this.T.Mesh(draw.mesh.geometry,draw.glowMaterial);
   draw.glowMesh.matrixAutoUpdate=false;draw.glowMesh.frustumCulled=false;
   draw.glowScene.add(draw.glowMesh);
  }
  draw.glowMesh.matrix.copy(draw.mesh.matrixWorld);
  const u=draw.uniforms,depth=u.uDepth.value,moving=u.uMovingDepth.value,ready=u.uDepthReady.value,w=u.uResolution.value.x,h=u.uResolution.value.y,near=u.uNear.value,far=u.uFar.value,perspective=u.uPerspective.value,pass=u.uGlowPass.value;
  try{this.setDepth(target,renderer,camera);u.uResolution.value.set(width,height);u.uGlowPass.value=1;renderer.render(draw.glowScene,camera)}
  finally{u.uDepth.value=depth;u.uMovingDepth.value=moving;u.uDepthReady.value=ready;u.uResolution.value.set(w,h);u.uNear.value=near;u.uFar.value=far;u.uPerspective.value=perspective;u.uGlowPass.value=pass}
 }
 diagnostics(){return{...this.stats,effects:this.effects?.diagnostics(),emissionBytes:this.surfaces?.bytes||0,contacts:this.contacts?.diagnostics(),componentCoverage:this.componentCoverage,ready:!!this.ready,visible:this.visible,generation:this.generation,cells:this.cells.size,requests:this.requests.size,loading:!!this.pendingKey||this.requests.size>0||!!this.effects?.loading,coverage:this.coverage,error:this.error,cpuMs:this.cpuMs||0}}
 pruneTextures(){for(const [key,r] of this.assets.textureResources||[])if(key.startsWith('particle-textures/')&&r.refs===0&&!r.promise){this.assets.disposeResource(r);this.assets.textureResources.delete(key)}}
 releaseDraw(keepMaterial=false){if(this.draw){this.root.remove(this.draw.mesh);this.draw.dispose(keepMaterial);this.draw=null}}
 clear(){this.revision++;this.surfaces?.clear();this.contacts?.clear();this.pendingKey='';this.activeKey='';this.releaseDraw();this.assets.releaseTextureKeys(this.ownership.textureKeys);this.stats.slots=this.stats.emitters=this.stats.draws=this.stats.textureBytes=this.stats.bufferBytes=0;this.pruneTextures()}
 dispose(){this.disposed=true;for(const c of this.controllers)c.abort();this.effects?.dispose();this.clear();this.cells.clear();this.parent.remove(this.root)}
}
