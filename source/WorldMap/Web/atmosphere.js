// Fractional save day, independent of wall time. The lighting timeline is
// indexed by the game's *light* curve, not directly by hours on the clock.
const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(b,x));
const mix=(a,b,p)=>a+(b-a)*p;
const smooth=(a,b,t)=>{const p=clamp((t-a)/(b-a));return p*p*(3-2*p)};
export function timeLabel(day){
 if(!Number.isFinite(day))return '—';
 const m=Math.floor(((day%1+1)%1)*1440+1e-8)%1440;
 return String(Math.floor(m/60)).padStart(2,'0')+':'+String(m%60).padStart(2,'0');
}
export function outdoorLighting(time){
 // SurvivalGame.client_onUpdate and DAYCYCLE_LIGHTING_TIMES / VALUES.
 const h=clamp(time)*24;
 return clamp((h-2)/8,0,.5)+clamp((h-18)/8,0,.5);
}
export function sampleTimeline(timeline,time){
 if(!timeline?.length||!Number.isFinite(time))return null;
 const light=outdoorLighting(time);
 let i=1;
 while(i<timeline.length&&timeline[i].At<light)i++;
 const a=timeline[i-1],b=timeline[i]||a;
 if(a.At===b.At)return {...a,Grades:[a.Grade||0,a.Grade||0,0]};
 const p=clamp((light-a.At)/(b.At-a.At)),out={};
 for(const [k,v] of Object.entries(a))
  out[k]=Array.isArray(v)?v.map((c,j)=>mix(c,b[k][j],p)):mix(v,b[k],p);
 out.Grades=[a.Grade||0,b.Grade||0,p];
 return out;
}

// The offline observer follows the inspection target. The saved player may
// be in a different world. Use save-space metres here, never Three axes.
export function roomWeight(b,x,y,z){
 const c=b.Center,h=b.Half,v=b.Reach,m=b.Axes;
 x-=c.X;y-=c.Y;z-=c.Z;
 const dx=v.X-Math.abs(x),dy=v.Y-Math.abs(y),dz=v.Z-Math.abs(z);
 if(!(dx>=0&&dy>=0&&dz>=0))return 0;
 if(m&&(Math.abs(x*m[0]+y*m[1]+z*m[2])>h.X||
        Math.abs(x*m[3]+y*m[4]+z*m[5])>h.Y||
        Math.abs(x*m[6]+y*m[7]+z*m[8])>h.Z))return 0;
 if(!b.Border)return 1;
 return Math.min(1,dx/Math.min(b.Border,v.X),dy/Math.min(b.Border,v.Y),dz/Math.min(b.Border,v.Z));
}

const fogChannels=['Color','Near','FogStart','Far','Falloff','Bottom','Top','Haze','Strength'];
function blendRoom(profile,room,weight){
 if(!room||!weight)return profile;
 const cfg=room.Settings,v=cfg.Value,p={...profile};
 // Only enabled channels replace defaults. For example the reward room
 // changes the fog, while retaining the camera light of the enclosing zone.
 if(cfg.Fog)for(const k of fogChannels){
  const a=profile[k],b=v[k];
  p[k]=Array.isArray(a)?a.map((n,i)=>mix(n,b[i],weight)):mix(a,b,weight);
 }
 else if(cfg.Start)p.FogStart=mix(profile.FogStart,v.FogStart,weight);
 if(cfg.Volume)p.Volume=mix(profile.Volume,v.Volume,weight);
 if(cfg.Light){
  p.Light=mix(profile.Light,v.Light,weight);
  p.Range=mix(profile.Range,v.Range,weight);
 }
 return p;
}

