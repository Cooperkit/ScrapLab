// Native effect-only surfaces. Never interpret a laser proxy as an opaque
// obstacle, receiver or selection target. All images come from scoped routes.
import {flowMaterial} from './asset-flow.js';
import {mapJson} from './view.js';
import {clamp,vector} from './particle-data.js';

export function slotFor(component,visual){
 const slots=component.slots||[];
 return slots.find(v=>v.name===visual.name)||slots[visual.index]||(slots.length===1?slots[0]:null);
}

// The installed single-channel fog stack uses uncompressed scanline chunks
// in a PIZ container. Accept only this verified layout. No generic decoder,
// file paths, image dimensions or variable allocations from the input.
export function volumeBytes(buffer){
 const b=new DataView(buffer);
 if(b.byteLength!==1050901||b.getUint32(0,true)!==20000630||b.getUint32(4,true)!==2)throw Error('Unexpected fog file');
 let off=8;
 function word(){
  let s='';
  while(off<278&&s.length<64){
   const ch=b.getUint8(off++);
   if(!ch)return s;
   s+=String.fromCharCode(ch);
  }
  throw Error('Invalid fog field');
 }
 const fields=new Map();
 for(let key;key=word();){
  const type=word(),length=b.getUint32(off,true);
  off+=4;
  if(fields.has(key)||length>277-off)throw Error('Invalid fog header');
  fields.set(key,{type,length,at:off});off+=length;
 }
 const valid=(k,t,n)=>{const f=fields.get(k);if(f?.type!==t||f.length!==n)throw Error('Unexpected fog channel');return f.at};
 const c=valid('channels','chlist',19),d=valid('dataWindow','box2i',16);
 if(off!==277||b.getUint16(c,true)!==89||b.getUint32(c+2,true)!==2||b.getUint32(c+10,true)!==1||
    b.getUint32(c+14,true)!==1||b.getUint8(c+18)||b.getUint8(valid('compression','compression',1))!==4||
    b.getUint8(valid('lineOrder','lineOrder',1))||b.getUint32(d,true)||b.getUint32(d+4,true)||
    b.getUint32(d+8,true)!==63||b.getUint32(d+12,true)!==4095)throw Error('Unsupported fog layout');
 const bytes=new Uint8Array(64*64*64);
 for(let row=0;row<128;row++){
  const page=1301+row*8200;
  if(b.getUint32(off+row*8,true)!==page||b.getUint32(off+row*8+4,true)||
     b.getInt32(page,true)!==row*32||b.getUint32(page+4,true)!==8192)throw Error('Invalid fog page');
  for(let i=0;i<2048;i++){
   const v=b.getFloat32(page+8+i*4,true);
   if(!(v>=0&&v<=1))throw Error('Invalid fog value');
   bytes[row*2048+i]=Math.round(v*255);
  }
 }
 return bytes;
}

async function noise(T,assets,route,owner){
 const key=route+'|laser-volume';
 return assets.acquireResource(assets.textureResources,key,owner.textureKeys,async()=>{
  const array=volumeBytes(await mapJson(route,{binary:true}));
  const t=new T.Data3DTexture(array,64,64,64);
  t.format=T.RedFormat;t.wrapS=t.wrapT=t.wrapR=T.RepeatWrapping;
  t.magFilter=t.minFilter=T.LinearFilter;t.unpackAlignment=1;t.generateMipmaps=false;t.needsUpdate=true;
  return t;
 },t=>t.image.data.byteLength,'texture');
}

const vertex=`
#include <clipping_planes_pars_vertex>
varying vec2 vUv;
varying vec3 vN,vWorld;
void main(){
 vUv=uv;vec4 p=vec4(position,1.);
 vec3 n=normal;
 #ifdef USE_INSTANCING
  p=instanceMatrix*p;
  mat3 m=mat3(instanceMatrix);
  n=m*(n/max(vec3(.0000001),vec3(dot(m[0],m[0]),dot(m[1],m[1]),dot(m[2],m[2]))));
 #endif
 vN=normalize(mat3(modelMatrix)*n);
 vec4 wp=modelMatrix*p;
 vWorld=wp.xyz;
 vec4 mvPosition=viewMatrix*wp;
 gl_Position=projectionMatrix*mvPosition;
 #include <clipping_planes_vertex>
}`;

