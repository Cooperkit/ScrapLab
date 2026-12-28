import {renderProjectedDecals} from './decals.js';
import {ParticleSystem,particleMaterial} from './particles.js';
import {SceneCapture} from './scene-capture.js';
import {UnitPortrait} from './unit-portrait.js';
import {ParticleBloom,bloomShaderInputs} from './particle-bloom.js';
import {meshEffectMaterial} from './effect-mesh.js';
import {detailFaceMaterial} from './asset-batching.js';
import {MapSession,sessionNotice} from './session.js';
import {MapCameraRig,CameraClearance} from './camera.js';
import {IndoorTerrain,SECTION_MODES,activateSection,installWorldSections} from './indoor.js';
import {WorldSwitcher} from './world-switcher.js';
import {ReturnDetailGuard,transferInteriorArt,InteriorRecall,interiorBudget} from './world-recall.js';
import {SceneLighting} from './scene-lighting.js';
import {copySurfaceLights} from './surface-lights.js';
import {VoxelSurface} from './voxel-surface.js';
import {markerMaterial,NavigationMarkerSystem,isNavigationMarker,normalizeBeacon,markerColor} from './markers.js';
import {MapDiscovery,renderInspection} from './discovery.js';
import * as THREE from './vendor/three.module.min.js';
import {TerrainSystem} from './terrain.js';
import {WorldAssetSystem,installOverheadScenery,bakedWaterMaterial,renderProxyShapes,createProxyOutline} from './assets.js';
import {WaterRenderSystem} from './water.js';
import {DROP_FORCE_DECLUSTER_ZOOM,DroppedItemSystem,droppedItemState,droppedItemTooltip} from './drops.js';
import {UnitSystem,unitData,unitTooltip} from './units.js';
import {nearbyUnitCandidates} from './character-data.js';
import {RaidSystem,raidTooltip} from './raids.js';
import {MIN_ZOOM,MAX_ZOOM,clampMapZoom,scaleMapZoom,scanHasDisplayableBasemap,hasMapTooltip,firstMapEntityHit,mapJson,sameScanGeneration,MapRefreshTransaction} from './view.js';

const $=id=>document.getElementById(id), canvas=$('scene'), viewport=$('viewport');
const colors={terrain:0x416a5b,water:0x2b8caf,roads:0xd7a941,landmarks:0xc5ccd6,beacons:0x69ddf3,portals:0xffd13e,creations:0x69ddf3,loose:0xff9e45,players:0xf4f7f2,robots:0xff6843,raids:0xbf80f8,drops:0x5de8df,vegetation:0x69b54b,rocks:0x9aa39b,structures:0xc7924b,ground:0x8db65c,resources:0x9bce67,hotspots:0xff6843,voxel:0xe97a46};
const layerDefs=[
 ['WORLD',[['terrain','Game Terrain',1],['landmarks','Landmarks',0],['beacons','Saved Beacons',0],['portals','World Portals',0]]],
 ['BUILDS',[['creations','Creations',0],['loose','Loose Physical Parts',0]]],
 ['ACTIVITY',[['robots','Saved Units',0],['raids','Raids',0],['drops','Dropped Items',0]]],
 ['ENVIRONMENT',[['vegetation','Vegetation',0],['rocks','Rocks & Minerals',0],['structures','Structures & Props',0],['roads','Roads & Decals',0],['ground','Ground Detail',0]]],
 ['DIAGNOSTICS',[['voxel','Voxel-Changed Cells',0]]]
];
const presets={clean:['terrain','portals','vegetation','rocks','structures','roads'],activity:['terrain','portals','vegetation','rocks','structures','roads','robots','raids','drops'],builds:['terrain','portals','vegetation','rocks','structures','roads','creations','loose'],landmarks:['terrain','portals','vegetation','rocks','structures','roads','landmarks','beacons'],everything:layerDefs.flatMap(g=>g[1].map(x=>x[0]))};
// Keep the fresh world view readable. Search reveals these optional overlays,
// and the Everything preset still explicitly enables every layer.
const visibleLayers=new Set(presets.everything.filter(key=>key!=='landmarks'&&key!=='voxel'));
let entities=[],byId=new Map(),batches=new Map(),spatial=new Map();
const refreshTransaction=new MapRefreshTransaction();let mapClosed=false,selectionRevision=0,appliedGeneration=0,discovery=null;
let mapReady=false,loadingMap=false,loadingStopped=false,loadController=null,refreshLoopRunning=false,recoverMap=false;
const session=new MapSession({changed:connectionChanged});
const scene=new THREE.Scene();scene.background=new THREE.Color(0x071013);scene.fog=new THREE.FogExp2(0x071013,.00011);
// Map coordinates live in geometry/instance buffers; these roots never move.
// Keep world-matrix propagation enabled, but do not dirty static roots every frame.
scene.matrixAutoUpdate=false;
const navigation=new MapCameraRig(THREE,{
 heightAt:(x,y)=>terrainSystem?.heightAt(x,y)||0,
 surfaceTop:(x,y,z)=>terrainSystem?.voxels&&visibleLayers.has('terrain')?terrainSystem.voxels.top(x,y,z):z
});let camera=navigation.camera;
const renderer=new THREE.WebGLRenderer({canvas,antialias:true,powerPreference:'high-performance'});renderer.outputColorSpace=THREE.SRGBColorSpace;
installWorldSections(renderer);
installOverheadScenery(renderer);
const ambient=new THREE.HemisphereLight(0xc9f4ff,0x101918,1.45);scene.add(ambient);const sun=new THREE.DirectionalLight(0xffedbd,1.7);sun.position.set(-1800,3500,-2200);scene.add(sun);
const raycaster=new THREE.Raycaster(),pointer=new THREE.Vector2(),dummy=new THREE.Object3D(),mapGroup=new THREE.Group();scene.add(mapGroup);
mapGroup.matrixAutoUpdate=false;
const sceneCapture=new SceneCapture(THREE);let particleBloom=new ParticleBloom(THREE),captureInputs="",unitCaptureRevision=-1;
const lighting=new SceneLighting(THREE,scene,sun,ambient,$,()=>{needsSceneUpdate=true},navigation.target);
let particleSystem=null;
const portrait=new UnitPortrait(THREE,renderer,$,()=>{needsSceneUpdate=true});
let fixture,world,terrainSystem=null,waterSystem=null,assetSystem=null,dropSystem=null,unitSystem=null,raidSystem=null,markerSystem=null,selection=null,hover=null,drag=null,zoom=1,quality='HIGH',needsSceneUpdate=true,lastFrame=performance.now(),lastCull=0,clusterCount=0,visibleInstanceCount=0,perfVisible=false,debugMode=false,reducedMotion=matchMedia('(prefers-reduced-motion: reduce)').matches,lastWidth=0,lastHeight=0,lastRatio=0,scanStatus=null;
// The scan stays the root of the session. The selected world is private
// to this window. Persist no save information in browser storage.
let api='api/',directoryRequest=null,parkedOverworld=null,travelTransaction=new MapRefreshTransaction();
const returnDetail=new ReturnDetailGuard(session,()=>parkedOverworld?.assets,()=>assetSystem);
const interiorRecall=new InteriorRecall(session,()=>assetSystem,disposeReplacement,
 ()=>!!drag||performance.now()<assetSystem?.refinementMotionUntil);
function detachWorld(previous){
 const group=new THREE.Group(),counts=new Map();
 for(const child of [...mapGroup.children])group.add(child);
 for(const [,rows] of layerDefs)for(const row of rows)counts.set(row[0],row[2]);
 const a=previous.assets;
 a.setConnectionAvailable(false);previous.terrain.setConnectionAvailable?.(false);
 for(const s of Object.values(previous))if(s?.parent===mapGroup){s.parent=group;s.status=()=>{}}
 return {...previous,group,counts,fixture,world,data:{entities,byId,spatial},rebuildTerrain:true};
}
function parkOverworld(previous,next){
 parkedOverworld=detachWorld(previous);
 previous.assets.suppressStreaming();
 returnDetail.admit(previous.assets,next.travel.def.Kind,next.reserveStatus);
}
const worldUI=new WorldSwitcher({
 focus:()=>viewport.focus(),snapshot:viewState,retry:retryDirectory,switchTo:switchWorld,move:moveSection,mode:setSectionMode,jump:jumpInside,
 returnPortal:()=>selection?.layer==='portals'&&$('collapseInspector').getAttribute('aria-expanded')==='true'
  ?selection.stableId:null,
 restorePortal:id=>{
  // Travel history holds only a key. Resolve it again after the swap
  // without centering, framing, changing layers or revealing another floor.
  const e=byId.get(id);
  if(e?.layer!=='portals'||!visibleLayers.has('portals')||
     terrainSystem?.indoor&&!terrainSystem.contains(e.position.z))return;
  showSelection(e);needsSceneUpdate=true;
 },
 cancel:()=>{travelTransaction.dispose();travelTransaction=new MapRefreshTransaction()}
});
function viewState(){
 return {mode:navigation.mode,zoom,heading:navigation.heading,elevation:navigation.elevation,
  center:{...navigation.center,z:navigation.target.y},pin:navigation.focusHeight,
  layers:[...visibleLayers],preset:document.querySelector('[data-preset].active')?.dataset.preset,
  section:terrainSystem?.section,height:terrainSystem?.height,planeZ:terrainSystem?.planeZ,terrainMode:terrainSystem?.mode};
}
function moveSection(height){
 const t=terrainSystem;
 if(!t?.indoor)return;
 const target=height===null?t.startHeight:Number.isFinite(height)?height:t.height;
 t.setSection(t.section==='Full'?'Cutaway':t.section,target);
 if(selection&&(!t.contains(selection.position.z)||selection.subtype==='SOLID SECTION'))clearSelection();
 navigation.focusHeight=null;navigation.sync();worldUI.section(t);
 clearHover();navigationChanged();sceneCapture.invalidate();needsSceneUpdate=true;
}
function jumpInside({start,point,portal,track,room=false,place,level=false}){
 const t=terrainSystem;
 if(!t?.indoor)return;
 endDrag();clearSelection();clearHover();discovery?.close(false);
 if(innerWidth<=820){closeNarrowDrawer('inspector');syncDrawers()}
 const state=viewState();
 if(start){
  const p=t.overview||t.entrance||t.home;
  t.focus=p;
  const full=['arena','other'].includes(t.def.Kind);
  t.setSection(full?'Full':'Cutaway',p.z+t.offset);
  const aspect=viewport.clientWidth/Math.max(1,viewport.clientHeight);
  const size=t.overview?Math.max(48,t.extent.Height,t.extent.Width/aspect):
    t.exact&&t.entrance?124:Math.max(t.extent.YMax-t.extent.YMin,(t.extent.XMax-t.extent.XMin)/aspect)*1.04;
  const target=t.overview||(t.exact&&t.entrance)||t.home;
  restoreView({...state,heading:0,elevation:55*Math.PI/180,center:target,pin:target.z,zoom:navigation.clampZoom(8400/size)});
 }else if(track&&point){
  t.focus=point;
  t.setSection('Cutaway',point.z+t.offset);
  const size=Math.max(240,Math.min(1350,track.Length*.56));
  restoreView({...state,center:point,pin:point.z,heading:0,elevation:55*Math.PI/180,
   layers:[...new Set([...state.layers,'terrain'])],zoom:navigation.clampZoom(8400/size)});
 }else if(point){
  if(t.section==='Full'||room)t.setSection('Cutaway',point.z+t.offset);
  const landing=portal?t.landing(point,portal):null;
  t.reveal(point,true,landing);
  const sight=t.sight(point,landing);
  if(place&&!state.layers.includes(place))state.layers.push(place);
  // A floor can be made of installed architecture, saved bodies or both.
  // Restore only those layers on an explicit jump. Back keeps the exact
  // prior layer set, even for a portal-only or terrain-only view.
  if(room||level)for(const key of ['structures','creations']){
   if(t.extent.Placements?.[key]&&!state.layers.includes(key))state.layers.push(key);
  }
  const span=room?Math.min(165,Math.max(100,2.4*room.Y,2.4*room.X*viewport.clientHeight/Math.max(1,viewport.clientWidth))):
   portal?54:place==='creations'?38:place?78:110;
  restoreView({...state,center:sight,pin:sight.z,zoom:navigation.clampZoom(8400/span)});
  if(portal&&byId.has(portal)){
   visibleLayers.add('portals');
   if(innerWidth>820&&$('inspector').classList.contains('collapsed'))$('collapseInspector').click();
   focusEntity(byId.get(portal),false);
  }
 }
 layerUi();updateTerrainControls();
}
function setSectionMode(mode){
 const t=terrainSystem;
 if(!t?.indoor||!SECTION_MODES.includes(mode))return;
 if(mode==='Survey'&&t.voxels?.extent&&!visibleLayers.has('terrain')){
  visibleLayers.add('terrain');layerUi();
 }
 t.setSection(mode,t.height);
 if(selection&&(!t.contains(selection.position.z)||selection.subtype==='SOLID SECTION'))clearSelection();
 navigation.focusHeight=null;navigation.sync();worldUI.section(t);
 updateTerrainControls();navigationChanged();sceneCapture.invalidate();
}
function restoreView(state,arrival,approximate=false){
 const t=terrainSystem;
 navigation.indoor=t.indoor?t:null;
 activateSection(renderer,navigation.indoor);
 if(t.indoor){
  const v=t.extent;
  navigation.setWorld({x0:v.XMin,x1:v.XMax,y0:v.YMin,y1:v.YMax,z0:v.ZMin,z1:v.ZMax});
 }else{
  const m=t.basemap;
  navigation.setWorld(m?{x0:m.worldMinX,x1:m.worldMaxX,y0:m.worldMinY,y1:m.worldMaxY}:
   {x0:-4608,x1:4608,y0:-3584,y1:3584});
  if(state?.terrainMode)t.applyMode(state.terrainMode);
 }
 navigation.setMode(state?.mode||navigation.mode);
 navigation.heading=state?.heading??0;navigation.elevation=state?.elevation??(55*Math.PI/180);
 controlsMode=null;camera=navigation.camera;
 visibleLayers.clear();
 for(const key of state?.layers??presets.everything.filter(k=>k!=='landmarks'&&k!=='voxel'))visibleLayers.add(key);
 updatePresetLabels();
 for(const b of document.querySelectorAll('[data-preset]'))b.classList.toggle('active',b.dataset.preset===state?.preset);
 if(arrival){
  visibleLayers.add('portals');
  if(t.indoor&&t.section==='Full'&&t.def.Kind!=='arena')t.setSection('Cutaway',arrival.z+t.offset);
  const landing=t.indoor&&!approximate?t.landing(arrival):null;
  t.reveal?.(arrival,true,landing);
  navigation.setCenter(arrival.x,arrival.y,approximate?null:landing?t.sight(arrival,landing).z:arrival.z);
  zoom=navigation.clampZoom(8400/(approximate?108:50));resize(true);
 }else if(state){
  navigation.setCenter(state.center.x,state.center.y,state.pin);
  zoom=state.zoom;resize(true);
 }else if(t.indoor&&t.overview){
  const p=t.overview,aspect=viewport.clientWidth/Math.max(1,viewport.clientHeight);
  navigation.setCenter(p.x,p.y,p.z);
  zoom=navigation.clampZoom(8400/Math.max(48,t.extent.Height,t.extent.Width/aspect));
  resize(true);
 }else if(t.indoor&&t.exact&&t.entrance){
  navigation.setCenter(t.entrance.x,t.entrance.y,t.entrance.z);
  zoom=navigation.clampZoom(8400/124);resize(true);
 }else frameWorld();
 worldUI.section(t);navigationChanged();sceneCapture.invalidate();
}
async function switchWorld(def,state,arrival,approximate){
 const root=worldUI.root,base='api/world/'+root+'/'+def.Id+'/';
 if(!mapReady||!root||!assetSystem?.ready)throw Error('Wait for the verified save to finish loading.');
 if(def.Id===value(world,'id','Id')){
  endDrag();clearSelection();clearHover();discovery?.close(false);
  if(innerWidth<=820){closeNarrowDrawer('inspector');syncDrawers()}
  if(terrainSystem?.indoor&&state&&!arrival){
   const z=state.section==='Full'&&Number.isFinite(state.planeZ)?state.planeZ:state.center.z;
   terrainSystem.focus={...state.center,z};
   terrainSystem.setSection(state.section,state.height);
  }
  restoreView(state||viewState(),arrival,approximate);layerUi();updateTerrainControls();return true;
 }
 const status=scanStatus;
 return travelTransaction.run(async signal=>{
  const info=await mapJson(base+'open',{signal,timeout:90000});
  if(info.Id!==def.Id||info.Generation!==appliedGeneration||root!==worldUI.root)
   throw Error('The world belongs to a different scan. Reopen the map.');
  const travel={api:base,def,state,arrival,approximate,info};
  if(def.Id===1&&parkedOverworld&&info.SnapshotId===value(parkedOverworld.fixture,'snapshotId','SnapshotId')){
   return {...parkedOverworld,travel,borrowed:true};
  }
  const held=interiorRecall.find(def.Id,info.SnapshotId,quality);
  if(held){
   const [manifests,latest]=await Promise.all([
    WorldAssetSystem.requestManifests(signal,base),mapJson('api/status',{signal})]);
   signal.throwIfAborted();
   if(!sameScanGeneration(status,latest)||['failed','cancelling','cancelled'].includes(value(latest,'state','State')))
    throw Error('Replacement scan changed, failed or was cancelled.');
   if(held===interiorRecall.find(def.Id,info.SnapshotId,quality)&&held.assets.matchesManifests(manifests)){
    // The transaction owns the detached view from here, including the
    // microtask between resolving prepare and committing the replacement.
    interiorRecall.clear(held.assets);
    return {...held,travel,borrowed:true,reserveStatus:latest};
   }
  }
  signal.throwIfAborted();
  interiorRecall.clear();
  return prepareReplacement(status,signal,travel);
 },next=>commitReplacement(next,status),disposeReplacement);
}
let directoryData=null,directoryTimer=null,directoryFailures=0;
function retryDirectory(){
 clearTimeout(directoryTimer);directoryTimer=null;
 directoryFailures=0;discoverWorlds();
}
async function discoverWorlds(){
 if(!mapReady||!assetSystem?.ready||mapClosed||terrainSystem?.indoor||
    session.state!=='connected'||directoryRequest||directoryTimer)return;
 const root=value(fixture,'snapshotId','SnapshotId'),generation=appliedGeneration,terrain=terrainSystem;
 const same=()=>!mapClosed&&terrain===terrainSystem&&root===value(fixture,'snapshotId','SnapshotId')&&generation===appliedGeneration;
 if(directoryData&&(directoryData.Root!==root||directoryData.Generation!==generation))directoryData=null;
 if(directoryData&&terrain.voxelInfo&&(!terrain.voxelInfo.Chunks||terrain.voxels))return;
 const controller=directoryRequest=new AbortController();
 if(!worldUI.root)worldUI.toggle.disabled=true;
 try{
  const directory=directoryData||await mapJson('api/worlds',{signal:controller.signal,timeout:45000});
  if(!same())return;
  if(directory.Root!==root||directory.Generation!==generation||directory.Overworld?.Id!==1||
     directory.Overworld?.SnapshotId!==root||!directory.Overworld?.Field||
     !Array.isArray(directory.Worlds)||!directory.Worlds.some(w=>w.Id===1)||!Array.isArray(directory.Portals))
   throw Error('The world list does not match the current scan.');
  if(!directoryData){
   worldUI.attach(directory);
   const title=worldUI.routes(selection);
   if(title)$('selectionName').textContent=title;
   lighting.install(directory.Environment,directory.Root);
   directoryData=directory;
  }
  terrain.voxelInfo=directory.Overworld.Field;
  if(terrain.voxelInfo.Chunks&&!terrain.voxels){
   const mesh=terrain.voxels=new VoxelSurface(THREE,terrain.root,'api/world/'+root+'/1/',directory.Overworld,{...navigation.center,z:0});
   try{await mesh.build(controller.signal)}
   catch(error){mesh.dispose();if(terrain.voxels===mesh)terrain.voxels=null;throw error}
   needsSceneUpdate=true;
  }
  terrain.voxelError='';directoryFailures=0;
  if(same()){
   if(['VOXEL TERRAIN UNAVAILABLE','SAVED WORLD LIST UNAVAILABLE'].includes($('rendererState').textContent))
    $('rendererState').textContent='FULLY VERIFIED · DETAIL STREAMING';
   refreshCoverage();
  }
 }catch(error){
  if(!same()||controller.signal.aborted)return;
  const delay=[400,1300,3800][directoryFailures++];
  if(delay&&session.state==='connected'){
   directoryTimer=setTimeout(()=>{directoryTimer=null;discoverWorlds()},delay);
  }else if(directoryData){
   terrain.voxelError='The saved voxel overlay could not load.';
   $('rendererState').textContent='VOXEL TERRAIN UNAVAILABLE';refreshCoverage();
  }else{
   $('rendererState').textContent='SAVED WORLD LIST UNAVAILABLE';
   worldUI.retryList();
  }
  if(!delay)console.warn('Offline world catalog unavailable',error);
 }finally{
  if(controller===directoryRequest){
   directoryRequest=null;
   if(!same()&&!mapClosed&&!terrainSystem?.indoor)queueMicrotask(retryDirectory);
  }
 }
}
addEventListener('pagehide',e=>{
 if(e.persisted)return;
 mapClosed=true;clearTimeout(directoryTimer);loadController?.abort();directoryRequest?.abort();
 interiorRecall.clear();returnDetail.stop();travelTransaction.dispose();refreshTransaction.dispose();session.dispose?.();
 if(parkedOverworld)disposeReplacement(parkedOverworld);
 parkedOverworld=null;discovery?.dispose();lighting.dispose();resetInitialScene();renderer.dispose();
});

