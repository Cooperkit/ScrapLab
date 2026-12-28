export const UNIT_MODEL_VERSION=2;
export const UNIT_MODEL_VISIBILITY=Object.freeze({enterDistance:240,leaveDistance:300,preloadDistance:360,enterPixels:6,leavePixels:4,preloadPixels:3,frustumPadding:1.15,leaveGraceMs:750});
export const UNIT_MODEL_MAP_VISIBILITY=Object.freeze({enterPixels:12,leavePixels:8,preloadPixels:6});
export const UNIT_MODEL_LIMITS=Object.freeze({
 HIGH:{instances:96,draws:32,textures:96*1048576,geometry:48*1048576,loads:2},
 BALANCED:{instances:64,draws:24,textures:64*1048576,geometry:32*1048576,loads:2},
 LOW:{instances:24,draws:12,textures:32*1048576,geometry:16*1048576,loads:1}
});
export function decodeCharacter(buffer){
 if(!(buffer instanceof ArrayBuffer)||buffer.byteLength<32||buffer.byteLength>16*1048576)throw Error('Character cache size is invalid');
 const view=new DataView(buffer),header=view.getUint32(8,true),count=view.getUint32(12,true),offset=16+header+(4-header%4)%4;
 if(new TextDecoder().decode(new Uint8Array(buffer,0,8))!=='SLCHAR01'||header<2||header>1048576||count<24||count%8||count>2400000||offset+count*4>buffer.byteLength)throw Error('Character cache header is invalid');
 const metadata=JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(new Uint8Array(buffer,16,header)));
 if(metadata.Version!==UNIT_MODEL_VERSION||metadata.Convention!=='METRES_Y_UP_FOOT_ORIGIN'||!Array.isArray(metadata.Parts)||!metadata.Parts.length||metadata.Parts.length>96)throw Error('Unsupported character cache contract');
 for(const bounds of [metadata.Minimum,metadata.Maximum])if(!Array.isArray(bounds)||bounds.length!==3||bounds.some(v=>!Number.isFinite(v)||Math.abs(v)>128))throw Error('Character bounds are invalid');
 if(metadata.Minimum.some((n,i)=>n>metadata.Maximum[i]))throw Error('Character bounds are inverted');
 const extras=metadata.TrimFloats??0;
 if(!Number.isInteger(extras)||extras<0||extras>count/8*3||offset+(count+extras)*4!==buffer.byteLength)throw Error('Invalid trim buffer length');
 let trimEnd=0,end=0;for(const part of metadata.Parts){if(!Number.isInteger(part.Start)||part.Start!==end||!Number.isInteger(part.Count)||part.Count<3||part.Count%3||!part.Material||part.Start+part.Count>count/8)throw Error('Character submesh range is invalid');end+=part.Count;
  if(part.Material.trimMaterial){if(part.TrimStart!==trimEnd)throw Error('Invalid trim range');trimEnd+=part.Count*3}
  else if((part.TrimStart??-1)!==-1)throw Error('Unexpected trim range');
 }
 if(trimEnd!==extras)throw Error('Unused character trim data');
 if(end!==count/8)throw Error('Character cache has unowned vertices');
 const vertices=new Float32Array(buffer,offset,count);for(const n of vertices)if(!Number.isFinite(n))throw Error('Character cache contains non-finite attributes');
 const trim=new Float32Array(buffer,offset+count*4,extras);
 for(const n of trim)if(!Number.isFinite(n)||Math.abs(n)>65536)throw Error('Invalid trim attributes');
 return{metadata,vertices,trim};
}
export function modelEligibility({distance,pixels,visible=true,retained=false,orthographic=false}){
 const v=orthographic?UNIT_MODEL_MAP_VISIBILITY:UNIT_MODEL_VISIBILITY;
 return visible&&Number.isFinite(distance)&&Number.isFinite(pixels)&&(orthographic||distance<=(retained?v.leaveDistance:v.enterDistance))&&pixels>=(retained?v.leavePixels:v.enterPixels);
}
// Saved Unit XYZ is the serialized foot origin, not runtime character.worldPosition.
// Preserve elevated/cave positions; snapping to terrain would corrupt these placements.
export function unitModelOrigin(entity){const p=entity.position;return{x:p.x,y:p.z,z:-p.y}}
// Local +Z faces forward. Game north (+Y) points toward scene -Z.
export function unitModelAngle(entity){
 const yaw=entity.unit?.savedYaw;
 return Number.isFinite(yaw)?Math.PI+yaw:0;
}
export function unitFootprint(entity,bounds,out={}){
 const a=unitModelAngle(entity),c=Math.cos(a),s=Math.sin(a),{min,max}=bounds;
 const x=(min.x+max.x)*.5,z=(min.z+max.z)*.5;
 out.x=c*x+s*z;out.z=c*z-s*x;
 out.minZ=out.z-(Math.abs(c)*(max.z-min.z)+Math.abs(s)*(max.x-min.x))*.5;
 return out;
}
export function nearbyUnitCandidates(spatial,camera,fallback){
 if(!camera?.isPerspectiveCamera)return fallback;
 const r=UNIT_MODEL_VISIBILITY.preloadDistance+8,x=camera.position.x,y=-camera.position.z,result=[...fallback],seen=new Set(fallback.map(e=>e.stableId));
 for(let bx=Math.floor((x-r)/256);bx<=Math.floor((x+r)/256);bx++)for(let by=Math.floor((y-r)/256);by<=Math.floor((y+r)/256);by++){
  const list=spatial.get(`${bx},${by}`);if(list)for(const e of list)if(e.layer==='robots'&&e.unit&&!seen.has(e.stableId)&&Math.abs(e.position.x-x)<=r&&Math.abs(e.position.y-y)<=r){result.push(e);seen.add(e.stableId)}
 }
 return result;
}
export function modelAppearance(entity,definition){
 const seed=entity?.unit?.seedType||'';
 return definition?.Attachments?.length?`${definition.Id}|${seed}`:definition?.Id||'';
}
export class CharacterReservations{
 constructor(resources){this.resources=resources;this.refs=new Map();this.entries=new Map();this.geometry=0;this.textures=0;this.peakGeometry=0;this.peakTextures=0}
 reserve(key,definition,extraRoutes,limits){
  if(this.entries.has(key))return true;
  const routes=[...new Set([...(definition.Textures||[]),...extraRoutes])],geometry=definition.GeometryReservation||12*1048576;
  let textures=0;const unique=new Set();for(const route of routes){const resource=this.resources[route];if(!resource||!(resource.Bytes>0))return false;const id=resource.Identity||route;if(!unique.has(id)&&!this.refs.has(id))textures+=resource.Bytes;unique.add(id)}
  // The fixed allowance includes all instance matrices/reveal buffers, including staging.
  if(this.geometry+geometry+2*1048576>limits.geometry||this.textures+textures>limits.textures)return false;
  const identities=[];for(const route of routes){const resource=this.resources[route],id=resource.Identity||route;if(identities.includes(id))continue;identities.push(id);let ref=this.refs.get(id);if(!ref){ref={count:0,bytes:resource.Bytes};this.refs.set(id,ref);this.textures+=ref.bytes}ref.count++}
  this.geometry+=geometry;this.entries.set(key,{geometry,identities});this.peakGeometry=Math.max(this.peakGeometry,this.geometry+2*1048576);this.peakTextures=Math.max(this.peakTextures,this.textures);return true;
 }
 resize(key,bytes,limits){const entry=this.entries.get(key);if(!entry||bytes<0||this.geometry-entry.geometry+bytes+2*1048576>limits.geometry)return false;this.geometry+=bytes-entry.geometry;entry.geometry=bytes;this.peakGeometry=Math.max(this.peakGeometry,this.geometry+2*1048576);return true}
 release(key){const entry=this.entries.get(key);if(!entry)return;this.geometry-=entry.geometry;for(const id of entry.identities){const ref=this.refs.get(id);if(--ref.count===0){this.textures-=ref.bytes;this.refs.delete(id)}}this.entries.delete(key)}
}
