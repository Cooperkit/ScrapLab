import {lightingCornerGrid,smoothLightingElevation} from './terrain-elevation.js';
import {makeSurfaceLights,SURFACE_LIGHTS} from './surface-lights.js';
import {mapJson,mapTexture} from './view.js';
import {TGALoader} from './vendor/loaders/TGALoader.js';
import {loadCanvasTga} from './asset-decode.js';

const MODES=['GAME MAP','TOPOGRAPHIC','TERRAIN DEBUG'];
const CLOSE_ENTER_ZOOM=12,CLOSE_LEAVE_ZOOM=10.5,CLOSE_FULL_ZOOM=16,CLOSE_CELL_LIMIT=256,CLOSE_PROFILE_LIMIT=192,CLOSE_RANGE_LIMIT=384,TERRAIN_TEXTURE_PERIOD_METERS=4;
const CLOSE_GEOMETRY_CACHE_LIMIT=256,CLOSE_GEOMETRY_CACHE_BYTES=32*1024*1024;
const TYPE_NAMES={0:'TRANSITION / SPECIAL',1:'MEADOW',2:'FOREST',3:'DESERT',4:'FIELD',5:'BURNT FOREST',6:'AUTUMN FOREST',8:'LAKE'};
const TYPE_COLORS={0:0x55704c,1:0x729b4c,2:0x315d38,3:0xb7904c,4:0x9b7d37,5:0x60483c,6:0x826b37,8:0x236f91};
const TOPO_LOW=0x284d51,TOPO_MID=0x78914b,TOPO_HIGH=0xc5b486,TOPO_PEAK=0xe0ded0;

function v(o,a,b){return o?.[a]??o?.[b]}
function finite(n,f=0){n=+n;return Number.isFinite(n)?n:f}
function clamp(n,a,b){return Math.max(a,Math.min(b,n))}
function mix(a,b,t){return a+(b-a)*t}
// Terrain moves through geometry/buffers, not per-frame local transforms.
// Preserve world-matrix propagation for moving parents and explicit updates.
// These two geometry builders own tightly packed, untransformed Float32
// positions. Keep the Box3 that Three would discard after finding the
// sphere center. The decal index otherwise scans every terrain vertex on
// its first update. Read back rounded floats and preserve Three's sum order.
function finishTerrainBounds(T,g){
 const v=g.attributes.position.array;
 let x0=Infinity,y0=Infinity,z0=Infinity,x1=-Infinity,y1=-Infinity,z1=-Infinity;
 for(let i=0;i<v.length;i+=3){
  const x=v[i],y=v[i+1],z=v[i+2];
  x0=Math.min(x0,x);y0=Math.min(y0,y);z0=Math.min(z0,z);
  x1=Math.max(x1,x);y1=Math.max(y1,y);z1=Math.max(z1,z);
 }
 const box=g.boundingBox=new T.Box3(),sphere=g.boundingSphere=new T.Sphere();
 box.min.set(x0,y0,z0);box.max.set(x1,y1,z1);
 const center=box.getCenter(sphere.center);
 let squared=0;
 for(let i=0;i<v.length;i+=3){
  const x=center.x-v[i],y=center.y-v[i+1],z=center.z-v[i+2];
  squared=Math.max(squared,x*x+y*y+z*z);
 }
 sphere.radius=Math.sqrt(squared);
}

function staticTerrainTransform(object){object.updateMatrix();object.matrixAutoUpdate=false;return object}
// Sample a shared elevation field, with a two-sample halo for the
// central differences. Keep coarse detail independent of close-load order.
function buildLightingField(terrain,cell) {
 const grid=terrain.lightingGrid,stride=37,field=new Float64Array(stride*stride);
 const base=TerrainSystem.prototype;
 if(!grid||terrain.macroHeight!==base.macroHeight||terrain.lightingHeightAt!==base.lightingHeightAt||terrain.cellAt!==base.cellAt||
    terrain.flattenElevation!==base.flattenElevation||terrain.sampleAt!==base.sampleAt||terrain.detailAt!==base.detailAt){
  for(let j=0;j<stride;j++)for(let i=0;i<stride;i++){
   if((i<2||i>34)&&(j<2||j>34))continue;
   field[j*stride+i]=terrain.lightingHeightAt(cell.x*64+(i-2)*2,cell.y*64+(j-2)*2);
  }
  return field;
 }
 const {minX,maxX,minY,maxY,rows}=grid;
 for(let i=0;i<stride;i++){
  const x=clamp(cell.x*64+(i-2)*2,minX*64,maxX*64-1e-7);
  // A column crosses only a few cells. Keep the profile lookup and X blend
  // for that span, and reuse the interpolated row shared by adjacent Y samples.
  // Reset at cell boundaries, including profile and tile rotation changes.
  let band=-1,c;
  let fx=0,flatten,profile,n=0,x0=0,x1=0,blend=0,lastY=-2,lo=0,hi=0;
  const start=i<2||i>34?2:0;
  for(let j=start;j<stride-start;j++){
   const y=clamp(cell.y*64+(j-2)*2,minY*64,maxY*64-1e-7);
   const gy=y/64-minY,iy=Math.min(rows-2,Math.floor(gy));
   if(iy!==band){
    band=iy;c=terrain.cellAt(x,y);
    if(c){
     fx=x/64-c.x;
     flatten=terrain.flattenByCell.get(c.gridKey??`${c.x},${c.y}`);
     profile=terrain.sampled&&terrain.profiles.get(c.profileId);
     if(profile){
      n=profile.resolution;
      const h=clamp(fx,0,1)*(n-1);
      x0=Math.floor(h);x1=Math.min(x0+1,n-1);blend=h-x0;lastY=-2;
     }
    }
   }
   if(!c)continue;
   const smooth=smoothLightingElevation(grid,x,y);
   const fy=y/64-c.y;
   let detail=0;
   if(profile){
    const h=clamp(fy,0,1)*(n-1),y0=Math.floor(h);
    if(y0!==lastY){
     const y1=Math.min(n-1,y0+1),r=c.rotation,v=profile.heights;
     lo=lastY===y0-1?hi:mix(finite(v[heightIndex(x0,y0,r,n)]),finite(v[heightIndex(x1,y0,r,n)]),blend);
     hi=mix(finite(v[heightIndex(x0,y1,r,n)]),finite(v[heightIndex(x1,y1,r,n)]),blend);
     lastY=y0;
    }
    detail=mix(lo,hi,h-y0);
   }
   const elevation=flatten?.length?
    applyFlattenVolumes(smooth,(c.x+fx)*64,(c.y+fy)*64,flatten):smooth;
   field[j*stride+i]=elevation+c.cliffHeight+detail;
  }
 }
 return field;
}

function sameCloseInputs(a,b) {
 if(a.metadata.length!==b.metadata.length||a.samples.length!==b.samples.length)return false;
 for(let i=0;i<a.metadata.length;i++)if(!Object.is(a.metadata[i],b.metadata[i]))return false;
 for(let i=0;i<a.samples.length;i++){
  const current=a.samples[i],saved=b.samples[i];
  if(current.length!==saved.length)return false;
  for(let j=0;j<current.length;j++)if(!Object.is(current[j],saved[j]))return false;
 }
 return true;
}
function smoothstep(a,b,n){const d=b-a,t=clamp((n-a)/(Math.abs(d)<.000001?(d<0?-.000001:.000001):d),0,1);return t*t*(3-2*t)}
function rgb(hex){return[(hex>>16&255)/255,(hex>>8&255)/255,(hex&255)/255]}
function colorMix(a,b,t){const x=rgb(a),y=rgb(b);return[x[0]+(y[0]-x[0])*t,x[1]+(y[1]-x[1])*t,x[2]+(y[2]-x[2])*t]}
function terrainType(flags){return(flags&0xf000)>>>12}
function rawCorner(raw,name){const p=v(raw,name,name[0].toUpperCase()+name.slice(1))||{};return{elevation:finite(v(p,'elevation','Elevation')),cliff:finite(v(p,'cliffLevel','CliffLevel'))}}
function coarseCornerHeight(corner){return finite(v(corner,'elevation','Elevation'))+finite(v(corner,'cliffLevel','CliffLevel'))*8}
function normalizedCell(raw){
 const flags=finite(v(raw,'flags','Flags'))|0,x=finite(v(raw,'x','X'))|0,y=finite(v(raw,'y','Y'))|0;
 const corners={sw:rawCorner(raw,'southWest'),se:rawCorner(raw,'southEast'),nw:rawCorner(raw,'northWest'),ne:rawCorner(raw,'northEast')};
 const c={raw,x,y,gridKey:`${x},${y}`,uuid:String(v(raw,'tileUuid','TileUuid')||'').toLowerCase(),offsetX:finite(v(raw,'offsetX','OffsetX'))|0,offsetY:finite(v(raw,'offsetY','OffsetY'))|0,rotation:finite(v(raw,'rotation','Rotation'))|0,flags,groupId:finite(v(raw,'groupId','GroupId'))|0,type:terrainType(flags),profileId:String(v(raw,'surfaceChunkRef','SurfaceChunkRef')||''),corners};
 const cliff=Math.min(corners.sw.cliff,corners.se.cliff,corners.nw.cliff,corners.ne.cliff)*8;c.cliffHeight=cliff;c.sw=corners.sw.elevation+cliff;c.se=corners.se.elevation+cliff;c.nw=corners.nw.elevation+cliff;c.ne=corners.ne.elevation+cliff;
 c.minimum=Math.min(c.sw,c.se,c.nw,c.ne);c.maximum=Math.max(c.sw,c.se,c.nw,c.ne);c.average=(c.sw+c.se+c.nw+c.ne)/4;c.road=flags&0xf00;c.flat=!!(flags&0x10000);return c
}
function normalizedProfile(raw){return{id:String(v(raw,'id','Id')||''),uuid:String(v(raw,'tileUuid','TileUuid')||'').toLowerCase(),offsetX:finite(v(raw,'offsetX','OffsetX'))|0,offsetY:finite(v(raw,'offsetY','OffsetY'))|0,resolution:finite(v(raw,'resolution','Resolution'),9)|0,heights:v(raw,'detailHeights','DetailHeights')||[],colors:v(raw,'colors','Colors')||[],weights0:v(raw,'materialWeights0','MaterialWeights0')||[],weights1:v(raw,'materialWeights1','MaterialWeights1')||[]}}
function normalizedBasemapTile(raw){return{column:finite(v(raw,'column','Column'))|0,row:finite(v(raw,'row','Row'))|0,width:finite(v(raw,'width','Width'))|0,height:finite(v(raw,'height','Height'))|0,route:String(v(raw,'route','Route')||''),sha256:String(v(raw,'sha256','Sha256')||'')}}
function normalizedCloseProfile(raw){return{id:String(v(raw,'id','Id')||''),offset:finite(v(raw,'byteOffset','ByteOffset'),-1),length:finite(v(raw,'byteLength','ByteLength'))|0}}
function normalizedFlattener(raw){return{x:finite(v(raw,'centerX','CenterX')),y:finite(v(raw,'centerY','CenterY')),radius:finite(v(raw,'radius','Radius')),target:finite(v(raw,'targetElevation','TargetElevation')),localOnly:!!v(raw,'localCellOnly','LocalCellOnly'),cellX:finite(v(raw,'cellX','CellX'))|0,cellY:finite(v(raw,'cellY','CellY'))|0}}
function applyFlattenVolumes(elevation,worldX,worldY,list){let strongest=0,target=elevation;const cellX=Math.floor(worldX/64),cellY=Math.floor(worldY/64);for(const item of list||[]){if(item.localOnly&&(item.cellX!==cellX||item.cellY!==cellY))continue;const normalized=Math.hypot(worldX-item.x,worldY-item.y)/item.radius;if(normalized>=2)continue;const blend=smoothstep(2,1,normalized);if(blend<=strongest)continue;strongest=blend;target=item.target}return elevation+(target-elevation)*strongest}
function tileOrigin(c,size){if(c.rotation===1)return{x:c.x+c.offsetY-(size-1),y:c.y-c.offsetX};if(c.rotation===2)return{x:c.x+c.offsetX-(size-1),y:c.y+c.offsetY-(size-1)};if(c.rotation===3)return{x:c.x-c.offsetY,y:c.y+c.offsetX-(size-1)};return{x:c.x-c.offsetX,y:c.y-c.offsetY}}
function topoColor(height,min,max){const t=clamp((height-min)/Math.max(1,max-min),0,1);if(t<.45)return colorMix(TOPO_LOW,TOPO_MID,t/.45);if(t<.8)return colorMix(TOPO_MID,TOPO_HIGH,(t-.45)/.35);return colorMix(TOPO_HIGH,TOPO_PEAK,(t-.8)/.2)}
function debugColor(c){const base=TYPE_COLORS[c.type]??0x8a4f74,h=(hashText(c.uuid)%17-8)/100;return rgb(base).map(q=>clamp(q+h,0,1))}
function hashText(text){let h=2166136261;for(let i=0;i<text.length;i++){h^=text.charCodeAt(i);h=Math.imul(h,16777619)}return h>>>0}
function unpackFour(value){const n=(finite(value)>>>0);return[(n&255)/255,((n>>>8)&255)/255,((n>>>16)&255)/255,((n>>>24)&255)/255]}
// Scalar equivalent of rotatedIndex for the four adjacent height samples.
function heightIndex(x,y,rotation,size){
 if(rotation===1)return (size-1-x)*size+y;
 if(rotation===2)return (size-1-y)*size+(size-1-x);
 if(rotation===3)return x*size+(size-1-y);
 return y*size+x
}
function rotatedIndex(ix,iy,rotation,last){if(rotation===1)return[iy,last-ix];if(rotation===2)return[last-ix,last-iy];if(rotation===3)return[last-iy,ix];return[ix,iy]}
function addLine(out,a,b){out.push(a.x,a.y,a.z,b.x,b.y,b.z)}
function basemapTileRange(map,bounds){const tileWorld=map.tilePixels*map.detailMeters;return{minColumn:clamp(Math.floor((bounds.x0-map.worldMinX)/tileWorld),0,map.tileColumns-1),maxColumn:clamp(Math.floor((bounds.x1-map.worldMinX)/tileWorld),0,map.tileColumns-1),minRow:clamp(Math.floor((map.worldMaxY-bounds.y1)/tileWorld),0,map.tileRows-1),maxRow:clamp(Math.floor((map.worldMaxY-bounds.y0)/tileWorld),0,map.tileRows-1)}}
function basemapTextureTransform(map,tile){return{repeatX:map.tileColumns,repeatY:map.tileRows,offsetX:-tile.column,offsetY:-(map.tileRows-tile.row-1)}}
// Canvas pixels begin at the top-left while WebGL texture UVs begin at the
// bottom-left. Keep the installed material index authoritative and invert only
// the atlas row at sampling time. Without this, grass (8) samples stone (2)
// and sand (1) samples bright grass (7).
function terrainAtlasCell(index){const i=clamp(Math.floor(finite(index)),0,8);return{x:i%3,y:2-Math.floor(i/3)}}
function installCloseCoverageDiscard(material){
 if(!material||material.userData?.scraplabCloseCoverageDiscard)return material;
 material.userData.scraplabCloseCoverageDiscard=true;
 material.onBeforeCompile=shader=>{
  shader.vertexShader=shader.vertexShader.replace('#include <common>','#include <common>\nattribute float scraplabCloseCovered;\nvarying float vScraplabCloseCovered;').replace('#include <begin_vertex>','#include <begin_vertex>\nvScraplabCloseCovered=scraplabCloseCovered;');
  shader.fragmentShader=shader.fragmentShader.replace('#include <common>','#include <common>\nvarying float vScraplabCloseCovered;').replace('#include <clipping_planes_fragment>','#include <clipping_planes_fragment>\nif(vScraplabCloseCovered > 0.5) discard;');
 };
 material.customProgramCacheKey=()=>`scraplab-close-coverage-v1:${material.type}`;
 material.needsUpdate=true;return material
}

// World-space sunlight matches the asset scene. Flat ground remains neutral;
// ambient fill keeps away-facing slopes readable without extra shadow passes.
const TERRAIN_RELIEF_LIGHTING = `float terrainReliefLight(vec3 worldNormal){
 vec3 sun=normalize(vec3(-1800.0,3500.0,-2200.0));
 float diffuse=max(0.0,dot(normalize(worldNormal),sun));
 return clamp((0.36+0.76*diffuse)/(0.36+0.76*sun.y),0.48,1.18);
}`;