const cellSize=64;
const DROP_ICON_SCALE=1.45;
const DROP_CLUSTER_SENSITIVITY=.1;
const UNIT_ICON_SCALE=1.3;
const STREAMED_ASSET_LAYERS=new Set(['vegetation','rocks','structures','roads','ground']);
function value(o,a,b){return o?.[a]??o?.[b]}
const readoutFormats=new Map();
addEventListener('languagechange',()=>readoutFormats.clear());
function fmt(n,d=1){
 // All telemetry uses the same four precisions, including in the pan loop.
 let f=readoutFormats.get(d);
 if(!f){f=new Intl.NumberFormat(undefined,{maximumFractionDigits:d});readoutFormats.set(d,f)}
 return f.format(Number(n))
}
function scenePos(p){return new THREE.Vector3(+value(p,'x','X'),+value(p,'z','Z'),-+value(p,'y','Y'))}function worldPos(v){return{x:v.x,y:-v.z,z:v.y}}function colorCss(key){return'#'+colors[key].toString(16).padStart(6,'0')}
function normalizeRaidRoster(source){return(source||[]).map(item=>({name:value(item,'name','Name')||'Unknown',uuid:value(item,'uuid','Uuid')||'',quantity:+value(item,'quantity','Quantity')||0}))}
function normalizeRaidPresentation(raw){if(!raw)return null;return{state:value(raw,'state','State')||'UNKNOWN',tier:+value(raw,'tier','Tier')||0,threatValue:+value(raw,'threatValue','ThreatValue')||0,maximumThreatValue:+value(raw,'maximumThreatValue','MaximumThreatValue')||0,plannedEnemyCount:+value(raw,'plannedEnemyCount','PlannedEnemyCount')||0,spawnGroups:+value(raw,'spawnGroups','SpawnGroups')||0,liveRaiderReferences:+value(raw,'liveRaiderReferences','LiveRaiderReferences')||0,trackedCrops:+value(raw,'trackedCrops','TrackedCrops')||0,needsSpawnPoints:!!value(raw,'needsSpawnPoints','NeedsSpawnPoints'),looksStuck:!!value(raw,'looksStuck','LooksStuck'),hasStoredTimeout:!!value(raw,'hasStoredTimeout','HasStoredTimeout'),storedTimeoutSeconds:+value(raw,'storedTimeoutSeconds','StoredTimeoutSeconds')||0,enemies:normalizeRaidRoster(value(raw,'enemies','Enemies')),crops:normalizeRaidRoster(value(raw,'crops','Crops'))}}
function indexEntity(e,target={entities,byId,spatial}){const {entities,byId,spatial}=target;entities.push(e);byId.set(e.stableId,e);const bucket=`${Math.floor(e.position.x/256)},${Math.floor(e.position.y/256)}`;if(!spatial.has(bucket))spatial.set(bucket,[]);spatial.get(bucket).push(e)}
function indexLayerRange(source,start,end,target,key,description,seedIcons){
 for(let i=start;i<end;i++){
  const e=source[i],p=e?.position??e?.Position??{},r=e?.rotation??e?.Rotation??{},s=e?.scale??e?.Scale??{};
  const box=e?.bounds??e?.Bounds,lo=box?.minimum??box?.Minimum,hi=box?.maximum??box?.Maximum;
  const rawDrop=e?.droppedItem??e?.DroppedItem,rawUnit=e?.unit??e?.Unit;
  const rawIcon=(e?.iconRef??e?.IconRef)||'';
  const iconRef=rawIcon.startsWith('seed-icon:')?(seedIcons[rawIcon.slice(10)]||''):rawIcon;
  const position={x:+(p.x??p.X)||0,y:+(p.y??p.Y)||0,z:+(p.z??p.Z)||0};
  const bounds={
   x:Math.max(1,Math.abs((+(hi?.x??hi?.X)||position.x)-(+(lo?.x??lo?.X)||position.x))),
   y:Math.max(1,Math.abs((+(hi?.y??hi?.Y)||position.y)-(+(lo?.y??lo?.Y)||position.y))),
   z:Math.max(1,Math.abs((+(hi?.z??hi?.Z)||position.z)-(+(lo?.z??lo?.Z)||position.z)))
  };
  const droppedItem=rawDrop?{
   quantity:+(rawDrop.quantity??rawDrop.Quantity)||1,valueScore:+(rawDrop.valueScore??rawDrop.ValueScore)||0,
   valueTier:(rawDrop.valueTier??rawDrop.ValueTier)||'',dropType:(rawDrop.dropType??rawDrop.DropType)||'',
   remainingSeconds:+(rawDrop.remainingSeconds??rawDrop.RemainingSeconds)||0,expired:!!(rawDrop.expired??rawDrop.Expired),
   epic:!!(rawDrop.epic??rawDrop.Epic),questItem:!!(rawDrop.questItem??rawDrop.QuestItem),
   limitedLoot:(rawDrop.limitedLoot??rawDrop.LimitedLoot)||''
  }:null;
  const unit=rawUnit?{
   savedYaw:Number.isFinite(rawUnit.savedYaw??rawUnit.SavedYaw)?(rawUnit.savedYaw??rawUnit.SavedYaw):null,
   catalogKey:(rawUnit.catalogKey??rawUnit.CatalogKey)||'unit_unknown',disposition:(rawUnit.disposition??rawUnit.Disposition)||'UNKNOWN',
   threatRank:+(rawUnit.threatRank??rawUnit.ThreatRank)||0,color:(rawUnit.color??rawUnit.Color)||'#9AA6AC',
   markerScale:+(rawUnit.markerScale??rawUnit.MarkerScale)||1,exactPosition:(rawUnit.exactPosition??rawUnit.ExactPosition)!==false,
   catalogSource:(rawUnit.catalogSource??rawUnit.CatalogSource)||'',seedType:(rawUnit.seedType??rawUnit.SeedType)||'',
   seedItemUuid:(rawUnit.seedItemUuid??rawUnit.SeedItemUuid)||'',seedName:(rawUnit.seedName??rawUnit.SeedName)||'',
   seedTypeResolved:(rawUnit.seedTypeResolved??rawUnit.SeedTypeResolved)!==false,
   seedTypeDefaulted:!!(rawUnit.seedTypeDefaulted??rawUnit.SeedTypeDefaulted)
  }:null;
  indexEntity({
   stableId:e?.stableId??e?.StableId,layer:(e?.layer??e?.Layer)||key,name:e?.name??e?.Name,
   family:(e?.family??e?.Family)||key.toUpperCase(),subtype:(e?.subtype??e?.Subtype)||'SNAPSHOT',uuid:(e?.uuid??e?.Uuid)||'',
   position,rotation:{x:+(r.x??r.X)||0,y:+(r.y??r.Y)||0,z:+(r.z??r.Z)||0,w:Number.isFinite(+(r.w??r.W))?+(r.w??r.W):1},
   scale:{x:+(s.x??s.X)||1,y:+(s.y??s.Y)||1,z:+(s.z??s.Z)||1},bounds,
   worldId:+(e?.worldId??e?.WorldId),cellX:+(e?.cellX??e?.CellX),cellY:+(e?.cellY??e?.CellY),
   source:e?.source??e?.Source,confidence:e?.confidence??e?.Confidence,lifecycle:e?.lifecycle??e?.Lifecycle,
   iconRef,assetRef:(e?.assetRef??e?.AssetRef)||'',detailRef:e?.detailRef??e?.DetailRef,
   droppedItem,unit,raid:normalizeRaidPresentation(e?.raid??e?.Raid),beacon:normalizeBeacon(e?.beacon??e?.Beacon),description
  },target);
 }
}
async function buildDataset(snapshot=fixture,target={entities,byId,spatial},counts=null,signal){
 const layers=value(snapshot,'layers','Layers')||[],seedIcons=value(snapshot,'unitSeedIcons','UnitSeedIcons')||{};
 let deadline=performance.now()+3;
 for(const layer of layers){
  const key=value(layer,'key','Key'),def=layerDefs.flatMap(g=>g[1]).find(x=>x[0]===key),source=value(layer,'entities','Entities')||[];
  const description=String(value(layer,'explanation','Explanation')||'Save-derived map record.');
  if(counts)counts.set(key,source.length);else if(def)def[2]=source.length;
  for(let i=0;i<source.length;i+=256){
   // Only the private replacement dataset may yield. Live lookups keep
   // pointing at the previous complete generation up to the commit.
   if(counts&&performance.now()>=deadline){
    await (globalThis.scheduler?.yield?.()??new Promise(resolve=>setTimeout(resolve,0)));
    signal?.throwIfAborted();deadline=performance.now()+3;
   }
   indexLayerRange(source,i,Math.min(i+256,source.length),target,key,description,seedIcons);
  }
 }
}
async function addTerrain(signal){terrainSystem=new TerrainSystem(THREE,mapGroup,message=>$('progressiveState').textContent=message);await terrainSystem.build(fixture,world,{signal});signal?.throwIfAborted();waterSystem?.dispose?.();waterSystem=new WaterRenderSystem(THREE,message=>$('progressiveState').textContent=message);waterSystem.terrain=terrainSystem;await waterSystem.initialize({signal});signal?.throwIfAborted();dropSystem?.dispose?.();dropSystem=new DroppedItemSystem(THREE,mapGroup,terrainSystem,message=>$('progressiveState').textContent=message);unitSystem?.dispose?.();unitSystem=new UnitSystem(THREE,mapGroup,terrainSystem,message=>{$('progressiveState').textContent=message;needsSceneUpdate=true});raidSystem?.dispose?.();raidSystem=new RaidSystem(THREE,mapGroup,terrainSystem,message=>$('progressiveState').textContent=message);markerSystem?.dispose();markerSystem=new NavigationMarkerSystem(THREE,mapGroup,terrainSystem);const terrainDef=layerDefs[0][1][0];terrainDef[1]=terrainSystem.sampled?'Game Terrain':terrainSystem.exact?'Coarse Terrain':'Schematic Terrain';terrainDef[2]=terrainSystem.exact?terrainSystem.cells.length:1;updateTerrainControls()}
async function addWorldAssets(signal){
 assetSystem=new WorldAssetSystem(THREE,mapGroup,terrainSystem,message=>$('progressiveState').textContent=message,waterSystem);
 terrainSystem.decodePool=waterSystem.decodePool=assetSystem.decodePool;
 if(value(scanStatus,'assetIndexReady','AssetIndexReady')===false)return;
 await assetSystem.initialize({signal});signal?.throwIfAborted();
 if(assetSystem.ready){
  particleSystem=new ParticleSystem(THREE,mapGroup,assetSystem);
  try{await particleSystem.initialize({signal})}catch(error){signal?.throwIfAborted();particleSystem.error=error.message;particleSystem.stats.errors++}
 }
}
function geometryFor(key){if(key==='raids')return new THREE.OctahedronGeometry(10,0);if(key==='vegetation')return new THREE.ConeGeometry(5,13,quality==='LOW'?4:7);if(key==='rocks')return new THREE.DodecahedronGeometry(5,0);if(key==='structures'||key==='creations'||key==='voxel')return new THREE.BoxGeometry(key==='voxel'?13:key==='structures'?9:11,key==='voxel'?2:key==='structures'?7:6,key==='voxel'?13:key==='structures'?9:11);if(key==='roads'||key==='ground')return new THREE.BoxGeometry(key==='roads'?10:7,.5,key==='roads'?4:7);return new THREE.CylinderGeometry(5,7,9,quality==='LOW'?4:7)}
function buildBatches(target=batches,parent=mapGroup,counts=null){for(const group of layerDefs)for(const [key,,originalCount] of group[1]){const count=counts?.get(key)||originalCount;if(key==='terrain'||key==='portals'||key==='drops'||key==='robots'||key==='raids'||key==='landmarks'||key==='beacons'||STREAMED_ASSET_LAYERS.has(key))continue;const material=new THREE.MeshStandardMaterial({color:colors[key],emissive:new THREE.Color(colors[key]).multiplyScalar(.13),roughness:.58,metalness:.08,transparent:key==='voxel',opacity:key==='voxel'?.72:1});const mesh=new THREE.InstancedMesh(geometryFor(key),material,Math.max(1,count)+8);mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);mesh.count=0;mesh.userData={layer:key,visibleEntities:[]};mesh.frustumCulled=false;target.set(key,mesh);parent.add(mesh)}}
// Rows and their click listeners live with the panel. The layer names and
// counts are mutable at snapshot publication, and particles can arrive later.
let layerPanel=null;
function mountLayerPanel(root){
 const rows=[],fragment=document.createDocumentFragment();
 for(const [group,defs] of layerDefs){
  const box=document.createElement('section'),title=document.createElement('strong');
  box.className='layer-group';title.textContent=group;box.append(title);
  for(const def of defs){
   const key=def[0],button=document.createElement('button');
   button.type='button';button.className='layer-row';button.dataset.layer=key;
   button.style.setProperty('--layer-color',colorCss(key));
   button.innerHTML='<i class="layer-toggle"></i><i class="layer-symbol"></i><span class="layer-name"></span><span class="layer-count"></span>';
   button.addEventListener('click',()=>toggleLayer(key));
   rows.push({def,group,button,name:button.children[2],number:button.children[3]});
   box.append(button);
  }
  fragment.append(box);
 }
 root.replaceChildren(fragment);
 return {root,rows};
}
function indoorLayers(){
 return terrainSystem?.indoor?terrainSystem.extent?.Placements:null;
}
function presetLayers(name){
 if(name==='layout')return ['portals','structures','creations',...(terrainSystem?.extent?.Track?['terrain']:[])];
 const keys=presets[name];
 if(!terrainSystem?.indoor)return keys;
 // The current save owns assembled floors, walls and doors. Applying an
 // activity or clean view should not take away the building underneath.
 return name==='clean'||name==='activity'||name==='landmarks'?[...keys,'creations']:keys;
}
function updatePresetLabels(){
 const placements=indoorLayers();
 const layout=!!(placements&&(placements.structures||placements.creations)&&
  !layerDefs[0][1].some(([key,,count])=>(key==='landmarks'||key==='beacons')&&count));
 const button=document.querySelector('[data-preset="landmarks"],[data-preset="layout"]');
 if(!button)return;
 const id=layout?'layout':'landmarks';
 if(button.dataset.preset!==id){
  button.dataset.preset=id;button.textContent=layout?'LAYOUT':'LANDMARKS';
 }
 if(layout)button.title='Isolate structures, physical creations and exits';
 else button.removeAttribute('title');
}
function layerUi(){
 if(selection&&!visibleLayers.has(selection.layer))clearSelection();
 const root=$('layerGroups');
 if(layerPanel?.root!==root)layerPanel=mountLayerPanel(root);
 const placements=indoorLayers(),effects=particleSystem?.placementCount||0;
 // Retain the original keyboard handoff when a click changes a layer.
 if(root.contains(document.activeElement))document.activeElement.blur();
 for(const row of layerPanel.rows){
  const [key,base,count]=row.def,enabled=visibleLayers.has(key);
  const environment=placements&&row.group==='ENVIRONMENT';
  const n=placements?.[key]||0;
  let total=count,name=base,title='';
  if(environment){
   total=n;
   if(key==='ground'&&effects){
    total+=effects;name=n?'Ground & Effects':'Effects';
    title=fmt(effects,0)+' effect anchors'+(n?' and '+fmt(n,0)+' ground placements':'');
   }else title=fmt(total,0)+' placements across this world';
  }else if(key==='ground')total=Math.max(total,effects);
  if(placements&&key==='creations'&&n){
   title=fmt(n,0)+' physical shapes in '+fmt(count,0)+' saved creations';
   if(!count){name='Physical Shapes';total=n;title='Physical shapes across this world'}
  }
  const known=!!placements&&(key!=='ground'||particleSystem?.ready||!particleSystem);
  const hidden=known&&!debugMode&&key!=='terrain'&&!total&&!n;
  if(row.button.hidden!==hidden)row.button.hidden=hidden;
  if(row.button.title!==title)row.button.title=title;
  if(row.enabled!==enabled){
   row.enabled=enabled;
   row.button.classList.toggle('off',!enabled);
   row.button.setAttribute('aria-pressed',String(enabled));
  }
  if(row.label!==name){row.label=name;row.name.textContent=name}
  if(row.total!==total){row.total=total;row.number.textContent=fmt(total,0)}
 }
 for(const group of root.children)group.hidden=![...group.children].some(b=>b.dataset.layer&&!b.hidden);
 // Search, selection isolation and navigation can enable layers directly.
 // Don't remember a stale preset when returning to this world.
 const active=document.querySelector('[data-preset].active');
 if(active){
  const keys=presetLayers(active.dataset.preset);
  if(keys.length!==visibleLayers.size||keys.some(k=>!visibleLayers.has(k)))active.classList.remove('active');
 }
}
function toggleLayer(key){
 visibleLayers.has(key)?visibleLayers.delete(key):visibleLayers.add(key);
 clearHover();layerUi();needsSceneUpdate=true
}
function applyPreset(name){
 visibleLayers.clear();
 for(const key of presetLayers(name))visibleLayers.add(key);
 clearHover();layerUi();
 document.querySelectorAll('[data-preset]').forEach(b=>b.classList.toggle('active',b.dataset.preset===name));
 needsSceneUpdate=true
}
function viewportBounds(){return navigation.view().bounds}
// Snapshot arrays are immutable after scene publication. Keep contiguous
// ranges in their original layer order, without retaining old generations.
const markerRuns=new WeakMap();
function contributesMarker(key){
 // Ground and scenery draw through the asset system. Drops cluster once
 // across the complete snapshot, independently of this camera rectangle.
 return key!=='terrain'&&key!=='drops'&&!STREAMED_ASSET_LAYERS.has(key);
}
function bucketRuns(list){
 const prior=markerRuns.get(list);
 if(prior?.length===list.length)return prior.runs;
 const runs=[];
 for(let start=0;start<list.length;){
  const layer=list[start].layer;
  let end=start+1;
  while(end<list.length&&list[end].layer===layer)end++;
  if(contributesMarker(layer))runs.push({layer,start,end});
  start=end;
 }
 markerRuns.set(list,{length:list.length,runs});return runs;
}
function candidateEntities(b=viewportBounds()){
 const result=[];
 let enabled=false;
 for(const key of visibleLayers)if(contributesMarker(key)){enabled=true;break}
 if(!enabled)return result;
 const x1=Math.floor(b.x1/256),y1=Math.floor(b.y1/256);
 for(let x=Math.floor(b.x0/256);x<=x1;x++)for(let y=Math.floor(b.y0/256);y<=y1;y++){
  const list=spatial.get(x+','+y);
  if(!list)continue;
  for(const run of bucketRuns(list)){
   if(!visibleLayers.has(run.layer))continue;
   for(let i=run.start;i<run.end;i++){
    const e=list[i],p=e.position;
    if(p.x>=b.x0&&p.x<=b.x1&&p.y>=b.y0&&p.y<=b.y1)result.push(e);
   }
  }
 }
 return result;
}
// Streaming maintenance stays periodic; immutable snapshot markers only rebuild
// when their presentation inputs change or an explicit update is requested.
let entitySceneInputs=null,entitySceneRepresentedIds=null,entitySceneExactFamilies=null,staticInstanceCount=0;
// Snapshot membership is immutable between publications. Camera movement only
// changes clustering/presentation; it must not rescan every saved entity to
// find the same small set of dropped pickups on every frame.
let dropMembershipEntities=null,dropMembershipLength=-1,dropMembershipGeneration=-1,dropMembership=[];
function snapshotDropEntities(){
 if(dropMembershipEntities!==entities||dropMembershipLength!==entities.length||dropMembershipGeneration!==appliedGeneration){
  dropMembershipEntities=entities;dropMembershipLength=entities.length;dropMembershipGeneration=appliedGeneration;
  dropMembership=entities.filter(entity=>entity.layer==='drops');
 }
 return dropMembership;
}
// A nearby particle light changes the program key even on the instanced
// map markers. Warm both light counts and both output targets before the
// first orbit into a lit area. The batcher owns cancellation and loss recovery.
// The overview can last for seconds before the first close cell arrives.
// Compile recurring variants using the same factories, without live geometry,
// atlas, image fetches or published placeholders. Hold one program reference
// per variant until the corresponding batcher retires.
function initialShaderInputs(owner,terrain=terrainSystem,water=waterSystem){
 const result=[];
 // Three includes position and normal presence in its program key, and
 // null (not undefined) denotes no instance colors or morph texture.
 const flat=new THREE.BufferGeometry().setAttribute('position',new THREE.Float32BufferAttribute(3,3));
 const geometry=flat.clone().setAttribute('normal',new THREE.Float32BufferAttribute(3,3));
 const add=(material,flags={})=>{if(material)result.push({material,geometry,...flags})};
 const instance={isInstancedMesh:true,instanceColor:null,morphTexture:null};
 add(particleMaterial(THREE,{}),{geometry:flat,isolated:true});
 // A native mesh emitter has normals and a different shader from the
 // instanced billboard. The loading outline has two sided and paired forms.
 add(meshEffectMaterial(THREE,{}));
 // This additive front-face shader is shared across the shafts of light.
 // Keep a reference between cells when the last visible beam is released.
 add(meshEffectMaterial(THREE,{},true));
 for(const paired of [false,true])add(createProxyOutline(THREE,paired),{geometry:flat});
 add(new THREE.MeshBasicMaterial({transparent:true,side:THREE.DoubleSide,toneMapped:false}),instance);
 // Keep the postprocess variants out of the lit world compilation.
 const [down,up,composite]=bloomShaderInputs(THREE);
 add(down,{geometry:flat,isolated:true,postprocess:true});
 add(up,{geometry:flat,isolated:true,postprocess:true});
 add(composite,{geometry:flat,screen:true,postprocess:true});
 for(const material of terrain?.shaderInputs?.()||[])add(material,material.uniforms.uCellVertices?{geometry:flat}:{});
 add(bakedWaterMaterial(THREE,terrain,{kind:'WATER'}),instance);
 const inside=!!terrain?.indoor,placements=terrain?.extent?.Placements;
 if(water?.createMaterial)add(water.createMaterial({},true),{...instance,landing:inside&&!!placements?.ground});
 if(inside&&placements?.ground&&terrain.exact)add(water.poolMaterial({}),{...instance,landing:true});
 const map=new THREE.Texture();
 add(markerMaterial(THREE,map),{...instance,screen:true,preview:true});
 if(renderer.getContext().getExtension('WEBGL_multi_draw')){
  for(const decal of [true,false]){
   add(detailFaceMaterial(THREE,{alphaTest:decal?.035:0,map,opacity:decal?1:.25,
    polygonOffset:decal,polygonOffsetFactor:decal?-2:0,polygonOffsetUnits:decal?-2:0}),
    {geometry:flat,isBatchedMesh:true,_colorsTexture:map});
  }
 }
 for(const use of [null,map]){
  add(new THREE.SpriteMaterial({map:use,transparent:true,depthTest:false,depthWrite:false}),{isSprite:true,geometry:flat,screen:true,preview:true});
  add(new THREE.MeshBasicMaterial({map:use,transparent:true,toneMapped:false,depthTest:false,depthWrite:false}),{...instance,screen:true});
 }
 add(new THREE.MeshBasicMaterial({map,transparent:true,toneMapped:false,alphaTest:.015,depthTest:false,depthWrite:false}),{...instance,screen:true});
 add(new THREE.LineBasicMaterial({transparent:true,depthWrite:false,toneMapped:false}),{isLine:true,geometry:flat});
 for(const surface of [false,true])add(new THREE.MeshBasicMaterial({fog:false,transparent:surface,side:surface?THREE.DoubleSide:THREE.FrontSide}),{...instance,landing:inside});
 if(inside&&(placements?.creations||placements?.loose)){
  const instanceColor=new THREE.InstancedBufferAttribute(new Float32Array(3),3);
  add(new THREE.MeshBasicMaterial({fog:false}),{...instance,instanceColor,landing:true});
 }
 owner.initialInputs=result;
 return result;
}
function warmSnapshotMarkers(){
 const owner=assetSystem?.renderBatcher;
 if(!owner?.warmup||!assetSystem.ready||!owner.warmContext||
    owner.markerWarmSet===batches&&owner.warmEpoch===owner.markerWarmEpoch)return;
 owner.markerWarmSet=batches;owner.markerWarmEpoch=owner.warmEpoch;
 if(THREE.REVISION==='185'&&renderer.getContext?.().getExtension('KHR_parallel_shader_compile')){
  const templates=owner.initialInputs||initialShaderInputs(owner);
  owner.warmup(templates.filter(t=>!t.postprocess));
  owner.warmup(templates.filter(t=>t.isolated),{isolated:true});
  // During bloom, icons and landmarks draw in a separate unlit scene.
  owner.warmup(templates.filter(t=>t.screen),{isolated:true,screen:true});
 }
 owner.warmup([...batches.values()]);
}
function sameEntitySceneSet(previous,current){if(!previous||previous.size!==current.size)return false;for(const value of current)if(!previous.has(value))return false;return true}
// The saved cars occupy only a few pixels when a long ride is framed.
// Anchor this shortcut at the real position. Jump uses the same view stack
// as the section menu and never synthesizes an entity or a portal.
function updateTrainJump(t){
 const button=$('trainJump');
 if(!t?.indoor||t.def.Kind!=='arena'||!t.overview||!visibleLayers.has('structures')||
    !t.contains(t.overview.z)||!$('worldWork').hidden){
  if(!button.hidden)button.hidden=true;
  return;
 }
 const point=scenePos(t.overview),w=viewport.clientWidth,h=viewport.clientHeight;
 const scale=camera.isPerspectiveCamera?
    -point.clone().applyMatrix4(camera.matrixWorldInverse).z*2/(camera.projectionMatrix.elements[5]*h):
    navigation.worldPerPixel();
 point.project(camera);
 const x=Math.round((1+point.x)*w*.5),y=Math.round((1-point.y)*h*.5);
 const top=viewport.classList.contains('tight-controls')?146:108;
 const show=scale>=1&&point.z>=-1&&point.z<=1&&x>=62&&x<=w-62&&y>=top&&y<h-46;
 if(show)button.style.transform='translate('+x+'px,'+y+'px) translate(-50%,-42px)';
 if(button.hidden===show)button.hidden=!show;
}
function updateScene(force=false){
 if(lighting.sync(terrainSystem,waterSystem,camera,reducedMotion)){needsSceneUpdate=true;sceneCapture.invalidate()}
 const now=performance.now();if(!force&&!needsSceneUpdate&&now-lastCull<120)return;const requestedEntityUpdate=force||needsSceneUpdate;lastCull=now;needsSceneUpdate=false;const view=navigation.view(),bounds=view.bounds,terrainVisible=visibleLayers.has('terrain');terrainSystem?.setVisible(terrainVisible,bounds,zoom,view);waterSystem?.setView?.({zoom,quality,visible:terrainSystem?.indoor?visibleLayers.has('ground'):terrainVisible,reducedMotion});assetSystem?.update(bounds,zoom,quality,visibleLayers,{reducedMotion,view,renderer,scene,camera,cameraRevision:navigation.revision});assetSystem?.setTerrainDetailBlend?.(terrainSystem?.closeBlend?.()||0);
 if(!terrainSystem?.indoor&&terrainSystem?.voxels?.water)
  terrainSystem.voxels.setBaked(!!terrainSystem.basemapReady&&!assetSystem?.detailedWaterVisible());
 warmSnapshotMarkers();
 particleSystem?.update(bounds,zoom,quality,visibleLayers,{camera,worldPerPixel:navigation.worldPerPixel(),reducedMotion,time:lighting.state?.time??.5,focus:view.perspective?navigation.target:null,section:terrainSystem?.indoor?terrainSystem:null});
 const captureKey=[navigation.revision,appliedGeneration,terrainSystem?.voxels?.revision,terrainSystem?.closeProfileRevision,terrainSystem?.closeBlend?.(),assetSystem?.renderBatcher?.revision,assetSystem?.stats?.placements,assetSystem?.stats?.textureLoads,assetSystem?.stats?.materialLoads,...visibleLayers].join("|");if(captureKey!==captureInputs){captureInputs=captureKey;sceneCapture.invalidate()}
 const representedCreationIds=assetSystem?.representedPhysicalCreationIds?.()||new Set(),exactFamilies=new Set(layerDefs.flatMap(group=>group[1]).map(layer=>layer[0]).filter(layer=>assetSystem?.hasExactFamily?.(layer))),represented=e=>e.layer==='creations'?representedCreationIds.has(String(e.stableId||'').toLowerCase()):exactFamilies.has(e.layer)&&(e.layer!=='loose'||e.assetRef==='EXACT_PHYSICAL'),assetOverviewSuppressed=assetSystem?assetSystem.isOverviewSuppressed():zoom<2.5;
 const worldPerPixel=navigation.worldPerPixel(),markerView={camera,viewportHeight:viewport.clientHeight},inputs=[navigation.mode,navigation.revision,bounds.x0,bounds.x1,bounds.y0,bounds.y1,zoom,worldPerPixel,quality,reducedMotion,appliedGeneration,selectionRevision,entities,spatial,batches,terrainSystem,terrainSystem?.closeProfileRevision??0,assetSystem,dropSystem,unitSystem,raidSystem,markerSystem,assetOverviewSuppressed,...visibleLayers];
 const rebuildEntities=requestedEntityUpdate||!entitySceneInputs||inputs.length!==entitySceneInputs.length||inputs.some((value,index)=>value!==entitySceneInputs[index])||!sameEntitySceneSet(entitySceneRepresentedIds,representedCreationIds)||!sameEntitySceneSet(entitySceneExactFamilies,exactFamilies);
 updateTrainJump(terrainSystem);
 if(rebuildEntities){
 const section=terrainSystem?.indoor&&terrainSystem.section!=='Full'?terrainSystem:null;
 const accepts=e=>!section||section.contains(e.position.z);
 const allowed=e=>e.assetRef!=='NONVISUAL'&&accepts(e)&&!represented(e);
 const candidates=candidateEntities(bounds).filter(allowed),rawDrops=visibleLayers.has('drops')?snapshotDropEntities().filter(allowed):[],rawUnits=visibleLayers.has('robots')?nearbyUnitCandidates(spatial,camera,candidates.filter(e=>e.layer==='robots'&&e.unit)):[],rawRaids=visibleLayers.has('raids')?candidates.filter(e=>e.layer==='raids'):[],renderList=candidates.filter(e=>e.layer!=='drops'&&e.layer!=='robots'&&e.layer!=='raids'&&!isNavigationMarker(e)&&!STREAMED_ASSET_LAYERS.has(e.layer)&&!(assetOverviewSuppressed&&(e.layer==='creations'||e.layer==='loose')));clusterCount=0;
 for(const mesh of batches.values()){mesh.count=0;mesh.userData.visibleEntities=[]}
 for(const e of renderList){
  const mesh=batches.get(e.layer);if(!mesh||mesh.count>=mesh.instanceMatrix.count)continue;const p=scenePos(e.position);dummy.position.set(p.x,camera.isPerspectiveCamera?p.y:Math.max(5,p.y+7),p.z);if(camera.isPerspectiveCamera)dummy.quaternion.copy(camera.quaternion);else dummy.rotation.set(-Math.PI/2,0,0);dummy.scale.setScalar(1);dummy.updateMatrix();mesh.setMatrixAt(mesh.count,dummy.matrix);mesh.userData.visibleEntities[mesh.count]=e;mesh.count++
 }
 const allDropMarkers=dropSystem?.cluster?.(rawDrops,{snapshot:dropMembership,zoom,worldPerPixel,sensitivity:DROP_CLUSTER_SENSITIVITY,iconScale:DROP_ICON_SCALE})||rawDrops,dropPadding=worldPerPixel*36*DROP_ICON_SCALE,dropped=allDropMarkers.filter(e=>e.position.x>=bounds.x0-dropPadding&&e.position.x<=bounds.x1+dropPadding&&e.position.y>=bounds.y0-dropPadding&&e.position.y<=bounds.y1+dropPadding);dropSystem?.update(dropped,{visible:visibleLayers.has('drops'),zoom,quality,reducedMotion,worldPerPixel,iconScale:DROP_ICON_SCALE,...markerView});clusterCount+=(dropSystem?.diagnostics?.().clusters||0);
 unitSystem?.update(section?rawUnits.filter(accepts):rawUnits,{publication:appliedGeneration,visible:visibleLayers.has('robots'),portrait:portrait.wanted,assets:assetSystem,renderer,zoom,quality,reducedMotion,worldPerPixel,iconScale:UNIT_ICON_SCALE,...markerView});
 raidSystem?.update(rawRaids,{visible:visibleLayers.has('raids'),zoom,quality,reducedMotion,worldPerPixel,...markerView});clusterCount+=(raidSystem?.diagnostics?.().clusters||0);
 markerSystem?.update(candidates.filter(isNavigationMarker),{worldPerPixel,zoom,...markerView});
 if(isNavigationMarker(hover)&&!markerSystem?.isPickable(hover.stableId)){hover=null;markerSystem?.setHovered('');$('mapTooltip').hidden=true}
 staticInstanceCount=0;for(const[key,mesh]of batches){mesh.visible=visibleLayers.has(key)&&mesh.count>0;mesh.instanceMatrix.needsUpdate=true;if(mesh.visible)staticInstanceCount+=mesh.count}
 entitySceneInputs=inputs;entitySceneRepresentedIds=representedCreationIds;entitySceneExactFamilies=exactFamilies;
 }
 // Streaming can change counts without changing static entity representation.
 visibleInstanceCount=staticInstanceCount;const assetCount=assetSystem?.hasVisibleFrame?.(bounds)?(assetSystem?.presentCount?.()||0):0,dropCount=dropSystem?.presentCount?.()||0,unitCount=unitSystem?.presentCount?.()||0,raidCount=raidSystem?.presentCount?.()||0;visibleInstanceCount+=assetCount+dropCount+unitCount+raidCount+(markerSystem?.presentCount()||0);setReadout($('visibleCount'),fmt(visibleInstanceCount,0));setReadout($('progressiveState'),`${fmt(visibleInstanceCount,0)} OBJECTS · ${fmt(clusterCount,0)} CLUSTERS · ${fmt(terrainSystem?.chunkCount||0,0)} ${terrainSystem?.chunkLabel||'TERRAIN CHUNKS'}`);$('emptyState').hidden=visibleInstanceCount!==0||visibleLayers.has('terrain')
}
function resize(force=false){
 const w=Math.max(1,viewport.clientWidth),h=Math.max(1,viewport.clientHeight),ratio=Math.min(devicePixelRatio||1,quality==='HIGH'?2:quality==='BALANCED'?1.5:1);
 const resized=w!==lastWidth||h!==lastHeight,scaled=ratio!==lastRatio;
 if(!force&&!resized&&!scaled)return;
 // setPixelRatio itself calls setSize. A focus or zoom change only needs to
 // refresh the camera and must not clear/reallocate the drawing buffer.
 if(scaled)renderer.setPixelRatio(ratio);
 if(resized){
  renderer.setSize(w,h,false);
  viewport.classList.toggle('tight-controls',w<486);
 }
 lastWidth=w;lastHeight=h;lastRatio=ratio;
 navigation.resize(w,h,zoom);camera=navigation.camera;updateScale();needsSceneUpdate=true
}
function groundAt(clientX,clientY){return pointerContext({clientX,clientY}).ground()}
function navigationChanged(){camera=navigation.camera;zoom=navigation.zoom;needsSceneUpdate=true;clearHover();waterSystem?.noteInteraction?.(performance.now());updateScale();updateSelectionDistance();updateCameraControls()}
const clearance=new CameraClearance(THREE);
function toggleClearance(){
 if(navigation.mode!=='3d')return;
 navigation.clearance=navigation.clearance?null:
  (target,eye)=>clearance.limit(target,eye,assetSystem,terrainSystem,visibleLayers,selection);
 controlsMode=null;navigation.sync();navigationChanged();viewport.focus();
}
function setCameraMode(mode){endDrag();if(!navigation.setMode(mode))return;clearHover();navigationChanged();viewport.focus()}
// Keep readouts live without replacing identical text nodes and forcing
// a fresh layout on every pointer event, resize or camera tick.
function setReadout(element,value){if(element.textContent!==value)element.textContent=value}
let controlsMode=null;
function updateCameraControls(){
 const orbit=navigation.mode==='3d',heading=(Math.round(navigation.heading*180/Math.PI)%360+360)%360;
 setReadout($('telemetryHeading'),orbit?`${heading}° · TILT ${Math.round(navigation.elevation*180/Math.PI)}°`:'NORTH · 0°');
 $('compass').querySelector('i').style.transform=`rotate(${-heading}deg)`;
 $('viewAvoid').classList.toggle('limited',navigation.constrained);
 if(controlsMode===navigation.mode)return;
 $('viewAvoid').hidden=!orbit;$('viewAvoid').setAttribute('aria-pressed',String(!!navigation.clearance));
 controlsMode=navigation.mode;
 $('viewMap').setAttribute('aria-pressed',String(!orbit));$('view3d').setAttribute('aria-pressed',String(orbit));
 $('compass').title=orbit?'Reset heading north (N)':'Frame world (N)';
 $('controlsHint').textContent=orbit?'DRAG ORBIT · RIGHT / SHIFT-DRAG PAN · WHEEL ZOOM · DOUBLE-CLICK FOCUS · Q/E ROTATE · R/T TILT · F FRAME · N NORTH · HOME WORLD':'DRAG PAN · WHEEL ZOOM · DOUBLE-CLICK FOCUS · ARROWS MOVE · +/− ZOOM · F FRAME · N NORTH · ESC CLEAR';
 const place=value(world,'name','Name')||'Overworld';
 viewport.setAttribute('aria-label',orbit?'Interactive 3D '+place+', orbit and inspect':'Interactive '+place+' map')
}
function zoomAt(clientX,clientY,factor){const rect=canvas.getBoundingClientRect();dropSystem?.noteZoomActivity?.(performance.now());navigation.zoomAt((clientX-rect.left)/rect.width*2-1,1-(clientY-rect.top)/rect.height*2,factor);navigationChanged()}
function frameWorld(){
 if(terrainSystem?.indoor){
  const {home,extent:v}=terrainSystem,aspect=viewport.clientWidth/Math.max(viewport.clientHeight,1);
  navigation.setCenter(home.x,home.y);
  zoom=navigation.clampZoom(8400/Math.max(12,v.YMax-v.YMin,(v.XMax-v.XMin)/aspect)/1.04);
  resize(true);navigationChanged();return;
 }
 const map=terrainSystem?.basemap,b=value(world,'bounds','Bounds')||{},minX=map?.worldMinX??finiteBound(v=>value(b,v[0],v[1]),['xMin','XMin'])*cellSize,maxX=map?.worldMaxX??(finiteBound(v=>value(b,v[0],v[1]),['xMax','XMax'])+1)*cellSize,minY=map?.worldMinY??finiteBound(v=>value(b,v[0],v[1]),['yMin','YMin'])*cellSize,maxY=map?.worldMaxY??(finiteBound(v=>value(b,v[0],v[1]),['yMax','YMax'])+1)*cellSize,aspect=Math.max(1,viewport.clientWidth)/Math.max(1,viewport.clientHeight),halfSpan=Math.max((maxY-minY)/2,(maxX-minX)/(2*aspect))*1.045;navigation.setWorld({x0:minX,x1:maxX,y0:minY,y1:maxY});navigation.setCenter((minX+maxX)/2,(minY+maxY)/2);const now=performance.now();dropSystem?.noteZoomActivity?.(now);waterSystem?.noteInteraction?.(now);zoom=clampMapZoom(4200/Math.max(1,halfSpan));resize(true);needsSceneUpdate=true}
