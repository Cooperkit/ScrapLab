// r185 WebGL2 full level-zero uploads. Submit bands to the driver as they
// are copied. This keeps the transfer buffer from filling up and stalling
// the renderer on one large call. Nothing can sample a partial texture.
// Leave non-native images, packed types, row transforms and subranges alone.
// ANGLE can use different rounding when it downsamples a partially
// updated non-power-of-two image. Keep the original upload in that case.
function mapBandSize(texture,width,height){
  return !texture.generateMipmaps || (!(width&(width-1)) && !(height&(height-1)));
}
function mapUploadData(gl,state,texture,image,format,type) {
  const data=image.data, width=image.width, height=image.height;
  const channels=format===gl.RGBA?4:format===gl.RG?2:format===gl.RED?1:0;
  if (!texture.userData?.scraplabNativeRows || type!==gl.UNSIGNED_BYTE ||
      !channels || texture.flipY || texture.premultiplyAlpha || texture.unpackAlignment!==1 ||
      !(data instanceof Uint8Array) || data.byteLength<8388608 || !mapBandSize(texture,width,height) ||
      data.byteLength!==width*height*channels) {
    state.texSubImage2D(gl.TEXTURE_2D,0,0,0,width,height,format,type,data);
    return;
  }
  const stride=width*channels, rows=Math.max(1,Math.floor(4194304/stride));
  for (let y=0;y<height;y+=rows) {
    const n=Math.min(rows,height-y);
    state.texSubImage2D(gl.TEXTURE_2D,0,0,y,width,n,format,type,data.subarray(y*stride,(y+n)*stride));
    gl.flush();
  }
}

// Only the synchronous call to initTexture below can adopt a completed
// handle. Three still chooses the sampler, creates/refcounts the binding,
// generates mipmaps and calls onUpdate. An existing source/sampler cache
// entry wins the race and the unclaimed allocation is discarded.
const mapStagedHandles=new WeakMap();
function mapAllocateTexture(gl,texture){
  const entry=mapStagedHandles.get(texture);
  if(!entry||entry.gl!==gl||!entry.done||entry.taken)return gl.createTexture();
  entry.taken=true;
  return entry.handle;
}

function mapStageTexture(gl,state,texture,utils,resolve,levels,maxSize) {
  if(!texture.isDataTexture || !texture.userData?.scraplabNativeRows ||
      texture.flipY || texture.premultiplyAlpha || texture.unpackAlignment!==1 ||
      texture.updateRanges.length || texture.mipmaps.length || texture.internalFormat!==null ||
      !texture.source.dataReady || texture.isDataArrayTexture || texture.isData3DTexture) return null;
  const {width,height,data}=texture.image;
  const format=utils.convert(texture.format,texture.colorSpace), type=utils.convert(texture.type);
  const channels=format===gl.RGBA?4:format===gl.RG?2:format===gl.RED?1:0;
  if(!channels || type!==gl.UNSIGNED_BYTE || width>maxSize || height>maxSize || !mapBandSize(texture,width,height) ||
      !(data instanceof Uint8Array) || data.byteLength!==width*height*channels) return null;
  const internal=resolve(null,format,type,texture.normalized,texture.colorSpace,false);
  const depth=levels(texture,texture.image), stride=width*channels;
  const source=texture.source, version=source.version;
  const target=gl.TEXTURE_2D,handle=gl.createTexture();
  if(!handle)return null;
  let row=0,closed=false;
  return {
    handle,gl,done:false,taken:false,
    valid(t){
      return !closed && t.source===source && source.version===version &&
        t.image?.data===data && t.image.width===width && t.image.height===height;
    },
    advance(limit) {
      const first=row;
      const end=Math.min(height,row+Math.max(1,Math.floor(limit/stride)));
      const band=Math.max(1,Math.floor(4194304/stride));
      state.bindTexture(target,handle,gl.TEXTURE0);
      try{
        if(!row)gl.texStorage2D(target,depth,internal,width,height);
        state.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);
        state.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,false);
        state.pixelStorei(gl.UNPACK_ALIGNMENT,1);
        state.pixelStorei(gl.UNPACK_COLORSPACE_CONVERSION_WEBGL,gl.NONE);
        for(;row<end;){
          const next=Math.min(end,row+band);
          gl.texSubImage2D(target,0,0,row,width,next-row,format,type,data.subarray(row*stride,next*stride));
          row=next;
          gl.flush();
        }
        this.done=row===height;
        return (row-first)*stride;
      }finally{state.unbindTexture()}
    },
    publish(renderer,t){
      if(!this.done||!this.valid(t)||renderer.getContext()!==gl)throw Error('Incomplete texture transfer');
      mapStagedHandles.set(t,this);
      try{renderer.initTexture(t)}finally{mapStagedHandles.delete(t);this.dispose()}
    },
    dispose(){
      if(!closed && !this.taken)gl.deleteTexture(handle);
      closed=true;
    }
  };
}
