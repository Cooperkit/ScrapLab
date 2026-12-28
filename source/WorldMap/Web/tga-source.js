// The game's large true-color textures are mostly RLE. Fuse packet decode,
// BGR conversion and GPU row orientation in a single output allocation.
// Indexed, grey, 16-bit and right-origin images keep the full Three loader.
const littleEndian=new Uint8Array(new Uint32Array([1]).buffer)[0]===1;
export function decodeTrueColor(data,mask,canvas=false,gloss=false){
 const rle=data[2]===10,size=data[16]>>3;
 if(!littleEndian||(!rle&&data[2]!==2)||data[1]!==0||(data[16]!==24&&data[16]!==32)||(data[17]&16))return null;
 const width=data[12]|data[13]<<8,height=data[14]|data[15]<<8,total=width*height;
 let offset=18+data[0];
 if(!total||offset>=data.length||(!rle&&data.length-offset<total*size))return null;
 // Even a solid RLE image must contain at least one packet per 128 pixels.
 if(rle&&data.length-offset<Math.ceil(total/128)*(1+size))throw Error('Truncated TGA image');
 const words=gloss?new Uint16Array(total):new Uint32Array(total),rowsDown=!!(data[17]&32)!==canvas;
 let x=0,row=rowsDown?total-width:0,left=total;
 while(left>0){
  const packet=rle?data[offset++]:0,repeat=(packet&128)!==0;
  let count=rle?(packet&127)+1:left;
  if(count>left||offset+(repeat?1:count)*size>data.length)throw Error('Invalid TGA packet');
  left-=count;
  let color=0;
  if(repeat){
   const red=data[offset+2],green=mask?red:data[offset+1];
   color=gloss?green|(data[offset]<<8):red|(green<<8)|(data[offset]<<16)|((size===4?data[offset+3]:255)<<24);
   offset+=size;
  }
  // Packs can cross scanlines, including when the image has a top origin.
  while(count){
   const span=Math.min(count,width-x),start=row+x,end=start+span;
   if(repeat){
    if(span>=16)words.fill(color,start,end);
    else for(let i=start;i<end;i++)words[i]=color;
   }else if(gloss){
    for(let i=start;i<end;i++,offset+=size)words[i]=data[offset+1]|(data[offset]<<8);
   }else if(size===4){
    for(let i=start;i<end;i++,offset+=4){
     const red=data[offset+2];
     words[i]=red|((mask?red:data[offset+1])<<8)|(data[offset]<<16)|(data[offset+3]<<24);
    }
   }else{
    for(let i=start;i<end;i++,offset+=3){
     const red=data[offset+2];
     words[i]=red|((mask?red:data[offset+1])<<8)|(data[offset]<<16)|0xff000000;
    }
   }
   count-=span;x+=span;
   if(x===width){x=0;row+=rowsDown?-width:width}
  }
 }
 return {data:new Uint8Array(words.buffer),width,height,flipY:canvas,nativeRows:!canvas,
  generateMipmaps:true,redMask:mask,gloss}
}

// Only Low interiors ask for these worker-generated mip levels. Average
// color in linear light. Normal maps, ASG channels and alpha are linear data.
// Decode directly down to the target level so no intermediate images survive.
let srgbIn,srgbOut;
function prepareColorTables(){
 srgbIn=new Float64Array(256);srgbOut=new Uint8Array(65536);
 for(let i=0;i<256;i++){
  const x=i/255;
  srgbIn[i]=(x<=.04045?x/12.92:((x+.055)/1.055)**2.4)*65535;
 }
 for(let i=0;i<=65535;i++){
  const x=i/65535;
  srgbOut[i]=Math.round(255*(x<=.0031308?12.92*x:1.055*x**(1/2.4)-.055));
 }
}
export function compactInteriorImage(image,srgb=false){
 const {width:w,height:h,data}=image;
 if(!(data instanceof Uint8Array)||Math.max(w,h)<=256||!(w>0&&h>0))return image;
 const channels=data.length/(w*h);
 if(channels!==4&&channels!==2)return image;
 let width=w,height=h;
 while(Math.max(width,height)>256){
  width=Math.max(1,width>>1);height=Math.max(1,height>>1);
 }
 const pixels=new Uint8Array(width*height*channels);
 if(srgb&&!srgbIn)prepareColorTables();
 let at=0;
 for(let y=0;y<height;y++){
  const y0=Math.floor(y*h/height),y1=Math.floor((y+1)*h/height);
  for(let x=0;x<width;x++){
   const x0=Math.floor(x*w/width),x1=Math.floor((x+1)*w/width);
   const divisor=(x1-x0)*(y1-y0);
   let r=0,g=0,b=0,a=0;
   if(channels===2){
    for(let v=y0;v<y1;v++){
     const end=(v*w+x1)*2;
     for(let i=(v*w+x0)*2;i<end;i+=2){r+=data[i];g+=data[i+1]}
    }
    pixels[at++]=Math.round(r/divisor);pixels[at++]=Math.round(g/divisor);
    continue;
   }
   for(let v=y0;v<y1;v++){
    const end=(v*w+x1)*4;
    if(srgb)for(let i=(v*w+x0)*4;i<end;i+=4){
     r+=srgbIn[data[i]];g+=srgbIn[data[i+1]];b+=srgbIn[data[i+2]];a+=data[i+3];
    }
    else for(let i=(v*w+x0)*4;i<end;i+=4){
     r+=data[i];g+=data[i+1];b+=data[i+2];a+=data[i+3];
    }
   }
   pixels[at++]=srgb?srgbOut[Math.round(r/divisor)]:Math.round(r/divisor);
   pixels[at++]=srgb?srgbOut[Math.round(g/divisor)]:Math.round(g/divisor);
   pixels[at++]=srgb?srgbOut[Math.round(b/divisor)]:Math.round(b/divisor);
   pixels[at++]=Math.round(a/divisor);
  }
 }
 // The original RLE stream describes the full image and cannot be reused
 // to restore a smaller one after WebGL context loss.
 return {...image,data:pixels,width,height,packets:null};
}