// No game-side trigger history exists in an offline map. Prefer the room
// furthest into its border, breaking ties toward the more specific box.
// Keep the previous result across idle frames and inside the same plateau.
export class RoomLighting {
 constructor(base,rooms){this.base=base;this.rooms=rooms;this.profile=base}
 sample(point){
  const x=point.x,y=-point.z,z=point.y;
  if(this.x===x&&this.y===y&&this.z===z)return this.profile;
  this.x=x;this.y=y;this.z=z;
  let zone=null,room=null,outside=0,inside=0,size=Infinity;
  for(const box of this.rooms){
   const w=roomWeight(box,x,y,z);
   if(!(w>0))continue;
   if(box.Zone){
    if(w>outside){zone=box;outside=w}
   }else{
    const v=box.Half.X*box.Half.Y*box.Half.Z;
    if(w>inside||w===inside&&v<size){room=box;inside=w;size=v}
   }
  }
  if(zone===this.zone&&room===this.room&&outside===this.outside&&inside===this.inside)return this.profile;
  this.zone=zone;this.room=room;this.outside=outside;this.inside=inside;
  this.name=room?.Name||zone?.Name||(room||zone?'Local volume':'');
  return this.profile=blendRoom(blendRoom(this.base,zone,outside),room,inside);
 }
}

// The native sky and exposure are not serialized. Use the installed profile
// as a horizon + fog reference. These sun angles and cloud details are a
// cartographic approximation, with enough ambient light to inspect at night.
export function atmosphere(profile,time,weather=null,indoor=false){
 const h=time*24,dawn=smooth(2.4,6.2,h),dusk=1-smooth(17.7,21.6,h);
 const day=indoor?0:dawn*dusk;
 const warmth=indoor?0:Math.max(0,1-Math.min(Math.abs(h-4.5),Math.abs(h-19.6))/2.4);
 const shade=clamp(weather?.Light??1,.42,1.2);
 const cloud=clamp(weather?.Cloud??.14,0,.52),rain=clamp(weather?.Rain??0);
 const horizon=profile.Color.slice(0,3).map(c=>Math.pow(clamp(c),1.82)*clamp(profile.Strength,.5,1.4)*shade);
 const a=(h-4.5)*Math.PI/15.1,y=Math.sin(a),x=Math.cos(a),e=clamp(y*1.2,.16,.96);
 const norm=Math.hypot(x-.44*y,e,-.56*y);
 const direction=indoor?[-.39,.78,-.49]:[(x-.44*y)/norm,e/norm,-.56*y/norm];
 const sun=[mix(.4,1,day),mix(.59,.93,day)-.27*warmth,mix(1,.79,day)-.49*warmth];
 const tint=[mix(.32,.62,day),mix(.51,.86,day)-.16*warmth,mix(.98,1,day)-.29*warmth];
 const direct=indoor?.58:(.29+1.44*day+.42*warmth)*shade;
 const ambient=indoor?.97:(.62+day*.84+.15*warmth)*shade;
 if(indoor)for(let i=0;i<3;i++){
  sun[i]=[1,.83,.66][i];tint[i]=[.64,.79,.94][i]+.25*horizon[i];
 }
 const surface=tint.map((v,i)=>v*ambient*.26+sun[i]*direct*direction[1]*.445);
 // The custom terrain materials run outside the built-in light pass. Direction,
 // flat-cell tint for the basemap, irradiance for normals and flags share a buffer.
 const uniforms=new Float32Array([...direction,1,...surface,1,...tint.map(c=>c*ambient*.26),0,...sun.map(c=>c*direct*.445),0]);
 return {profile,indoor,time,day,sun,tint,ambient,direct,cloud,rain,shade,horizon,direction,warmth,surface,uniforms};
}

