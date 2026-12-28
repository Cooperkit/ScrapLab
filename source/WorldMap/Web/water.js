import {poolMask,POOL_VERTEX,POOL_COORD,POOL_FRAGMENT,POOL_CLIP} from './voxel-water.js';
import {behindTerrain} from './water-occlusion.js';
import {mapJson} from './view.js';
import {TGALoader} from './vendor/loaders/TGALoader.js';
import {loadCanvasTga} from './asset-decode.js';

export const WATER_CLOSE_ENTER_ZOOM=12;
export const WATER_CLOSE_LEAVE_ZOOM=10.5;
export const WATER_REFRACTION_ENTER_ZOOM=96;
export const WATER_REFRACTION_LEAVE_ZOOM=80;
export const WATER_REFRACTION_TARGET_SCALE=.75;
export const WATER_REFRACTION_MAX_EDGE=2048;
export const WATER_REFRACTION_MAX_PIXELS=2097152;

const finite=(value,fallback=0)=>Number.isFinite(+value)?+value:fallback;
const clamp=(value,minimum=0,maximum=1)=>Math.max(minimum,Math.min(maximum,value));
const smoothstep=(minimum,maximum,value)=>{const t=clamp((value-minimum)/Math.max(.000001,maximum-minimum));return t*t*(3-2*t)};

export function waterRefractionEligible(zoom,quality,latched=false){
 const value=finite(zoom),high=String(quality||'').toUpperCase()==='HIGH';
 if(!high)return false;
 return latched?value>=WATER_REFRACTION_LEAVE_ZOOM:value>=WATER_REFRACTION_ENTER_ZOOM
}

export function waterRenderMode({zoom=0,quality='HIGH',latched=false,moving=false,performanceBackoff=false,visible=true}={}){
 if(!visible||finite(zoom)<WATER_CLOSE_LEAVE_ZOOM)return'BAKED';
 const eligible=waterRefractionEligible(zoom,quality,latched);
 if(eligible)return'DEPTH_REFRACTION';
 return'GAME_TRANSLUCENT'
}

export function stableWaterTint(kind='WATER',authoredColor='#174f6d'){
 const value=String(kind||'WATER').toUpperCase();
 if(value.includes('SEWER'))return'#315b50';
 if(value.includes('UNDERGROUND'))return'#16445f';
 if(value.includes('WATER'))return'#174f6d';
 return/^#[0-9a-f]{6}$/i.test(String(authoredColor||''))?authoredColor:'#174f6d'
}

// WorldAssetCatalog provides the displayed rows already normalized to
// shallow-to-deep order. Keep byte alpha independent of sRGB conversion.
export function liquidRows(T,colors,alphas){
 const n=colors.length;
 const bytes=new Uint8Array(n*4);
 for(let i=0;i<n;i++){
  const c=colors[i],p=i*4;
  bytes[p]=c>>16;bytes[p+1]=c>>8;bytes[p+2]=c;bytes[p+3]=alphas[i];
 }
 const t=new T.DataTexture(bytes,n,1,T.RGBAFormat,T.UnsignedByteType);
 t.colorSpace=T.SRGBColorSpace;t.minFilter=t.magFilter=T.LinearFilter;
 t.generateMipmaps=false;t.needsUpdate=true;
 return t;
}

export function orthographicWaterThickness(surfaceDepth,sceneDepth,near=.1,far=12000){
 return Math.max(0,(finite(sceneDepth)-finite(surfaceDepth))*Math.max(.001,finite(far)-finite(near)))
}

export function waterOpacityForDepth(depth){
 return .22+(.64-.22)*smoothstep(.25,18,Math.max(0,finite(depth)))
}

export function boundedRefractionTarget(width,height,scale=WATER_REFRACTION_TARGET_SCALE){
 let w=Math.max(1,Math.round(finite(width,1)*clamp(scale,.1,1))),h=Math.max(1,Math.round(finite(height,1)*clamp(scale,.1,1)));
 const edge=Math.max(w,h);if(edge>WATER_REFRACTION_MAX_EDGE){const ratio=WATER_REFRACTION_MAX_EDGE/edge;w=Math.max(1,Math.round(w*ratio));h=Math.max(1,Math.round(h*ratio))}
 const pixels=w*h;if(pixels>WATER_REFRACTION_MAX_PIXELS){const ratio=Math.sqrt(WATER_REFRACTION_MAX_PIXELS/pixels);w=Math.max(1,Math.floor(w*ratio));h=Math.max(1,Math.floor(h*ratio))}
 return{width:w,height:h,scale:Math.min(w/Math.max(1,finite(width,1)),h/Math.max(1,finite(height,1)))}
}

function value(object,lower,upper){return object?.[lower]??object?.[upper]}
// The surface is a displaced instanced unit quad. Test its projected
// parallelogram, including rotated, mirrored and sloping instances. A
// frustum test cannot tell whether the eye is inside a pool behind it.
export function planeDepth(e,i,eye){
 const x=eye.x-e[i+12],z=eye.z-e[i+14];
 const ax=e[i],az=e[i+2],bx=e[i+4],bz=e[i+6],det=ax*bz-az*bx;
 if(!(Math.abs(det)>1e-8))return 0;
 const u=(x*bz-z*bx)/det,v=(ax*z-az*x)/det;
 if(Math.abs(u)>.500001||Math.abs(v)>.500001)return 0;
 const depth=e[i+13]+u*e[i+1]+v*e[i+5]-eye.y;
 return depth>0?depth:0;
}

function effectiveVisible(object){for(let current=object;current;current=current.parent)if(current.visible===false)return false;return true}

