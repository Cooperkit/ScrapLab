import {ROOM_LIGHTS} from './room-lights.js';
import {SunDepth} from './sun-depth.js';
import {mapJson} from './view.js';
import {copySurfaceLights,makeSurfaceLights} from './surface-lights.js';

// Scene color already exists for particle emission. Reuse its resolved depth,
// antialiasing and overlays for the optional lighting view. No second camera.
const VERTEX=`varying vec2 vUv;
void main(){vUv=position.xy*.5+.5;gl_Position=vec4(position.xy,0.,1.);}`;
const FRAGMENT=`
precision highp sampler3D;
varying vec2 vUv;
uniform sampler2D uBase,uGlow,uDepth,uSunDepth,uWaterColor,uCaustics;
uniform sampler3D uDefault,uFrom,uTo;
uniform mat4 inverseProjection,eyeMatrix,fromSun;
uniform vec4 sunGrid;
uniform vec4 frame,climate,medium,mist,vertical,sun,water;
uniform bool pool;
uniform vec3 horizon,nearColor;
uniform vec2 texel,sectionZ;
uniform vec4 lamps[12],beam[4];
${ROOM_LIGHTS}

vec3 decode(vec3 c){
 return mix(pow((c+.055)/1.055,vec3(2.4)),c/12.92,lessThanEqual(c,vec3(.04045)));
}
vec3 encode(vec3 c){
 return mix(1.055*pow(c,vec3(.416666667))-.055,c*12.92,lessThanEqual(c,vec3(.0031308)));
}
float viewZ(float depth){
 return frame.x*frame.y/(frame.y-depth*(frame.y-frame.x));
}
vec3 grade(vec3 color){
 // Preserve diffuse midtones. Roll very bright light sources into the
 // display range smoothly, without clipping sunset highlights to flat white.
 color=max(vec3(0.),color*frame.w);
 vec3 roll=max(vec3(0.),color-.63);
 color=min(color,vec3(.63))+.37*roll/(.37+roll);
 if(climate.w<0.)return color;
 vec3 srgb=encode(color);
 vec3 uvw=clamp(srgb,0.,1.)*(15./16.)+.5/16.;
 vec3 base=texture(uDefault,uvw).rgb;
 vec3 result=mix(texture(uFrom,uvw).rgb,texture(uTo,uvw).rgb,climate.w);
 return decode(clamp(srgb+result-base,0.,1.));
}

// Integrate a limited interval inside each actual point/spot volume. Use
// the camera's first surface to stop shafts at walls, not at a global depth.
vec3 scattering(vec3 eye,vec3 ray,float z){
 // A cut removes air as well as surfaces. Integrate only the interval
 // inside the visible slab. A zero-width uniform denotes an uncut view.
 float entry=0.;
 if(sectionZ.y>sectionZ.x){
  if(abs(ray.y)<.0000001){
   if(eye.y<sectionZ.x||eye.y>sectionZ.y)return vec3(0.);
  }else{
   vec2 hit=(sectionZ-eye.y)/ray.y;
   entry=max(entry,min(hit.x,hit.y));
   z=min(z,max(hit.x,hit.y));
   if(z<=entry)return vec3(0.);
  }
 }
 vec3 sum=vec3(0.);
 for(int i=0;i<12;i+=3){
  vec4 lamp=lamps[i];
  if(lamp.w==0.)break;
  vec3 toLight=lamp.xyz-eye;
  float proj=dot(toLight,ray);
  float chord=1./lamp.w-dot(toLight,toLight)+proj*proj;
  if(chord<=0.)continue;
  float halfWidth=sqrt(chord),start=max(entry,proj-halfWidth),end=min(z,proj+halfWidth);
  if(end<=start)continue;
  vec4 color=lamps[i+1],axis=lamps[i+2],shape=beam[i/3];
  float stepLength=(end-start)*.16666667,scale=0.;
  for(int k=0;k<6;k++){
   vec3 d=toLight-ray*(start+stepLength*(float(k)+.5));
   float d2=dot(d,d);
   float fade=max(0.,1.-d2*lamp.w);
   if(shape.w>0.||shape.y>0.){
    float distanceToLamp=sqrt(d2);
    if(shape.w>shape.z)fade=1.-smoothstep(shape.z,shape.w,distanceToLamp);
    if(shape.y>0.)fade*=smoothstep(shape.x,shape.x+shape.y,distanceToLamp);
   }
   if(color.w>=-1.){
    float a=dot(axis.xyz,d)*inversesqrt(max(d2,.00001));
    fade*=axis.w<=color.w?step(color.w,a):smoothstep(color.w,axis.w,a);
   }
   scale+=fade*fade;
  }
  sum+=color.xyz*min(.25,stepLength*scale*.011);
 }
 return sum;
}

// Reconstruct the visible surface from this frame's resolved depth. Evaluate
// each depth comparison against the local receiver plane to avoid diagonal
// acne on slopes. The 3 x 3 tent can cross at most two adjacent texels.
float sunlight(vec3 world,float distanceToSurface){
 if(sunGrid.x<=0.)return 1.;
 vec3 q=(fromSun*vec4(world,1.)).xyz*.5+.5;
 vec3 dx=dFdx(q),dy=dFdy(q);
 vec3 n=cross(dx,dy);
 float radius=max(abs(q.x-.5),abs(q.y-.5));
 float fade=(1.-smoothstep(.32,.48,radius))*(1.-smoothstep(78.,138.,distanceToSurface));
 if(fade<=0.||q.z<=0.||q.z>=1.)return 1.;
 vec2 slope=abs(n.z)<1.e-12?vec2(0.):clamp(-n.xy/n.z,vec2(-2.),vec2(2.));
 vec2 samplePos=q.xy/sunGrid.y;
 vec2 delta=floor(samplePos)+.5-samplePos;
 float sum=0.,weight=0.;
 for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
  vec2 d=delta+vec2(x,y);
  vec2 t=max(vec2(0.),1.5-abs(d));
  float w=t.x*t.y;
  float z=texelFetch(uSunDepth,ivec2(floor(samplePos))+ivec2(x,y),0).r;
  float receiver=q.z+dot(slope,d)*sunGrid.y;
  sum+=w*smoothstep(.25,.72,(receiver-z)/(sunGrid.y*sunGrid.z));
  weight+=w;
 }
 return 1.-.39*sunGrid.x*fade*sum/max(weight,.001);
}

vec3 fogged(vec3 color,vec3 eye,vec3 dir,float dist){
 vec3 end=eye+dir*dist;
 float low=1.-smoothstep(vertical.x,vertical.y,eye.y);
 float mid=1.-smoothstep(vertical.x,vertical.y,(eye.y+end.y)*.5);
 float high=1.-smoothstep(vertical.x,vertical.y,end.y);
 float bank=(low+mid*4.+high)*vertical.z*.16666667;
 float ramp=max(0.,dist-mist.x)/max(1.,mist.y-mist.x);
 // Compress fog in a whole-floor view so the remote camera can still see
 // the room at the pivot. A close camera retains its local profile.
 float optical=pow(min(2.,ramp),clamp(mist.z,.78,2.6))*(1.+bank*.42+climate.x);
 float opacity=min(mist.w,1.-exp(-optical*1.36));
 float halo=pow(max(0.,dot(sun.xyz,dir)),9.)*sun.w;
 vec3 colorFog=mix(nearColor,horizon,clamp(.46+ramp,0.,1.))*(1.+halo*.32);
 color*=1.+medium.x*max(0.,1.-dist/medium.y)*.42;
 return mix(color,colorFog,opacity);
}

void main(){
 vec3 eye=eyeMatrix[3].xyz;
 vec3 eyeDir=(inverseProjection*vec4(vUv*2.-1.,0.,1.)).xyz;
 float len=length(eyeDir);
 vec3 ray=mat3(eyeMatrix)*eyeDir/len;
 float depth=texture2D(uDepth,vUv).r;
 float dist=viewZ(depth)*len/max(.00001,-eyeDir.z);
 vec2 point=vUv;
 float immersed=smoothstep(0.,.43,water.x);
 if(immersed>0.){
  vec2 shift=vec2(sin(vUv.y*28.+medium.w),cos(vUv.x*21.+vUv.y*11.-medium.w*.6));
  vec2 test=clamp(vUv+shift*texel*1.22*immersed,vec2(.001),vec2(.999));
  float other=viewZ(texture2D(uDepth,test).r);
  point=mix(vUv,test,1.-smoothstep(.12,.32,abs(other/viewZ(depth)-1.)));
 }
 vec4 base=texture2D(uBase,point);
 vec3 world=frame.z>.5?base.rgb:decode(base.rgb);
 if(sunGrid.x>0.)world*=sunlight(eye+ray*dist,dist);
 if(roomBox.w>0.){
  vec3 fill=localIrradiance(eye+ray*dist,dist);
  if(depth<1.)world+=min(world,vec3(.8))*fill;
 }
 if(climate.y>.0)world+=texture2D(uGlow,point).rgb*climate.y;
 if(depth<1.){
  world=fogged(world,eye,ray,dist);
 }
 if(lamps[0].w>0.&&(depth<1.||climate.z==0.))world+=scattering(eye,ray,dist)*(.44+.56*vertical.w);
 if(immersed>0.){
  float travel=min(dist,ray.y>.0001?water.x/ray.y:water.z);
  float turbidity=clamp((travel*2.+water.x)/water.z,0.,1.);
  vec4 submerged=texture2D(uWaterColor,vec2(pool?clamp((travel+water.x)*.25,0.,1.):turbidity,.5));
  vec3 tint=submerged.rgb;
  vec2 at=(eye.xz+ray.xz*min(travel,24.))*.048;
  float caustic=texture2D(uCaustics,fract(at+medium.w*vec2(.009,.013))).r;
  vec3 transmission=exp(-vec3(.060,.022,.013)*travel-.009*water.x);
  vec3 ocean=mix(vec3(.017,.123,.172),tint,.22)*(.29+.71*sun.w);
  vec3 beneath=world*transmission+ocean*(1.-transmission);
  if(pool)beneath=mix(world,tint*(.5+.5*sun.w),submerged.a);
  beneath+=vec3(.034,.073,.079)*water.w*caustic*sun.w*exp(-(water.x+travel)*medium.z/water.y);
  world=mix(world,beneath,immersed);
 }
 gl_FragColor=vec4(grade(world),base.a);
 #include <colorspace_fragment>
}`;

