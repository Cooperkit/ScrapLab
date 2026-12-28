// The saved shape is a right triangular prism. Construct the frame in
// physical grid units before normalizing back to the shared instance basis.
// The block UV remains affine across all strips, even on the sloping face.
const faces=[[0,1,2,5],[6,7,8,11],[12,13,14],[15,16,17],[18,19,20,23]];
export function wedgeWidth(def,visual){
 if(!def?.wedgeBorderDiffuse||!def.wedgeBorderAsg||!def.wedgeBorderNormal)return 0;
 const w=def.wedgeFrameSize;
 if(w!=null)return Number.isFinite(w)&&w>=0&&w<=.5?w:0;
 // Some registrations omit frameSize. Estimate from the declared solid
 // and glass examples and keep that distinction in the instance metadata.
 return visual?.renderMode==='GLASS_BLEND'?.10:.15;
}
export function frameWedge(T,g,size,width){
 if(!(width>0&&width<=.5))return g;
 const scale=new T.Vector3(size.x,size.z,size.y);
 if(![size.x,size.y,size.z].every(n=>Number.isFinite(n)&&n>=.05))return g;
 const {position:p,normal:n,uv:u}=g.attributes;
 const positions=[],normals=[],uvs=[],frame=[];
 for(const indices of faces){
  const count=indices.length,vertices=indices.map(i=>new T.Vector3().fromBufferAttribute(p,i).multiply(scale));
  const origin=vertices[0],along=vertices[1].clone().sub(origin),across=vertices[count-1].clone().sub(origin);
  const normal=along.clone().cross(across).normalize(),unit=new T.Vector3().fromBufferAttribute(n,indices[0]);
  const distances=[],inward=[];
  for(let i=0;i<count;i++){
   const v=vertices[(i+1)%count].clone().sub(vertices[i]);
   distances.push(v.length());inward.push(normal.clone().cross(v).normalize());
  }
  // Inradius bounds even a very shallow triangle. The product-over-sum
  // form avoids cancellation on long, thin tips.
  const radius=count===3?distances[0]*distances[2]/(distances[0]+distances[1]+distances[2]):Math.min(...distances)*.5;
  const w=Math.min(width,radius*.96);
  const inset=vertices.map((v,i)=>{
   const a=inward[(i+count-1)%count],b=inward[i];
   return v.clone().addScaledVector(a.clone().add(b),w/Math.max(1e-14,1+a.dot(b)));
  });
  const uv0=new T.Vector2().fromBufferAttribute(u,indices[0]);
  const du=new T.Vector2().fromBufferAttribute(u,indices[1]).sub(uv0);
  const dv=new T.Vector2().fromBufferAttribute(u,indices[count-1]).sub(uv0);
  function emit(point,edge=-1,t=0){
   const delta=point.clone().sub(origin);
   const tex=uv0.clone().addScaledVector(du,delta.dot(along)/along.lengthSq())
    .addScaledVector(dv,delta.dot(across)/across.lengthSq());
   positions.push(point.x/scale.x,point.y/scale.y,point.z/scale.z);
   normals.push(unit.x,unit.y,unit.z);uvs.push(tex.x,tex.y);
   const corner=v=>(v.x>0?1:0)|(v.y>0?2:0)|(v.z>0?4:0);
   // Very long triangular tips can cross the midpoint of the face.
   // Index the original corner instead of testing the inset's signs.
   const bits=corner(edge<0||t?vertices[inset.indexOf(point)]:point);
   if(edge<0){frame.push(0,0,0,bits);return}
   const len=distances[edge],start=vertices[edge];
   const s=point.clone().sub(start).dot(vertices[(edge+1)%count].clone().sub(start))/(len*len);
   frame.push(s,t,1,bits|(corner(start)<<3)|(corner(vertices[(edge+1)%count])<<6));
  }
  for(let j=2;j<count;j++){emit(inset[0]);emit(inset[j-1]);emit(inset[j])}
  for(let i=0;i<count;i++){
   const next=(i+1)%count;
   emit(vertices[i],i);emit(vertices[next],i);emit(inset[next],i,1);
   emit(vertices[i],i);emit(inset[next],i,1);emit(inset[i],i,1);
  }
 }
 g.setAttribute('position',new T.Float32BufferAttribute(positions,3));
 g.setAttribute('normal',new T.Float32BufferAttribute(normals,3));
 g.setAttribute('uv',new T.Float32BufferAttribute(uvs,2));
 g.setAttribute('scraplabFrame',new T.Float32BufferAttribute(frame,4));
 g.computeBoundingBox();g.computeBoundingSphere();return g;
}

