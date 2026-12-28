// Shared worker/inline reader for the host's optional cosmetic idle. All
// attribute views share the same transferable buffer as the matrix palette.
export function decodeIdle(buffer){
 if(!(buffer instanceof ArrayBuffer)||buffer.byteLength<128||buffer.byteLength>12*1048576+64)throw Error('Idle size limit');
 const h=new DataView(buffer),label=new TextDecoder().decode(new Uint8Array(buffer,0,40));
 const id=label.slice(8),count=h.getInt32(40,true),bones=h.getInt32(44,true),frames=h.getInt32(48,true),
       seconds=h.getFloat32(52,true),follow=h.getInt32(56,true),values=bones*frames*12;
 if(!/^SLIDLE01[a-f0-9]{32}$/.test(label)||count<3||count>100000||count%3||bones<1||bones>512||frames<3||frames>361||
    !Number.isFinite(seconds)||seconds<.15||seconds>24||follow< -1||follow>=bones||h.getInt32(60,true)!==0||
    values>1048576||buffer.byteLength!==128+values*4+44*count)throw Error('Unsupported character motion');
 const palette=new Float32Array(buffer,64,values),rest=new Float32Array(buffer,64+values*4,count*3);
 const skin=new Uint16Array(buffer,64+values*4+12*count,count*16);
 for(let i=0;i<values;i++){
  if(!Number.isFinite(palette[i])||Math.abs(palette[i])>512)throw Error('Non-finite idle palette');
  if(i<12*bones&&palette[i]!==palette[values-12*bones+i])throw Error('Open idle loop');
 }
 // A transformed per-bone box encloses every positively weighted point.
 // The union includes all normalized skin blends and adjacent frame lerps.
 const boxes=new Float64Array(bones*6);
 for(let i=0;i<boxes.length;i+=6){boxes.fill(Infinity,i,i+3);boxes.fill(-Infinity,i+3,i+6)}
 let tail=false;
 for(let v=0;v<count;v++){
  const s=v*16,p=v*3;
  for(let c=p;c<p+3;c++)if(!Number.isFinite(rest[c])||Math.abs(rest[c])>512)throw Error('Invalid character bind position');
  let sum=0;
  for(let k=0;k<6;k++){
   const j=skin[s+(k<4?4+k:8+k)],w=skin[s+(k<4?8+k:10+k)];
   if(j>=bones)throw Error('Idle palette overrun');
   if(!w)continue;
   sum+=w;if(k>=4)tail=true;
   for(let c=0;c<3;c++){
    const b=j*6+c,value=rest[p+c];
    if(value<boxes[b])boxes[b]=value;
    if(value>boxes[b+3])boxes[b+3]=value;
   }
  }
  if(Math.abs(sum-65535)>4)throw Error('Invalid idle weights');
 }
 const min=[Infinity,Infinity,Infinity],max=[-Infinity,-Infinity,-Infinity];
 for(let b=0;b<bones;b++){
  const at=b*6;if(boxes[at]===Infinity)continue;
  for(let f=0;f<frames;f++){
   const i=(f*bones+b)*12;
   for(let j=0;j<3;j++){
    let l=palette[i+j*4+3],u=l;
    for(let k=0;k<3;k++){
     const m=palette[i+j*4+k],a=m*boxes[at+k],z=m*boxes[at+3+k];
     l+=Math.min(a,z);u+=Math.max(a,z);
    }
    min[j]=Math.min(min[j],l-.001);max[j]=Math.max(max[j],u+.001);
   }
  }
 }
 if([...min,...max].some(n=>!Number.isFinite(n)||Math.abs(n)>512))throw Error('Unbounded character motion');
 return {id,count,bones,frames,seconds,follow,palette,rest,skin,min,max,tail};
}

// Mirror the shader only for a ray passing through a candidate's swept box.
// No deformation runs on the main thread in the normal render loop.
export function idlePositions(d,frame,start,count,out){
 const {rest,skin,palette,bones}=d,step=bones*12,i0=Math.floor(frame),blend=frame-i0,base=i0*step;
 for(let v=start,p=0;v<start+count;v++,p+=3){
  const s=v*16,x=rest[v*3],y=rest[v*3+1],z=rest[v*3+2];
  let a=0,b=0,c=0,sum=0;
  for(let k=0;k<6;k++){
   const w=skin[s+(k<4?8+k:10+k)];
   if(!w)continue;
   sum+=w;
   let i=base+12*skin[s+(k<4?4+k:8+k)];
   for(let t=0;t<2;t++,i+=step){
    const v=w*(t?blend:1-blend);
    if(!v)continue;
    a+=v*(palette[i]*x+palette[i+1]*y+palette[i+2]*z+palette[i+3]);
    b+=v*(palette[i+4]*x+palette[i+5]*y+palette[i+6]*z+palette[i+7]);
    c+=v*(palette[i+8]*x+palette[i+9]*y+palette[i+10]*z+palette[i+11]);
   }
  }
  out[p]=a/sum;out[p+1]=b/sum;out[p+2]=c/sum;
 }
 return out;
}

export function followJoint(d,frame,matrix){
 const f=Math.floor(frame),a=frame-f,step=d.bones*12,offset=f*step+d.follow*12,p=d.palette,e=matrix.identity().elements;
 for(let i=0;i<12;i++)e[(i%4)*4+(i>>2)]=(1-a)*p[offset+i]+(a?p[offset+step+i]*a:0);
 return matrix;
}