// The installed terrain diffuse alpha is a height-blend mask. Preserve it in
// the atlas instead of flattening every material to opaque, and build the
// matching normal/ASG atlases with the exact same padded layout.
async function buildTerrainMaterialAtlas(system,layers,routeKey,colorSpace){
 const T=system.THREE;
 const results=await Promise.allSettled(layers.map(item=>loadCanvasTga(system,String(v(item,routeKey[0],routeKey[1])))));
 const textures=results.filter(r=>r.status==='fulfilled').map(r=>r.value),failed=results.find(r=>r.status==='rejected');
 if(failed||system.closeDisposed){
  for(const texture of textures)texture.dispose();
  throw failed?.reason||new Error('Terrain atlas disposed');
 }
 const tile=512,pad=16,inner=tile-pad*2,canvas=document.createElement('canvas');canvas.width=canvas.height=tile*3;const context=canvas.getContext('2d',{alpha:true});
 if(!context){for(const texture of textures)texture.dispose();throw new Error('Terrain atlas canvas is unavailable')}
 let started=performance.now();
 try{for(let index=0;index<textures.length;index++){
  if(index&&performance.now()-started>=2){
   await new Promise(resolve=>setTimeout(resolve,0));
   if(system.closeDisposed)throw new Error('Terrain atlas disposed');
   started=performance.now();
  }
  const texture=textures[index],image=texture.image,source=document.createElement('canvas');source.width=image.width;source.height=image.height;const sourceContext=source.getContext('2d',{alpha:true});if(!sourceContext)throw new Error('Terrain atlas source canvas is unavailable');if(image.data){const bytes=new Uint8ClampedArray(image.data.buffer,image.data.byteOffset,image.data.length);sourceContext.putImageData(new ImageData(bytes,image.width,image.height),0,0)}else sourceContext.drawImage(image,0,0);const dx=index%3*tile,dy=Math.floor(index/3)*tile,sxPad=Math.max(1,Math.round(image.width*pad/inner)),syPad=Math.max(1,Math.round(image.height*pad/inner));context.drawImage(source,0,0,image.width,image.height,dx+pad,dy+pad,inner,inner);context.drawImage(source,image.width-sxPad,0,sxPad,image.height,dx,dy+pad,pad,inner);context.drawImage(source,0,0,sxPad,image.height,dx+pad+inner,dy+pad,pad,inner);context.drawImage(source,0,image.height-syPad,image.width,syPad,dx+pad,dy,inner,pad);context.drawImage(source,0,0,image.width,syPad,dx+pad,dy+pad+inner,inner,pad);context.drawImage(source,image.width-sxPad,image.height-syPad,sxPad,syPad,dx,dy,pad,pad);context.drawImage(source,0,image.height-syPad,sxPad,syPad,dx+pad+inner,dy,pad,pad);context.drawImage(source,image.width-sxPad,0,sxPad,syPad,dx,dy+pad+inner,pad,pad);context.drawImage(source,0,0,sxPad,syPad,dx+pad+inner,dy+pad+inner,pad,pad)}}finally{for(const texture of textures)texture.dispose()}
 const atlas=new T.CanvasTexture(canvas);atlas.colorSpace=colorSpace;atlas.wrapS=atlas.wrapT=T.ClampToEdgeWrapping;atlas.minFilter=T.LinearMipmapLinearFilter;atlas.magFilter=T.LinearFilter;atlas.generateMipmaps=true;atlas.anisotropy=8;atlas.needsUpdate=true;return atlas
}

function terrainHeightBlendWeights(weights,heights,heightScale=.20,transition=.14){
 const source=Array.from({length:9},(_,index)=>Math.max(0,finite(weights?.[index]))),height=Array.from({length:9},(_,index)=>clamp(finite(heights?.[index],.5),0,1)),total=source.reduce((sum,value)=>sum+value,0);if(total<=1e-8)return[0,0,0,0,0,0,0,0,1];for(let index=0;index<9;index++)source[index]/=total;const score=source.map((weight,index)=>weight>.001?weight+(height[index]-.5)*heightScale:-10),peak=Math.max(...score),result=source.map((weight,index)=>weight*Math.max(0,score[index]-peak+transition)),adjusted=result.reduce((sum,value)=>sum+value,0);return(adjusted>1e-8?result:source).map(value=>value/(adjusted>1e-8?adjusted:1))
}
function neutralTerrainTexture(system,rgba){const T=system.THREE,texture=new T.DataTexture(new Uint8Array(rgba),1,1,T.RGBAFormat,T.UnsignedByteType);texture.colorSpace=T.NoColorSpace;texture.minFilter=texture.magFilter=T.LinearFilter;texture.generateMipmaps=false;texture.needsUpdate=true;return texture}
const seamDirections=[[1,0],[-1,0],[0,1],[0,-1]];
function terrainEdge(system,cell,p,dx,dy){
 const positions=[],uvs=[],map=system.basemap;
 const add=(x,y,z)=>{
  positions.push(x,y,-z);
  uvs.push((x-map.worldMinX)/(map.worldMaxX-map.worldMinX),(z-map.worldMinY)/(map.worldMaxY-map.worldMinY));
 };
 // The fallback is piecewise linear between the nine 8 m samples.
 const coarse=[];
 for(let i=0;i<=32;i+=4){
  const fx=dx?(dx>0?1:0):i/32,fy=dy?(dy>0?1:0):i/32;
  coarse.push(system.macroHeight(cell,fx,fy)+system.detailAt(cell,fx,fy));
 }
 let ax,az,ay,lower;
 for(let i=0;i<=32;i++){
  const ix=dx?(dx>0?32:0):i,iy=dy?(dy>0?32:0):i,index=iy*33+ix,j=i>>2;
  const x=p.getX(index),z=-p.getZ(index),y=p.getY(index);
  const fallback=mix(coarse[j],coarse[Math.min(8,j+1)],(i&3)*.25);
  if(i&&Math.max(Math.abs(ay-lower),Math.abs(y-fallback))>.03){
   add(ax,ay,az);add(x,y,z);add(ax,lower,az);
   add(x,y,z);add(x,fallback,z);add(ax,lower,az);
  }
  ax=x;az=z;ay=y;lower=fallback;
 }
 return {position:new Float32Array(positions),uv:new Float32Array(uvs)};
}
// Overhead close views and the adaptive contour cap use the same stable
// nearest-cell policy. Evaluate each exact distance once. Reuse the records
// and keep the comparator's result integral even for fractional centres.
function nearestCells(cells,cx,cy,limit,scratch){
 for(let i=0;i<cells.length;i++){
  const row=scratch[i]??={cell:null,d:0},c=cells[i];
  row.cell=c;row.d=Math.hypot((c.x+.5)*64-cx,(c.y+.5)*64-cy);
 }
 scratch.length=cells.length;
 scratch.sort((a,b)=>a.d<b.d?-1:a.d>b.d?1:a.cell.y-b.cell.y||a.cell.x-b.cell.x);
 cells.length=Math.min(cells.length,limit);
 for(let i=0;i<cells.length;i++)cells[i]=scratch[i].cell;
}
// Rank terrain by its projected scale in the current 3D view.
// The coarse height range is a scheduling hint.
// Occlusion, sampling and picking continue to use the actual terrain.
function projectedCells(system,bounds,view,base,candidates){
 const camera=view.camera,m=camera.matrixWorldInverse.elements,p=camera.projectionMatrix.elements;
 // Include the projected footprint beyond the old square at low tilt,
 // without stretching the square used for placements, markers and input.
 const w=camera.matrixWorld.elements,eye=camera.position;
 const reach=4200*p[5]/CLOSE_ENTER_ZOOM;
 const down=w[9]-Math.abs(w[5]/p[5])-Math.abs(w[1]/p[0]);
 const extent=down>0?Math.min(reach,Math.max(0,(eye.y-system.minimum+8)/down)):reach;
 const farX=eye.x-extent*w[8],farY=-eye.z+extent*w[10];
 const dx=extent*(Math.abs(w[0]/p[0])+Math.abs(w[4]/p[5]));
 const dy=extent*(Math.abs(w[2]/p[0])+Math.abs(w[6]/p[5]));
 // Clamp before scanning. A ribbon of viewport left by a resize can
 // briefly have an extreme aspect ratio.
 const g=system.lightingGrid;
 const x0=Math.max(g?.minX??-1024,Math.floor(Math.min(bounds.x0-64,farX-dx,eye.x)/64));
 const x1=Math.min((g?.maxX??1024)-1,Math.floor(Math.max(bounds.x1+64,farX+dx,eye.x)/64));
 const y0=Math.max(g?.minY??-1024,Math.floor(Math.min(bounds.y0-64,farY-dy,-eye.z)/64));
 const y1=Math.min((g?.maxY??1024)-1,Math.floor(Math.max(bounds.y1+64,farY+dy,-eye.z)/64));
 const halfWidth=32*(Math.abs(m[2])+Math.abs(m[10]));
 const rows=system.closeRanking??=[];
 let count=0;
 for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++){
  const c=system.sampleCells?system.cellAt(x*64,y*64):system.byCell.get(x+','+y);
  if(!closeTerrainCellEligible(c,system.closeIndex))continue;
  const a=x*64,b=y*64;
  const low=c.surfaceMin??c.minimum,high=c.surfaceMax??c.maximum;
  const cx=a+32,cy=b+32,cz=(low+high)*.5;
  const z=-(m[2]*cx+m[6]*cz-m[10]*cy+m[14]);
  const spread=halfWidth+(4+(high-low)*.5)*Math.abs(m[6]);
  const original=base&&a>=bounds.x0-128&&b>=bounds.y0-128&&a<=bounds.x1+64&&b<=bounds.y1+64;
  if(!original&&z-spread>reach)continue;
  const visible=view.intersects(a,b,a+64,b+64,low-4,high+4);
  if(!visible&&(!original||!view.intersects(a,b,a+64,b+64,system.minimum-64,system.maximum+64)))continue;
  const row=rows[count]??={cell:null,d:0};
  row.cell=c;
  const dx=cx-view.center.x,dy=cy-view.center.y;
  const focus=dx*dx+dy*dy;
  if(visible){
   const u=Math.abs(m[0]*cx+m[4]*cz-m[8]*cy+m[12])*p[0];
   const v=Math.abs(m[1]*cx+m[5]*cz-m[9]*cy+m[13])*p[5];
   const primary=z-spread<=reach;
   // Give screen-centre cells priority over thin slivers along the edges.
   // The middle third of the remaining view stays centred on the pivot.
   const edge=Math.max(0,u-z,v-z);
   row.d=primary?z+edge*15:10000+Math.sqrt(focus)+(u>z*.37||v>z*.22?500:0);
  }else row.d=30000+Math.sqrt(focus);
  count++;
 }
 rows.length=count;
 rows.sort((a,b)=>a.d-b.d||a.cell.y-b.cell.y||a.cell.x-b.cell.x);
 for(let i=0;i<Math.min(count,CLOSE_CELL_LIMIT);i++)candidates.push(rows[i].cell);
}
function closeTerrainCellEligible(cell,index){return!!cell&&index?.has?.(cell.profileId)}
// Detailed terrain is the dry surface beneath Water.  Lake cells must cover
// their baked raster just like every other cell once their close mesh exists.
function closeTerrainCellOccludesRaster(cell){return!!cell}
function adaptiveContourInterval(zoom){const value=finite(zoom);if(value<4.5)return 0;if(value<10)return 16;if(value<20)return 8;if(value<64)return 4;if(value<160)return 2;return 1}
function appendAdaptiveContours(output,cell,heights,resolution,interval,lift=.12){
 if(!output||!cell||!heights||resolution<2||interval<=0)return output;
 // Edge iteration follows the old SW, SE, NE, NW order, including the
 // pairing of four-way crossings. No corner objects for non-crossing quads.
 const last=resolution-1,edge=(a,b,level)=>Math.abs(b-a)<1e-8?.5:(level-a)/(b-a);
 const hit=(x,z,X,Z,t,h)=>output.push(mix(x,X,t),h,mix(z,Z,t));
 for(let y=0;y<last;y++)for(let x=0;x<last;x++){
  const i=y*resolution+x;
  // Preserve the prior lift round trip at the level inclusion boundary.
  const a=heights[i]+lift-lift,b=heights[i+1]+lift-lift,
   c=heights[i+resolution+1]+lift-lift,d=heights[i+resolution]+lift-lift;
  const low=Math.ceil((Math.min(a,b,c,d)+1e-6)/interval)*interval,high=Math.max(a,b,c,d)-1e-6;
  if(!(low<high))continue;
  const x0=(cell.x+x/last)*64,x1=(cell.x+(x+1)/last)*64,
   z0=-(cell.y+y/last)*64,z1=-(cell.y+(y+1)/last)*64;
  for(let level=low;level<high;level+=interval){
   const h=level+lift;
   if((a<level)!==(b<level))hit(x0,z0,x1,z0,edge(a,b,level),h);
   if((b<level)!==(c<level))hit(x1,z0,x1,z1,edge(b,c,level),h);
   if((c<level)!==(d<level))hit(x1,z1,x0,z1,edge(c,d,level),h);
   if((d<level)!==(a<level))hit(x0,z1,x0,z0,edge(d,a,level),h);
  }
 }
 return output;
}


// Close terrain always has the same 33x33 topology. Pack the original
// Float32 positions, normals and UVs into two texels per vertex and the
// original 65x65 cell weights into two RGBA8 texture arrays. Each layer
// corresponds to one resident cell. A pan normally changes only the ordered
// list of layer numbers. The original meshes remain available to the height,
// selection, contour, seam and decal systems.
const cellGrid=33*33,cellTexels=65*65*4;
function terrainArray(T,array,width,height,linear){
 const texture=new T.DataArrayTexture(array,width,height,CLOSE_CELL_LIMIT);
 texture.type=linear?T.UnsignedByteType:T.FloatType;
 texture.minFilter=texture.magFilter=linear?T.LinearFilter:T.NearestFilter;
 texture.generateMipmaps=false;
 texture.wrapS=texture.wrapT=T.ClampToEdgeWrapping;
 return texture;
}
function cellBatchMaterial(T,source,vertexData,a,b){
 const uniforms={};
 for(const [k,u]of Object.entries(source.uniforms))uniforms[k]={value:u.value};
 uniforms.uCellVertices={value:vertexData};
 uniforms.uWeights0.value=a;uniforms.uWeights1.value=b;
 // Use the very same lighting, blending and material shader. Only its two
 // weight samplers and the vertex attribute source differ in this variant.
 const vertexShader=source.vertexShader
  .replace('attribute float scraplabLakeCell;',`
   attribute vec2 scrapCell;
   uniform highp sampler2DArray uCellVertices;
   flat out float scrapLayer;
  `)
  .replace(/\bposition\b/g,'cellPosition').replace(/\bnormal\b/g,'cellNormal').replace(/\buv\b/g,'cellUv')
  .replace('void main(){',`void main(){
   scrapLayer=scrapCell.x;
   ivec3 address=ivec3((gl_VertexID%33)*2,gl_VertexID/33,int(scrapLayer));
   vec4 p=texelFetch(uCellVertices,address,0);
   vec4 n=texelFetch(uCellVertices,address+ivec3(1,0,0),0);
   vec3 cellPosition=p.xyz,cellNormal=n.xyz;
   vec2 cellUv=vec2(p.w,n.w);
   float scraplabLakeCell=scrapCell.y;
  `);
 const fragmentShader='flat in float scrapLayer;\n'+source.fragmentShader
  .replace(/uniform sampler2D uWeights([01]);/g,'uniform highp sampler2DArray uWeights$1;')
  .replace(/texture2D\(uWeights([01]),vLocalUv\)/g,'texture(uWeights$1,vec3(vLocalUv,scrapLayer))');
 return new T.ShaderMaterial({uniforms,vertexShader,fragmentShader,depthWrite:true,depthTest:true,side:T.FrontSide});
}