export async function wedgeMaps(system,def,visual,chunk){
 const width=wedgeWidth(def,visual);
 if(!width)return null;
 const result=await Promise.allSettled([def.wedgeBorderDiffuse,def.wedgeBorderAsg,def.wedgeBorderNormal]
  .map((route,i)=>system.acquireTexture(route,i===0,'clamp',chunk)));
 if(result.some(t=>t.status!=='fulfilled'||!t.value?.isTexture)){
  // Keep the parent surface available even on installations with a missing
  // or unsupported optional frame map.
  if(system.stats)system.stats.frameFallbacks=(system.stats.frameFallbacks||0)+1;
  return null;
 }
 return {width,textures:result.map(t=>t.value),estimated:def.wedgeFrameSize==null};
}

// The CPU mesh has the same convex boundary, planar faces and affine
// parent UVs at every size. On the GPU only the internal strip joins move.
// Pack the parent corner, edge start and edge end into nine exact bits.
const frameVertex=`
 attribute vec4 scraplabFrame;
 uniform float scraplabWidth;
 vec3 wedgeCorner(int bits){
  return vec3(float(bits&1),float((bits>>1)&1),float((bits>>2)&1))-.5;
 }
 vec3 wedgeInset(vec3 p,vec3 size,vec3 face){
  float x=size.x,d=size.y,h=size.z,l=length(size.yz);
  if(abs(face.x)>.5){
   float w=min(scraplabWidth,.96*d*h/(d+h+l));
   if(p.y>0.)p.yz-=vec2(w*(l+h)/(d*h),w/d);
   else if(p.z<0.)p.yz+=vec2(w/h,w*(l+d)/(d*h));
   else p.yz+=vec2(w/h,-w/d);
  }else{
   float span=face.y>.25?l:(face.y<-.25?d:h);
   vec2 factor=1.-2.*min(scraplabWidth,.48*min(x,span))/vec2(x,span);
   p.x*=factor.x;
   if(face.y>=0.)p.y*=factor.y;
   if(abs(face.y)>.25)p.z*=factor.y;
  }
  return p;
 }
`;
const frameUv=`
 int bits=int(scraplabFrame.w);
 vec3 framePoint=wedgeCorner(bits);
 if(scraplabFrame.z<.5||scraplabFrame.y>.5)
  framePoint=wedgeInset(framePoint,scraplabBlockSize,scraplabFace);
 if(scraplabFrame.z>.5){
  vec3 a=wedgeCorner(bits>>3),b=wedgeCorner(bits>>6),edge=(b-a)*scraplabBlockSize.xzy;
  vFrame.x=dot((framePoint-a)*scraplabBlockSize.xzy,edge)/dot(edge,edge);
 }
 vec2 frameGrid=abs(scraplabFace.x)>.5?
  vec2(-scraplabFace.x*framePoint.z,framePoint.y):
  vec2(framePoint.x,abs(scraplabFace.y)>.25?-framePoint.z:framePoint.y);
 vec2 scraplabGridUv = ( (frameGrid+.5) *`;

