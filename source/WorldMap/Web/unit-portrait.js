// A still of the installed default pose, borrowed from the owner's existing
// reservation. The normal frame immediately replaces this small viewport.
// No live model is transformed or reparented for inspection.
export function savedBearing(yaw){
 if(!Number.isFinite(yaw))return 'FACING UNKNOWN';
 const angle=(Math.round(-yaw*180/Math.PI)%360+360)%360;
 return 'SAVED '+['N','NE','E','SE','S','SW','W','NW'][Math.round(angle/45)%8]+' · '+angle+'°';
}

function frame(T,camera,bounds,turn){
 const angle=.46+turn*Math.PI*.25,center=bounds.getCenter(new T.Vector3());
 const forward=new T.Vector3(Math.sin(angle),.21,Math.cos(angle)).normalize();
 camera.position.copy(center).add(forward);camera.lookAt(center);camera.updateMatrixWorld();
 // Fit every corner including the separate carried prop or spine instances.
 const p=new T.Vector3(),t=Math.tan(camera.fov*Math.PI/360);
 let distance=.1;
 for(let i=0;i<8;i++){
  p.set(i&1?bounds.max.x:bounds.min.x,i&2?bounds.max.y:bounds.min.y,i&4?bounds.max.z:bounds.min.z);
  p.applyMatrix4(camera.matrixWorldInverse);
  distance=Math.max(distance,1+p.z+Math.max(Math.abs(p.x)/camera.aspect,Math.abs(p.y))*1.07/t);
 }
 camera.position.copy(center).addScaledVector(forward,distance);
 camera.near=Math.max(.001,distance*.005);camera.far=distance*6;
 camera.updateProjectionMatrix();camera.updateMatrixWorld();
}
export function drawPortrait(T,renderer,models,entry,canvas,turn){
 const scene=new T.Scene(),camera=new T.PerspectiveCamera(29,4/3);
 frame(T,camera,entry.bounds,turn);
 const key=new T.DirectionalLight(0xffedbd,1.7);
 key.position.copy(camera.position).sub(entry.bounds.getCenter(new T.Vector3())).normalize();
 key.position.add(new T.Vector3(-.52,1,-.34));
 scene.background=new T.Color(0x141e21);
 scene.add(new T.HemisphereLight(0xc9f4ff,0x101918,1.45),key);
 const layer=renderer.domElement,ratio=renderer.getPixelRatio();
 const unit=Math.floor(Math.min(112,layer.width/4,layer.height/3));
 if(unit<8)return false;
 const width=unit*4,height=unit*3;
 const planes=renderer.worldPlanes,viewport=renderer.getViewport(new T.Vector4()),
       scissor=renderer.getScissor(new T.Vector4()),test=renderer.getScissorTest(),
       target=renderer.getRenderTarget(),instances=[];
 try{
  for(const part of entry.parts){
   const geometry=models.portraitPart(entry,part),transforms=part.locals||[part.local];
   const mesh=new T.InstancedMesh(geometry,part.material,transforms.length);
   instances.push(mesh);
   for(let i=0;i<transforms.length;i++){
    if(geometry.attributes.unitReveal.getX(i)<1)return false;
    mesh.setMatrixAt(i,transforms[i]);
   }
   mesh.frustumCulled=false;scene.add(mesh);
  }
  renderer.worldPlanes=null;renderer.setRenderTarget(null);
  renderer.setViewport(0,0,width/ratio,height/ratio);
  renderer.setScissor(0,0,width/ratio,height/ratio);renderer.setScissorTest(true);
  renderer.render(scene,camera);
  if(canvas.width!==width)canvas.width=width;
  if(canvas.height!==height)canvas.height=height;
  canvas.getContext('2d').drawImage(layer,0,layer.height-height,width,height,0,0,width,height);
  return true;
 }finally{
  renderer.worldPlanes=planes;
  renderer.setViewport(viewport);renderer.setScissor(scissor);renderer.setScissorTest(test);
  renderer.setRenderTarget(target);
  for(const mesh of instances)mesh.dispose();
 }
}

export class UnitPortrait{
 constructor(T,renderer,get,refresh){
  this.T=T;this.renderer=renderer;this.refresh=refresh;
  this.root=get('unitPortrait');this.canvas=get('unitStill');this.icon=get('unitEmblem');
  this.label=get('unitPose');this.bearing=get('unitBearing');
  this.buttons=[get('unitLeft'),get('unitRight')];
  this.buttons.forEach((button,i)=>button.addEventListener('click',()=>{
   this.turn=(this.turn+(i?1:7))%8;this.request();
  }));
 }
 select(e){
  this.root.hidden=true;this.entity=this.wanted=null;
  this.canvas.hidden=true;this.icon.hidden=true;this.icon.removeAttribute('src');
  if(e?.layer!=='robots'||!e.unit)return;
  this.root.hidden=false;this.root.classList.remove('bearing-only');this.turn=0;this.entity=e;
  this.bearing.textContent=savedBearing(e.unit.savedYaw);
  this.canvas.setAttribute('aria-label',e.name+' · installed default appearance');
  if(/^data:image\/(?:png|webp|jpeg);base64,/i.test(e.iconRef)||
     /^unit-icon\/[A-Za-z0-9_-]{1,64}\.png$/.test(e.iconRef)){
   this.icon.src=e.iconRef;this.icon.hidden=false;
  }
  this.request();
 }
 request(){
  if(!this.entity)return;
  this.label.textContent='LOADING MODEL';this.wanted=this.entity;
  for(const b of this.buttons)b.hidden=this.canvas.hidden;
  this.until=performance.now()+16000;this.refresh();
 }
 tick(models,now){
  if(!this.wanted||!models)return;
  const entry=models.portrait(this.wanted);
  if(entry===null&&now<this.until)return;
  let ok=false;
  try{
   if(entry){
    ok=drawPortrait(this.T,this.renderer,models,entry,this.canvas,this.turn);
    if(!ok&&now<this.until)return;
   }
  }catch(error){this.error=error.message}
  this.wanted=null;
  this.canvas.hidden=!ok;this.icon.hidden=ok||!this.icon.hasAttribute('src');
  for(const b of this.buttons)b.hidden=!ok;
  this.root.classList.toggle('bearing-only',!ok&&this.icon.hidden);
  this.label.textContent=ok?'DEFAULT MODEL':this.icon.hidden?'MODEL UNAVAILABLE':'UNIT ICON';
  this.refresh();
 }
}