// Both rotating mesh emitters and solid lamp assemblies use this pass.
// Headlamp and atlas TGAs store extinction in alpha with RGB entirely black.
// The hologram-domain TGA is an emissive RGB profile with no alpha channel.
export const CONE_LIGHT=`
uniform vec4 uCone;
vec4 coneLight(vec4 profile,vec3 tint,vec3 world,vec3 n){
 vec3 ray=cameraPosition-world;
 float d=length(ray);
 float grazing=clamp(abs(dot(n,ray/max(.0001,d))),0.,1.);
 float fade=smoothstep(uCone.x,uCone.y,d)*(1.-smoothstep(uCone.z*.8,uCone.z,d));
 vec3 light=profile.rgb+tint*max(0.,1.-profile.a);
 return vec4(light*uCone.w,fade*sqrt(grazing));
}`;
export function coneProfile(T,settings={}){
 const start=clamp(Number(settings.nearFadeEnd??1),0,1024);
 const near=clamp(Number(settings.nearDistance??6),start+.001,2048);
 const far=clamp(Number(settings.farDistance??100),near+.001,8192);
 return new T.Vector4(start,near,far,clamp(Number(settings.emission??.2),0,16));
}

const hologram=`
#include <clipping_planes_pars_fragment>
precision highp sampler3D;
varying vec2 vUv;
varying vec3 vN,vWorld;
uniform sampler2D laserMap,maskMap,dudv;
uniform sampler3D grunge;
uniform vec4 baseColor,highlight,scan1,scan2,uvStep,fogGrid,edge;
uniform vec2 scroll,planarScale;
uniform float clockTime,glow,opacity,useMask,useNoise,warp;
#ifdef LIGHT_CONE
 ${CONE_LIGHT}
 uniform vec3 uBeamTint;
#endif
float lineMask(vec4 scan,float y){
 return scan.z*(.5+.5*sin((y*scan.x+clockTime*scan.y)*6.283185));
}
void main(){
 #include <clipping_planes_fragment>
 vec3 n=normalize(vN),a=abs(n);
 vec3 ray=normalize(cameraPosition-vWorld);
 vec2 uv=vUv+clockTime*scroll;
 if(planarScale.x>0.){
  vec2 p=a.x>a.z&&a.x>a.y?vWorld.zy:a.y>a.z?vWorld.xz:vWorld.xy;
  uv=p*planarScale;
 }
 uv+=floor(clockTime/max(uvStep.zw,vec2(.01)))*uvStep.xy;
 if(warp>0.)uv+=warp*(texture2D(dudv,uv+vec2(.0,clockTime*.013)).rg-.5);
 vec4 tex=texture2D(laserMap,uv);
 #ifdef LIGHT_CONE
 vec4 beam=coneLight(tex,uBeamTint,vWorld,n);
 vec3 rgb=beam.rgb;float alpha=beam.a;
 #else
 float mask=useMask>.5?texture2D(maskMap,uv).r:1.;
 float rim=pow(clamp(1.-abs(dot(n,ray)),0.,1.),max(.14,edge.x))*edge.y;
 float pattern=max(tex.r,max(tex.g,tex.b));
 float modulation=1.;
 if(useNoise>.5){
  vec3 p=vWorld/max(1.,fogGrid.x)+clockTime*vec3(0.,fogGrid.y,fogGrid.z);
  modulation=mix(1.,max(fogGrid.w,texture(grunge,p).r),edge.w);
 }
 float bands=lineMask(scan1,vWorld.y)+lineMask(scan2,vWorld.y);
 float intensity=clamp(pattern*(.82+bands*.55)+rim*.4,0.,1.);
 vec4 c=mix(baseColor,highlight,intensity);
 vec3 rgb=c.rgb*(.65+.5*intensity+glow*.58);
 float alpha=c.a*max(pattern,.33*rim)*mask*modulation*tex.a;
 #endif
 if(alpha<.002)discard;
 gl_FragColor=vec4(rgb,clamp(alpha*opacity,0.,1.));
 #include <colorspace_fragment>
}`;

