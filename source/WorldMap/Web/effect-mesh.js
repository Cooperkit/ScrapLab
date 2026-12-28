import {CURVE_SAMPLES,vector} from './particle-data.js';
import {meshMotion} from './effect-data.js';
import {PATH_VERTEX} from './particle-path.js';
import {CONE_LIGHT,coneProfile,slotFor} from './effect-surface.js';

const VERTEX=`
#include <clipping_planes_pars_vertex>
attribute float slot;
#ifdef LASER_PAIR
 attribute float laserSlot;
 varying float vLaserSlot;
#endif
#ifdef EFFECT_UV1
 attribute vec2 effectUv1;
#endif
#ifdef EFFECT_AO
 attribute float effectAo;
#endif
attribute vec3 pose0,pose1,pose2,normal0,normal1,normal2;
uniform vec3 uPosePeriods,uTurnPeriods;
uniform float uAngularDrag;
uniform sampler2D uData,uCurves,uMeshCurves;
uniform float uDataRows,uCurveRows,uMeshCurveRows,uTime,uFade,uFacing;
${PATH_VERTEX}
varying vec2 vUv,vUv1;
varying float vAo;
varying vec4 vColor,vAtlas;
varying vec3 vWorld,vNormal;
vec4 record(float c){return texture2D(uData,vec2((c+.5)/16.,(slot+.5)/uDataRows));}
vec4 curve(float row,float t){return texture2D(uCurves,vec2((clamp(t,0.,1.)*127.+.5)/128.,(row+.5)/float(textureSize(uCurves,0).y)));}
vec3 rotateQ(vec4 q,vec3 v){return v+2.*cross(q.xyz,cross(q.xyz,v)+q.w*v);}
vec3 spin(vec3 p,vec3 a,float t){float c=cos(t),s=sin(t);return p*c+cross(a,p)*s+a*dot(a,p)*(1.-c);}
vec4 motionAt(vec4 meta,float row,float t){return texture2D(uMeshCurves,vec2((row*128.+clamp(t,0.,1.)*127.+.5)/256.,(meta.x+.5)/uMeshCurveRows));}
float phase(float t,float age,float period){return period>0.?fract(age/period):t;}
mat3 turns(vec3 a){
 vec3 c=cos(a),s=sin(a);
 return mat3(c.z,s.z,0.,-s.z,c.z,0.,0.,0.,1.)*
        mat3(c.y,0.,-s.y,0.,1.,0.,s.y,0.,c.y)*
        mat3(1.,0.,0.,0.,c.x,s.x,0.,-s.x,c.x);
}
void main(){
 #ifdef LASER_PAIR
 vLaserSlot=laserSlot;
 #endif
 vec4 p=record(0.),vel=record(1.),force=record(2.),size=record(3.),tint=record(4.),meta=record(5.),axis=record(6.),atlas=record(7.),anim=record(8.),q=record(9.),scale=record(10.),dimensions=record(12.),rotationAxis=record(13.);
 float age=mod(uTime+vel.w,force.w),t=clamp(age/p.w,0.,1.);
 vec4 c=curve(meta.x*4.,t),shape=curve(meta.x*4.+1.,t),motion=curve(meta.x*4.+2.,t),rules=curve(meta.x*4.+3.,t);
 if(!emitted(anim.z,rules.y,floor((uTime+vel.w)/force.w))){gl_Position=vec4(2.,2.,2.,1.);return;}
 vec4 extra=motionAt(meta,0.,t);
 if(uPosePeriods.x>0.)extra.y=motionAt(meta,0.,phase(t,age,uPosePeriods.x)).y;
 if(uPosePeriods.y>0.)extra.z=motionAt(meta,0.,phase(t,age,uPosePeriods.y)).z;
 if(uPosePeriods.z>0.)extra.w=motionAt(meta,0.,phase(t,age,uPosePeriods.z)).w;
 vec3 turn=motionAt(meta,1.,t).xyz;
 if(uTurnPeriods.x>0.)turn.x=motionAt(meta,1.,phase(t,age,uTurnPeriods.x)).x;
 if(uTurnPeriods.y>0.)turn.y=motionAt(meta,1.,phase(t,age,uTurnPeriods.y)).y;
 if(uTurnPeriods.z>0.)turn.z=motionAt(meta,1.,phase(t,age,uTurnPeriods.z)).z;
 float drag=max(0.,axis.w),decay=drag>.0001?(1.-exp(-drag*age))/drag:age,acc=drag>.0001?(age-decay)/drag:.5*age*age;
 vec3 center=p.xyz+vel.xyz*decay+force.xyz*acc+rotateQ(q,motion.xyz*p.w*scale.xyz);
 vec4 fade=record(14.);
 if(fade.z>1.5){
  // The camera-distance graph uses only X. Spare channels carry the
  // unrotated part of the velocity integral, indexed by lifetime.
  center+=curve(uCurveRows*.8+meta.x,t).yzw*p.w*scale.xyz;
  fade.z-=2.;
 }
 vec4 path=trackAt(rotationAxis.w,age);
 float until=record(11.).x;
 if(path.a<=0.||age>=p.w||(until<0.&&age>=-until)||uFade<=0.){gl_Position=vec4(2.,2.,2.,1.);return;}
 center+=path.xyz;
 vec3 heading=vel.xyz*exp(-drag*age)+force.xyz*decay;
 if(dot(heading,heading)<.000001)heading=axis.xyz;
 heading=normalize(heading);vec3 reference=rotateQ(q,vec3(1.,0.,0.)),right=reference-heading*dot(reference,heading);
 if(dot(right,right)<.00001){reference=rotateQ(q,vec3(0.,0.,1.));right=reference-heading*dot(reference,heading);}
 right=normalize(right);vec3 forward=normalize(cross(right,heading));
 mat3 basis=mod(rotationAxis.w,2.)>.5?mat3(right,heading,forward):mat3(rotateQ(q,vec3(1.,0.,0.)),rotateQ(q,vec3(0.,1.,0.)),rotateQ(q,vec3(0.,0.,1.)));
 if(uFacing>.5)basis=mat3(vec3(viewMatrix[0][0],viewMatrix[1][0],viewMatrix[2][0]),vec3(viewMatrix[0][1],viewMatrix[1][1],viewMatrix[2][1]),vec3(viewMatrix[0][2],viewMatrix[1][2],viewMatrix[2][2]));
 // Installed mesh vertices are measured in quarter-metre blocks.
 vec3 dims=.25*max(vec3(.00001),vec3(size.x*shape.x,size.y*shape.y,dimensions.x*rules.w)*dimensions.yzw);
 vec3 spinAxis=rotationAxis.xyz;if(dot(spinAxis,spinAxis)<.00001)spinAxis=vec3(0.,1.,0.);spinAxis=normalize(spinAxis);
 float angle=size.z+size.w*(uAngularDrag>.0001?(1.-exp(-uAngularDrag*age))/uAngularDrag:age);
 vec3 local=position+(pose0-position)*extra.y+(pose1-position)*extra.z+(pose2-position)*extra.w;
 vec3 n=normal+(normal0-normal)*extra.y+(normal1-normal)*extra.z+(normal2-normal)*extra.w;
 basis*=turns(turn);
 vWorld=center+basis*spin(local*dims,spinAxis,angle);vNormal=normalize(basis*spin(n/dims,spinAxis,angle));
 gl_Position=projectionMatrix*viewMatrix*vec4(vWorld,1.);
 vec4 mvPosition=viewMatrix*vec4(vWorld,1.);
 #include <clipping_planes_vertex>
 float frames=max(1.,atlas.w-atlas.z),frame=extra.x>=0.?floor(extra.x*(frames-1.)):floor(age*anim.x);
 frame=anim.y>.5?mod(frame,frames):min(frame,frames-1.);frame+=atlas.z;
 vAtlas=vec4(atlas.xy,mod(frame,atlas.x),floor(frame/atlas.x));vUv=uv;
 vUv1=vec2(0.);
 #ifdef EFFECT_UV1
 vUv1=effectUv1;
 #endif
 vAo=1.;
 #ifdef EFFECT_AO
 vAo=clamp(effectAo<=.0031308?12.92*effectAo:1.055*pow(max(effectAo,0.),1./2.4)-.055,0.,1.);
 #endif
 vColor=tint*c;vColor.a*=uFade*(age<p.w?1.:0.);
 if(fade.z>.5){
  float f=clamp((fade.x-distance(cameraPosition,center))/max(.0001,fade.x-fade.y),0.,1.);
  vColor.a*=curve(floor(uCurveRows/5.)*4.+meta.x,f).x;
 }
}`;

