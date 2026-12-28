import {toMapPoint} from './indoor.js';

const $=id=>document.getElementById(id);
const groups=[
 ['overworld','SURFACE'],['underground','UNDERGROUND'],['arena','ARENAS'],
 ['warehouse','WAREHOUSES'],['dungeon','DUNGEONS'],['other','OTHER SAVED WORLDS']
];
const label=w=>w.Kind==='warehouse'&&w.Floor>0&&w.Building>0?'Warehouse '+w.Building+'  ·  Floor '+w.Floor:w.Name;
const landingName=stop=>stop?.Kind==='chute'?'Trash chute':stop?.Kind==='lift'?'Lift':
 stop?.Kind==='emergency'?'Emergency exit':'Exit';
const tag=w=>w.Kind==='overworld'?'◆':w.Depth?'D'+w.Depth:w.Floor?'F'+w.Floor:w.Lab?'L'+w.Lab:'#'+w.Id;
const order=(a,b)=>(a.Depth-b.Depth)||(a.Building-b.Building)||(a.Floor-b.Floor)||(a.Lab-b.Lab)||(a.Id-b.Id);

// Surface endpoints are records in the Overworld. An interior cell
// number, another floor's portal, or an approximate midpoint is not an
// entrance. Keep distinct signed cells even when the destinations agree.
export function surfaceAccess(portals,worlds){
 const index=new Map();
 for(const p of portals){
  if(p.World!==1||!p.Exact||p.Destination===1||!worlds.has(p.Destination))continue;
  const at=toMapPoint(p.Position);
  if(!at)continue;
  const x=Math.floor(at.x/64),y=Math.floor(at.y/64);
  if(!Number.isSafeInteger(x)||!Number.isSafeInteger(y))continue;
  let seen=index.get(p.Destination);
  if(!seen)index.set(p.Destination,seen=new Map());
  seen.set(x+', '+y,{x,y});
 }
 for(const [id,seen] of index){
  const sorted=[...seen].sort((a,b)=>a[1].x-b[1].x||a[1].y-b[1].y);
  index.set(id,sorted.map(pair=>pair[0]));
 }
 return index;
}

// The same number can identify a building, floor, lab or depth. Bind it
// to the field that precedes it. Unqualified fragments remain text searches.
const fields={depth:'Depth',d:'Depth',lab:'Lab',l:'Lab',warehouse:'Building',wh:'Building',
 floor:'Floor',f:'Floor',world:'Id','#':'Id'};