function makeCellBatch(T,source,batcher){
 const vertices=terrainArray(T,new Float32Array(cellGrid*8*CLOSE_CELL_LIMIT),66,33,false);
 const first=terrainArray(T,new Uint8Array(cellTexels*CLOSE_CELL_LIMIT),65,65,true);
 const second=terrainArray(T,new Uint8Array(cellTexels*CLOSE_CELL_LIMIT),65,65,true);
 const material=cellBatchMaterial(T,source.material,vertices,first,second);
 const slots=new T.InstancedBufferAttribute(new Float32Array(2*CLOSE_CELL_LIMIT),2).setUsage(T.DynamicDrawUsage);
 const geometry=new T.InstancedBufferGeometry();
 geometry.setAttribute('position',new T.BufferAttribute(new Float32Array(3*cellGrid),3));
 geometry.setAttribute('scrapCell',slots);geometry.setIndex(source.geometry.index.clone());
 const mesh=new T.Mesh(geometry,material);
 mesh.frustumCulled=false;mesh.matrixAutoUpdate=false;mesh.renderOrder=2;
 mesh.name='Overhead terrain cells';mesh.userData.scraplabRenderFacade=true;
 const state={
  mesh,children:[mesh],vertices,first,second,slots,identity:new T.Matrix4(),point:new T.Vector3(),
  entries:new Map(),free:Array.from({length:CLOSE_CELL_LIMIT},(_,i)=>CLOSE_CELL_LIMIT-i-1),
  ordered:[],frame:0,packed:0,ready:false
 };
 const pending=batcher.warmup?.([mesh]);
 if(pending)pending.then(()=>{state.ready=true},()=>{state.failed=true});
 else state.ready=true;
 return state;
}

function fillCellBatch(batch,slot,geometry,w0,w1){
 const a=geometry.attributes,pos=a.position.array,norm=a.normal.array,uv=a.uv.array;
 const data=batch.vertices.image.data,lake=a.scraplabLakeCell.array;
 let out=slot*cellGrid*8;
 for(let i=0;i<cellGrid;i++){
  if(lake[i]!==lake[0])return false;
  data[out++]=pos[3*i];data[out++]=pos[3*i+1];data[out++]=pos[3*i+2];data[out++]=uv[2*i];
  data[out++]=norm[3*i];data[out++]=norm[3*i+1];data[out++]=norm[3*i+2];data[out++]=uv[2*i+1];
 }
 batch.first.image.data.set(w0.image.data,slot*cellTexels);
 batch.second.image.data.set(w1.image.data,slot*cellTexels);
 batch.vertices.addLayerUpdate(slot);batch.first.addLayerUpdate(slot);batch.second.addLayerUpdate(slot);
 batch.packed++;
 return true;
}
function compareCells(a,b){return a.mesh.material.id-b.mesh.material.id||(a.z<b.z?-1:a.z>b.z?1:0)||a.mesh.id-b.mesh.id}
function releaseCellBatch(batch){
 if(!batch)return;
 batch.vertices.dispose();batch.first.dispose();batch.second.dispose();
 batch.mesh.geometry.dispose();batch.mesh.material.dispose();batch.entries.clear();
}

