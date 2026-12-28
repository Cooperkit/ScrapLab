// A mathematical occlusion proof, never a centre-ray guess. The region
// at any positive depth is a convex slice of the padded sample frustum.
// Every triangle within an aligned range is bounded by its vertex heights.
function side(a,x0,x1,y0,y1,bottom,top){
 let above=true,below=true;
 for(let y=y0;y<=y1;y++)for(let i=(y*33+x0)*3+1,end=i+(x1-x0)*3;i<=end;i+=3){
  above=above&&bottom>a[i];
  below=below&&top<a[i];
  if(!above&&!below)return 0;
 }
 return above?1:below?-1:0;
}

function shown(o){
 for(let p=o;p;p=p.parent)if(!p.visible)return false;
 return true;
}

function grid(t,camera,x,y,identity){
 const key=x+','+y,cell=t.closeMeshes.get(key),m=cell?.mesh;
 if(!m||cell.lakeCell||m.parent!==t.closeSurface||!m.visible||!m.layers.test(camera.layers)||
    !m.matrixWorld.equals(identity)||m.userData.cellKey!==key||!m.userData.closeTerrain)return;
 const g=m.geometry,a=g.attributes.position,u=m.material;
 if(!u?.userData.scraplabCloseTerrain||!u.visible||u.transparent||!u.depthTest||!u.depthWrite||
    u.alphaTest>0||u.clippingPlanes?.length||u.polygonOffset||u.wireframe||u.side!==0||
    !t.closeGeometryMetadata.has(g)||g.drawRange.start!==0||g.drawRange.count<6144||
    g.index?.count!==6144||g.index.version||g.attributes.scraplabLakeCell?.version||a.count!==1089||a.itemSize!==3||a.version)return;
 return a.array;
}

// Camera axes are orthonormal and sheets have no vertex displacement.
// Depth here is -view.z (= clip.w). The plane holder contains the
// x, y and elevation intervals, scaled by this same depth.
// Subregions touching a seam need complete neighbouring grids with
// identical height samples on the shared edge. Checking whole edges
// allows the result to be cached for all strips tested in this call.
function neighbours(state,x,y,d){
 let a=state.get(x,y),b=state.get(x+(d===1?0:1),y+(d===1?1:0));
 if(!a||!b)return false;
 for(let j=0;j<33;j++){
  if(d===1?a[(32*33+j)*3+1]!==b[j*3+1]:a[(j*33+32)*3+1]!==b[j*99+1])return false;
 }
 return true;
}
function region(state,l,r,b,u,floor,ceiling,check=false){
 let flag=0;
 const ix=Math.floor(l/64),iy=Math.floor(b/64),ex=Math.floor(r/64),ey=Math.floor(u/64);
 if(ex-ix>1||ey-iy>1)return 0;
 for(let x=ix;x<=ex;x++)for(let y=iy;y<=ey;y++){
  const a=state.get(x,y);
  if(!a)return 0;
  if(check){
   if(y>iy&&!neighbours(state,x,y-1,1))return 0;
   if(x>ix&&!neighbours(state,x-1,y,2))return 0;
  }else{
   const f=side(a,Math.max(0,Math.floor((l-x*64)*.5)),Math.min(32,Math.ceil((r-x*64)*.5)),
    Math.max(0,Math.floor((b-y*64)*.5)),Math.min(32,Math.ceil((u-y*64)*.5)),floor,ceiling);
   if(!f||flag&&f!==flag)return 0;
   flag=f;
  }
 }
 return check?1:flag;
}

function proveStrip(t,camera,clip,l,r,b,u,limit){
 const m=camera.matrixWorld.elements;
 const x=((l+r)*.5+clip[8])/clip[0],y=((b+u)*.5+clip[9])/clip[5];
 const dx=(r-l)*.5/clip[0],dy=(u-b)*.5/clip[5];
 const rx=m[0]*x+m[4]*y-m[8],ry=m[10]-m[2]*x-m[6]*y,rz=m[1]*x+m[5]*y-m[9];
 const ex=Math.abs(m[0]*dx)+Math.abs(m[4]*dy),ey=Math.abs(m[2]*dx)+Math.abs(m[6]*dy),ez=Math.abs(m[1]*dx)+Math.abs(m[5]*dy);
 let al,ar,ab,au;
 for(let d=limit;d>camera.near+.5;d-=Math.max(1.4,d*.023)){
  const px=m[12]+d*rx,py=-m[14]+d*ry,pz=m[13]+d*rz;
  const w=d*ex+.06,h=d*ey+.06,offset=d*ez+.12;
  t.samples+=1;
  if(t.samples>5500)return false;
  const flag=region(t,px-w,px+w,py-h,py+h,pz-offset,pz+offset);
  if(flag<0){al=px-w;ar=px+w;ab=py-h;au=py+h}
  if(flag>0&&al!=null&&region(t,Math.min(al,px-w),Math.max(ar,px+w),Math.min(ab,py-h),Math.max(au,py+h),0,0,true))return true;
 }
 return false;
}