function finiteBound(read,names){const n=+read(names);return Number.isFinite(n)?n:0}
function portalLanding(e){
 return e?.layer==='portals'&&terrainSystem?.indoor?terrainSystem.landing(e.position,e.stableId):null;
}
function focusEntity(e,close=true,visibleHit=false){if(!e)return;
 // A wall may cross the active cut while its saved centre is above it.
 // Inspect that visible surface in place. Focus and search can still move
 // the cut deliberately, and the inspector keeps the original coordinates.
 const inspectHere=visibleHit&&!close&&terrainSystem?.indoor&&e.layer!=='portals'&&
  !e.clusterMembers?.length&&!terrainSystem.contains(e.position.z);
 const landing=portalLanding(e);
 if(!inspectHere&&terrainSystem?.indoor&&(close||!terrainSystem.contains(e.position.z))&&terrainSystem.reveal(e.position,false,landing)){worldUI.section(terrainSystem);updateTerrainControls()}
 const members=e.clusterMembers;if(members&&members.length>1){navigation.setCenter(e.position.x,e.position.y,e.position.z);zoom=Math.min(MAX_ZOOM,e.layer==='drops'?dropSystem.nextSplitZoom(e):e.layer==='raids'?raidSystem.nextSplitZoom(e):Math.max(1.65,zoom*2.4));dropSystem?.setHovered?.('');unitSystem?.setHovered?.('');raidSystem?.setHovered?.('');markerSystem?.setHovered('');dropSystem?.resetCycle?.();resize(true);needsSceneUpdate=true;return}const target=members?.[0]||e;selection=target;dropSystem?.setSelected?.(target.layer==='drops'?target.stableId:'');unitSystem?.setSelected?.(target.layer==='robots'?target.stableId:'');raidSystem?.setSelected?.(target.layer==='raids'?target.stableId:'');if(close&&navigation.mode==='3d'){const framing=assetSystem?.frameForEntity?.(target)||target;navigation.frame(landing?terrainSystem.sight(framing.position,landing):framing.position,framing.bounds);zoom=navigation.zoom}else if(!inspectHere&&(navigation.mode==='map'||close))navigation.setCenter(target.position.x,target.position.y,target.position.z);if(close&&navigation.mode==='map')zoom=Math.max(zoom,target.layer==='drops'?24:target.layer==='robots'?8:target.layer==='raids'?7:3.4);resize(true);showSelection(target)}