function neutralTexture(THREE,rgba){
 const texture=new THREE.DataTexture(new Uint8Array(rgba),1,1,THREE.RGBAFormat,THREE.UnsignedByteType);texture.colorSpace=THREE.NoColorSpace;texture.wrapS=texture.wrapT=THREE.RepeatWrapping;texture.minFilter=texture.magFilter=THREE.LinearFilter;texture.generateMipmaps=false;texture.needsUpdate=true;return texture
}

function canvasTextureFromDecoded(THREE,decoded,colorSpace,maxSize=1024){
 const image=decoded?.image,width=finite(image?.width)|0,height=finite(image?.height)|0;if(width<=0||height<=0)return decoded;
 const ratio=Math.min(1,maxSize/Math.max(width,height));if(ratio>=.999)return decoded;
 const source=document.createElement('canvas');source.width=width;source.height=height;const sourceContext=source.getContext('2d',{alpha:true});if(!sourceContext)return decoded;
 if(image.data&&image.data.length>=width*height*4){const pixels=new Uint8ClampedArray(width*height*4);pixels.set(image.data.subarray?image.data.subarray(0,pixels.length):Array.from(image.data).slice(0,pixels.length));sourceContext.putImageData(new ImageData(pixels,width,height),0,0)}else sourceContext.drawImage(image,0,0,width,height);
 const canvas=document.createElement('canvas');canvas.width=Math.max(1,Math.round(width*ratio));canvas.height=Math.max(1,Math.round(height*ratio));const context=canvas.getContext('2d',{alpha:true});if(!context)return decoded;context.imageSmoothingEnabled=true;context.imageSmoothingQuality='high';context.drawImage(source,0,0,canvas.width,canvas.height);
 const texture=new THREE.CanvasTexture(canvas);texture.colorSpace=colorSpace;texture.wrapS=texture.wrapT=THREE.RepeatWrapping;texture.minFilter=THREE.LinearMipmapLinearFilter;texture.magFilter=THREE.LinearFilter;texture.generateMipmaps=true;texture.anisotropy=4;texture.needsUpdate=true;decoded.dispose();return texture
}

const WATER_VERTEX=`
${POOL_VERTEX}
#include <clipping_planes_pars_vertex>
varying vec2 vWaterWorld;
varying float vLevel;
varying vec2 vWaterScreen;
void main(){
 vec4 placed=vec4(position,1.0);
#ifdef USE_INSTANCING
 placed=instanceMatrix*placed;
#endif
 vec4 world=modelMatrix*placed;
 vec4 clip=projectionMatrix*viewMatrix*world;
 ${POOL_COORD}
 vWaterWorld=world.xz;vLevel=world.y;
 vWaterScreen=clip.xy/max(.000001,clip.w)*.5+.5;
 gl_Position=clip;
 vec4 mvPosition=viewMatrix*world;
 #include <clipping_planes_vertex>
}`;