export function worldOptions(list,query='',access=null){
 const required=[];
 let filter=query.toLowerCase().replaceAll('−','-').replace(/\(\s*([+-]?\d+\s*,\s*[+-]?\d+)\s*\)/g,'$1').trim();
 const coordinates=filter.match(/^(?:cell\s+|surface\s+)?([+-]?\d+)\s*,\s*([+-]?\d+)$/)||
  filter.match(/(?:^|\s)(?:cell|surface)\s+([+-]?\d+)\s*,\s*([+-]?\d+)(?=\s|$)/);
 let at;
 if(coordinates){
  at=Number(coordinates[1])+', '+Number(coordinates[2]);
  filter=filter.replace(coordinates[0],' ');
 }
 const words=filter.replace(/[·,]/g,' ')
  .replace(/(^|\s)(depth|d|lab|l|warehouse|wh|floor|f|world|#)\s*(\d+)\b/g,
   (_,space,key,n)=>{required.push([fields[key],Number(n)]);return ' '})
  .trim().split(/\s+/).filter(Boolean);
 const out=[];
 for(const [kind,heading] of groups){
  const items=list.filter(w=>{
   if(w.Kind!==kind||required.some(([key,n])=>!n||w[key]!==n))return false;
   if(at&&!access?.get(w.Id)?.includes(at))return false;
   if(!words.length)return true;
   const keys=[heading,tag(w),w.Name,w.Depth?'Depth '+w.Depth:'',w.Quest?'Quest':''].join(' ').toLowerCase();
   return words.every(word=>/^\d+$/.test(word)?keys.split(/\D+/).includes(word):keys.includes(word));
  }).sort(order);
  if(items.length)out.push({heading,items,cell:at});
 }
 return out;
}

export function connectedRoutes(endpoints,id,world){
 const p=endpoints.find(e=>e.Id===id&&e.World===world);
 if(!p)return [];
 // A shared elevator can lead to several levels. Do not merge unrelated
 // destinations when all we know is the centre of a 64 m cell.
 return endpoints.filter(e=>e===p||p.Exact&&e.Exact&&e.World===world&&
  Math.hypot(p.Position.X-e.Position.X,p.Position.Y-e.Position.Y,p.Position.Z-e.Position.Z)<.5)
  .sort((a,b)=>a===p?-1:b===p?1:a.Destination-b.Destination);
}

export class WorldSwitcher {
 constructor(actions){
  this.actions=actions;this.levels=new SectionMenu(this);this.list=[];this.portals=[];this.worlds=new Map();
  this.active=1;this.history=[];this.views=new Map();this.serial=0;
  this.menu=$('worldPicker');this.input=$('worldFilter');this.toggle=$('worldToggle');this.back=$('worldBack');
  this.toggle.addEventListener('click',()=>this.menu.hidden?this.open():this.close(true));
  this.back.addEventListener('click',()=>this.goBack());
  this.input.addEventListener('input',()=>this.draw());
  $('worldClose').addEventListener('click',()=>this.close(true));
  $('worldCancel').addEventListener('click',()=>this.cancel());
  document.addEventListener('pointerdown',e=>{
   if(!this.menu.hidden&&!this.menu.contains(e.target)&&!this.toggle.contains(e.target))this.close();
  });
  document.addEventListener('focusin',e=>{
   if(!this.menu.hidden&&!this.menu.contains(e.target)&&!this.toggle.contains(e.target))this.close();
  });
  window.addEventListener('resize',()=>{if(!this.menu.hidden)this.position()});
  this.menu.addEventListener('keydown',e=>this.key(e));
  $('sectionSlider').addEventListener('input',e=>actions.move(+e.target.value));
  $('sectionHeight').addEventListener('change',e=>actions.move(e.target.valueAsNumber));
  $('sectionHeight').addEventListener('keydown',e=>{if(e.key==='Enter'){e.preventDefault();e.target.blur();actions.focus()}});
  $('sectionLower').addEventListener('click',()=>this.step(-1));
  $('sectionRaise').addEventListener('click',()=>this.step(1));
  $('sectionReset').addEventListener('click',()=>actions.move(null));
 }
 attach(data){
  if(this.root&&this.root!==data.Root){
   this.serial++;this.history.length=0;this.views.clear();
   this.actions.cancel();this.status();
  }
  this.list=data.Worlds;this.worlds=new Map(this.list.map(w=>[w.Id,w]));
  this.portals=data.Portals;this.root=data.Root;
  this.access=surfaceAccess(this.portals,this.worlds);
  this.toggle.disabled=this.list.length<=1;
  this.sync();
 }
 sync(){
  const w=this.worlds.get(this.active);
  if(!w)return;
  const name=label(w).toUpperCase(),last=this.history.at(-1);
  $('worldName').textContent=w.Kind==='warehouse'&&w.Building&&w.Floor?'WAREHOUSE '+w.Building+' · F'+w.Floor:name;
  $('telemetryWorld').textContent=name;
  $('worldSystems').textContent=w.Id===1?'OVERWORLD SYSTEMS':w.Kind==='underground'?'UNDERGROUND SYSTEMS':'INTERIOR SYSTEMS';
  this.toggle.title=this.toggle.disabled?name+' · Only world in this save':name+' · Switch saved world (W)';
  this.toggle.setAttribute('aria-label',this.toggle.disabled?w.Name+' is the only world in this save':'Switch saved world. Currently '+w.Name);
  this.back.hidden=!last;
  if(last){
   this.back.title='Back to '+this.worlds.get(last.id).Name+' (Alt + Left)';
   this.back.setAttribute('aria-label',this.back.title);
  }
  if(!this.menu.hidden)this.draw();
 }
 section(terrain){
  this.levels.close();
  this.landings=terrain?.extent?.Landings??[];
  const active=!!terrain?.indoor&&terrain.section!=='Full';
  $('sectionBar').hidden=!active;
  if(!active)return;
  for(const id of ['sectionHeight','sectionSlider']){
   const el=$(id);
   el.min=terrain.minimum;el.max=terrain.maximum;el.value=terrain.height;
   el.title=terrain.section==='Survey'?'Solid rock at '+terrain.high+' m, chambers below':terrain.section==='Slice'?terrain.low+' to '+terrain.high+' m':'Visible below '+terrain.height+' m';
  }
 }
 step(delta){if(!$('sectionBar').hidden)this.actions.move(+$('sectionSlider').value+delta)}
 position(){
  const r=this.toggle.getBoundingClientRect(),y=r.bottom+12;
  this.menu.style.left=Math.max(12,Math.min(r.left,window.innerWidth-this.menu.offsetWidth-12))+'px';
  this.menu.style.top=y+'px';this.menu.style.maxHeight=Math.max(155,window.innerHeight-y-12)+'px';
 }
 retryList(){
  this.toggle.disabled=false;
  this.toggle.title='Retry loading saved worlds (W)';
  this.toggle.setAttribute('aria-label',this.toggle.title);
 }
 open(){
  if(this.toggle.disabled)return;
  if(!this.root){this.actions.retry?.();return}
  this.menu.hidden=false;this.toggle.setAttribute('aria-expanded','true');
  this.input.value='';this.position();this.draw();this.input.focus();
  $('worldOptions').querySelector('[aria-current="true"]')?.scrollIntoView({block:'nearest'});
 }
 close(focus=false){
  this.menu.hidden=true;this.toggle.setAttribute('aria-expanded','false');
  if(focus)this.toggle.focus();
 }
 draw(){
  const container=$('worldOptions');container.replaceChildren();
  const result=worldOptions(this.list,this.input.value,this.access);
  let count=0;
  for(const {heading,items,cell} of result){
   const head=document.createElement('h3'),grid=document.createElement('section');
   head.textContent=heading;grid.setAttribute('aria-label',heading);
   for(const w of items){
    const row=document.createElement('button'),badge=document.createElement('i');
    row.type='button';badge.textContent=tag(w);badge.setAttribute('aria-hidden','true');
    row.dataset.world=String(w.Id);row.setAttribute('aria-current',String(this.active===w.Id));
    row.title=label(w)+' · World '+w.Id+(w.Depth?' · Depth '+w.Depth:'');
    const cells=this.access.get(w.Id),name=document.createElement('span');
    name.textContent=label(w);
    if(cells?.length){
     const info=document.createElement('small');
     const visible=cell&&cells.length>3?[cell,...cells.filter(c=>c!==cell)]:cells;
     info.textContent='Surface '+visible.slice(0,3).join('  ·  ')+(cells.length>3?'  +'+(cells.length-3):'');
     name.append(info);
     row.title+=' · Overworld '+(cells.length===1?'cell ':'cells ')+cells.slice(0,8).join(' · ')+(cells.length>8?' …':'');
     row.setAttribute('aria-label',row.title);
    }
    row.append(badge,name);
    row.addEventListener('click',()=>this.visit(w.Id));grid.append(row);count++;
   }
   container.append(head,grid);
  }
  $('worldCount').textContent=count===this.list.length?count+' IN THIS SAVE':count+' OF '+this.list.length;
  if(!count){const hint=document.createElement('p');hint.textContent='No saved worlds match this search.';container.append(hint)}
  container.scrollTop=0;
 }
 key(e){
  if(e.altKey&&e.key==='ArrowLeft')return;
  e.stopPropagation();
  if(e.key==='Escape'){e.preventDefault();this.close(true);return}
  const buttons=[...$('worldOptions').querySelectorAll('button')],index=buttons.indexOf(e.target);
  if(e.key==='Enter'&&e.target===this.input){e.preventDefault();buttons[0]?.click();return}
  if(!buttons.length||!['ArrowUp','ArrowDown','ArrowLeft','ArrowRight','Home','End'].includes(e.key))return;
  if(e.target===this.input&&!['ArrowUp','ArrowDown'].includes(e.key))return;
  e.preventDefault();
  const up=e.key==='ArrowUp',down=e.key==='ArrowDown';
  if(up||down){
   if(index<0&&!this.input.value){
    const current=buttons.find(b=>b.getAttribute('aria-current')==='true');
    if(current){current.focus();return}
   }
   if(index>=0){
    const el=buttons[index],r=el.getBoundingClientRect();
    let row=null,delta=Infinity;
    for(let i=index+(up?-1:1);i>=0&&i<buttons.length;i+=up?-1:1){
     const p=buttons[i].getBoundingClientRect();
     if(Math.abs(p.y-r.y)<1)continue;
     if(row&&Math.abs(row.y-p.y)>1)break;
     if(Math.abs(p.x-r.x)<delta){row={el:buttons[i],y:p.y};delta=Math.abs(p.x-r.x)}
    }
    (row?.el||this.input).focus();return;
   }
  }
  const next=e.key==='Home'?0:e.key==='End'?buttons.length-1:up||e.key==='ArrowLeft'?index-1:index+1;
  if(next<0&&index>=0)this.input.focus();
  else buttons[(next<0?buttons.length-1:next)%buttons.length].focus();
 }
 routes(entity){
  const area=$('worldRoutes');area.hidden=true;area.replaceChildren();
  if(entity?.layer!=='portals')return;
  const ports=connectedRoutes(this.portals,entity.stableId,this.active);
  const known=ports.filter(port=>this.worlds.has(port.Destination));
  const unavailable=ports.length-known.length;
  for(const port of known){
   const dest=this.worlds.get(port.Destination);
   const button=document.createElement('button');button.type='button';button.className='machine-button dark';
   button.textContent=dest.Id===this.active?'GO TO OTHER END':'GO TO '+label(dest).toUpperCase();
   const arrival=toMapPoint(port.Arrival);
   const exact=!!port.ArrivalExact&&arrival;
   button.title=exact?'Travel to the saved exit at '+[arrival.x,arrival.y,arrival.z].map(n=>n.toFixed(1)).join(', '):'Travel to the approximate exit cell';
   button.addEventListener('click',()=>this.visit(dest.Id,{arrival,approximate:!exact}));
   area.append(button);
  }
  if(unavailable){
   const p=document.createElement('p');
   p.textContent=unavailable===1?'One exit has no saved destination.':unavailable+' exits have no saved destination.';
   area.append(p);
  }
  const stop=this.landings?.find(l=>l.Id===entity.stableId);
  if(stop?.Kind==='emergency'){
   const note=document.createElement('p');
   note.textContent='The emergency exit opens during the warehouse countdown. This button only moves the map.';
   area.append(note);
  }
  if(stop?.Kind==='chute'){
   const note=document.createElement('p');
   note.textContent='Chute opening at '+stop.Height.toFixed(1)+' m. Saved transfer at '+entity.position.z.toFixed(1)+' m.';
   area.append(note);
  }
  area.hidden=!area.childElementCount;
  if(known.length>1)return 'Shared lift · '+known.length+' destinations';
  if(stop&&known.length===1)return landingName(stop)+' · '+
   (known[0].Destination===this.active?'Internal transfer':label(this.worlds.get(known[0].Destination)));
 }
 status(message='',failure=false){
  $('worldWork').hidden=!message;$('worldWork').dataset.error=String(failure);
  $('worldMessage').textContent=message;$('worldCancel').textContent=failure?'CLOSE':'CANCEL';
 }
 cancel(){
  this.serial++;this.actions.cancel();this.status();this.actions.focus();
 }
 remember(view){
  this.history.push(view);
  if(this.history.length>48)this.history.shift();
 }
 previous(){
  return {id:this.active,state:this.actions.snapshot(),portal:this.actions.returnPortal()};
 }
 jump(target){
  this.cancel();
  const previous=this.previous();
  this.actions.jump(target);
  this.remember(previous);this.sync();this.actions.focus();
 }
 async goBack(){
  const previous=this.history.at(-1);
  if(previous)await this.visit(previous.id,{back:previous});
 }
 async visit(id,{back=null,arrival=null,approximate=false}={}){
  const world=this.worlds.get(id);if(!world)return;
  this.close();this.levels.close();
  if(this.active===id&&!arrival&&!back){this.cancel();return}
  const serial=++this.serial;
  this.actions.cancel();this.actions.focus();
  this.status('OPENING '+label(world).toUpperCase()+'…');
  const previous=this.previous();
  try{
   const state=back?.state??(id===this.active?previous.state:this.views.get(id));
   const ok=await this.actions.switchTo(world,state,arrival,approximate);
   if(serial!==this.serial||!ok)return;
   this.views.set(previous.id,previous.state);
   if(back)this.history.pop();
   else this.remember(previous);
   this.active=id;this.sync();this.status();this.actions.focus();
   if(back?.portal)this.actions.restorePortal(back.portal);
  }catch(error){
   if(serial!==this.serial)return;
   if(error?.name==='AbortError'){this.status('World loading timed out. Try again.',true);return}
   this.status('Could not open '+label(world)+'. '+(error.message||'Try again.').slice(0,180),true);
   console.warn('Saved world request failed',error);
  }
 }
}

// Local jumps keep the active world and its layers. Only a subsequent
// inspector action travels through a saved exit into a different scene.
export function liftStops(portals,id){
 const groups=[];
 for(const port of portals){
  if(port.World!==id||!port.Exact)continue;
  const point=toMapPoint(port.Position);
  if(!point)continue;
  let stop=groups.find(({p})=>Math.hypot(point.x-p.x,point.y-p.y,point.z-p.z)<.5);
  if(!stop){stop={p:point,ids:[],destinations:new Set()};groups.push(stop)}
  stop.ids.push(port.Id);
  if(port.Destination)stop.destinations.add(port.Destination);
 }
 return groups.sort((a,b)=>b.p.z-a.p.z||b.p.y-a.p.y||a.p.x-b.p.x);
}

// Equal labels and heights are common at paired surface exits. Prefer
// the cell in the destination world, then the local door's coordinates.
export function namedStops(portals,id,worlds,landings=[]){
 const stops=liftStops(portals,id);
 const used=new Map();
 for(const stop of stops){
  const ids=[...stop.destinations],dest=ids.length===1?worlds.get(ids[0]):null;
  const landing=landings?.find(l=>stop.ids.includes(l.Id));
  const title=ids.length>1?'Shared lift · '+ids.length+' destinations':
    !dest?'Unlinked exit':dest.Id===id?'Internal transfer':
    landingName(landing)+' to '+label(dest);
  stop.name=title;
  let matches=used.get(title);
  if(!matches)used.set(title,matches=[]);
  matches.push(stop);
 }
 for(const same of used.values()){
  if(same.length<2)continue;
  const cells=same.map(stop=>{
   if(stop.destinations.size!==1)return null;
   const exit=portals.find(e=>e.World===id&&e.Destination&&stop.ids.includes(e.Id));
   const p=toMapPoint(exit?.Arrival);
   return p?'Cell '+Math.floor(p.x/64)+', '+Math.floor(p.y/64):null;
  });
  for(let i=0;i<same.length;i++){
   const stop=same[i],cell=cells[i],p=stop.p;
   const suffix=cell&&cells.indexOf(cell)===cells.lastIndexOf(cell)?cell:
    'X '+Number(p.x.toFixed(1))+'  Y '+Number(p.y.toFixed(1));
   stop.name+=' · '+suffix;
  }
 }
 return stops;
}

class SectionMenu {
 constructor(owner){
  this.owner=owner;
  this.menu=$('sectionMenu');this.toggle=$('cameraMode');
  $('sectionClose').addEventListener('click',()=>this.close(true));
  const outside=e=>{
   if(!this.menu.hidden&&!this.menu.contains(e.target)&&!this.toggle.contains(e.target))this.close();
  };
  document.addEventListener('pointerdown',outside);
  document.addEventListener('focusin',outside);
  window.addEventListener('resize',()=>{if(!this.menu.hidden)this.position()});
  this.menu.addEventListener('keydown',e=>{
   if(e.altKey&&e.key==='ArrowLeft')return;
   e.stopPropagation();
   if(e.key==='Escape'){e.preventDefault();this.close(true);return}
   const buttons=[...this.menu.querySelectorAll('button')];
   const n=buttons.indexOf(e.target);
   if(n<0||!['ArrowUp','ArrowDown','ArrowLeft','ArrowRight','Home','End'].includes(e.key))return;
   e.preventDefault();
   const i=e.key==='Home'?0:e.key==='End'?buttons.length-1:n+(['ArrowDown','ArrowRight'].includes(e.key)?1:-1);
   buttons[(i+buttons.length)%buttons.length].focus();
  });
 }
 close(focus=false){
  this.menu.hidden=true;
  if(this.toggle.hasAttribute('aria-haspopup'))this.toggle.setAttribute('aria-expanded','false');
  if(focus)this.toggle.focus();
 }
 position(){
  const el=this.menu,r=this.toggle.getBoundingClientRect(),y=r.bottom+12;
  el.style.top=y+'px';
  el.style.left=Math.max(12,Math.min(r.right-el.offsetWidth,window.innerWidth-el.offsetWidth-12))+'px';
  el.style.maxHeight=Math.max(140,window.innerHeight-y-12)+'px';
 }
 open(terrain){
  if(!this.menu.hidden){this.close(true);return}
  const ui=this.owner,id=terrain.def.Id,opts=$('sectionOptions');
  opts.replaceChildren();
  const el=(parent,tag,text='')=>{
   const node=document.createElement(tag);node.textContent=text;parent.append(node);return node;
  };
  const list=heading=>{
   if(heading)el(opts,'h3',heading);
   return el(opts,'section');
  };
  const choices=list();
  const modes={
   Cutaway:'See everything below the chosen height.',
   Slice:'Isolate a '+Math.max(7,terrain.offset*2)+' m band to separate stacked rooms.',
   Full:'Show the entire scene, including ceilings.'
  };
  if(terrain.voxels?.extent){
   modes.Survey='Hatching marks solid material at the chosen height. Click rock to inspect it. Gaps reveal the band below.';
   choices.className='has-survey';
  }
  for(const [mode,title] of Object.entries(modes)){
   const button=el(choices,'button',mode);
   button.type='button';button.title=mode==='Survey'?'Show voxel terrain. '+title:title;button.dataset.mode=mode;
   button.setAttribute('aria-current',String(mode===terrain.section));
   button.addEventListener('click',()=>{this.close();ui.actions.mode(mode);ui.actions.focus()});
  }
  el(opts,'p',modes[terrain.section]+(terrain.section==='Full'?'':' Use Page Up or Page Down to adjust height.'));
  const row=(parent,title,p,action)=>{
   const button=el(parent,'button');
   button.type='button';
   el(button,'i',p?Number(p.z.toFixed(1))+' m':'ALL');
   button.append(document.createTextNode(title));
   if(p)button.title='Focus '+[p.x,p.y,p.z].map(v=>v.toFixed(1)).join(', ');
   button.addEventListener('click',()=>{this.close();ui.jump(action)});
   return button;
  };
  const framing=list('JUMP WITHIN THIS WORLD');
  const track=terrain.extent.Track;
  row(framing,track?'Saved train':'Starting view',terrain.overview||terrain.entrance,{start:true}).dataset.start='';
  for(const stop of namedStops(ui.portals,id,ui.worlds,terrain.extent.Landings)){
   row(framing,stop.name,stop.p,{point:stop.p,portal:stop.ids[0]}).dataset.portal=stop.ids[0];
  }
  if(track?.Sections?.length){
   const pieces=list('SAVED TRACK · '+track.Seconds.toFixed(2)+' S');
   for(const part of track.Sections){
    const point=toMapPoint(part.Point);if(!point)continue;
    const button=row(pieces,part.Name,point,{track:part,point});
    button.dataset.track=part.Id;
    button.querySelector('i').textContent='#'+part.Id;
   }
   el(opts,'p','Inspect the track at its saved position. The train and scenery can be far apart after the ride.');
  }
  const rooms=(terrain.extent.Rooms||[]).filter(r=>r.Name&&r.Stop)
   .map(r=>({name:r.Name,point:toMapPoint(r.Stop),size:r.Reach})).filter(r=>r.point);
  if(rooms.length){
   const area=list('ROOMS');
   for(const {name,point,size} of rooms){
    const button=row(area,name,point,{point,room:size});
    button.dataset.room=name;
    button.title+=' · Show room structures and saved shapes. Contents depend on the save.';
   }
  }
  const places=(terrain.extent.Places||[]).map(v=>({name:v.Name,point:toMapPoint(v.Point),focus:toMapPoint(v.Focus),layer:v.Layer}))
   .filter(p=>p.name&&p.point&&(p.layer==='structures'||p.layer==='creations'));
  if(places.length){
   const area=list('KEY LOCATIONS');
   for(const {name,point,focus,layer} of places){
    const button=row(area,name,focus||point,{point:focus||point,place:layer});
    button.dataset.place=name;
    if(focus)button.title+=' · Asset origin '+[point.x,point.y,point.z].map(v=>v.toFixed(1)).join(', ');
    button.title+=' · Show '+(layer==='creations'?'Creations':'Structures & Props')+' at this location.';
   }
  }
  const levels=(terrain.extent.Levels||[]).map(toMapPoint).filter(Boolean);
  if(levels.length){
   const locations=list('STRUCTURE HEIGHTS');
   for(const point of levels){
    const cell=[Math.floor(point.x/64),Math.floor(point.y/64)].join(', ');
    const cue=terrain.extent.LevelNames?.[point.z];
    const button=row(locations,'Cell '+cell+(cue?' · '+cue:''),point,{point,level:true});
    button.dataset.level=point.z;
    button.title+=' · Show structures and saved shapes'+(cue?' near '+cue.toLowerCase():'')+' at this height.';
   }
  }
  opts.scrollTop=0;
  this.menu.hidden=false;this.toggle.setAttribute('aria-expanded','true');
  this.position();choices.querySelector('[aria-current=true]')?.focus();
 }
}
