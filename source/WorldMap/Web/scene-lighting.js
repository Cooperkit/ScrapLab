import {SceneFilm} from './scene-film.js';
import {atmosphere,OutdoorSky,RoomLighting,sampleTimeline,timeLabel} from './atmosphere.js';

const modes=['map','saved','preview','interior'];
const labelOf={map:'Map lighting',saved:'Saved time',preview:'Time preview',interior:'Interior lighting'};
export class SceneLighting {
 constructor(T,scene,sun,ambient,$,changed,focus){
  this.T=T;this.focus=focus;
  this.scene=scene;this.sun=sun;this.ambient=ambient;this.$=$;this.changed=changed;
  this.sky=new OutdoorSky(T,scene);
  this.studio={sun:sun.color.clone(),direct:sun.intensity,ambient:ambient.intensity,
   sky:ambient.color.clone(),ground:ambient.groundColor.clone(),position:sun.position.clone(),
   fog:scene.fog.clone(),background:scene.background.clone()};
  this.outdoorMode='map';this.interiorMode='map';this.time=.5;this.dirty=true;
  this.button=$('viewLighting');this.menu=$('sceneLighting');this.range=$('sceneTime');
  this.buttons=[...this.menu.querySelectorAll('[data-lighting]')];
  this.button.addEventListener('click',()=>this.toggle());
  $('sceneClose').addEventListener('click',()=>this.close(true));
  for(const b of this.buttons)b.addEventListener('click',()=>this.select(b.dataset.lighting));
  const exposure=$('sceneExposure');
  exposure.addEventListener('input',()=>{
   if(!this.pipeline)return;
   this.pipeline.exposure=exposure.valueAsNumber/10;
   $('sceneEv').textContent=this.pipeline.exposure.toFixed(1)+' EV';
  });
  this.range.addEventListener('input',()=>{this.time=this.range.valueAsNumber/1440;this.select('preview')});
  const outside=e=>{
   if(!this.menu.hidden&&!this.menu.contains(e.target)&&!this.button.contains(e.target))this.close();
  };
  document.addEventListener('pointerdown',outside);
  document.addEventListener('focusin',outside);
  addEventListener('resize',()=>{if(!this.menu.hidden)this.position()});
  this.menu.addEventListener('keydown',e=>{
   if(e.altKey&&e.key==='ArrowLeft')return;
   e.stopPropagation();
   if(e.key==='Escape'){e.preventDefault();this.close(true);return}
   if(e.target===this.range)return;
   const active=this.buttons.filter(b=>!b.hidden&&!b.disabled),i=active.indexOf(e.target);
   if(i>=0&&['ArrowLeft','ArrowRight','ArrowUp','ArrowDown'].includes(e.key)){
    e.preventDefault();active[(i+active.length+(['ArrowUp','ArrowLeft'].includes(e.key)?-1:1))%active.length].focus();
   }
  });
 }
 position(){
  const m=this.menu,r=this.button.getBoundingClientRect(),top=r.bottom+8;
  m.style.maxHeight=Math.max(120,window.innerHeight-top-10)+'px';
  m.style.top=top+'px';m.style.left=Math.max(12,Math.min(r.right-m.offsetWidth,window.innerWidth-12-m.offsetWidth))+'px';
 }
 close(focus=false){
  this.menu.hidden=true;this.button.setAttribute('aria-expanded','false');
  if(focus)this.button.focus();
 }
 toggle(){
  if(this.button.hidden)return;
  if(!this.menu.hidden){this.close(true);return}
  this.menu.hidden=false;this.button.setAttribute('aria-expanded','true');
  this.refresh();this.position();this.buttons.find(b=>b.dataset.lighting===this.mode)?.focus();
 }
 get mode(){return this.indoor?this.interiorMode:this.outdoorMode}
 get saved(){return this.data?.Time}
 install(data,root){
  this.data=data;this.root=root;
  if(!Number.isFinite(this.saved)&&this.outdoorMode==='saved')this.outdoorMode='map';
  this.dirty=true;this.changed();
 }
 select(mode){
  if(!modes.includes(mode)||mode==='saved'&&!Number.isFinite(this.saved))return;
  if(this.indoor)this.interiorMode=mode;
  else this.outdoorMode=mode;
  this.dirty=true;this.changed();
 }
 refresh(){
  const mode=this.mode,$=this.$,day=mode==='saved'?this.saved:this.time;
  const saved=Number.isFinite(this.saved),profile=this.indoor;
  const label=labelOf[mode]+(mode==='saved'||mode==='preview'?' · '+timeLabel(day):'');
  this.button.setAttribute('aria-label','3D lighting. '+label);
  this.button.setAttribute('aria-pressed',String(mode!=='map'));
  this.button.title=label+' (L)';
  $('sceneTitle').textContent=profile?'INTERIOR LIGHTING':'SKY & LIGHTING';
  for(const b of this.buttons){
   const key=b.dataset.lighting;
   b.hidden=key!=='map'&&(profile?key!=='interior':key==='interior');
   b.disabled=key==='saved'&&!saved;
   b.setAttribute('aria-current',String(mode===key));b.setAttribute('aria-pressed',String(mode===key));
  }
  $('sceneSaved').textContent=saved?'SAVED '+timeLabel(this.saved):'NO CLOCK';
  $('sceneHours').hidden=profile;
  $('sceneContrast').hidden=mode==='map';$('sceneRendering').hidden=mode==='map';
  if(!profile){
   $('sceneClock').textContent=timeLabel(day);
   this.range.value=String(Math.min(1439,Math.floor(day*1440+1e-8)));
   this.range.setAttribute('aria-valuetext',timeLabel(day));
  }
  const w=this.data?.Weather,sky=w?(w.Rain>.6?'Heavy rain':w.Rain>.1?'Rain':w.Cloud>.28?'Cloudy':w.Cloud>.08?'Light clouds':'Clear'):'Weather unavailable';
  $('sceneSource').textContent=profile?
   mode==='map'?'Even lighting for inspection.':(this.rooms?.name||'World default')+' · Lighting and fog at the focus point are approximate.':
   mode==='map'?'Even lighting for inspection. Move the clock to preview the sky.':
   mode==='saved'?sky+' at save time. Sky and lighting are approximate.':
   'Manual preview with light clouds. The saved clock stays unchanged.';
 }
 // Reapply only on a view or setting change. Retain the exact original
 // materials, light count and shader keys when entering or leaving 3D.
 sync(terrain,water,camera,reduced=false){
  const indoor=!!terrain?.indoor,profile=terrain?.extent?.Environment;
  const available=!!camera?.isPerspectiveCamera&&!!terrain&&(indoor?!!profile:!!this.data?.Timeline&&terrain.mode==='GAME MAP');
  const paint=terrain?.voxels?.paint;
  if(this.terrain!==terrain)this.rooms=profile&&terrain?.extent?.Rooms?.length?new RoomLighting(profile,terrain.extent.Rooms):null;
  const local=available&&indoor&&this.interiorMode==='interior'&&this.rooms?this.rooms.sample(this.focus):profile;
  const same=!this.dirty&&this.terrain===terrain&&this.water===water&&this.paint===paint&&this.available===available&&this.reduced===reduced;
  if(same&&this.local===local)return false;
  this.local=local;
  if(terrain!==this.terrain||!available)this.close();
  this.dirty=false;this.reduced=reduced;this.terrain=terrain;this.indoor=indoor;this.water=water;this.paint=paint;
  this.available=available;this.button.hidden=!available;
  const m=available?this.mode:'map',time=m==='saved'?this.saved:m==='preview'?this.time:.5;
  const active=this.state=m==='map'?null:atmosphere(indoor?local:sampleTimeline(this.data.Timeline,time),
   time,m==='saved'?this.data.Weather:null,indoor);
  const {scene,sun,ambient,studio:d}=this;
  if(active){
   sun.color.fromArray(active.sun);sun.intensity=active.direct;
   sun.position.fromArray(active.direction).normalize().multiplyScalar(4500);
   ambient.color.fromArray(active.tint);ambient.intensity=active.ambient;
   ambient.groundColor.copy(d.ground).multiplyScalar(indoor?.8:.4+.6*active.day);
   scene.background.fromArray(active.horizon).multiplyScalar(indoor?.23:1);
   scene.fog.color.copy(scene.background);
  }else{
   sun.color.copy(d.sun);sun.intensity=d.direct;sun.position.copy(d.position);
   ambient.color.copy(d.sky);ambient.groundColor.copy(d.ground);ambient.intensity=d.ambient;
   scene.background.copy(d.background);scene.fog.color.copy(d.fog.color);
  }
  if(active){
   this.pipeline??=new SceneFilm(this.T);
   if(!same)this.pipeline.load(this.root);
   this.pipeline.configure(active,this.data,camera,water,this.focus,reduced,same);
   this.film=this.pipeline;
  }else{this.film?.pause();this.film=null}
  this.sky.update(active,camera);
  terrain?.setEnvironment?.(active);
  if(paint?.skyLight){if(active)paint.skyLight.set(active.uniforms);else paint.skyLight.fill(0)}
  water?.setEnvironment?.(active);
  if(available&&(!same||!this.menu.hidden&&this.roomName!==this.rooms?.name))this.refresh();
  this.roomName=this.rooms?.name;
  return true;
 }
 prepareSun(renderer,bloom,quality,camera,assets,now){
  const f=this.film;
  if(!f)return;
  const t=this.terrain,slab=f.uniforms.sectionZ.value;
  if(t?.indoor&&t.section!=='Full')slab.set(Math.max(t.low,-100000),t.high);
  else slab.set(0,0);
  const plan=bloom.lastFilm&&bloom.lastQuality===quality?bloom.layout:null;
  f.shadows.update(renderer,plan,quality,f.state,camera,this.focus,assets,this.terrain,now,this.reduced);
 }
 report(bloom){
  if(!this.film||this.menu.hidden)return;
  const reason=bloom.stats.reason;
  const text=(reason==='HDR'?'HDR LIGHTING':reason==='ENCODED'?'STANDARD RANGE':'DIRECT LIGHTING · '+reason)+
   (this.film.error?' · BASE COLOR':this.film.cubes.length&&reason==='HDR'&&!this.indoor?' · INSTALLED COLOR':'')+
   (this.film.shadows.valid?' · SUN SHADOWS':'');
  if(this.reportText!==text){this.reportText=text;this.$('sceneRendering').textContent=text}
 }
 dispose(){this.sky.dispose();this.pipeline?.dispose()}
}