const cap=`
#include <clipping_planes_pars_fragment>
varying vec2 vUv;
varying vec3 vN,vWorld;
uniform sampler2D capMap,baseMap,surfaceMap,profileMap,scrollMap;
uniform float hasDiffuse,hasProfile,masked,clockTime,scrolling,opacity,hasSurface;
void main(){
 #include <clipping_planes_fragment>
 vec3 n=normalize(vN)*(gl_FrontFacing?1.:-1.);
 vec3 d1=dFdx(vWorld),d2=dFdy(vWorld);
 vec2 t1=dFdx(vUv),t2=dFdy(vUv);
 vec3 u=d1*t2.y-d2*t1.y,v=-d1*t2.x+d2*t1.x;
 float l=max(dot(u,u),dot(v,v));
 if(hasProfile>.5&&l>1.e-11){
  vec3 xy=texture2D(profileMap,vUv).xyz*2.-1.;
  n=normalize(mat3(u*inversesqrt(l),v*inversesqrt(l),n)*xy);
 }
 vec3 vn=normalize(mat3(viewMatrix)*n);
 vec3 cv=texture2D(capMap,clamp(vn.xy*.49+.5,0.,1.)).rgb;
 vec3 base=hasDiffuse>.5?texture2D(baseMap,vUv).rgb:vec3(1.);
 vec4 surface=hasSurface>.5?texture2D(surfaceMap,vUv):vec4(1.);
 vec3 rgb=masked>.5?mix(base,cv,surface.a):cv*(.75+base);
 if(scrolling>.5)rgb*=.8+.4*texture2D(scrollMap,vUv+vec2(clockTime*.12,0.)).r;
 gl_FragColor=vec4(rgb,opacity);
 #include <colorspace_fragment>
}`;

