import {SURFACE_LIGHTS,makeSurfaceLights} from './surface-lights.js';
import {WATER_CLIP} from './voxel-water.js';

// Local installed voxel surfaces. An unloaded layer uses its own palette
// midpoint. Stable UVs and real sample-space normals cross batch boundaries.
const VERTEX=`
#include <clipping_planes_pars_vertex>
attribute vec4 fieldNormal;
varying vec3 vWorld,vField;
flat varying int vMaterial;
void main(){
 vWorld=position;
 vField=fieldNormal.xyz/127.;
 vMaterial=int(fieldNormal.w+.5);
 vec4 mvPosition=modelViewMatrix*vec4(position,1.);
 gl_Position=projectionMatrix*mvPosition;
 #include <clipping_planes_vertex>
}`;
const FRAGMENT=`
#include <clipping_planes_pars_fragment>
precision highp sampler2DArray;
${SURFACE_LIGHTS}
uniform sampler2DArray rockTint,rockDetail;
uniform vec3 rules[56];
uniform vec3 uvScale[32],baseTint[32];
uniform vec3 lightDirection;
uniform vec4 slScene[4];
varying vec3 vWorld,vField;
flat varying int vMaterial;
struct SampleData { vec4 color; vec4 detail; };
float hash3(vec3 p){
 p=fract(p*.1031);
 p+=dot(p,p.zyx+31.32);
 return fract((p.x+p.y)*p.z);
}
float noise3(vec3 p){
 vec3 i=floor(p),f=fract(p);
 f=f*f*(3.-2.*f);
 vec2 z=vec2(0.,1.);
 return mix(mix(mix(hash3(i),hash3(i+z.yxx),f.x),mix(hash3(i+z.xyx),hash3(i+z.yyx),f.x),f.y),
  mix(mix(hash3(i+z.xxy),hash3(i+z.yxy),f.x),mix(hash3(i+z.xyy),hash3(i+z.yyy),f.x),f.y),f.z);
}
float gate(vec3 rule,float x){
 float band=max(.015,rule.z);
 return rule.x<0.?0.:smoothstep(rule.y-band,rule.y+band,x);
}
vec3 rockDx,rockDy;
SampleData sampleLayer(int layer,vec3 weight){
 vec3 uv=uvScale[layer];
 SampleData result=SampleData(vec4(baseTint[layer],0.),vec4(.5,.5,.5,0.));
 if(uv.z>=.5){
 vec3 coord=vec3(vWorld.x,-vWorld.z,vWorld.y);
 vec3 u=vec3(coord.yz*uv.xy,float(layer));
 vec3 v=vec3(coord.xz*uv.xy,float(layer));
 vec3 w=vec3(coord.xy*uv.xy,float(layer));
 vec4 col=vec4(0.),detail=vec4(0.);
 if(weight.x>.001){col+=textureGrad(rockTint,u,rockDx.yz*uv.xy,rockDy.yz*uv.xy)*weight.x;detail+=textureGrad(rockDetail,u,rockDx.yz*uv.xy,rockDy.yz*uv.xy)*weight.x;}
 if(weight.z>.001){col+=textureGrad(rockTint,v,rockDx.xz*uv.xy,rockDy.xz*uv.xy)*weight.z;detail+=textureGrad(rockDetail,v,rockDx.xz*uv.xy,rockDy.xz*uv.xy)*weight.z;}
 if(weight.y>.001){col+=textureGrad(rockTint,w,rockDx.xy*uv.xy,rockDy.xy*uv.xy)*weight.y;detail+=textureGrad(rockDetail,w,rockDx.xy*uv.xy,rockDy.xy*uv.xy)*weight.y;}
 result=SampleData(col,detail);
 }
 return result;
}
SampleData varyLayer(SampleData s,vec3 rule,float a,vec3 weight){
 if(a<=.001||rule.x<0.)return s;
 SampleData t=sampleLayer(int(rule.x),weight);
 return SampleData(mix(s.color,t.color,a),mix(s.detail,t.detail,a));
}
void main(){
 vec3 coord=vec3(vWorld.x,-vWorld.z,vWorld.y);
 rockDx=dFdx(coord);rockDy=dFdy(coord);
 #include <clipping_planes_fragment>
 vec3 n=normalize(vField);
 vec3 weight=n*n;weight*=weight;weight/=max(.00001,dot(weight,vec3(1.)));
 int base=vMaterial*7;
 vec3 side=rules[base],alt=rules[base+1],slope=n.y>0.?rules[base+2]:rules[base+3];
 vec3 variant=n.y>0.?rules[base+4]:rules[base+5],edge=rules[base+6];
 float noise=.5;
 if(alt.x>=0.||variant.x>=0.)noise=noise3(vWorld*.13)*.72+noise3(vWorld*.39)*.28;
 SampleData s=sampleLayer(int(side.x),weight);
 s=varyLayer(s,alt,gate(alt,noise),weight);
 float tilt=1.-abs(n.y);
 if(slope.x>=0.){
  float a=1.-gate(slope,tilt);
  s=varyLayer(s,slope,a,weight);
  s=varyLayer(s,variant,a*gate(variant,noise),weight);
 }
 if(edge.x>=0.)s=varyLayer(s,edge,1.-gate(edge,abs(tilt-.45)*2.),weight);
 vec2 slopeXY=(s.detail.rg-.5)*1.2;
 vec3 bump=weight.x*vec3(0.,slopeXY.y,-slopeXY.x)+weight.y*vec3(slopeXY.x,0.,-slopeXY.y)+
           weight.z*vec3(slopeXY.x,slopeXY.y,0.);
 n=normalize(n+bump-n*dot(n,bump));
 float diffuse=max(0.,dot(n,lightDirection));
 float indirect=.55+.12*n.y;
 vec3 eye=isOrthographic?vec3(0.,1.,0.):normalize(cameraPosition-vWorld);
 float gloss=s.detail.w*pow(max(0.,dot(n,normalize(eye+lightDirection))),22.);
 vec3 lighting=vec3(.9,.97,1.05)*indirect+vec3(1.,.95,.84)*diffuse*.59;
 vec3 tint=pow(max(vec3(0.),s.color.rgb),vec3(2.2));
 if(slScene[0].w>.5){
  float angle=max(0.,dot(n,slScene[0].xyz));
  lighting=slScene[2].rgb*(1.8+.46*n.y)+slScene[3].rgb*angle;
  gloss=s.detail.w*pow(max(0.,dot(n,normalize(eye+slScene[0].xyz))),22.)*slScene[1].g;
 }
 lighting+=surfaceLamps(vWorld,n);
 vec3 color=tint*(lighting*(.82+.32*s.detail.b)+2.4*s.color.a)+.13*gloss;
 gl_FragColor=vec4(color,1.);
 #include <colorspace_fragment>
}`;

