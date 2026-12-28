// Selective native particle glow. The world is drawn once; its current resolved
// depth occludes the lower-resolution emission pass even while navigating.
export const PARTICLE_BLOOM_LIMITS=Object.freeze({
 HIGH:{edge:768,levels:4,bytes:128*1048576},
 BALANCED:{edge:512,levels:3,bytes:96*1048576},
 LOW:{edge:256,levels:2,bytes:64*1048576}
});
const VERTEX=`varying vec2 vUv;void main(){vUv=position.xy*.5+.5;gl_Position=vec4(position.xy,0.,1.);}`;
const DOWN=`uniform sampler2D uInput;uniform vec2 uTexel;varying vec2 vUv;
void main(){vec2 d=uTexel*.5;vec3 c=texture2D(uInput,vUv).rgb*4.;
 c+=texture2D(uInput,vUv+vec2(-d.x,-d.y)).rgb;
 c+=texture2D(uInput,vUv+vec2(d.x,-d.y)).rgb;
 c+=texture2D(uInput,vUv+vec2(-d.x,d.y)).rgb;
 c+=texture2D(uInput,vUv+d).rgb;gl_FragColor=vec4(c/8.,1.);}`;
const UP=`uniform sampler2D uInput;uniform vec2 uTexel;varying vec2 vUv;
void main(){vec2 d=uTexel;vec3 c=texture2D(uInput,vUv+vec2(-d.x,-d.y)).rgb*2.;
 c+=texture2D(uInput,vUv+vec2(d.x,-d.y)).rgb*2.;
 c+=texture2D(uInput,vUv+vec2(-d.x,d.y)).rgb*2.;
 c+=texture2D(uInput,vUv+d).rgb*2.;
 c+=texture2D(uInput,vUv+vec2(-2.*d.x,0.)).rgb;
 c+=texture2D(uInput,vUv+vec2(2.*d.x,0.)).rgb;
 c+=texture2D(uInput,vUv+vec2(0.,-2.*d.y)).rgb;
 c+=texture2D(uInput,vUv+vec2(0.,2.*d.y)).rgb;gl_FragColor=vec4(c/12.,1.);}`;
const COMPOSITE=`uniform sampler2D uBase,uGlow;uniform float uStrength;varying vec2 vUv;
vec3 decodeScreen(vec3 c){return mix(pow((c+.055)/1.055,vec3(2.4)),c/12.92,lessThanEqual(c,vec3(.04045)));}
void main(){vec4 base=texture2D(uBase,vUv);vec3 glow=texture2D(uGlow,vUv).rgb;
 gl_FragColor=vec4(decodeScreen(base.rgb)+glow*uStrength,base.a);
 #include <colorspace_fragment>
}`;
function visible(object){for(let p=object;p;p=p.parent)if(!p.visible)return false;return true}
function overlayRoots(overlays){const roots=[...new Set(overlays.filter(o=>o&&visible(o)))];return roots.filter(o=>!roots.some(other=>{for(let p=o.parent;p;p=p.parent)if(p===other)return true;return false}))}

export function bloomLayout(width,height,samples,quality='BALANCED'){
 const limits=PARTICLE_BLOOM_LIMITS[quality]||PARTICLE_BLOOM_LIMITS.BALANCED;
 width=Math.max(1,Math.floor(width));height=Math.max(1,Math.floor(height));samples=Math.max(0,Math.floor(samples));
 const scale=Math.min(.5,limits.edge/Math.max(width,height)),sizes=[];
 let w=Math.max(1,Math.round(width*scale)),h=Math.max(1,Math.round(height*scale));
 for(let i=0;i<limits.levels;i++){sizes.push([w,h]);if(w===1&&h===1)break;w=Math.max(1,Math.ceil(w/2));h=Math.max(1,Math.ceil(h/2))}
 // RGBA8 + depth24/32 resolved, plus matching multisample color/depth.
 // Every glow image is RGBA16F. Upsamples use independent targets, avoiding
 // texture feedback; old sizes are released before a replacement is allocated.
 const mainBytes=width*height*8*(1+samples),glowBytes=sizes.reduce((n,[x,y],i)=>n+x*y*8*(i<sizes.length-1?2:1),0);
 return{width,height,samples,sizes,mainBytes,glowBytes,bytes:mainBytes+glowBytes,limit:limits.bytes,eligible:mainBytes+glowBytes<=limits.bytes};
}

