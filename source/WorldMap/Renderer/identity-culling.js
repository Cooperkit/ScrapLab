// Only for the map's pinned renderer. The terrain, decal and opaque draw
// buffers are already in world coordinates. Check the actual matrix, so a
// moved parent takes the normal path immediately, even in a nested render.
function mapWorldSpace(object) {
  if (object.matrixAutoUpdate || !object.isMesh) return false;
  const m = object.matrixWorld.elements;
  return m[0] === 1 && m[5] === 1 && m[10] === 1 && m[15] === 1 &&
    m[12] === 0 && m[13] === 0 && m[14] === 0 && m[1] === 0 &&
    m[2] === 0 && m[3] === 0 && m[4] === 0 && m[6] === 0 &&
    m[7] === 0 && m[8] === 0 && m[9] === 0 && m[11] === 0;
}

function mapFrustumTest(frustum, object) {
  if (mapWorldSpace(object)) {
    const sphere = object.boundingSphere === undefined ? object.geometry.boundingSphere : object.boundingSphere;
    if (sphere) return frustum.intersectsSphere(sphere);
  }
  return frustum.intersectsObject(object);
}

