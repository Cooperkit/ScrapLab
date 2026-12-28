// Inserted at module scope in the pinned r185 renderer. The imports c and
// oe are BackSide and Texture. Only the installed surface builders opt in.
// Don't cache a dynamic texture transform or miss a replacement texture.
function mapUnchangedUV(texture, sampler, transform) {
  if (!sampler || texture !== sampler.value) return false;
  if (!texture) return true;
  if (!transform || !texture.matrixAutoUpdate || texture.updateMatrix !== oe.prototype.updateMatrix ||
      texture.rotation !== 0 ||
      texture.center.x !== 0 || texture.center.y !== 0) return false;
  const m = transform.value.elements;
  return m[0] === texture.repeat.x && m[4] === texture.repeat.y &&
    m[1] === 0 && m[3] === 0 && m[6] === texture.offset.x && m[7] === texture.offset.y &&
    texture.matrix.equals(transform.value);
}
function mapRefreshSurface(state, m, u) {
  if (state.mapUniforms !== u || state.mapLayout !== m.version) {
    state.mapUniforms = u;
    state.mapLayout = m.version;
    return false;
  }
  if ((!m.isMeshBasicMaterial && !m.isMeshPhongMaterial) || m.isNodeMaterial || state.envMap ||
      m.envMap || m.lightMap || m.aoMap || m.bumpMap || m.emissiveMap || m.displacementMap ||
      !mapUnchangedUV(m.map, u.map, u.mapTransform) ||
      !mapUnchangedUV(m.alphaMap, u.alphaMap, u.alphaMapTransform) ||
      !mapUnchangedUV(m.specularMap, u.specularMap, u.specularMapTransform)) return false;
  // Only the array of sampler references and UV matrices can be reused.
  // Colors, paint, side, alpha, lights and the actual WebGL upload stay live.
  if (m.isMeshPhongMaterial) {
    if (!mapUnchangedUV(m.normalMap, u.normalMap, u.normalMapTransform)) return false;
    if (m.normalMap) {
      u.normalScale.value.copy(m.normalScale);
      if (m.side === c) u.normalScale.value.negate();
    }
    u.specular.value.copy(m.specular);
    u.shininess.value = Math.max(m.shininess, 1e-4);
    u.emissive.value.copy(m.emissive).multiplyScalar(m.emissiveIntensity);
  }
  u.opacity.value = m.opacity;
  u.diffuse.value.copy(m.color);
  if (m.alphaTest > 0) u.alphaTest.value = m.alphaTest;
  return true;
}

// The pinned vec3 upload reads each Color or Vector3 component up to three
// times. V8 boxed these repeated reads in draw-heavy scenes. Read each once,
// keeping Three's exact value comparison and its array copy helpers (Di/wi).
function mapSetVec3(gl, value) {
  const cached = this.cache, x = value.x;
  if (x !== undefined) {
    const y = value.y, z = value.z;
    if (cached[0] === x && cached[1] === y && cached[2] === z) return;
    gl.uniform3f(this.addr, x, y, z);
    cached[0] = x; cached[1] = y; cached[2] = z;
  } else {
    const r = value.r;
    if (r !== undefined) {
      const g = value.g, b = value.b;
      if (cached[0] === r && cached[1] === g && cached[2] === b) return;
      gl.uniform3f(this.addr, r, g, b);
      cached[0] = r; cached[1] = g; cached[2] = b;
    } else {
      if (Di(cached, value)) return;
      gl.uniform3fv(this.addr, value);
      wi(cached, value);
    }
  }
}

// Ra is r185's WebGLMaterials factory. n and f are the Color and
// ColorManagement imports. Fog uses getUnlitUniformColorSpace, so a pass
// into a linear target cannot borrow the screen conversion.
function mapFogColor(c, frame, source, dest, space) {
  if (source.getRGB !== n.prototype.getRGB) return source.getRGB(dest, space);
  const r=source.r, g=source.g, b=source.b;
  if (c.frame===frame && c.source===source && c.space===space &&
      c.enabled===f.enabled && c.working===f.workingColorSpace &&
      Object.is(r,c.r) && Object.is(g,c.g) && Object.is(b,c.b)) {
    dest.r=c.x; dest.g=c.y; dest.b=c.z;
    return dest;
  }
  source.getRGB(dest, space);
  c.frame=frame; c.source=source; c.space=space;
  c.enabled=f.enabled; c.working=f.workingColorSpace;
  c.r=r; c.g=g; c.b=b; c.x=dest.r; c.y=dest.g; c.z=dest.b;
  return dest;
}