export class VoxelMaterial {
 constructor(T,spec,used,water=null){
  this.surfaceLights=makeSurfaceLights();this.skyLight=new Float32Array(16);
  this.spec=spec;this.ready=0;this.failed=0;
  const layers=spec?.Layers??[],names=spec?.Materials??[];
  const width=spec?.Width??1,depth=Math.max(1,layers.length);
  if(spec&&(width!==512||depth>32||!layers.length||names.length!==8))throw Error('Unsupported voxel textures');
  const array=()=>{
   const texture=new T.DataArrayTexture(new Uint8Array(width*width*depth*4),width,width,depth);
   texture.wrapS=texture.wrapT=T.RepeatWrapping;
   texture.magFilter=T.LinearFilter;texture.minFilter=T.LinearMipmapLinearFilter;
   texture.generateMipmaps=true;texture.needsUpdate=true;
   return texture;
  };
  this.colors=array();this.details=array();
  const scale=[],tints=[],rules=[];
  for(let i=0;i<32;i++){
   scale.push(new T.Vector3(...(layers[i]?.Scale||[1,1]),0));
   tints.push(new T.Vector3(...(layers[i]?.Tint||[.34,.36,.39])));
  }
  const wanted=new Set(),extras=new Set();
  for(let i=0;i<8;i++){
   const m=names[i];
   if(m&&used.has(i))wanted.add(m.Side);
   const row=[[m?.Side??0,0,0],m?.Noise,m?.Floor,m?.Ceiling,m?.FloorAlt,m?.CeilingAlt,m?.Edge];
   for(const item of row){
    const rule=new T.Vector3(...(item||[-1,0,0]));
    if(rule.x>=depth||rule.x< -1||!Number.isInteger(rule.x))throw Error('Invalid surface layer');
    if(m&&used.has(i)&&rule.x>=0)extras.add(rule.x);
    rules.push(rule);
   }
  }
  this.queue=Array.from(new Set([...wanted,...extras]));
  this.total=this.queue.length;this.scale=scale;
  this.material=new T.ShaderMaterial({name:'Installed voxel surfaces',clipping:true,
   uniforms:{slLamps:{value:this.surfaceLights},slScene:{value:this.skyLight},rockTint:{value:this.colors},rockDetail:{value:this.details},uvScale:{value:scale},baseTint:{value:tints},
    lightDirection:{value:new T.Vector3(-1800,3500,-2200).normalize()},rules:{value:rules}},
   vertexShader:VERTEX,fragmentShader:water?WATER_CLIP+FRAGMENT.replace(
    '#include <clipping_planes_fragment>',
    '#include <clipping_planes_fragment>\n if(slBaked&&belowWater(coord))discard;'):FRAGMENT});
  if(water){
   this.material.uniforms.slWaterColumns={value:water.texture};
   this.material.uniforms.slBaked=water.enabled;
  }
 }
 upload(i,buffer){
  if(this.disposed)return;
  const size=this.spec.Width**2*4;
  if(buffer.byteLength!==size*2)throw Error('Incomplete voxel texture');
  for(const [j,map] of [this.colors,this.details].entries()){
   map.image.data.set(new Uint8Array(buffer,j*size,size),i*size);
   map.addLayerUpdate?.(i);map.needsUpdate=true;
  }
  this.scale[i].z=1;this.material.uniformsNeedUpdate=true;this.ready++;
 }
 dispose(){
  this.disposed=true;this.colors.dispose();this.details.dispose();this.material.dispose();
 }
}
