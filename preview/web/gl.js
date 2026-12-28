// Small helpers around WebGL2. Nothing here knows about the game.

let gl;

export function useContext(context) { gl = context; }

/** Compiles many programs in parallel where the browser can; `finish` waits for them. */
export function startPrograms(sources) {
  const started = {};
  for (const [name, source] of Object.entries(sources)) {
    const program = gl.createProgram();
    const shaders = [[gl.VERTEX_SHADER, source.vertex], [gl.FRAGMENT_SHADER, source.fragment]].map(([type, text]) => {
      const shader = gl.createShader(type);
      gl.shaderSource(shader, text);
      gl.compileShader(shader);
      gl.attachShader(program, shader);
      return shader;
    });
    gl.linkProgram(program);
    started[name] = { program, shaders, source };
  }
  return started;
}

export function programsReady(started) {
  const parallel = gl.getExtension('KHR_parallel_shader_compile');
  if (!parallel) return true;
  return Object.values(started).every(s => gl.getProgramParameter(s.program, parallel.COMPLETION_STATUS_KHR));
}

export function finishPrograms(started) {
  const programs = {};
  for (const [name, { program, shaders, source }] of Object.entries(started)) {
    if (!gl.getProgramParameter(program, gl.LINK_STATUS)) {
      const logs = shaders.map((s, i) => explain(gl.getShaderInfoLog(s), i ? source.fragment : source.vertex)).join('\n');
      throw new Error(`Shader "${name}" does not compile.\n${logs}\n${gl.getProgramInfoLog(program)}`);
    }
    shaders.forEach(s => gl.deleteShader(s));
    const p = { name, program, at: {}, unit: {}, units: 0 };
    const count = gl.getProgramParameter(program, gl.ACTIVE_UNIFORMS);
    gl.useProgram(program);
    for (let i = 0; i < count; i++) {
      const info = gl.getActiveUniform(program, i), key = info.name.replace('[0]', '');
      p.at[key] = gl.getUniformLocation(program, info.name);
      if ([gl.SAMPLER_2D, gl.SAMPLER_3D, gl.SAMPLER_2D_ARRAY, gl.SAMPLER_2D_SHADOW].includes(info.type)) {
        p.unit[key] = p.units;
        gl.uniform1i(p.at[key], p.units++);
      }
    }
    programs[name] = p;
  }
  return programs;
}

function explain(log, source) {
  if (!log) return '';
  const lines = source.split('\n');
  return log.replace(/ERROR: 0:(\d+):/g, (all, n) => `${all} [${(lines[n - 1] ?? '').trim()}]`);
}

const TARGET = { '2d': 'TEXTURE_2D', array: 'TEXTURE_2D_ARRAY', '3d': 'TEXTURE_3D' };

export function texture(kind, { wrap = 'REPEAT', filter = 'LINEAR_MIPMAP_LINEAR', aniso = 0, compare = false } = {}) {
  const target = gl[TARGET[kind]], id = gl.createTexture();
  gl.bindTexture(target, id);
  gl.texParameteri(target, gl.TEXTURE_WRAP_S, gl[wrap]);
  gl.texParameteri(target, gl.TEXTURE_WRAP_T, gl[wrap]);
  gl.texParameteri(target, gl.TEXTURE_WRAP_R, gl[wrap]);
  gl.texParameteri(target, gl.TEXTURE_MIN_FILTER, gl[filter]);
  gl.texParameteri(target, gl.TEXTURE_MAG_FILTER, filter === 'NEAREST' ? gl.NEAREST : gl.LINEAR);
  if (compare) {
    gl.texParameteri(target, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE);
    gl.texParameteri(target, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL);
  }
  const ext = aniso > 1 && gl.getExtension('EXT_texture_filter_anisotropic');
  if (ext) gl.texParameterf(target, ext.TEXTURE_MAX_ANISOTROPY_EXT, Math.min(aniso, gl.getParameter(ext.MAX_TEXTURE_MAX_ANISOTROPY_EXT)));
  return { target, id };
}