async function showSelection(e){
 const routeTitle=worldUI.routes(e);
 if(e.layer==='portals'&&!$('worldRoutes').hidden){
  document.querySelector('[data-tab="overview"]').click();
  document.querySelector('[data-panel="overview"]').scrollTop=0;
 }
 portrait.select(e);if(innerWidth<=820){closeNarrowDrawer('layerRail');$('inspector').classList.add('narrow-open');syncDrawers()}const detailSnapshot=fixture;selectionRevision++;selection=e;markerSystem?.setSelected(isNavigationMarker(e)?e.stableId:'');$('inspectorEmpty').hidden=true;$('inspectorContent').hidden=false;$('selectionName').textContent=routeTitle||e.name;$('selectionType').textContent=(e.family||e.layer).replaceAll('_',' ');const dropState=e.layer==='drops'?droppedItemState(e):null,unitInfo=e.layer==='robots'?unitTooltip(e):null,raidInfo=e.layer==='raids'?raidTooltip(e):null,swatch=dropState?`#${dropState.color.toString(16).padStart(6,'0')}`:unitInfo?(unitData(e).color||colorCss('robots')):raidInfo?`#${raidInfo.color.toString(16).padStart(6,'0')}`:isNavigationMarker(e)?markerColor(e):colorCss(e.layer);$('selectionState').textContent=dropState?`${e.lifecycle} · ${dropState.key} ITEM ICON`:unitInfo?`OFFLINE SNAPSHOT · ${unitInfo.disposition} · ${unitInfo.threat} THREAT`:raidInfo?`OFFLINE RAID · ${raidInfo.state} · TIER ${raidInfo.tier}`:`${e.lifecycle} · ${e.confidence}`;$('selectionSwatch').style.background=swatch;$('selectionSwatch').style.color=swatch;$('detailWorld').textContent=value(world,'name','Name')||'Overworld';$('detailCell').textContent=`${e.cellX}, ${e.cellY}`;$('detailSource').textContent=e.source;$('detailConfidence').textContent=e.confidence;$('detailPosition').textContent=`${fmt(e.position.x)}, ${fmt(e.position.y)}, ${fmt(e.position.z)}`;$('detailRotation').textContent=`${fmt(e.rotation.x,3)}, ${fmt(e.rotation.y,3)}, ${fmt(e.rotation.z,3)}, ${fmt(e.rotation.w,3)}`;$('detailBounds').textContent=`${fmt(e.bounds.x)}, ${fmt(e.bounds.y)}, ${fmt(e.bounds.z)}`;$('detailStableId').textContent=e.stableId;$('detailLifecycle').textContent=e.lifecycle;$('detailDescription').textContent=unitInfo?`${unitInfo.title} is a saved offline position, not live game telemetry. ${unitInfo.exact?'Its payload position passed the authoritative cell check.':'Its exact payload position was unavailable, so the cell centre is approximate.'}`:raidInfo?`${raidInfo.state} tier ${raidInfo.tier} raid with ${raidInfo.plannedEnemyCount.toLocaleString()} planned robots across ${raidInfo.spawnGroups.toLocaleString()} stored spawn groups. This is offline saved state, not live telemetry.`:e.description;if(unitInfo)$('detailDescription').textContent+=' Nearby models use the installed default appearance. '+(Number.isFinite(e.unit?.savedYaw)?'Facing comes from the saved unit.':'Facing is unknown. Models face a neutral direction.');updateSelectionDistance();renderInspection(e.terrainFacts?{detail:{fields:e.terrainFacts}}:{},inspectOptions());if(e.layer==='terrain')return;
 try{const data=await mapJson(`${api}discovery/inspect?id=${encodeURIComponent(e.stableId)}`);if(selection!==e||fixture!==detailSnapshot||value(data,'snapshotId','SnapshotId')!==value(fixture,'snapshotId','SnapshotId'))return;
 const detail=value(data,'detail','Detail');if(detail)$('detailDescription').textContent=value(detail,'summary','Summary')||e.description;
 renderInspection(data,inspectOptions());
 }catch{if(selection===e&&fixture===detailSnapshot)$('inspectionNote').textContent='Details are unavailable while the save is being verified. Select again to retry.'}
}

