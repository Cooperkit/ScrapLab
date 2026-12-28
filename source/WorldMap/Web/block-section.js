// A section through a filled box is another box when one local axis is
// vertical. Keep the original matrices for physical bounds, labels, and
// uncut passes. The GPU adjusts only the corners of the visible volume.
// The ray test uses the same intersection on its scratch matrix.
function horizontal(planes){
 if(planes?.length!==2)return false;
 const a=planes[0].normal,b=planes[1].normal;
 return a.y===-1&&!a.x&&!a.z&&b.y===1&&!b.x&&!b.z&&
  planes[0].constant>-planes[1].constant;
}

// Test the exact Float32 transform used by the draw and the picking ray.
// Use the same predicate before grouping and when admitting the final mesh.
export function canSectionBlock(a,i=0){
 // The matrices are static local grid transforms. Allow ordinary
 // quaternion roundoff on quarter turns. Reject tilted or sheared boxes.
 const x=Math.abs(a[i+1]),y=Math.abs(a[i+5]),z=Math.abs(a[i+9]);
 const m=Math.max(x,y,z),j=i+(m===y?4:m===z?8:0);
 if(!(m>.00001&&x+y+z-m<.000001&&Math.abs(a[j])+Math.abs(a[j+2])<.000001))return false;
 // A reflected instance reverses the face winding on the GPU.
 const det=a[i]*(a[i+5]*a[i+10]-a[i+9]*a[i+6])-
   a[i+4]*(a[i+1]*a[i+10]-a[i+9]*a[i+2])+a[i+8]*(a[i+1]*a[i+6]-a[i+5]*a[i+2]);
 return det>0&&Number.isFinite(det);
}

function verticalBoxes(mesh){
 const a=mesh.instanceMatrix.array;
 for(let i=0,end=mesh.count*16;i<end;i+=16)if(!canSectionBlock(a,i))return false;
 return true;
}

export function installBlockSection(T,mesh,planes){
 const m=mesh.material;
 if(!horizontal(planes)||!mesh.userData.assetBlockGridUv||mesh.userData.assetParametricWedge||
    !m.map||m.transparent||m.alphaTest||!m.depthWrite||m.userData.scraplabRenderMode!=='OPAQUE'||
    !verticalBoxes(mesh))return false;
 m.side=T.FrontSide;
 mesh.scraplabBoxPlanes=planes;
 m.scraplabBoxPlanes=planes;
 return true;
}

export function sectionBlockMatrix(matrix,planes){
 if(!horizontal(planes))return true;
 const a=matrix.elements,y=a[13];
 let j=5;
 if(Math.abs(a[1])>Math.abs(a[j]))j=1;
 if(Math.abs(a[9])>Math.abs(a[j]))j=9;
 const half=Math.abs(a[j])*.5;
 const low=Math.max(y-half,-planes[1].constant),high=Math.min(y+half,planes[0].constant);
 if(high<=low)return false;
 if(low>y-half||high<y+half){
  a[13]=(low+high)*.5;
  a[j]=a[j]<0?low-high:high-low;
 }
 return true;
}

// Apply after the shared block UV shader. Preserve the grid phase at the
// remaining side vertices. The cap keeps the original face's whole UV span.
export function sectionBlockShader(shader,material){
 // Three sets clippingPlanes during each world pass. An offscreen pass
 // with its own planes must still use the ordinary clipping path.
 const pair=new Float32Array(2);
 shader.uniforms.scraplabBoxBand={get value(){
  const p=material.clippingPlanes;
  if(p===material.scraplabBoxPlanes&&horizontal(p)){
   pair[0]=-p[1].constant;pair[1]=p[0].constant;
  }else pair[0]=pair[1]=0;
  return pair;
 }};
 const decl='uniform vec2 scraplabBoxBand;\n';
 shader.vertexShader=shader.vertexShader
  .replace('#include <common>',decl+'#include <common>')
  .replace('#include <uv_vertex>',`#include <uv_vertex>
vec3 scraplabBoxShift = vec3( 0.0 );
vec2 scraplabFaceUv = uv;
#if defined( USE_INSTANCING ) && NUM_CLIPPING_PLANES == 2
if ( scraplabBoxBand.y > scraplabBoxBand.x ) {
 vec3 axis = vec3( instanceMatrix[0].y, instanceMatrix[1].y, instanceMatrix[2].y );
 float cy = instanceMatrix[3].y;
 float halfHeight = max( abs( axis.x ), max( abs( axis.y ), abs( axis.z ) ) ) * 0.5;
 float lo = max( cy - halfHeight, scraplabBoxBand.x );
 float hi = min( cy + halfHeight, scraplabBoxBand.y );
 if ( hi <= lo ) {
  // No volume. Collapse every triangle, including faces exactly on a cut.
  scraplabBoxShift = -position;
 } else if ( hi < cy + halfHeight || lo > cy - halfHeight ) {
  float y = cy + dot( axis, position );
  vec3 d = axis * ( ( clamp( y, lo, hi ) - y ) / dot( axis, axis ) );
  scraplabBoxShift = d;
  if ( abs( normal.x ) > 0.5 ) scraplabFaceUv += vec2( -normal.x * d.z, d.y );
  else if ( abs( normal.y ) > 0.5 ) scraplabFaceUv += vec2( d.x, -normal.y * d.z );
  else scraplabFaceUv += vec2( normal.z * d.x, d.y );
 }
}
#endif`)
  .replace('uv * scraplabSpan','scraplabFaceUv * scraplabSpan')
  .replace('#include <begin_vertex>','#include <begin_vertex>\ntransformed += scraplabBoxShift;');
 // The clipped vertices already form a closed box. A second fragment
 // clip on the exact cap plane can discard pixels through rounding.
 shader.fragmentShader=shader.fragmentShader.replace('#include <common>',decl+'#include <common>')
  .replace('#include <clipping_planes_fragment>',`
#if NUM_CLIPPING_PLANES == 2
if ( scraplabBoxBand.y <= scraplabBoxBand.x ) {
 #include <clipping_planes_fragment>
}
#else
 #include <clipping_planes_fragment>
#endif`);
}
