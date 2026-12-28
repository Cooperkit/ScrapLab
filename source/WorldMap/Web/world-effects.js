import {normalizeEmitters,vector,clamp,emitterMatchesHealth,particleOrder} from './particle-data.js';
import {EFFECT_LIMITS,componentRotation,emitterCenter,areaScale,splashUnits,tintLaserClouds,joinWingMotion,groupBuffers,planEffects,field,point,eligible,effectColor,particleTint,parameters,timeline,normalizeEffectAsset,componentRoutes,EffectReservations} from './effect-data.js';
import {effectSurface,makeTrack,slotFor} from './effect-surface.js';
import {rebasePaths,advanceClocks} from './particle-path.js';
import {buildMeshDraw,orderedLaserDraw} from './effect-mesh.js';
import {RoomLights} from './room-lights.js';
import {scatterProfile} from './surface-lights.js';
import {SavedTrackScenery} from './arena-track.js';
import {materialTextures} from './texture-readiness.js';

const owner=()=>({modelKeys:new Set(),materialKeys:new Set(),textureKeys:new Set()});
const frame=()=>new Promise(resolve=>setTimeout(resolve,0));
export class WorldEffects{
 constructor(T,host){
  this.T=T;this.host=host;this.assets=host.assets;this.definitions=new Map();this.active=new Map();this.pending=[];this.bufferSequence=0;this.revision=0;this.lastUpdate=-Infinity;this.errors=[];this.skipped=0;this.loading=false;
  this.root=new T.Group();this.root.name='Native mesh particles';host.root.add(this.root);
  this.solids=new T.Group();this.solids.name='Animated world effect models';host.parent.add(this.solids);
  // Fixed light types/counts avoid shader recompilation as cells stream in.
  // No shadow maps or volumetric passes; at most two points and two spots.
  this.lightRoot=new T.Group();this.lightRoot.name='Local world effect lights';host.parent.add(this.lightRoot);
  this.lightRoot.visible=false;
  this.lights=[new T.PointLight(),new T.PointLight(),new T.SpotLight(),new T.SpotLight()];
  for(const light of this.lights){light.intensity=0;light.castShadow=false;light.decay=0;this.lightRoot.add(light);if(light.target)this.lightRoot.add(light.target)}
  this.assets.renderBatcher?.setLightPool(this.lightRoot);
  this.lightItems=[];
  this.dummy=new T.Object3D();this.convert=new T.Quaternion().setFromAxisAngle(new T.Vector3(1,0,0),-Math.PI/2);this.frustum=new T.Frustum();this.matrix=new T.Matrix4();this.sphere=new T.Sphere();
 }
 async initialize(manifest,signal){
  this.roomLights=new RoomLights(this.T,manifest,this.assets.decodePool);
  this.resources=field(manifest,'resources')||{};this.reservations=new EffectReservations(this.resources);this.assets.resourceIdentities??={};
  for(const [route,r] of Object.entries(this.resources))if(field(r,'identity'))this.assets.resourceIdentities[route]=field(r,'identity');
  const meshes=[],inputs=[];
  for(const [name,raw] of Object.entries(field(manifest,'components')||{})){
   signal?.throwIfAborted();const list=[];
   for(const c of raw){if(!['mesh','renderable','pointLight','spotLight'].includes(c.kind))continue;const component={...c,asset:normalizeEffectAsset(c.asset)};
    if(c.kind==='renderable'){
     component.track=makeTrack(this.T,c.motion);
     component.moves=!!(component.track||c.curves?.offsetRotation);
     // Static, instanced projections need no per-frame CPU transforms. They
     // share the bounded mesh pool instead of displacing animated machinery.
     component.projector=!component.moves&&!!component.slots?.length&&component.slots.every(s=>/^Laser/.test(s.material));
     for(const s of component.asset.submeshes)if(/^Laser|^LightCone/i.test(s.material))s.renderMode='TRANSPARENT_BLEND';
    }
    if(c.kind==='mesh'){
     const rawEmitter={...c.emitter},uv=c.custom?.uv0||component.slots?.find(s=>s.custom?.uv0)?.custom.uv0;
     for(const s of component.asset.submeshes)s.renderMode='TRANSPARENT_BLEND';
     if(component.poses?.some(Boolean))component.asset.modelSpace='MESH_LOCAL';
     if(uv?.u>0&&uv?.v>0)rawEmitter.tiles=[Math.round(1/uv.v),Math.round(1/uv.u)];
     meshes.push(component);inputs.push(rawEmitter);
    }
    list.push(component);
   }this.definitions.set(name,list);
  }
  const emitters=await normalizeEmitters(this.assets.decodePool,inputs,signal);
  for(let i=0;i<meshes.length;i++)meshes[i].emitter=emitters[i];
  for(const [name,components] of this.definitions){
   splashUnits(components);
   const sheets=this.host.definitions?.get(name);
   tintLaserClouds(components,sheets);
   joinWingMotion(components,sheets);
  }
  if(this.assets.terrain?.extent?.Track&&field(manifest,'trackShells')?.length)
   this.trackScenery=new SavedTrackScenery(this,manifest,this.assets.terrain);
  this.ready=true;
 }
 update(bounds,zoom,quality,layers,{camera,worldPerPixel=1,time=.5,focus=null,section=null}={}){
  this.trackScenery?.update(bounds,quality,layers.has('terrain'),focus,camera);
  this.visible=this.host.enabled&&layers.has('ground')&&layers.has('terrain')&&zoom>=3.5;this.root.visible=this.solids.visible=this.visible;
  const now=performance.now();if(!this.visible){this.lightRoot.visible=false;for(const light of this.lights)light.intensity=0;this.hiddenAt??=now;if(now-this.hiddenAt>3000)this.clear();return}if(this.hiddenAt!=null){this.hiddenAt=null;this.viewKey='';this.lastUpdate=-Infinity}
  if(!this.ready||!camera||this.camera===camera&&quality===this.quality&&this.sceneTime===time&&now-this.lastUpdate<200)return;this.lastUpdate=now;if(this.quality&&this.quality!==quality)this.clear();this.camera=camera;this.quality=quality;this.budget=EFFECT_LIMITS[quality]||EFFECT_LIMITS.BALANCED;
  this.sceneTime=time;const viewKey=[this.host.contacts?.revision,quality,time,camera.isPerspectiveCamera,zoom,worldPerPixel,focus?.x,focus?.y,focus?.z,section?.low,section?.high,...Object.values(bounds),...camera.matrixWorld.elements,...camera.projectionMatrix.elements,...this.host.cells.keys()].join('|');
  if(viewKey===this.viewKey){this.pump();return}this.viewKey=viewKey;
  camera.updateMatrixWorld();this.frustum.setFromProjectionMatrix(this.matrix.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse));
  const cx=focus?.x??(bounds.x0+bounds.x1)/2,cy=focus?-focus.z:(bounds.y0+bounds.y1)/2,q=quality==='HIGH'?2:quality==='BALANCED'?1:0,candidates=[];
  for(const placements of this.host.cells.values())for(const p of placements){if(!eligible(p,time)||this.trackScenery?.anchors.has(field(p,'id')))continue;const pos=point(field(p,'position'));
   if(pos[0]<bounds.x0-96||pos[0]>bounds.x1+96||pos[1]<bounds.y0-96||pos[1]>bounds.y1+96)continue;
   for(const c of this.definitions.get(field(p,'effect'))||[]){const e=c.emitter;if(e&&(e.water_mask==='under_water'&&this.host.contacts?.water===false||!emitterMatchesHealth(e,field(p,'health'))||!e.slots||(e.quality==='high'?2:e.quality==='medium'?1:0)>q))continue;
    const scale=e?areaScale(e,point(field(p,'scale'))):point(field(p,'scale')),radius=e?Math.max(2,e.extent||0):Math.max(8,c.asset.width||0,c.asset.height||0);
    const retained=this.active.has(field(p,'effect')+'/'+c.id);
    const at=e?emitterCenter(this.T,this.sphere.center,p,e,...pos):this.sphere.center.set(pos[0],pos[2],-pos[1]);
    this.sphere.radius=Math.min(128,radius*Math.max(...scale)+(retained?12:8));if(!this.frustum.intersectsSphere(this.sphere))continue;
    if(e&&Math.max(e.width[0],e.height[0])*Math.max(...scale)/worldPerPixel<(retained?.45:.6))continue;
    if(section&&(at.y-this.sphere.radius>section.high||at.y+this.sphere.radius<section.low))continue;
    const offFloor=section&&!section.contains(at.y);
    candidates.push({c,p,distance:Math.hypot(at.x-cx,-at.z-cy,focus?at.y-focus.y:0)+(offFloor?12:0),key:field(p,'effect')+'/'+c.id});
   }
  }
  candidates.sort((a,b)=>a.distance-b.distance||String(field(a.p,'id')).localeCompare(String(field(b.p,'id'))));
  const {groups,lightItems,skipped}=planEffects(candidates,this.budget,this.resources);
  this.lightItems=camera.isPerspectiveCamera?lightItems:[];this.skipped=skipped;
  for(const g of groups.values())g.signature=quality+'|'+(g.c.emitter?.contact?this.host.contacts?.revision:'')+'|'+g.items.map(x=>field(x.p,'id')+':'+x.count).sort().join('|');
  this.desired=groups;
  for(const [key,b] of this.active){const wanted=groups.has(key);b.group.visible=wanted;if(!wanted){this.release(b);this.active.delete(key)}}
  // Free outgoing slots before admitting a larger group. A camera update
  // can transfer many reservations between two nearby effects.
  const delta=g=>g.items.reduce((n,x)=>n+x.count,0)-(this.active.get(g.key)?.instances||0);
  this.pending=[...groups.values()].filter(g=>this.active.get(g.key)?.signature!==g.signature&&
   (this.working?.key!==g.key||this.working?.signature!==g.signature)).sort((a,b)=>Math.min(0,delta(a))-Math.min(0,delta(b)));
  this.pump();
 }
 async pump(){
  if(this.loading||this.disposed||!this.pending.length||performance.now()<this.retryAt)return;const g=this.pending.shift();if(this.desired?.get(g.key)?.signature!==g.signature)return this.pump();
  this.loading=true;this.working=g;const ticket=this.revision,o=owner(),b={...g,owner:o,group:new this.T.Group(),draws:[],meshes:[],triangles:0,instances:0};
  const projection=g.c.projector,capacity=projection?this.budget.instances/2:0;
  const memory='buffers:'+(++this.bufferSequence);b.bufferKey=memory;b.capacity=capacity;
  this.resources[memory]={Reservation:projection?groupBuffers(g.c,this.budget):g.items.reduce((sum,x)=>sum+x.count*(g.c.emitter?.birth||g.c.emitter?.contact?4096:1024)+16384,0)};
  const paths=[...componentRoutes(g.c),memory];
  try{
   if(!this.reservations.reserve(o,paths,this.budget.bytes)){
    const previous=this.active.get(g.key);
    if(previous&&!projection){this.release(previous);this.active.delete(g.key)}
    if(!previous||!this.reservations.reserve(o,paths,this.budget.bytes)){this.skipped++;return}
   }
   const source=await this.assets.acquireModel(g.c.asset,o);if(this.disposed||ticket!==this.revision)return;
   const visible=source.parts.filter(p=>!(p.resolvedVisual||this.assets.visualFor(g.c.asset,p)).hidden);
   const parts=g.c.kind==='mesh'?orderedLaserDraw(g.c,visible):visible,old=this.active.get(g.key);
   const cost={draws:parts.length,buffers:parts[0]?.laserPair?.bytes||0,triangles:parts.reduce((sum,p)=>sum+p.drawCount/3,0)};
   // The file can contain more than one range per slot. Replan once after
   // learning the exact source count. Never admit an oversized group.
   if(!g.c.cost&&this.ready){
    this.viewKey='';
    g.c.cost=cost;
   }
   if(cost.buffers){
    this.resources[memory].Reservation+=cost.buffers;
    if(this.reservations.bytes()>this.budget.bytes){this.skipped++;return}
   }
   const peers=[...this.active.values()].filter(x=>x!==old),mesh=g.c.kind==='mesh';
   const usedDraws=peers.filter(x=>(x.c.kind==='mesh')===mesh).reduce((sum,x)=>sum+x.meshes.length,0);
   if(usedDraws+parts.length>(mesh?this.budget.draws:this.budget.solidDraws)){this.skipped++;return}
   const pool=mesh||!!projection,shared=x=>x.c.kind==='mesh'||!!x.c.projector;
   const perInstance=cost.triangles,remaining=this.budget.triangles-peers.filter(shared).reduce((sum,x)=>sum+x.triangles,0);
   const usedInstances=peers.filter(x=>shared(x)===pool).reduce((sum,x)=>sum+x.instances,0);
   let available=pool?Math.max(0,Math.min(this.budget.instances-usedInstances,Math.floor(remaining/Math.max(1,perInstance)))):Math.max(0,this.budget.renderables-usedInstances);
   const items=[];for(const item of g.items){const count=Math.min(item.count,available);if(count>0){items.push({...item,count});available-=count}}if(!items.length){this.skipped++;return}
   b.items=items;b.instances=items.reduce((sum,x)=>sum+x.count,0);b.triangles=perInstance*b.instances;this.skipped+=g.items.reduce((sum,x)=>sum+x.count,0)-b.instances;
   const current=()=>!this.disposed&&ticket===this.revision&&this.desired?.get(g.key)?.signature===g.signature;
   if(projection&&old&&current()&&old.capacity>=items.length){
    old.signature=g.signature;old.items=items;old.instances=items.length;old.triangles=b.triangles;
    for(const m of old.meshes)m.count=items.length;
    old.lastTime=undefined;this.animate(this.host.elapsed);return;
   }
   if(mesh)await this.prepareMesh(b,parts,current);else await this.prepareSolid(b,parts,current);
   if(!current())return;
   // Parts can enable another UV channel, a cone, a paired hologram or
   // material-specific occlusion. Link the resolved variant offscreen before
   // the first visible draw. The old owner stays active while linking.
   if(mesh&&b.meshes.length&&this.assets.renderBatcher?.warmup){
    await this.assets.renderBatcher.warmup(b.meshes);
    if(!current())return;
   }
   if(old)this.release(old);this.active.set(g.key,b);(mesh?this.root:this.solids).add(b.group);b.committed=true;this.revision++;this.host.dirty=true;this.animate(this.host.elapsed);
  }catch(error){this.errors.push({component:g.key,error:error.message});if(this.errors.length>32)this.errors.shift();this.retryAt=performance.now()+5000;this.viewKey='';
  }finally{if(!b.committed)this.release(b);this.loading=false;this.working=null;await frame();if(!(performance.now()<this.retryAt))this.pump()}
 }
 async prepareMesh(b,parts,current=()=>!this.disposed){
  const T=this.T,c=b.c,selected=b.items.map(({p,count})=>{
   const params=parameters(c,p),e={...c.emitter},tint=particleTint(e,params.Color),linear=new T.Color(tint[0],tint[1],tint[2]).convertSRGBToLinear();e.tint=[linear.r,linear.g,linear.b,tint[3]];
   const scale=point(field(p,'scale')),parameterScale=vector(params.Scale,[1,1,1]);const placement={...p,Scale:{X:scale[0]*parameterScale[0],Y:scale[1]*parameterScale[1],Z:scale[2]*parameterScale[2]}};
   if(params.lifetimeMultiplier>0)e.life=e.life.map(v=>v*clamp(params.lifetimeMultiplier,.01,10));return{p:placement,e,count};
  });
  if(c.emitter.type==='mesh'){
   await this.host.surfaces.prepare(selected,current);
   if(!current())return;
  }
  if(c.emitter.contact){
   await this.host.contacts.prepare(selected,current);
   if(!current())return;
  }
  // Pose files use mesh-local vertices. FBX node translation is the artist's
  // side-by-side pose preview, not a displacement of the live particle.
  const poses=[];
  for(const model of c.poses||[c.asset.poseModel]){
   poses.push(model?await this.assets.acquireModel({...c.asset,modelSpace:'MESH_LOCAL',model},b.owner):null);
   if(!current())return;
  }
  for(let i=0;i<parts.length;i++){
   const part=parts[i],v=part.resolvedVisual||this.assets.visualFor(c.asset,part),textures={};
   const slot=slotFor(c,v),names=slot?.textures||{},type=slot?.material||v.material||'';
   const atlas=/UvAnim|WaterAnim/i.test(type);
   const routes={asg:v.asg||names.ags,normal:v.normal,detailNormal:v.detailNormal,diffuse:names.cone||v.diffuse,flow:names.flowMap,
    cap:names.mapCap||names.lightCap||names.fbdrf||(/^Fbrdf/i.test(type)?v.diffuse:null),laser:names.laser,mask:names.laserMask};
   if(part.laserPair){
    const other=part.laserPair.alternate.textures;
    routes.altLaser=other.laser;routes.altMask=other.laserMask;
   }
   for(const [key,route] of Object.entries(routes)){
    if(!route)continue;
    const sheet=atlas&&key!=='cap';
    const texture=await this.assets.acquireTexture(route,key==='diffuse'&&!names.cone||key==='cap',sheet?'clamp':'repeat',b.owner,sheet?'effect-sheet':'native');
    if(!current())return;
    if(sheet&&(texture.generateMipmaps!==false||texture.minFilter!==T.LinearFilter)){
     texture.generateMipmaps=false;texture.minFilter=T.LinearFilter;texture.needsUpdate=true;
    }
    textures[key]=texture;
   }
   if(this.assets.prepareEffectTextures){
    await this.assets.prepareEffectTextures(Object.values(textures),current);
    if(!current())return;
   }
   const sourceIndex=i;
   const draw=buildMeshDraw(T,this.host,selected,c,part,textures,poses.map(model=>model?.parts[sourceIndex]),slot,v);
   // Vertex positions are already world-space. This origin affects Three's
   // transparent sort only, never the shader's geometry transform.
   const at=new T.Vector3();
   for(const x of b.items)draw.mesh.position.add(emitterCenter(T,at,x.p,c.emitter,...point(field(x.p,'position'))));
   draw.mesh.position.multiplyScalar(1/b.items.length);draw.mesh.updateMatrix();
   b.draws.push(draw);b.meshes.push(draw.mesh);b.group.add(draw.mesh);await frame();
  }
 }
 async prepareSolid(b,parts,current=()=>!this.disposed){
  const T=this.T,c=b.c,tintArray=effectColor(c.color),tint=new T.Color(tintArray[0],tintArray[1],tintArray[2]).convertSRGBToLinear();
  for(const part of parts){
   const visual=part.resolvedVisual||this.assets.visualFor(c.asset,part);
   const surface=await effectSurface(T,this.assets,b,visual);
   if(!current())return;
   const material=surface||await this.assets.acquireMaterial(c.asset,visual,tint,b.owner);
   if(!current())return;
   if(!surface&&material.side!==T.FrontSide){material.side=T.FrontSide;material.needsUpdate=true}
   if(material.depthWrite)b.writesDepth=true;
   const mesh=new T.InstancedMesh(part.view,material,b.capacity||b.items.length);mesh.count=b.items.length;if(c.moves||c.projector)mesh.instanceMatrix.setUsage(T.DynamicDrawUsage);mesh.frustumCulled=false;mesh.raycast=()=>{};mesh.userData.scraplabEffectSolid=true;b.meshes.push(mesh);b.group.add(mesh);await frame();
  }
  // These are installed solid models animated by an effect, not billboard
  // emitters. Prepare the actual instancing and lighting variants while they
  // are still off the scene. The owner rechecks the view before publication.
  if(!current()||!b.meshes.length)return;
  const batcher=this.assets.renderBatcher;
  await batcher?.warmup?.(b.meshes);
  const renderer=batcher?.warmContext?.renderer;
  if(current()&&renderer&&this.assets.prepareEffectTextures)
   await this.assets.prepareEffectTextures(materialTextures(renderer,b.meshes),current);
 }
 animate(time){
  this.animatedSolids=false;const T=this.T;if(!this.visible)return;this.animateLights(time);
  for(const b of this.active.values()){
   if(!b.group.visible)continue;
   if(b.c.kind==='mesh'){
    const phase=time*(b.c.emitter.clockRate||1);
    for(const draw of b.draws){draw.uniforms.uTime.value=phase;draw.uniforms.uFade.value=this.host.fade??1}
    if(b.draws[0]?.count>1&&this.camera&&!b.sorting&&time-(b.sortedAt??-Infinity)>=.2&&this.assets.decodePool.queue.length<2){b.sorting=true;b.sortedAt=time;const draw=b.draws[0],payload={data:draw.data,curves:draw.curves,paths:draw.paths,rows:draw.rows,count:draw.count,time:phase,view:this.camera.matrixWorldInverse.toArray()};this.assets.decodePool.run('particle-order',payload,()=>particleOrder(payload)).then(order=>{if(b.released)return;for(const d of b.draws){d.mesh.geometry.attributes.slot.array.set(order);d.mesh.geometry.attributes.slot.needsUpdate=true}}).catch(e=>{this.errors.push({component:b.key,error:e.message})}).finally(()=>{b.sorting=false})}continue;
   }
   if(b.c.moves&&b.writesDepth)this.animatedSolids=true;
   if(b.lastTime===time)continue;
   const authoredTime=time+(this.timeOffset||0),localTime=Math.max(0,authoredTime-Number(b.c.delay||0));
   for(const m of b.ownedMaterials||[])if(m.userData.effectClock)m.uniforms.clockTime.value=localTime;
   if(!b.c.moves&&b.lastTime!==undefined)continue;
   b.lastTime=time;
   const track=b.c.track?.(localTime);
   for(let i=0;i<b.items.length;i++){
    const p=b.items[i].p,c=b.c,params=parameters(c,p),pos=point(field(p,'position')),s=point(field(p,'scale')),rotation=field(p,'rotation')||{},pq=new T.Quaternion(...['x','y','z','w'].map((k,j)=>Number(field(rotation,k)??(j===3?1:0)))).normalize();
    const offset=new T.Vector3(...vector(c.offset));
    if(track)offset.add(track.p);
    offset.multiply(new T.Vector3(...s)).applyQuaternion(pq).add(new T.Vector3(...pos));
    const angles=timeline(c.curves?.offsetRotation,Math.max(0,authoredTime-Number(c.delay||0)),vector(params.offsetRotation)),eq=componentRotation(T,vector(c.rotation),vector(c.direction,[0,0,1])),spin=new T.Quaternion().setFromEuler(new T.Euler(...angles.map(v=>v*Math.PI/180)));
    this.dummy.position.set(offset.x,offset.z,-offset.y);this.dummy.quaternion.copy(this.convert).multiply(pq).multiply(eq).multiply(spin);
    if(track)this.dummy.quaternion.multiply(track.q);
    const scale=vector(params.offsetScale,[1,1,1]),local=vector(c.scale,[1,1,1]);this.dummy.scale.set(...s.map((v,j)=>v*scale[j]*local[j]));this.dummy.updateMatrix();for(const mesh of b.meshes)mesh.setMatrixAt(i,this.dummy.matrix);
   }for(const mesh of b.meshes)mesh.instanceMatrix.needsUpdate=true;
  }
 }
 animateLights(time){
  time+=this.timeOffset||0;
  for(const light of this.lights)light.intensity=0;const used={pointLight:0,spotLight:2};
  for(const item of this.lightItems){
   const {c,p}=item,light=this.lights[used[c.kind]++];
   if(!item.lampSettings){
    item.lampSettings={...c.defaults,...c.settings,...field(p,'parameters')};
    item.volume=scatterProfile(item.lampSettings);
   }
   const s=item.lampSettings,rotation=field(p,'rotation')||{},pq=new this.T.Quaternion(...['x','y','z','w'].map((k,j)=>Number(field(rotation,k)??(j===3?1:0)))).normalize();
   const pos=new this.T.Vector3(...vector(c.offset)).multiply(new this.T.Vector3(...point(field(p,'scale')))).applyQuaternion(pq).add(new this.T.Vector3(...point(field(p,'position'))));light.position.set(pos.x,pos.z,-pos.y);
   const tint=effectColor(timeline(c.curves?.color,time,s.color));light.color.setRGB(...tint.slice(0,3)).convertSRGBToLinear();
   light.distance=clamp(Number(s.radius??s.range??8),.1,128);
   const distance=this.camera?.position.distanceTo(light.position)||0,fade=s.nearFade?clamp(1-(distance-Number(s.nearFadeEnd||0))/Math.max(1,Number(s.nearFadeRange||128)),0,1):1;
   const power=clamp(Number(timeline(c.curves?.intensity,time,s.intensity??1)),0,10);
   const visibility=fade*(this.host.fade??1);
   light.intensity=power*fade*(this.host.fade??1);
   light.scraplabVolume=item.volume;
   light.scraplabVolumeFade=visibility*(c.curves?.intensity&&s.intensity>0?clamp(power/s.intensity,0,1):1);
   if(light.isSpotLight){const q=pq.clone().multiply(new this.T.Quaternion().setFromEuler(new this.T.Euler(...vector(c.rotation).map(v=>v*Math.PI/180)))),dir=new this.T.Vector3(...vector(c.direction,[0,0,-1])).applyQuaternion(q);light.target.position.copy(light.position).add(new this.T.Vector3(dir.x,dir.z,-dir.y));light.angle=clamp(Number(s.coneAngle??45)*Math.PI/180,.01,Math.PI/2);light.penumbra=clamp(Number(s.coneFade??.5),0,1)}
  }
  // The registered fixed pool is warmed both off and on before asset publication.
  // Empty areas must not shade every pixel against four zero-power lights.
  this.lightRoot.visible=this.lights.some(light=>light.intensity>.001);
 }
 release(b){if(b.released)return;b.released=true;b.group.removeFromParent();for(const draw of b.draws)draw.dispose();for(const m of b.ownedMaterials||[])m.dispose();if(b.c.kind==='renderable')for(const mesh of b.meshes)mesh.dispose?.();
  const textureKeys=new Set(b.owner.textureKeys);for(const key of b.owner.materialKeys)for(const t of this.assets.materialResources.get(key)?.value?.userData?.scraplabTextureResourceKeys||[])textureKeys.add(t);
  const resources=[[this.assets.modelResources,[...b.owner.modelKeys]],[this.assets.materialResources,[...b.owner.materialKeys]],[this.assets.textureResources,[...textureKeys]]];this.assets.releaseResources(b.owner);
  for(const [cache,keys]of resources)for(const key of keys){const record=cache.get(key);if(record&&!record.refs&&!record.promise){this.assets.disposeResource(record);cache.delete(key)}}this.reservations?.release(b.owner);if(b.bufferKey)delete this.resources[b.bufferKey];
 }
 rebase(dt){
  this.timeOffset=(this.timeOffset||0)+dt;
  for(const b of this.active.values()){
   b.sortedAt=-Infinity;
   for(const draw of b.draws){
    const shift=dt*(b.c.emitter.clockRate||1);
    rebasePaths(draw,shift);
    advanceClocks(draw.data,0,draw.count,shift,draw.curves);
    draw.uniforms.uData.value.needsUpdate=true;
   }
  }
 }
 clear(){this.revision++;this.viewKey='';this.pending=[];this.desired=new Map();for(const b of this.active.values())this.release(b);this.active.clear();this.animatedSolids=false;this.lightItems=[];for(const light of this.lights)light.intensity=0}
 diagnostics(){const all=[...this.active.values()];return{track:this.trackScenery?.diagnostics(),roomLights:this.roomLights?.diagnostics,meshInstances:all.filter(b=>b.c.kind==='mesh').reduce((s,b)=>s+b.instances,0),meshTriangles:all.filter(b=>b.c.kind==='mesh').reduce((s,b)=>s+b.triangles,0),meshDraws:all.filter(b=>b.c.kind==='mesh').reduce((s,b)=>s+b.meshes.length,0),projections:all.filter(b=>b.c.projector).reduce((s,b)=>s+b.instances,0),projectedTriangles:all.filter(b=>b.c.projector).reduce((s,b)=>s+b.triangles,0),renderableInstances:all.filter(b=>b.c.kind==='renderable'&&!b.c.projector).reduce((s,b)=>s+b.instances,0),renderableDraws:all.filter(b=>b.c.kind==='renderable').reduce((s,b)=>s+b.meshes.length,0),reservedBytes:this.reservations?.bytes()||0,loading:this.loading,queued:this.pending.length,skipped:this.skipped,errors:this.errors}}
 dispose(){this.disposed=true;this.trackScenery?.dispose();this.roomLights?.dispose();this.clear();this.root.removeFromParent();this.solids.removeFromParent();this.lightRoot.removeFromParent();if(this.assets.renderBatcher?.warmLightPool===this.lightRoot)this.assets.renderBatcher.setLightPool(null);for(const light of this.lights)light.dispose()}
}
