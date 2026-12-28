// SLP1. Preserve every JSON coordinate and optional field, including nulls.
// Lengths in the string table are UTF-16 code units on both sides.
const utf8=new TextDecoder('utf-8',{fatal:true,ignoreBOM:true});
export function decodePlacementPage(buffer){
 const fail=()=>{throw Error('Invalid asset placement page')};
 if(!buffer||buffer.byteLength<24||buffer.byteLength>32*1024*1024)fail();
 const d=new DataView(buffer),end=d.getUint32(4,true),count=d.getUint32(8,true);
 if(d.getUint32(0,true)!==0x31504c53||end<12||end+8>buffer.byteLength||count>1500)fail();
 const h=d.getUint32(end,true);
 if(h>131072||end+8+h>buffer.byteLength)fail();
 const page=JSON.parse(utf8.decode(new Uint8Array(buffer,end+4,h)));
 if(!page.Success||page.SchemaVersion!==1||page.PageSize!==1500||count>page.ExpectedCount)fail();
 const size=d.getUint32(end+4+h,true),base=end+8+h;
 if(size>65535||base+size*4>buffer.byteLength)fail();
 const pool=utf8.decode(new Uint8Array(buffer,base+size*4)),table=[];
 let at=0;
 for(let i=0;i<size;i++){
  const length=d.getUint32(base+i*4,true);
  table.push(pool.slice(at,at+length));at+=length;
 }
 if(at!==pool.length)fail();
 let pos=12;
 const ushort=()=>{const value=d.getUint16(pos,true);pos+=2;return value};
 const int=()=>{const value=d.getInt32(pos,true);pos+=4;return value};
 const real=()=>{const value=d.getFloat64(pos,true);pos+=8;if(!Number.isFinite(value))fail();return value};
 const vector=()=>({X:real(),Y:real(),Z:real()});
 const text=()=>{const i=ushort();if(i===65535)return null;if(i>=size)fail();return table[i]};
 const long=()=>{const lo=d.getUint32(pos,true),hi=d.getInt32(pos+4,true);pos+=8;return lo+hi*4294967296};
 page.Placements=[];
 for(let i=0;i<count;i++){
  const m=ushort();if(m&~1023)fail();
  const p={StableId:text(),Uuid:text(),DefinitionId:text(),Name:text(),ContextName:text(),
   Family:text(),SourceKind:text(),Source:text(),Color:text(),CellX:int(),CellY:int(),DecalLayer:int(),
   SourceEntityId:long(),Position:m&2?vector():null,Rotation:m&4?{X:real(),Y:real(),Z:real(),W:real()}:null,
   Scale:m&8?vector():null,VisualOffset:m&16?vector():null,TextureGridOrigin:m&32?vector():null,
   ColorMap:null,Proxy:!!(m&1),JointLength:0,VisualWidth:0,VisualDepth:0,VisualHeight:0,
   VisualShapeCount:0,VisualExpectedShapeCount:0,VisualPublishedShapeCount:0,VisualUnresolvedShapeCount:0};
  if(m&64){
   const n=ushort(),values=Object.create(null);
   for(let j=0;j<n;j++)values[text()]=text();
   p.ColorMap=values;
  }
  if(m&128)p.JointLength=real();
  if(m&256){p.VisualWidth=real();p.VisualDepth=real();p.VisualHeight=real()}
  if(m&512){p.VisualShapeCount=int();p.VisualExpectedShapeCount=int();p.VisualPublishedShapeCount=int();p.VisualUnresolvedShapeCount=int()}
  if(pos>end)fail();
  page.Placements.push(p);
 }
 if(pos!==end)fail();
 return page;
}