// One background triangle, drawn at far depth only in the optional outdoor
// presentation. No sky geometry in the asset list, shadow casters or pick rays.
const VERTEX=`
uniform mat4 inverseProjection;
varying vec3 vDirection;
void main(){
 vec3 dir=(inverseProjection*vec4(position.xy,0.,1.)).xyz;
 vDirection=dir*mat3(viewMatrix);
 gl_Position=vec4(position.xy,1.,1.);
}`;
const FRAGMENT=`
varying vec3 vDirection;
uniform vec3 sunDirection,skyTint,horizon;
uniform vec4 climate;
uniform float warm;
float random2(vec2 p){
 vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
 q+=dot(q,q.yzx+33.33);
 return fract((q.x+q.y)*q.z);
}
float noise2(vec2 p){
 vec2 b=floor(p),t=fract(p);t=t*t*(3.-2.*t);
 return mix(mix(random2(b),random2(b+vec2(1.,0.)),t.x),
            mix(random2(b+vec2(0.,1.)),random2(b+1.),t.x),t.y);
}
void main(){
 vec3 v=normalize(vDirection);
 float day=climate.x,cover=climate.y,rain=climate.z,light=climate.w;
 float elevation=clamp(v.y,0.,1.);
 vec3 zenith=mix(vec3(.002,.006,.022),vec3(.033,.265,.57),day)*light;
 vec3 haze=mix(horizon,vec3(.9,.347,.089),warm*.38);
 vec3 sky=mix(haze,zenith,smoothstep(-.06,.73,sqrt(elevation)));
 float cosAngle=max(0.,dot(v,sunDirection)),distanceSq=max(0.,2.-2.*cosAngle);
 vec3 disk=mix(vec3(.52,.75,1.),vec3(1.,.93,.68),day)-warm*vec3(0.,.28,.45);
 float blur=clamp(fwidth(distanceSq),.00001,.0006);
 sky+=disk*light*(.09+.91*day+.53*warm)*(.42*pow(cosAngle,12.)+1.31*pow(cosAngle,320.)+
 4.*(1.-smoothstep(.0009-blur,.0009+blur,distanceSq)));
 if(day<.99){
  vec2 stars=v.xz/(elevation+1.)*414.;
  float seed=random2(floor(stars)),r=length(fract(stars)-.5);
  sky+=vec3(.53,.64,.91)*smoothstep(.987,1.,seed)*(1.-smoothstep(.02,.31,r))*(1.-day)*smoothstep(.02,.29,elevation);
 }
 if(cover>.001){
  vec2 p=v.xz/(elevation+.12)*vec2(3.8,5.4);
  float n=.57*noise2(p)+.26*noise2(p*2.07+31.)+.12*noise2(p*4.2)+.05*noise2(p*8.1);
  float clouds=smoothstep(.73-cover*.99,.86-cover,n)*smoothstep(0.,.12,elevation)*smoothstep(0.,.08,cover);
  vec3 white=mix(haze,skyTint,.37+.52*smoothstep(.42,.88,n))*(.28+.83*day+.45*warm);
  sky=mix(sky,white*mix(1.,.57,rain),clouds*.89);
 }
 sky=mix(sky,mix(haze,vec3(.22,.25,.31),.42),.65*rain);
 gl_FragColor=vec4(mix(horizon,sky,smoothstep(-.015,.03,v.y)),1.);
 #include <colorspace_fragment>
}`;
export class OutdoorSky{
 constructor(T,scene){
  this.T=T;this.scene=scene;
 }
 update(state,camera){
  if(!state||state.indoor||!camera?.isPerspectiveCamera){
   if(this.mesh)this.mesh.visible=false;return;
  }
  if(!this.mesh){
   const T=this.T,g=new T.BufferGeometry();
   g.setAttribute('position',new T.Float32BufferAttribute([-1,-1,0,3,-1,0,-1,3,0],3));
   this.uniforms={sunDirection:{value:new T.Vector3()},skyTint:{value:new T.Vector3()},horizon:{value:new T.Vector3()},
    climate:{value:new T.Vector4()},warm:{value:0},inverseProjection:{value:camera.projectionMatrixInverse}};
   const m=new T.ShaderMaterial({vertexShader:VERTEX,fragmentShader:FRAGMENT,uniforms:this.uniforms,
    toneMapped:false,depthWrite:false,depthTest:true,depthFunc:T.LessEqualDepth,blending:T.NoBlending});
   this.mesh=new T.Mesh(g,m);this.mesh.frustumCulled=false;this.mesh.name='Saved sky preview';
   this.mesh.renderOrder=99998;this.mesh.raycast=()=>{};this.mesh.matrixAutoUpdate=false;
   this.scene.add(this.mesh);
  }
  this.mesh.visible=true;
  const u=this.uniforms;
  u.inverseProjection.value=camera.projectionMatrixInverse;
  u.horizon.value.fromArray(state.horizon);u.skyTint.value.fromArray(state.tint);
  u.sunDirection.value.fromArray(state.direction);
  u.warm.value=state.warmth;u.climate.value.set(state.day,state.cloud,state.rain,state.shade);
 }
 dispose(){
  this.mesh?.removeFromParent();this.mesh?.geometry.dispose();this.mesh?.material.dispose();
  this.mesh=null;
 }
}
