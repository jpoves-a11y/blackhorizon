// Loads files with real progress and turns images into textures.

import * as G from './gl.js';

/** These are only fetched once the story comes to them. */
const LATER = /^(art\/faces|voices|films|sound\/story)\//;

export class Files {
  constructor(sizes, onProgress) {
    this.sizes = sizes;
    this.loaded = 0;
    this.total = Object.entries(sizes).reduce((sum, [name, bytes]) => LATER.test(name) ? sum : sum + bytes, 0) || 1;
    this.onProgress = onProgress;
  }

  static async open(onProgress) {
    const response = await fetch('manifest.json');
    return new Files(response.ok ? await response.json() : {}, onProgress);
  }

  /** The files of a folder, without their endings. */
  names(folder) { return new Set(Object.keys(this.sizes).filter(n => n.startsWith(folder)).map(n => n.slice(folder.length).split('.')[0])); }

  /** For files that something else fetches: returns a function that takes the share of them that has arrived. */
  group(prefix) {
    let size = 0, counted = 0;
    for (const [name, bytes] of Object.entries(this.sizes)) if (name.startsWith(prefix)) size += bytes;
    return share => {
      this.loaded += size * share - counted;
      counted = size * share;
      this.onProgress(Math.min(1, this.loaded / this.total));
    };
  }

  async response(name) {
    const response = await fetch(name);
    if (!response.ok) throw new Error(`${name} could not be loaded (${response.status}).`);
    return response;
  }

  done(name) {
    if (LATER.test(name)) return;
    this.loaded += this.sizes[name] ?? 0;
    this.onProgress(Math.min(1, this.loaded / this.total));
  }

  async binary(name) {
    const data = await (await this.response(name)).arrayBuffer();
    this.done(name);
    return data;
  }

  /** Raw data travels as base64 text: not every host serves files of an unknown type. */
  async raw(name) {
    const text = await this.text(name);
    if (Uint8Array.fromBase64) return Uint8Array.fromBase64(text).buffer;
    const letters = atob(text), data = new Uint8Array(letters.length);
    for (let i = 0; i < data.length; i++) data[i] = letters.charCodeAt(i);
    return data.buffer;
  }

  async json(name) {
    const data = await (await this.response(name)).json();
    this.done(name);
    return data;
  }

  async text(name) {
    const data = await (await this.response(name)).text();
    this.done(name);
    return data;
  }

  async image(name) {
    const image = new Image();
    image.src = name;
    await image.decode();
    this.done(name);
    return image;
  }
}

/** Bytes of an opaque image, RGBA. Channels of further images can replace the alpha channel. */
function pixels(image, alpha) {
  const read = source => {
    const canvas = document.createElement('canvas');
    canvas.width = source.naturalWidth;
    canvas.height = source.naturalHeight;
    const c = canvas.getContext('2d', { willReadFrequently: true });
    c.drawImage(source, 0, 0);
    return c.getImageData(0, 0, canvas.width, canvas.height).data;
  };
  const data = read(image);
  if (alpha) {
    const extra = read(alpha);
    for (let i = 0; i < data.length; i += 4) data[i + 3] = extra[i];
  }
  return data;
}

export async function loadTextures(gl, files) {
  const get = (name, type = 'webp') => files.image(`art/${name}.${type}`);
  const t = {};

  const flat = (image, { color = false, wrap = 'REPEAT', aniso = 4, alpha = null } = {}) => {
    const texture = G.texture('2d', { wrap, aniso });
    const format = color ? gl.SRGB8_ALPHA8 : gl.RGBA8;
    if (alpha) {
      gl.texImage2D(gl.TEXTURE_2D, 0, format, image.naturalWidth, image.naturalHeight, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(pixels(image, alpha).buffer));
    } else {
      gl.pixelStorei(gl.UNPACK_COLORSPACE_CONVERSION_WEBGL, gl.NONE);
      gl.texImage2D(gl.TEXTURE_2D, 0, format, gl.RGBA, gl.UNSIGNED_BYTE, image);
    }
    gl.generateMipmap(gl.TEXTURE_2D);
    return texture;
  };

  const layers = (image, { color = false, aniso = 4, alpha = null } = {}) => {
    const size = image.naturalHeight, count = image.naturalWidth / size, data = new Uint8Array(pixels(image, alpha).buffer);
    const texture = G.texture('array', { aniso });
    gl.texStorage3D(gl.TEXTURE_2D_ARRAY, Math.log2(size) + 1, color ? gl.SRGB8_ALPHA8 : gl.RGBA8, size, size, count);
    const tile = new Uint8Array(size * size * 4);
    for (let i = 0; i < count; i++) {
      for (let y = 0; y < size; y++) {
        const from = (y * size * count + i * size) * 4;
        tile.set(data.subarray(from, from + size * 4), y * size * 4);
      }
      gl.texSubImage3D(gl.TEXTURE_2D_ARRAY, 0, 0, 0, i, size, size, 1, gl.RGBA, gl.UNSIGNED_BYTE, tile);
    }
    gl.generateMipmap(gl.TEXTURE_2D_ARRAY);
    return texture;
  };

  await Promise.all([
    files.raw('art/noise.txt').then(data => {
      t.noise = G.texture('2d', { aniso: 2 });
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, 512, 512, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(data));
      gl.generateMipmap(gl.TEXTURE_2D);
    }),
    files.raw('art/clouds.txt').then(data => {
      t.clouds = G.texture('3d', { filter: 'LINEAR' });
      gl.texImage3D(gl.TEXTURE_3D, 0, gl.RG8, 64, 64, 64, 0, gl.RG, gl.UNSIGNED_BYTE, new Uint8Array(data));
    }),
    get('water').then(i => { t.water = flat(i, { aniso: 4 }); }),
    get('numbers').then(i => { t.numbers = flat(i, { wrap: 'CLAMP_TO_EDGE' }); }),
    get('airfield').then(i => { t.airfield = flat(i, { wrap: 'CLAMP_TO_EDGE' }); }),
    get('region_shape', 'jpg').then(i => { t.shape = flat(i, { wrap: 'CLAMP_TO_EDGE' }); }),
    Promise.all([get('region_cover'), get('region_roads')]).then(([i, a]) => { t.cover = flat(i, { wrap: 'CLAMP_TO_EDGE', alpha: a }); }),
    get('ground_base').then(i => { t.groundColor = layers(i, { color: true, aniso: 8 }); }),
    get('ground_bump', 'jpg').then(i => { t.groundDetail = layers(i, { aniso: 4 }); }),
    Promise.all([get('walls_base'), get('walls_glow')]).then(([i, a]) => { t.wallColor = layers(i, { color: true, alpha: a }); }),
    Promise.all([get('walls_bump', 'jpg'), get('walls_gloss')]).then(([i, a]) => { t.wallDetail = layers(i, { alpha: a }); }),
    ...['kestrel', 'kestrelcockpit'].flatMap(name => {
      const set = t[name] = {};
      return [
        get(`${name}_base`).then(i => { set.uBase = flat(i, { color: true, aniso: 8 }); }),
        get(`${name}_bump`, 'jpg').then(i => { set.uBump = flat(i); }),
        get(`${name}_mask`, 'jpg').then(i => { set.uMask = flat(i); }),
        get(`${name}_glow`).then(i => { set.uGlow = flat(i, { color: true }); }),
      ];
    }),
  ]);
  return t;
}