const WATER_FRAGMENT=`
${POOL_FRAGMENT}
#include <clipping_planes_pars_fragment>
uniform sampler2D uWaterColor;
uniform sampler2D uLowNormal;
uniform sampler2D uHighNormal;
uniform sampler2D uCaustics;
uniform sampler2D uFlow;
uniform sampler2D uUnderwaterColor;
uniform sampler2D uUnderwaterCaustics;
uniform vec3 uSkyTint;
uniform vec4 uSkyWater;
uniform vec4 uSkyLight;
uniform sampler2D uSceneColor;
uniform sampler2D uSceneDepth;
uniform vec2 uResolution;
uniform vec3 uBaseTint;
uniform vec2 uDepthCurve;
uniform float uTime;
uniform float uOpacity;
uniform float uQuality;
uniform float uRefractionBlend;
uniform float uCameraRange;
uniform float uCameraNear;
uniform float uCameraFar;
uniform float uPerspective;
varying vec2 vWaterWorld;
varying float vLevel;
varying vec2 vWaterScreen;
void main(){
 #include <clipping_planes_fragment>
 ${POOL_CLIP}
 vec2 flowUv=fract(vWaterWorld/320.0);
 vec2 flow=(texture2D(uFlow,flowUv).rg*2.0-1.0);
 vec2 lowUv=fract(vWaterWorld/46.0+flow*.035+vec2(uTime*.0042,uTime*.0027));
 vec2 highUv=fract(vWaterWorld/9.5-flow*.07+vec2(-uTime*.011,uTime*.008));
 vec2 low=texture2D(uLowNormal,lowUv).rg*2.0-1.0;
 vec2 high=texture2D(uHighNormal,highUv).rg*2.0-1.0;
 vec2 wave=normalize(vec3(low+high*mix(.18,.42,uQuality),1.0)).xy;
 vec4 installedSample=texture2D(uWaterColor,fract(vWaterWorld/180.0+flow*.018));
 float installedLuma=dot(installedSample.rgb,vec3(.2126,.7152,.0722));
 float waveStrength=clamp(length(wave),0.0,1.0);
 vec3 surfaceTint=uBaseTint*mix(.72,1.16,installedLuma);
 float waveLight=dot(wave,normalize(vec2(-.62,.78)))*.5+.5;
 surfaceTint*=mix(.91,1.08,waveLight);
 float ripple=mix(installedSample.a,.5,.22);
 float sparkle=pow(clamp(1.0-waveStrength*.58,0.0,1.0),7.0)*ripple;
 surfaceTint+=vec3(.025,.075,.095)*sparkle;
 float baseAlpha=clamp(.43+ripple*.10+waveStrength*.045,.43,.57);
 // Dividing clip coordinates at vertices and then interpolating is not a
 // screen coordinate under perspective. The final pass uses drawing-buffer
 // pixels, independent of the bounded capture target's resolution.
 vec2 screenUv=clamp(uPerspective>.5?gl_FragCoord.xy/uResolution:vWaterScreen,vec2(.001),vec2(.999));
 float backgroundDepth=texture2D(uSceneDepth,screenUv).r;
 float thickness=(backgroundDepth-gl_FragCoord.z)*uCameraRange;
 if(uPerspective>.5){float backgroundDistance=uCameraNear*uCameraFar/(uCameraFar-backgroundDepth*uCameraRange);float surfaceDistance=uCameraNear*uCameraFar/(uCameraFar-gl_FragCoord.z*uCameraRange);thickness=backgroundDistance-surfaceDistance;}
 thickness=clamp(thickness,0.0,32.0);
 float depthFactor=smoothstep(.25,18.0,thickness);
 float refractPixels=mix(.65,3.1,smoothstep(.2,12.0,thickness))*mix(.7,1.0,uQuality);
 vec2 refractedUv=clamp(screenUv+wave*refractPixels/max(uResolution,vec2(1.0)),vec2(.001),vec2(.999));
 vec3 behind=texture2D(uSceneColor,refractedUv).rgb;
 vec3 underwater=texture2D(uUnderwaterColor,vec2(clamp(depthFactor,0.0,1.0),.5)).rgb;
 underwater=mix(vec3(.012,.070,.120),underwater,.20);
 float absorption=waterOpacityForDepth_placeholder;
 vec3 refracted=mix(behind,underwater,absorption);
 float caustic=texture2D(uCaustics,fract(vWaterWorld/21.0+flow*.08+vec2(uTime*.006,-uTime*.004))).r;
 float underCaustic=texture2D(uUnderwaterCaustics,fract(vWaterWorld/27.0-flow*.05+vec2(-uTime*.003,uTime*.005))).r;
 refracted+=vec3(.035,.085,.09)*(caustic*.55+underCaustic*.45)*exp(-thickness*.16)*uQuality;
 refracted=mix(refracted,surfaceTint,.15+sparkle*.045);
 // The transmission image has already received the scene's lighting.
 vec3 litBehind=behind*(1.-absorption)*(1.-(.15+sparkle*.045));
 vec3 color=mix(surfaceTint,refracted,uRefractionBlend)*uSkyTint+
            litBehind*(1.-uSkyTint)*uRefractionBlend;
 // The narrow installed lookup maps four metres to the full depth
 // interval, as in the basemap. Use neutral depth-independent colour
 // until a matching camera capture exists, including lower qualities.
 if(uDepthCurve.x>0.){
  float vertical=uPerspective>.5?abs(normalize(cameraPosition-vec3(vWaterWorld.x,vLevel,vWaterWorld.y)).y):1.;
  float sampleX=mix(.5*uDepthCurve.x,1.-.5*uDepthCurve.x,clamp(thickness*vertical*.25,0.,1.));
  vec4 liquid=texture2D(uWaterColor,vec2(sampleX,.5));
  float weight=uRefractionBlend;
  vec3 body=mix(uBaseTint,liquid.rgb,weight);
  float opacity=mix(uDepthCurve.y,liquid.a,weight);
  body*=mix(.90,1.08,waveLight);
  body+=vec3(.048)*pow(max(0.,1.-waveStrength*.58),7.);
  body+=body*caustic*.11*exp(-thickness*.35)*uQuality*weight;
  // The captured background is already lit and is composited exactly
  // once. At zero blend, ordinary framebuffer transparency takes over.
  float through=(1.-opacity)*weight;
  baseAlpha=opacity+through;
  color=(body*uSkyTint*opacity+behind*through)/max(baseAlpha,.00001);
 }
 if(uSkyWater.w>.5&&uPerspective>.5){
  vec3 eye=normalize(cameraPosition-vec3(vWaterWorld.x,vLevel,vWaterWorld.y));
  vec3 normal=normalize(vec3(wave.x*.1,1.,-wave.y*.1));
  float fresnel=.042+.86*pow(1.-clamp(abs(dot(normal,eye)),0.,1.),5.);
  float sunlight=pow(max(0.,dot(reflect(-eye,normal),uSkyLight.xyz)),132.);
  color=mix(color,uSkyWater.rgb,fresnel)+uSkyTint*sunlight*.48;
  baseAlpha=mix(baseAlpha,.91,fresnel);
 }
 float alpha=(uDepthCurve.x>0.?baseAlpha:mix(baseAlpha,1.0,uRefractionBlend))*uOpacity;
 gl_FragColor=vec4(color,clamp(alpha,0.0,1.0));
#include <tonemapping_fragment>
#include <colorspace_fragment>
}`.replace('waterOpacityForDepth_placeholder','(.22+.42*smoothstep(.25,18.0,thickness))');

