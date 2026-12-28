// Pinned FBXImporter extension used only by the world map. GeometryParser
// reads position, normal, material, colour and UV layers. The other numeric
// arrays below are never consumed. Keep their node, name and property type.
const unusedMapArrays = new Set(['Edges','Smoothing','Tangents','TangentsW',
  'Binormals','BinormalsW','NormalsW']);
const mapMeshArrays = new Set(['Vertices','PolygonVertexIndex','Normals','NormalIndex',
  'NormalsIndex','Colors','ColorIndex','UV','UVIndex','Materials']);
const mapLittleEndian = new Uint8Array(new Uint16Array([1]).buffer)[0] === 1;
function mapReadFbxArray(reader,type,count,encoding,bytes,field,end){
  if(!field||encoding!==1||bytes<6||end!==reader.getOffset()+bytes||
      end>reader.size()||!['i','d','f'].includes(type))return null;
  if(unusedMapArrays.has(field)){
    reader.skip(bytes);
    return [];
  }
  // Compressed geometry expands into a private little-endian buffer.
  // Keep its precision and avoid allocating millions of boxed numbers.
  // Other fields, including animation curves, retain native Array methods.
  if(!mapLittleEndian||!reader.littleEndian||!mapMeshArrays.has(field))return null;
  const ArrayType=type==='d'?Float64Array:type==='i'?Int32Array:Float32Array;
  const input=new Uint8Array(reader.dv.buffer,reader.dv.byteOffset+reader.getOffset(),bytes);
  const data=unzlibSync(input);
  if(data.byteLength!==count*ArrayType.BYTES_PER_ELEMENT||
     data.byteOffset%ArrayType.BYTES_PER_ELEMENT)return null;
  reader.skip(bytes);
  return new ArrayType(data.buffer,data.byteOffset,count);
}

// FBX marks the last vertex of each face by complementing its index.
// A triangle mesh needs no triangulation or intermediate per-face arrays.
// Use this only for mappings present in installed static geometry. Return
// null for the standard parser to handle every other case unmodified.
function mapTriangleBuffers(info){
  const ids=info.vertexIndices,p=info.vertexPositions,n=ids?.length,uvs=info.uv||[];
  if(!p||!n||n%3||n>3000000||info.skeleton||info.baseVertexPositions||uvs.length>8)return null;
  const mat=info.material,slots=mat&&mat.mappingType!=='AllSame';
  if(slots&&(mat.mappingType!=='ByPolygon'||mat.dataSize!==1||
    mat.referenceType!=='IndexToDirect'||mat.buffer.length<n/3))return null;
  for(let k=0;k<n;k+=3){
    if(!(ids[k]>=0&&ids[k+1]>=0&&ids[k+2]<0))return null;
  }
  const vertex=new Float32Array(n*3);
  for(let i=0,j=0;i<n;i++,j+=3){
    const t=ids[i],v=(t<0?~t:t)*3;
    if(v<0||v+2>=p.length)return null;
    vertex[j]=p[v];vertex[j+1]=p[v+1];vertex[j+2]=p[v+2];
  }
  const normal=mapTriangleLayer(info.normal,n,3);
  const colors=mapTriangleLayer(info.color,n,4);
  if(!normal||!colors)return null;
  const uv=[];
  for(const layer of uvs){
    const values=mapTriangleLayer(layer,n,2);
    if(!values)return null;
    uv.push(values);
  }
  let materialIndex=[];
  if(slots){
    materialIndex=new Int32Array(n);
    for(let i=0,j=0;i<n;i+=3,j++){
      const v=mat.buffer[j];
      if(mat.indices[j]!==j||v<0||v!==(v|0))return null;
      materialIndex[i]=materialIndex[i+1]=materialIndex[i+2]=v;
    }
  }
  return {vertex,normal,colors,uvs:uv,materialIndex,vertexWeights:[],weightsIndices:[]};
}
function mapTriangleLayer(layer,n,stride){
  if(!layer)return [];
  if(layer.mappingType!=='ByPolygonVertex'||layer.dataSize!==stride)return null;
  const source=layer.buffer,indirect=layer.referenceType==='IndexToDirect';
  if(!indirect&&layer.referenceType!=='Direct')return null;
  const indices=indirect?layer.indices:null,size=Math.min(stride,3);
  if(indirect?indices.length<n:source.length<n*stride)return null;
  const result=new Float32Array(n*size);
  for(let i=0,j=0;i<n;i++,j+=size){
    const index=indirect?indices[i]:i,v=index*stride;
    if(v<0||v+size>source.length)return null;
    result[j]=source[v];result[j+1]=source[v+1];
    if(size===3)result[j+2]=source[v+2];
  }
  return result;
}
