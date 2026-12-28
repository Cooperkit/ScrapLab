import {mapJson} from './view.js';

export const SEARCH_SCOPES=['All','Landmarks','Beacons','Creations','Parts','Resources','Trees','Rocks','Plants','Units','Drops','Raids','Portals','Scenery'];
const get=(o,k)=>o?.[k]??o?.[k[0].toUpperCase()+k.slice(1)];
const text=(tag,value,className='')=>{const e=document.createElement(tag);e.textContent=value;e.className=className;return e};
export function coordinateQuery(raw,hasCell=()=>true){
 const q=String(raw).trim().replaceAll('−','-'),prefix=/^(cell\b|xyz\b|xy\b|@)\s*:?\s*/i.exec(q),body=prefix?q.slice(prefix[0].length):q;
 const number='[+-]?(?:\\d+(?:\\.\\d*)?|\\.\\d+)',match=new RegExp(`^(${number})(?:\\s*,\\s*|\\s+)(${number})(?:(?:\\s*,\\s*|\\s+)(${number}))?$`).exec(body);
 if(!match)return prefix?{error:'Use cell 7, -2 or xyz 480, -96, 20.'}:null;
 const x=Number(match[1]),y=Number(match[2]),z=match[3]==null?null:Number(match[3]),kind=prefix?.[1]?.toLowerCase();
 if(![x,y,...(z==null?[]:[z])].every(Number.isFinite))return{error:'Coordinates must be finite numbers.'};
 const items=[];
 if(!kind||kind==='cell'){
  if(z==null&&Number.isInteger(x)&&Number.isInteger(y)&&hasCell(x,y))items.push({kind:'cell',name:`Cell ${x}, ${y}`,description:'Frame this 64 m cell',x:x*64+32,y:y*64+32,z:null,cellX:x,cellY:y});
  if(kind==='cell'&&!items.length)return{error:'Enter whole cell coordinates inside this saved map.'};
 }
 if(kind!=='cell'&&Math.abs(z??0)<=100000&&hasCell(Math.floor(x/64),Math.floor(y/64)))items.push({kind:'position',name:`Position ${x}, ${y}${z==null?'':`, ${z}`} m`,description:`World coordinates · cell ${Math.floor(x/64)}, ${Math.floor(y/64)}`,x,y,z,cellX:Math.floor(x/64),cellY:Math.floor(y/64)});
 return items.length?{items}:{error:'That position is outside this saved map.'};
}