export class TerrainSystem{
 constructor(THREE,group,status){this.surfaceLights=makeSurfaceLights();this.skyLight=new Float32Array(16);this.THREE=THREE;this.parent=group;this.status=status||(()=>{});this.root=new THREE.Group();this.root.name='ScrapLab offline reconstructed game terrain';group.add(this.root);this.surface=new THREE.Group();this.closeSurface=new THREE.Group();this.closeSurface.name='Visible-only installed-material terrain';this.lines=new THREE.Group();this.adaptiveContours=new THREE.Group();this.adaptiveContours.name='Zoom-adaptive detailed contours';this.root.add(this.surface,this.closeSurface,this.lines,this.adaptiveContours);for(const object of[this.root,this.surface,this.closeSurface,this.lines,this.adaptiveContours])staticTerrainTransform(object);this.cells=[];this.byCell=new Map();this.profiles=new Map();this.metadata=new Map();this.instances=[];this.mode='GAME MAP';this.chunkCount=0;this.sampled=false;this.exact=false;this.basemapReady=false;this.basemapError='';this.basemap=null;this.gameMaterial=null;this.detailTiles=new Map();this.detailCache=new Map();this.detailLoads=new Map();this.detailFailures=new Map();this.detailDesired=new Set();this.detailGeneration=0;this.detailRequestKey='';this.maximumDetailTextures=96;this.lastBounds=null;this.lastZoom=0;this.flatteners=[];this.flattenByCell=new Map();this.closePack=null;this.closeIndex=new Map();this.closeProfiles=new Map();this.closeProfileRevision=0;this.closeLoads=new Map();this.closeCellLoads=new Map();this.closePendingProfiles=new Map();this.closeBuildQueue=[];this.closeBuildScheduled=null;this.closeBuildCancel=null;this.closeBuildDraining=false;this.closeMeshes=new Map();this.closeGeometryCache=new Map();this.closeGeometryMetadata=new WeakMap();this.closeGeometryCacheBytes=0;this.closeGeometryCacheHits=0;this.closeGeometryCacheMisses=0;this.closeGeometryCacheInvalidations=0;this.closeGeometryCacheEvictions=0;this.closeDesired=new Set();this.baseCellRanges=new Map();this.closeCoveredCells=new Set();this.closeRequestKey='';this.closeActive=false;this.closeBlendValue=0;this.closeAtlas=null;this.closeNormalAtlas=null;this.closeAsgAtlas=null;this.closeAtlasPromise=null;this.closeSurfaceAtlasPromise=null;this.closeFailure='';this.closeDetailFailure='';this.closeDisposed=false;this.closeSequence=0;this.closeRangeRequests=0;this.closeRangeHits=0;this.closeRangeBytes=0;this.closeProfileReuse=0;this.closeStale=0;this.contourVisit=0;this.adaptiveContourInputKey='';this.adaptiveContourCache=new Map();this.adaptiveContourCacheRevision=0;this.adaptiveContourMesh=null;this.adaptiveContourTimer=null;this.adaptiveContourCells=0;this.adaptiveContourDetailedCells=0;this.adaptiveContourInterval=0;this.tga=new TGALoader();this.topographicMaterial=new THREE.MeshStandardMaterial({vertexColors:true,roughness:.94,metalness:0});this.debugMaterial=new THREE.MeshStandardMaterial({vertexColors:true,roughness:1,metalness:0})}
 async build(snapshot,world,{signal}={}){
  this.buildSignal=signal;signal?.throwIfAborted();this.clearCloseGeometryCache();
  this.world=world;this.cells=(v(snapshot,'terrainCells','TerrainCells')||[]).map(normalizedCell);for(const c of this.cells)this.byCell.set(`${c.x},${c.y}`,c);
  this.lightingGrid=lightingCornerGrid(this.cells);
  for(const raw of(v(snapshot,'terrainSurfaceProfiles','TerrainSurfaceProfiles')||[])){const p=normalizedProfile(raw);if(p.id)this.profiles.set(p.id,p)}
  const fidelity=String(v(snapshot,'terrainFidelity','TerrainFidelity')||'SCHEMATIC').toUpperCase();this.exact=this.cells.length>0&&!fidelity.includes('SCHEMATIC');this.sampled=this.exact&&this.profiles.size>0&&this.cells.every(c=>this.profiles.has(c.profileId));
  if(!this.exact){this.buildSchematic();return}
  try{const data=await mapJson('api/terrain/catalog',{signal});{for(const item of(v(data,'tiles','Tiles')||[]))this.metadata.set(String(v(item,'uuid','Uuid')).toLowerCase(),{category:v(item,'category','Category')||'UNKNOWN TILE',size:Math.max(1,finite(v(item,'tileSize','TileSize'),1)|0)})}}catch{}
  signal?.throwIfAborted();this.prepareInstances();this.minimum=Infinity;this.maximum=-Infinity;
  if(this.sampled)await this.loadBasemap(snapshot);
  signal?.throwIfAborted();
  this.installGrid();
  await this.buildChunks();
  signal?.throwIfAborted();this.buildOverlays();this.applyMode(this.basemapReady?'GAME MAP':'TOPOGRAPHIC');
  this.status(this.basemapReady?'1 METER TILED BASEMAP READY':this.basemapError?`BASEMAP UNAVAILABLE · ${this.basemapError}`:'COARSE TERRAIN FALLBACK READY')
 }
 buildSchematic(){const b=v(this.world,'bounds','Bounds'),xmin=finite(v(b,'xMin','XMin'))*64,xmax=(finite(v(b,'xMax','XMax'))+1)*64,ymin=finite(v(b,'yMin','YMin'))*64,ymax=(finite(v(b,'yMax','YMax'))+1)*64;const mesh=new this.THREE.Mesh(new this.THREE.PlaneGeometry(xmax-xmin,ymax-ymin),new this.THREE.MeshStandardMaterial({color:0x172923,roughness:1}));mesh.rotation.x=-Math.PI/2;mesh.position.set((xmin+xmax)/2,-5,-(ymin+ymax)/2);mesh.userData.terrain=true;staticTerrainTransform(mesh);this.surface.add(mesh);this.minimum=0;this.maximum=0;this.status('SCHEMATIC TERRAIN READY')}
 prepareInstances(){const seen=new Set();for(const c of this.cells){const meta=this.metadata.get(c.uuid)||{category:'UNKNOWN TILE',size:Math.max(1,c.offsetX+1,c.offsetY+1)},size=Math.max(1,meta.size,c.offsetX+1,c.offsetY+1),origin=tileOrigin(c,size),key=c.groupId?`${c.groupId}:${c.uuid}:${c.rotation}:${origin.x}:${origin.y}`:`${c.x}:${c.y}:${c.uuid}:${c.rotation}`;if(seen.has(key))continue;seen.add(key);this.instances.push({key,uuid:c.uuid,size,origin,rotation:c.rotation,category:meta.category})}}
 async loadBasemap(snapshot){
  const raw=v(snapshot,'terrainBasemap','TerrainBasemap');
  try{
   if(!raw)throw new Error('derived basemap descriptor is missing');
   const route=String(v(raw,'route','Route')||''),routeMatch=route.match(/^terrain-derived\/basemap-([0-9a-f]{12})\.png$/),width=finite(v(raw,'width','Width')),height=finite(v(raw,'height','Height')),meters=finite(v(raw,'metersPerPixel','MetersPerPixel')),detailMeters=finite(v(raw,'detailMetersPerPixel','DetailMetersPerPixel')),detailWidth=finite(v(raw,'detailWidth','DetailWidth'))|0,detailHeight=finite(v(raw,'detailHeight','DetailHeight'))|0,tilePixels=finite(v(raw,'tilePixels','TilePixels'))|0,tileColumns=finite(v(raw,'tileColumns','TileColumns'))|0,tileRows=finite(v(raw,'tileRows','TileRows'))|0,worldMinX=finite(v(raw,'worldMinX','WorldMinX'),NaN),worldMaxX=finite(v(raw,'worldMaxX','WorldMaxX'),NaN),worldMinY=finite(v(raw,'worldMinY','WorldMinY'),NaN),worldMaxY=finite(v(raw,'worldMaxY','WorldMaxY'),NaN),validBounds=Number.isFinite(worldMinX)&&Number.isFinite(worldMaxX)&&Number.isFinite(worldMinY)&&Number.isFinite(worldMaxY)&&worldMaxX>worldMinX&&worldMaxY>worldMinY;
   if(!routeMatch||width<=0||height<=0||meters!==2||detailMeters!==1||detailWidth!==width*2||detailHeight!==height*2||tilePixels!==512||tileColumns!==Math.ceil(detailWidth/tilePixels)||tileRows!==Math.ceil(detailHeight/tilePixels)||!validBounds||Math.abs((worldMaxX-worldMinX)/meters-width)>.01||Math.abs((worldMaxY-worldMinY)/meters-height)>.01)throw new Error('tiled basemap descriptor is invalid');
   const tiles=(v(raw,'tiles','Tiles')||[]).map(normalizedBasemapTile),seen=new Set();if(tiles.length!==tileColumns*tileRows)throw new Error('tiled basemap index is incomplete');
   for(const tile of tiles){const key=`${tile.column},${tile.row}`,expectedWidth=Math.min(tilePixels,detailWidth-tile.column*tilePixels),expectedHeight=Math.min(tilePixels,detailHeight-tile.row*tilePixels),expectedRoute=`terrain-derived/basemap-${routeMatch[1]}-${tile.column}-${tile.row}.png`;if(tile.column<0||tile.row<0||tile.column>=tileColumns||tile.row>=tileRows||tile.width!==expectedWidth||tile.height!==expectedHeight||tile.route!==expectedRoute||seen.has(key))throw new Error('tiled basemap entry is invalid');seen.add(key);this.detailTiles.set(key,tile)}
    this.status('LOADING 2 METER OVERVIEW + 1 METER TILE INDEX');const texture=await mapTexture(this.THREE,route,{signal:this.buildSignal});if(texture.image?.width!==width||texture.image?.height!==height){texture.dispose();throw new Error('derived basemap overview dimensions do not match its descriptor')}texture.colorSpace=this.THREE.SRGBColorSpace;texture.minFilter=this.THREE.LinearMipmapLinearFilter;texture.magFilter=this.THREE.LinearFilter;texture.generateMipmaps=true;texture.anisotropy=8;this.gameMaterial=installCloseCoverageDiscard(new this.THREE.MeshBasicMaterial({map:texture,color:0xffffff}));this.basemap={route,width,height,meters,detailMeters,detailWidth,detailHeight,tilePixels,tileColumns,tileRows,worldMinX,worldMaxX,worldMinY,worldMaxY,sha256:String(v(raw,'sha256','Sha256')||''),paletteSource:String(v(raw,'paletteSource','PaletteSource')||''),waterFidelity:String(v(raw,'waterFidelity','WaterFidelity')||''),bakedLiquidKinds:(v(raw,'bakedLiquidKinds','BakedLiquidKinds')||[]).map(value=>String(value||'').toUpperCase()),bakedLiquidPlacementCount:finite(v(raw,'bakedLiquidPlacementCount','BakedLiquidPlacementCount'))|0,bakedChemicalPlacementCount:finite(v(raw,'bakedChemicalPlacementCount','BakedChemicalPlacementCount'))|0,bakedOilPlacementCount:finite(v(raw,'bakedOilPlacementCount','BakedOilPlacementCount'))|0,rendererVersion:String(v(raw,'rendererVersion','RendererVersion')||'')};this.configureCloseTerrain(raw);this.basemapReady=true;this.basemapError=''
  }catch(error){if(this.buildSignal?.aborted)throw error;this.basemapReady=false;this.gameMaterial=null;this.detailTiles.clear();this.basemapError=error?.message||String(error);console.error('ScrapLab derived basemap unavailable:',error)}
 }
 configureCloseTerrain(raw){
  this.clearCloseGeometryCache();this.closeIndex.clear();this.flatteners=(v(raw,'flattenVolumes','FlattenVolumes')||[]).map(normalizedFlattener).filter(item=>Number.isFinite(item.x)&&Number.isFinite(item.y)&&item.radius>0);this.flattenByCell.clear();
  for(const item of this.flatteners){
   const span=item.localOnly?0:1,reach=item.radius*2;
   const minX=Math.max(item.cellX-span,Math.floor((item.x-reach)/64)),maxX=Math.min(item.cellX+span,Math.floor((item.x+reach)/64));
   const minY=Math.max(item.cellY-span,Math.floor((item.y-reach)/64)),maxY=Math.min(item.cellY+span,Math.floor((item.y+reach)/64));
   for(let y=minY;y<=maxY;y++)for(let x=minX;x<=maxX;x++){
    const key=`${x},${y}`;if(!this.flattenByCell.has(key))this.flattenByCell.set(key,[]);this.flattenByCell.get(key).push(item);
   }
  }
  const rawPack=v(raw,'closeTerrain','CloseTerrain');if(!rawPack){this.closeFailure='Close terrain pack is missing';return}
  const route=String(v(rawPack,'route','Route')||''),byteLength=finite(v(rawPack,'byteLength','ByteLength'))|0,heightResolution=finite(v(rawPack,'heightResolution','HeightResolution'))|0,materialResolution=finite(v(rawPack,'materialResolution','MaterialResolution'))|0,recordBytes=finite(v(rawPack,'recordBytes','RecordBytes'))|0,profiles=(v(rawPack,'profiles','Profiles')||[]).map(normalizedCloseProfile);
  if(!/^terrain-derived\/close-[0-9a-f]{12}\.bin$/.test(route)||byteLength<=0||heightResolution!==33||materialResolution!==65||recordBytes!==33*33*4+65*65*8||!profiles.length){this.closeFailure='Close terrain descriptor is invalid';return}
  let expected=0,valid=true;for(const item of profiles){if(!item.id||item.offset!==expected||item.length!==recordBytes){valid=false;break}this.closeIndex.set(item.id,item);expected+=item.length}if(!valid||expected!==byteLength){this.closeIndex.clear();this.closeFailure='Close terrain profile index is invalid';return}
  this.closePack={route,byteLength,heightResolution,materialResolution,recordBytes,sha256:String(v(rawPack,'sha256','Sha256')||'')};this.closeFailure=''
 }
 flattenElevation(c,fx,fy,elevation){const list=this.flattenByCell.get(c.gridKey??`${c.x},${c.y}`);if(!list?.length)return elevation;return applyFlattenVolumes(elevation,(c.x+fx)*64,(c.y+fy)*64,list)}
 macroHeight(c,fx,fy){
  const q=c.corners;
  const elevation=this.lightingGrid?smoothLightingElevation(this.lightingGrid,(c.x+fx)*64,(c.y+fy)*64):
   mix(mix(q.sw.elevation,q.se.elevation,fx),mix(q.nw.elevation,q.ne.elevation,fx),fy);
  return this.flattenElevation(c,fx,fy,elevation)+c.cliffHeight;
 }
 lightingHeightAt(x,y){
  const grid=this.lightingGrid;
  if(grid){x=clamp(x,grid.minX*64,grid.maxX*64-1e-7);y=clamp(y,grid.minY*64,grid.maxY*64-1e-7)}
  const c=this.cellAt(x,y);if(!c)return 0;
  const fx=x/64-c.x,fy=y/64-c.y;
  // Preloaded profiles make shading independent of asynchronous close loads.
  return this.macroHeight(c,fx,fy)+this.detailAt(c,fx,fy);
 }
 lightingNormalAt(x,y){const radius=4,dx=this.lightingHeightAt(x+radius,y)-this.lightingHeightAt(x-radius,y),dy=this.lightingHeightAt(x,y+radius)-this.lightingHeightAt(x,y-radius);return new this.THREE.Vector3(-dx/(2*radius),1,dy/(2*radius)).normalize()}
 fullDetailAt(c,fx,fy,profile){
  if(!profile?.heights)return this.detailAt(c,fx,fy);
  const x=clamp(fx,0,1)*32,y=clamp(fy,0,1)*32,x0=Math.floor(x),y0=Math.floor(y),x1=Math.min(32,x0+1),y1=Math.min(32,y0+1),r=c.rotation,h=profile.heights;
  return mix(mix(h[heightIndex(x0,y0,r,33)],h[heightIndex(x1,y0,r,33)],x-x0),mix(h[heightIndex(x0,y1,r,33)],h[heightIndex(x1,y1,r,33)],x-x0),y-y0)
 }
 // A profile contains exactly one 33² height grid and two interleaved
 // 65² weight grids. Keep pristine bytes separate from active profiles so
 // the LRU cannot change terrain sampling, contour tier or GPU residency.
 async closeProfileBytes(id,meta){
  const {route,sha256,byteLength}=this.closePack;
  const cache=this.closeRanges??=new Map();
  const prior=cache.get(id);
  if(prior&&prior.route===route&&prior.sha256===sha256&&prior.byteLength===byteLength&&
      prior.offset===meta.offset&&prior.buffer.byteLength===meta.length){
   cache.delete(id);cache.set(id,prior);this.closeRangeHits++;
   return prior.buffer;
  }
  const end=meta.offset+meta.length-1;
  const response=await fetch(route,{cache:'force-cache',headers:{Range:`bytes=${meta.offset}-${end}`}});
  if(response.status!==206)throw new Error(`Close terrain range returned ${response.status}`);
  const buffer=await response.arrayBuffer();
  if(this.closeDisposed)throw new Error('Close terrain disposed');
  if(buffer.byteLength!==meta.length)throw new Error(`Close terrain profile ${id} is truncated`);
  this.closeRangeRequests++;this.closeRangeBytes+=buffer.byteLength;
  if(buffer.byteLength===33*33*4+65*65*8){
   cache.delete(id);cache.set(id,{route,sha256,byteLength,offset:meta.offset,buffer});
   if(cache.size>CLOSE_RANGE_LIMIT)cache.delete(cache.keys().next().value);
  }
  return buffer;
 }
 async loadCloseProfile(id){
  const cached=this.closeProfiles.get(id);
  if(cached){cached.used=++this.closeSequence;this.closeProfileReuse++;return cached}
  if(this.closeLoads.has(id))return this.closeLoads.get(id);
  const meta=this.closeIndex.get(id);
  if(!meta||!this.closePack)throw new Error(`Close terrain profile ${id} is not indexed`);
  const task=this.closeProfileBytes(id,meta).then(buffer=>{
   if(this.closeDisposed)throw new Error('Close terrain disposed');
   const heightCount=33*33,heights=new Float32Array(heightCount),view=new DataView(buffer);
   for(let i=0;i<heightCount;i++)heights[i]=view.getFloat32(i*4,true);
   // Copy complete RGBA pixels. Both ends have native byte order, so
   // each four-byte texel is preserved without converting its channels.
   const texels=65*65,packed=new Uint32Array(buffer,heightCount*4,texels*2);
   const first=new Uint32Array(texels),second=new Uint32Array(texels);
   for(let i=0;i<texels;i++){first[i]=packed[i*2];second[i]=packed[i*2+1]}
   const T=this.THREE;
   const weights0=new T.DataTexture(new Uint8Array(first.buffer),65,65,T.RGBAFormat,T.UnsignedByteType);
   const weights1=new T.DataTexture(new Uint8Array(second.buffer),65,65,T.RGBAFormat,T.UnsignedByteType);
   for(const texture of[weights0,weights1]){
    texture.minFilter=texture.magFilter=T.LinearFilter;texture.generateMipmaps=false;
    texture.wrapS=texture.wrapT=T.ClampToEdgeWrapping;texture.needsUpdate=true;
   }
   const value={id,heights,weights0,weights1,material:null,used:++this.closeSequence};
   this.closeProfiles.set(id,value);this.closeProfileRevision++;
   return value;
  }).finally(()=>this.closeLoads.delete(id));
  this.closeLoads.set(id,task);
  return task;
 }
 async ensureCloseAtlas(){
  if(this.closeAtlas)return this.closeAtlas;if(this.closeAtlasPromise)return this.closeAtlasPromise;
  this.closeAtlasPromise=(async()=>{this.status('LOADING INSTALLED TERRAIN COLOR DETAIL');const response=await fetch('api/terrain/materials',{cache:'force-cache'});if(!response.ok)throw new Error(`Terrain material catalog failed (${response.status})`);const data=await response.json(),layers=(v(data,'layers','Layers')||[]).slice().sort((a,b)=>finite(v(a,'index','Index'))-finite(v(b,'index','Index'))),diffusePair=['diffuseRoute','DiffuseRoute'];if(layers.length!==9||layers.some((item,index)=>finite(v(item,'index','Index'))!==index||!v(item,diffusePair[0],diffusePair[1])))throw new Error('Nine installed terrain diffuse maps are required');this.closeNormalAtlas=neutralTerrainTexture(this,[128,128,255,255]);this.closeAsgAtlas=neutralTerrainTexture(this,[255,128,0,255]);this.closeAtlas=await buildTerrainMaterialAtlas(this,layers,diffusePair,this.THREE.SRGBColorSpace);this.status('INSTALLED TERRAIN COLOR DETAIL READY');this.scheduleCloseSurfaceAtlases(layers);return this.closeAtlas})().catch(error=>{this.closeAtlas?.dispose?.();this.closeNormalAtlas?.dispose?.();this.closeAsgAtlas?.dispose?.();this.closeAtlas=this.closeNormalAtlas=this.closeAsgAtlas=null;this.closeFailure=error?.message||String(error);this.closeAtlasPromise=null;throw error});return this.closeAtlasPromise
 }
 scheduleCloseSurfaceAtlases(layers){
  if(this.closeSurfaceAtlasPromise||this.closeDisposed)return;const start=()=>{if(this.closeDisposed)return;this.closeSurfaceAtlasPromise=this.loadCloseSurfaceAtlases(layers)};if(typeof requestIdleCallback==='function')requestIdleCallback(start,{timeout:750});else setTimeout(start,32)
 }
 async loadCloseSurfaceAtlases(layers){
  let normal=null,asg=null;try{if(layers.some(item=>!v(item,'normalRoute','NormalRoute')||!v(item,'asgRoute','AsgRoute')))throw new Error('Installed terrain surface companion maps are incomplete');normal=await buildTerrainMaterialAtlas(this,layers,['normalRoute','NormalRoute'],this.THREE.NoColorSpace);asg=await buildTerrainMaterialAtlas(this,layers,['asgRoute','AsgRoute'],this.THREE.NoColorSpace);if(this.closeDisposed){normal.dispose();asg.dispose();return}const oldNormal=this.closeNormalAtlas,oldAsg=this.closeAsgAtlas;this.closeNormalAtlas=normal;this.closeAsgAtlas=asg;for(const profile of this.closeProfiles.values())if(profile.material){profile.material.uniforms.uNormalAtlas.value=normal;profile.material.uniforms.uAsgAtlas.value=asg}oldNormal?.dispose?.();oldAsg?.dispose?.();this.closeDetailFailure='';this.status('INSTALLED TERRAIN SURFACE DETAIL READY')}catch(error){normal?.dispose?.();asg?.dispose?.();this.closeDetailFailure=error?.message||String(error);console.warn('Close terrain retained color detail with neutral surface maps:',error)}
 }
 // Keep the lake cutout identical to liquidDepthMaterial. The sampled
 // overview is linearized by the GPU, so a raw-SRGB brightness cutoff would
 // expose close terrain through the darker parts of the same body of water.
 shaderInputs(){
  if(!this.basemap||!this.gameMaterial?.map)return [];
  const material=this.closeMaterial({});
  return [material,cellBatchMaterial(this.THREE,material,null,null,null)];
 }
 closeMaterial(profile){
  if(profile.material)return profile.material;const T=this.THREE,material=new T.ShaderMaterial({uniforms:{slLamps:{value:this.surfaceLights??=makeSurfaceLights()},slScene:{value:this.skyLight??=new Float32Array(16)},uAtlas:{value:this.closeAtlas},uNormalAtlas:{value:this.closeNormalAtlas},uAsgAtlas:{value:this.closeAsgAtlas},uWeights0:{value:profile.weights0},uWeights1:{value:profile.weights1},uOverview:{value:this.gameMaterial.map},uMapBounds:{value:new T.Vector4(this.basemap.worldMinX,this.basemap.worldMinY,this.basemap.worldMaxX-this.basemap.worldMinX,this.basemap.worldMaxY-this.basemap.worldMinY)},uBlend:{value:this.closeBlendValue},uTextureMeters:{value:TERRAIN_TEXTURE_PERIOD_METERS}},vertexShader:`attribute float scraplabLakeCell;varying float vScraplabLakeCell;varying vec2 vLocalUv;varying vec2 vWorldMeters;varying vec2 vMapUv;varying vec3 vTerrainNormal;varying float vGroundHeight;varying float vDepthScale;uniform vec4 uMapBounds;void main(){vDepthScale=4200.0*projectionMatrix[1][1];vScraplabLakeCell=scraplabLakeCell;vLocalUv=uv;vGroundHeight=position.y;vWorldMeters=position.xz*vec2(1.0,-1.0);vMapUv=(vWorldMeters-uMapBounds.xy)/uMapBounds.zw;vTerrainNormal=normalize((vec4(normalMatrix*normal,0.0)*viewMatrix).xyz);gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}`,fragmentShader:`uniform sampler2D uAtlas;uniform sampler2D uNormalAtlas;uniform sampler2D uAsgAtlas;uniform sampler2D uWeights0;uniform sampler2D uWeights1;uniform sampler2D uOverview;uniform float uBlend;varying float vDepthScale;uniform float uTextureMeters;varying float vScraplabLakeCell;varying vec2 vLocalUv;varying vec2 vWorldMeters;varying vec2 vMapUv;varying vec3 vTerrainNormal;varying float vGroundHeight;${SURFACE_LIGHTS}uniform vec4 slScene[4];${TERRAIN_RELIEF_LIGHTING}vec4 layer(sampler2D atlas,float index){vec2 cell=vec2(mod(index,3.0),2.0-floor(index/3.0)),local=fract(vWorldMeters/uTextureMeters);local=(vec2(16.0)+clamp(local,vec2(0.002),vec2(0.998))*480.0)/512.0;vec2 dx=dFdx(vWorldMeters/uTextureMeters)*(480.0/1536.0),dy=dFdy(vWorldMeters/uTextureMeters)*(480.0/1536.0);float footprint=max(length(dx),length(dy))*1536.0;float limit=min(1.0,16.0/max(1.0,footprint));return textureGrad(atlas,(cell+local)/3.0,dx*limit,dy*limit);}float score(float weight,float height){return weight>.001?weight+(height-.5)*.20:-10.0;}float selected(float weight,float height,float peak){return weight*max(0.0,score(weight,height)-peak+.14);}void main(){vec4 a=texture2D(uWeights0,vLocalUv),b=texture2D(uWeights1,vLocalUv);float w8=max(0.0,1.0-dot(a,vec4(1.0))-dot(b,vec4(1.0))),rawTotal=max(.0001,dot(a,vec4(1.0))+dot(b,vec4(1.0))+w8);a/=rawTotal;b/=rawTotal;w8/=rawTotal;vec4 d0=layer(uAtlas,0.0),d1=layer(uAtlas,1.0),d2=layer(uAtlas,2.0),d3=layer(uAtlas,3.0),d4=layer(uAtlas,4.0),d5=layer(uAtlas,5.0),d6=layer(uAtlas,6.0),d7=layer(uAtlas,7.0),d8=layer(uAtlas,8.0);float s0=score(a.r,d0.a),s1=score(a.g,d1.a),s2=score(a.b,d2.a),s3=score(a.a,d3.a),s4=score(b.r,d4.a),s5=score(b.g,d5.a),s6=score(b.b,d6.a),s7=score(b.a,d7.a),s8=score(w8,d8.a),peak=max(max(max(max(s0,s1),max(s2,s3)),max(max(s4,s5),max(s6,s7))),s8);float q0=selected(a.r,d0.a,peak),q1=selected(a.g,d1.a,peak),q2=selected(a.b,d2.a,peak),q3=selected(a.a,d3.a,peak),q4=selected(b.r,d4.a,peak),q5=selected(b.g,d5.a,peak),q6=selected(b.b,d6.a,peak),q7=selected(b.a,d7.a,peak),q8=selected(w8,d8.a,peak),total=q0+q1+q2+q3+q4+q5+q6+q7+q8;if(total<.0001){q0=a.r;q1=a.g;q2=a.b;q3=a.a;q4=b.r;q5=b.g;q6=b.b;q7=b.a;q8=w8;total=1.0;}vec3 game=(d0.rgb*q0+d1.rgb*q1+d2.rgb*q2+d3.rgb*q3+d4.rgb*q4+d5.rgb*q5+d6.rgb*q6+d7.rgb*q7+d8.rgb*q8)/total;float dominant=0.0,best=q0;if(q1>best){best=q1;dominant=1.0;}if(q2>best){best=q2;dominant=2.0;}if(q3>best){best=q3;dominant=3.0;}if(q4>best){best=q4;dominant=4.0;}if(q5>best){best=q5;dominant=5.0;}if(q6>best){best=q6;dominant=6.0;}if(q7>best){best=q7;dominant=7.0;}if(q8>best){dominant=8.0;}vec3 detailNormal=normalize(layer(uNormalAtlas,dominant).rgb*2.0-1.0);vec3 asg=layer(uAsgAtlas,dominant).rgb;float microLight=mix(.94,1.06,clamp(dot(detailNormal,normalize(vec3(-.34,.42,.84)))*.5+.5,0.0,1.0)),ao=mix(.90,1.0,asg.r),lightGeometry=.91*terrainReliefLight(vTerrainNormal),nonGrass=clamp(1.0-(q7+q8)/total,0.0,1.0),sand=clamp(q1/total,0.0,1.0),luma=dot(game,vec3(.2126,.7152,.0722));game=mix(game,mix(game,vec3(luma),.18)*1.08,sand);vec3 lifted=min(vec3(1.0),pow(max(game,vec3(0.0)),vec3(.94))*1.04);game=mix(game,lifted,nonGrass);vec3 keyLight=vec3(lightGeometry);if(slScene[0].w>.5){keyLight=slScene[2].rgb+slScene[3].rgb*max(0.,dot(normalize(vTerrainNormal),slScene[0].xyz));}game*=(keyLight+surfaceLamps(vec3(vWorldMeters.x,vGroundHeight,-vWorldMeters.y),normalize(vTerrainNormal)))*microLight*ao;vec3 overview=texture2D(uOverview,clamp(vMapUv,vec2(0.0),vec2(1.0))).rgb;float waterLike=step(overview.r*1.50,overview.b)*step(overview.g*1.18,overview.b)*step(.018,overview.b);if(vScraplabLakeCell>.5&&waterLike>.5)discard;if(slScene[0].w>.5)overview*=slScene[1].rgb;float detailBlend=isOrthographic?uBlend:max(uBlend,smoothstep(12.,16.,vDepthScale*gl_FragCoord.w));gl_FragColor=vec4(mix(overview,game,detailBlend),1.0);\n#include <tonemapping_fragment>\n#include <colorspace_fragment>\n}`,depthTest:true,depthWrite:true,side:T.FrontSide,polygonOffset:false});material.userData.scraplabCloseTerrain=true;material.userData.scraplabTerrainLighting='WORLD_SUN_RELIEF_V1';material.userData.scraplabInstalledMaterialSet='DIFFUSE_HEIGHT_NORMAL_ASG';material.userData.scraplabDerivativeSafeAtlas='WORLD_GRADIENT_PADDED_MIPS';material.userData.scraplabLakePixelCutout=true;material.userData.scraplabWaterMaskColorSpace='LINEAR_SRGB_SAFE_V2';profile.material=material;return material
 }
 // Only evicted geometry is retained. Profiles, texture weights, materials and
 // active-cell membership keep their existing limits and availability rules.
 // Exact input values also catch in-place height/flatten edits; object identity
 // alone would miss edits and prevent reuse after an identical profile reload.
 closeGeometryInputs(cell,profile){
  const inputs=[this.world,v(this.world,'id','Id'),this.closePack?.route,this.closePack?.sha256,this.closePack?.byteLength,
   cell.x,cell.y,cell.profileId,profile.id,profile.version,this.sampled,this.macroHeight,this.lightingNormalAt,this.lightingHeightAt,this.flattenElevation,this.detailAt,this.sampleAt];
  // Keep profile arrays packed. Read them in place on hits and copy only
  // on a miss, so in-place edits are still detected on the next visit.
  const samples=[];
  const heights=p=>{inputs.push(p?.resolution,p?.version,p?.heights?.length);if(p?.heights?.length)samples.push(p.heights)};
  const cellInputs=c=>{
   inputs.push(!!c);if(!c)return;
   inputs.push(c.x,c.y,c.rotation,c.flags,c.cliffHeight,c.profileId);for(const name of['sw','se','nw','ne'])inputs.push(c.corners?.[name]?.elevation);
   const volumes=this.flattenByCell.get(`${c.x},${c.y}`)||[];inputs.push(volumes.length);
   for(const f of volumes)inputs.push(f.x,f.y,f.radius,f.target,f.localOnly,f.cellX,f.cellY);
  };
  cellInputs(cell);heights(profile);
  // Central differences sample up to 4 m outside this cell. Capture every coarse
  // profile and flatten input they can read, plus the elevation grid's outer ring.
  const grid=this.lightingGrid,x0=cell.x*64-4,x1=(cell.x+1)*64+4,y0=cell.y*64-4,y1=(cell.y+1)*64+4;
  const minX=grid?clamp(x0,grid.minX*64,grid.maxX*64-1e-7):x0,maxX=grid?clamp(x1,grid.minX*64,grid.maxX*64-1e-7):x1;
  const minY=grid?clamp(y0,grid.minY*64,grid.maxY*64-1e-7):y0,maxY=grid?clamp(y1,grid.minY*64,grid.maxY*64-1e-7):y1;
  for(let y=Math.floor(minY/64);y<=Math.floor(maxY/64);y++)for(let x=Math.floor(minX/64);x<=Math.floor(maxX/64);x++){
   const neighbor=this.byCell.get(`${x},${y}`);cellInputs(neighbor);if(neighbor&&this.sampled)heights(this.profiles.get(neighbor.profileId));
  }
  inputs.push(grid);
  if(grid){
   inputs.push(grid.minX,grid.minY,grid.maxX,grid.maxY,grid.columns,grid.rows);
   const firstX=Math.min(grid.columns-2,Math.floor(minX/64-grid.minX))-1,lastX=Math.min(grid.columns-2,Math.floor(maxX/64-grid.minX))+2;
   const firstY=Math.min(grid.rows-2,Math.floor(minY/64-grid.minY))-1,lastY=Math.min(grid.rows-2,Math.floor(maxY/64-grid.minY))+2;
   for(let y=firstY;y<=lastY;y++)for(let x=firstX;x<=lastX;x++){const i=clamp(y,0,grid.rows-1)*grid.columns+clamp(x,0,grid.columns-1);inputs.push(grid.counts[i],grid.values[i])}
  }
  return {metadata:inputs,samples};
 }
 clearCloseGeometryCache(){
  for(const entry of this.closeGeometryCache.values())entry.geometry.dispose();
  this.closeGeometryCache.clear();this.closeGeometryCacheBytes=0;
 }
 retainCloseGeometry(key,geometry){
  const metadata=this.closeGeometryMetadata.get(geometry);
  if(this.closeDisposed||!metadata||metadata.bytes>CLOSE_GEOMETRY_CACHE_BYTES){geometry.dispose();return}
  const previous=this.closeGeometryCache.get(key);
  if(previous){this.closeGeometryCacheBytes-=previous.bytes;this.closeGeometryCache.delete(key);if(previous.geometry!==geometry)previous.geometry.dispose()}
  this.closeGeometryCache.set(key,{geometry,...metadata});this.closeGeometryCacheBytes+=metadata.bytes;
  while(this.closeGeometryCache.size>CLOSE_GEOMETRY_CACHE_LIMIT||this.closeGeometryCacheBytes>CLOSE_GEOMETRY_CACHE_BYTES){
   const [oldKey,old]=this.closeGeometryCache.entries().next().value;this.closeGeometryCache.delete(oldKey);this.closeGeometryCacheBytes-=old.bytes;old.geometry.dispose();this.closeGeometryCacheEvictions++;
  }
 }
 createCloseMesh(c,profile){
  const T=this.THREE,key=`${c.x},${c.y}`,inputs=this.closeGeometryInputs(c,profile),cached=this.closeGeometryCache.get(key);let geometry;
  if(cached){
   this.closeGeometryCache.delete(key);this.closeGeometryCacheBytes-=cached.bytes;
   if(sameCloseInputs(inputs,cached.inputs)){geometry=cached.geometry;this.closeGeometryCacheHits++}
   else{cached.geometry.dispose();this.closeGeometryCacheInvalidations++}
  }
  if(!geometry){
   this.closeGeometryCacheMisses++;
   const resolution=33,last=32,vertices=resolution*resolution;
   const positions=new T.Float32BufferAttribute(vertices*3,3),normals=new T.Float32BufferAttribute(vertices*3,3);
   const uvs=new T.Float32BufferAttribute(vertices*2,2),indices=new Uint16Array(last*last*6);
   // Central differences at the 2 m vertices share most of their samples.
   // Preserve double precision and the 4 m halo across cell boundaries. Avoid
   // sampling the four unused corner blocks outside the original stencil.
   const stride=resolution+4,xyz=positions.array,uv=uvs.array,lighting=normals.array;
   const field=this.lightingNormalAt===TerrainSystem.prototype.lightingNormalAt?buildLightingField(this,c):null;
   for(let iy=0;iy<resolution;iy++)for(let ix=0;ix<resolution;ix++){
    const fx=ix/last,fy=iy/last,sample=heightIndex(ix,iy,c.rotation,resolution);
    const rx=sample%resolution,ry=Math.floor(sample/resolution);
    const worldX=(c.x+fx)*64,worldY=(c.y+fy)*64,height=this.macroHeight(c,fx,fy)+profile.heights[sample];
    const index=iy*resolution+ix,t=index*3;
    xyz[t]=worldX;xyz[t+1]=height;xyz[t+2]=-worldY;
    uv[index*2]=rx/last;uv[index*2+1]=ry/last;
    if(field){
     const k=(iy+2)*stride+ix+2,dx=field[k+2]-field[k-2],dy=field[k+2*stride]-field[k-2*stride];
     // Match Vector3.normalize in double precision up to the float write.
     const x=-dx/8,z=dy/8,f=1/(Math.sqrt(x*x+1+z*z)||1);
     lighting[t]=x*f;lighting[t+1]=f;lighting[t+2]=z*f;
    }else this.lightingNormalAt(worldX,worldY).toArray(lighting,t);
   }
   for(let iy=0,i=0;iy<last;iy++)for(let ix=0;ix<last;ix++){
    const a=iy*resolution+ix,b=a+1,d=a+resolution,e=d+1;
    indices[i++]=a;indices[i++]=b;indices[i++]=d;indices[i++]=b;indices[i++]=e;indices[i++]=d;
   }
   geometry=new T.BufferGeometry();geometry.setAttribute('position',positions);geometry.setAttribute('uv',uvs);
   geometry.setAttribute('scraplabLakeCell',new T.Float32BufferAttribute(vertices,1));
   geometry.setIndex(new T.BufferAttribute(indices,1));geometry.setAttribute('normal',normals);finishTerrainBounds(T,geometry);
   // Budget both retained CPU arrays and their GPU copies, plus the exact
   // numeric input snapshot. No material/profile objects enter this cache.
   const buffers=new Set([...Object.values(geometry.attributes),geometry.index].filter(Boolean).map(a=>a.array.buffer));
   const bytes=[...buffers].reduce((sum,buffer)=>sum+buffer.byteLength*2,0)+
     inputs.metadata.reduce((sum,value)=>sum+(typeof value==='string'?value.length*2:8),0)+
     inputs.samples.reduce((sum,samples)=>sum+samples.length*8,0);
   inputs.samples=inputs.samples.map(samples=>samples.slice());
   this.closeGeometryMetadata.set(geometry,{inputs,bytes});
  }
  try{
   const material=this.closeMaterial(profile);material.userData.scraplabLakePixelCutout=false;material.userData.scraplabDryUnderwaterTerrain=true;
   const mesh=new T.Mesh(geometry,material);mesh.userData={terrain:true,closeTerrain:true,dryUnderwaterTerrain:true,cellKey:key,profileId:c.profileId};mesh.renderOrder=2;return staticTerrainTransform(mesh);
  }catch(error){geometry.dispose();throw error}
 }
 async ensureCloseCell(c){
  if(this.networkAvailable===false||this.closeDisposed)return;const key=`${c.x},${c.y}`;
  const existing=this.closeMeshes.get(key);if(existing){existing.used=++this.closeSequence;existing.mesh.visible=this.closeDesired.has(key);this.syncCloseCoverage();return}
  // Camera movement can revisit a still-loading cell. One publication owns the
  // awaited work, even when multiple cells share the same profile download.
  const pending=this.closeCellLoads.get(key);if(pending)return pending;
  const task=(async()=>{try{
   const[profile]=await Promise.all([this.loadCloseProfile(c.profileId),this.ensureCloseAtlas()]);
   if(this.closeDisposed)return;if(!this.closeDesired.has(key)){this.closeStale++;return}
   if(this.closeMeshes.has(key))return;
   await this.queueCloseCell(c,profile);
  }catch(error){if(!this.closeDisposed){this.closeFailure=error?.message||String(error);console.warn(`Close terrain cell ${key} retained raster fallback:`,error)}}})().finally(()=>{if(this.closeCellLoads.get(key)===task){this.closeCellLoads.delete(key);this.closePendingProfiles.delete(key)}});
  this.closeCellLoads.set(key,task);this.closePendingProfiles.set(key,c.profileId);return task;
 }
 queueCloseCell(cell,profile){return new Promise((resolve,reject)=>{this.closeBuildQueue.push({cell,profile,key:`${cell.x},${cell.y}`,resolve,reject});this.scheduleCloseBuild()})}
 scheduleCloseBuild(){
  if(this.closeDisposed||this.closeBuildDraining||this.closeBuildScheduled!==null||!this.closeBuildQueue.length)return;
  const frame=typeof requestAnimationFrame==='function';this.closeBuildCancel=frame&&typeof cancelAnimationFrame==='function'?handle=>cancelAnimationFrame(handle):handle=>clearTimeout(handle);
  this.closeBuildScheduled=frame?requestAnimationFrame(()=>this.drainCloseBuildQueue()):setTimeout(()=>this.drainCloseBuildQueue(),0);
 }
 drainCloseBuildQueue(){
  this.closeBuildScheduled=null;if(this.closeBuildDraining||this.closeDisposed)return;this.closeBuildDraining=true;
  const deadline=performance.now()+4,priority=new Map([...this.closeDesired].map((key,index)=>[key,index]));let built=0,published=false;
  this.closeBuildQueue.sort((a,b)=>(priority.get(a.key)??Infinity)-(priority.get(b.key)??Infinity));
  try{while(this.closeBuildQueue.length&&(built===0||performance.now()<deadline)){
   const job=this.closeBuildQueue.shift();
   if(this.closeDisposed||!this.closeDesired.has(job.key)||this.closeMeshes.has(job.key)){job.resolve();continue}
   try{
    built++;const mesh=this.createCloseMesh(job.cell,job.profile);
    if(this.closeDisposed||!this.closeDesired.has(job.key)){mesh.geometry.dispose();job.resolve();continue}
    this.closeMeshes.set(job.key,{mesh,profileId:job.cell.profileId,lakeCell:!closeTerrainCellOccludesRaster(job.cell),used:++this.closeSequence});this.closeSurface.add(mesh);published=true;job.resolve();
   }catch(error){job.reject(error)}
  }
  if(published&&!this.closeDisposed){
   // A publication can arrive between view updates. Retire invisible
   // out-of-range cells immediately so one arrival cannot disqualify all
   // visible terrain from the 256-layer draw until the next input event.
   if(this.closeMeshes.size>CLOSE_CELL_LIMIT)this.trimCloseCaches();
   this.syncCloseCoverage();this.scheduleAdaptiveContours();
  }
  }finally{this.closeBuildDraining=false;this.scheduleCloseBuild()}
 }
 setBaseCellCovered(key,covered){const entry=this.baseCellRanges.get(key);if(!entry)return;const value=covered?1:0,array=entry.attribute.array,end=entry.start+entry.count;for(let index=entry.start;index<end;index++)array[index]=value;entry.attribute.needsUpdate=true;
  // Each base cell owns disjoint vertices and triangles. Mark managed writes
  // so projection can ignore a coverage edit in a distant part of this tile.
  const coverage=entry.attribute?.scraplabCells;
  if(coverage&&coverage.version===entry.attribute.version-1)coverage.version++;
 }
 syncCloseCoverage(){
  const active=this.closeSurface.visible&&this.closeActive&&this.mode==='GAME MAP';
  const previous=this.closeCoveredCells;
  let same=true,count=0;
  if(active)for(const key of this.closeMeshes.keys()){
   const entry=this.closeMeshes.get(key);
   if(!entry.mesh.visible||entry.lakeCell)continue;
   if(!previous.has(key)){same=false;break}
   count++;
  }
  if(!same||count!==previous.size){
   const next=new Set();
   if(active)for(const [key,entry] of this.closeMeshes)if(entry.mesh.visible&&!entry.lakeCell)next.add(key);
   for(const key of previous)if(!next.has(key))this.setBaseCellCovered(key,false);
   for(const key of next)if(!previous.has(key))this.setBaseCellCovered(key,true);
   this.closeCoveredCells=next;
  }
  this.updatePerspectiveSeams(previous===this.closeCoveredCells);
 }
 updatePerspectiveSeams(unchanged=false){
  const enabled=!!this.view?.perspective&&this.closeSurface.visible&&this.mode==='GAME MAP'&&!!this.basemap;
  if(!enabled){if(this.perspectiveSeams)this.perspectiveSeams.visible=false;return}
  const covered=this.closeCoveredCells;
  if(unchanged&&covered===this.seamCoverage&&this.seamMap===this.basemap&&this.perspectiveSeams){
   this.perspectiveSeams.visible=true;return;
  }
  // Only boundary edges are visible. Cache them with their immutable
  // geometry. No cache key may hold an evicted attribute alive.
  const T=this.THREE,cache=this.seamEdges??=new WeakMap(),strips=[];
  let count=0;
  for(const key of [...covered].sort()){
   const cell=this.byCell.get(key),p=this.closeMeshes.get(key)?.mesh.geometry.attributes.position;
   if(!cell||!p)continue;
   let row=cache.get(p);
   if(!row||row.version!==p.version||row.map!==this.basemap||row.cell!==cell){
    row={map:this.basemap,cell,version:p.version,edges:[]};cache.set(p,row);
   }
   for(let d=0;d<4;d++){
    const [dx,dy]=seamDirections[d],other=(cell.x+dx)+','+(cell.y+dy);
    if(covered.has(other)||!this.byCell.has(other))continue;
    const strip=row.edges[d]??=terrainEdge(this,cell,p,dx,dy);
    if(!strip.position.length)continue;
    strips.push(strip);count+=strip.position.length/3;
   }
  }
  this.seamCoverage=covered;this.seamMap=this.basemap;
  const old=this.seamStrips;
  if(this.perspectiveSeams&&old?.length===strips.length&&strips.every((s,i)=>old[i]===s)){
   this.perspectiveSeams.visible=true;return;
  }
  this.seamStrips=strips;
  // Preserve the original sorted triangle order, exact heights and UVs.
  // The one presentation mesh is never picked or used as a decal receiver.
  const positions=new Float32Array(count*3),uvs=new Float32Array(count*2);
  let offset=0;
  for(const s of strips){
   positions.set(s.position,offset*3);uvs.set(s.uv,offset*2);offset+=s.position.length/3;
  }
  const geometry=new T.BufferGeometry();
  geometry.setAttribute('position',new T.BufferAttribute(positions,3));
  geometry.setAttribute('uv',new T.BufferAttribute(uvs,2));
  geometry.computeBoundingSphere();
  if(!this.perspectiveSeams){
   const material=new T.MeshBasicMaterial({map:this.gameMaterial.map,color:this.gameMaterial.color,side:T.DoubleSide});
   const mesh=this.perspectiveSeams=new T.Mesh(geometry,material);
   mesh.name='Perspective terrain detail joins';mesh.userData.terrainLodSeam=true;
   staticTerrainTransform(mesh);this.root.add(mesh);
  }else{
   this.perspectiveSeams.geometry.dispose();this.perspectiveSeams.geometry=geometry;
   this.perspectiveSeams.visible=true;this.perspectiveSeams.material.map=this.gameMaterial.map;
  }
 }
 trimCloseCaches(){if(this.closeMeshes.size>CLOSE_CELL_LIMIT){const removable=[...this.closeMeshes.entries()].filter(([key])=>!this.closeDesired.has(key)).sort((a,b)=>a[1].used-b[1].used);while(this.closeMeshes.size>CLOSE_CELL_LIMIT&&removable.length){const[key,entry]=removable.shift();this.closeSurface.remove(entry.mesh);this.retainCloseGeometry(key,entry.mesh.geometry);this.closeMeshes.delete(key)}}if(this.closeProfiles.size<=CLOSE_PROFILE_LIMIT)return;const used=new Set([...this.closeMeshes.values()].map(item=>item.profileId));for(const id of this.closePendingProfiles.values())used.add(id);const profiles=[...this.closeProfiles.entries()].filter(([id])=>!used.has(id)&&!this.closeLoads.has(id)).sort((a,b)=>a[1].used-b[1].used);while(this.closeProfiles.size>CLOSE_PROFILE_LIMIT&&profiles.length){const[id,entry]=profiles.shift();entry.material?.dispose?.();entry.weights0.dispose();entry.weights1.dispose();this.closeProfiles.delete(id);this.closeProfileRevision++}}