// BGRA and premultiplied browser image decoders are deliberately bypassed.
// Cube coordinates are already ordered for sampler3D in the installed cache.
export function colorVolumes(T,buffer){
 if(!(buffer instanceof ArrayBuffer)||buffer.byteLength!==5*32768)throw Error('Unsupported color table');
 const src=new Uint16Array(buffer),result=[];
 for(let i=0;i<5;i++){
  const data=new Uint16Array(16*16*16*4);
  for(let n=0;n<data.length;n++)data[n]=T.DataUtils.toHalfFloat(src[i*data.length+n]/65535);
  const tex=new T.Data3DTexture(data,16,16,16);
  tex.name='Installed color table '+i;
  tex.format=T.RGBAFormat;tex.type=T.HalfFloatType;tex.unpackAlignment=1;
  tex.minFilter=tex.magFilter=T.LinearFilter;tex.generateMipmaps=false;
  tex.needsUpdate=true;result.push(tex);
 }
 return result;
}
export class SceneFilm{
 constructor(T){
  this.T=T;this.cubes=[];this.exposure=0;
  this.shadows=new SunDepth(T);
  this.lamps=makeSurfaceLights();this.beams=new Float32Array(16);
  const u=this.uniforms={};
  u.pool={value:false};
  for(const name of ['uBase','uGlow','uDepth','uSunDepth','fromSun','uWaterColor','uCaustics','uDefault','uFrom','uTo',
   'inverseProjection','eyeMatrix'])u[name]={value:null};
  for(const name of ['frame','sunGrid','climate','medium','mist','vertical','sun','water'])u[name]={value:new T.Vector4()};
  for(const name of ['horizon','nearColor'])u[name]={value:new T.Vector3()};
  u.uRoom={value:null};u.roomBox={value:new T.Vector4(0,0,0,0)};u.roomSize={value:new T.Vector3()};
  u.texel={value:new T.Vector2()};u.sectionZ={value:new T.Vector2()};u.lamps={value:this.lamps};u.beam={value:this.beams};
  this.material=new T.ShaderMaterial({vertexShader:VERTEX,fragmentShader:FRAGMENT,uniforms:u,
   blending:T.NoBlending,depthTest:false,depthWrite:false,toneMapped:false});
 }
 async load(root){
  if(!root||this.controller||this.cubes.length||this.error)return;
  const c=this.controller=new AbortController();
  try{
   const data=await mapJson('api/world/'+root+'/1/color-cubes.bin',{signal:c.signal,binary:true});
   if(!c.signal.aborted)this.cubes=colorVolumes(this.T,data);
  }catch(e){if(!c.signal.aborted)this.error='Installed grading unavailable'}
  finally{this.controller=null}
 }
 configure(state,profile,camera,water,focus,reduced,localChange=false){
  if((state.indoor&&!localChange)||this.state?.time!==state.time||this.water!==water)this.pause();
  this.state=state;this.water=water;this.reduced=reduced;
  const u=this.uniforms,s=state.profile,fog=profile?.Submerged,indoor=state.indoor;
  u.horizon.value.fromArray(state.horizon);
  u.nearColor.value.set(Math.pow(s.Near[0],2),Math.pow(s.Near[1],2),Math.pow(s.Near[2],2))
   .lerp(u.horizon.value,.68);
  u.medium.value.set(s.Light,s.Range,fog?.Fade??2,0);
  u.sun.value.set(...state.direction,indoor?0:state.day);
  u.water.value.set(0,fog?.Depth??150,fog?.Distance??250,fog?.Shafts??1);
  u.vertical.value.set(s.Bottom,Math.max(s.Top,s.Bottom+.1),s.Haze,Math.min(s.Volume,1));
  u.mist.value.set(s.FogStart,s.Far,s.Falloff,Math.min(indoor?.46:.85,s.Color[3]*s.Strength));
  this.focus=focus;
 }
 apply(base,glow,camera,particles,now){
  const u=this.uniforms,a=this.state,w=this.water,p=a.profile;
  u.uBase.value=base.texture;u.uDepth.value=base.depthTexture;
  u.uGlow.value=glow?.texture??base.texture;
  this.shadows.apply(u,base.depthTexture,a);
  u.inverseProjection.value=camera.projectionMatrixInverse;u.eyeMatrix.value=camera.matrixWorld;
  const cubes=this.cubes,g=p.Grades||[0,0,0];
  u.uDefault.value=cubes[0]||null;u.uFrom.value=cubes[g[0]]||null;u.uTo.value=cubes[g[1]]||null;
  const grade=cubes.length&&g[0]+g[1]>0?g[2]:-1;
  u.climate.value.set(a.rain*1.45,glow?.2:0,a.indoor?1:0,grade);
  u.frame.value.set(camera.near,camera.far,base.isScreenOutputRenderTarget?0:1,Math.pow(2,this.exposure));
  u.texel.value.set(1/base.width,1/base.height);
  u.mist.value.y=Math.max(p.Far,camera.position.distanceTo(this.focus)*(a.indoor?4:2.2));
  u.roomBox.value.w=0;u.uRoom.value=null;
  if(particles?.enabled)particles.effects?.roomLights?.bind(u,a.time);
  copySurfaceLights(this.lamps,particles?.effects,true,this.beams);
  u.medium.value.w=this.reduced?0:now*.001;
  u.water.value.x=w?.immersion(camera)??0;
  const pool=w?.immersedMaterial?.userData?.scraplabWaterProfile?w.immersedMaterial.uniforms:null;
  u.pool.value=!!pool;
  u.uWaterColor.value=pool?.uWaterColor?.value??w?.textures?.get('underwaterColor')??w?.neutralColor??null;
  u.uCaustics.value=pool?.uCaustics?.value??w?.textures?.get('underwaterCaustics')??w?.neutralGray??null;
  return this.material;
 }
 pause(){
  this.water=this.state=this.focus=null;
  this.shadows.release();
  this.uniforms.roomBox.value.w=0;this.uniforms.uRoom.value=null;
  for(const name of ['uBase','uGlow','uDepth','uSunDepth','uWaterColor','uCaustics','inverseProjection','eyeMatrix'])
   this.uniforms[name].value=null;
 }
 dispose(){
  this.pause();
  this.controller?.abort();
  for(const tex of this.cubes)tex.dispose();
  this.cubes=[];this.material.dispose();
  for(const k of ['uDefault','uFrom','uTo'])this.uniforms[k].value=null;
 }
}
