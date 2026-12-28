// One particle-free input shared with Water. Reuse settled depth; navigation,
// published geometry, projection and layer changes invalidate it explicitly.
// In the pinned r185 WebGL renderer, explicit MSAA uses one framebuffer
// of renderbuffers and a separate resolved texture framebuffer. Resolve
// just depth after opaque draws. The source remains the active draw
// framebuffer, so reading the destination texture cannot form feedback.
// Implicit render-to-texture, WebGL defaults and other layouts stay on
// the independent capture path. No GL queries or extra GPU allocations.
export function resolvedBuffers(renderer){
 const target=renderer.getRenderTarget?.();
 if(!target?.scraplabParticleTarget||!(target.samples>0)||!target.depthTexture||
    !target.resolveDepthBuffer||target.stencilBuffer||target.textures?.length!==1||
    !renderer.state?.bindFramebuffer)return null;
 const info=renderer.properties?.get(target);
 const src=info?.__webglMultisampledFramebuffer,dst=info?.__webglFramebuffer;
 if(!src||!dst||src===dst||Array.isArray(dst))return null;
 return {src,dst,target};
}
export function resolveDepth(renderer,{src,dst,target}){
 const gl=renderer.getContext(),state=renderer.state,{width:w,height:h}=target;
 state.bindFramebuffer(gl.READ_FRAMEBUFFER,src);
 try{
  state.bindFramebuffer(gl.DRAW_FRAMEBUFFER,dst);
  gl.blitFramebuffer(0,0,w,h,0,0,w,h,gl.DEPTH_BUFFER_BIT,gl.NEAREST);
 }finally{
  state.bindFramebuffer(gl.READ_FRAMEBUFFER,null);
  state.bindFramebuffer(gl.DRAW_FRAMEBUFFER,src);
 }
}

