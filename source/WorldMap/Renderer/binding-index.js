// ScrapLab extension for Three r185 WebGLBindingStates. The build inserts
// this factory inside the renderer module. Each record owns zero, one or two
// wireframe variants of exactly one (geometry, object, program) combination.
// Keep Three's hot draw lookup intact. Index only on creation and destruction.
function createMapBindingIndex(states, deleteVertexArray) {
  const geometries = new Map(), objects = new Map(), programs = new Map();

  function put(index, id, binding) {
    let entries = index.get(id);
    if (!entries) index.set(id, entries = new Set());
    entries.add(binding);
  }
  function track(geometry, object, program, byProgram, variants) {
    const binding = {geometry, object, program, byProgram, variants};
    put(geometries, geometry, binding);
    put(objects, object, binding);
    put(programs, program, binding);
  }
  function forget(index, id, entry) {
    const set = index.get(id);
    set.delete(entry);
    if (!set.size) index.delete(id);
  }
  function release(entries) {
    if (!entries) return;
    // Set iteration is stable when the current entry is removed. Drop all
    // references even on geometry-first, program-first and context teardown.
    for (const entry of entries) {
      const {geometry, object, program, byProgram, variants} = entry;
      for (const key in variants) {
        deleteVertexArray(variants[key].object);
        delete variants[key];
      }
      delete byProgram[program];
      if (Object.keys(byProgram).length === 0) delete states[geometry][object];
      forget(geometries, geometry, entry);
      forget(objects, object, entry);
      forget(programs, program, entry);
      if (!geometries.has(geometry)) delete states[geometry];
    }
  }
  return {
    track,
    geometry: geometry => release(geometries.get(geometry.id)),
    object: object => release(objects.get(object.isInstancedMesh === true ? object.id : 0)),
    program: program => release(programs.get(program.id)),
    clear() { for (const entries of geometries.values()) release(entries); }
  };
}
