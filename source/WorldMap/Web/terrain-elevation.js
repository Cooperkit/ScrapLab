// See TerrainElevation.cs and the installed terrain_overworld.lua. Patches
// span cell centres. Road bits constrain the tangent along one or both axes.
// Pack three horizontal cubics and the two Y control blends per patch.
function curve(p,i,a,b,c,d){
 p[i]=a;p[i+1]=3*(b-a);p[i+2]=3*(a-2*b+c);p[i+3]=d-a+3*(b-c);
}
function flatX(c){return (c.flags&0xa00)?1:0}
function flatY(c){return (c.flags&0x500)?1:0}
function centre(c){
 const q=c.corners;
 return (q.sw.elevation+q.nw.elevation+q.se.elevation+q.ne.elevation)*.25;
}
function mid(p,i,left,right){
 const a=centre(left),d=centre(right),edge=(left.corners.se.elevation+left.corners.ne.elevation)*.5;
 curve(p,i,a,flatX(left)?a:edge,flatX(right)?d:edge,d);
}
export function lightingCornerGrid(cells){
 if(!cells.length)return null;
 let minX=Infinity,minY=Infinity,maxX=-Infinity,maxY=-Infinity;
 for(const c of cells){
  minX=Math.min(minX,c.x);minY=Math.min(minY,c.y);maxX=Math.max(maxX,c.x+1);maxY=Math.max(maxY,c.y+1);
 }
 const columns=maxX-minX+1,rows=maxY-minY+1,width=columns-1,height=rows-1;
 if(width>2048||height>2048||width*height>262144)throw new Error('Terrain elevation field is too large.');
 const values=new Float64Array(columns*rows),counts=new Uint8Array(values.length);
 const source=new Array(width*height),patches=new Float64Array(values.length*16);
 for(const c of cells){
  source[(c.y-minY)*width+c.x-minX]=c;
  for(const [name,dx,dy] of corners){
   const i=(c.y+dy-minY)*columns+c.x+dx-minX;
   values[i]+=c.corners[name].elevation;counts[i]++;
  }
 }
 for(let i=0;i<values.length;i++)if(counts[i])values[i]/=counts[i];
 for(let y=0;y<rows;y++)for(let x=0;x<columns;x++){
  const left=Math.max(0,x-1),right=Math.min(width-1,x),below=Math.max(0,y-1)*width,above=Math.min(height-1,y)*width;
  let a=source[below+left],b=source[below+right],c=source[above+left],d=source[above+right];
  const fallback=a||b||c||d;
  if(!fallback)continue;
  a||=fallback;b||=fallback;c||=fallback;d||=fallback;
  const i=(y*columns+x)*16,l=(a.corners.nw.elevation+a.corners.ne.elevation)*.5;
  const r=(b.corners.nw.elevation+b.corners.ne.elevation)*.5,e=a.corners.ne.elevation;
  mid(patches,i,a,b);
  curve(patches,i+4,l,e+(l-e)*(flatX(a)+flatX(c))*.5,e+(r-e)*(flatX(b)+flatX(d))*.5,r);
  mid(patches,i+8,c,d);
  patches[i+12]=flatY(a);patches[i+13]=flatY(b)-flatY(a);
  patches[i+14]=flatY(c);patches[i+15]=flatY(d)-flatY(c);
 }
 return{minX,minY,maxX,maxY,columns,rows,values,counts,patches};
}
const corners=[['sw',0,0],['se',1,0],['nw',0,1],['ne',1,1]];
function at(p,i,t){return p[i]+t*(p[i+1]+t*(p[i+2]+t*p[i+3]))}
export function smoothLightingElevation(grid,x,y,fallback=0){
 if(!grid)return fallback;
 const gx=Math.max(0,Math.min(grid.columns-1,x/64-grid.minX))+.5;
 const gy=Math.max(0,Math.min(grid.rows-1,y/64-grid.minY))+.5;
 const ix=Math.floor(gx),iy=Math.floor(gy),t=gx-ix,u=gy-iy,w=1-u;
 const i=(iy*grid.columns+ix)*16,p=grid.patches;
 const a=at(p,i,t),edge=at(p,i+4,t),d=at(p,i+8,t);
 const b=edge+(a-edge)*(p[i+12]+p[i+13]*t);
 const c=edge+(d-edge)*(p[i+14]+p[i+15]*t);
 return w*w*(w*a+3*u*b)+u*u*(3*w*c+u*d);
}
