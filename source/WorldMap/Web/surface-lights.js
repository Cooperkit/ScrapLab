// Four records shared by the close atlas, its array submission, and the
// voxel material. Light objects and targets live in the same unscaled
// scene as the mesh receivers. Positions are already Y-up world metres.
export const makeSurfaceLights=()=>new Float32Array(48);
// Surface lamps and their fog volumes share a position and direction.
// Authored disabling, beam radius and intensity only affect the fog pass.
export function scatterProfile(s){
 if(s.disableVolumetric===true)return false;
 if(s.customVolumetric!==true)return null;
 const bounded=(key,fallback,min,max)=>Number.isFinite(s[key])?Math.max(min,Math.min(max,s[key])):fallback;
 const range=bounded('volMaxRange',0,0,128);
 return {
  power:bounded('volIntensity',null,0,10),cap:bounded('volMaxIntensity',10,0,10),
  angle:bounded('volConeAngle',null,.1,90),fade:bounded('volConeFade',null,0,1),
  start:bounded('volFadeInStart',0,0,128),ramp:bounded('volFadeInRange',0,0,128),
  inner:bounded('volMinRange',0,0,range),range
 };
}
export function copySurfaceLights(out,effects,perspective,volumes=null){
 if(!out)return;
 let i=0;
 if(perspective&&effects?.lightRoot?.visible)for(const lamp of effects.lights){
  if(lamp.visible===false||!(lamp.intensity>.001&&lamp.distance>0))continue;
  const v=volumes?lamp.scraplabVolume:null;
  if(v===false)continue;
  const p=lamp.position,c=lamp.color,radius=v?.range||lamp.distance;
  const brightness=(v&&v.power!=null?Math.min(v.cap,v.power)*(lamp.scraplabVolumeFade??1):lamp.intensity)/Math.PI;
  if(!(brightness>0))continue;
  let x=0,y=0,z=0,outer=-2,inner=0;
  if(lamp.isSpotLight){
   const end=lamp.target.position;
   x=p.x-end.x;y=p.y-end.y;z=p.z-end.z;
   const length=Math.hypot(x,y,z);if(!(length>0))continue;
   x/=length;y/=length;z/=length;
   const a=v?.angle!=null?v.angle*Math.PI/180:lamp.angle;
   outer=Math.cos(a);inner=Math.cos(a*(1-(v?.fade??lamp.penumbra)));
  }
  if(!Number.isFinite(p.x+p.y+p.z+c.r+c.g+c.b+brightness+lamp.distance+x+y+z+outer+inner))continue;
  if(volumes){
   const at=i/3;
   volumes[at]=v?.start??0;volumes[at+1]=v?.ramp??0;
   volumes[at+2]=v?.inner??0;volumes[at+3]=v?.range??0;
  }
  out[i++]=p.x;out[i++]=p.y;out[i++]=p.z;out[i++]=1/(radius*radius);
  out[i++]=c.r*brightness;out[i++]=c.g*brightness;out[i++]=c.b*brightness;out[i++]=outer;
  out[i++]=x;out[i++]=y;out[i++]=z;out[i++]=inner;
  if(i===out.length)break;
 }
 if(i<out.length&&out[i+3]!==0){
  out.fill(0,i);
  if(volumes)volumes.fill(0,i/3);
 }
}

// Match r185 zero-decay point/spot diffuse and range roll-off. Normals,
// fragment positions and spot vectors are all in the same world space.
export const SURFACE_LIGHTS=`
uniform vec4 slLamps[12];
vec3 surfaceLamps(vec3 p,vec3 n){
 vec3 lightSum=vec3(0.);
 if(isOrthographic||slLamps[0].w==0.)return lightSum;
 for(int i=0;i<12;i+=3){
  vec4 lamp=slLamps[i];
  if(lamp.w==0.)break;
  vec3 d=lamp.xyz-p;
  float d2=dot(d,d),r2=d2*lamp.w;
  if(r2>=1.)continue;
  d*=inversesqrt(max(d2,.000001));
  vec4 color=slLamps[i+1],axis=slLamps[i+2];
  float attenuation=1.-r2*r2;
  float ndl=max(0.,dot(n,d));
  if(color.w>=-1.){
   float angle=dot(d,axis.xyz);
   ndl*=axis.w<=color.w?step(color.w,angle):smoothstep(color.w,axis.w,angle);
  }
  lightSum+=color.rgb*(ndl*attenuation*attenuation);
 }
 return lightSum;
}
`;