const FRAGMENT=`
#include <clipping_planes_pars_fragment>
#ifdef LIGHT_CONE
 ${CONE_LIGHT}
#endif
uniform sampler2D uAsg,uNormal,uBase,uLightCap,uLaser,uMask,uFlow;
#ifdef LASER_PAIR
 uniform sampler2D uAltLaser,uAltMask;
 uniform vec4 uAltBase,uAltHighlight,uAltEdge,uAltScan;
 uniform float uAltHasMask;
 varying float vLaserSlot;
#endif
uniform vec4 uLaserBase,uLaserHighlight,uEdge,uScan,uChannel,uRepeat;
uniform sampler2D uDetailNormal;
uniform float uHasDetail;
uniform vec2 uScroll,uLaserTexel;
uniform float uFamily,uHasBase,uHasMask,uFlowSpeed;
uniform vec2 uAsgTexel,uNormalTexel,uSurfaceOpacity;
uniform float uHasAsg,uHasNormal,uAnimated,uPackedUv,uWaveStrength,uWaveSpeed,uTime;
varying vec2 vUv,vUv1;
varying float vAo;
varying vec4 vColor,vAtlas;
varying vec3 vWorld,vNormal;
vec2 sheet(vec2 uv,vec2 texel){if(uAnimated<.5)return uv;if(uPackedUv>.5)return clamp(uv,vec2(0.,1.-1./vAtlas.y)+.5*texel,vec2(1./vAtlas.x,1.)-.5*texel)+vec2(vAtlas.z,-vAtlas.w)/vAtlas.xy;vec2 inset=.5*texel*vAtlas.xy;return(clamp(uv,inset,1.-inset)+vec2(vAtlas.z,vAtlas.y-1.-vAtlas.w))/vAtlas.xy;}
void main(){
 #include <clipping_planes_fragment>
 vec2 shift=uScroll*uTime;
 vec2 baseUv=mix(vUv,vUv1,uChannel.x)*uRepeat.x+shift;
 vec2 source=mix(vUv,vUv1,uChannel.y)*uRepeat.y+shift;
 vec2 flow=vec2(0.);
 if(uFlowSpeed>0.)flow=(texture2D(uFlow,vUv).rg-.5)*.12;
 float tick=fract(uTime*uFlowSpeed);
 vec2 uv=sheet(source,uAsgTexel);
 vec4 asg=uHasAsg>.5?texture2D(uAsg,uv):vec4(1.,.6,.5,1.);
 vec4 base=uHasBase>.5?texture2D(uBase,sheet(baseUv,uAsgTexel)):vec4(1.);
 float alpha=vColor.a*(gl_FrontFacing?uSurfaceOpacity.x:uSurfaceOpacity.y);
 if(uFamily==1.)alpha*=uEdge.w>.5?1.:asg.r;
 else if(uFamily!=3.)alpha*=asg.r;
 if(alpha<.002)discard;
 vec3 n=normalize(vNormal)*(gl_FrontFacing?1.:-1.);
 if(uHasNormal>.5){
  vec2 coord=mix(vUv,vUv1,uChannel.z)*uRepeat.z;
  vec2 st=sheet(coord+shift,uNormalTexel);
  vec3 tangentNormal=texture2D(uNormal,st-flow*tick).xyz;
  if(uFlowSpeed>0.)tangentNormal=mix(tangentNormal,texture2D(uNormal,st-flow*fract(tick+.5)).xyz,abs(tick*2.-1.));
  tangentNormal=tangentNormal*2.-1.;
  if(uHasDetail>.5){
   vec2 detailUv=mix(vUv,vUv1,uChannel.w)*uRepeat.w;
   vec3 grain=texture2D(uDetailNormal,detailUv).xyz*2.-1.;
   tangentNormal=vec3(tangentNormal.xy+grain.xy,tangentNormal.z*grain.z);
  }
  vec3 dx=dFdx(vWorld),dy=dFdy(vWorld);vec2 tx=dFdx(coord),ty=dFdy(coord);
  vec3 tangent=dx*ty.y-dy*tx.y,bitangent=-dx*ty.x+dy*tx.x;float length2=max(dot(tangent,tangent),dot(bitangent,bitangent));
  if(length2>.0000001)n=normalize(mat3(tangent*inversesqrt(length2),bitangent*inversesqrt(length2),n)*tangentNormal);
 }
 n=normalize(n+uWaveStrength*.035*vec3(sin(vWorld.z*3.+uTime*uWaveSpeed),0.,cos(vWorld.x*3.-uTime*uWaveSpeed)));
 vec3 light=normalize(vec3(-.34,.84,-.42)),view=normalize(cameraPosition-vWorld);float facing=max(0.,dot(n,view));
 float fresnel=pow(max(0.,1.-facing),4.),sun=max(0.,dot(n,light)),spec=pow(max(0.,dot(n,normalize(light+view))),mix(16.,96.,asg.b))*asg.g;
 vec3 rgb=vColor.rgb*(.5+.5*sun)+vec3(.18,.23,.28)*fresnel+vec3(spec*.35);
 #ifdef LIGHT_CONE
 vec4 beam=coneLight(base,vColor.rgb,vWorld,n);rgb=beam.rgb;alpha*=beam.a;
 #else
 if(uFamily==1.){
  // Paint is masked by the installed diffuse alpha on the industrial trim.
  vec3 paint=mix(vec3(1.),vColor.rgb,uEdge.w>.5?base.a:0.);
  rgb=base.rgb*paint*vAo*mix(.28,1.,asg.r)*(.53+.48*sun)+spec*.28;
 }else if(uFamily==2.||uFamily==4.){
  vec2 capUv=clamp((mat3(viewMatrix)*n).xy*.49+.5,.01,.99);
  vec4 profile=texture2D(uLightCap,capUv);
  vec3 cap=profile.rgb;
  alpha*=profile.a;
  rgb=vColor.rgb*cap*(.72+asg.g*.65);
  if(uFamily==4.)rgb=rgb*(.75+base.r)+base.rgb*.72;
 }else if(uFamily==3.){
  vec2 st=sheet(vUv,uLaserTexel);
  vec4 tex=texture2D(uLaser,st);
  float mask=uHasMask>.5?texture2D(uMask,st).r:1.;
  vec4 edge=uEdge,scan=uScan,low=uLaserBase,high=uLaserHighlight;
  #ifdef LASER_PAIR
  if(vLaserSlot>.5){
   tex=texture2D(uAltLaser,st);mask=uAltHasMask>.5?texture2D(uAltMask,st).r:1.;
   edge=uAltEdge;scan=uAltScan;low=uAltBase;high=uAltHighlight;
  }
  #endif
  float pattern=max(tex.r,max(tex.g,tex.b));
  float rim=pow(clamp(1.-abs(dot(n,view)),0.,1.),max(.14,edge.x))*edge.y;
  float band=(.5+.5*sin(vWorld.y*scan.x+uTime*scan.y))*scan.z;
  float intensity=clamp(pattern*(.82+.55*band)+rim*.4,0.,1.);
  vec4 c=mix(low,high,intensity);
  rgb=vColor.rgb*c.rgb*(.65+.5*intensity+edge.z*.58);
  alpha*=c.a*mask*max(pattern,.33*rim)*tex.a;
  if(alpha<.002)discard;
 }
 #endif
 gl_FragColor=vec4(rgb,alpha);
 #include <colorspace_fragment>
}`;