// A search owns its request and DOM. Camera movement never rebuilds this index.
export class MapDiscovery {
 constructor(options){
  this.options=options;this.input=document.getElementById('searchInput');this.panel=document.getElementById('searchResults');this.serial=0;this.offset=0;this.controller=null;this.scope='All';this.rows=[];this.active=-1;
  this.input.setAttribute('role','combobox');this.input.setAttribute('aria-autocomplete','list');this.input.setAttribute('aria-expanded','false');this.input.setAttribute('aria-controls','discoveryList');
  this.input.placeholder='Find a landmark, part, or cell…';
  const head=text('div','','discovery-head'),label=text('label','SEARCH ');this.filter=document.createElement('select');this.filter.setAttribute('aria-label','Search category');
  for(const scope of SEARCH_SCOPES){const option=text('option',scope);option.value=scope;this.filter.append(option)}label.append(this.filter);
  const close=text('button','×');close.type='button';close.setAttribute('aria-label','Close search');close.addEventListener('click',()=>this.close(true));head.append(label,close);
  this.status=text('div','','discovery-status');this.status.setAttribute('role','status');this.list=text('div','','discovery-list');this.list.id='discoveryList';this.list.setAttribute('role','listbox');this.list.setAttribute('aria-label','Map search results');
  this.more=text('button','MORE RESULTS','discovery-more');this.more.type='button';this.more.hidden=true;this.more.addEventListener('click',()=>{this.offset+=24;this.run(true)});
  this.panel.replaceChildren(head,this.status,this.list,this.more,text('div','Cell 7, -2 · XYZ 480, -96, 20 · ↑↓ choose · Enter go · Esc close','discovery-help'));
  this.input.addEventListener('focus',()=>this.queue());this.input.addEventListener('input',()=>this.queue());
  this.filter.addEventListener('change',()=>{this.scope=this.filter.value;this.queue()});
  this.input.addEventListener('keydown',event=>this.key(event));this.panel.addEventListener('keydown',event=>{if(event.key==='Escape'){event.preventDefault();event.stopPropagation();this.close(true)}});
  document.addEventListener('pointerdown',e=>{if(!this.panel.contains(e.target)&&!this.input.contains(e.target))this.close(false)});
  window.addEventListener('resize',()=>this.position());
 }
 open(){this.panel.hidden=false;this.input.setAttribute('aria-expanded','true');this.position()}
 close(focus){clearTimeout(this.timer);this.serial++;this.controller?.abort();this.panel.hidden=true;this.input.setAttribute('aria-expanded','false');this.input.removeAttribute('aria-activedescendant');if(focus)this.options.focusMap()}
 position(){if(this.panel.hidden)return;const r=this.input.getBoundingClientRect(),width=Math.min(540,innerWidth-24),left=Math.max(12,Math.min(r.left-24,innerWidth-width-12));this.panel.style.left=`${left}px`;this.panel.style.top=`${r.bottom+12}px`;this.panel.style.width=`${width}px`;this.panel.style.maxHeight=`${Math.max(160,innerHeight-r.bottom-32)}px`}
 queue(){clearTimeout(this.timer);this.offset=0;this.serial++;this.controller?.abort();this.open();this.rows=[];this.active=-1;this.input.removeAttribute('aria-activedescendant');this.list.replaceChildren();this.more.hidden=true;this.status.textContent='SEARCHING THE SAVED WORLD…';this.timer=setTimeout(()=>this.run(false),160)}
 async run(append){
  const serial=++this.serial;this.controller?.abort();this.controller=new AbortController();const q=this.input.value.trim();this.open();
  const coordinates=coordinateQuery(q,this.options.hasCell);
  if(coordinates){this.rows=[];this.list.replaceChildren();this.more.hidden=true;if(coordinates.error){this.status.textContent=coordinates.error;return}this.status.textContent=coordinates.items.length>1?'CHOOSE CELL OR WORLD POSITION':'GO TO COORDINATES';for(const item of coordinates.items)this.addRow(item.name,item.description,()=>{this.close(false);this.options.coordinates(item);this.options.focusMap()});return}
  if(q.length===1){this.status.textContent='TYPE AT LEAST TWO CHARACTERS, OR CHOOSE A CATEGORY';this.list.replaceChildren();this.rows=[];return}
  this.status.textContent=append?'LOADING MORE…':'SEARCHING THE SAVED WORLD…';this.more.disabled=true;
  const snapshot=this.options.snapshot(),p=this.options.center();
  try{
   const data=await mapJson(`${this.options.api?.()||'api/'}discovery/search?${new URLSearchParams({q,scope:this.scope,x:p.x,y:p.y,offset:this.offset})}`,{signal:this.controller.signal,timeout:25000});
   if(serial!==this.serial||snapshot!==this.options.snapshot())return;
   if(get(data,'snapshotId')!==snapshot){this.rows=[];this.list.replaceChildren();this.more.hidden=true;this.status.textContent='THE SAVE IS STILL UPDATING · TRY AGAIN IN A MOMENT';return}
   const hits=get(data,'results')||[];if(!append){this.list.replaceChildren();this.rows=[];this.active=-1}
   const groups=[...new Set(hits.map(hit=>get(hit,'group')))];
   let group='';for(const hit of groups.flatMap(name=>hits.filter(hit=>get(hit,'group')===name))){const next=get(hit,'group');if(next!==group){const heading=text('div',next,'discovery-group');heading.setAttribute('role','presentation');this.list.append(heading);group=next}
    const entity=get(hit,'entity'),placement=get(hit,'placement'),e=entity||placement,name=get(e,'name')||'Unnamed object',context=get(e,'contextName'),layer=get(e,'layer')||get(e,'family'),cell=`${get(e,'cellX')}, ${get(e,'cellY')}`;
    const hidden=this.options.hidden(layer)?' · reveals layer':'';
    this.addRow(name,`${placement?'Part / asset':next} · cell ${cell}${hidden}${context?` · ${context}`:''}`,()=>{this.close(false);this.options.activate(hit);this.options.focusMap()});
   }
   const total=get(data,'total')||0;this.status.textContent=total?`${this.rows.length.toLocaleString()} OF ${total.toLocaleString()} · BEST MATCHES, THEN NEAR THIS VIEW`:'NO MATCHES · TRY ANOTHER NAME OR CATEGORY';
   this.more.hidden=!get(data,'hasMore')||this.rows.length>=120;this.more.disabled=false;
   if(get(data,'hasMore')&&this.rows.length>=120)this.status.textContent+=' · REFINE YOUR SEARCH FOR MORE';
  }catch(error){if(serial!==this.serial||this.controller.signal.aborted)return;this.status.textContent=error.message.includes('verification')?'SAVED OBJECTS ARE STILL BEING VERIFIED · SEARCH AGAIN SHORTLY':'SEARCH UNAVAILABLE · TYPE AGAIN TO RETRY';this.more.hidden=true;this.more.disabled=false}
 }
 addRow(name,description,activate){const button=text('button','','search-result');button.type='button';button.id=`discovery-result-${this.serial}-${this.rows.length}`;button.setAttribute('role','option');button.setAttribute('aria-selected','false');button.append(text('strong',name),text('span',description));button.addEventListener('click',activate);this.rows.push(button);this.list.append(button)}
 key(event){if(event.key==='Escape'){event.preventDefault();event.stopPropagation();this.close(true);return}if(this.panel.hidden)return;if(event.key==='ArrowDown'||event.key==='ArrowUp'){event.preventDefault();event.stopPropagation();if(!this.rows.length)return;this.active=Math.max(0,Math.min(this.rows.length-1,this.active+(event.key==='ArrowDown'?1:-1)));this.rows.forEach((b,i)=>b.setAttribute('aria-selected',String(i===this.active)));const row=this.rows[this.active];this.input.setAttribute('aria-activedescendant',row.id);row.scrollIntoView({block:'nearest'});return}if(event.key==='Enter'&&this.rows.length){event.preventDefault();event.stopPropagation();this.rows[Math.max(0,this.active)].click()}}
 generationChanged(){if(!this.panel.hidden)this.queue()}
 dispose(){this.close(false)}
}

