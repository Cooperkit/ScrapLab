import {ISO,pageSample} from './voxel-data.js';

// A diagnostic section through the actual sample lattice. It never changes
// the terrain field, exposed triangles, camera clearance or floor queries.
export function surveyBounds(field){
 if(!field?.chunks.size)return null;
 let left=Infinity,right=-Infinity,top=-Infinity,bottom=Infinity;
 for(const c of field.chunks.values()){
  left=Math.min(left,c.x*16);bottom=Math.min(bottom,c.y*16);
  right=Math.max(right,(c.x+1)*16);top=Math.max(top,(c.y+1)*16);
 }
 const width=right-left+2,height=top-bottom+2;
 if(width>4096||height>4096||width*height>2097152)return null;
 return {left,bottom,right,top,width,height};
}

export class SurveyPlane {
 constructor(field,extent){
  this.field=field;this.extent=extent;
  this.data=new Uint8Array(extent.width*extent.height*2);
  this.weights=new Float64Array(8);
  this.bands=new Map();
  for(const c of field.chunks.values()){
   let row=this.bands.get(c.z);
   if(!row)this.bands.set(c.z,row=[]);
   row.push(c);
  }
 }
 slice(height){
  const k=Math.floor(height-.5);
  this.height=height;this.mix=height-.5-k;
  if(k===this.k)return false;
  this.k=k;
  const {left,bottom,width}=this.extent,{bytes,base}=this.field,out=this.data;
  out.fill(base);
  for(let j=0;j<2;j++){
   const z=k+j;
   for(const c of this.bands.get(z>>4)||[]){
    const begin=(1+c.x*16-left+(1+c.y*16-bottom)*width)*2+j;
    if(!c.start){
     for(let y=0;y<16;y++){
      const end=begin+y*width*2+32;
      for(let i=end-32;i<end;i+=2)out[i]=c.constant;
     }
    }else{
     for(let x=0;x<16;x++){
      let src=(x<<8)+(z&15),dst=begin+x*2;
      for(let y=0;y<16;y++,src+=16,dst+=width*2)out[dst]=pageSample(bytes,c,src);
     }
    }
   }
  }
  return true;
 }
 sample(x,y){
  const {left,bottom,right,top,width}=this.extent;
  if(!(x>=left&&x<=right&&y>=bottom&&y<=top))return null;
  const fx=x-left+.5,fy=y-bottom+.5,i=Math.floor(fx),j=Math.floor(fy),a=fx-i,b=fy-j,c=this.mix;
  // The color shader combines every solid corner. A material can
  // dominate that mixture without owning the strongest single sample.
  const weights=this.weights.fill(0);
  let density=0,best=0,index=-1;
  for(let offset=0;offset<4;offset++){
   const u=offset&1,v=offset>>1,w=(u?a:1-a)*(v?b:1-b);
   const start=2*((j+v)*width+i+u);
   for(let k=0;k<2;k++){
    const raw=this.data[start+k],d=raw&31,share=d*w*(k?c:1-c);
    density+=share;
    if(d>=16){
     weights[raw>>5]+=share;
     if(share>best){index=raw>>5;best=share}
    }
   }
  }
  // Preserve the old single-corner choice when it shares first place.
  if(index<0)return {density,index,solid:false,blend:0,tied:false};
  best=weights[index];
  let total=0,tied=false;
  for(let id=0;id<weights.length;id++){
   total+=weights[id];
   if(weights[id]>best){best=weights[id];index=id;tied=false}
   else if(id!==index&&weights[id]===best)tied=true;
  }
  return {density,index,solid:density>=ISO,blend:best/total,tied};
 }
 mixLabel(x,y,spec){
  // Recompute for the inspected point. A cursor read between the ray
  // and selection can already have reused the eight scratch entries.
  const sample=this.sample(x,y);
  if(!sample?.solid||sample.blend>=1)return '';
  const entries=[];
  let total=0;
  this.weights.forEach((weight,id)=>{
   if(weight>0){entries.push({weight,id});total+=weight}
  });
  entries.sort((a,b)=>b.weight-a.weight||
   Number(b.id===sample.index)-Number(a.id===sample.index)||a.id-b.id);
  return entries.map(({weight,id})=>{
   const share=100*weight/total;
   return materialLabel(spec,id)+' '+(share<.05?'<0.1':share>=99.95?'>99.9':Number(share.toFixed(1)))+'%';
  }).join(' · ');
 }
}