function clearSelection(){worldUI.routes(null);selectionRevision++;selection=null;portrait.select(null);dropSystem?.setSelected?.('');unitSystem?.setSelected?.('');raidSystem?.setSelected?.('');markerSystem?.setSelected('');$('inspectorEmpty').hidden=false;$('inspectorContent').hidden=true;$('selectionName').textContent='NOTHING SELECTED'}function updateSelectionDistance(){if(!selection)return;const dx=selection.position.x-navigation.center.x,dy=selection.position.y-navigation.center.y;setReadout($('detailDistance'),`${fmt(Math.hypot(dx,dy))} M`)}
function tooltipText(parent,text,className=''){const element=document.createElement('span');if(className)element.className=className;element.textContent=text;parent.append(element);return element}
let tooltipEntity=null,tooltipOverlapCount=0,pendingHover=null;
function positionMapTooltip(tooltip,event,rect){tooltip.style.left=`${Math.max(8,Math.min(rect.width-270,event.clientX-rect.left+14))}px`;tooltip.style.top=`${Math.max(8,event.clientY-rect.top-12)}px`}
function showMapTooltip(e,event,rect,overlapCount=0){
 const tooltip=$('mapTooltip');
 // Snapshot entities are immutable. Moving within the same hit target only
 // changes its tooltip position, not its text/images or DOM ownership.
 if(tooltipEntity===e&&tooltipOverlapCount===overlapCount&&!tooltip.hidden){positionMapTooltip(tooltip,event,rect);return}
 tooltipEntity=e;tooltipOverlapCount=overlapCount;tooltip.replaceChildren();tooltip.className='map-tooltip';
 if(e.layer==='drops'){
  const info=droppedItemTooltip(e),head=document.createElement('div');tooltip.classList.add('drop-tooltip');head.className='drop-tooltip-head';const iconSources=(info.clustered?(e.fanMembers||[]).map(item=>item.iconRef):[info.iconRef]).filter(Boolean).slice(0,3);if(iconSources.length){const iconStack=document.createElement('div');iconStack.className=`drop-tooltip-icon-stack${info.clustered?' pile':' single'}`;for(const source of iconSources){const icon=document.createElement('img');icon.className='drop-tooltip-icon';icon.alt='';icon.src=source;iconStack.append(icon)}head.append(iconStack)}const heading=document.createElement('div'),title=document.createElement('strong');title.textContent=info.title;heading.append(title);tooltipText(heading,info.clustered?`${info.stacks.toLocaleString()} STACKS · ${info.quantity.toLocaleString()} TOTAL ITEMS`:`×${info.quantity.toLocaleString()} · ${info.state}`,'drop-tooltip-primary');head.append(heading);tooltip.append(head);if(info.clustered){tooltipText(tooltip,`${info.distinctTypes.toLocaleString()} ITEM TYPE${info.distinctTypes===1?'':'S'} · ${info.state}`,'drop-tooltip-meta');if(info.previewNames.length)tooltipText(tooltip,`${info.previewNames.join(' · ')}${info.additionalTypes?` · +${info.additionalTypes} MORE`:''}`,'drop-tooltip-preview')}tooltipText(tooltip,`${info.expiry} · CELL ${info.cellX}, ${info.cellY}`,'drop-tooltip-meta');if(overlapCount>1)tooltipText(tooltip,`${overlapCount.toLocaleString()} OVERLAPPING ITEMS · CLICK AGAIN TO CYCLE`,'drop-tooltip-cycle');
 }else if(e.layer==='robots'){
  const info=unitTooltip(e),data=unitData(e),head=document.createElement('div'),identity=document.createElement('div');
  tooltip.classList.add('unit-tooltip');
  head.className='unit-tooltip-head';
  if(info.iconRef){
   // Keep the rim and glow outside the portrait's alpha mask.
   const frame=document.createElement('div'),icon=document.createElement('img');
   frame.className='unit-tooltip-icon';
   icon.alt='';
   icon.src=info.iconRef;
   frame.append(icon);
   head.append(frame);
  }else{
   const fallback=document.createElement('i');
   fallback.className='unit-tooltip-fallback';
   fallback.style.background=data.color||colorCss('robots');
   fallback.textContent=info.disposition==='HOSTILE'?'!':'•';
   head.append(fallback);
  }
  const title=document.createElement('strong');
  title.textContent=info.title;
  identity.append(title);
  tooltipText(identity,`${info.disposition} · ${info.threat} THREAT`,'unit-tooltip-primary');
  head.append(identity);
  tooltip.append(head);
  if(info.carries)tooltipText(tooltip,info.carries,'unit-tooltip-primary');
  if(info.seedName&&!info.seedTypeResolved)tooltipText(tooltip,'SEED TYPE UNRESOLVED · TOMATO FALLBACK','unit-tooltip-warning');
  tooltipText(tooltip,`${info.exact?'EXACT SAVED POSITION':'APPROXIMATE CELL POSITION'} · CELL ${info.cellX}, ${info.cellY}`,'unit-tooltip-meta');
  tooltipText(tooltip,`UUID ${info.uuid}`,'unit-tooltip-uuid');
  tooltipText(tooltip,'OFFLINE SAVED STATE · NOT LIVE','unit-tooltip-warning');
 }else if(e.layer==='raids'){
  const info=raidTooltip(e),head=document.createElement('div'),identity=document.createElement('div'),emblem=document.createElement('i'),glyph={FARMBOT:'F',TAPEBOT:'T',HAYBOT:'H',TOTEBOT:'O',UNKNOWN:'!'}[info.enemyKind]||'!';tooltip.classList.add('raid-tooltip');head.className='raid-tooltip-head';emblem.className=`raid-tooltip-emblem ${info.clustered?'cluster':''}`;emblem.style.setProperty('--raid-color',`#${info.color.toString(16).padStart(6,'0')}`);emblem.textContent=info.clustered?'◆':glyph;head.append(emblem);const title=document.createElement('strong');title.textContent=info.title;identity.append(title);tooltipText(identity,`${info.state} · TIER ${info.tier} · ${info.threat}`,'raid-tooltip-primary');head.append(identity);tooltip.append(head);tooltipText(tooltip,`${info.plannedEnemyCount.toLocaleString()} PLANNED ROBOTS · ${info.spawnGroups.toLocaleString()} SPAWN GROUPS`,'raid-tooltip-roster');if(info.dominantQuantity>0)tooltipText(tooltip,`${info.dominantEnemy.toUpperCase()} LEAD · ×${info.dominantQuantity.toLocaleString()}`,'raid-tooltip-roster');if(info.liveRaiders>0)tooltipText(tooltip,`${info.liveRaiders.toLocaleString()} LIVE RAIDERS REFERENCED`,'raid-tooltip-danger');if(info.cropNames.length)tooltipText(tooltip,`TARGETS · ${info.cropNames.join(' · ')}`,'raid-tooltip-meta');if(info.hasStoredTimeout)tooltipText(tooltip,`STORED TIMEOUT · ${info.storedTimeoutSeconds.toLocaleString()} SECONDS`,'raid-tooltip-meta');if(info.looksStuck)tooltipText(tooltip,'POSSIBLY STUCK RAID RECORD','raid-tooltip-danger');tooltipText(tooltip,`${info.clustered?'APPROXIMATE CENTER':'DECODED RAID CENTER'} · CELL ${info.cellX}, ${info.cellY}`,'raid-tooltip-meta');tooltipText(tooltip,info.clustered?'CLICK TO SEPARATE RAID SITES':'OFFLINE SAVED STATE · NOT LIVE','raid-tooltip-warning');
 }else{const title=document.createElement('strong');title.textContent=e.name;tooltip.append(title);tooltipText(tooltip,e.clusterMembers?`${e.clusterMembers.length.toLocaleString()} clustered objects`:`${e.family} · CELL ${e.cellX}, ${e.cellY}`)}
 tooltip.hidden=false;positionMapTooltip(tooltip,event,rect);
}
function pointerContext(event){
 const rect=canvas.getBoundingClientRect(),nx=(event.clientX-rect.left)/rect.width*2-1,ny=1-(event.clientY-rect.top)/rect.height*2;
 let sampled=false,ground=null,voxel;
 function surface(){
  if(!sampled){ground=navigation.groundAt(nx,ny);sampled=true}
  return ground;
 }
 return{rect,voxel(){
   if(voxel===undefined){
    voxel=null;
    if(terrainSystem?.voxels&&visibleLayers.has('terrain')){
     const ray=navigation.ray(nx,ny);
     voxel=terrainSystem.voxels.intersect(ray);
     // The surface and voxel sets can overlap in a surface world. A
     // diagnostic voxel below visible ground must not win cursor or click.
     if(voxel&&!terrainSystem.indoor&&surface()&&ground.distanceTo(ray.origin)+.015<voxel.distance)voxel=null;
    }
   }
   return voxel;
  },ground(){return this.voxel()?.point||surface()}};
}
function queueHover(event){pendingHover={clientX:event.clientX,clientY:event.clientY}}
function flushHover(){
 if(!pendingHover||drag)return;const event=pendingHover;pendingHover=null;
 const context=pointerContext(event);updateCursor(event,context);pick(event,true,context);
}
function pick(event,hovering=false,context=null){
 if(!hovering)pendingHover=null;
 context??=pointerContext(event);const rect=context.rect;
 pointer.x=(event.clientX-rect.left)/rect.width*2-1;
 pointer.y=-((event.clientY-rect.top)/rect.height*2-1);
 raycaster.setFromCamera(pointer,camera);
 // These overlays already have explicit precedence over world geometry.
 // Resolve in that order, avoiding thousands of lower-priority mesh tests
 // when the pointer is over a marker, pickup, unit or raid.
 const markerEntity=markerSystem?.entityAt(raycaster.intersectObjects(markerSystem?.pickables()||[],false));
 let e=markerEntity,dropHits=[],dropInfo={top:null,count:0};
 if(!e){dropHits=raycaster.intersectObjects(dropSystem?.pickables()||[],false);dropInfo=dropSystem?.hitInfo?.(dropHits)||dropInfo;e=dropInfo.top}
 if(!e)e=unitSystem?.entityAt?.(raycaster.intersectObjects(unitSystem?.pickables()||[],false)[0]);
 if(!e)e=raidSystem?.entityAt?.(raycaster.intersectObjects(raidSystem?.pickables()||[],false)[0]);
 const voxelHit=!e&&visibleLayers.has('terrain')?context.voxel?.():null;
 if(!e){
  const summaryMeshes=[...batches.values()].filter(m=>m.visible&&(!hovering||hasMapTooltip({layer:m.userData.layer},debugMode))),assetMeshes=assetSystem?.pickables({hovering,debugMode,ray:raycaster.ray})||[],objectHits=assetSystem?.rayHits(raycaster,[...assetMeshes,...summaryMeshes])??raycaster.intersectObjects(summaryMeshes,false);
  if(terrainSystem?.indoor){
   const distance=voxelHit?.distance??Infinity;
   for(let i=objectHits.length-1;i>=0;i--)if(!terrainSystem.contains(objectHits[i].point.y)||objectHits[i].distance>distance+.04)objectHits.splice(i,1);
  }else if(navigation.mode==='3d'&&visibleLayers.has('terrain')){const ground=context.ground();if(ground){const distance=ground.distanceTo(raycaster.ray.origin)+.3;for(let i=objectHits.length-1;i>=0;i--)if(objectHits[i].distance>distance)objectHits.splice(i,1)}}
  if(voxelHit){
   // Deferred water must not become the fallback over a visible voxel.
   // Opaque water and surfaces nearer the camera keep their normal order.
   for(let i=objectHits.length-1;i>=0;i--){
    const h=objectHits[i];
    if(h.distance>voxelHit.distance+.04||h.object?.userData?.assetLiquidPickThrough)objectHits.splice(i,1);
   }
  }
  e=firstMapEntityHit(objectHits,hit=>assetSystem?.entityAt(hit),hovering,debugMode,terrainSystem?.indoor);
 }
 if(!hovering&&!markerEntity&&dropHits.length)e=dropSystem.cycleHit(dropHits,{x:event.clientX-rect.left,y:event.clientY-rect.top,zoom,now:performance.now()});
 else if(!hovering)dropSystem?.resetCycle?.();
 // Terrain has a permanent coordinate readout and a click inspector. It must
 // not become a replacement tooltip unless debug mode explicitly enables it.
 if((!hovering||debugMode)&&!e&&terrainSystem?.exact&&visibleLayers.has('terrain')){
  if(voxelHit)e=terrainSystem.voxels.describe(voxelHit);
  else if(!terrainSystem.indoor){
   const hit=context.ground(),p=hit&&worldPos(hit),cell=p&&terrainSystem.cellAt(p.x,p.y);
   if(cell)e=terrainSystem.describe(cell);
  }
 }
 if(hovering){
  hover=hasMapTooltip(e,debugMode)?e:null;
  dropSystem?.setHovered?.(hover?.layer==='drops'?hover.stableId:'');
  unitSystem?.setHovered?.(hover?.layer==='robots'?hover.stableId:'');
  raidSystem?.setHovered?.(hover?.layer==='raids'?hover.stableId:'');
  markerSystem?.setHovered(isNavigationMarker(hover)?hover.stableId:'');
  if(hover)showMapTooltip(hover,event,rect,zoom>=DROP_FORCE_DECLUSTER_ZOOM?dropInfo.count:0);
  else $('mapTooltip').hidden=true;
 }else if(e)focusEntity(e,false,true);
}
function updateCursor(event,context=null){const hit=(context||pointerContext(event)).ground();if(!hit){setReadout($('cursorCoordinates'),'—');setReadout($('cursorCell'),'—');return}const p=worldPos(hit);if(!terrainSystem?.indoor&&!terrainSystem?.voxels)p.z=terrainSystem?.heightAt(p.x,p.y)||0;setReadout($('cursorCoordinates'),`${fmt(p.x)}, ${fmt(p.y)}, ${fmt(p.z)}`);setReadout($('cursorCell'),`${Math.floor(p.x/cellSize)}, ${Math.floor(p.y/cellSize)}`)}
function updateScale(){const per=navigation.worldPerPixel(),meters=per*76;const choices=[1,2,5,10,20,50,100,200,500,1000,2000];const chosen=choices.reduce((a,b)=>Math.abs(b-meters)<Math.abs(a-meters)?b:a);setReadout($('scaleBar').querySelector('span'),chosen>=1000?`${chosen/1000} KM`:`${chosen} M`);setReadout($('telemetryScale'),`1 PX ≈ ${fmt(per,2)} M${navigation.mode==='3d'?' AT FOCUS':''}`)}
function updateTerrainControls(){if(!terrainSystem)return;const button=$('cameraMode');
 if(terrainSystem.indoor){
  button.textContent=terrainSystem.section.toUpperCase();button.disabled=false;
  button.title='Choose a vertical view or jump to a lift or structure height.';
  button.setAttribute('aria-haspopup','dialog');button.setAttribute('aria-expanded','false');
  button.setAttribute('aria-controls','sectionMenu');
  button.setAttribute('aria-pressed',String(terrainSystem.section!=='Full'));return;
 }
 for(const key of ['aria-haspopup','aria-expanded','aria-controls'])button.removeAttribute(key);
 button.title='Cycle Game Map, Topographic, and Terrain Debug views';
 button.textContent=terrainSystem.mode;button.disabled=!terrainSystem.exact;button.setAttribute('aria-pressed',String(terrainSystem.exact))}