export function meshEffectMaterial(T,uniforms,lightCone=false){
 const material=new T.ShaderMaterial({clipping:true,uniforms,vertexShader:VERTEX,fragmentShader:FRAGMENT,transparent:true,forceSinglePass:true,depthTest:true,depthWrite:false,side:T.DoubleSide,toneMapped:false});material.userData.scraplabParticles=true;
 if(lightCone){
  material.defines.LIGHT_CONE=1;
  material.blending=T.AdditiveBlending;
  material.side=T.FrontSide;
 }
 return material;
}

export function meshFamily(name){
 if(name==='LightCone')return 5;
 if(/Laser/i.test(name))return 3;
 if(/Lavapuddle|LcapAsg/i.test(name))return 4;
 if(/MatCap|^Fbrdf/i.test(name))return 2;
 if(/PoseAnimDif|UvMaterial|Leaves|^DifAsgNor$/.test(name))return 1;
 return 0;
}

// Some FBXs swap laser materials every few triangles. Sorting all red
// faces before blue changes the translucent overlaps. Encode a per-triangle
// material selector on the private draw, without reordering either slot.
export function orderedLaserDraw(component,parts){
 if(parts.length<3||parts.length>256||component.poses?.some(Boolean)||component.asset?.poseModel||
    component.slots?.length!==2||component.slots.some(s=>!s.textures?.laser||!/^([0-9]+Pose)?Laser(_Pose[0-9]+)?$/i.test(s.material)||
      s.custom?.glass||s.custom?.wave||s.custom?.flowMap))return parts;
 const first=parts[0],g=first.geometry,n=g?.attributes.position?.count;
 if(!n||n>750000||g.index||Object.keys(g.morphAttributes||{}).length)return parts;
 const main=slotFor(component,first.resolvedVisual||{});
 if(!main)return parts;
 let alternate=null,end=0;
 for(const part of parts){
  const v=part.resolvedVisual,s=v&&slotFor(component,v);
  if(part.geometry!==g||!part.view?.boundingSphere?.center||!s||v.hidden||v.vertexOcclusion||v.normal||v.detailNormal||
     part.drawStart!==end||!Number.isSafeInteger(part.drawCount)||part.drawCount<=0||part.drawCount%3)return parts;
  if(s!==main)alternate=s;
  end+=part.drawCount;
 }
 if(end!==n||!alternate)return parts;
 const slots=new Uint8Array(n);
 for(const part of parts)if(slotFor(component,part.resolvedVisual)===alternate)
  slots.fill(1,part.drawStart,part.drawStart+part.drawCount);
 const ranges=parts.map(p=>({start:p.drawStart,count:p.drawCount,center:p.view.boundingSphere.center.clone()}));
 // CPU and device copies for selector and index plus range scratch space.
 const bytes=n*(n<65535?6:10)+256*ranges.length;
 return [{...first,drawCount:n,laserPair:{alternate,slots,ranges,bytes}}];
}