const vertexShader=`
 varying vec2 vGrid;
 void main(){
  vGrid=uv;
  gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);
 }
`;
const fragmentShader=`
 uniform highp sampler2D levels;
 uniform vec3 strata[8];
 uniform float vertical;
 varying vec2 vGrid;
 void main(){
  vec2 xy=vGrid*(vec2(textureSize(levels,0))-2.)+.5;
  vec2 f=fract(xy);
  ivec2 a=ivec2(floor(xy));
  float density=0.,total=0.;
  vec3 tint=vec3(0.);
  for(int n=0;n<4;n++){
   ivec2 corner=ivec2(n&1,n>>1);
   vec2 r=mix(1.-f,f,vec2(corner));
   ivec2 raw=ivec2(texelFetch(levels,a+corner,0).rg*255.+.5);
   for(int j=0;j<2;j++){
    int d=raw[j]&31;
    float share=float(d)*r.x*r.y*(j==0?1.-vertical:vertical);
    density+=share;
    if(d>=16){tint+=share*strata[raw[j]>>5];total+=share;}
   }
  }
  float line=max(1.e-4,fwidth(density));
  // Keep the hatch legible over the full range of map scales.
  float hatch=abs(fract((gl_FragCoord.x+gl_FragCoord.y)*.1)-.5);
  float band=1.-smoothstep(.02,.13,hatch);
  if(density<15.5)discard;
  float rim=1.-smoothstep(.25,1.7,(density-15.5)/line);
  tint*= (.955+.31*band)/max(.001,total);
  gl_FragColor=vec4(mix(tint,vec3(.11,.39,.46),rim*.78),1.);
  #include <colorspace_fragment>
 }
`;

export function materialLabel(spec,id){
 const name=spec?.Materials?.[id]?.Name;
 if(!name)return 'Material '+id;
 return name.replaceAll('_',' ').replace(/([a-z])([A-Z0-9])/g,'$1 $2')
  .replace(/\bMininghub\b/g,'Mining Hub').replace(/\bCanyonrock\b/g,'Canyon Rock')
  .replace(/\bCanyonrubble\b/g,'Canyon Rubble').replace(/\bOrerich\b/g,'Ore-rich');
}

export class VoxelSurvey {
 constructor(T,surface){
  const {left,right,bottom,top,width,height}=surface.extent;
  this.band=new SurveyPlane(surface.field,surface.extent);
  this.surface=surface;
  this.texture=new T.DataTexture(this.band.data,width,height,T.RGFormat,T.UnsignedByteType);
  this.texture.generateMipmaps=false;this.texture.unpackAlignment=1;
  const spec=surface.paint.spec;
  const strata=Array.from({length:8},(_,i)=>{
   const m=spec?.Materials?.[i],base=spec?.Layers?.[m?.Side]?.Tint||[.46,.45,.44];
   const c=new T.Color().setRGB(...base).convertSRGBToLinear();
   c.multiplyScalar(m?.Hard ? .14 : .43);
   return c.add(new T.Color(.005,.011,.015));
  });
  const material=new T.ShaderMaterial({name:'Solid rock at survey height',
   uniforms:{levels:{value:this.texture},vertical:{value:0},strata:{value:strata}},
   vertexShader,fragmentShader,toneMapped:false});
  const mesh=this.mesh=new T.Mesh(new T.PlaneGeometry(right-left,top-bottom),material);
  mesh.rotation.x=-Math.PI/2;
  mesh.position.set((left+right)*.5,0,-(bottom+top)*.5);
  mesh.name='Voxel survey section';
  surface.group.parent.add(mesh);
 }
 move(height){
  const mesh=this.mesh,field=this.band.field;
  mesh.visible=height>=field.min&&height<=field.max;
  if(!mesh.visible)return;
  mesh.position.y=height;
  if(this.band.slice(height))this.texture.needsUpdate=true;
  mesh.material.uniforms.vertical.value=this.band.mix;
  mesh.material.uniformsNeedUpdate=true;
 }
 intersect(ray){
  if(!this.mesh.visible||ray.direction.y>=-1e-8)return null;
  const distance=(this.band.height-ray.origin.y)/ray.direction.y;
  if(distance<0)return null;
  const point=ray.at(distance,this.mesh.position.clone()),sample=this.band.sample(point.x,-point.z);
  return sample?.solid?{point,distance,object:this.mesh,survey:sample}:null;
 }
 dispose(){
  this.mesh.removeFromParent();this.mesh.material.dispose();this.mesh.geometry.dispose();
  this.texture.dispose();
 }
}