function activateSearchHit(hit){
 const raw=value(hit,'entity','Entity'),placement=value(hit,'placement','Placement');
 const e=raw?byId.get(value(raw,'stableId','StableId')):placement&&assetSystem?.entityForPlacement(assetSystem.normalizePlacement(placement));
 if(!e){$('rendererState').textContent='SELECTION CHANGED · SEARCH AGAIN';return}
 if(terrainSystem?.indoor&&terrainSystem.reveal(e.position,true,portalLanding(e))){worldUI.section(terrainSystem);updateTerrainControls()}
 visibleLayers.add(e.layer);layerUi();focusEntity(e,false);
 const span=Math.max(e.bounds.x,e.bounds.y,4),aspect=Math.max(.25,viewport.clientWidth/Math.max(1,viewport.clientHeight));
 if(navigation.mode==='3d'){const stop=portalLanding(e);navigation.frame(stop?terrainSystem.sight(e.position,stop):e.position,e.bounds);zoom=navigation.zoom}else zoom=clampMapZoom(8400/Math.max(96,span*1.5/Math.min(1,aspect)));resize(true);needsSceneUpdate=true;
}
function inspectOptions(){return{onNavigate:activateSearchHit,onSearch:q=>{discovery.input.value=q;discovery.filter.value='All';discovery.scope='All';discovery.input.focus();discovery.queue()},embedded:!!window.ScrapLabMapHost?.embedded,onTool:(tool,key)=>{
 if(!selection)return;window.ScrapLabMapHost?.openTool(tool,{snapshotId:value(fixture,'snapshotId','SnapshotId'),worldId:value(world,'id','Id'),creationKey:key||'',cellX:selection.cellX,cellY:selection.cellY});
}}}
function buildSearch(){window.addEventListener('scraplab-host-message',event=>{const d=event.detail;if((d?.type||d?.Type)==='toolStatus')$('inspectionNote').textContent=(d.payload||d.Payload)?.Message||''});discovery=new MapDiscovery({
 api:()=>api,snapshot:()=>value(fixture,'snapshotId','SnapshotId'),center:()=>navigation.center,
 hasCell:(x,y)=>!!terrainSystem?.byCell.has(`${x},${y}`),hidden:layer=>!visibleLayers.has(layer),activate:activateSearchHit,focusMap:()=>viewport.focus(),
 coordinates:item=>{const cell=terrainSystem?.byCell.get(`${item.cellX},${item.cellY}`);if(!cell)return;
  visibleLayers.add('terrain');layerUi();
  if(item.z!=null&&terrainSystem?.indoor){terrainSystem.reveal(item,true);worldUI.section(terrainSystem);updateTerrainControls()}
  const e=terrainSystem.describe(cell);
  if(item.kind!=='cell'){
   e.position={x:item.x,y:item.y,z:item.z??terrainSystem.heightAt(item.x,item.y)};
   e.name='MAP POSITION';e.bounds={x:1,y:1,z:1};
  }
  focusEntity(e,false);navigation.setCenter(item.x,item.y,item.z);
  zoom=clampMapZoom(item.kind==='cell'?8400/(96/Math.min(1,viewport.clientWidth/Math.max(1,viewport.clientHeight))):96);resize(true);needsSceneUpdate=true;
  $('rendererState').textContent=item.kind==='cell'?`CELL ${item.cellX}, ${item.cellY}`:`POSITION ${item.x}, ${item.y}${item.z==null?'':`, ${item.z}`} M`;
 }
})}
function mapLinkBusy(state,message){$('mapLinkState').textContent=state;$('mapLinkMessage').textContent=message;$('mapLinkCompatibility').textContent='WORKING';$('mapLinkLamp').className='busy';$('mapLinkProgress').style.width='72%';$('mapLinkAction').disabled=true;$('mapLinkAction').textContent='APPLYING UPDATE';$('mapLink').classList.add('busy')}
function renderMapLinkStatus(status){const success=value(status,'success','Success')!==false,installed=!!value(status,'installed','Installed'),needs=!!value(status,'needsUpdate','NeedsUpdate'),can=!!value(status,'canInstall','CanInstall'),state=String(value(status,'state','State')||'MAP LINK STATUS'),error=String(value(status,'error','Error')||''),message=String(value(status,'message','Message')||error||'Map Link status is unavailable.'),compat=String(value(status,'compatibilityState','CompatibilityState')||state),action=$('mapLinkAction'),lamp=$('mapLinkLamp');$('mapLinkState').textContent=state;$('mapLinkMessage').textContent=message;$('mapLinkCompatibility').textContent=compat;$('mapLink').classList.remove('busy','exact');lamp.className='';if(!success){lamp.className='error';action.disabled=true;action.textContent='STATUS UNAVAILABLE';$('mapLinkProgress').style.width='0';return}if(installed&&!needs){lamp.className='exact';$('mapLink').classList.add('exact');$('mapLinkProgress').style.width='100%'}else if(needs){lamp.className='ready';$('mapLinkProgress').style.width='58%'}else{$('mapLinkProgress').style.width='18%'}if(!window.ScrapLabMapHost?.embedded){action.disabled=true;action.textContent='OPEN IN SCRAPLAB APP'}else if(!can){action.disabled=true;action.textContent='CLOSE SCRAP MECHANIC'}else if(needs){action.disabled=false;action.textContent='APPLY MAP LINK UPDATE'}else if(!installed){action.disabled=false;action.textContent='INSTALL MAP LINK'}else{action.disabled=true;action.textContent='MAP LINK V6 INSTALLED'}}
async function refreshMapLinkStatus(){mapLinkBusy('CHECKING MAP LINK','Reading the installed command runtime without changing it.');try{const response=await fetch('api/map-link/status',{cache:'no-store'});if(!response.ok)throw new Error(`Map Link status failed (${response.status})`);renderMapLinkStatus(await response.json())}catch(error){renderMapLinkStatus({Success:false,State:'STATUS UNAVAILABLE',Error:error?.message||String(error)})}}
function openMapLink(){$('mapLinkModal').hidden=false;$('mapLinkCloseX').focus();refreshMapLinkStatus()}
function closeMapLink(){$('mapLinkModal').hidden=true;$('mapLink').focus()}
function setDebugMode(enabled){
 debugMode=!!enabled;perfVisible=debugMode;
 if(terrainSystem?.indoor&&mapReady)layerUi();
 $('perfOverlay').hidden=!debugMode;
 const emblem=$('desktopWindowEmblem');
 emblem.setAttribute('aria-pressed',String(debugMode));
 emblem.title=debugMode?'Disable debug mode (F3)':'Enable debug mode (F3)';
 emblem.setAttribute('aria-label',emblem.title);
 hover=null;$('mapTooltip').hidden=true;
 dropSystem?.setHovered?.('');unitSystem?.setHovered?.('');raidSystem?.setHovered?.('');markerSystem?.setHovered('');
}
function closeNarrowDrawer(id){
 $(id).classList.remove('narrow-open');
 $(id==='layerRail'?'collapseLayers':'collapseInspector').textContent=id==='layerRail'?'›':'‹';
}
function syncDrawers(){
 const narrow=innerWidth<=820;
 for(const [id,toggle,left,right] of [['layerRail','collapseLayers','‹','›'],['inspector','collapseInspector','›','‹']]){
  const panel=$(id);
  if(!narrow)panel.classList.remove('narrow-open');
  const open=narrow?panel.classList.contains('narrow-open'):!panel.classList.contains('collapsed');
  const button=$(toggle);setReadout(button,open?left:right);
  button.setAttribute('aria-expanded',String(open));
  button.setAttribute('aria-label',(open?'Collapse ':'Expand ')+(id==='layerRail'?'layer rail':'selection inspector'));
 }
}
function toggleSidePanel(id,shellClass){
 const panel=$(id);if(innerWidth<=820){
  const open=panel.classList.toggle('narrow-open');
  if(open)closeNarrowDrawer(id==='layerRail'?'inspector':'layerRail');
 }
 else{const closed=panel.classList.toggle('collapsed');$('mapShell').classList.toggle(shellClass,closed)}syncDrawers();resize();
}
function wireUi(){
 $('trainJump').addEventListener('click',()=>{
  if(terrainSystem?.def?.Kind==='arena'&&terrainSystem.overview&&$('worldWork').hidden)worldUI.jump({start:true});
 });
 $('desktopWindowEmblem').addEventListener('click',()=>setDebugMode(!debugMode));document.querySelectorAll('[data-preset]').forEach(b=>b.addEventListener('click',()=>applyPreset(b.dataset.preset)));$('collapseLayers').addEventListener('click',()=>{toggleSidePanel('layerRail','layers-collapsed')});$('collapseInspector').addEventListener('click',()=>{toggleSidePanel('inspector','inspector-collapsed')});$('compass').addEventListener('click',()=>{if(navigation.mode==='3d'){navigation.resetHeading();navigationChanged()}else frameWorld()});$('viewMap').addEventListener('click',()=>setCameraMode('map'));$('view3d').addEventListener('click',()=>setCameraMode('3d'));$('viewAvoid').addEventListener('click',toggleClearance);$('cameraMode').addEventListener('click',()=>{if(terrainSystem?.indoor){worldUI.levels.open(terrainSystem);return}if(!terrainSystem?.exact)return;terrainSystem.cycleMode();updateTerrainControls();needsSceneUpdate=true});$('focusSelection').addEventListener('click',()=>focusEntity(selection));$('isolateLayer').addEventListener('click',()=>{if(!selection)return;visibleLayers.clear();visibleLayers.add('terrain');visibleLayers.add(selection.layer);layerUi();needsSceneUpdate=true});$('copyCoordinates').addEventListener('click',async()=>{if(!selection)return;const text=`${selection.position.x.toFixed(2)}, ${selection.position.y.toFixed(2)}, ${selection.position.z.toFixed(2)}`;try{await navigator.clipboard.writeText(text)}catch{const area=document.createElement('textarea');area.value=text;document.body.append(area);area.select();document.execCommand('copy');area.remove()}$('copyCoordinates').textContent='COPIED';setTimeout(()=>$('copyCoordinates').textContent='COPY XYZ',900)});document.querySelectorAll('.inspector-tabs button').forEach(b=>b.addEventListener('click',()=>{document.querySelectorAll('.inspector-tabs button').forEach(x=>x.classList.toggle('active',x===b));document.querySelectorAll('.tab-panel').forEach(x=>x.classList.toggle('active',x.dataset.panel===b.dataset.tab))}));$('qualityButton').addEventListener('click',()=>{interiorRecall.clear();quality=quality==='HIGH'?'BALANCED':quality==='BALANCED'?'LOW':'HIGH';$('qualityButton').textContent=quality;renderer.shadowMap.enabled=quality==='HIGH';resize();for(const mesh of batches.values()){mesh.geometry.dispose();mesh.geometry=geometryFor(mesh.userData.layer)}needsSceneUpdate=true});$('retryLoad').addEventListener('click',()=>{loadingStopped=false;load()});$('cancelScan').addEventListener('click',()=>{if(window.ScrapLabMapHost?.embedded){window.ScrapLabMapHost.cancelScan();$('cancelScan').disabled=true;$('cancelScan').textContent='CANCELLING'}else{loadingStopped=true;loadController?.abort();$('retryLoad').disabled=true;$('loadingState').hidden=true;$('errorState').hidden=false;$('errorTitle').textContent='LOADING PAUSED IN THIS TAB';$('errorText').textContent='The shared scan continues in ScrapLab. Retry to resume loading this map.'}});$('mapLink').addEventListener('click',openMapLink);$('mapLinkClose').addEventListener('click',closeMapLink);$('mapLinkCloseX').addEventListener('click',closeMapLink);$('mapLinkModal').addEventListener('click',event=>{if(event.target===$('mapLinkModal'))closeMapLink()});$('mapLinkAction').addEventListener('click',()=>{if(!window.ScrapLabMapHost?.installMapLink()){renderMapLinkStatus({Success:false,State:'SCRAPLAB APP REQUIRED',Error:'Open this map inside ScrapLab to install Map Link.'});return}mapLinkBusy('APPLYING MAP LINK UPDATE','Approve the Windows administrator prompt to install the owned v6 runtime.')});window.addEventListener('scraplab-host-message',event=>{const detail=event.detail||{},type=detail.type||detail.Type,payload=detail.payload||detail.Payload||{};if(type==='mapLinkBusy')mapLinkBusy(value(payload,'state','State')||'APPLYING MAP LINK UPDATE',value(payload,'message','Message')||'Waiting for the patch helper.');else if(type==='mapLinkStatus')renderMapLinkStatus(payload)});$('worldLab').addEventListener('click',()=>window.ScrapLabMapHost?.closeMap());$('worldLabText').addEventListener('click',()=>window.ScrapLabMapHost?.closeMap());buildSearch();refreshMapLinkStatus()}
