// Installed, sculpted surfaces have their own UVs and can occupy only one
// material slot on a much larger building. They never own a water depth pass.
const vertex=`
#include <clipping_planes_pars_vertex>
varying vec2 vUv,vPlane;
varying vec3 vNormal;
void main(){
 vec4 p=vec4(position,1.);
 vec3 n=normal;
 #ifdef USE_INSTANCING
  p=instanceMatrix*p;
  mat3 m=mat3(instanceMatrix);
  n=m*(n/max(vec3(1e-8),vec3(dot(m[0],m[0]),dot(m[1],m[1]),dot(m[2],m[2]))));
 #endif
 vec4 mvPosition=modelViewMatrix*p;
 vNormal=normalMatrix*n;
 vUv=uv;vPlane=(modelMatrix*p).xz/16.;
 gl_Position=projectionMatrix*mvPosition;
 #include <clipping_planes_vertex>
}`;

const fragment=`
#include <clipping_planes_pars_fragment>
varying vec2 vUv,vPlane;
varying vec3 vNormal;
uniform float clockTime,uOpacity,kind,speed,glow,hasMask,hasNormal,hasMap,hasSurface;
uniform sampler2D diffuseMap,surface,profile,pattern,mask;
uniform vec2 scroll;
uniform vec4 baseColor,highlight,parallax;
uniform vec3 medium,tint;
void main(){
 #include <clipping_planes_fragment>
 vec2 source=kind==7.||kind==2.?vPlane:vUv;
 vec2 uv=source+clockTime*scroll;
 vec3 rgb;
 float a=1.;
 if(kind==1.){
  vec4 laser=texture2D(pattern,uv);
  float edge=(hasMask>.5?texture2D(mask,uv).r:1.);
  float bright=max(laser.r,max(laser.g,laser.b));
  vec4 lit=mix(baseColor,highlight,bright);
  rgb=lit.rgb*(1.+glow);
  a=lit.a*edge;
 }else if(kind==2.||kind==7.||kind==10.){
  // A dual-phase flow map scrolls continuously across the original seam.
  float t=fract(clockTime*speed);
  vec2 flow=(texture2D(pattern,source).rg-.5)*.22;
  vec3 x=texture2D(diffuseMap,uv-flow*t).rgb;
  vec3 y=texture2D(diffuseMap,uv-flow*fract(t+.5)).rgb;
  rgb=mix(x,y,abs(2.*t-1.))*(.9+.3*texture2D(surface,uv).b);
  if(hasMask>.5)rgb*=.88+.25*texture2D(mask,source).r;
 }else if(kind==3.){
  vec4 sampleColor=texture2D(diffuseMap,vec2(.5,.56));
  rgb=sampleColor.rgb;a=sampleColor.a*.78;
 }else{
  vec3 n=normalize(vNormal)*(gl_FrontFacing?1.:-1.);
  vec3 bump=hasNormal>.5?texture2D(profile,uv).rgb*2.-1.:vec3(0.,0.,1.);
  vec4 asg=hasSurface>.5?texture2D(surface,uv):vec4(1.);
  rgb=texture2D(diffuseMap,uv).rgb;
  if(kind==8.||kind==9.){
   vec3 perturbed=normalize(n+vec3(bump.xy,0.)*.24);
   float rim=pow(clamp(1.-abs(perturbed.z),0.,1.),3.);
   if(kind==9.){
    // Default glass can have a completely empty diffuse. Opacity comes
    // from the thin, tinted surface, irrespective of its paint mask.
    rgb=mix(tint,vec3(.82,.94,1.),.08+.6*rim);
    a=.25+.32*rim;
   }else{
    float angle=max(.32,abs(perturbed.z));
    vec2 offset=(perturbed.xy+bump.xy*.4)*medium.y*.032;
    vec2 plane=uv;
    if(parallax.x>0.){
     plane+=parallax.y*parallax.z*perturbed.xy/(parallax.x*angle);
     plane.y+=parallax.w*clockTime;
    }
    vec4 local=texture2D(diffuseMap,plane+offset);
    rgb=local.rgb*tint*(.68+.36*abs(perturbed.y))+.16*rim*(.3+asg.g);
    float falloff=1.-exp(-max(0.,medium.z)*.11/angle);
    // ASG stores the material's response, not the alpha of its mass.
    a=clamp(medium.x*(.14+.5*falloff)+rim*.12,.04,.88)*local.a;
    if(!gl_FrontFacing)a*=.65;
   }
  }else if(kind==4.){
   vec3 cap=texture2D(pattern,clamp(n.xy*.38+bump.xy*.2+.5,.01,.99)).rgb;
   rgb=mix(rgb,cap,.55+.28*asg.b)*(.85+.35*asg.r);
   a=asg.r;
  }else if(kind==5.){
   rgb*=.86+.27*bump.z;
   a=asg.r*.89;
  }else rgb*=.74+.42*asg.b+.2*bump.y;
 }
 if(a*uOpacity<=.002)discard;
 gl_FragColor=vec4(rgb,a*uOpacity);
 #include <colorspace_fragment>
}`;

export async function flowMaterial(T,system,visual,owner,tint=null){
 const source=visual.flow;
 const kind={RIM:1,FLOOR:2,RESERVOIR:3,STREAM:4,CHEMICAL:5,TILED:6,POOL:7,TRANSLUCENT:8,TINTED:9,UV_FLOW:10}[source.Kind];
 if(!kind||!(kind===1?source.Map:visual.diffuse))return null;
 const load=(route,srgb=false)=>route?system.acquireTexture(route,srgb,'repeat',owner):null;
 const pending=[load(visual.diffuse,true),load(visual.asg),load(visual.normal),load(source.Map,kind===4),load(source.Mask)];
 const loaded=await Promise.allSettled(pending);
 for(const item of loaded)if(item.status==='rejected')throw item.reason;
 const [diffuseMap,surface,profile,pattern,mask]=loaded.map(item=>item.value);
 const transparent=kind!==2&&kind!==6&&kind!==7&&kind!==10;
 const values={kind,diffuseMap,surface,profile,pattern,mask,hasMask:+!!mask,hasNormal:+!!profile,
  medium:new T.Vector3(...(source.Translucent||[1,0,1])),
  parallax:new T.Vector4(...(source.Parallax||[0,0,0,0])),tint:tint?.clone()||new T.Color(0xffffff),
  hasMap:+!!pattern,hasSurface:+!!surface,uOpacity:1,glow:source.Glow||0,speed:source.Speed||0,
  baseColor:new T.Vector4(...(source.Base?.length===4?source.Base:[1,.4,.03,.35])),
  highlight:new T.Vector4(...(source.Highlight?.length===4?source.Highlight:[1,.65,.15,.4])),
  scroll:new T.Vector2(...(source.Scroll||[0,0]))};
 const uniforms=Object.fromEntries(Object.entries(values).map(([key,value])=>[key,{value}]));
 uniforms.clockTime=system.flowClock??={value:0};
 const m=new T.ShaderMaterial({uniforms,vertexShader:vertex,fragmentShader:fragment,transparent,
  clipping:true,depthTest:true,depthWrite:!transparent,side:T.DoubleSide,forceSinglePass:true,toneMapped:false});
 m.userData.scraplabFlow=source.Kind;
 // Both native surface passes are TRANSLUCENT. Their map depth fill
 // prevents coplanar flicker but does not turn them into decal receivers.
 if(kind===2||kind===7||kind===10)m.userData.scraplabLiquidSurface=true;
 m.userData.scraplabRenderMode=transparent?'TRANSPARENT_BLEND':'OPAQUE';
 return m;
}