 renderCloseCells(camera,batcher,draw){
  const surface=this.closeSurface,T=this.THREE,p=batcher?.prepared;
  if(!p||!batcher.active||!(camera?.isOrthographicCamera||camera?.isPerspectiveCamera)||!this.closeActive||!this.root.visible||
     !surface.visible||surface.children.length<12||surface.children.length!==this.closeMeshes.size||
     surface.children.length>CLOSE_CELL_LIMIT||this.closeDisposed||this.cellBatch?.failed||
     T.REVISION!=='185'||!T.DataArrayTexture?.prototype?.addLayerUpdate)return draw();
  const source=surface.children[0];
  if(!source?.material?.userData.scraplabCloseTerrain)return draw();
  const state=this.cellBatch??=makeCellBatch(T,source,batcher);
  if(!state.ready||!surface.matrixWorld.equals(state.identity)||surface.renderOrder!==0)return draw();
  const {mesh,entries,free,ordered,slots}=state,frame=++state.frame;
  const shared=source.material.uniforms;
  // Preserve the same frustum/sort keys Three uses for the source scene.
  // These are the only opaque meshes in the close terrain render order.
  ordered.length=0;
  for(const child of surface.children){
   if(!child.visible||!child.material.visible)continue;
   const g=child.geometry,m=child.material,a=g.attributes,sphere=g.boundingSphere;
   if(!sphere||!child.frustumCulled||child.renderOrder!==2||child.layers.mask!==1||
      !child.matrixWorld.equals(state.identity)||m.transparent||!m.userData.scraplabCloseTerrain||
      !this.closeGeometryMetadata.has(g)||g.index?.count!==6144||g.drawRange.start!==0||
      g.drawRange.count<6144||a.position?.count!==cellGrid||a.position.version||a.normal.version||
      a.uv.version||a.scraplabLakeCell.version||g.index.version)return draw();
   if(!p.frustum.intersectsSphere(sphere))continue;
   const u=m.uniforms,w0=u.uWeights0.value,w1=u.uWeights1.value;
   if(u.uBlend.value!==shared.uBlend.value||u.uAtlas.value!==shared.uAtlas.value||
      u.uNormalAtlas.value!==shared.uNormalAtlas.value||u.uAsgAtlas.value!==shared.uAsgAtlas.value||
      u.uOverview.value!==shared.uOverview.value||w0.image?.data?.length!==cellTexels||
      w1.image?.data?.length!==cellTexels)return draw();
   let item=entries.get(child);
   if(!item){item={mesh:child,slot:-1};entries.set(child,item)}
   item.frame=frame;item.z=state.point.copy(sphere.center).applyMatrix4(p.projection).z;
   ordered.push(item);
  }
  for(const [child,item]of entries)if(item.frame!==frame&&child.parent!==surface){
   if(item.slot>=0)free.push(item.slot);
   entries.delete(child);
  }
  if(!ordered.length)return draw();
  ordered.sort(compareCells);
  let changed=false;
  const previous=state.packed;
  for(let i=0;i<ordered.length;i++){
   const item=ordered[i],g=item.mesh.geometry,u=item.mesh.material.uniforms;
   const w0=u.uWeights0.value,w1=u.uWeights1.value;
   if(item.slot<0)item.slot=free.pop();
   if(item.geometry!==g||item.a!==w0||item.b!==w1||item.av!==w0.version||item.bv!==w1.version){
    if(!fillCellBatch(state,item.slot,g,w0,w1)){state.failed=true;return draw()}
    item.geometry=g;item.a=w0;item.b=w1;item.av=w0.version;item.bv=w1.version;
   }
   const lake=g.attributes.scraplabLakeCell.array[0];
   if(slots.array[2*i]!==item.slot||slots.array[2*i+1]!==lake){
    slots.setXY(i,item.slot,lake);changed=true;
   }
  }
  if(changed)slots.needsUpdate=true;
  mesh.geometry.instanceCount=ordered.length;
  if(state.packed!==previous){
   state.vertices.needsUpdate=true;state.first.needsUpdate=true;state.second.needsUpdate=true;
  }
  for(const key in shared)if(key!=='uWeights0'&&key!=='uWeights1')
   mesh.material.uniforms[key].value=shared[key].value;
  const children=surface.children;
  try{
   surface.children=state.children;mesh.parent=surface;
   return draw();
  }finally{mesh.parent=null;surface.children=children}
 }