function clearHover(){pendingHover=null;tooltipEntity=null;hover=null;$('mapTooltip').hidden=true;dropSystem?.setHovered?.('');unitSystem?.setHovered?.('');raidSystem?.setHovered?.('');markerSystem?.setHovered('');dropSystem?.resetCycle?.()}
function endDrag(){if(drag&&canvas.hasPointerCapture?.(drag.id))canvas.releasePointerCapture(drag.id);drag=null;canvas.classList.remove('dragging')}
canvas.addEventListener('contextmenu',e=>e.preventDefault());
canvas.addEventListener('pointerdown',e=>{if(drag||e.button>2)return;e.preventDefault();drag={id:e.pointerId,x:e.clientX,y:e.clientY,startX:e.clientX,startY:e.clientY,moved:false,button:e.button,orbit:navigation.mode==='3d'&&e.button===0&&!e.shiftKey};clearHover();canvas.setPointerCapture(e.pointerId);viewport.focus()});
canvas.addEventListener('pointermove',e=>{if(!drag){queueHover(e);return}if(e.pointerId!==drag.id)return;const dx=e.clientX-drag.x,dy=e.clientY-drag.y;if(!drag.moved&&Math.hypot(e.clientX-drag.startX,e.clientY-drag.startY)<4)return;drag.moved=true;canvas.classList.add('dragging');if(drag.orbit)navigation.orbitBy(dx,dy);else navigation.panPixels(dx,dy);drag.x=e.clientX;drag.y=e.clientY;navigationChanged()});
canvas.addEventListener('pointerup',e=>{if(!drag||e.pointerId!==drag.id)return;const clicked=!drag.moved&&drag.button===0;endDrag();if(clicked)pick(e,false)});
canvas.addEventListener('pointercancel',endDrag);canvas.addEventListener('lostpointercapture',()=>{drag=null;canvas.classList.remove('dragging')});addEventListener('blur',endDrag);
canvas.addEventListener('pointerleave',clearHover);
canvas.addEventListener('dblclick',e=>{if(e.button!==0)return;if(zoom>=DROP_FORCE_DECLUSTER_ZOOM){const rect=canvas.getBoundingClientRect();pointer.set((e.clientX-rect.left)/rect.width*2-1,1-(e.clientY-rect.top)/rect.height*2);raycaster.setFromCamera(pointer,camera);if((dropSystem?.hitInfo?.(raycaster.intersectObjects(dropSystem?.pickables?.()||[],false)).count||0)>1){e.preventDefault();return}}if(navigation.mode==='3d'&&selection&&selection.layer!=='terrain'){focusEntity(selection);return}const p=groundAt(e.clientX,e.clientY);if(!p)return;navigation.setCenter(p.x,-p.z,selection?.family==='VOXEL TERRAIN'?p.y:null);zoom=navigation.clampZoom(zoom*1.65);resize(true);navigationChanged()});
canvas.addEventListener('wheel',e=>{e.preventDefault();const delta=e.deltaY*(e.deltaMode===1?16:e.deltaMode===2?viewport.clientHeight:1);zoomAt(e.clientX,e.clientY,Math.exp(-Math.max(-600,Math.min(600,delta))*.0011))},{passive:false});
addEventListener('keydown',e=>{
 if($('browserSession').open)return;if(!$('mapLinkModal').hidden){if(e.key==='Escape'){e.preventDefault();closeMapLink()}return}
 if(e.altKey&&e.key==='ArrowLeft'&&worldUI.history.length){e.preventDefault();worldUI.goBack();return}
 if(e.target.matches('input,textarea,select,[contenteditable="true"]')){if(e.key==='Escape')viewport.focus();return}
 if(e.ctrlKey||e.metaKey||e.altKey)return;
 if(e.key==='Escape'&&!$('worldWork').hidden){e.preventDefault();worldUI.cancel();return}
 if(e.key.toLowerCase()==='w'&&!e.repeat&&!worldUI.toggle.disabled){e.preventDefault();worldUI.open();return}
 if(terrainSystem?.indoor&&(e.key==='PageUp'||e.key==='PageDown')){
  e.preventDefault();moveSection(terrainSystem.height+(e.key==='PageUp'?1:-1)*(e.shiftKey?5:1));updateTerrainControls();return;
 }if(e.key==='/'){e.preventDefault();$('searchInput').focus();return}
 const key=e.key.toLowerCase(),step=viewport.clientHeight/10,rect=canvas.getBoundingClientRect();
 if(e.key==='ArrowLeft')navigation.panPixels(step,0);else if(e.key==='ArrowRight')navigation.panPixels(-step,0);else if(e.key==='ArrowUp')navigation.panPixels(0,step);else if(e.key==='ArrowDown')navigation.panPixels(0,-step);
 else if(e.key==='+'||e.key==='=')zoomAt(rect.left+rect.width/2,rect.top+rect.height/2,1.25);
 else if(e.key==='-'||e.key==='_')zoomAt(rect.left+rect.width/2,rect.top+rect.height/2,.8);
 else if(key==='n'){if(navigation.mode==='3d')navigation.resetHeading();else frameWorld()}
 else if(e.key==='Home')frameWorld();else if(key==='f'&&selection)focusEntity(selection);
 else if(navigation.mode==='3d'&&key==='l'&&!lighting.button.hidden){e.preventDefault();if(!e.repeat)lighting.toggle();return}
 else if(navigation.mode==='3d'&&key==='c'){e.preventDefault();if(!e.repeat)toggleClearance();return}
 else if(navigation.mode==='3d'&&(key==='q'||key==='e'))navigation.orbitBy(key==='q'?24:-24,0);
 else if(navigation.mode==='3d'&&(key==='r'||key==='t'))navigation.orbitBy(0,key==='r'?16:-16);
 else if(e.key==='Escape'){
  endDrag();
  if(innerWidth<=820&&document.querySelector('.narrow-open')){
   closeNarrowDrawer('layerRail');closeNarrowDrawer('inspector');syncDrawers();viewport.focus();
  }else clearSelection();
 }
 else if(e.key==='F3'){e.preventDefault();setDebugMode(!debugMode)}else return;e.preventDefault();navigationChanged();
});syncDrawers();addEventListener('resize',()=>{waterSystem?.noteInteraction?.(performance.now());syncDrawers();resize()});
// Retain 45 prior frame timestamps. The current frame supplies the other
// endpoint, so a long pause contributes its full duration to the displayed
// rate. Keep water's original feedback and its chronological summation order.
const frameWindow={times:new Float64Array(45),rates:new Float64Array(45),count:0,next:0};
function updatePerf(now){
 const dt=Math.max(.1,now-lastFrame);lastFrame=now;
 const samples=frameWindow,{times,rates,count,next}=samples;
 const elapsed=count?now-times[count===times.length?next:0]:0;
 const fps=elapsed>0?1000*count/elapsed:null;
 times[next]=now;rates[next]=1000/dt;
 samples.next=(next+1)%times.length;
 samples.count=Math.min(count+1,times.length);
 let feedback=0;
 for(let i=samples.next;i<samples.count;i++)feedback+=rates[i];
 for(let i=0;i<samples.next;i++)feedback+=rates[i];
 waterSystem?.reportFrame?.(feedback/samples.count,now);
 setReadout($('frameRate'),fps===null?'—':Math.round(fps).toString());
 // Hidden diagnostics must not walk every resident chunk and resource each frame.
 // FPS and water's adaptive feedback remain live independently of the overlay.
 if(!perfVisible)return;
 const terrain=terrainSystem?.diagnostics?.()||{},assets=assetSystem?.diagnostics?.()||{},drops=dropSystem?.diagnostics?.()||{},units=unitSystem?.diagnostics?.()||{},water=waterSystem?.diagnostics?.()||{};
 if(perfVisible)$('perfText').textContent=`FPS             ${fps===null?'—':fps.toFixed(1)}\nFRAME           ${dt.toFixed(2)} ms\nDRAW CALLS      ${renderer.info.render.calls}\nTRIANGLES       ${renderer.info.render.triangles.toLocaleString()}\nINSTANCES       ${visibleInstanceCount.toLocaleString()}\nCLUSTERS        ${clusterCount.toLocaleString()}\nENTITIES        ${entities.length.toLocaleString()}\nUNITS           ${(units.visibleUnits||0).toLocaleString()} / ${(units.rawUnits||0).toLocaleString()} · ${units.displayMode||'HIDDEN'}\nUNIT ART        ${(units.installedIconTextures||0).toLocaleString()} GAME · ${(units.fallbackTextures||0).toLocaleString()} FALLBACK\nUNIT BATCHES    ${(units.sharedBatches||0).toLocaleString()} SHARED · NO CLUSTERS\nDROP RAW        ${(drops.rawPickupCount||0).toLocaleString()} PICKUPS\nDROP DISPLAYED  ${(drops.displayedMarkerCount||0).toLocaleString()} MARKERS\nDROP VISIBLE    ${(drops.visibleMarkerCount||0).toLocaleString()} MARKERS\nDROP MARKERS    ${(drops.icons||0).toLocaleString()} ICONS · ${(drops.dots||0).toLocaleString()} DOTS\nDROP CLUSTERS   ${(drops.clusters||0).toLocaleString()} · LARGEST ${(drops.largestCluster||0).toLocaleString()}\nDROP ENVELOPE   ${fmt(drops.maxClusterRadiusPixels||0,1)} PX R · ${fmt(drops.maxClusterDiameterPixels||0,1)} PX D\nDROP BRIDGES    ${(drops.rejectedBridgeMerges||0).toLocaleString()} REJECTED\nDROP OVERLAP    ${(drops.overlapCycleCandidateCount||0).toLocaleString()} CANDIDATES\nDROP DECLUSTER  ${drops.forcedDecluster?'FORCED 128+':drops.lod||'HIDDEN'}\nDROP CACHE      ${(drops.cachedIconTextures||0).toLocaleString()} ICONS · ${(drops.cachedDotTextures||0).toLocaleString()} DOTS\nWORLD ASSETS    ${(assets.placements||0).toLocaleString()} · ${assets.detail||'SUMMARY'}\nASSET RECEIVED  ${(assets.receivedPlacements||0).toLocaleString()} / ${(assets.expectedPlacements||0).toLocaleString()}\nASSET PRESENT   ${(assets.placements||0).toLocaleString()} · ${(assets.submergedCulled||0).toLocaleString()} SUBMERGED\nASSET EXACT     ${(assets.exactPlacements||0).toLocaleString()} · ${(assets.fallbackPlacements||0).toLocaleString()} SAFE PROXIES\nASSET CHUNKS    ${(assets.completeChunks||0).toLocaleString()} COMPLETE · ${(assets.fetchingChunks||0).toLocaleString()} FETCHING\nASSET DETAIL    ${(assets.refiningChunks||0).toLocaleString()} REFINING · ${(assets.failedChunks||0).toLocaleString()} SAFE FALLBACK\nASSET CACHE     ${(assets.cachedChunks||0).toLocaleString()} CHUNKS · ${(assets.chunkEvictions||0).toLocaleString()} EVICTED\nASSET RESOURCES ${(assets.referencedModels||0).toLocaleString()} MODELS · ${(assets.referencedTextures||0).toLocaleString()} TEXTURES\nASSET INVARIANTS ${(assets.invariantFailures||0).toLocaleString()} FAILED\nASSET DEFINITIONS ${(assets.definitions||0).toLocaleString()}\nTERRAIN CHUNKS  ${(terrain.terrainChunks||0).toLocaleString()}\nSURFACE PROFILES ${(terrain.surfaceProfiles||0).toLocaleString()}\nSAMPLE GRID     ${terrain.surfaceResolution||0} × ${terrain.surfaceResolution||0}\nGAME MATERIALS  ${(terrain.gameMaterialLayers||0).toLocaleString()}\nTILE INSTANCES  ${(terrain.tileInstances||0).toLocaleString()}\nTERRAIN MODE    ${terrain.mode||'SCHEMATIC'}\nFRONT FACE      ${terrain.frontFace||'UNKNOWN'}\nSPATIAL BUCKETS ${spatial.size.toLocaleString()}\nPARTICLES       ${particleSystem?.stats.slots||0} SPRITES · ${particleSystem?.stats.draws||0} DRAW\nPARTICLE STATE  ${particleSystem?.error||"READY"}\nDOM NODES       ${document.getElementsByTagName('*').length}\nPIXEL RATIO     ${renderer.getPixelRatio().toFixed(1)}\nQUALITY         ${quality}\nREDUCED MOTION  ${reducedMotion?'YES':'NO'}`
 if(perfVisible){const raidStats=raidSystem?.diagnostics?.()||{};$('perfText').textContent=$('perfText').textContent.replace(`${(assets.submergedCulled||0).toLocaleString()} SUBMERGED`,`${(assets.submergedRetained||0).toLocaleString()} SUBMERGED RETAINED`);$('perfText').textContent+=`\nWATER MODE      ${water.mode||'BAKED'} · ${(water.visibleSurfaces||0).toLocaleString()} SURFACES\nWATER MATERIALS ${(water.installedTextureCount||0).toLocaleString()} / ${(water.installedTextureCatalogCount||0).toLocaleString()} INSTALLED\nWATER CAPTURE   ${water.refractionTargetWidth||0} × ${water.refractionTargetHeight||0} · ${(water.captureCount||0).toLocaleString()} FRAMES\nWATER ADAPT     ${water.performanceResolutionBackoff?'REDUCED CAPTURE':water.targetFailures?'TRANSLUCENT FALLBACK':'STABLE'}\nRAIDS           ${(raidStats.displayedMarkers||0).toLocaleString()} / ${(raidStats.rawRaids||0).toLocaleString()} · ${raidStats.displayMode||'HIDDEN'}\nRAID CLUSTERS   ${(raidStats.clusters||0).toLocaleString()} · LARGEST ${(raidStats.largestCluster||0).toLocaleString()}\nRAID ART        ${(raidStats.beaconTextures||0).toLocaleString()} SHARED BEACONS`}
 if(perfVisible){const m=units.models||{};$('perfText').textContent+=`\nUNIT MODELS     ${m.instances||0} INSTANCES · ${m.draws||0} DRAWS\nUNIT MEMORY     ${((m.textureBytes||0)/1048576).toFixed(1)} MiB TEX · ${((m.geometryBytes||0)/1048576).toFixed(1)} MiB GEO\nUNIT LOADING    ${m.active||0} ACTIVE · ${m.pending||0} QUEUED\nUNIT FALLBACK   ${m.failures?.length||0} FAILED · ${m.overBudget||0} OVER CAP`;}
}
Object.defineProperty(window,'__SCRAPLAB_UNIT_MODEL_DIAGNOSTICS__',{get:()=>unitSystem?.models?.diagnostics()||null});
Object.defineProperty(window,'__SCRAPLAB_PARTICLE_BLOOM_DIAGNOSTICS__',{get:()=>particleBloom.diagnostics()});
let cameraTerrain=null,cameraTerrainRevision=-1;
let clearanceInputs='',nextClearanceCheck=0;
function refreshCameraTerrain(now){
 if(navigation.mode!=='3d'||!terrainSystem)return;
 const revision=!terrainSystem.indoor&&terrainSystem.voxels?
  terrainSystem.closeProfileRevision+':'+(visibleLayers.has('terrain')?terrainSystem.voxels.revision:-1):
  terrainSystem.closeProfileRevision;
 let dirty=cameraTerrain!==terrainSystem||cameraTerrainRevision!==revision;
 if(navigation.clearance&&(dirty||now>=nextClearanceCheck)){
  const key=[terrainSystem.voxels?.revision,assetSystem?.renderBatcher?.revision,assetSystem?.modelVisibilityRevision,
   assetSystem?.streamingActive,assetSystem?.visibilityAlpha>.95,selection?.stableId,...visibleLayers].join('|');
  dirty||=key!==clearanceInputs;
  clearanceInputs=key;nextClearanceCheck=now+100;
 }
 if(!dirty)return;
 cameraTerrain=terrainSystem;cameraTerrainRevision=revision;
 navigation.sync();navigationChanged();
}
function animate(now){
 if(mapClosed)return;resize();terrainSystem?.voxels?.update();
 const voxel=terrainSystem?.voxels;
 if(voxel&&(voxel.reportedError||'')!==voxel.error){voxel.reportedError=voxel.error;refreshCoverage()}
 refreshCameraTerrain(now);updateScene();
 if(dropSystem?.animate?.(now,reducedMotion))needsSceneUpdate=true;
 unitSystem?.animate?.(now,reducedMotion);
 if(portrait.wanted)portrait.tick(unitSystem?.models,now);
 if(unitCaptureRevision!==unitSystem?.models?.revision){unitCaptureRevision=unitSystem?.models?.revision;sceneCapture.invalidate()}
 raidSystem?.animate?.(now,reducedMotion);assetSystem?.animate?.(now,reducedMotion);particleSystem?.animate(now,reducedMotion);particleSystem?.setEnvironment(sun);
 const lamps=particleSystem?.effects;
 copySurfaceLights(terrainSystem?.surfaceLights,lamps,camera.isPerspectiveCamera);
 copySurfaceLights(voxel?.paint?.surfaceLights,lamps,camera.isPerspectiveCamera);
 if(lighting.film)lighting.prepareSun(renderer,particleBloom,quality,camera,assetSystem,now);
 const draw=()=>particleBloom.render(renderer,scene,camera,particleSystem,()=>sceneCapture.render(renderer,scene,camera,waterSystem,particleSystem,now,unitSystem?.models),{quality,now,film:lighting.film,overlays:[dropSystem?.root,unitSystem?.iconRoot,unitSystem?.blipRoot,unitSystem?.pickRoot,raidSystem?.root,markerSystem?.root]});
 const batcher=assetSystem?.renderBatcher;
 if(batcher){
  const projected=()=>renderProxyShapes(assetSystem,camera,()=>renderProjectedDecals(assetSystem,draw,camera));
  batcher.render(renderer,scene,camera,()=>terrainSystem?.renderCloseCells?terrainSystem.renderCloseCells(camera,batcher,projected):projected());
 }else draw();
 lighting.report(particleBloom);
 assetSystem?.textureReadiness?.noteDraws(scene,now);
 flushHover();updatePerf(now);requestAnimationFrame(animate)
}
function connectionChanged(state){
 if(state!=='connected')interiorRecall.clear();
 const connected=state==='connected',notice=sessionNotice(state,mapReady);
 $('sessionNotice').hidden=connected||state==='connecting';$('sessionTitle').textContent=notice.title;$('sessionText').textContent=notice.text;
 $('reconnectSession').hidden=state==='expired';$('retryLoad').disabled=state==='expired';
 if(connected&&$('sessionNotice').contains(document.activeElement))viewport.focus();
 assetSystem?.setConnectionAvailable?.(connected);terrainSystem?.setConnectionAvailable?.(connected);
 if(connected){
  needsSceneUpdate=true;
  terrainSystem?.voxels?.retryTextures();
  if(mapReady&&!terrainSystem?.indoor){
   // Streaming systems have their own retry queues. On a healthy scene
   // a connection transition alone does not invalidate the snapshot.
   recoverMap=!assetSystem?.ready||!!terrainSystem.basemapError;
   refreshCompletedScan();retryDirectory();
  }
  if(!mapReady&&!loadingMap&&!loadingStopped)queueMicrotask(load);
 }
}
$('reconnectSession').addEventListener('click',()=>session.retry().catch(()=>{}));
addEventListener('online',()=>session.retry().catch(()=>{}));
document.addEventListener('visibilitychange',()=>{if(!document.hidden)session.check().catch(()=>{})});
async function waitForScan(signal){for(;;){
 signal.throwIfAborted();scanStatus=await session.check();signal.throwIfAborted();
 const progress=value(scanStatus,'progress','Progress')||{};
 $('loadingTitle').textContent=(value(progress,'stageLabel','StageLabel')||'SCANNING OFFLINE OVERWORLD').toUpperCase();$('loadingText').textContent=value(progress,'message','Message')||'Reading the selected save without changing it.';
 $('loadingProgress').style.width=`${Math.max(0,Math.min(100,+value(progress,'overallPercent','OverallPercent')||0))}%`;
 $('rendererState').textContent=`SCAN ${Math.max(0,Math.min(100,+value(progress,'overallPercent','OverallPercent')||0))}%`;
 const terminal=!!value(scanStatus,'terminal','Terminal');
 if(terminal&&value(scanStatus,'state','State')!=='completed')throw new Error((value(scanStatus,'error','Error')||`World Map scan ${value(scanStatus,'state','State')}.`)+' Close and reopen this map in ScrapLab to scan again.');
 if(scanHasDisplayableBasemap(scanStatus))return;await new Promise(resolve=>setTimeout(resolve,document.hidden?1000:250));
}}
function refreshCoverage(){
 if(terrainSystem?.indoor){
  const t=terrainSystem,v=t.extent,f=t.info.Field;
  $('coverageTitle').textContent=v.Coverage;
  const facts=[];
  if(v.Sections)facts.push(v.Sections.toLocaleString()+(v.Sections===1?' installed section':' installed sections'));
  if(f?.Chunks)facts.push(f.Chunks.toLocaleString()+' voxel chunks',f.Samples.toLocaleString()+' saved edits');
  if(facts.length)facts[facts.length-1]+='.';
  $('coverageText').textContent=[facts.join(' · '),v.Note||'',t.voxels?.error||'',
   t.voxels?.extent?'Choose Survey to see solid material at a height.':'Use Cutaway, Slice or Full to inspect different heights.'].filter(Boolean).join(' ');
  return;
 }
  const coverage=value(fixture,'coverage','Coverage')||[],warnings=value(fixture,'warnings','Warnings')||[];
  $('coverageTitle').textContent=terrainSystem.basemapReady&&assetSystem?.ready?'OFFLINE WORLD + ASSETS READY':terrainSystem.basemapError?'BASEMAP REPAIR REQUIRED':terrainSystem.exact?'PARTIAL TILE SURFACE':warnings.length?'LIMITED OFFLINE COVERAGE':'OFFLINE COVERAGE READY';
  $('coverageText').textContent=terrainSystem.basemapReady?`${terrainSystem.cells.length.toLocaleString()} save-authored Overworld graphics cells use an instant two-meter overview, visible-only one-meter regional tiles, and installed-material close terrain with exact local relief. Terrain, liquids, trees, rocks, structures, props, decals, and current harvestables stream by zoom; decorative environment clutter is hidden.`:terrainSystem.basemapError?`The terrain relief remains available, but GAME MAP was disabled because the derived basemap failed validation: ${terrainSystem.basemapError}`:terrainSystem.exact?`${terrainSystem.cells.length.toLocaleString()} save-authored cells were decoded, but one or more installed compiled tile surfaces were unavailable.`:`${coverage.length} audited layer reports · ${warnings.length} transparent warning${warnings.length===1?'':'s'}.`;
 if(value(fixture,'legacyMapOnly','LegacyMapOnly')){
  $('coverageTitle').textContent='LEGACY SAVE · READ ONLY';
  const notes=warnings.filter(w=>w.startsWith('The old four-floor')||w.includes('legacy terrain cells'));
  $('coverageText').textContent=[terrainSystem.cells.length.toLocaleString()+' saved cells · current raids, beacons and external audits unavailable.',...notes].join(' ');
 }
 const field=terrainSystem.voxelInfo||terrainSystem.voxels?.info?.Field;
 if(field?.Samples)$('coverageText').textContent+=' '+field.Samples.toLocaleString()+' saved voxel edits.';
 if(field?.Unsupported||terrainSystem.voxels?.error||terrainSystem.voxelError){
  $('coverageTitle').textContent='PARTIAL VOXEL COVERAGE';
  $('coverageText').textContent+=' '+(terrainSystem.voxels?.error||terrainSystem.voxelError||'Some voxel data could not be reconstructed.');
 }
}
function disposeBatches(list){for(const mesh of list.values()){mesh.removeFromParent();mesh.dispose?.();mesh.geometry?.dispose();for(const material of(Array.isArray(mesh.material)?mesh.material:[mesh.material]))material?.dispose()}list.clear()}
function disposeReplacement(next){
 if(next.borrowed&&(!next.terrain?.indoor||next.assets===assetSystem))return;
 next.markers?.dispose();next.particles?.dispose();next.assets?.dispose();if(next.rebuildTerrain){next.drops?.dispose();next.units?.dispose();next.raids?.dispose();next.water?.dispose();next.terrain?.dispose()}disposeBatches(next.batches);next.group.clear();
}
function snapshotStage(next,previous){
 // The paged contract puts cells and surface profiles ahead of all layers.
 // Compare their exact serialized values while each page is resident. Verify
 // total lengths too, including empty, null or missing arrays. No hash is
 // used to decide whether geometry can remain live.
 const old=[value(previous,'terrainCells','TerrainCells'),value(previous,'terrainSurfaceProfiles','TerrainSurfaceProfiles')];
 let streamed=false,match=true;
 return {
  page(snapshot,field,start,part){
   streamed=true;
   if(field<2){
    const source=old[field];
    if(match&&(!Array.isArray(source)||start+part.length>source.length||
       JSON.stringify(part)!==JSON.stringify(source.slice(start,start+part.length))))match=false;
    return;
   }
   const layer=snapshot.Layers[field-2];
   const key=value(layer,'key','Key'),description=String(value(layer,'explanation','Explanation')||'Save-derived map record.');
   const seedIcons=value(snapshot,'unitSeedIcons','UnitSeedIcons')||{};
   indexLayerRange(part,0,part.length,next.data,key,description,seedIcons);
  },
  sameTerrain(snapshot){
   const arrays=[value(snapshot,'terrainCells','TerrainCells'),value(snapshot,'terrainSurfaceProfiles','TerrainSurfaceProfiles')];
   return match&&arrays.every((a,i)=>a===old[i]||(streamed
    ?Array.isArray(a)&&Array.isArray(old[i])&&a.length===old[i].length
    :JSON.stringify(a)===JSON.stringify(old[i])));
  },
  async finish(snapshot,signal){
   if(!streamed)return buildDataset(snapshot,next.data,next.counts,signal);
   for(const layer of snapshot.Layers)next.counts.set(value(layer,'key','Key'),layer.Entities?.length??0);
  }
 };
}
async function prepareReplacement(status,signal,travel=null){
 const endpoint=travel?.api||'api/';
 const next={group:new THREE.Group(),batches:new Map(),data:{entities:[],byId:new Map(),spatial:new Map()},counts:new Map()};next.group.visible=false;next.group.matrixAutoUpdate=false;
 try{
  // Once the scanner has published a verified generation, its snapshot,
  // model catalog and effect definitions are independent reads. Do not
  // replace a live particle catalog until asset reuse has been decided.
  const verified=value(status,'assetIndexReady','AssetIndexReady');
  const stage=snapshotStage(next,fixture);
  // The scoped open response already carries all field identity, bounds
  // and initial focus. Only the cell index depends on the paged snapshot.
  // Record ownership before starting any request, including failed trips.
  const interior=!!travel?.info.View;
  if(interior){
   next.rebuildTerrain=true;
   next.terrain=new IndoorTerrain(THREE,next.group,endpoint,travel.def,travel.info,travel.state,travel.arrival);
   next.water=new WaterRenderSystem(THREE);
   next.water.terrain=next.terrain;
  }
  const [snapshot,manifests,effects]=await Promise.all([
   mapJson(endpoint+'snapshot',{signal,snapshotPages:true,onSnapshotPage:stage.page}),
   verified?WorldAssetSystem.requestManifests(signal,endpoint):null,
   verified&&(travel||!assetSystem?.ready)?mapJson(endpoint+'particles/manifest',{signal}):null,
   interior?next.terrain.build({signal}):null,
   interior?next.water.initialize({signal}):null
  ]);
  signal.throwIfAborted();
  next.fixture=snapshot;next.world=value(next.fixture,'world','World');
  if(!next.world||!Array.isArray(value(next.fixture,'layers','Layers')))throw new Error('Replacement snapshot is incomplete.');
  next.travel=travel;
  if(travel&&travel.info.SnapshotId!==value(snapshot,'snapshotId','SnapshotId'))throw Error('This world changed during loading.');
  if(value(next.world,'id','Id')!==(travel?.def.Id??value(world,'id','Id')))throw new Error('Replacement belongs to another world. Reopen the selected save.');
  const finalMap=value(next.fixture,'terrainBasemap','TerrainBasemap');
  next.rebuildTerrain=!!travel||!!terrainSystem?.basemapError||JSON.stringify(finalMap)!==JSON.stringify(value(fixture,'terrainBasemap','TerrainBasemap'))||!stage.sameTerrain(next.fixture);
  if(!next.rebuildTerrain){next.terrain=terrainSystem;next.water=waterSystem}
  if(next.rebuildTerrain){
   if(interior)next.terrain.bindCells(next.fixture,next.world);
   else{
    next.terrain=new TerrainSystem(THREE,next.group);
    next.water=new WaterRenderSystem(THREE);
    next.water.terrain=next.terrain;
    await Promise.all([next.terrain.build(next.fixture,next.world,{signal}),next.water.initialize({signal})]);
   }
   signal.throwIfAborted();
   if(!travel&&terrainSystem?.basemapReady&&!next.terrain.basemapReady)throw new Error(next.terrain.basemapError||'Replacement basemap is not ready.');
   if(!interior&&travel)next.terrain.voxelInfo=travel.info.Field;
   if(!interior&&travel?.info.Field?.Chunks){
    const v=next.terrain.voxels=new VoxelSurface(THREE,next.terrain.root,endpoint,travel.info,travel.arrival||travel.state?.center||{x:0,y:0,z:0});
    await v.build(signal);
   }
   next.drops=new DroppedItemSystem(THREE,next.group,next.terrain);next.units=new UnitSystem(THREE,next.group,next.terrain,()=>{needsSceneUpdate=true});next.raids=new RaidSystem(THREE,next.group,next.terrain);
  }
  next.markers=new NavigationMarkerSystem(THREE,next.group,next.terrain);
  await stage.finish(next.fixture,signal);signal.throwIfAborted();buildBatches(next.batches,next.group,next.counts);
  if(verified){
   next.keepAssets=!next.rebuildTerrain&&assetSystem?.matchesManifests(manifests);
   if(!next.keepAssets){
    next.assets=new WorldAssetSystem(THREE,next.group,next.terrain,null,next.water);
    const voxelDraw=next.terrain.voxels?.group.children[0];
    let landing;
    if(interior||voxelDraw){
     const owner=next.assets.renderBatcher;
     owner.setWarmContext(renderer,scene,camera);
     const inputs=voxelDraw?[voxelDraw]:[];
     if(interior&&THREE.REVISION==='185'&&renderer.getContext?.().getExtension('KHR_parallel_shader_compile')){
      // The fixed point/spot pool has the same layout in both worlds.
      // Keep both variants alive until the new pool attaches. No source
      // mesh, target or live clipping uniform moves into the staging scene.
      owner.setLightPool(particleSystem?.effects?.lightRoot);
      inputs.push(...initialShaderInputs(owner,next.terrain,next.water).filter(t=>t.landing));
     }
     if(inputs.length)landing=owner.warmup(inputs);
    }
    if(!assetSystem?.ready&&THREE.REVISION==='185'&&renderer.getContext?.().getExtension('KHR_parallel_shader_compile')){
     // This first verified snapshot replaces the lightweight preview.
     // Issue marker links while its private catalog is being initialized.
     // These inputs belong to the staged owner even if the scan is canceled.
     const owner=next.assets.renderBatcher;
     owner.setWarmContext(renderer,scene,camera);
     const templates=initialShaderInputs(owner,next.terrain,next.water);
     owner.warmup([...next.batches.values(),...templates.filter(t=>t.preview)]);
    }
    await Promise.all([next.assets.initialize({signal,manifests,api:endpoint}),landing]);
    signal.throwIfAborted();
    if(!next.assets.ready)throw new Error(next.assets.failed||'Replacement asset index is unavailable.');
    // Stage complete visible placement pages, then resume exact refinement on
    // publication. The working scene stays interactive throughout this wait.
    // A world change has a different camera and bounds. Start streaming
    // after the view swap, never with the departing world's coordinates.
    if(!travel){
    next.assets.maximumRefinements=0;next.assets.update(viewportBounds(),zoom,quality,visibleLayers,{reducedMotion:true});
    const started=performance.now();
    while([...next.assets.visibleKeys].some(key=>!next.assets.chunks.get(key)?.coverageComplete)){
     signal.throwIfAborted();if(performance.now()-started>30000||[...next.assets.chunks.values()].some(c=>c.lastError))throw new Error('Replacement asset pages are incomplete.');
     await new Promise(resolve=>setTimeout(resolve,40));
    }
    }
   }
   if(!next.keepAssets){next.particles=new ParticleSystem(THREE,next.group,next.assets);await next.particles.initialize({signal,manifest:effects})}
  }else if(assetSystem?.ready)throw new Error('Replacement asset index is still loading.');
  const latest=await mapJson('api/status',{signal});if(!sameScanGeneration(status,latest)||['failed','cancelling','cancelled'].includes(value(latest,'state','State')))throw new Error('Replacement scan changed, failed or was cancelled.');
  if(travel)next.reserveStatus=latest;
  signal.throwIfAborted();return next;
 }catch(error){disposeReplacement(next);throw error}
}
function commitReplacement(next,status){
 if(next.travel){
  endDrag();clearHover();clearSelection();discovery?.close(false);
  $('searchInput').value='';$('inspector').classList.remove('narrow-open');$('layerRail').classList.remove('narrow-open');syncDrawers();
  api=next.travel.api;
 }
 const previous={particles:particleSystem,terrain:terrainSystem,water:waterSystem,assets:assetSystem,drops:dropSystem,units:unitSystem,raids:raidSystem,markers:markerSystem,batches};
 const surface=!!next.travel&&value(world,'id','Id')===1;
 interiorRecall.clear();
 const keep=!!next.travel&&!surface&&!returnDetail.watch&&
  interiorBudget(previous,next.travel.def.Kind,next.reserveStatus,quality,next.assets);
 const park=surface||keep;
 if(surface)parkOverworld(previous,next);
 else if(keep){
  interiorRecall.store(detachWorld(previous));
  if(!next.borrowed)transferInteriorArt(previous.assets,next.assets,next.reserveStatus,session,quality,null);
 }else if(next.travel&&next.travel.def.Id===1){
  returnDetail.stop();
  if(parkedOverworld&&!next.borrowed)disposeReplacement(parkedOverworld);
  parkedOverworld=null;
 }else if(next.travel)returnDetail.next(next.travel.def.Kind,next.reserveStatus);
 markerSystem=next.markers;
 fixture=next.fixture;world=next.world;entities=next.data.entities;byId=next.data.byId;spatial=next.data.spatial;batches=next.batches;
 for(const group of layerDefs)for(const def of group[1])if(def[0]!=='terrain')def[2]=next.counts.get(def[0])||0;
 if(next.rebuildTerrain){const mode=terrainSystem.mode;terrainSystem=next.terrain;waterSystem=next.water;dropSystem=next.drops;unitSystem=next.units;raidSystem=next.raids;if(!next.travel)terrainSystem.applyMode(mode)}
 if(!next.keepAssets){particleSystem=next.particles||null;assetSystem=next.assets||null}
 for(const child of [...next.group.children])mapGroup.add(child);
 for(const system of [particleSystem,terrainSystem,assetSystem,dropSystem,unitSystem,raidSystem,markerSystem])if(system){system.parent=mapGroup;system.status=message=>{$('progressiveState').textContent=message}}
 if(assetSystem)assetSystem.maximumRefinements=assetSystem.refinementLimit;
 if(terrainSystem)terrainSystem.decodePool=assetSystem?.decodePool;
 if(waterSystem)waterSystem.decodePool=assetSystem?.decodePool;
 if(!park){
  previous.markers?.dispose();
  if(!next.keepAssets){
   const release=()=>{previous.particles?.dispose();previous.assets?.dispose()};
   if(next.travel&&next.terrain.indoor&&!next.borrowed&&!returnDetail.watch)
    transferInteriorArt(previous.assets,assetSystem,next.reserveStatus,session,quality,release);
   else release();
  }
  if(next.rebuildTerrain){previous.drops?.dispose();previous.units?.dispose();previous.raids?.dispose();previous.water?.dispose();previous.terrain?.dispose()}
  disposeBatches(previous.batches);
 }
 if(next.borrowed){
  if(terrainSystem.indoor)terrainSystem.arrive(next.travel.state,next.travel.arrival);
  terrainSystem.setConnectionAvailable?.(true);
  assetSystem.setConnectionAvailable(true);
 }
 appliedGeneration=+value(status,'generation','Generation')||0;
 hover=null;$('mapTooltip').hidden=true;dropSystem?.setHovered?.('');unitSystem?.setHovered?.('');raidSystem?.setHovered?.('');markerSystem?.setHovered('');
 if(next.travel)restoreView(next.travel.state,next.travel.arrival,next.travel.approximate);
 const terrainDef=layerDefs[0][1][0];terrainDef[1]=terrainSystem.indoor?terrainSystem.exact?'Voxel Terrain':terrainSystem.extent.Track?'Saved Track':'Interior Layout':terrainSystem.sampled?'Game Terrain':terrainSystem.exact?'Coarse Terrain':'Schematic Terrain';terrainDef[2]=terrainSystem.indoor?terrainSystem.info.Field?.Chunks||terrainSystem.extent.Track?.Sections?.length||terrainSystem.extent.Sections:terrainSystem.exact?terrainSystem.cells.length:1;
 layerUi();updateTerrainControls();refreshCoverage();$('snapshotId').textContent=value(fixture,'snapshotId','SnapshotId');$('sourceBadge').textContent=`${value(fixture,'sourceMode','SourceMode')||'OFFLINE SAVE'} · ${value(fixture,'terrainFidelity','TerrainFidelity')||'RAW TERRAIN'}`;
 needsSceneUpdate=true;updateScene(true);reconcileSelection(status);discovery?.generationChanged();
 $('rendererState').textContent=next.travel?.approximate?'APPROXIMATE ARRIVAL CELL':terrainSystem.indoor?terrainSystem.extent.Coverage:assetSystem?.ready?'FULLY VERIFIED · DETAIL STREAMING':'VERIFIED BASEMAP · ASSETS LOADING';
 if(!next.travel||next.borrowed&&!terrainSystem.indoor)discoverWorlds();
}
async function reconcileSelection(status){
 const selected=selection,revision=selectionRevision;if(!selected)return;
 let resolved=byId.get(selected.stableId);
 if(selected.layer==='terrain'){const cell=terrainSystem.byCell.get(`${selected.cellX},${selected.cellY}`);resolved=cell?terrainSystem.describe(cell):null}
 else if(!resolved&&assetSystem?.ready){
  $('selectionState').textContent='REFRESHING SELECTION · PREVIOUS SNAPSHOT';
  try{const data=await mapJson(`${api}world-assets/selection?id=${encodeURIComponent(selected.stableId)}&cellX=${selected.cellX}&cellY=${selected.cellY}`);
   if(value(data,'snapshotId','SnapshotId')!==value(fixture,'snapshotId','SnapshotId')||+value(data,'generation','Generation')!==appliedGeneration)return;
   const raw=value(data,'placement','Placement');resolved=raw?assetSystem.entityForPlacement(assetSystem.normalizePlacement(raw)):null;
  }catch{if(selection===selected&&revision===selectionRevision)$('selectionState').textContent='SELECTION REFRESH UNAVAILABLE · PREVIOUS SNAPSHOT';return}
 }
 if(mapClosed||selection!==selected||revision!==selectionRevision||appliedGeneration!==+value(status,'generation','Generation'))return;
 if(!resolved||!visibleLayers.has(resolved.layer)){clearSelection();return}
 dropSystem?.setSelected?.(resolved.layer==='drops'?resolved.stableId:'');unitSystem?.setSelected?.(resolved.layer==='robots'?resolved.stableId:'');raidSystem?.setSelected?.(resolved.layer==='raids'?resolved.stableId:'');showSelection(resolved);
}
async function applyScanGeneration(status){return refreshTransaction.run(signal=>prepareReplacement(status,signal),next=>commitReplacement(next,status),disposeReplacement)}
async function refreshCompletedScan(){
 if(refreshLoopRunning)return;refreshLoopRunning=true;
 try{
 let failures=0;
 while(!mapClosed){
  await new Promise(resolve=>setTimeout(resolve,session.state!=='connected'?1000:failures?Math.min(5000,500*2**Math.min(failures,4)):250));if(mapClosed)return;
  try{
   if(session.state!=='connected'){if(session.state==='expired')return;continue}const status=await session.check();scanStatus=status;const generation=+value(status,'generation','Generation')||0,state=value(status,'state','State');
   if(['cancelled','cancelling','failed'].includes(state)){$('rendererState').textContent='PREVIOUS MAP RETAINED · SCAN '+state.toUpperCase();return}
   if((recoverMap||generation>appliedGeneration||value(status,'assetIndexReady','AssetIndexReady')&&!assetSystem?.ready)&&value(status,'bootstrapReady','BootstrapReady')){if(!await applyScanGeneration(status))return;recoverMap=false}
   failures=0;if(value(status,'terminal','Terminal')&&generation<=appliedGeneration)return;
  }catch(error){if(mapClosed)return;failures++;$('rendererState').textContent='PREVIOUS MAP RETAINED · RETRYING REFRESH';console.warn('Map refresh retained the working scene:',error)}
 }
 }finally{refreshLoopRunning=false}
}
function resetInitialScene(){
 clearHover();
 for(const system of [particleSystem,markerSystem,assetSystem,dropSystem,unitSystem,raidSystem,waterSystem,terrainSystem])system?.dispose();
 particleSystem=markerSystem=assetSystem=dropSystem=unitSystem=raidSystem=waterSystem=terrainSystem=null;sceneCapture.dispose();particleBloom.dispose();particleBloom=new ParticleBloom(THREE);
 disposeBatches(batches);mapGroup.clear();entities=[];byId.clear();spatial.clear();
}
async function load(){
 if(mapClosed||loadingMap||mapReady||loadingStopped||session.state==='expired')return;
 loadingMap=true;loadController=new AbortController();const signal=loadController.signal;
 resetInitialScene();$('errorState').hidden=true;$('errorTitle').textContent='MAP COULD NOT LOAD';$('loadingState').hidden=false;$('cancelScan').disabled=false;
 try{
  const save=new URLSearchParams(location.search).get('save');if(save)$('saveName').textContent=save.toUpperCase();await waitForScan(signal);
  fixture=await mapJson('api/snapshot',{signal,snapshotPages:true});if(value(fixture,'success','Success')===false)throw new Error(value(fixture,'error','Error')||'Normalized snapshot unavailable.');
  world=value(fixture,'world','World');$('worldName').textContent=(value(world,'name','Name')||'OVERWORLD').toUpperCase();$('snapshotId').textContent=value(fixture,'snapshotId','SnapshotId');$('sourceBadge').textContent=`${value(fixture,'sourceMode','SourceMode')||'OFFLINE SAVE'} · ${value(fixture,'terrainFidelity','TerrainFidelity')||'RAW TERRAIN'}`;
  await buildDataset();signal.throwIfAborted();await addTerrain(signal);await addWorldAssets(signal);signal.throwIfAborted();buildBatches();layerUi();resize(true);frameWorld();updateScene(true);
  const coverage=value(fixture,'coverage','Coverage')||[],warnings=value(fixture,'warnings','Warnings')||[];refreshCoverage();
  $('loadingState').hidden=true;$('rendererState').textContent=terrainSystem.basemapReady?'OFFLINE BASEMAP READY':terrainSystem.basemapError?'TOPOGRAPHIC FALLBACK · BASEMAP ERROR':terrainSystem.exact?'PARTIAL TERRAIN READY':value(scanStatus,'fromCache','FromCache')?'CACHED SNAPSHOT READY':'OFFLINE SNAPSHOT READY';setReadout($('progressiveState'),`${entities.length.toLocaleString()} SAVE OBJECTS · ${terrainSystem.chunkCount.toLocaleString()} TERRAIN CHUNKS`);
  const terrainDiagnostics=terrainSystem.diagnostics(),waterDiagnostics=waterSystem?.diagnostics?.()||{},assetDiagnostics=assetSystem?.diagnostics?.()||{},dropDiagnostics=dropSystem?.diagnostics?.()||{},unitDiagnostics=unitSystem?.diagnostics?.()||{},raidDiagnostics=raidSystem?.diagnostics?.()||{};window.__SCRAPLAB_MAP_DIAGNOSTICS__={ready:true,entityCount:entities.length,domCount:document.getElementsByTagName('*').length,spatialBuckets:spatial.size,instancedBatches:batches.size,quality,source:terrainSystem.basemapReady?'OFFLINE_DERIVED_BASEMAP':terrainSystem.sampled?'OFFLINE_RELIEF_FALLBACK':'OFFLINE_TERRAIN_FALLBACK',fromCache:!!value(scanStatus,'fromCache','FromCache'),bootstrapReady:!!value(scanStatus,'bootstrapReady','BootstrapReady'),assetIndexReady:!!value(scanStatus,'assetIndexReady','AssetIndexReady'),durationMilliseconds:+value(scanStatus,'durationMilliseconds','DurationMilliseconds')||0,coverageCount:coverage.length,warningCount:warnings.length,worldAssets:assetDiagnostics,particles:particleSystem?.diagnostics(),capture:sceneCapture.diagnostics(),water:waterDiagnostics,droppedItems:dropDiagnostics,savedUnits:unitDiagnostics,raids:raidDiagnostics,navigationMarkers:markerSystem?.diagnostics(),...terrainDiagnostics};window.ScrapLabMapHost?.ready(window.__SCRAPLAB_MAP_DIAGNOSTICS__);appliedGeneration=+value(scanStatus,'generation','Generation')||0;mapReady=true;requestAnimationFrame(animate);refreshCompletedScan();discoverWorlds()
 }catch(error){if(mapClosed||loadingStopped)return;console.warn('Map loading paused:',error);$('loadingState').hidden=true;$('errorState').hidden=false;$('errorText').textContent=error?.message||String(error);$('rendererState').textContent='SNAPSHOT ERROR';window.__SCRAPLAB_MAP_DIAGNOSTICS__={ready:false,error:error?.message||String(error)};window.ScrapLabMapHost?.error(error)}finally{loadingMap=false;loadController=null;$('retryLoad').disabled=session.state==='expired'}
}
wireUi();load();