// Optional environmental pass shares the full-size scene and resolved depth.
 // No resolution or sample-count reductions. If 16F would exceed the limit
 // retain the original 8-bit capture and apply only the bounded display pass.
export function filmLayout(width,height,samples,quality,allowFloat=true){
 const plan=bloomLayout(width,height,samples,quality),extra=plan.width*plan.height*4*(1+plan.samples);
 if(allowFloat&&plan.bytes+extra<=plan.limit){
  plan.hdr=true;plan.mainBytes+=extra;plan.bytes+=extra;
 }
 return plan;
}
function bloomMaterial(T,fragmentShader){return new T.ShaderMaterial({vertexShader:VERTEX,fragmentShader,depthTest:false,depthWrite:false,toneMapped:false,blending:T.NoBlending,uniforms:{uInput:{value:null},uTexel:{value:new T.Vector2()}}});}
export function bloomShaderInputs(T){return [DOWN,UP,COMPOSITE].map(shader=>bloomMaterial(T,shader))}

export class ParticleBloom{
 constructor(T){
  this.T=T;this.size=new T.Vector2();this.mainTarget=null;this.levels=[];this.ups=[];this.active=false;this.idleSince=null;this.disposed=false;this.layout=null;
  this.stats={frames:0,directFrames:0,passes:0,bytes:0,peakBytes:0,reallocations:0,fallbacks:0,error:'',reason:'NO GLOW'};
  this.scene=new T.Scene();this.overlayScene=new T.Scene();this.camera=new T.Camera();
  this.geometry=new T.BufferGeometry();this.geometry.setAttribute('position',new T.Float32BufferAttribute([-1,-1,0,3,-1,0,-1,3,0],3));
  [this.downMaterial,this.upMaterial,this.compositeMaterial]=bloomShaderInputs(T);
  this.compositeMaterial.uniforms={uBase:{value:null},uGlow:{value:null},uStrength:{value:.2}};
  this.quad=new T.Mesh(this.geometry,this.downMaterial);this.quad.frustumCulled=false;this.scene.add(this.quad);
 }
 releaseTargets(){this.mainTarget?.dispose();for(const t of [...this.levels,...this.ups])t.dispose();this.mainTarget=null;this.levels=[];this.ups=[];this.layout=null;this.stats.bytes=0}
 ensure(renderer,quality,film=false){
  const T=this.T,size=renderer.getDrawingBufferSize(this.size),gl=renderer.getContext();
  // SAMPLES queries synchronously drain the browser's GL command queue. The
  // default framebuffer layout is stable until resize or context recreation.
  // Three also replaces its capabilities object when it restores a context.
  if(this.mainTarget&&this.contextRenderer===renderer&&this.contextCapabilities===renderer.capabilities&&
    this.lastFilm===film&&this.lastQuality===quality&&this.layout.width===size.x&&this.layout.height===size.y)return true;
  if(!gl.getExtension('EXT_color_buffer_float')){this.stats.reason='FLOAT TARGET UNSUPPORTED';return false}
  // Query the default framebuffer before changing targets; preserve its actual
  // antialiasing rather than silently lowering the world's resolution or AA.
  const samples=Math.min(renderer.capabilities.maxSamples||0,Math.max(0,gl.getParameter(gl.SAMPLES)||0));
  let linear=film;
  if(linear&&samples>0){
   const supported=gl.getInternalformatParameter?.(gl.RENDERBUFFER,gl.RGBA16F,gl.SAMPLES);
   linear=!!supported?.includes(samples);
  }
  const plan=film?filmLayout(size.x,size.y,samples,quality,linear):bloomLayout(size.x,size.y,samples,quality);
  this.lastFilm=film;
  if(!plan.eligible){this.stats.reason='TARGET MEMORY LIMIT';this.releaseTargets();return false}
  const signature=JSON.stringify([plan.width,plan.height,plan.samples,plan.sizes,!!plan.hdr]);
  if(this.mainTarget&&signature===this.signature&&this.contextRenderer===renderer&&this.contextCapabilities===renderer.capabilities){
   this.lastQuality=quality;return true;
  }
  this.contextRenderer=renderer;this.contextCapabilities=renderer.capabilities;this.lastQuality=quality;
  this.releaseTargets();this.signature='';
  try{
   this.mainTarget=new T.WebGLRenderTarget(plan.width,plan.height,{depthBuffer:true,stencilBuffer:false,type:plan.hdr?T.HalfFloatType:T.UnsignedByteType,format:T.RGBAFormat,minFilter:T.NearestFilter,magFilter:T.NearestFilter,samples:plan.samples,resolveDepthBuffer:true});
   // Keep the original map's encoded transparency. Only the opt-in scene
   // lighting pass consumes a linear target and performs exposure itself.
   this.mainTarget.isScreenOutputRenderTarget=!plan.hdr;
   this.mainTarget.scraplabParticleTarget=true;
   this.mainTarget.texture.colorSpace=T.NoColorSpace;this.mainTarget.texture.internalFormat=plan.hdr?'RGBA16F':'RGBA8';this.mainTarget.texture.generateMipmaps=false;this.mainTarget.texture.name='Particle bloom screen color';
   this.mainTarget.depthTexture=new T.DepthTexture(plan.width,plan.height,T.UnsignedIntType);
   this.mainTarget.depthTexture.format=T.DepthFormat;this.mainTarget.depthTexture.name='Particle bloom current scene depth';
   const target=([w,h])=>{const t=new T.WebGLRenderTarget(w,h,{depthBuffer:false,stencilBuffer:false,type:T.HalfFloatType,format:T.RGBAFormat,minFilter:T.LinearFilter,magFilter:T.LinearFilter});t.texture.colorSpace=T.NoColorSpace;t.texture.generateMipmaps=false;return t};
   for(const size of plan.sizes)this.levels.push(target(size));
   for(const size of plan.sizes.slice(0,-1))this.ups.push(target(size));
   this.layout=plan;this.signature=signature;this.stats.bytes=plan.bytes;this.stats.peakBytes=Math.max(this.stats.peakBytes,plan.bytes);this.stats.reallocations++;return true;
  }catch(error){this.releaseTargets();throw error}
 }
 pass(renderer,target,input,material){renderer.setRenderTarget(target);material.uniforms.uInput.value=input.texture;material.uniforms.uTexel.value.set(1/input.width,1/input.height);this.quad.material=material;renderer.render(this.scene,this.camera);this.stats.passes++}
 render(renderer,scene,camera,particles,drawScene,{quality='BALANCED',overlays=[],now=performance.now(),film=null}={}){
  const glow=!!particles?.hasGlow?.();
  if(this.disposed||this.active||(!glow&&!film)||renderer.getRenderTarget()!==null){
   this.idleSince??=now;if(now-this.idleSince>3000)this.releaseTargets();this.stats.directFrames++;this.stats.passes=0;this.stats.reason='NO GLOW';drawScene();return false;
  }
  if(now<(this.retryAt||0)){this.stats.directFrames++;this.stats.passes=0;drawScene();return false}
  let ready=false;try{ready=this.ensure(renderer,quality,!!film)}catch(error){this.stats.error=error.message;this.retryAt=now+5000}
  if(!ready){this.stats.fallbacks++;this.stats.directFrames++;this.stats.passes=0;drawScene();return false}
  this.idleSince=null;
  const T=this.T,roots=overlayRoots(overlays),states=roots.map(o=>o.visible),previous={target:renderer.getRenderTarget(),viewport:renderer.getViewport(new T.Vector4()),scissor:renderer.getScissor(new T.Vector4()),scissorTest:renderer.getScissorTest(),color:renderer.getClearColor(new T.Color()).clone(),alpha:renderer.getClearAlpha(),autoClear:renderer.autoClear,autoClearColor:renderer.autoClearColor,autoClearDepth:renderer.autoClearDepth,autoClearStencil:renderer.autoClearStencil};
  let failure=null;this.active=true;this.stats.passes=0;previous.infoAutoReset=renderer.info.autoReset;
  try{
   // Keep the map's frame statistics meaningful across all postprocessing draws.
   renderer.info.autoReset=false;renderer.info.reset();
   renderer.setScissorTest(false);renderer.autoClear=true;renderer.autoClearColor=renderer.autoClearDepth=renderer.autoClearStencil=true;
   for(const root of roots)root.visible=false;
   renderer.setRenderTarget(this.mainTarget);drawScene();this.stats.passes++;
   let result=null;
   if(glow){
   // Leaving a multisampled target resolves both its color and depth for the
   // emission pass. Source clearing never touches the already rendered world.
   renderer.setRenderTarget(this.levels[0]);renderer.setClearColor(0,0);renderer.clear(true,false,false);
   renderer.autoClear=false;particles.renderGlow(renderer,camera,this.mainTarget,this.levels[0].width,this.levels[0].height);this.stats.passes++;
   renderer.autoClear=true;
   for(let i=1;i<this.levels.length;i++)this.pass(renderer,this.levels[i],this.levels[i-1],this.downMaterial);
   result=this.levels.at(-1);
   // Propagate normalized kernels, rather than adding each level again. The
   // native .2 composite strength therefore stays stable across quality levels.
   for(let i=this.ups.length-1;i>=0;i--){this.pass(renderer,this.ups[i],result,this.upMaterial);result=this.ups[i]}
   }
   renderer.setRenderTarget(previous.target);renderer.setViewport(previous.viewport);renderer.setScissor(previous.scissor);renderer.setScissorTest(previous.scissorTest);
   if(film)this.quad.material=film.apply(this.mainTarget,result,camera,particles,now);
   else{
    this.compositeMaterial.uniforms.uBase.value=this.mainTarget.texture;
    this.compositeMaterial.uniforms.uGlow.value=result.texture;this.quad.material=this.compositeMaterial;
   }
   renderer.render(this.scene,this.camera);this.stats.passes++;
   roots.forEach((o,i)=>o.visible=states[i]);
   if(roots.length){
    // Borrow child references only. Parenting and world transforms remain owned
    // by their original systems, so picking/refresh/disposal identities survive.
    this.overlayScene.children=roots;renderer.autoClear=false;renderer.render(this.overlayScene,camera);this.stats.passes++;
   }
   this.stats.frames++;this.stats.reason=film?this.layout.hdr?'HDR':'ENCODED':'ACTIVE';this.stats.error='';
  }catch(error){failure=error;this.stats.error=error.message;this.stats.fallbacks++;this.retryAt=now+5000}
  finally{
   this.overlayScene.children=[];roots.forEach((o,i)=>o.visible=states[i]);
   renderer.setRenderTarget(previous.target);renderer.setViewport(previous.viewport);renderer.setScissor(previous.scissor);renderer.setScissorTest(previous.scissorTest);renderer.setClearColor(previous.color,previous.alpha);
   renderer.autoClear=previous.autoClear;renderer.autoClearColor=previous.autoClearColor;renderer.autoClearDepth=previous.autoClearDepth;renderer.autoClearStencil=previous.autoClearStencil;renderer.info.autoReset=previous.infoAutoReset;this.active=false;
  }
  if(failure){this.releaseTargets();this.stats.directFrames++;drawScene();return false}return true;
 }
 diagnostics(){return{...this.stats,hdr:!!this.layout?.hdr,width:this.mainTarget?.width||0,height:this.mainTarget?.height||0,samples:this.mainTarget?.samples||0,sourceWidth:this.levels[0]?.width||0,sourceHeight:this.levels[0]?.height||0,levels:this.levels.length}}
 dispose(){if(this.disposed)return;this.disposed=true;this.contextRenderer=null;this.contextCapabilities=null;this.releaseTargets();this.geometry.dispose();this.downMaterial.dispose();this.upMaterial.dispose();this.compositeMaterial.dispose();this.scene.clear();this.overlayScene.children=[]}
}