const sample=`
 vec2 borderCoord=clamp(vec2(vFrame.x,1.-vFrame.y),vec2(.001),vec2(.999));
 vec4 frameDif=texture2D(frameDiffuse,borderCoord);
 vec4 frameSurface=texture2D(frameAsg,borderCoord);
 vec3 profile=texture2D(frameNormal,borderCoord).xyz*2.-1.;
 // A normalized tangent and bitangent preserve the bevel angle even on
 // long ramps. Finite differences run uniformly, before the alpha test.
 vec3 dx=dFdx(vFrameView),dy=dFdy(vFrameView);
 vec3 face=cross(dx,dy),tangent=dx*dFdy(vFrame.y)-dy*dFdx(vFrame.y);
 vec3 faceN=face*inversesqrt(max(dot(face,face),1e-30));
 tangent*=inversesqrt(max(dot(tangent,tangent),1e-30));
 vec3 bitangent=cross(faceN,tangent)*(gl_FrontFacing?1.:-1.);
 vec3 profileN=faceN*profile.z+tangent*profile.x-bitangent*profile.y;
 profileN*=inversesqrt(max(dot(profileN,profileN),1e-30));
 if(vFrame.z>.5){
  diffuseColor=vec4(mix(frameTint,frameDif.rgb,frameDif.a),opacity);
  #ifdef SL_FRAME_GLASS
   // Use the installed 1.52 glass index and the frame's own orientation.
   // Keep the block interior in its existing glass pass.
   vec3 eye=isOrthographic?vec3(0.,0.,1.):normalize(-vFrameView);
   float rim=.04258+.95742*pow(1.-clamp(abs(dot(profileN,eye)),0.,1.),5.);
   diffuseColor.rgb=mix(diffuseColor.rgb,frameDif.rgb,.25+rim*.75);
   diffuseColor.a+=frameSurface.g*(1.-diffuseColor.a)*(.12+.55*rim);
  #else
   diffuseColor.a*=frameSurface.r;
  #endif
 }
`;

export function installWedgeFrame(material,maps,tint){
 const previous=material.onBeforeCompile.bind(material),key=material.customProgramCacheKey.bind(material);
 const glass=material.userData.scraplabRenderMode==='GLASS_BLEND';
 material.onBeforeCompile=shader=>{
  previous(shader);
  const [diffuse,asg,normal]=maps.textures;
  Object.assign(shader.uniforms,{scraplabWidth:{value:maps.width},frameDiffuse:{value:diffuse},frameAsg:{value:asg},
   frameNormal:{value:normal},frameTint:{value:tint.clone()}});
  const vary='varying vec3 vFrame; varying vec3 vFrameView;\n';
  shader.vertexShader=vary+frameVertex+shader.vertexShader
   .replace('#include <uv_vertex>','vFrame=scraplabFrame.xyz;\n#include <uv_vertex>')
   .replace('vec2 scraplabGridUv = ( uv *',frameUv)
   .replace('#include <begin_vertex>','#include <begin_vertex>\n#if defined(USE_MAP) && defined(USE_INSTANCING)\ntransformed=framePoint;\n#endif')
   .replace('#include <project_vertex>','#include <project_vertex>\nvFrameView=mvPosition.xyz;');
  shader.fragmentShader=(glass?'#define SL_FRAME_GLASS\n':'')+vary+
   'uniform sampler2D frameDiffuse,frameAsg,frameNormal; uniform vec3 frameTint;\n'+shader.fragmentShader
   .replace('#include <alphatest_fragment>',sample+'\n#include <alphatest_fragment>')
   .replace('#include <normal_fragment_maps>','#include <normal_fragment_maps>\nif(vFrame.z>.5)normal=profileN;')
   .replace('#include <lights_fragment_begin>',`if(vFrame.z>.5){
    material.specularStrength=frameSurface.g;
    material.specularShininess=max(1.,exp2(frameSurface.b*8.));
   }
   #include <lights_fragment_begin>`);
 };
 material.customProgramCacheKey=()=>key()+'|wedge-frame-v2|'+(glass?'glass':'solid');
 Object.defineProperty(material,'scraplabTextureDependencies',{value:[
  ...(material.scraplabTextureDependencies||[]),...maps.textures],configurable:true});
 material.userData.scraplabWedgeFrame={width:maps.width,estimated:maps.estimated};
 return material;
}
