// A small, static light-space depth cache for the optional outdoor profile.
// It draws only scene-owned static meshes, before batching swaps sources out.
// Nothing in this pass contributes to the main depth, picks or world state.
const span=96,near=.25,far=224.25,depth=far-near;
export function sunEdge(layout,quality){
 if(!layout?.eligible)return 0;
 const max=quality==='HIGH'?1024:quality==='LOW'?512:768;
 for(const edge of [1024,768,512])if(edge<=max&&layout.bytes+8*edge*edge<=layout.limit)return edge;
 return 0;
}

export function shadowMaterial(T,m){
 const d=m.userData,cut=m.alphaTest>0,red=cut&&d.scraplabAsgMask,
       grid=(cut&&d.scraplabBlockGridUv)||!!d.scraplabWedgeFrame;
 // Diffuse alpha often encodes paint. Keep the same source as the material's
 // coverage test. ASG cutouts use red, never the normal green alpha channel.
 const diffuse=cut&&!red&&!d.scraplabPaintMask;
 const dst=new T.MeshDepthMaterial({colorWrite:false,side:m.side,
  map:grid||diffuse?m.map:null,alphaMap:cut?m.alphaMap:null,
  alphaTest:cut?m.alphaTest:0,opacity:m.opacity,blending:T.NoBlending});
 if(red||grid||cut&&!diffuse){
  dst.customProgramCacheKey=()=>'sl-sun-v1|'+[!!red,diffuse,grid?m.customProgramCacheKey():''].join('|');
  dst.onBeforeCompile=(shader,renderer)=>{
   if(grid){
    // Share only the vertex transform. Painted blocks can repeat the mask
    // across several grid cells and wedge borders have inset corners.
    const src={vertexShader:shader.vertexShader,fragmentShader:'',uniforms:{}};
    m.onBeforeCompile(src,renderer);
    shader.vertexShader=src.vertexShader;
    if(src.uniforms.scraplabWidth)shader.uniforms.scraplabWidth=src.uniforms.scraplabWidth;
   }
   if(!diffuse)shader.fragmentShader=shader.fragmentShader.replace('#include <map_fragment>','');
   if(red)shader.fragmentShader=shader.fragmentShader.replace('#include <alphamap_fragment>',
    'diffuseColor.a *= texture2D(alphaMap,vAlphaMapUv).r;');
  };
 }
 return dst;
}

// A camera frustum is a poor caster filter. A tree just behind the camera
// can project into the middle of the picture. Limit the sun's own frustum
// to the active set of resident owners, including its loaded guard cells.
function region(assets,terrain,center){
 const size=assets.chunkManifest?.size??64,scope=[],cells=[],ids=[];
 if(terrain.root.visible&&terrain.closeSurface?.visible){
  for(const {mesh,lakeCell} of terrain.closeMeshes.values()){
   const b=mesh.geometry.boundingBox;
   if(lakeCell||b&&(b.max.x<center.x-136||b.min.x>center.x+136||
        b.max.z<center.z-136||b.min.z>center.z+136))continue;
   ids.push(mesh.id);cells.push(mesh);
  }
 }
 ids.push(-1);
 for(const chunk of assets.chunks.values()){
  if(!chunk.desired||chunk.disposed||!chunk.meshes.staticModels.size)continue;
  if(chunk.x+size<center.x-136||chunk.x>center.x+136||
     chunk.y+size< -center.z-136||chunk.y> -center.z+136)continue;
  ids.push(chunk.group.id,chunk.meshes.modelRevision);
  scope.push(chunk);
 }
 return {key:ids.join(','),scope,cells};
}
function* sources({scope,cells}){
 yield* cells;
 for(const chunk of scope)yield* chunk.meshes.staticModels;
}