// The lighting-only path reads .rg. WebGL's missing green component is
// zero on RED textures, even through filtering and the mip chain. Prove
// the entire channel is zero. A single painted gloss texel must survive.
export function compactZeroGloss(image){
 if(!image?.gloss||image.singleGloss||!image.nativeRows)return image;
 const {data,width,height}=image;
 if(!(data instanceof Uint8Array)||data.length!==2*width*height||data.length<8192)return image;
 for(let i=1;i<data.length;i+=2)if(data[i]!==0)return image;
 const values=new Uint8Array(width*height);
 for(let i=0;i<values.length;i++)values[i]=data[i*2];
 image.data=values;image.singleGloss=true;
 return image;
}

// Only worker-owned, immutable installed true-color files enter this path.
// Keep the original RLE stream after upload. The renderer gets all unmodified
// rows for the first upload and for reinstatement after WebGL context loss.
// Procedural, animated, dynamic, fallback and canvas textures stay ordinary.
const images=new WeakMap();
export function keepNativePackets(decoded,bytes){
 if(decoded&&decoded.data.byteLength>=256*1024&&bytes[2]===10&&
     bytes.byteLength<decoded.data.byteLength*.84&&bytes.byteLength===bytes.buffer.byteLength){
  decoded.packets=bytes;
  return true;
 }
 return false;
}
export function nativeBacking(image){
 return image&&images.get(image);
}
function pin(image,pixels){
 // A subsequent read may be followed by a write. From then on the caller
 // owns a normal mutable image and its values must survive every upload.
 Object.defineProperty(image,'data',{configurable:true,enumerable:true,writable:true,value:pixels});
 images.delete(image);
 return pixels;
}
function restore(){
 const record=images.get(this);
 const decoded=decodeTrueColor(record.packets,record.mask,false,record.gloss);
 const pixels=(record.single?compactZeroGloss(decoded):decoded)?.data;
 if(!pixels||pixels.byteLength!==record.bytes)throw Error('Installed texture backing could not be restored');
 return pin(this,pixels);
}
function afterUpload(texture){
 const image=texture.image,record=images.get(image);
 if(!record||record.released)return;
 // Never apply a packet stream to a subsequently edited source, replaced
 // pixel array or alternate mip layout. Owners flag edits through needsUpdate.
 if(record.source!==texture.source||record.version!==texture.source.version||
    image.width!==record.width||image.height!==record.height||image.data!==record.pixels||
    texture.updateRanges?.length||texture.mipmaps?.length){
  images.delete(image);return;
 }
 Object.defineProperty(image,'data',{configurable:true,enumerable:true,get:restore,set(value){pin(this,value)}});
 record.pixels=null;record.released=true;
}
export function bindNativeView(texture){
 if(nativeBacking(texture.image)&&!texture.onUpdate)texture.onUpdate=afterUpload;
 return texture;
}
export function installNativeBacking(texture,decoded,cutout){
 if(!decoded.packets||!decoded.nativeRows||texture.onUpdate||!texture.isDataTexture||
    texture.image.data!==decoded.data||!texture.source||!Object.isExtensible(texture.image))return;
 const {packets,data,width,height}=decoded;
 images.set(texture.image,{packets,width,height,pixels:data,bytes:data.byteLength,mask:!!decoded.redMask,
  gloss:!!decoded.gloss,single:!!decoded.singleGloss,source:texture.source,version:texture.source.version,cutout,released:false});
 bindNativeView(texture);
}
export function textureStorage(resources){
 let arrays=0,packets=0,released=0,candidates=0;
 for(const r of resources.values()){
  const record=nativeBacking(r.value?.image);
  if(!record){arrays+=r.bytes||0;continue}
  candidates++;packets+=record.packets.byteLength;
  if(record.released)released++;
  else arrays+=record.bytes;
 }
 return {candidates,released,arrays,packets,retained:arrays+packets};
}