export class SceneCapture{
 constructor(T){this.T=T;this.revision=0;this.captures=0;this.reuses=0;this.target=null;this.signature='';this.error='';this.cameraSignature='';this.movingCaptures=0;this.lastMoving=-Infinity;this.lastMotion=-Infinity;this.motionFrames=0}
 invalidate(){this.revision++}
 ensure(renderer){const T=this.T,size=renderer.getDrawingBufferSize(new T.Vector2()),scale=Math.min(.5,1024/Math.max(size.x,size.y)),w=Math.max(1,Math.round(size.x*scale)),h=Math.max(1,Math.round(size.y*scale));if(!this.target){this.target=new T.WebGLRenderTarget(w,h,{depthBuffer:true,stencilBuffer:false});this.target.depthTexture=new T.DepthTexture(w,h,T.UnsignedIntType);this.target.texture.generateMipmaps=false}else if(this.target.width!==w||this.target.height!==h)this.target.setSize(w,h);return this.target}
 // Only moving poses need a fresh depth once scenery has settled. Use the
 // same surfaces and lights, without reparenting the map's objects or
 // changing the scene's ordering. Matching sample locations let a min()
 // reconstruct the depth test before the soft intersection calculation.
 captureMoving(renderer,scene,camera,particles,root,now,base){
  const T=this.T,previous=renderer.getRenderTarget();
  if(!this.moving){
   this.moving=new T.WebGLRenderTarget(base.width,base.height,{depthBuffer:true,stencilBuffer:false});
   this.moving.depthTexture=new T.DepthTexture(base.width,base.height,T.UnsignedIntType);
   this.moving.texture.generateMipmaps=false;
   this.movingScene=new T.Scene();this.movingScene.matrixWorldAutoUpdate=false;
  }
  const target=this.moving,pass=this.movingScene;
  this.lastMoving=now;
  if(base.width!==target.width||base.height!==target.height)target.setSize(base.width,base.height);
  target.isScreenOutputRenderTarget=previous===null||previous?.isScreenOutputRenderTarget===true;
  try{
   root.updateWorldMatrix(true,true);
   pass.children.push(root);
   for(const light of scene.children)if(light.isLight)pass.children.push(light);
   const local=particles.effects?.lightRoot;
   if(local?.visible)pass.children.push(local);
   pass.fog=scene.fog;
   renderer.scraplabDepthTarget=target;
   renderer.setRenderTarget(target);renderer.clear();renderer.render(pass,camera);
   this.movingCaptures++;
   return target;
  }catch(error){this.error=error.message;this.signature='';return null}
  finally{pass.children.length=0;pass.fog=null;renderer.scraplabDepthTarget=null;renderer.setRenderTarget(previous)}
 }
 releaseMoving(){this.moving?.dispose();this.moving=null;this.movingScene=null}
 render(renderer,scene,camera,water,particles,now,models){
  if(this.moving&&now-this.lastMoving>3000)this.releaseMoving();
  if(!particles?.visible||!particles.draw?.count&&!particles.effects?.root.children.length){if(water)water.render(renderer,scene,camera,now);else renderer.render(scene,camera);return}
  water?.animate(now);
  // Match the original water depth grid at a shoreline even when only its
  // broad-phase sphere is visible. Exclude all potential readers while the
  // attachment is bound and restore its linear output mode before reuse.
  const surfaces=water?.visibleSurfaces(camera,true)||[];
  const shore=water&&water.refractionBlend>.002&&!water.refractionDisabled&&surfaces.length>0;
  const refract=shore&&water.footprint?.any!==false;
  const buffers=particles.draw?.count&&!scene.overrideMaterial&&!renderer.scraplabDepthTarget&&resolvedBuffers(renderer);
  if(buffers&&!refract)return this.drawWithDepth(renderer,scene,camera,water,now,particles,buffers);
  const target=shore?water.ensureTarget(renderer):this.ensure(renderer);
  const cameraSignature=[target.width,target.height,camera.near,camera.far,...camera.matrixWorld.elements,...camera.projectionMatrix.elements].join(',');
  if(cameraSignature!==this.cameraSignature){this.cameraSignature=cameraSignature;this.lastMotion=now}
  // During navigation, hardware depth already provides correct occlusion.
  // Do not redraw the whole world just for a sub-pixel soft intersection.
  // Never sample stale depth. Water's existing capture is still shared when on.
  if(!refract&&(!particles.draw?.count||now-this.lastMotion<180||particles.effects?.animatedSolids)){particles.setDepth(null,renderer,camera);this.draw(renderer,scene,camera,water,now);this.motionFrames++;return}
  const posed=!refract&&models?.idles?.playing&&models.root.visible;
  const split=posed&&renderer.scraplabDepthTarget===null&&!scene.overrideMaterial;
  const signature=this.revision+','+cameraSignature+','+(split?models.root.id:'');
  // Refracted color contains existing animated scene materials, so retain its
  // original per-frame cadence. Depth-only consumers can reuse a settled input.
  if(signature!==this.signature||target!==this.lastTarget||refract||this.lastRefracted||(posed&&!split)){
   const depthOnly=!refract&&renderer.scraplabDepthTarget===null&&!scene.overrideMaterial;
   const previous=renderer.getRenderTarget(),output=target.isScreenOutputRenderTarget,visible=particles.root.visible,states=surfaces.map(mesh=>mesh.visible),transparent=[];
   try{
    if(split)models.root.visible=false;
    particles.root.visible=false;for(const mesh of surfaces)mesh.visible=false;
    // This private color attachment is never sampled. Give it the main
    // pass's output contract so switching to depth doesn't invalidate
    // every visible material program (or compile a second color variant).
    if(!refract)target.isScreenOutputRenderTarget=!!(depthOnly&&
     (previous===null||previous?.isScreenOutputRenderTarget===true));
    if(depthOnly)renderer.scraplabDepthTarget=target;
    else scene.traverseVisible(object=>{for(const m of Array.isArray(object.material)?object.material:[object.material])if(m?.transparent&&m.depthWrite&&!(m.alphaTest>0)&&!m.userData?.scraplabLiquidSurface){transparent.push([m,m.depthWrite]);m.depthWrite=false}});
    if(refract&&water.capture&&(buffers||!particles.draw?.count))water.capture(renderer,scene,camera,target);
    else{renderer.setRenderTarget(target);renderer.clear();renderer.render(scene,camera)}
    this.signature=signature;this.lastTarget=target;this.lastRefracted=!!refract;this.captures++;this.error='';
   }catch(error){this.error=error.message;this.signature=''}finally{if(shore&&!refract)target.isScreenOutputRenderTarget=output;if(split)models.root.visible=true;if(depthOnly)renderer.scraplabDepthTarget=null;renderer.setRenderTarget(previous);particles.root.visible=visible;surfaces.forEach((mesh,i)=>mesh.visible=states[i]);for(const [m,state] of transparent)m.depthWrite=state}
  }else this.reuses++;
  const moving=split&&!this.error?this.captureMoving(renderer,scene,camera,particles,models.root,now,target):null;
  particles.setDepth(this.error?null:target,renderer,camera,moving);
  if(refract&&!this.error){const size=renderer.getDrawingBufferSize(new this.T.Vector2());for(const m of water.materials.values()){const u=m.uniforms;u.uSceneColor.value=target.texture;u.uSceneDepth.value=target.depthTexture;u.uResolution.value.copy(size);u.uCameraRange.value=Math.max(.001,camera.far-camera.near);u.uCameraNear.value=camera.near;u.uCameraFar.value=camera.far;u.uPerspective.value=camera.isPerspectiveCamera?1:0}water.captureCount++}
  if(buffers)return this.drawWithDepth(renderer,scene,camera,null,now,particles,buffers);
  this.draw(renderer,scene,camera,refract?null:water,now);
 }
 drawWithDepth(renderer,scene,camera,water,now,particles,buffers){
   const mesh=particles.draw.mesh,before=mesh.onBeforeRender,capture=this;
   let copied=false;
   particles.setDepth(null,renderer,camera);
   mesh.onBeforeRender=function(r,world,eye,...args){
    before?.call(this,r,world,eye,...args);
    if(copied||r!==renderer||world!==scene||eye!==camera||r.getRenderTarget()!==buffers.target)return;
    resolveDepth(r,buffers);
    particles.setDepth(buffers.target,r,eye);
    copied=true;capture.resolves=(capture.resolves||0)+1;
   };
   try{this.draw(renderer,scene,camera,water,now)}
   finally{mesh.onBeforeRender=before}
 }
 draw(renderer,scene,camera,water,now){
  if(water?.renderBeforeWater&&water.refractionBlend>.002)water.renderBeforeWater(renderer,scene,camera,now);
  else renderer.render(scene,camera);
 }
 diagnostics(){return{resolves:this.resolves||0,captures:this.captures,moving:this.movingCaptures,reuses:this.reuses,motionFrames:this.motionFrames,error:this.error,width:this.target?.width||0,height:this.target?.height||0}}
 dispose(){this.releaseMoving();this.target?.dispose();this.target=null;this.lastTarget=null;this.signature=''}
}
