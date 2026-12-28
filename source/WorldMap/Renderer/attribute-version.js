// A stamp is valid for a single WebGLAttributes manager and one version.
// Leave GL handles in Three's WeakMap. The opaque owner token cannot keep
// the renderer alive after context replacement. Shares across contexts
// are safe misses, including two different renderers on the same canvas.
const mapUploadVersion = Symbol('map attribute version');

function rememberUpload(attr, owner, entry, mark) {
  if (!entry) return;
  if (!mark || mark.input !== attr) {
    // A derived attribute may inherit a marker without owning the buffer.
    // Frozen and sealed inputs continue to use Three's normal lookup.
    if (!Object.isExtensible(attr)) return;
    mark = {input: attr, owner, version: entry.version};
    Object.defineProperty(attr, mapUploadVersion, {value: mark});
  } else {
    mark.owner = owner;
    mark.version = entry.version;
  }
}
