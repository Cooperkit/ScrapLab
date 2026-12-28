import {ShaderChunk} from './vendor/three.module.min.js';

// Match the installed DrillbotManager spacing and end clamps. Inputs are
// authored TP bones expressed in the foot-relative, Y-up character space.
export function attachmentTransforms(T,metadata,attachment){
 const bone=key=>{
  const raw=metadata.Bones?.[key];
  if(!Array.isArray(raw)||raw.length!==16||!raw.every(Number.isFinite))throw Error('Missing attachment joint');
  return new T.Matrix4().fromArray(raw).transpose();
 };
 const start=bone(attachment.Bone);
 if(attachment.Kind!=='SPINE'){
  start.multiply(new T.Matrix4().makeTranslation(...attachment.Offset));
  return [start.scale(new T.Vector3(...attachment.Scale))];
 }
 const from=new T.Vector3().setFromMatrixPosition(start);
 const direction=new T.Vector3().setFromMatrixPosition(bone(attachment.End)).sub(from);
 const length=direction.length(),diameter=Math.max(4,Math.min(24,length))/4;
 if(length<1e-5||length>240)throw Error('Invalid connector span');
 direction.normalize();
 const count=Math.max(1,Math.min(40,Math.round(length/diameter)));
 const q=new T.Quaternion().setFromUnitVectors(new T.Vector3(0,1,0),direction);
 return Array.from({length:count},(_,i)=>new T.Matrix4().compose(
  from.clone().addScaledVector(direction,i*diameter),q,new T.Vector3(.25,i===0?.25:diameter/16,.25)));
}

// Adjacent opaque, identically shaded outfit surfaces share one vertex
// buffer range and one draw. Separate samplers preserve repeat seams, native
// mip chains and derivatives. Three surfaces consume nine fragment samplers.
function groupable(v){
 return v.renderMode==='OPAQUE'&&v.diffuse&&v.asg&&v.normal&&!v.matcap&&!v.gradient&&
  !v.painted&&!v.doubleSided&&!v.vertexOcclusion&&!v.trimMaterial&&!v.occlusionInNormalSlot&&
  !v.detailNormal&&!v.textureTiling?.length&&!v.diffuseUvChannel&&!v.normalUvChannel&&!v.asgUvChannel;
}
export function outfitRanges(parts,wardrobe){
 const ranges=[];
 for(let i=0;i<parts.length;){
  const start=i++,first=parts[start];let count=first.Count;
  if(wardrobe&&groupable(first.Material))while(i<parts.length&&i-start<3&&groupable(parts[i].Material)){
   count+=parts[i++].Count;
  }
  ranges.push({start,end:i,count});
 }
 return ranges;
}

export function bindOutfit(material,materials,counts){
 if(materials.length===1)return;
 const slots=[['map','vMapUv','map_fragment'],['normalMap','vNormalMapUv','normal_fragment_maps'],['specularMap','vSpecularMapUv','specularmap_fragment']];
 const dependencies=[];
 for(const [name] of slots)for(const m of materials){
  if(!m[name]||m[name].channel||m[name].userData?.scraplabGlossRG!==materials[0][name].userData?.scraplabGlossRG)throw Error('Unexpected character sampler layout');
  dependencies.push(m[name]);
 }
 material.scraplabTextureDependencies=dependencies;
 const compile=material.onBeforeCompile.bind(material),key=material.customProgramCacheKey.bind(material);
 material.customProgramCacheKey=()=>key()+'|outfit-'+materials.length;
 material.onBeforeCompile=shader=>{
  compile(shader);
  shader.uniforms.outfitEnd={value:[counts[0],counts[0]+counts[1]]};
  shader.vertexShader='varying float vOutfit;uniform vec2 outfitEnd;\n'+shader.vertexShader.replace(
   '#include <begin_vertex>','#include <begin_vertex>\nvOutfit=float(float(gl_VertexID)>=outfitEnd.x)+float(float(gl_VertexID)>=outfitEnd.y);');
  let declarations='varying float vOutfit;\n',functions='';
  for(const [name,uv,chunk] of slots){
   const fn='outfit_'+name;
   functions+='vec4 '+fn+'(vec2 uv){vec2 dx=dFdx(uv),dy=dFdy(uv);vec4 sampleValue=vec4(0.);\n';
   for(let i=1;i<materials.length;i++){
    const uniform=fn+'_'+i;
    shader.uniforms[uniform]={value:materials[i][name]};
    declarations+='uniform sampler2D '+uniform+';\n';
    functions+='if(abs(vOutfit-'+i+'.0)<0.5)sampleValue=textureGrad('+uniform+',uv,dx,dy); else\n';
   }
   functions+='sampleValue=textureGrad('+name+',uv,dx,dy);return sampleValue;}\n';
   const patched=ShaderChunk[chunk].replaceAll('texture2D( '+name+', '+uv+' )',fn+'('+uv+')');
   if(patched===ShaderChunk[chunk])throw Error('Character sampler chunk changed');
   shader.fragmentShader=shader.fragmentShader.replace('#include <'+chunk+'>',patched);
  }
  shader.fragmentShader=declarations+shader.fragmentShader.replace('void main()',functions+'void main()');
 };
}
