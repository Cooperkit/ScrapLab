// Adjacent projected groups can use different receiving materials while their
// decal shaders read exactly the same inputs. Merge only contiguous equal-state
// runs; retain every index, vertex, face owner and the original triangle order.
function sameProjectedMask(a,b){
 const maskedA=a?.alphaTest>0,maskedB=b?.alphaTest>0;
 if(maskedA!==maskedB||a?.side!==b?.side)return false;
 if(!maskedA)return true;
 // projectedDecalMaterials reads only these receiver fields. Texture identity
 // is deliberately strict: it also preserves mutable UV matrices, channels,
 // sampling/color state and the exact uniform texture bindings.
 return Object.is(a.alphaTest,b.alphaTest)&&Object.is(a.opacity,b.opacity)&&
  Object.is(a.userData?.scraplabAssetFadeBase?.opacity??a.opacity,b.userData?.scraplabAssetFadeBase?.opacity??b.opacity)&&
  (a.map||null)===(b.map||null)&&(a.alphaMap||null)===(b.alphaMap||null)&&
  !!a.userData?.scraplabPainted===!!b.userData?.scraplabPainted&&
  !!a.userData?.scraplabAsgMask===!!b.userData?.scraplabAsgMask;
}

// Projection numbers vertices in order of first use within each group.
// A single draw can select the original contiguous receiver
// masks by vertex number. No per-frame vertex copies, regrouping by texture,
// changed blend order, or changes to the picking geometry are needed.
// In a mixed group, preserve receiver culling without issuing a draw
// per change of face mode. The vertex welder never crosses a side change.
// FrontSide=0, BackSide=1, DoubleSide=2. The original material list is
// still used for raycasting. Single-sided batches use hardware culling.
function enableReceiverSides(T,material){
 material.side=T.DoubleSide;material.forceSinglePass=true;
 const configure=material.onBeforeCompile,program=material.customProgramCacheKey();
 material.customProgramCacheKey=()=>program+'-receiver-side-1';
 material.onBeforeCompile=function(shader,renderer){
  configure.call(this,shader,renderer);
  shader.vertexShader=shader.vertexShader
   .replace('#include <common>','#include <common>\nattribute float receiverSide; flat out float slSide;')
   .replace('#include <begin_vertex>','#include <begin_vertex>\nslSide=receiverSide;');
  shader.fragmentShader=shader.fragmentShader
   .replace('#include <common>','#include <common>\nflat in float slSide;')
   .replace('#include <clipping_planes_fragment>','#include <clipping_planes_fragment>\nif(slSide==(gl_FrontFacing?1.0:0.0))discard;');
 };
 return material;
}
export function projectedDrawMaterial(T,geometry,masks,materials,pages=null){
 let groups=geometry?.groups;
 const index=geometry?.index,position=geometry?.attributes?.position;
 if(!Array.isArray(groups)||groups.length<2||!index||
    !position||index.count<position.count||index.count>0x7fffffff||
    geometry.drawRange.start!==0||geometry.drawRange.count<index.count||
    !geometry.attributes.receiverUv||!geometry.attributes.receiverMaskUv)return null;
 // A single WebGL draw has one cull state. A split prologue may already
 // cover other sides, so start the tail with its own first material.
 const firstMaterial=materials[groups[0]?.materialIndex];
 if(!firstMaterial)return null;
 const mixed=groups.some(g=>materials[g.materialIndex]?.side!==firstMaterial.side);
 if(mixed){
  const side=geometry.attributes.receiverSide;
  if(!side||side.count!==position.count||side.itemSize!==1||side.normalized||
     !(side.array instanceof Uint8Array)||side.version)return null;
  const compact=[];
  let end=0,previousSolid=false;
  for(const g of groups){
   const m=masks[g.materialIndex];
   if(g.start!==end||!(g.count>0)||g.count%3||!m||!materials[g.materialIndex])return null;
   const solid=!(m.alphaTest>0);
   if(previousSolid&&solid)compact[compact.length-1].count+=g.count;
   else compact.push({...g});
   previousSolid=solid;
   end+=g.count;
  }
  if(end!==index.count)return null;
  if(compact.length===1)return enableReceiverSides(T,firstMaterial.clone());
  groups=compact;
 }
 if(groups.length>32)return null;
 // Validate every index before allocating a shader. Each page shares
 // the original index and vertex buffer, including absolute gl_VertexID.
 const parts=[];
 let slots=[],ends=[],ids=[],start=0,end=0,vertices=0;
 for(const g of groups){
  const m=masks[g.materialIndex];
  if(g.start!==end||!(g.count>0)||g.count%3||!m||!materials[g.materialIndex])return null;
  let slot=-1;
  if(m.alphaTest>0){
   slot=slots.findIndex(s=>sameProjectedMask(m,s));
   if(slot<0&&slots.length===6){
    if(!pages)return null;
    parts.push({start,count:end-start,slots,ends,ids});
    start=end;slots=[];ends=[];ids=[];
   }
   if(slot<0){slot=slots.length;slots.push(m)}
  }
  const first=vertices;
  end+=g.count;
  if(!Number.isSafeInteger(end)||end>index.count)return null;
  for(let i=g.start;i<end;i++){
   const id=index.array[i];
   if(id<first||id>vertices)return null;
   if(id===vertices)vertices++;
  }
  ends.push(vertices);ids.push(slot);
 }
 // At most two samplers per receiver plus the atlas. Stay within WebGL 2's
 // guaranteed fragment texture budget even with renderer-provided samplers.
 if(end!==index.count||vertices!==position.count||!slots.length)return null;
 if(!parts.length)return rangeMaterial(T,firstMaterial,mixed,slots,ends,ids);
 parts.push({start,count:end-start,slots,ends,ids});
 for(const part of parts)pages.push({
  start:part.start,count:part.count,
  material:rangeMaterial(T,firstMaterial,mixed,part.slots,part.ends,part.ids)
 });
 return pages[0].material;
}
function rangeMaterial(T,firstMaterial,mixed,slots,ends,ids){
 const vertices=ends[ends.length-1];
 const material=firstMaterial.clone(),atlas=material.map;
 const capacity=slots.length<=2?2:slots.length<=4?4:6;
 const ranges=ids.length<=4?4:ids.length<=12?12:32;
 const data=new Int32Array(ranges*2);
 for(let i=0;i<ranges;i++){
  data[i*2]=ends[i]??vertices;
  data[i*2+1]=ids[i]??-1;
 }
 material.customProgramCacheKey=()=>'scraplab-projected-ranges-v1-'+capacity+'-'+ranges;
 material.onBeforeCompile=shader=>{
  shader.uniforms.decalRanges={value:data};
  const vertex=[
   'uniform ivec2 decalRanges['+ranges+'];',
   'attribute vec2 receiverUv, receiverMaskUv;',
   'varying vec2 vReceiverUv, vReceiverMaskUv;',
   'flat out int vReceiverSlot;'
  ].join('\n');
  const assign=[
   'vReceiverUv=receiverUv; vReceiverMaskUv=receiverMaskUv;',
   'vReceiverSlot=-1;',
   'for(int i=0;i<'+ranges+';i++){',
   ' if(gl_VertexID<decalRanges[i].x){ vReceiverSlot=decalRanges[i].y; break; }',
   '}'
  ].join('\n');
  const uniforms=['varying vec2 vReceiverUv, vReceiverMaskUv;','flat in int vReceiverSlot;'];
  const sample=[];
  for(let i=0;i<capacity;i++){
   const receiver=slots[i],diffuse=receiver?.map,mask=receiver?.alphaMap;
   const s='scrapMask'+i;
   uniforms.push('uniform sampler2D '+s+'D, '+s+'M;',
    'uniform mat3 '+s+'DUv, '+s+'MUv;', 'uniform vec4 '+s+'Params;');
   shader.uniforms[s+'D']={value:diffuse||atlas};
   shader.uniforms[s+'M']={value:mask||atlas};
   shader.uniforms[s+'DUv']={value:diffuse?.matrix||new T.Matrix3()};
   shader.uniforms[s+'MUv']={value:mask?.matrix||new T.Matrix3()};
   shader.uniforms[s+'Params']={value:new T.Vector4(receiver?.opacity??1,
    receiver?.alphaTest??0,diffuse&&!receiver?.userData?.scraplabPainted?1:0,mask?(receiver.userData?.scraplabAsgMask?2:1):0)};
   // A slot is flat across each triangle. Keep all matrices, opacity and
   // comparisons identical to the one-material-per-mask shader.
   sample.push('if(vReceiverSlot=='+i+'){',
    ' vec4 p='+s+'Params; float a=p.x;',
    ' if(p.z>.5)a*=texture2D('+s+'D,('+s+'DUv*vec3(vReceiverUv,1.0)).xy).a;',
    ' if(p.w>.5){vec4 v=texture2D('+s+'M,('+s+'MUv*vec3(vReceiverMaskUv,1.0)).xy);a*=p.w>1.5?v.r:v.g;}',
    ' if(a<p.y)discard;',
    '}');
  }
  shader.vertexShader=shader.vertexShader.replace('#include <common>','#include <common>\n'+vertex)
   .replace('#include <begin_vertex>','#include <begin_vertex>\n'+assign);
  shader.fragmentShader=shader.fragmentShader.replace('#include <common>','#include <common>\n'+uniforms.join('\n'))
   .replace('#include <clipping_planes_fragment>','#include <clipping_planes_fragment>\n'+sample.join('\n'));
 };
 return mixed?enableReceiverSides(T,material):material;
}

export function coalesceProjectedDecalGroups(geometry,masks){
 const source=geometry?.groups;
 if(!Array.isArray(source)||source.length<2||!Array.isArray(masks))return masks;
 // Unrecognized ranges keep the original path. Validate before mutating any
 // group so future callers cannot publish a partially transformed draw list.
 for(const group of source)if(!Number.isSafeInteger(group.start)||group.start<0||
  !Number.isSafeInteger(group.count)||group.count<=0||group.start%3||group.count%3||
  !Number.isInteger(group.materialIndex)||group.materialIndex<0||group.materialIndex>=masks.length)return masks;
 const groups=[],retained=[];let previous=null,mask;
 for(const group of source){
  const next=masks[group.materialIndex];
  if(previous&&previous.start+previous.count===group.start&&sameProjectedMask(mask,next))previous.count+=group.count;
  else{previous={start:group.start,count:group.count,materialIndex:retained.length};groups.push(previous);retained.push(next);mask=next}
 }
 if(groups.length===source.length)return masks;
 geometry.clearGroups();for(const group of groups)geometry.addGroup(group.start,group.count,group.materialIndex);
 return retained;
}