export class SunDepth {
 constructor(T){
  this.T=T;this.camera=new T.OrthographicCamera(-span/2,span/2,span/2,-span/2,near,far);
  this.scene=new T.Scene();this.scene.matrixWorldAutoUpdate=false;
  this.anchor=new T.Vector3();this.matrix=new T.Matrix4();this.frustum=new T.Frustum();
  this.contributors=new Set();this.materials=new Map();this.solid=new Map();this.original=[];this.hidden=[];
  this.stats={builds:0,slices:0,reuses:0,sources:0,casters:0,triangles:0,bytes:0,reason:'OFF',error:''};
 }
 reset(){
  this.valid=false;this.pending=null;this.extending=false;this.contributors.clear();this.original.length=0;this.scene.children.length=0;
  for(const m of this.materials.values())m.dispose();
  this.materials.clear();
 }
 release(reason='OFF'){
  this.stats.reason=reason;this.stats.bytes=0;
  if(!this.target)return;
  this.reset();this.target.dispose();this.target=null;
  this.assets=this.terrain=this.coverage=this.capabilities=this.desired=this.region=null;
  for(const m of this.solid.values())m.dispose();
  this.solid.clear();
 }
 material(m){
  const specific=m.alphaTest>0||m.userData.scraplabWedgeFrame;
  const cache=specific?this.materials:this.solid,key=specific?m:m.side;
  let result=cache.get(key);
  if(!result){result=shadowMaterial(this.T,m);cache.set(key,result)}
  return result;
 }
 canExtend(next){
  if(!this.valid||this.contributors.size>=4096)return false;
  const cells=new Set(next.cells),scope=new Map(next.scope.map(c=>[c.group,c.meshes.staticModels]));
  // Source buffers are immutable over their publication lifetime. Only
  // additions are monotone for a depth minimum. A removal or layer toggle
  // must clear the old target before even one more frame can use it.
  for(const o of this.contributors){
   if(o.userData.closeTerrain){if(!cells.has(o))return false}
   else if(!o.visible||!scope.get(o.parent)?.has(o))return false;
  }
  return true;
 }
 begin(direction){
  const c=this.camera;
  c.position.fromArray(direction).multiplyScalar(near+depth*.5).add(this.anchor);
  c.lookAt(this.anchor);c.updateMatrixWorld();
  // Hold the texel grid still across small pans. Snap in light space so the
  // same rock samples the same position after a change of focus.
  const e=c.matrixWorldInverse.elements,step=span/this.target.width;
  for(let i=12;i<=13;i++)e[i]=Math.round(e[i]/step)*step;
  c.matrixWorld.copy(c.matrixWorldInverse).invert();
  c.position.setFromMatrixPosition(c.matrixWorld);
  this.matrix.multiplyMatrices(c.projectionMatrix,c.matrixWorldInverse);
  this.frustum.setFromProjectionMatrix(this.matrix);
  this.stats.sources=this.stats.casters=this.stats.triangles=0;
  this.pending=sources(this.region);
 }
 slice(renderer){
  const children=this.scene.children,prev=this.original,s=this.stats;
  const start=performance.now();let scanned=0,triangles=0;
  try{
   // Short, interruptible pages. A geometry or visibility change discards
   // the whole partial result before it can be sampled.
   while(scanned<640&&children.length<100&&triangles<270000){
    if(scanned&&!(scanned%32)&&performance.now()-start>1.1)break;
    const next=this.pending.next();
    if(next.done){this.pending=null;break}
    scanned++;s.sources++;
    const mesh=next.value,m=mesh.material,d=mesh.userData;
    if(this.contributors.has(mesh)||!mesh.visible&&!d.closeTerrain||!m?.visible||!m.depthWrite||m.transparent&&!d.closeTerrain||d.assetOcclusionOnly||
       !d.closeTerrain&&!(d.assetStaticPlacement&&d.assetExact)||mesh.layers.mask!==1||
       mesh.isInstancedMesh&&mesh.count===0)continue;
    if(mesh.scraplabFrustumTest?!mesh.scraplabFrustumTest(this.frustum):!this.frustum.intersectsObject(mesh))continue;
    const g=mesh.geometry;
    triangles+=Math.min(g.drawRange.count,g.index?.count??g.attributes.position.count)*(mesh.count??1)/3;
    mesh.material=this.material(m);prev.push(m);children.push(mesh);
    if(this.contributors.size<4096)this.contributors.add(mesh);
    if(!mesh.visible){mesh.visible=true;this.hidden.push(mesh)}
   }
   if(children.length){
    renderer.render(this.scene,this.camera);
    s.slices++;s.casters+=children.length;s.triangles+=triangles;
   }
  }finally{
   for(let i=0;i<children.length;i++)children[i].material=prev[i];
   for(const mesh of this.hidden)mesh.visible=false;
   children.length=prev.length=this.hidden.length=0;
   // The engine caches render items per scene. Release source references
   // immediately even if the next frame changes world or turns lighting off.
   const list=renderer.renderLists?.get(this.scene,0);
   if(list?.init&&list.finish){list.init();list.finish()}
  }
 }
 update(renderer,layout,quality,state,camera,focus,assets,terrain,now,reduced){
  const edge=sunEdge(layout,quality),s=this.stats;
  if(!edge||state.indoor||state.day<.08||!camera.isPerspectiveCamera||
     camera.position.distanceToSquared(focus)>134*134||!terrain?.closeActive||
     renderer.getRenderTarget()||renderer.getContext().isContextLost()||
     layout.width!==renderer.domElement.width||layout.height!==renderer.domElement.height||
     !assets?.root.visible||assets.visibilityAlpha<.99){
   this.release('OUT OF RANGE');return;
  }
  if(now<this.retryAt)return;
  if(this.capabilities!==renderer.capabilities||edge!==this.target?.width||
     this.assets!==assets||this.terrain!==terrain)this.release('NEW SCENE');
  const moved=!this.region||focus.distanceToSquared(this.anchor)>12*12;
  const stamp=[quality,state.time,terrain.root.visible,terrain.closeSurface?.visible,assets.modelVisibilityRevision].join('|');
  if(moved||this.desired!==assets.desiredKeys||this.coverage!==terrain.closeCoveredCells||
     this.revision!==assets.renderBatcher?.revision||this.stamp!==stamp){
   if(moved)this.anchor.copy(focus);
   const next=region(assets,terrain,this.anchor);
   if(moved||this.stamp!==stamp||this.region.key!==next.key){
    if(!moved&&this.stamp===stamp&&this.canExtend(next)){
     this.extending=true;this.pending=null;
    }else this.reset();
    this.changedAt=now;this.region=next;
   }
   this.coverage=terrain.closeCoveredCells;
   this.revision=assets.renderBatcher?.revision;this.desired=assets.desiredKeys;this.stamp=stamp;
  }
  if(this.valid){
   this.strength=reduced?1:Math.min(1,(now-this.readyAt)/240);
   s.reuses++;if(!this.extending)return;
  }
  const T=this.T;
  this.assets=assets;this.terrain=terrain;this.capabilities=renderer.capabilities;
  const previous=renderer.getRenderTarget(),auto=renderer.autoClear;
  try{
   if(!this.target){
    this.target=new T.WebGLRenderTarget(edge,edge,{depthBuffer:true,stencilBuffer:false,
     minFilter:T.NearestFilter,magFilter:T.NearestFilter});
    this.target.depthTexture=new T.DepthTexture(edge,edge,T.UnsignedIntType);
    this.target.texture.generateMipmaps=false;
    s.bytes=8*edge*edge;
   }
   if(now-this.changedAt<125){s.reason='WAITING';return}
   renderer.autoClear=false;renderer.setRenderTarget(this.target);
   if(!this.pending){
    if(this.extending)this.pending=sources(this.region);
    else {
     this.begin(state.direction);
     renderer.clear(false,true,false);
    }
   }
   s.reason=this.extending?'EXTENDING':'BUILDING';
   this.slice(renderer);
   if(!this.pending){
    if(!this.extending){
     this.valid=true;this.strength=reduced?1:0;this.readyAt=now;s.builds++;
    }else s.extensions=(s.extensions||0)+1;
    this.extending=false;s.reason='READY';s.error='';
    for(const m of this.materials.values())m.dispose();
    this.materials.clear();
   }
  }catch(error){
   this.release('FAILED');s.error=error.message;this.retryAt=now+5000;
  }finally{
   renderer.autoClear=auto;
   if(renderer.getRenderTarget()!==previous)renderer.setRenderTarget(previous);
  }
 }
 apply(u,fallback,state){
  const a=this.valid&&this.target;
  u.uSunDepth.value=a?this.target.depthTexture:fallback;
  const strength=a?this.strength*state.day*(1.-.65*state.rain)*(1.-.5*state.cloud):0;
  u.sunGrid.value.set(strength,a?1/a.width:0,span/depth,span);
  u.fromSun.value=this.matrix;
 }
}