function uniformSet(values){
 return Object.fromEntries(Object.entries(values).map(([k,value])=>[k,{value}]));
}
// Only use a specialized shader for a declared effect surface. Ordinary
// mechanisms stay on the shared physical model/texture path.
export async function effectSurface(T,assets,b,visual){
 const slot=slotFor(b.c,visual);
 if(!slot)return null;
 const tex=slot.textures||{},s=slot.custom||{},l=s.laser||{},name=slot.material||'';
 // A non-adaptive lava floor has large authored UV islands. Substituting
 // the tiled terrain scale makes the cavern plane repeat 30 times too often.
 if(name==='AsgTranslucent_scroll'&&tex.flowMap&&visual.asg&&visual.diffuse){
  const flow={Kind:'UV_FLOW',Map:tex.flowMap,Mask:tex.translucent,
   Speed:s.flowMap?.flowSpeed,Scroll:vector(s.scrollUv?.speed,[0,0])};
  const material=await flowMaterial(T,assets,{...visual,flow},b.owner);
  if(material){
   material.name='Installed '+name;
   (b.ownedMaterials??=[]).push(material);
   return material;
  }
 }
 const env=tex.lightCap||tex.matCap||tex.mapCap||tex.mapCapMasked;
 const beam=name==='LightCone'&&(tex.cone||visual.diffuse),laser=!!tex.laser||!!beam;
 if(!env&&!laser)return null;
 const read=(r,color=false)=>r?assets.acquireTexture(r,color,'repeat',b.owner):null;
 // Wait for all resource owners before releasing a failed replacement.
 const requests=laser?{
  laserMap:read(beam||tex.laser||visual.diffuse),maskMap:read(tex.laserMask),dudv:read(tex.laserRefraction),
  grunge:tex.laserFog?noise(T,assets,tex.laserFog,b.owner).catch(()=>null):null
 }:{
  capMap:read(env,true),surfaceMap:read(visual.asg),baseMap:read(visual.diffuse,true),
  profileMap:read(visual.normal),scrollMap:read(tex.scrollMap)
 };
 const results=await Promise.allSettled(Object.values(requests));
 const maps={};
 for(const [i,key] of Object.keys(requests).entries()){
  if(results[i].status==='rejected')throw results[i].reason;
  maps[key]=results[i].value;
 }
 const transparent=laser||visual.renderMode==='GLASS_BLEND',v4=(a,d)=>new T.Vector4(...vector(a,d));
 const v2=a=>new T.Vector2(...vector(a,[0,0]));
 const scan=l.scanLines||{},edge=l.fresnel||{},fog=l.fog||{};
 const phase=i=>new T.Vector4(scan['scanLineFrequency'+i]||0,scan['scanLineSpeed'+i]||0,scan['scanLineIntensity'+i]||0,0);
 const values=laser?{
  ...maps,baseColor:v4(l.baseColor,[0,0,0,0]),highlight:v4(l.highlightColor,[1,1,1,1]),scan1:phase(1),scan2:phase(2),
  edge:new T.Vector4(edge.fresnelExponent??1,edge.fresnelIntensity??0,0,fog.fogOpacity??0),
  fogGrid:new T.Vector4(fog.fogScale??1,fog.fogScrollSpeed??0,fog.fogLoopSpeed??0,fog.fogMin??0),
  useMask:+!!maps.maskMap,useNoise:+!!maps.grunge,warp:maps.dudv?clamp(l.refraction?.refraction??0,0,1)*.04:0,
  planarScale:v2(s.planarWorldSpace?.scale),scroll:v2(s.scrollUv?.speed),
  uvStep:new T.Vector4(...vector(s.stepUv?.step,[0,0]),...vector(s.stepUv?.duration,[1,1])),
  glow:l.glowStrength??0,opacity:1
 }:{...maps,hasDiffuse:+!!maps.baseMap,hasProfile:+!!maps.profileMap,hasSurface:+!!maps.surfaceMap,
  masked:+/masked/i.test(name),scrolling:+!!maps.scrollMap,opacity:transparent?.32:1};
 if(beam){
  const color=vector(b.c.color,[1,1,1,1]);
  values.uBeamTint=new T.Color(...color.slice(0,3)).convertSRGBToLinear();
  values.uCone=coneProfile(T,s.lightCone);
  values.opacity=clamp(color[3],0,1);
 }
 const material=new T.ShaderMaterial({transparent,depthWrite:!transparent,depthTest:true,toneMapped:false,
  side:laser?T.DoubleSide:T.FrontSide,forceSinglePass:true,clipping:true,
  vertexShader:vertex,fragmentShader:laser?hologram:cap,
  uniforms:uniformSet({...values,clockTime:0})});
 if(beam){material.defines.LIGHT_CONE=1;material.blending=T.AdditiveBlending;material.side=T.FrontSide}
 material.name='Installed '+name;
 material.userData.effectClock=laser||!!maps.scrollMap;
 (b.ownedMaterials??=[]).push(material);
 return material;
}

// Authored effect tracks store degrees and metre offsets, independently of
// the effect node's anchor and local model scale. Compose one shared pose
// per track, independent of how many cell placements use it.
const radians=Math.PI/180;
const rotation=(T,v)=>new T.Quaternion().setFromEuler(new T.Euler(...vector(v).map(n=>n*radians)));
export function makeTrack(T,source){
 if(!Array.isArray(source?.track)||source.track.length<2||source.track.length>128)return null;
 const rows=source.track.map(n=>({q:rotation(T,n.rotation),p:new T.Vector3(...vector(n.position)),duration:Number(n.duration)}));
 if(rows.some(r=>!(r.duration>0)||r.duration>86400))return null;
 const span=rows.slice(1).reduce((sum,r)=>sum+r.duration,0);
 const pose={p:new T.Vector3(),q:new T.Quaternion()};
 return time=>{
  let t=source.loop?Math.max(0,time)%span:clamp(time,0,span);
  let i=1;
  while(i<rows.length-1&&t>rows[i].duration)t-=rows[i++].duration;
  const a=rows[i-1],b=rows[i],f=t/b.duration;
  pose.p.lerpVectors(a.p,b.p,f);pose.q.slerpQuaternions(a.q,b.q,f);
  return pose;
 };
}