 updateCloseTerrain(bounds,zoom){
  const eligible=this.mode==='GAME MAP'&&!!this.closePack&&!this.closeFailure;
  const base=eligible&&(this.closeActive&&!this.closeProjectedOnly?zoom>=CLOSE_LEAVE_ZOOM:zoom>=CLOSE_ENTER_ZOOM);
  const project=eligible&&this.view?.perspective&&this.view.camera?.isPerspectiveCamera&&zoom>=5;
  // Projected-only terrain can refine the foreground independently.
  // Keep water and the overhead hysteresis on the global zoom threshold.
  this.closeProjectedOnly=!!project&&!base;
  this.closeActive=base||!!project;
  this.closeBlendValue=base?smoothstep(CLOSE_LEAVE_ZOOM,CLOSE_FULL_ZOOM,zoom):0;
  for(const profile of this.closeProfiles.values())if(profile.material)profile.material.uniforms.uBlend.value=this.closeBlendValue;
   if(!this.closeActive||!bounds){this.closeDesired.clear();this.closeRequestKey='';this.closeSurface.visible=false;for(const entry of this.closeMeshes.values())entry.mesh.visible=false;this.syncCloseCoverage();this.trimCloseCaches();return}
   const centerX=this.view?.center?.x??(bounds.x0+bounds.x1)/2,centerY=this.view?.center?.y??(bounds.y0+bounds.y1)/2;
   const minX=Math.floor((bounds.x0-64)/64),maxX=Math.floor((bounds.x1+64)/64),
    minY=Math.floor((bounds.y0-64)/64),maxY=Math.floor((bounds.y1+64)/64);
   const candidates=this.closeCandidates??=[];candidates.length=0;
   let unchanged=!!this.closeRequestKey&&!this.closeBuildQueue.length&&!this.closeCellLoads.size&&!this.closePendingProfiles.size;
   if(project){
    projectedCells(this,bounds,this.view,base,candidates);
    if(unchanged)for(const c of candidates)if(!this.closeDesired.has(c.gridKey)){unchanged=false;break}
    if(!candidates.length&&!base)this.closeActive=false;
   }else for(let y=minY;y<=maxY;y++)for(let x=minX;x<=maxX;x++){
    const c=this.sampleCells?this.cellAt(x*64,y*64):this.byCell.get(`${x},${y}`);
    if(!closeTerrainCellEligible(c,this.closeIndex))continue;
    if(this.view?.perspective&&!this.view.intersects(x*64,y*64,(x+1)*64,(y+1)*64,finite(this.minimum,c.minimum)-64,finite(this.maximum,c.maximum)+64))continue;
    if(unchanged&&!this.closeDesired.has(c.gridKey??`${x},${y}`))unchanged=false;
    candidates.push(c);
   }
   // Ordering matters for the nearest-256 cap and for new requests. If every
   // candidate fits and membership did not change, re-sorting the same set
   // each frame does neither. Keep refreshing coverage and the resident LRU.
   if(!unchanged||candidates.length!==this.closeDesired.size||candidates.length>CLOSE_CELL_LIMIT){
    if(!project)nearestCells(candidates,centerX,centerY,CLOSE_CELL_LIMIT,this.closeRanking??=[]);
    this.closeDesired=new Set(candidates.map(c=>c.gridKey??`${c.x},${c.y}`));
    unchanged=false;
   }
   this.closeSurface.visible=this.closeActive;
   for(const[key,entry]of this.closeMeshes){
    entry.mesh.visible=this.closeDesired.has(key);
    if(entry.mesh.visible)entry.used=++this.closeSequence;
   }
   this.syncCloseCoverage();
   if(!unchanged){
    const requestKey=[...this.closeDesired].sort().join(';');
    if(requestKey!==this.closeRequestKey){
     this.closeRequestKey=requestKey;
     for(const c of candidates)if(!this.closeMeshes.has(c.gridKey??`${c.x},${c.y}`))this.ensureCloseCell(c);
    }
   }
   this.trimCloseCaches();
 }
 async buildChunks(){const tiled=this.basemapReady&&this.detailTiles.size>0,chunkSize=tiled?this.basemap.tilePixels/this.basemap.detailMeters/64:16,minCellX=tiled?Math.round(this.basemap.worldMinX/64):-64,maxCellY=tiled?Math.round(this.basemap.worldMaxY/64)-1:63,groups=new Map();for(const c of this.cells){const column=Math.floor((c.x-minCellX)/chunkSize),row=Math.floor((maxCellY-c.y)/chunkSize),key=tiled?`${column},${row}`:`${Math.floor((c.x+64)/chunkSize)},${Math.floor((c.y+48)/chunkSize)}`;if(!groups.has(key))groups.set(key,[]);groups.get(key).push(c)}const jobs=[...groups.entries()],total=jobs.length;for(let i=0;i<jobs.length;i++){this.buildSignal?.throwIfAborted();if(this.closeDisposed)throw new Error('Terrain disposed');this.buildChunk(jobs[i][1],tiled?jobs[i][0]:'');this.chunkCount++;this.status(`BUILDING OFFLINE TERRAIN ${i+1} / ${total}`);if((i+1)%4===0)await new Promise(requestAnimationFrame)}}
 buildChunk(cells,tileKey=''){
  // One contiguous allocation per attribute. Keep CPU mode colors separate
  // from the live color buffer, which gets overwritten on a mode change.
  const T=this.THREE,ranges=[],scratch=new T.Vector3();
  let vertices=0,elements=0;
  for(const c of cells){
   const profile=this.profiles.get(c.profileId),resolution=this.sampled&&profile?profile.resolution:2;
   vertices+=resolution*resolution;elements+=6*(resolution-1)*(resolution-1);
  }
  const positions=new Float32Array(vertices*3),normals=new Float32Array(vertices*3),
   colors=new Float32Array(vertices*3),topographic=new Float32Array(vertices*3),
   uvs=new Float32Array(vertices*2),indices=vertices>65535?new Uint32Array(elements):new Uint16Array(elements);
  let vertex=0,index=0;
  const map=this.basemap;
  for(const c of cells){
   const profile=this.profiles.get(c.profileId),resolution=this.sampled&&profile?profile.resolution:2,last=resolution-1;
   const cellStart=vertex,indexStart=index,color=debugColor(c);
   let cellMin=Infinity,cellMax=-Infinity;
   for(let iy=0;iy<resolution;iy++)for(let ix=0;ix<resolution;ix++){
    const fx=ix/last,fy=iy/last,worldX=(c.x+fx)*64,worldY=(c.y+fy)*64;
    const height=this.macroHeight(c,fx,fy)+this.sampleAt(c,profile,ix,iy).height;
    const normal=this.normalAt(worldX,worldY,scratch),topo=topoColor(height,-32,160),j=vertex*3;
    positions[j]=worldX;positions[j+1]=height;positions[j+2]=-worldY;
    normals[j]=normal.x;normals[j+1]=normal.y;normals[j+2]=normal.z;
    colors[j]=color[0];colors[j+1]=color[1];colors[j+2]=color[2];
    topographic[j]=topo[0];topographic[j+1]=topo[1];topographic[j+2]=topo[2];
    if(map){
     uvs[vertex*2]=(worldX-map.worldMinX)/(map.worldMaxX-map.worldMinX);
     uvs[vertex*2+1]=(worldY-map.worldMinY)/(map.worldMaxY-map.worldMinY);
    }
    cellMin=Math.min(cellMin,height);cellMax=Math.max(cellMax,height);
    this.minimum=Math.min(this.minimum,height);this.maximum=Math.max(this.maximum,height);vertex++;
   }
   c.surfaceMin=cellMin;c.surfaceMax=cellMax;
   // Negative world Y maps to Three.js Z. Keep the overhead winding.
   for(let iy=0;iy<last;iy++)for(let ix=0;ix<last;ix++){
    const a=cellStart+iy*resolution+ix,b=a+1,d=a+resolution,e=d+1;
    indices[index++]=a;indices[index++]=b;indices[index++]=d;
    indices[index++]=b;indices[index++]=e;indices[index++]=d;
   }
   ranges.push({key:`${c.x},${c.y}`,start:cellStart,count:vertex-cellStart,indexStart,indexCount:index-indexStart,x:c.x*64,z:-(c.y+1)*64});
  }
  const g=new T.BufferGeometry();
  g.setAttribute('position',new T.BufferAttribute(positions,3));
  g.setAttribute('normal',new T.BufferAttribute(normals,3));
  g.setAttribute('color',new T.BufferAttribute(colors.slice(),3));
  g.setAttribute('uv',new T.BufferAttribute(uvs,2));
  const coverageAttribute=new T.BufferAttribute(new Float32Array(vertices),1);
  coverageAttribute.setUsage(T.DynamicDrawUsage);g.setAttribute('scraplabCloseCovered',coverageAttribute);
  g.setIndex(new T.BufferAttribute(indices,1));
  coverageAttribute.scraplabCells={ranges,version:coverageAttribute.version,position:g.attributes.position,index:g.index};
  finishTerrainBounds(T,g);
  const material=this.gameMaterial||this.topographicMaterial,mesh=new T.Mesh(g,material);
  mesh.userData={terrain:true,game:colors,topographic,debug:colors,detailTileKey:tileKey};
  staticTerrainTransform(mesh);this.surface.add(mesh);
  for(const range of ranges)this.baseCellRanges.set(range.key,{mesh,attribute:coverageAttribute,start:range.start,count:range.count});
 }
 sampleAt(c,profile,ix,iy){if(!this.sampled||!profile)return{height:0};const index=heightIndex(ix,iy,c.rotation,profile.resolution);return{height:finite(profile.heights[index])}}
 detailAt(c,fx,fy){
  const p=this.profiles.get(c.profileId);if(!this.sampled||!p)return 0;
  const n=p.resolution,last=n-1,x=clamp(fx,0,1)*last,y=clamp(fy,0,1)*last;
  const x0=Math.floor(x),y0=Math.floor(y),x1=Math.min(last,x0+1),y1=Math.min(last,y0+1),r=c.rotation,h=p.heights;
  if(this.sampleAt!==TerrainSystem.prototype.sampleAt)
   return mix(mix(this.sampleAt(c,p,x0,y0).height,this.sampleAt(c,p,x1,y0).height,x-x0),mix(this.sampleAt(c,p,x0,y1).height,this.sampleAt(c,p,x1,y1).height,x-x0),y-y0);
  const a=finite(h[heightIndex(x0,y0,r,n)]),b=finite(h[heightIndex(x1,y0,r,n)]);
  const d=finite(h[heightIndex(x0,y1,r,n)]),e=finite(h[heightIndex(x1,y1,r,n)]);
  return mix(mix(a,b,x-x0),mix(d,e,x-x0),y-y0)
 }
 normalAt(x,y,target=new this.THREE.Vector3()){const d=2,dx=this.surfaceHeight(x+d,y)-this.surfaceHeight(x-d,y),dy=this.surfaceHeight(x,y+d)-this.surfaceHeight(x,y-d);return target.set(-dx/(d*2),1,dy/(d*2)).normalize()}
 surfaceHeight(x,y){const c=this.cellAt(x,y);if(!c)return 0;const fx=x/64-c.x,fy=y/64-c.y,close=this.closeProfiles.get(c.profileId);return this.macroHeight(c,fx,fy)+this.fullDetailAt(c,fx,fy,close)}
 buildOverlays(){const shore=[],cliff=[],contour=[];for(const c of this.cells){this.shoreEdges(c,shore);this.cliffEdges(c,cliff);this.contours(c,contour)}this.addSegments(shore,0x55c9e8,.75,this.lines,'shore');this.addSegments(cliff,0x1a1e1d,.58,this.lines,'cliff');this.addSegments(contour,0xe8dfb3,.42,this.lines,'contour')}
 shoreEdges(c,out){if(c.type!==8)return;const p=(x,z)=>({x:x*64,y:this.heightAt(x*64,z*64)+1.4,z:-z*64});if(this.byCell.get(`${c.x-1},${c.y}`)?.type!==8)addLine(out,p(c.x,c.y),p(c.x,c.y+1));if(this.byCell.get(`${c.x+1},${c.y}`)?.type!==8)addLine(out,p(c.x+1,c.y),p(c.x+1,c.y+1));if(this.byCell.get(`${c.x},${c.y-1}`)?.type!==8)addLine(out,p(c.x,c.y),p(c.x+1,c.y));if(this.byCell.get(`${c.x},${c.y+1}`)?.type!==8)addLine(out,p(c.x,c.y+1),p(c.x+1,c.y+1))}
 cliffEdges(c,out){const p=(x,z)=>({x:x*64,y:this.heightAt(x*64,z*64)+1.5,z:-z*64});if(Math.abs(c.sw-c.nw)>6)addLine(out,p(c.x,c.y),p(c.x,c.y+1));if(Math.abs(c.se-c.ne)>6)addLine(out,p(c.x+1,c.y),p(c.x+1,c.y+1));if(Math.abs(c.sw-c.se)>6)addLine(out,p(c.x,c.y),p(c.x+1,c.y));if(Math.abs(c.nw-c.ne)>6)addLine(out,p(c.x,c.y+1),p(c.x+1,c.y+1))}
 contours(c,out){const step=16,min=Math.ceil(c.minimum/step)*step,max=Math.floor(c.maximum/step)*step;if(max<min)return;const edges=[[c.sw,c.se,c.x,c.y,c.x+1,c.y],[c.se,c.ne,c.x+1,c.y,c.x+1,c.y+1],[c.ne,c.nw,c.x+1,c.y+1,c.x,c.y+1],[c.nw,c.sw,c.x,c.y+1,c.x,c.y]];for(let level=min;level<=max;level+=step){const hits=[];for(const[a,b,x0,y0,x1,y1]of edges)if((a<level&&b>=level)||(b<level&&a>=level)){const t=(level-a)/(b-a);hits.push({x:mix(x0,x1,t)*64,y:level+1.8,z:-mix(y0,y1,t)*64})}if(hits.length===2)addLine(out,hits[0],hits[1]);else if(hits.length===4){addLine(out,hits[0],hits[1]);addLine(out,hits[2],hits[3])}}}
 contourHeights(cell,preferDetailed){
  const detailed=preferDetailed?this.closeProfiles.get(cell.profileId):null;
  const profile=detailed||this.profiles.get(cell.profileId),resolution=detailed?33:Math.max(0,profile?.resolution||0);
  if(!profile||resolution<2)return null;
  const values=new Float32Array(resolution*resolution),last=resolution-1;
  for(let x=0;x<resolution;x++){
   const fx=x/last;
   for(let y=0;y<resolution;y++){
    const fy=y/last,detail=detailed?finite(detailed.heights[heightIndex(x,y,cell.rotation,resolution)]):this.sampleAt(cell,profile,x,y).height;
    const height=this.macroHeight(cell,fx,fy);
    values[y*resolution+x]=height+detail;
   }
  }
  return{values,resolution,detailed:!!detailed};
 }
 // Cell samples and line segments are immutable until their published profile
 // or macro inputs change. Keep two sampling tiers and at most three interval
 // variants per cell; force also supports explicit edits to existing height data.
 cachedContourSegments(...args){return this.contourRecord(...args).activeSegments}
 contourRecord(cell,preferDetailed,interval,force=false,key=`${cell.x},${cell.y}`){
  const q=cell.corners,detailed=preferDetailed?this.closeProfiles.get(cell.profileId):null,profile=detailed||this.profiles.get(cell.profileId),tier=detailed?'D':'R',resolution=detailed?33:Math.max(0,profile?.resolution||0);
  let record=this.adaptiveContourCache.get(key);
  const prev=record?.inputs,volumes=this.flattenByCell.get(key);
  if(force||!prev||prev[0]!==cell||prev[1]!==cell.rotation||prev[2]!==q?.sw.elevation||
     prev[3]!==q?.se.elevation||prev[4]!==q?.nw.elevation||prev[5]!==q?.ne.elevation||
     prev[6]!==cell.cliffHeight||prev[7]!==this.sampled||prev[8]!==volumes||prev[9]!==this.lightingGrid){
   const inputs=[cell,cell.rotation,q?.sw.elevation,q?.se.elevation,q?.nw.elevation,q?.ne.elevation,cell.cliffHeight,this.sampled,volumes,this.lightingGrid];
   record={cell,inputs,samples:new Map(),segments:new Map(),visit:-1,tier:null};this.adaptiveContourCache.set(key,record);
  }
  let sample=record.samples.get(tier);
  if(force||!sample||sample.profile!==profile||sample.heights!==profile?.heights||sample.resolution!==resolution||sample.version!==profile?.version){
   sample={profile,heights:profile?.heights,resolution,version:profile?.version,data:this.contourHeights(cell,preferDetailed)};record.samples.set(tier,sample);
   for(const [variant,value]of record.segments)if(value.tier===tier)record.segments.delete(variant);
  }
  // Repeated movement normally uses the same interval and unchanged
  // samples. The latest variant is already at the end of the LRU.
  if(record.lastInterval===interval&&record.lastSample===sample)return record;
  const variant=`${tier}:${interval}`;let entry=record.segments.get(variant);
  if(!entry){const values=[];if(sample.data)appendAdaptiveContours(values,cell,sample.data.values,sample.data.resolution,interval);entry={tier,segments:new Float32Array(values)};record.segments.set(variant,entry);this.adaptiveContourCacheRevision++}
  // Map insertion order is a tiny per-cell LRU, independent of draw order.
  record.segments.delete(variant);record.segments.set(variant,entry);while(record.segments.size>3)record.segments.delete(record.segments.keys().next().value);
  record.lastInterval=interval;record.lastSample=sample;record.activeSegments=entry.segments;
  record.activeTier=tier;
  return record;
 }
 // A small return trip can cross several tile boundaries in a few clicks.
 // The cache is insertion ordered. Retain up to 256 additional records from
 // earlier views and never evict a selected cell, even under the 1600-cell cap.
 trimContourCache(cells){
  let excess=this.adaptiveContourCache.size-cells.length-256;
  if(excess<=0)return;
  for(const [key,record]of this.adaptiveContourCache){
   if(record.visit===this.contourVisit)continue;
   this.adaptiveContourCache.delete(key);
   if(--excess===0)break;
  }
 }
 // The sorted key is useful for diagnostics. Real draws only need exact
 // membership and tier equality, without constructing or sorting those strings.
 get adaptiveContourKey(){
  if(!this.adaptiveContourInterval)return '';
  const tokens=[];
  for(const [key,record]of this.adaptiveContourCache)
   if(record.visit===this.contourVisit)tokens.push(key+':'+record.tier);
  return this.adaptiveContourInterval+'|'+tokens.sort().join(';');
 }
 scheduleAdaptiveContours(){if(this.adaptiveContourTimer||this.closeDisposed)return;this.adaptiveContourTimer=setTimeout(()=>{this.adaptiveContourTimer=null;this.updateAdaptiveContours(this.lastBounds,this.lastZoom)},80)}
 // Contour membership changes geometry, never its shader. Keep the terrain's
 // material alive through replacements and empty regions so Three retains the
 // same compiled program and its unrelated geometry binding states.
 contourMaterial(opacity){
  const material=this.adaptiveContourMaterial??=new this.THREE.LineBasicMaterial({color:0x18312f,transparent:true,opacity,depthTest:true,depthWrite:false,toneMapped:false});
  material.opacity=opacity;return material;
 }
 // Selection still uses exact centre coordinates for the nearest-1600 cap.
 // Cache geometry by membership: camera-dependent ordering alone cannot change
 // contour segments. Retain the original draw order of the published geometry.
 // Profile arrivals/evictions still invalidate the selected detail tier.
 updateAdaptiveContours(bounds,zoom,force=false){const interval=adaptiveContourInterval(zoom),enabled=this.root.visible&&this.mode==='GAME MAP'&&interval>0&&!!bounds;if(!enabled){this.adaptiveContours.visible=false;this.adaptiveContourCells=0;this.adaptiveContourDetailedCells=0;this.adaptiveContourInterval=0;this.adaptiveContourInputKey='';return}const centerX=(bounds.x0+bounds.x1)/2,centerY=(bounds.y0+bounds.y1)/2,minX=Math.floor(bounds.x0/64),maxX=Math.floor(bounds.x1/64),minY=Math.floor(bounds.y0/64),maxY=Math.floor(bounds.y1/64),preferDetailed=zoom>=12,opacity=mix(.045,.13,smoothstep(4.5,96,zoom)),limited=(maxX-minX+1)*(maxY-minY+1)>1600,
  // A sub-cell pan changes the chosen contour cells only when the nearest
  // 1,600 limit can cut through this rectangle. The published mesh is already
  // reused by its unordered cell key in every other case.
  inputKey=[minX,maxX,minY,maxY,limited?centerX:0,limited?centerY:0,interval,preferDetailed,preferDetailed?this.closeProfileRevision:0].join('|');if(!force&&inputKey===this.adaptiveContourInputKey){this.adaptiveContours.visible=true;if(this.adaptiveContourMesh)this.adaptiveContourMesh.material.opacity=opacity;return}
  this.adaptiveContourInputKey=inputKey;
  const cells=[],g=this.lightingGrid,grid=this.sampleCells;
  if(grid){
   const x0=Math.max(minX,g.minX),x1=Math.min(maxX,g.maxX-1),y1=Math.min(maxY,g.maxY-1);
   for(let y=Math.max(minY,g.minY);y<=y1;y++){
    const row=(y-g.minY)*g.columns-g.minX;
    for(let x=x0;x<=x1;x++)if(grid[row+x])cells.push(grid[row+x]);
   }
  }else for(let y=minY;y<=maxY;y++)for(let x=minX;x<=maxX;x++){
   const cell=this.byCell.get(x+','+y);if(cell)cells.push(cell);
  }
  nearestCells(cells,centerX,centerY,1600,this.contourRanking??=[]);
  const previous=this.contourVisit,visit=++this.contourVisit;
  const cacheRevision=this.adaptiveContourCacheRevision,pieces=new Array(cells.length);
  let same=!force&&this.adaptiveContourCells===cells.length&&this.adaptiveContourInterval===interval;
  let detailed=0,total=0;
  for(let i=0;i<cells.length;i++){
   const cell=cells[i],key=cell.gridKey??`${cell.x},${cell.y}`;
   const record=this.contourRecord(cell,preferDetailed,interval,force,key);
   const piece=record.activeSegments,tier=record.activeTier;
   // The cells are unique. Equal counts plus every previous membership
   // stamp proves equality, independent of the new nearest-first ranking.
   if(record.visit!==previous||record.tier!==tier)same=false;
   record.visit=visit;record.tier=tier;
   if(tier==='D')detailed++;
   pieces[i]=piece;total+=piece.length;
  }
  this.trimContourCache(cells);
  if(same&&cacheRevision===this.adaptiveContourCacheRevision){
   this.adaptiveContours.visible=true;
   if(this.adaptiveContourMesh)this.adaptiveContourMesh.material.opacity=opacity;
   return;
  }
  if(this.adaptiveContourMesh){this.adaptiveContours.remove(this.adaptiveContourMesh);this.adaptiveContourMesh.geometry.dispose();this.adaptiveContourMesh=null}const segments=new Float32Array(total);let offset=0;for(const piece of pieces){segments.set(piece,offset);offset+=piece.length}if(segments.length){const geometry=new this.THREE.BufferGeometry();geometry.setAttribute('position',new this.THREE.BufferAttribute(segments,3));finishTerrainBounds(this.THREE,geometry);const material=this.contourMaterial(opacity),mesh=new this.THREE.LineSegments(geometry,material);mesh.name='Adaptive detailed terrain contours';mesh.renderOrder=6;mesh.frustumCulled=true;staticTerrainTransform(mesh);this.adaptiveContours.add(mesh);this.adaptiveContourMesh=mesh}this.adaptiveContourCells=cells.length;this.adaptiveContourDetailedCells=detailed;this.adaptiveContourInterval=interval;this.adaptiveContours.visible=true}
 addSegments(data,color,opacity,parent,name){if(!data.length)return;const g=new this.THREE.BufferGeometry();g.setAttribute('position',new this.THREE.Float32BufferAttribute(data,3));const line=new this.THREE.LineSegments(g,new this.THREE.LineBasicMaterial({color,transparent:true,opacity,depthWrite:false}));line.name=name;line.renderOrder=5;staticTerrainTransform(line);parent.add(line)}
 async loadDetailTile(key){
  if(this.networkAvailable===false||this.closeDisposed)return null;
  const tile=this.detailTiles.get(key),map=this.basemap,world=this.world;if(!tile||!map)return null;
  // A pan changes demand, not the identity of a tile already decoding. Keep one
  // owner per descriptor; only a different source/world or disposal retires it.
  const signature=()=>[tile.route,tile.width,tile.height,tile.column,tile.row,map.tileColumns,map.tileRows,map.worldMinX,map.worldMaxX,map.worldMinY,map.worldMaxY].join('|'),stamp=signature();
  const sameSource=record=>record?.tile===tile&&record.map===map&&record.world===world&&record.stamp===stamp;
  const cached=this.detailCache.get(key);
  if(cached){if(sameSource(cached)){cached.used=performance.now();return cached}this.detailCache.delete(key);this.applyDetailMaterials();cached.material.dispose();cached.texture.dispose()}
  const pending=this.detailLoads.get(key);if(sameSource(pending))return pending.promise;
  const failed=this.detailFailures.get(key);if(sameSource(failed)&&performance.now()<failed.retryAt)return null;
  this.detailFailures.delete(key);
  const request={tile,map,world,stamp,promise:null},current=()=>!this.closeDisposed&&this.detailLoads.get(key)===request&&this.detailTiles.get(key)===tile&&this.basemap===map&&this.world===world&&signature()===stamp;
  this.detailLoads.set(key,request);
  request.promise=(async()=>{
   let texture=null,material=null;
   try{
    texture=await new this.THREE.TextureLoader().loadAsync(tile.route);
    // A native HTML image may force a full color conversion and vertical
    // flip in the first visible draw. Prepare the GPU-oriented bitmap here.
    if(globalThis.createImageBitmap && texture.image?.naturalWidth){
     try{
      const bitmap=await createImageBitmap(texture.image,{imageOrientation:'flipY',premultiplyAlpha:'none',colorSpaceConversion:'none'});
      texture.image=bitmap;texture.flipY=false;
      texture.addEventListener('dispose',()=>bitmap.close());
     }catch{ /* This engine can still sample the original image. */ }
    }
    if(!current()||!this.detailDesired.has(key)){texture.dispose();texture=null;return null}
    if(texture.image?.width!==tile.width||texture.image?.height!==tile.height)throw new Error(`tile ${key} dimensions do not match its descriptor`);
    texture.colorSpace=this.THREE.SRGBColorSpace;texture.minFilter=texture.magFilter=this.THREE.LinearFilter;texture.generateMipmaps=false;texture.anisotropy=1;texture.wrapS=texture.wrapT=this.THREE.ClampToEdgeWrapping;
    const transform=basemapTextureTransform(map,tile);texture.repeat.set(transform.repeatX,transform.repeatY);texture.offset.set(transform.offsetX,transform.offsetY);texture.updateMatrix();
    material=installCloseCoverageDiscard(new this.THREE.MeshBasicMaterial({map:texture,color:this.gameMaterial?.color??0xffffff}));
    const entry={tile,map,world,stamp,texture,material,used:performance.now()};this.detailCache.set(key,entry);texture=material=null;
    this.applyDetailMaterials();this.trimDetailCache();return entry;
   }catch(error){
    texture?.dispose();material?.dispose();
    if(current()){this.detailFailures.set(key,{tile,map,world,stamp,retryAt:performance.now()+5000});console.warn(`Basemap tile ${key} retained overview fallback:`,error)}
    return null;
   }finally{if(this.detailLoads.get(key)===request)this.detailLoads.delete(key)}
  })();
  return request.promise;
 }
 applyDetailMaterials(){const useDetail=this.mode==='GAME MAP'&&this.lastZoom>=3;for(const mesh of this.surface.children){const key=mesh.userData?.detailTileKey,entry=useDetail&&this.detailDesired.has(key)?this.detailCache.get(key):null;mesh.material=this.mode==='GAME MAP'?(entry?.material||this.gameMaterial):this.mode==='TOPOGRAPHIC'?this.topographicMaterial:this.debugMaterial}}
 trimDetailCache(){if(this.detailCache.size<=this.maximumDetailTextures)return;const removable=[...this.detailCache.entries()].filter(([key])=>!this.detailDesired.has(key)).sort((a,b)=>a[1].used-b[1].used);while(this.detailCache.size>this.maximumDetailTextures&&removable.length){const[key,entry]=removable.shift();entry.material.dispose();entry.texture.dispose();this.detailCache.delete(key)}}
 updateDetailTiles(bounds,zoom){
  this.lastBounds=bounds||this.lastBounds;this.lastZoom=finite(zoom,this.lastZoom);const desired=new Set();
  if(this.mode==='GAME MAP'&&this.basemapReady&&this.lastBounds&&this.lastZoom>=3){const range=basemapTileRange(this.basemap,this.lastBounds);for(let row=range.minRow;row<=range.maxRow;row++)for(let column=range.minColumn;column<=range.maxColumn;column++)desired.add(`${column},${row}`)}
  const requestKey=[this.mode,this.lastZoom>=3?[...desired].join(';'):'overview'].join('|');this.detailDesired=desired;
  if(requestKey!==this.detailRequestKey){this.detailRequestKey=requestKey;this.detailGeneration++}
  for(const key of this.detailFailures.keys())if(!desired.has(key))this.detailFailures.delete(key);
  // This also retries failed visible tiles after backoff without requiring the
  // user to move. Pending jobs are shared across leave/reentry and adjacent pans.
  for(const key of desired)this.loadDetailTile(key);
  this.applyDetailMaterials();this.trimDetailCache();this.updateCloseTerrain(this.lastBounds,this.lastZoom);this.updateAdaptiveContours(this.lastBounds,this.lastZoom);
 }
 applyMode(mode){if(!MODES.includes(mode)||mode==='GAME MAP'&&!this.basemapReady)return;this.mode=mode;for(const mesh of this.surface.children){const data=mesh.userData?.[mode==='GAME MAP'?'game':mode==='TOPOGRAPHIC'?'topographic':'debug'];if(mode!=='GAME MAP'&&data&&mesh.geometry.attributes.color){mesh.geometry.attributes.color.array.set(data);mesh.geometry.attributes.color.needsUpdate=true}}this.updateDetailTiles(this.lastBounds,this.lastZoom);for(const line of this.lines.children)line.visible=mode==='TOPOGRAPHIC'||mode==='TERRAIN DEBUG'&&line.name!=='contour';this.status(`${mode} · ${mode==='GAME MAP'?'HYBRID 2 M / 1 M / INSTALLED-MATERIAL CLOSE TERRAIN':this.sampled?'8 METER INTERACTION MESH':'COARSE FALLBACK'}`)}
 cycleMode(){let index=MODES.indexOf(this.mode);do{index=(index+1)%MODES.length}while(MODES[index]==='GAME MAP'&&!this.basemapReady);this.applyMode(MODES[index]);return this.mode}
 setConnectionAvailable(available){
  if(this.networkAvailable===available)return;this.networkAvailable=available;
  if(available){this.closeFailure='';this.detailFailures?.clear();this.detailRequestKey='';this.closeRequestKey='';this.updateDetailTiles(this.lastBounds,this.lastZoom)}
 }
 setEnvironment(state){
  if(state)this.skyLight.set(state.uniforms);else this.skyLight.fill(0);
  const paint=material=>{
   if(!material?.color)return;
   if(state)material.color.fromArray(state.surface);else material.color.setRGB(1,1,1);
  };
  paint(this.gameMaterial);paint(this.perspectiveSeams?.material);
  for(const entry of this.detailCache.values())paint(entry.material);
 }
 setVisible(visible,bounds,zoom,view=null){this.view=view;this.root.visible=visible;if(visible)this.updateDetailTiles(bounds,zoom);else this.updateAdaptiveContours(bounds,zoom)}
 closeBlend(){
  if(this.root.visible&&this.closeActive&&this.closeAtlas)for(const entry of this.closeMeshes.values())if(entry.mesh.visible)return this.closeBlendValue;
  return 0;
 }
 syncPreviews(){}
 // Both initial chunks and streamed lighting fields sample this immutable
 // generation. Reuse the dense grid for the lifetime of the terrain. Sparse
 // or very widely separated source cells keep the original dictionary.
 installGrid(){
  const g=this.lightingGrid;this.sampleCells=null;
  if(!g||g.values.length>this.cells.length*4)return;
  const cells=this.sampleCells=new Array(g.values.length);
  for(const c of this.cells)cells[(c.y-g.minY)*g.columns+c.x-g.minX]=c;
 }
 cellAt(x,y){
  const ix=Math.floor(x/64),iy=Math.floor(y/64);
  if(this.sampleCells){
   const g=this.lightingGrid;
   if(ix<g.minX||iy<g.minY||ix>=g.maxX||iy>=g.maxY)return null;
   return this.sampleCells[(iy-g.minY)*g.columns+ix-g.minX]||null;
  }
  return this.byCell.get(`${ix},${iy}`)||null
 }
 heightAt(x,y){return this.surfaceHeight(x,y)}
 describe(c){const meta=this.metadata.get(c.uuid)||{category:'UNKNOWN TILE'},close=this.closeProfiles.has(c.profileId);return{stableId:`terrain:${c.x}:${c.y}`,layer:'terrain',name:`${TYPE_NAMES[c.type]||'UNKNOWN TERRAIN'} CELL`,family:this.basemapReady?'HYBRID GAME TERRAIN':this.sampled?'OFFLINE TERRAIN RELIEF':'COARSE TERRAIN',subtype:TYPE_NAMES[c.type]||`UNKNOWN TYPE ${c.type}`,uuid:c.uuid,position:{x:(c.x+.5)*64,y:(c.y+.5)*64,z:this.heightAt((c.x+.5)*64,(c.y+.5)*64)},rotation:{x:0,y:0,z:Math.sin(c.rotation*Math.PI/4),w:Math.cos(c.rotation*Math.PI/4)},bounds:{x:64,y:64,z:Math.max(1,c.maximum-c.minimum)},worldId:finite(v(this.world,'id','Id')),cellX:c.x,cellY:c.y,source:this.basemapReady?'SAVE TERRAIN + HYBRID INSTALLED MATERIALS':'SAVE TERRAIN + RAW INSTALLED TILE',confidence:close?'AUTHORITATIVE LAYOUT · 2 M HEIGHTS · 1 M MATERIALS · FLATTEN NODES':this.sampled?'AUTHORITATIVE LAYOUT · 8 M FALLBACK HEIGHTS · FLATTEN NODES':'AUTHORITATIVE CELL · COARSE HEIGHT',lifecycle:'GENERATED TERRAIN',description:`${TYPE_NAMES[c.type]||'Unknown terrain type'} · ${meta.category}\nTile ${c.uuid}\nRotation ${c.rotation*90}° · Offset ${c.offsetX}, ${c.offsetY}\n${this.basemapReady?'Two-metre overview and one-metre regional raster; close view streams installed ground textures, full compiled material masks, two-metre detail heights, and authored terrain flattening.':this.sampled?'Compiled height samples decoded every 8 meters with authored terrain flattening.':'Coarse corner elevation only.'}`}}
  dispose(){this.voxels?.dispose();this.sampleCells=this.closeCandidates=null;releaseCellBatch(this.cellBatch);this.cellBatch=null;this.seamStrips=this.seamCoverage=this.seamMap=this.seamEdges=null;this.perspectiveSeams?.geometry.dispose();this.perspectiveSeams?.material.dispose();this.perspectiveSeams=null;this.adaptiveContourCache.clear();this.closeRanking=this.contourRanking=null;this.closeDisposed=true;this.clearCloseGeometryCache();this.closeDesired.clear();if(this.closeBuildScheduled!==null)this.closeBuildCancel?.(this.closeBuildScheduled);this.closeBuildScheduled=null;for(const job of this.closeBuildQueue)job.resolve();this.closeBuildQueue.length=0;this.closeCellLoads.clear();this.closePendingProfiles.clear();if(this.adaptiveContourTimer)clearTimeout(this.adaptiveContourTimer);this.adaptiveContourTimer=null;this.detailGeneration++;this.detailLoads.clear();this.detailFailures.clear();for(const entry of this.detailCache.values()){entry.material?.dispose?.();entry.texture?.dispose?.()}this.detailCache.clear();this.baseCellRanges.clear();this.closeCoveredCells.clear();for(const entry of this.closeMeshes.values()){this.closeSurface.remove(entry.mesh);entry.mesh.geometry?.dispose?.()}this.closeMeshes.clear();for(const entry of this.closeProfiles.values()){entry.material?.dispose?.();entry.weights0?.dispose?.();entry.weights1?.dispose?.()}this.closeProfiles.clear();this.closeRanges?.clear();this.closeProfileRevision++;this.closeAtlas?.dispose?.();this.closeNormalAtlas?.dispose?.();this.closeAsgAtlas?.dispose?.();if(this.adaptiveContourMesh){this.adaptiveContours.remove(this.adaptiveContourMesh);this.adaptiveContourMesh.geometry?.dispose?.();this.adaptiveContourMesh=null}this.adaptiveContourMaterial?.dispose();this.adaptiveContourMaterial=null;for(const child of[...this.surface.children]){child.geometry?.dispose?.();if(child.material!==this.gameMaterial&&child.material!==this.topographicMaterial&&child.material!==this.debugMaterial)child.material?.dispose?.()}for(const child of[...this.lines.children]){child.geometry?.dispose?.();child.material?.dispose?.()}this.gameMaterial?.map?.dispose?.();this.gameMaterial?.dispose?.();this.topographicMaterial?.dispose?.();this.debugMaterial?.dispose?.();this.parent.remove(this.root)}
  diagnostics(){return{mode:this.mode,exact:this.exact,sampled:this.sampled,basemapReady:this.basemapReady,basemapError:this.basemapError,basemapWidth:this.basemap?.width||0,basemapHeight:this.basemap?.height||0,basemapMetersPerPixel:this.basemap?.meters||0,basemapDetailWidth:this.basemap?.detailWidth||0,basemapDetailHeight:this.basemap?.detailHeight||0,basemapTileCount:this.detailTiles.size,basemapLoadedTileCount:this.detailCache.size,basemapSha256:this.basemap?.sha256||'',basemapPaletteSource:this.basemap?.paletteSource||'',basemapWaterFidelity:this.basemap?.waterFidelity||'',basemapBakedLiquidKinds:this.basemap?.bakedLiquidKinds||[],basemapBakedLiquidPlacementCount:this.basemap?.bakedLiquidPlacementCount||0,basemapBakedChemicalPlacementCount:this.basemap?.bakedChemicalPlacementCount||0,basemapBakedOilPlacementCount:this.basemap?.bakedOilPlacementCount||0,basemapRendererVersion:this.basemap?.rendererVersion||'',terrainCells:this.cells.length,surfaceProfiles:this.profiles.size,surfaceResolution:this.sampled?9:0,terrainChunks:this.chunkCount,tileInstances:this.instances.length,frontFace:'UPWARD_CCW',heightMinimum:this.minimum,heightMaximum:this.maximum,closeTerrainMode:this.closeActive?'INSTALLED_MATERIALS':'RASTER',closeTerrainBlend:this.closeBlendValue,closeTerrainTexturePeriodMeters:TERRAIN_TEXTURE_PERIOD_METERS,closeTerrainCoveredRasterCells:this.closeCoveredCells.size,closeTerrainIndexedProfiles:this.closeIndex.size,closeTerrainResidentProfiles:this.closeProfiles.size,closeTerrainResidentCells:this.closeMeshes.size,closeTerrainCachedGeometries:this.closeGeometryCache.size,closeTerrainGeometryCacheBytes:this.closeGeometryCacheBytes,closeTerrainGeometryCacheLimitBytes:CLOSE_GEOMETRY_CACHE_BYTES,closeTerrainGeometryCacheHits:this.closeGeometryCacheHits,closeTerrainGeometryCacheMisses:this.closeGeometryCacheMisses,closeTerrainGeometryCacheInvalidations:this.closeGeometryCacheInvalidations,closeTerrainGeometryCacheEvictions:this.closeGeometryCacheEvictions,closeTerrainDesiredCells:this.closeDesired.size,closeTerrainRangeRequests:this.closeRangeRequests,closeTerrainRangeHits:this.closeRangeHits,closeTerrainRangeEntries:this.closeRanges?.size||0,closeTerrainRangeBytes:this.closeRangeBytes,closeTerrainProfileReuse:this.closeProfileReuse,closeTerrainStaleResponses:this.closeStale,closeTerrainAtlasReady:!!this.closeAtlas,closeTerrainFailure:this.closeFailure,adaptiveContourIntervalMeters:this.adaptiveContourInterval,adaptiveContourCells:this.adaptiveContourCells,adaptiveContourDetailedCells:this.adaptiveContourDetailedCells,terrainFlattenVolumes:this.flatteners.length}}
}

export const terrainModes=MODES;
export const getTileOrigin=tileOrigin;
export {lightingCornerGrid,smoothLightingElevation,normalizedCell,normalizedProfile,coarseCornerHeight,rotatedIndex,unpackFour,basemapTileRange,basemapTextureTransform,terrainAtlasCell,terrainHeightBlendWeights,closeTerrainCellEligible,closeTerrainCellOccludesRaster,installCloseCoverageDiscard,applyFlattenVolumes,adaptiveContourInterval,appendAdaptiveContours,TERRAIN_TEXTURE_PERIOD_METERS};