// Preserve the painter's order of the small transparent ranges. r185 sorts
// by each range sphere's projected depth, then object ID (source order).
// Only a changed order requires any index upload, even during an orbit.
export function sortLaserRanges(T,geometry,{ranges,slots}){
 const index=new T.BufferAttribute(slots.length<65535?new Uint16Array(slots.length):new Uint32Array(slots.length),1);
 index.setUsage(T.DynamicDrawUsage);geometry.setIndex(index);
 const projection=new T.Matrix4(),previous=new T.Matrix4(),lastWorld=new T.Matrix4(),at=new T.Vector3();
 let initial=true;
 return function(_renderer,_scene,camera){
  projection.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse);
  if(!initial&&projection.equals(previous)&&this.matrixWorld.equals(lastWorld))return;
  previous.copy(projection);lastWorld.copy(this.matrixWorld);initial=false;
  for(const r of ranges)r.depth=at.copy(r.center).applyMatrix4(this.matrixWorld).applyMatrix4(projection).z;
  ranges.sort((a,b)=>b.depth-a.depth||a.start-b.start);
  let next=0,changed=false;
  for(const r of ranges){
   if(r.offset!==next){
    for(let i=0;i<r.count;i++)index.array[next+i]=r.start+i;
    r.offset=next;changed=true;
   }
   next+=r.count;
  }
  if(changed)index.needsUpdate=true;
 };
}

