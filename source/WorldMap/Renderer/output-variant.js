// Kept in the WebGLRenderer closure. mapDrawProgram checks every r185
// invalidation except output color before calling this helper. A material
// can borrow one other variant already owned by its normal program table.
// Any ordinary resolver call (including compile and warmup) clears the pair.
function mapChangeOutput(material,scene,object,props,output,lights){
  const previous=props.currentProgram, color=props.outputColorSpace;
  const list=props.uniformsList, uniforms=props.uniforms;
  const other=props.mapAlternate;
  if(other!==null && other!==undefined && other.color===output &&
      other.uniforms===uniforms && other.lights===lights && other.program.program!==undefined &&
      props.environment===(material.isMeshStandardMaterial||material.isMeshLambertMaterial||material.isMeshPhongMaterial?scene.environment:null) &&
      props.envMapRotation===(props.environment!==null&&material.envMap===null?scene.environmentRotation:material.envMapRotation)){
    props.outputColorSpace=output;
    props.currentProgram=other.program;
    props.uniformsList=other.list;
    other.color=color;
    other.program=previous;
    other.list=list;
    return props.currentProgram;
  }
  const result=dt(material,scene,object);
  if(previous && props.outputColorSpace===output && !material.isNodeMaterial){
    props.mapAlternate={color,program:previous,list:uniforms===props.uniforms?list:null,
      uniforms:props.uniforms,lights};
  }
  return result;
}
