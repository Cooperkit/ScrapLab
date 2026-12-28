// r185 deletes the two shaders on first program use. Canceled warmups can
// retire a program before that use, including during a parallel link. On
// ANGLE, deleting the program immediately in this case made completion
// queries fail with GL_INVALID_VALUE. The Three program, VAOs, material
// cache and logical handle still retire synchronously. Only these raw
// handles may outlive them, and only on the context that created them.
const mapPendingLinks = new WeakMap();

function mapDeleteLink(gl, program, vertex, fragment) {
  gl.deleteShader(vertex);
  gl.deleteShader(fragment);
  gl.deleteProgram(program);
}

function mapReleaseUnusedLink(gl, program, vertex, fragment, complete) {
  if (gl.isContextLost()) return;
  if (complete) {
    mapDeleteLink(gl, program, vertex, fragment);
    return;
  }
  let queue = mapPendingLinks.get(gl);
  if (!queue) {
    queue = {items: [], timer: null};
    mapPendingLinks.set(gl, queue);
    const clear = () => {
      clearTimeout(queue.timer);
      queue.items.length = 0;
      gl.canvas.removeEventListener('webglcontextlost', clear);
      mapPendingLinks.delete(gl);
    };
    const drain = () => {
      if (gl.isContextLost()) { clear(); return; }
      let keep = 0;
      for (const p of queue.items) {
        // COMPLETION_STATUS_KHR is nonblocking. Never query LINK_STATUS to
        // force a link. Put a limit on retries on a nonresponsive driver.
        if (gl.getProgramParameter(p.program, 37297) || --p.attempts === 0)
          mapDeleteLink(gl, p.program, p.vertex, p.fragment);
        else queue.items[keep++] = p;
      }
      queue.items.length = keep;
      if (keep) queue.timer = setTimeout(drain, 16);
      else clear();
    };
    gl.canvas.addEventListener('webglcontextlost', clear);
    queue.timer = setTimeout(drain, 16);
  }
  queue.items.push({program, vertex, fragment, attempts: 180});
}