// The sphere of a set of 64 m planes often enters the camera while every
// actual quad is outside. Clip each original unit square in homogeneous
// space, including edges crossing the near plane or enclosing the viewport.
// A small outward bias covers Float32 transforms at signed map limits.
export class WaterFootprint{
 constructor(T){
  this.world=new T.Matrix4();this.local=new T.Matrix4();this.clip=new T.Matrix4();
  this.a=new Float64Array(64);this.b=new Float64Array(64);
  this.sizes=new Uint8Array(16);this.vertices=new Float64Array(3*16*16);
 }
 reset(){this.polyCount=this.used=0;this.nearest=Infinity;this.occluded=false;this.left=this.bottom=1;this.right=this.top=-1;this.any=false}
 complete(){this.nearest=0;this.left=this.bottom=-1;this.right=this.top=1;this.any=true}
 include(mesh,projection,section=null){
  if(!mesh.isInstancedMesh||!mesh.userData?.assetAdaptiveWater||
    mesh.frustumCulled===false||mesh.geometry.type!=='PlaneGeometry'||
    mesh.geometry.parameters.width!==1||mesh.geometry.parameters.height!==1){
   this.complete();return;
  }
  this.world.multiplyMatrices(projection,mesh.matrixWorld);
  for(let i=0;i<mesh.count;i++){
   mesh.getMatrixAt(i,this.local);
   // Use the same local planes as the final shader. A mixed batch can
   // include pools on different floors. Keep the batch in the reader list.
   if(section){
    const e=this.local.elements,m=mesh.matrixWorld.elements;
    const z=m[1]*e[12]+m[5]*e[13]+m[9]*e[14]+m[13];
    const pad=(Math.abs(m[1]*e[0]+m[5]*e[1]+m[9]*e[2])+
               Math.abs(m[1]*e[4]+m[5]*e[5]+m[9]*e[6]))*.5+.03;
    if(z+pad<section.low||z-pad>section.high)continue;
   }
   this.polygon(this.clip.multiplyMatrices(this.world,this.local).elements);
   if(this.left<=-1&&this.right>=1&&this.bottom<=-1&&this.top>=1)return;
  }
 }
 polygon(m){
  let a=this.a,b=this.b,n=4;
  for(let i=0;i<4;i++){
   const x=i===0||i===3?-.5:.5,y=i<2?-.5:.5;
   for(let j=0;j<4;j++)a[i*4+j]=x*m[j]+y*m[4+j]+m[12+j];
  }
  for(let plane=0;plane<6;plane++){
   const axis=plane>>1,sign=plane&1?1:-1;
   let k=0,last=(n-1)*4,d=a[last+3]+sign*a[last+axis]+.012;
   for(let i=0;i<n;i++){
    const p=i*4,v=a[p+3]+sign*a[p+axis]+.012;
    if(!Number.isFinite(v)){this.complete();return}
    if((v>=0)!==(d>=0)){
     const t=d/(d-v);
     for(let j=0;j<4;j++)b[k++]=a[last+j]+(a[p+j]-a[last+j])*t;
    }
    if(v>=0)for(let j=0;j<4;j++)b[k++]=a[p+j];
    last=p;d=v;
   }
   if(!k)return;
   n=k/4;const tmp=a;a=b;b=tmp;
  }
  this.any=true;
  const retain=this.polyCount<this.sizes.length&&this.used+n*3<=this.vertices.length;
  if(retain)this.sizes[this.polyCount++]=n;
  else this.nearest=0;
  for(let i=0;i<n;i++){
   const p=i*4,w=a[p+3];
   if(w<=.012){this.complete();return}
   this.nearest=Math.min(this.nearest,w);
   if(retain){
    this.vertices[this.used++]=a[p]/w;
    this.vertices[this.used++]=a[p+1]/w;
    this.vertices[this.used++]=1/w;
   }
   this.left=Math.min(this.left,(a[p]-.012)/w);
   this.right=Math.max(this.right,(a[p]+.012)/w);
   this.bottom=Math.min(this.bottom,(a[p+1]-.012)/w);
   this.top=Math.max(this.top,(a[p+1]+.012)/w);
  }
 }
}

// The map's water plane can be a few pixels of coastline at the
// horizon. Keep the original full-size target and pixel grid. Only narrow
// the region that has to contain valid samples on this draw.
export function refractionWindow(box,w,h,width,height){
 if(!box?.any||Math.min(w,h,width,height)<8)return null;
 // At most 3.1 drawing-buffer pixels in either direction, clamped UVs,
 // one bilinear neighbour, subpixel coverage and derivative helper lanes.
 const padX=Math.ceil(4.1*w/width+.001*w)+3,padY=Math.ceil(4.1*h/height+.001*h)+3;
 const l=Math.max(0,Math.floor(.5*(1+box.left)*w)-padX);
 const b=Math.max(0,Math.floor(.5*(1+box.bottom)*h)-padY);
 const r=Math.min(w,Math.ceil(.5*(1+box.right)*w)+padX);
 const t=Math.min(h,Math.ceil(.5*(1+box.top)*h)+padY);
 if(!(l<r&&b<t)||(r-l)*(t-b)>=.86*w*h)return null;
 return {l,b,r,t};
}

export function refractionProjection(out,view,{l,b,r,t},w,h){
 // Build a second set of side planes. Do not mutate the camera, change
 // the actual viewport or affect sorting, fog or screen-space attributes.
 return out.set(w/(r-l),0,0,(w-r-l)/(r-l), 0,h/(t-b),0,(h-t-b)/(t-b),
                0,0,1,0, 0,0,0,1).multiply(view);
}