export function buildMeshDraw(T,host,selected,c,part,textures,poses=[],slot=null,visual={}){
 if(!Array.isArray(poses))poses=[poses];
 for(const pose of poses){
  if(!pose)continue;
  const a=part.view,b=pose.view;
  if(a.attributes.position.count!==b.attributes.position.count)throw Error('Native effect pose vertex count mismatch');
  if(a.index?.count!==b.index?.count||a.index&&a.index.array.some((v,i)=>v!==b.index.array[i])||
    a.attributes.uv?.array.some((v,i)=>Math.abs(v-(b.attributes.uv?.array[i]??Infinity))>1e-5))
   throw Error('Native effect pose topology differs');
 }
 const draw=host.compile(selected,[],[]),oldGeometry=draw.mesh.geometry,oldMaterial=draw.mesh.material;
 const geometry=new T.InstancedBufferGeometry().copy(part.view);
 geometry.setAttribute('slot',oldGeometry.getAttribute('slot'));geometry.instanceCount=draw.count;
 for(let i=0;i<3;i++){
  // Unused slots alias our own attributes. Never dispose a cached FBX's buffers.
  const a=poses[i]?.view.attributes;
  geometry.setAttribute('pose'+i,a?.position.clone()||geometry.attributes.position);
  geometry.setAttribute('normal'+i,a?.normal?.clone()||geometry.attributes.normal);
 }
 // Keep UV/pose and XYZ rotation beside one another in a single row per
 // emitter. The common distance-fade rows have a different stride.
 const defs=[...new Set(selected.map(item=>item.e))],stride=CURVE_SAMPLES*8;
 const data=new Float32Array(stride*defs.length);
 let program;
 defs.forEach((e,i)=>{
  const motion=meshMotion(e);program??=motion;
  data.set(motion.frames,i*stride);data.set(motion.turns,i*stride+stride/2);
 });
 const {posePeriods,turnPeriods}=program;
 const curves=new T.DataTexture(data,CURVE_SAMPLES*2,defs.length,T.RGBAFormat,T.FloatType);
 curves.minFilter=curves.magFilter=T.LinearFilter;curves.needsUpdate=true;
 const neutral=draw.neutral,custom=slot?.custom||c.custom||{},glass=custom.glass;
 const type=slot?.material||c.asset.submeshes[part.index]?.material||c.asset.submeshes[0]?.material||'';
 const family=meshFamily(type),laser=custom.laser||{},edge=laser.fresnel||{},scan=laser.scanLines||{};
 const opacity=(side,fallback)=>glass?Math.min(1,Math.max(0,1-Number(glass['transparency'+side]??1-fallback))):family?1:fallback;
 const texel=t=>new T.Vector2(1/(t?.image?.width||1),1/(t?.image?.height||1));
 const values={
  uMeshCurves:curves,uMeshCurveRows:defs.length,uPosePeriods:new T.Vector3(...posePeriods),uTurnPeriods:new T.Vector3(...turnPeriods),
  uAngularDrag:Number(c.emitter.angularDrag||0),
  uFacing:+(c.emitter.mesh_type==='camera_faceing'),uFamily:family,
  uAsg:textures.asg||neutral,uNormal:textures.normal||neutral,uBase:textures.diffuse||neutral,
  uFlow:textures.flow||neutral,uLightCap:textures.cap||neutral,uLaser:textures.laser||neutral,uMask:textures.mask||neutral,
  uAsgTexel:texel(textures.asg),uNormalTexel:texel(textures.normal),uLaserTexel:texel(textures.laser),
  uHasAsg:+!!textures.asg,uHasNormal:+!!textures.normal,uHasBase:+!!textures.diffuse,uHasMask:+!!textures.mask,
  uPackedUv:+!!custom.uv0,uAnimated:+/UvAnim|WaterAnim/i.test(type),
  uSurfaceOpacity:new T.Vector2(opacity('Front',.72),opacity('Back',.6)),
  uWaveStrength:Number(custom.wave?.strength||0),uWaveSpeed:Number(custom.wave?.speed||1),
  uScroll:new T.Vector2(...vector(custom.scrollUv?.speed,[0,0])),uFlowSpeed:textures.flow?Number(custom.flowMap?.flowSpeed||1):0,
  uLaserBase:new T.Vector4(...vector(laser.baseColor,[0,0,0,0])),
  uLaserHighlight:new T.Vector4(...vector(laser.highlightColor,[1,1,1,1])),
  uEdge:new T.Vector4(edge.fresnelExponent??1,edge.fresnelIntensity??0,laser.glowStrength??0,+/UvMaterial|PoseAnimDif/.test(type)),
  uScan:new T.Vector4(scan.scanLineFrequency1||0,scan.scanLineSpeed1||0,scan.scanLineIntensity1||0,0)
 };
 const channels=['diffuse','asg','normal','detailNormal'].map(key=>Number(visual[key+'UvChannel']===1));
 values.uChannel=new T.Vector4(...channels);
 values.uRepeat=new T.Vector4(...channels.map((_,i)=>Math.min(1024,Math.abs(visual.textureTiling?.[i]||1))));
 values.uDetailNormal=textures.detailNormal||neutral;
 values.uHasDetail=Number(!!textures.detailNormal);
 const uniforms={...draw.uniforms};
 for(const [name,value] of Object.entries(values))uniforms[name]={value};
 const material=meshEffectMaterial(T,uniforms,family===5);
 if(part.laserPair){
  const {alternate,slots}=part.laserPair;
  const other=alternate.custom?.laser||{},rim=other.fresnel||{},lines=other.scanLines||{};
  geometry.setAttribute('laserSlot',new T.BufferAttribute(slots,1));
  geometry.setDrawRange(0,slots.length);
  draw.mesh.onBeforeRender=sortLaserRanges(T,geometry,part.laserPair);
  geometry.computeBoundingBox();geometry.computeBoundingSphere();
  material.defines.LASER_PAIR=1;
  uniforms.uAltLaser={value:textures.altLaser};
  uniforms.uAltMask={value:textures.altMask||neutral};
  uniforms.uAltHasMask={value:+!!textures.altMask};
  uniforms.uAltBase={value:new T.Vector4(...vector(other.baseColor,[0,0,0,0]))};
  uniforms.uAltHighlight={value:new T.Vector4(...vector(other.highlightColor,[1,1,1,1]))};
  uniforms.uAltEdge={value:new T.Vector4(rim.fresnelExponent??1,rim.fresnelIntensity??0,other.glowStrength??0,0)};
  uniforms.uAltScan={value:new T.Vector4(lines.scanLineFrequency1||0,lines.scanLineSpeed1||0,lines.scanLineIntensity1||0,0)};
 }
 if(family===5)uniforms.uCone={value:coneProfile(T,custom.lightCone)};
 if(channels.includes(1)&&geometry.attributes.uv1){
  material.defines.EFFECT_UV1=1;
  geometry.setAttribute('effectUv1',geometry.attributes.uv1);
 }
 if(visual.vertexOcclusion&&geometry.attributes.color){
  material.defines.EFFECT_AO=1;
  geometry.setAttribute('effectAo',geometry.attributes.color);
 }
 if(family===1&&/UvMaterial|PoseAnimDif/.test(type)){
  // Mechanical parts must self-occlude even when sorted with other effects.
  material.depthWrite=true;material.side=T.FrontSide;
 }
 if(/_add|TrailAdd/i.test(type))material.blending=T.AdditiveBlending;
 draw.mesh.geometry=geometry;draw.mesh.material=material;draw.mesh.renderOrder=20;draw.uniforms=uniforms;
 const dispose=draw.dispose;draw.dispose=()=>{geometry.dispose();material.dispose();curves.dispose();dispose()};
 oldGeometry.dispose();oldMaterial.dispose();return draw;
}