/** Binds a program with its textures and uniforms. Values: number, array (length decides the type) or typed array. */
export function use(p, textures, uniforms) {
  gl.useProgram(p.program);
  for (const key in p.unit) {
    const t = textures[key];
    if (!t) throw new Error(`${p.name} needs texture ${key}`);
    gl.activeTexture(gl.TEXTURE0 + p.unit[key]);
    gl.bindTexture(t.target, t.id);
  }
  set(p, uniforms);
}

export function set(p, uniforms) {
  for (const key in uniforms) {
    const at = p.at[key], v = uniforms[key];
    if (at === undefined || v === undefined) continue;
    if (typeof v === 'number') gl.uniform1f(at, v);
    else if (v.length === 2) gl.uniform2fv(at, v);
    else if (v.length === 3) gl.uniform3fv(at, v);
    else if (v.length === 4) gl.uniform4fv(at, v);
    else if (v.length === 9) gl.uniformMatrix3fv(at, false, v);
    else if (v.length === 16) gl.uniformMatrix4fv(at, false, v);
    else gl.uniform4fv(at, v);
  }
}

export function buffer(data, target = gl.ARRAY_BUFFER, usage = gl.STATIC_DRAW) {
  const id = gl.createBuffer();
  gl.bindBuffer(target, id);
  if (data) gl.bufferData(target, data, usage);
  return id;
}

/** attributes: [location, buffer, size, type, normalised, stride, offset, divisor] */
export function vertexArray(attributes, indexBuffer) {
  const id = gl.createVertexArray();
  gl.bindVertexArray(id);
  for (const [location, source, size, type, normalised, stride, offset, divisor] of attributes) {
    gl.bindBuffer(gl.ARRAY_BUFFER, source);
    gl.enableVertexAttribArray(location);
    gl.vertexAttribPointer(location, size, type, normalised, stride, offset);
    if (divisor) gl.vertexAttribDivisor(location, divisor);
  }
  if (indexBuffer) gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, indexBuffer);
  gl.bindVertexArray(null);
  return id;
}

/** A colour texture and, on request, a depth texture or multisampled buffers in front of them. */
export function renderTarget(width, height, { format = 'RGBA16F', depth = false, samples = 0, colour = true, filter = 'LINEAR', compare = false, mips = 1 } = {}) {
  const t = { width, height, samples };
  t.frame = gl.createFramebuffer();
  gl.bindFramebuffer(gl.FRAMEBUFFER, t.frame);
  if (colour) {
    t.color = texture('2d', { wrap: 'CLAMP_TO_EDGE', filter });
    gl.texStorage2D(gl.TEXTURE_2D, mips, gl[format], width, height);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t.color.id, 0);
  } else {
    gl.drawBuffers([gl.NONE]);
    gl.readBuffer(gl.NONE);
  }
  if (depth) {
    t.depth = texture('2d', { wrap: 'CLAMP_TO_EDGE', filter: compare ? 'LINEAR' : 'NEAREST', compare });
    gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, width, height);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, t.depth.id, 0);
  }
  if (samples > 0) {
    t.multi = gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER, t.multi);
    t.buffers = [[format, gl.COLOR_ATTACHMENT0], ['DEPTH_COMPONENT24', gl.DEPTH_ATTACHMENT]].map(([kind, slot]) => {
      const id = gl.createRenderbuffer();
      gl.bindRenderbuffer(gl.RENDERBUFFER, id);
      gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, gl[kind], width, height);
      gl.framebufferRenderbuffer(gl.FRAMEBUFFER, slot, gl.RENDERBUFFER, id);
      return id;
    });
  }
  const status = gl.checkFramebufferStatus(gl.FRAMEBUFFER);
  if (status !== gl.FRAMEBUFFER_COMPLETE) throw new Error(`This device cannot draw into ${format} (${status}).`);
  return t;
}