export function renderInspection(data,{onNavigate,onSearch,onTool,embedded}){
 const facts=document.getElementById('inspectionFacts'),related=document.getElementById('inspectionRelated'),items=document.getElementById('inspectionItems'),tools=document.getElementById('inspectionTools'),note=document.getElementById('inspectionNote');
 facts.replaceChildren();related.replaceChildren();items.replaceChildren();tools.replaceChildren();note.textContent='';
 const detail=get(data,'detail'),fields=get(detail,'fields')||{},composition=get(detail,'composition')||[],parent=get(data,'parent'),links=get(data,'related')||[],cleanerKey=get(data,'cleanerKey');
 for(const[key,value]of Object.entries(fields)){if(['World','Cell','Coordinates','Source','Confidence','Build items'].includes(key))continue;facts.append(text('dt',key),text('dd',value))}
 for(const warning of get(detail,'warnings')||[])note.append(text('p',warning));
 if(parent){const button=text('button',`VIEW CREATION · ${get(parent,'name')}`,'inspection-related');button.type='button';button.addEventListener('click',()=>onNavigate({Entity:parent}));related.append(button)}
 if(links.length){related.append(text('strong','RELATED SAVED OBJECTS','inspection-section-title'));for(const hit of links){const e=get(hit,'entity')||get(hit,'placement'),button=text('button',`${get(e,'name')} · ${get(e,'cellX')}, ${get(e,'cellY')}`,'inspection-related');button.type='button';button.addEventListener('click',()=>onNavigate(hit));related.append(button)}}
 const tab=document.getElementById('contentsTab');tab.hidden=composition.length===0;
 if(!composition.length&&tab.classList.contains('active'))document.querySelector('[data-tab="overview"]').click();
 if(composition.length){
  items.append(text('p',`${composition.length.toLocaleString()} build item types · stored inventory totals are separate`,'inspection-muted'));
  const filter=document.createElement('input');filter.type='search';filter.placeholder='Filter build contents…';filter.setAttribute('aria-label','Filter build contents');const list=text('div','','composition-list');
  const render=()=>{const q=filter.value.trim().toLowerCase(),rows=composition.filter(i=>`${get(i,'name')} ${get(i,'uuid')}`.toLowerCase().includes(q));list.replaceChildren();for(const item of rows.slice(0,60)){const button=text('button','','composition-item');button.type='button';button.append(text('span',get(item,'name')),text('b',`×${Number(get(item,'quantity')).toLocaleString()}`));button.title='Find this item in the saved world';button.addEventListener('click',()=>onSearch(get(item,'uuid')));list.append(button)}if(rows.length>60)list.append(text('p',`${rows.length-60} more types · narrow the filter`,'inspection-muted'));if(!rows.length)list.append(text('p','No matching build items.','inspection-muted'))};
  filter.addEventListener('input',render);items.append(filter,list);render();
 }
 if(get(data,'legacyMapOnly')){tools.append(text('small','Legacy save · external audits unavailable','inspection-muted'));return}
 if(cleanerKey){const button=text('button','OPEN IN CLEANER','machine-button dark');button.type='button';button.disabled=!embedded;button.title=embedded?'Inspect this exact creation in World Creation Cleaner':'Available in the ScrapLab desktop map';button.addEventListener('click',()=>onTool('cleaner',cleanerKey));tools.append(button)}
 const performance=text('button','CELL PERFORMANCE','machine-button dark');performance.type='button';performance.disabled=!embedded;performance.title=embedded?'Open the read-only performance report for this cell':'Available in the ScrapLab desktop map';performance.addEventListener('click',()=>onTool('performance',cleanerKey));tools.append(performance);
 if(!embedded)tools.append(text('small','Cleaner and performance handoffs are available in the desktop map.','inspection-muted'));
}