function scope(t,camera,identity){
 const cache=new Map();
 return {remaining:224,samples:0,get(x,y){
  if(Math.abs(x)>32767||Math.abs(y)>32767)return null;
  const i=x*65536+y;
  let v=cache.get(i);
  if(v===undefined){v=grid(t,camera,x,y,identity)||null;cache.set(i,v)}
  return v;
 }};
}

export function behindTerrain(t,camera,box,identity){
 if(!camera?.isPerspectiveCamera||!box?.any||!(box.nearest>8)||!Number.isFinite(box.nearest)||
    !t?.closeActive||t.indoor||!t.closeMeshes?.size||!t.closeGeometryMetadata||
    !t.closeSurface||!shown(t.closeSurface)||!t.closeSurface.matrixWorld.equals(identity)||
    !camera.matrixWorldInverse||camera.scale?.x!==1||camera.scale?.y!==1||camera.scale?.z!==1||
    t.mode!=='GAME MAP'||camera.reversedDepth)return false;
 const p=camera.projectionMatrix.elements;
 if(p[11]!==-1||p[15]||p[1]||p[3]||p[4]||p[7]||p[12]||p[13]||p[0]<=0||p[5]<=0)return false;
 if(!(box.top>box.bottom&&box.right>box.left)||box.top-box.bottom>.32)return false;
 // Only certify a complete, clipped footprint. An overflow or a missing
 // polygon keeps the normal capture, even if the rectangle appears hidden.
 if(!box.vertices||!box.polyCount)return false;
 const state=scope(t,camera,identity),a=box.vertices;
 for(let i=0,o=0;i<box.polyCount;i++){
  const n=box.sizes[i];
  if(n<3)return false;
  for(let k=1;k<n-1;k++){
   const j=o+k*3;
   if(!checkTriangle(state,camera,p,a[o],a[o+1],a[o+2],a[j],a[j+1],a[j+2],a[j+3],a[j+4],a[j+5],12))return false;
  }
  o+=n*3;
 }
 return true;
}

// The camera range of a plane varies substantially near the horizon.
// 1/depth interpolates linearly over its projected triangles. Split along
// the longest edge, biasing the vertical axis where height varies fastest.
// A strip which fails the proof at any limit keeps the unmodified pass.
function checkTriangle(t,cam,clip,x,y,z,a,b,c,u,v,w,level){
 if(--t.remaining<0||t.samples>=5500)return false;
 const left=Math.min(x,a,u),right=Math.max(x,a,u),lo=Math.min(y,b,v),hi=Math.max(y,b,v);
 const depth=Math.min(1/Math.max(z,c,w)-.5,cam.far-1,256);
 if(proveStrip(t,cam,clip,left-.002,right+.002,lo-.002,hi+.002,depth))return true;
 const ab=Math.abs(x-a)+3*Math.abs(y-b),bc=Math.abs(a-u)+3*Math.abs(b-v),ca=Math.abs(u-x)+3*Math.abs(v-y);
 if(level===0||Math.max(ab,bc,ca)<.02)return false;
 if(bc>ab&&bc>=ca)return divide(t,cam,clip,a,b,c,u,v,w,x,y,z,level-1);
 if(ca>ab)return divide(t,cam,clip,u,v,w,x,y,z,a,b,c,level-1);
 return divide(t,cam,clip,x,y,z,a,b,c,u,v,w,level-1);
}
function divide(t,cam,clip,x,y,z,a,b,c,u,v,w,level){
 const mx=(x+a)/2,my=(y+b)/2,mz=(z+c)/2;
 return checkTriangle(t,cam,clip,x,y,z,u,v,w,mx,my,mz,level)&&
        checkTriangle(t,cam,clip,a,b,c,u,v,w,mx,my,mz,level);
}