export class WaterRenderSystem{
 constructor(THREE,status){
  this.THREE=THREE;this.status=status||(()=>{});this.tga=new TGALoader();this.catalog=new Map();this.textures=new Map();this.materials=new Map();this.surfaces=new Set();this.ready=false;this.loading=null;this.loadError='';this.disposed=false;this.zoom=0;this.quality='HIGH';this.visible=true;this.reducedMotion=false;this.lastInteraction=-Infinity;this.performanceBackoffUntil=0;this.lowFrames=0;this.highFrames=0;this.lowFpsBackoffs=0;this.refractionLatched=false;this.refractionBlend=0;this.refractionTarget=0;this.mode='BAKED';this.target=null;this.targetWidth=0;this.targetHeight=0;this.targetScale=0;this.targetFailures=0;this.refractionDisabled=false;this.lastTime=0;this.captureCount=0;
  this.neutralColor=neutralTexture(THREE,[24,92,128,255]);this.neutralNormal=neutralTexture(THREE,[128,128,255,255]);this.neutralGray=neutralTexture(THREE,[128,128,128,255]);this.neutralFlow=neutralTexture(THREE,[128,128,128,255]);this.neutralDepth=neutralTexture(THREE,[255,255,255,255]);
 }
 async initialize({signal}={}){
  try{const data=await mapJson('api/terrain/water-materials',{signal});for(const raw of(value(data,'textures','Textures')||[])){const key=String(value(raw,'key','Key')||''),route=String(value(raw,'route','Route')||'');if(key&&route)this.catalog.set(key,{key,route,hash:String(value(raw,'sha256','Sha256')||''),width:finite(value(raw,'width','Width'))|0,height:finite(value(raw,'height','Height'))|0})}this.ready=!!value(data,'success','Success');this.loadError=String(value(data,'error','Error')||'');if(this.ready)this.status('INSTALLED WATER MATERIALS INDEXED');else this.status('WATER MATERIAL FALLBACK READY')}catch(error){if(signal?.aborted)throw error;this.loadError=error?.message||String(error);this.ready=false;console.warn('Installed Water material index unavailable:',error)}return this
 }
 createMaterial(appearance={},compileOnly=false){
  const kind=String(appearance.kind||'WATER').toUpperCase();
  const color=appearance.colors?appearance.color:stableWaterTint(kind,String(appearance.color||'#174f6d'));
  const key=kind+'|'+color+'|'+(appearance.colors?appearance.definition:'');
  if(!compileOnly&&this.materials.has(key))return this.materials.get(key);
  let curve=null;
  if(appearance.colors){
   this.curves??=new Map();
   curve=this.curves.get(key);
   if(!curve){
    curve=liquidRows(this.THREE,appearance.colors,appearance.alphas);
    this.curves.set(key,curve);
   }
  }
const T=this.THREE,material=new T.ShaderMaterial({clipping:true,uniforms:{uSkyTint:{value:this.skyTint??=new T.Color(0xffffff)},uSkyWater:{value:this.skyWater??=new T.Vector4(0,0,0,0)},uSkyLight:{value:this.skyLight??=new T.Vector4(0,1,0,0)},uWaterColor:{value:curve||this.neutralColor},uDepthCurve:{value:new T.Vector2(curve?1/appearance.colors.length:0,curve?appearance.opacity:0)},uLowNormal:{value:this.neutralNormal},uHighNormal:{value:this.neutralNormal},uCaustics:{value:this.neutralGray},uFlow:{value:this.neutralFlow},uUnderwaterColor:{value:this.neutralColor},uUnderwaterCaustics:{value:this.neutralGray},uSceneColor:{value:this.neutralColor},uSceneDepth:{value:this.neutralDepth},uResolution:{value:new T.Vector2(1,1)},uBaseTint:{value:new T.Color(color)},uTime:{value:0},uOpacity:{value:0},uQuality:{value:1},uRefractionBlend:{value:0},uCameraRange:{value:12000},uCameraNear:{value:.1},uCameraFar:{value:12000},uPerspective:{value:0}},vertexShader:WATER_VERTEX,fragmentShader:WATER_FRAGMENT,transparent:true,depthTest:true,depthWrite:true,depthFunc:T.LessDepth??T.LessEqualDepth,side:T.DoubleSide,toneMapped:false,polygonOffset:true,polygonOffsetFactor:-1,polygonOffsetUnits:-1});material.userData.scraplabAdaptiveWater=true;material.userData.scraplabInstalledWaterInputs=true;material.userData.scraplabStrictDepth=true;
  material.userData.scraplabWaterProfile=curve?kind:'';
  if(compileOnly)return material;
  this.materials.set(key,material);
  if(this.textures.size)this.applyTextures();
  if(curve)this.loadPond(kind);
  return material
 }
 setEnvironment(state){
  const T=this.THREE;
  this.skyTint??=new T.Color(0xffffff);this.skyWater??=new T.Vector4();this.skyLight??=new T.Vector4();
  if(state){
   this.skyTint.fromArray(state.surface);
   this.skyWater.set(...state.horizon,state.indoor?0:1);
   this.skyLight.set(...state.direction,0);
  }else{this.skyTint.setRGB(1,1,1);this.skyWater.w=0}
 }
 immersion(camera){
  this.immersedMaterial=null;
  if(!camera?.isPerspectiveCamera||!this.visible||this.mode==='BAKED')return 0;
  const eye=camera.position;
  let best=0;
  for(const mesh of this.surfaces){
   if(!effectiveVisible(mesh)||!mesh.isInstancedMesh||!(mesh.material?.uniforms?.uOpacity?.value>.002))continue;
   const a=mesh.instanceMatrix.array,world=mesh.matrixWorld,el=world.elements;
   // Current playback roots stay at identity. Support transformed parents
   // using the same exact quad equation without cloning the geometry.
   const unit=el[0]===1&&el[5]===1&&el[10]===1&&!el[1]&&!el[2]&&!el[4]&&!el[6]&&!el[8]&&!el[9]&&!el[12]&&!el[13]&&!el[14];
   for(let i=0;i<mesh.count*16;i+=16){
    let depth;
    if(unit)depth=planeDepth(a,i,eye);
    else{
     const m=this.waterMatrix??=new this.THREE.Matrix4();
     m.fromArray(a,i).premultiply(world);
     depth=planeDepth(m.elements,0,eye);
    }
    if(depth<=best)continue;
    if(this.terrain?.indoor){
     const thickness=2*mesh.userData.assetPlacements?.[i/16]?.visualOffset?.z;
     if(!this.terrain.contains(eye.y+depth)||thickness>0&&depth>thickness+.02)continue;
     if(this.terrain.voxels?.field?.density(eye.x,-eye.z,eye.y+depth)>=15.5)continue;
    }
    best=depth;
    this.immersedMaterial=mesh.material;
   }
  }
  return best;
 }
 // Keep the compile-only version identical to the actual voxel-masked
 // surface. It borrows a neutral texture and never registers a water volume.
 poolMaterial(appearance,mask){
  const m=this.createMaterial(appearance,true);
  m.defines.SL_VOXEL_POOL=1;
  m.uniforms.slPool={value:mask?.image??this.neutralColor};
  m.uniforms.slPoolScale={value:new this.THREE.Vector2(1/(mask?.width||1),1/(mask?.height||1))};
  return m;
 }
 register(mesh){
  if(!mesh||this.surfaces.has(mesh))return mesh;
  this.surfaces.add(mesh);
  const field=this.terrain?.indoor&&this.terrain.voxels?.field;
  if(field){
   const mask=poolMask(this.THREE,field,mesh,Math.min(524288,1048576-(this.maskSamples||0)));
   if(mask){
    const old=mesh.material,m=this.poolMaterial(mesh.userData.assetLiquidAppearance,mask);
    m.uniforms.uOpacity.value=old.uniforms.uOpacity.value;
    m.depthWrite=old.depthWrite;
    m.userData.scraplabLiquidSurface=true;
    this.maskSamples=(this.maskSamples||0)+mask.size;
    mesh.material=m;mesh.userData.poolMask=mask;
    this.materials.set(mask,m);
    if(this.textures.size)this.applyTextures();
   }
  }
  return mesh;
 }
 unregister(mesh){
  if(!this.surfaces.delete(mesh))return;
  const mask=mesh.userData?.poolMask;
  if(mask){
   this.maskSamples-=mask.size;
   mask.image.dispose();
   this.materials.get(mask)?.dispose();
   this.materials.delete(mask);mesh.userData.poolMask=null;
  }
 }
 noteInteraction(now=performance.now()){this.lastInteraction=finite(now);this.refreshMode(now)}
 setView({zoom=this.zoom,quality=this.quality,visible=this.visible,reducedMotion=this.reducedMotion}={}){this.zoom=finite(zoom);this.quality=String(quality||'HIGH').toUpperCase();this.visible=visible!==false;this.reducedMotion=!!reducedMotion;if(this.zoom>=WATER_CLOSE_ENTER_ZOOM&&this.visible&&(!this.terrain?.indoor||this.surfaces.size))this.ensureTextures();this.refreshMode(performance.now())}
 reportFrame(fps,now=performance.now()){
  const value=finite(fps,60);if(value<42){this.lowFrames++;this.highFrames=0}else if(value>50){this.highFrames++;this.lowFrames=0}else{this.lowFrames=Math.max(0,this.lowFrames-1);this.highFrames=Math.max(0,this.highFrames-1)}
  if(this.lowFrames>=24){this.performanceBackoffUntil=Math.max(this.performanceBackoffUntil,finite(now)+2000);this.lowFrames=0;this.lowFpsBackoffs++}
  if(this.highFrames>=60&&finite(now)>=this.performanceBackoffUntil){this.performanceBackoffUntil=0;this.highFrames=0}
 }
 refreshMode(now=performance.now()){
  this.refractionLatched=waterRefractionEligible(this.zoom,this.quality,this.refractionLatched)&&!this.refractionDisabled;const moving=finite(now)-this.lastInteraction<180,performanceBackoff=finite(now)<this.performanceBackoffUntil;this.mode=waterRenderMode({zoom:this.terrain?.indoor?Math.max(this.zoom,WATER_CLOSE_ENTER_ZOOM):this.zoom,quality:this.quality,latched:this.refractionLatched,moving,performanceBackoff,visible:this.visible});this.refractionTarget=this.mode==='DEPTH_REFRACTION'?1:0;if(this.reducedMotion)this.refractionBlend=this.refractionTarget;return this.mode
 }
 async loadInput(key,colorSpace){
  const item=this.catalog.get(key);
  if(!item||this.disposed)return;
  try{
   let texture=await loadCanvasTga(this,item.route);
   if(this.disposed){texture.dispose();return}
   texture.colorSpace=colorSpace;
   texture.wrapS=texture.wrapT=this.THREE.RepeatWrapping;
   texture=canvasTextureFromDecoded(this.THREE,texture,colorSpace,1024);
   this.textures.set(key,texture);
  }catch(error){
   if(!this.disposed)console.warn('Installed Water texture '+key+' retained its fallback:',error);
  }
 }
 async ensureTextures(){
  if(this.loading||this.baseLoaded||this.disposed)return this.loading;
  this.loading=(async()=>{
   const T=this.THREE;
   for(const key of ['color','lowNormal','highNormal','caustics','flow','underwaterColor','underwaterCaustics']){
    if(this.disposed)return;
    await this.loadInput(key,key==='color'||key==='underwaterColor'?T.SRGBColorSpace:T.NoColorSpace);
   }
   if(this.disposed)return;
   this.baseLoaded=true;
   this.applyTextures();
   if(this.textures.size)this.status(this.textures.size+' INSTALLED WATER TEXTURES READY');
  })().finally(()=>{this.loading=null});
  return this.loading;
 }
 async loadPond(kind){
  if(kind!=='CHEMICAL'&&kind!=='OIL')return;
  const prefix=kind.toLowerCase();
  this.ponds??=new Set();
  if(this.ponds.has(prefix)||this.disposed)return;
  this.ponds.add(prefix);
  for(const suffix of ['Normal','Caustics'])await this.loadInput(prefix+suffix,this.THREE.NoColorSpace);
  if(!this.disposed)this.applyTextures();
 }
 applyTextures(){
  for(const material of this.materials.values()){
   const u=material.uniforms,kind=material.userData.scraplabWaterProfile;
   const prefix=kind?.toLowerCase(),normal=prefix&&this.textures.get(prefix+'Normal');
   const light=prefix&&this.textures.get(prefix+'Caustics');
   if(!u.uDepthCurve.value.x)u.uWaterColor.value=this.textures.get('color')||this.neutralColor;
   u.uLowNormal.value=normal||this.textures.get('lowNormal')||this.neutralNormal;
   u.uHighNormal.value=normal||this.textures.get('highNormal')||u.uLowNormal.value;
   u.uCaustics.value=light||this.textures.get('caustics')||this.neutralGray;
   u.uFlow.value=this.textures.get('flow')||this.neutralFlow;
   u.uUnderwaterColor.value=this.textures.get('underwaterColor')||this.neutralColor;
   u.uUnderwaterCaustics.value=this.textures.get('underwaterCaustics')||u.uCaustics.value;
  }
 }
 animate(now=performance.now()){
  const previous=this.refractionBlend;this.refreshMode(now);if(!this.reducedMotion){const step=1-Math.exp(-Math.max(0,finite(now)-this.lastTime)/115);this.refractionBlend+= (this.refractionTarget-this.refractionBlend)*step;if(Math.abs(this.refractionBlend-this.refractionTarget)<.002)this.refractionBlend=this.refractionTarget}this.lastTime=finite(now);const time=this.reducedMotion?0:finite(now)/1000,quality=this.quality==='HIGH'?1:this.quality==='BALANCED'?.62:.25;for(const material of this.materials.values()){material.uniforms.uTime.value=time;material.uniforms.uQuality.value=quality;material.uniforms.uRefractionBlend.value=this.refractionBlend}return Math.abs(previous-this.refractionBlend)>.0001
 }
 visibleSurfaces(camera=null,includeReaders=false){
  let frustum=null;
  if(camera){camera.updateWorldMatrix(true,false);this.captureFrustum??=new this.THREE.Frustum();this.captureMatrix??=new this.THREE.Matrix4();frustum=this.captureFrustum.setFromProjectionMatrix(this.captureMatrix.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse))}
  const list=[...this.surfaces].filter(mesh=>{if(!effectiveVisible(mesh)||finite(mesh.material?.uniforms?.uOpacity?.value)<=0.002)return false;if(!frustum||mesh.frustumCulled===false)return true;mesh.updateWorldMatrix(true,false);return frustum.intersectsObject(mesh)});
  if(!camera)return list;
  const box=this.footprint??=new WaterFootprint(this.THREE);
  box.reset();
  for(const mesh of list)box.include(mesh,this.captureMatrix,this.terrain?.indoor?this.terrain:null);
  if(box.any&&this.refractionBlend>.002&&this.terrain&&behindTerrain(this.terrain,camera,box,this.identity??=new this.THREE.Matrix4())){
   box.occluded=true;box.any=false;
   this.hiddenWindows=(this.hiddenWindows||0)+1;
  }
  // Keep the original frustum mask when refracting. Even an offscreen
  // submitted quad must not read from the currently bound attachment.
  return box.any||includeReaders?list:[];
 }
 capture(renderer,scene,camera,target){
  const T=this.THREE,w=target.width,h=target.height;
  const drawing=renderer.getDrawingBufferSize(this.captureSize??=new T.Vector2());
  const part=this.captureMatrix&&target.scissor&&refractionWindow(this.footprint,w,h,drawing.x,drawing.y);
  this.window=part||null;
  if(!part){renderer.setRenderTarget(target);renderer.clear();renderer.render(scene,camera);return}
  const original=this.previousScissor??=new T.Vector4(),test=target.scissorTest;
  original.copy(target.scissor);
  target.scraplabWaterProjection=refractionProjection(this.waterProjection??=new T.Matrix4(),this.captureMatrix,part,w,h);
  target.scissor.set(part.l,part.b,part.r-part.l,part.t-part.b);target.scissorTest=true;
  try{
   renderer.setRenderTarget(target);renderer.clear();renderer.render(scene,camera);
   this.windowCaptures=(this.windowCaptures||0)+1;
  }finally{
   target.scraplabWaterProjection=null;
   target.scissorTest=test;target.scissor.copy(original);
  }
 }
 ensureTarget(renderer){
  const drawing=renderer.getDrawingBufferSize(new this.THREE.Vector2()),adaptiveScale=performance.now()<this.performanceBackoffUntil?.5:WATER_REFRACTION_TARGET_SCALE,size=boundedRefractionTarget(drawing.x,drawing.y,adaptiveScale);if(this.target&&size.width===this.targetWidth&&size.height===this.targetHeight)return this.target;
  if(!this.target){const T=this.THREE;this.target=new T.WebGLRenderTarget(size.width,size.height,{minFilter:T.LinearFilter,magFilter:T.LinearFilter,format:T.RGBAFormat,depthBuffer:true,stencilBuffer:false});this.target.depthTexture=new T.DepthTexture(size.width,size.height,T.UnsignedIntType);this.target.depthTexture.format=T.DepthFormat;this.target.texture.generateMipmaps=false;this.target.texture.name='ScrapLab Water Scene Color';this.target.depthTexture.name='ScrapLab Water Scene Depth'}else this.target.setSize(size.width,size.height);this.targetWidth=size.width;this.targetHeight=size.height;this.targetScale=size.scale;return this.target
 }
 // KHR_parallel_shader_compile covers links, but the first real draw can
 // still compile a backend variant. While uploaded water is off screen,
 // issue at most one actual linear variant per frame. Only already visible
 // submissions qualify. The caller's camera, callbacks and pass order stay
 // intact, including the screen/MSAA resolve and the particle depth cache.
 renderBeforeWater(renderer,scene,camera,now){
  const previous=renderer.getRenderTarget?.(),direct=renderer.renderBufferDirect;
  if(!this.refractionLatched||this.refractionBlend<=.002||!this.surfaces.size||!this.visible||
     this.refractionDisabled||this.primeError||now<this.nextPrime||!direct||!renderer.properties?.get||
     scene.overrideMaterial||previous&&!previous.isScreenOutputRenderTarget||renderer.scraplabDepthTarget){
   renderer.render(scene,camera);return;
  }
  const water=this,programs=this.primed??=new WeakSet();
  let issued=false;
  renderer.renderBufferDirect=function(c,world,geometry,material,object,group){
   const value=direct.call(this,c,world,geometry,material,object,group);
   if(issued||world!==scene||camera!==c||!material.depthTest||material.userData?.scraplabParticles||
      object.userData?.assetAdaptiveWater||renderer.getRenderTarget()!==previous)return value;
   const program=renderer.properties.get(material).currentProgram;
   if(!program||programs.has(program))return value;
   issued=true;programs.add(program);
   const start=performance.now();
   try{
    const target=water.primeTarget??=new water.THREE.WebGLRenderTarget(4,4,{stencilBuffer:false});
    renderer.setRenderTarget(target);renderer.clear();
    direct.call(this,c,world,geometry,material,object,group);
    water.primeDraws=(water.primeDraws||0)+1;
   }catch(error){water.primeError=String(error.message||error)}
   finally{renderer.setRenderTarget(previous)}
   const dt=performance.now()-start;
   water.primePeakMs=Math.max(water.primePeakMs||0,dt);
   if(dt>2)water.nextPrime=now+32;
   return value;
  };
  try{renderer.render(scene,camera)}
  finally{renderer.renderBufferDirect=direct}
  if(!issued)this.nextPrime=now+260;
 }
 render(renderer,scene,camera,now=performance.now()){
  this.animate(now);if(this.refractionBlend<=.002||this.refractionDisabled){renderer.render(scene,camera);return false}
  const visible=this.visibleSurfaces(camera);if(!visible.length){this.renderBeforeWater(renderer,scene,camera,now);return false}
  const states=visible.map(mesh=>mesh.visible),previous=renderer.getRenderTarget();let failure=null,target=null,drawing=null;try{target=this.ensureTarget(renderer);drawing=renderer.getDrawingBufferSize(new this.THREE.Vector2());for(const mesh of visible)mesh.visible=false;this.capture(renderer,scene,camera,target)}catch(error){failure=error}finally{renderer.setRenderTarget(previous);for(let index=0;index<visible.length;index++)visible[index].visible=states[index]}
  if(failure){this.targetFailures++;this.refractionDisabled=true;this.refractionBlend=this.refractionTarget=0;this.mode='GAME_TRANSLUCENT';console.warn('Water refraction disabled after render-target failure:',failure);renderer.render(scene,camera);return false}
  for(const material of this.materials.values()){material.uniforms.uSceneColor.value=target.texture;material.uniforms.uSceneDepth.value=target.depthTexture;material.uniforms.uResolution.value.copy(drawing);material.uniforms.uCameraRange.value=Math.max(.001,camera.far-camera.near);material.uniforms.uCameraNear.value=camera.near;material.uniforms.uCameraFar.value=camera.far;material.uniforms.uPerspective.value=camera.isPerspectiveCamera?1:0}renderer.render(scene,camera);this.captureCount++;return true
 }
 diagnostics(){const now=performance.now(),visible=this.visibleSurfaces().length;return{maskSamples:this.maskSamples||0,hiddenWindows:this.hiddenWindows||0,windowCaptures:this.windowCaptures||0,window:this.window,mode:this.mode,closeVisible:this.visible&&this.zoom>=WATER_CLOSE_LEAVE_ZOOM,registeredSurfaces:this.surfaces.size,visibleSurfaces:visible,installedTextureCount:this.textures.size,installedTextureCatalogCount:this.catalog.size,texturesReady:this.textures.size>=4,textureError:this.loadError,refractionLatched:this.refractionLatched,refractionBlend:this.refractionBlend,refractionTargetWidth:this.targetWidth,refractionTargetHeight:this.targetHeight,refractionTargetScale:this.targetScale,navigationActive:now-this.lastInteraction<180,motionFallback:false,performanceFallback:false,performanceResolutionBackoff:now<this.performanceBackoffUntil,lowFpsBackoffs:this.lowFpsBackoffs,targetFailures:this.targetFailures,captureCount:this.captureCount,primeDraws:this.primeDraws||0,primeMaxMs:this.primePeakMs||0,primeError:this.primeError||'',targetPixelCap:WATER_REFRACTION_MAX_PIXELS,targetEdgeCap:WATER_REFRACTION_MAX_EDGE}}
 dispose(){this.disposed=true;this.primeTarget?.dispose();this.primeTarget=null;this.primed=null;this.target?.dispose?.();this.target=null;for(const mesh of this.surfaces)this.unregister(mesh);for(const material of this.materials.values())material.dispose();this.materials.clear();for(const texture of this.textures.values())texture.dispose();this.textures.clear();if(this.curves){for(const t of this.curves.values())t.dispose();this.curves.clear()}this.immersedMaterial=null;for(const texture of[this.neutralColor,this.neutralNormal,this.neutralGray,this.neutralFlow,this.neutralDepth])texture.dispose();this.surfaces.clear()}
}