/** The picture of one target together with the depth of another. */
export function overDepth(picture, depth) {
  const t = { width: picture.width, height: picture.height, frame: gl.createFramebuffer() };
  gl.bindFramebuffer(gl.FRAMEBUFFER, t.frame);
  gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, picture.color.id, 0);
  gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, depth.depth.id, 0);
  return t;
}

export function dropTarget(t) {
  if (!t) return;
  for (const f of [t.frame, t.multi]) if (f) gl.deleteFramebuffer(f);
  for (const c of [t.color, t.depth]) if (c) gl.deleteTexture(c.id);
  (t.buffers ?? []).forEach(b => gl.deleteRenderbuffer(b));
}

export function drawInto(t) {
  gl.bindFramebuffer(gl.FRAMEBUFFER, t.multi ?? t.frame);
  gl.viewport(0, 0, t.width, t.height);
}

/** Averages the samples of a multisampled target into its textures. */
export function resolve(t) {
  if (!t.multi) return;
  gl.bindFramebuffer(gl.READ_FRAMEBUFFER, t.multi);
  gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, t.frame);
  gl.blitFramebuffer(0, 0, t.width, t.height, 0, 0, t.width, t.height, gl.COLOR_BUFFER_BIT, gl.NEAREST);
  gl.blitFramebuffer(0, 0, t.width, t.height, 0, 0, t.width, t.height, gl.DEPTH_BUFFER_BIT, gl.NEAREST);
}

// --- Matrices, column-major. Left-handed like Unity: x right, y up, z forward. -------------------------------------------

export function multiply(a, b, out = new Float32Array(16)) {
  for (let c = 0; c < 4; c++) {
    for (let r = 0; r < 4; r++) {
      out[c * 4 + r] = a[r] * b[c * 4] + a[4 + r] * b[c * 4 + 1] + a[8 + r] * b[c * 4 + 2] + a[12 + r] * b[c * 4 + 3];
    }
  }
  return out;
}

export function perspective(tanX, tanY, near, far) {
  const m = new Float32Array(16);
  m[0] = 1 / tanX;
  m[5] = 1 / tanY;
  m[10] = (far + near) / (far - near);
  m[11] = 1;
  m[14] = -2 * far * near / (far - near);
  return m;
}

export function orthographic(halfWidth, halfHeight, near, far) {
  const m = new Float32Array(16);
  m[0] = 1 / halfWidth;
  m[5] = 1 / halfHeight;
  m[10] = 2 / (far - near);
  m[14] = -(far + near) / (far - near);
  m[15] = 1;
  return m;
}

export function viewMatrix(eye, right, up, forward) {
  const m = new Float32Array(16);
  [right, up, forward].forEach((axis, r) => {
    for (let c = 0; c < 3; c++) m[c * 4 + r] = axis[c];
    m[12 + r] = -(axis[0] * eye[0] + axis[1] * eye[1] + axis[2] * eye[2]);
  });
  m[15] = 1;
  return m;
}

export const minus = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
export const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
export const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
export const unit = a => { const l = Math.hypot(a[0], a[1], a[2]) || 1; return [a[0] / l, a[1] / l, a[2] / l]; };

/** Planes of the view volume, pointing inwards: [x, y, z, w] each. */
export function frustum(m) {
  const planes = [];
  for (const [axis, sign] of [[0, 1], [0, -1], [1, 1], [1, -1], [2, 1]]) {
    const p = [0, 1, 2, 3].map(c => m[c * 4 + 3] + sign * m[c * 4 + axis]);
    const l = Math.hypot(p[0], p[1], p[2]);
    planes.push(p.map(v => v / l));
  }
  return planes;
}

export function boxVisible(planes, low, high) {
  for (const p of planes) {
    if (p[0] * (p[0] > 0 ? high[0] : low[0]) + p[1] * (p[1] > 0 ? high[1] : low[1]) + p[2] * (p[2] > 0 ? high[2] : low[2]) + p[3] < 0) return false;
  }
  return true;
}
