// Draws one frame from the state the C# core reports. All shading comes from the game's own shader library.

import * as G from './gl.js';
import { AT, CAMERA } from './game.js';

const CUT = 0.02;             // Share of the depth range reserved for the cockpit, see shaders.js.
const FIELD = 28;             // Height of the airfield plate.
const OWN_LAMPS = 6;
const HULL = 1;               // Bit of AirframePart.Fuselage: a piece with it has the cockpit on board.
const NEAR_SHADOW = [9.6, 0.02], WRECK_SHADOW = [36, 0.075];   // Half the side of the sharp shadow map; metres off the surface at which it is read.
const BLACK = new Float32Array(4);
const HERE = [0, 0, 0];

// Order of PropKind in World/AirfieldLayout.cs.
const PROPS = ['ControlTower', 'Hangar', 'MaintenanceHangar', 'SquadronBuilding', 'Shelter', 'FuelTank', 'FireStation', 'RadarDome', 'Windsock', 'Lighthouse',
  'House', 'Barn', 'ParkedAircraft', 'FuelTruck', 'FloodLight'];

// Order of CombatModel in Gameplay/CombatModels.cs, and which of them cast a shadow: those that stay where they are.
const FIGHT = ['Missile', 'Bomb', 'Radar', 'Launcher', 'Gun', 'Depot', 'Boat', 'RadarWreck', 'LauncherWreck', 'GunWreck', 'DepotWreck', 'BoatWreck',
  'Fighter', 'FighterWreck', 'FighterWing', 'Kestrel', 'Drover', 'Wraith', 'Drone', 'Raft', 'Ferry', 'Vesper', 'Strip', 'Twins'];
const STANDS = name => /^(Radar|Launcher|Gun|Depot|Vesper|Strip|Twins)/.test(name);

/** What each quality step costs. The governor in the C# core walks down this list when frames take too long. */
const LEVELS = [
  { samples: 4, reflection: 0.5, cloudSteps: 40, shaftSteps: 14, volume: 0.5, shadow: 2048, trees: 2300, detail: 1.7, mirrorClouds: 14 },
  { samples: 4, reflection: 0.4, cloudSteps: 28, shaftSteps: 10, volume: 0.4, shadow: 2048, trees: 1800, detail: 1.5, mirrorClouds: 8 },
  { samples: 2, reflection: 0.33, cloudSteps: 20, shaftSteps: 8, volume: 0.33, shadow: 1024, trees: 1300, detail: 1.3, mirrorClouds: 0 },
  { samples: 0, reflection: 0, cloudSteps: 14, shaftSteps: 6, volume: 0.25, shadow: 1024, trees: 900, detail: 1.1, mirrorClouds: 0 },
];

export class Renderer {
  constructor(canvas) {
    this.canvas = canvas;
    const gl = canvas.getContext('webgl2', { antialias: false, alpha: false, depth: false, stencil: false, powerPreference: 'high-performance' });
    if (!gl) throw new Error('This browser has no WebGL 2.');
    if (!gl.getExtension('EXT_color_buffer_float') && !gl.getExtension('EXT_color_buffer_half_float')) {
      throw new Error('This device cannot draw high dynamic range pictures.');
    }
    gl.getExtension('OES_texture_float_linear');
    this.gl = gl;
    G.useContext(gl);
    this.level = 0;
    this.scale = 1;
    this.frame = 0;
    this.chunks = new Map();
    this.tiles = new Map();
    this.wide = { valid: false };
    this.pieces = [];
    this.maxSamples = gl.getParameter(gl.MAX_SAMPLES);
  }

  get quality() { return LEVELS[Math.min(this.level, LEVELS.length - 1)]; }

  setup(programs, textures, meshes, blob, game, rig) {
    const gl = this.gl;
    this.programs = programs;
    this.maps = textures;
    this.game = game;
    this.rig = rig;
    this.meshes = {};
    const vertexData = G.buffer(new Uint8Array(blob));
    const indexData = G.buffer(new Uint8Array(blob), gl.ELEMENT_ARRAY_BUFFER);
    this.vertexData = vertexData;
    this.indexData = indexData;
    for (const [name, m] of Object.entries(meshes)) this.meshes[name] = { ...m, vao: this.meshArray(m) };

    this.corners = G.buffer(new Float32Array([-1, -1, 1, -1, 1, 1, -1, 1]));
    this.quadIndices = G.buffer(new Uint16Array([0, 2, 1, 0, 3, 2]), gl.ELEMENT_ARRAY_BUFFER);
    this.cube = this.buildCube();
    this.empty = gl.createVertexArray();
    this.buildWorld();
    this.buildDynamic();
    this.blank = G.texture('2d', { filter: 'NEAREST' });
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(4));
    this.shadowNear = G.renderTarget(2048, 2048, { colour: false, depth: true, compare: true });
    this.shadowWide = G.renderTarget(2048, 2048, { colour: false, depth: true, compare: true });
    this.library = {
      _BH_Noise: this.maps.noise, _BH_CloudNoise: this.maps.clouds, _BH_RegionShape: this.maps.shape, _BH_RegionCover: this.maps.cover,
      _BH_GroundColor: this.maps.groundColor, _BH_GroundDetail: this.maps.groundDetail, _BH_AirfieldMap: this.maps.airfield, _BH_RunwayNumbers: this.maps.numbers,
      _BH_WaterNormal: this.maps.water, uShadowNear: this.shadowNear.depth, uShadowWide: this.shadowWide.depth, uCover: this.maps.cover,
      uWallColor: this.maps.wallColor, uWallDetail: this.maps.wallDetail, _BH_Reflection: this.blank, uMirror: this.blank,
    };
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  }

  meshArray(m, extra = []) {
    const gl = this.gl, at = m.vertexAt, s = m.stride, list = [
      [0, this.vertexData, 3, gl.FLOAT, false, s, at], [1, this.vertexData, 3, gl.SHORT, true, s, at + 12], [2, this.vertexData, 2, gl.FLOAT, false, s, at + 20],
    ];
    if (s === 32) list.push([7, this.vertexData, 1, gl.UNSIGNED_SHORT, true, s, at + 18], [3, this.vertexData, 2, gl.UNSIGNED_BYTE, false, s, at + 28]);
    if (s === 36) list.push([4, this.vertexData, 4, gl.UNSIGNED_SHORT, true, s, at + 28]);
    return G.vertexArray([...list, ...extra], this.indexData);
  }

  buildCube() {
    const gl = this.gl, corners = [];
    for (let i = 0; i < 8; i++) corners.push(i & 1, (i >> 1) & 1, i >> 2);
    // Drawn from the inside: only the far faces, so the camera may be within the box.
    const faces = [[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [0, 2, 6, 4], [1, 5, 7, 3]], index = [];
    for (const [a, b, c, d] of faces) index.push(a, b, c, a, c, d);
    return G.vertexArray([[0, G.buffer(new Float32Array(corners)), 3, gl.FLOAT, false, 12, 0]], G.buffer(new Uint16Array(index), gl.ELEMENT_ARRAY_BUFFER));
  }

  // --- Things that never change ---------------------------------------------------------------------------------------

  buildWorld() {
    const gl = this.gl, { bridge } = this.game, [conifer, slim, broadleaf, wide] = bridge.TreeShapes();
    this.trees = { conifer: [conifer, slim], broadleaf: [broadleaf, wide] };
    bridge.StandardIndices();
    const standard = new Uint16Array(this.game.chunkIndices(32 * 32 * 6 + 4 * 32 * 6));
    this.standardIndices = G.buffer(standard, gl.ELEMENT_ARRAY_BUFFER);
    this.standardCount = standard.length;

    // The plate of the airfield: grass, runway and apron on one rectangle.
    const plate = [];
    for (let z = 0; z <= 5; z++) for (let x = 0; x <= 16; x++) plate.push(-2048 + x * 256, FIELD, -512 + z * 256);
    const plateIndex = [];
    for (let z = 0; z < 5; z++) for (let x = 0; x < 16; x++) { const a = z * 17 + x; plateIndex.push(a, a + 17, a + 18, a, a + 18, a + 1); }
    this.plate = { count: plateIndex.length, vao: G.vertexArray([[0, G.buffer(new Float32Array(plate)), 3, gl.FLOAT, false, 12, 0]], G.buffer(new Uint16Array(plateIndex), gl.ELEMENT_ARRAY_BUFFER)) };

    const count = bridge.Props(), data = this.game.bulkFloats(count * 6), kinds = new Map();
    for (let i = 0; i < count; i++) {
      const [kind, x, y, z, heading, scale] = data.subarray(i * 6, i * 6 + 6);
      const name = PROPS[kind];
      if (!kinds.has(name)) kinds.set(name, []);
      kinds.get(name).push(x, y, z, scale, Math.sin(heading), Math.cos(heading), 0, 0);
    }
    this.props = [];
    const place = (mesh, list, extra = {}) => {
      const m = this.meshes[mesh], buffer = G.buffer(new Float32Array(list), gl.ARRAY_BUFFER, extra.dynamic ? gl.DYNAMIC_DRAW : gl.STATIC_DRAW);
      const instances = [[5, buffer, 4, gl.FLOAT, false, 32, 0, 1], [6, buffer, 4, gl.FLOAT, false, 32, 16, 1]];
      return { mesh: m, vao: this.meshArray(m, instances), buffer, list: new Float32Array(list), count: list.length / 8, ...extra };
    };
    for (const [name, list] of kinds) {
      if (name === 'ParkedAircraft') this.parked = [place('KestrelParked_LOD0', list), place('KestrelParked_LOD1', list)];
      else this.props.push(place(name, list));
    }
    this.cloth = place('WindsockCloth', kinds.get('Windsock'), { dynamic: true });

    const lamps = bridge.Lamps();
    this.lamps = { count: lamps, buffer: G.buffer(new Float32Array(this.game.bulkFloats(lamps * 12))) };
    this.lamps.vao = this.lampArray(this.lamps.buffer);
    this.lamps.built = 0;

    bridge.Ocean();
    const [vertices, indices] = this.game.lists, positions = new Float32Array(this.game.bulkFloats(vertices * 3)), index = new Uint16Array(this.game.bulkInts(vertices * 3, indices));
    this.ocean = { count: indices, vao: G.vertexArray([[0, G.buffer(positions), 3, gl.FLOAT, false, 12, 0]], G.buffer(index, gl.ELEMENT_ARRAY_BUFFER)) };
  }

  lampArray(buffer) {
    const gl = this.gl;
    return G.vertexArray([[0, this.corners, 2, gl.FLOAT, false, 8, 0], [5, buffer, 4, gl.FLOAT, false, 48, 0, 1], [6, buffer, 4, gl.FLOAT, false, 48, 16, 1],
      [7, buffer, 4, gl.FLOAT, false, 48, 32, 1]], this.quadIndices);
  }

  buildDynamic() {
    const gl = this.gl;
    this.puffs = { buffer: G.buffer(null) };
    this.puffs.vao = G.vertexArray([[0, this.corners, 2, gl.FLOAT, false, 8, 0], [5, this.puffs.buffer, 4, gl.FLOAT, false, 32, 0, 1], [6, this.puffs.buffer, 4, gl.FLOAT, false, 32, 16, 1]], this.quadIndices);
    this.trails = { buffer: G.buffer(null) };
    this.trails.vao = G.vertexArray([[0, this.trails.buffer, 3, gl.FLOAT, false, 24, 0], [1, this.trails.buffer, 3, gl.FLOAT, false, 24, 12]]);
    this.ownLamps = { buffer: G.buffer(null) };
    this.ownLamps.vao = this.lampArray(this.ownLamps.buffer);
    const places = G.buffer(null), lamps = G.buffer(null);
    this.fight = { places, lamps, lampArray: this.lampArray(lamps), count: 0, models: FIGHT.map(name => {
      const mesh = this.meshes[name], instances = [[5, places, 4, gl.FLOAT, false, 32, 0, 1], [6, places, 4, gl.FLOAT, false, 32, 16, 1]];
      return { name, mesh, vao: this.meshArray(mesh, instances), first: 0, count: 0 };
    }) };
    const lines = () => {
      const vertices = G.buffer(null), indices = G.buffer(null, gl.ELEMENT_ARRAY_BUFFER);
      const vao = G.vertexArray([[0, vertices, 2, gl.FLOAT, false, 20, 0], [1, vertices, 2, gl.FLOAT, false, 20, 8], [2, vertices, 4, gl.UNSIGNED_BYTE, true, 20, 16]], indices);
      return { vertices, indices, vao };
    };
    this.lineSets = [lines(), lines(), lines(), lines()];
    this.points = Object.fromEntries(this.rig.points.map(p => [p.name, [p.position.y, -p.position.z, p.position.x]]));
  }

  // --- Terrain and trees that come and go ---------------------------------------------------------------------------------

  /** Builds missing ground and trees for at most the given time and removes what is out of range. Returns how many it built. */
  stream(budgetMs) {
    const gl = this.gl, { bridge } = this.game, q = this.quality, until = performance.now() + budgetMs;
    bridge.Stream(q.detail, q.trees);
    let l = this.game.lists, at = 3;
    const [released, visibleChunks, visibleTiles] = [l[0], l[1], l[2]];
    for (let i = 0; i < released; i++) {
      const id = l[at++], c = this.chunks.get(id) ?? this.tiles.get(id);
      if (!c) continue;
      c.buffers.forEach(b => gl.deleteBuffer(b));
      c.arrays.forEach(a => gl.deleteVertexArray(a));
      this.chunks.delete(id);
      this.tiles.delete(id);
    }
    this.visibleChunks = [];
    for (let i = 0; i < visibleChunks; i++) this.visibleChunks.push(this.chunks.get(l[at++]));
    this.visibleTiles = [];
    for (let i = 0; i < visibleTiles; i++) this.visibleTiles.push(this.tiles.get(l[at++]));

    let built = 0;
    while ((performance.now() < until || built === 0) && (this.addChunk() || this.addTile())) built++;
    return built;
  }

  addChunk() {
    const gl = this.gl, id = this.game.bridge.BuildChunk();
    if (!id) return false;
    const [level, x, z, count] = this.game.lists, s = this.game.state, size = 512 * 2 ** level;
    const vertices = G.buffer(this.game.chunk);
    const buffers = [vertices];
    let index = this.standardIndices, total = this.standardCount;
    if (count) {
      gl.bindVertexArray(null);
      index = G.buffer(new Uint16Array(this.game.chunkIndices(count)), gl.ELEMENT_ARRAY_BUFFER);
      buffers.push(index);
      total = count;
    }
    const vao = G.vertexArray([[0, vertices, 3, gl.FLOAT, false, 12, 0]], index);
    this.chunks.set(id, { vao, count: total, east: x * size, north: z * size, size, low: s[AT.low] - 2, high: s[AT.high], buffers, arrays: [vao] });
    return true;
  }

  addTile() {
    const gl = this.gl, id = this.game.bridge.BuildTrees();
    if (!id) return false;
    const [x, z, conifers, broadleaves] = this.game.lists, s = this.game.state;
    const buffer = G.buffer(this.game.bulkFloats((conifers + broadleaves) * 4));
    const make = (mesh, skip) => this.meshArray(this.meshes[mesh], [[5, buffer, 4, gl.FLOAT, false, 16, skip * 16, 1]]);
    const kinds = [];
    if (conifers) kinds.push({ count: conifers, shape: this.trees.conifer, lods: ['Conifer_LOD0', 'Conifer_LOD1'].map(m => ({ mesh: this.meshes[m], vao: make(m, 0) })) });
    if (broadleaves) kinds.push({ count: broadleaves, shape: this.trees.broadleaf, lods: ['Broadleaf_LOD0', 'Broadleaf_LOD1'].map(m => ({ mesh: this.meshes[m], vao: make(m, conifers) })) });
    this.tiles.set(id, { east: x * 512, north: z * 512, low: s[AT.low], high: s[AT.high] + 22, kinds, buffers: [buffer], arrays: kinds.flatMap(k => k.lods.map(l => l.vao)) });
    return true;
  }

  // --- Targets -------------------------------------------------------------------------------------------------------------

  /** Size of the page in CSS pixels. Lines are drawn at full resolution, the scene at a share of it. */
  resize(width, height, ratio) {
    const w = Math.round(width * Math.min(ratio, 3)), h = Math.round(height * Math.min(ratio, 3));
    if (this.canvas.width !== w || this.canvas.height !== h) {
      this.canvas.width = w;
      this.canvas.height = h;
    }
    this.points2d = [width, height];
    this.full = [width * Math.min(ratio, 2), height * Math.min(ratio, 2)];
    this.fit();
  }

  fit() {
    const q = this.quality, w = Math.max(16, Math.round(this.full[0] * this.scale / 8) * 8), h = Math.max(16, Math.round(this.full[1] * this.scale / 8) * 8);
    const samples = Math.min(q.samples, this.maxSamples), key = `${w} ${h} ${this.level}`;
    if (key === this.key) return;
    this.key = key;
    [this.scene, this.lit, this.front, this.volume, this.mirror, ...(this.bloom ?? [])].forEach(G.dropTarget);
    this.scene = G.renderTarget(w, h, { depth: true, samples });
    this.lit = G.renderTarget(w, h);
    this.front = G.overDepth(this.lit, this.scene);
    this.volume = G.renderTarget(Math.ceil(w * q.volume), Math.ceil(h * q.volume));
    this.mirror = q.reflection > 0 ? G.renderTarget(Math.ceil(w * q.reflection), Math.ceil(h * q.reflection), { depth: true, mips: 6, filter: 'LINEAR_MIPMAP_LINEAR' }) : null;
    this.bloom = [];
    for (let i = 0, bw = w >> 1, bh = h >> 1; i < 6 && bh > 4; i++, bw >>= 1, bh >>= 1) this.bloom.push(G.renderTarget(bw, bh));
  }

  // --- One frame -----------------------------------------------------------------------------------------------------------

  draw(time, { hud = true } = {}) {
    const gl = this.gl, s = this.game.state, vec = at => [s[at], s[at + 1], s[at + 2]];
    this.fit();
    this.frame++;
    this.now = time;
    const origin = this.origin = [s[AT.originEast], 0, s[AT.originNorth]];
    const eye = this.eye = vec(AT.eye), cockpit = s[AT.camera] === CAMERA.cockpit;
    const { width, height } = this.scene;
    const tanY = Math.tan(s[AT.fov] * Math.PI / 360), tanX = tanY * width / height;
    const ground = Math.max(0, eye[1] - Math.max(0, s[AT.altitude] / 3.28084 - s[AT.radarAltitude] / 3.28084));
    const near = Math.min(5, 1.1 + ground * 0.05), far = 130000;
    this.cockpit = cockpit;
    const camera = { eye, right: vec(AT.right), up: vec(AT.up), forward: vec(AT.forward), tanX, tanY, near, far, width, height };
    // One matrix for places in render space, which decides what is visible, and one for places relative to the eye, which draws.
    const lens = G.perspective(tanX, tanY, near, far), seen = vec(AT.body), shift = v => v.map((x, i) => x + eye[i]);
    camera.matrix = G.multiply(lens, G.viewMatrix(eye, camera.right, camera.up, camera.forward));
    camera.fromEye = G.multiply(lens, G.viewMatrix(HERE, camera.right, camera.up, camera.forward));
    this.crashed = s[AT.phase] > 0;
    // The aircraft, and what has come off it or is left of it. `seen` counts from the eye, `at` from the render origin.
    this.body = { seen, at: shift(seen), axes: new Float32Array([...vec(AT.bodyRight), ...vec(AT.bodyUp), ...vec(AT.bodyForward)]), bones: this.game.bones, scorch: 0, parts: HULL, flown: true };
    this.pieces = this.game.pieces.map(p => ({ ...p, at: shift(p.seen) }));
    this.wounds = s.slice(AT.wounds, AT.wounds + 32);
    this.exposure = s[AT.exposure];

    const wind = Math.hypot(s[AT.windEast], s[AT.windNorth]);
    const toward = wind > 0.05 ? [s[AT.windEast] / wind, s[AT.windNorth] / wind] : [1, 0];
    this.globals = {
      _BH_Origin: [origin[0], 0, origin[2], time % 3600], _BH_Eye: [...eye, 0],
      _BH_LightDir: [...vec(AT.light), 0], _BH_LightColor: [...vec(AT.lightColor), 0], _BH_SunDir: [...vec(AT.sun), s[AT.stars]],
      _BH_Zenith: [...vec(AT.zenith), 0], _BH_Horizon: [...vec(AT.horizon), 0], _BH_Glow: [...vec(AT.glow), 0],
      _BH_AmbientSky: [...vec(AT.ambientSky), 0], _BH_AmbientGround: [...vec(AT.ambientGround), 0],
      _BH_Air: [s[AT.haze], 0, s[AT.lamps], s[AT.wetness]], _BH_Cloud: [s[AT.cover], s[AT.cloudBase], s[AT.cloudTop], 1],
      _BH_Drift: [s[AT.driftEast], s[AT.driftNorth], ...toward], _BH_Sea: [s[AT.waves], s[AT.whiteCaps], 0, 0],
      _BH_GradeShadows: [...vec(AT.shadows), s[AT.exposure]], _BH_GradeHighlights: [...vec(AT.highlights), s[AT.saturation]],
    };
    this.windSpeed = wind;
    this.windHeading = Math.atan2(toward[0], toward[1]);

    gl.enable(gl.DEPTH_TEST);
    gl.depthFunc(gl.LEQUAL);
    gl.enable(gl.CULL_FACE);
    gl.disable(gl.BLEND);
    this.updateMoving(s);
    this.drawShadows(eye);
    this.drawMirror(camera);
    this.drawScene(camera);
    this.drawVolume(camera);
    this.drawEffects(camera);
    this.drawBloom();
    this.drawPicture();
    if (hud) this.drawOverlay(cockpit);
  }

  updateMoving(s) {
    const gl = this.gl, upload = (buffer, data) => { gl.bindBuffer(gl.ARRAY_BUFFER, buffer); gl.bufferData(gl.ARRAY_BUFFER, data, gl.STREAM_DRAW); };
    // Windsocks: the cloth hangs down in still air and stands out from about 15 knots.
    const droop = 1.35 * Math.exp(-this.windSpeed / 3.2) + 0.05 * Math.sin(this.now * 1.7), list = this.cloth.list;
    for (let i = 0; i < list.length; i += 8) {
      list[i + 4] = Math.sin(this.windHeading + 0.12 * Math.sin(this.now * 0.9 + i));
      list[i + 5] = Math.cos(this.windHeading + 0.12 * Math.sin(this.now * 0.9 + i));
      list[i + 6] = droop;
    }
    if (!this.cloth.raised) { for (let i = 1; i < list.length; i += 8) list[i] += 7.6; this.cloth.raised = true; }
    upload(this.cloth.buffer, list);

    this.puffs.count = s[AT.puffs];
    if (this.puffs.count) upload(this.puffs.buffer, this.game.puffs(this.puffs.count));
    this.trails.count = s[AT.trailVertices];
    if (this.trails.count) {
      upload(this.trails.buffer, this.game.trails(this.trails.count));
      this.trails.parts = Array.from(this.game.trailCounts);
    }

    if (this.lamps.built !== s[AT.lampGroups]) {
      // In the story somebody switches lamps off, and on again. There are always as many of them.
      this.lamps.built = s[AT.lampGroups];
      upload(this.lamps.buffer, this.game.bulkFloats(this.game.bridge.Lamps() * 12));
    }
    upload(this.ownLamps.buffer, s.subarray(AT.ownLamps, AT.ownLamps + OWN_LAMPS * 12));

    const fight = this.fight;
    upload(fight.places, this.game.fightModels);
    let first = 0;
    this.game.fightCounts.forEach((count, i) => {
      Object.assign(fight.models[i], { first, count });
      first += count;
    });
    fight.count = s[AT.fightLamps];
    if (fight.count) upload(fight.lamps, this.game.fightLamps(fight.count));
  }

  /** Targets, fighters, missiles and bombs. All stand in one buffer, sorted by kind. */
  drawFight(standing = false) {
    const gl = this.gl;
    for (const m of this.fight.models) {
      if (!m.count || (standing && !STANDS(m.name))) continue;
      gl.bindVertexArray(m.vao);
      gl.bindBuffer(gl.ARRAY_BUFFER, this.fight.places);
      gl.vertexAttribPointer(5, 4, gl.FLOAT, false, 32, m.first * 32);
      gl.vertexAttribPointer(6, 4, gl.FLOAT, false, 32, m.first * 32 + 16);
      gl.drawElementsInstanced(gl.TRIANGLES, m.mesh.indices, gl.UNSIGNED_SHORT, m.mesh.indexAt, m.count);
    }
  }

  /** A point of the aircraft (right, up, forward) in render space. */
  toWorld(p) {
    const a = this.body.axes, at = this.body.at;
    return [0, 1, 2].map(i => a[i] * p[0] + a[3 + i] * p[1] + a[6 + i] * p[2] + at[i]);
  }

  // --- Shadows -------------------------------------------------------------------------------------------------------------

  lightView(centre, half, back, ahead, texels) {
    const l = this.globals._BH_LightDir, forward = [-l[0], -l[1], -l[2]];
    const right = G.unit(G.cross([0, 1, 0], forward)), up = G.cross(forward, right);
    // Whole texels only: otherwise edges crawl while the camera moves.
    const step = 2 * half / texels, a = Math.round(G.dot(centre, right) / step) * step, b = Math.round(G.dot(centre, up) / step) * step, c = G.dot(centre, forward);
    const eye = [0, 1, 2].map(i => right[i] * a + up[i] * b + forward[i] * c);
    const lens = G.orthographic(half, half, -back, ahead), m = G.multiply(lens, G.viewMatrix(eye, right, up, forward));
    const bias = new Float32Array([0.5, 0, 0, 0, 0, 0.5, 0, 0, 0, 0, 0.5, 0, 0.5, 0.5, 0.5, 1]);
    return { matrix: m, lookup: G.multiply(bias, m), uniforms: {
      uViewProjection: G.multiply(lens, G.viewMatrix(HERE, right, up, forward)), _BH_Eye: [...eye, 0],
    } };
  }

  /** How a body lies for whoever looks from `eye`. The player's own eye gets the exact places: single precision is too coarse for a cockpit 15 km up. */
  pose(body, eye) {
    return { uAxes: body.axes, uBones: body.bones, uScorch: body.scorch, _BH_Wounds: this.wounds, uBodyAt: eye === this.eye ? body.seen : G.minus(body.at, eye) };
  }

  drawShadows(eye) {
    const gl = this.gl, p = this.programs, at = this.body.at, [half, lift] = this.crashed ? WRECK_SHADOW : NEAR_SHADOW;
    gl.colorMask(false, false, false, false);
    gl.enable(gl.POLYGON_OFFSET_FILL);
    gl.disable(gl.CULL_FACE);
    // Deep enough to reach the ground from any height at which the shadow is still worth seeing.
    const near = this.lightView(at, half, 60, 5000, 2048);
    G.drawInto(this.shadowNear);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    gl.polygonOffset(1.5, 2);
    G.use(p.depthSkinned, {}, near.uniforms);
    for (const body of this.crashed ? this.pieces : [this.body]) {
      if (Math.hypot(...G.minus(body.at, at)) > half + 12) continue;
      G.set(p.depthSkinned, this.pose(body, near.uniforms._BH_Eye));
      for (const m of body.flown ? ['Airframe_LOD0.Kestrel', 'Airframe_LOD1.KestrelBurner', 'Pilot'] : ['Airframe_LOD1.Kestrel']) this.drawMesh(this.meshes[m]);
    }

    // Shadows of buildings and trees stay valid while the camera is near where they were drawn.
    const w = this.wide, origin = this.origin, light = this.globals._BH_LightDir;
    const here = [eye[0] + origin[0], Math.max(0, Math.min(eye[1], 200)), eye[2] + origin[2]];
    const stale = !w.valid || w.origin[0] !== origin[0] || w.origin[2] !== origin[2] || Math.hypot(here[0] - w.at[0], here[2] - w.at[2]) > 70
      || G.dot(light, w.light) < 0.99998 || w.trees !== this.visibleTiles.length || w.targets !== this.game.state[AT.targets];
    if (stale) {
      Object.assign(w, { valid: true, origin, at: here, light: [...light], trees: this.visibleTiles.length, targets: this.game.state[AT.targets] });
      const centre = [here[0] - origin[0], 28, here[2] - origin[2]];
      w.view = this.lightView(centre, 560, 900, 900, 2048);
      G.drawInto(this.shadowWide);
      gl.clear(gl.DEPTH_BUFFER_BIT);
      gl.polygonOffset(2, 3);
      G.use(p.depthParked, {}, { ...w.view.uniforms, uAt: origin });
      for (const b of [...this.props, this.parked[1]]) this.drawInstances(b);
      this.drawFight(true);
      const planes = G.frustum(w.view.matrix);
      G.use(p.depthTrees, {}, { ...this.globals, ...w.view.uniforms, uTree: [1, 1, 1e6, 2e6] });
      this.drawTrees(p.depthTrees, planes, centre, { near: 0, range: 800 });
    }
    gl.enable(gl.CULL_FACE);
    gl.disable(gl.POLYGON_OFFSET_FILL);
    gl.colorMask(true, true, true, true);
    this.shadowUniforms = { uShadowNearMatrix: near.lookup, uShadowWideMatrix: w.view.lookup, uShadowInfo: [1 / 2048, 1 / 2048, lift, 1] };
  }

  // --- The world seen by any camera ----------------------------------------------------------------------------------------------

  cameraUniforms(c, clip) {
    return {
      ...this.globals, ...this.shadowUniforms, _BH_Eye: [...c.eye, 0], uViewProjection: c.fromEye, uRight: c.right, uUp: c.up, uForward: c.forward,
      uLens: [c.tanX, c.tanY, c.near, c.far], uTarget: [c.width, c.height, 1 / c.width, 1 / c.height], uClipHeight: clip,
      ...this.pose(this.body, c.eye), uAt: this.origin, uMirrorsField: 0, uBeam: BLACK, uBeamDir: BLACK, uPixel: 2 * c.tanY / c.height,
    };
  }

  drawMesh(m) {
    this.gl.bindVertexArray(m.vao);
    this.gl.drawElements(this.gl.TRIANGLES, m.indices, this.gl.UNSIGNED_SHORT, m.indexAt);
  }

  drawInstances(b) {
    this.gl.bindVertexArray(b.vao);
    this.gl.drawElementsInstanced(this.gl.TRIANGLES, b.mesh.indices, this.gl.UNSIGNED_SHORT, b.mesh.indexAt, b.count);
  }

  drawTrees(program, planes, eye, { near, range }) {
    const gl = this.gl;
    for (const t of this.visibleTiles) {
      const x = t.east - this.origin[0], z = t.north - this.origin[2];
      if (!G.boxVisible(planes, [x, t.low, z], [x + 512, t.high, z + 512])) continue;
      const dx = Math.max(x - eye[0], eye[0] - x - 512, 0), dz = Math.max(z - eye[2], eye[2] - z - 512, 0), distance = Math.hypot(dx, dz, Math.max(0, eye[1] - t.high));
      if (distance > range) continue;
      gl.uniform3f(program.at.uChunk, x, 0, z);
      for (const k of t.kinds) {
        const lod = k.lods[distance < near ? 0 : 1];
        gl.uniform4f(program.at.uTree, k.shape[0], k.shape[1], range * 0.72, range * 0.98);
        gl.bindVertexArray(lod.vao);
        gl.drawElementsInstanced(gl.TRIANGLES, lod.mesh.indices, gl.UNSIGNED_SHORT, lod.mesh.indexAt, k.count);
      }
    }
  }

  /** Ground, buildings, trees and aircraft. `mirror` leaves out what a rippled reflection would not show. */
  drawSolids(c, uniforms, mirror) {
    const gl = this.gl, p = this.programs, maps = this.library, planes = G.frustum(c.matrix), origin = this.origin;
    const own = (!this.cockpit || mirror) && !this.crashed;
    for (const body of own ? [this.body, ...this.pieces] : this.pieces) {
      if (this.sees(planes, body)) this.drawAirframe({ ...uniforms, ...this.pose(body, c.eye) }, body, mirror ? 2 : this.detail(body, c));
    }

    G.use(p.props, maps, uniforms);
    for (const b of this.props) this.drawInstances(b);
    this.drawFight();
    if (!mirror) {
      gl.disable(gl.CULL_FACE);
      G.use(p.cloth, maps, uniforms);
      this.drawInstances(this.cloth);
      gl.enable(gl.CULL_FACE);
    }
    const apron = Math.hypot(c.eye[0] + origin[0], c.eye[1] - FIELD, c.eye[2] + origin[2] - 392);
    G.use(p.aircraftParked, { ...maps, ...this.maps.kestrel }, { ...uniforms, uGlowPower: 0, uInterior: 0 });
    this.drawInstances(this.parked[!mirror && apron < 420 ? 0 : 1]);

    if (!mirror) {
      G.use(p.trees, maps, uniforms);
      this.drawTrees(p.trees, planes, c.eye, { near: 260, range: this.quality.trees });
    }

    const low = [-2048 - origin[0], FIELD - 1, -512 - origin[2]], high = [2048 - origin[0], FIELD + 1, 768 - origin[2]];
    if (G.boxVisible(planes, low, high)) {
      G.use(p.airfield, maps, { ...uniforms, uChunk: [-origin[0], 0, -origin[2]] });
      gl.bindVertexArray(this.plate.vao);
      gl.drawElements(gl.TRIANGLES, this.plate.count, gl.UNSIGNED_SHORT, 0);
    }

    G.use(p.terrain, maps, { ...uniforms, uTreeFade: mirror ? [0, 1] : [this.quality.trees * 0.55, this.quality.trees * 0.9] });
    for (const t of this.visibleChunks) {
      const x = t.east - origin[0], z = t.north - origin[2];
      if (!G.boxVisible(planes, [x, t.low, z], [x + t.size, t.high, z + t.size])) continue;
      gl.uniform3f(p.terrain.at.uChunk, x, 0, z);
      gl.bindVertexArray(t.vao);
      gl.drawElements(gl.TRIANGLES, t.count, gl.UNSIGNED_SHORT, 0);
    }
  }

  sees(planes, body) {
    const reach = 11, at = body.at;
    return G.boxVisible(planes, at.map(v => v - reach), at.map(v => v + reach));
  }

  detail(body, c) {
    const d = Math.hypot(...G.minus(c.eye, body.at)) * c.tanY / 0.45;
    return d < 45 ? 0 : d < 130 ? 1 : 2;
  }

  /** An aircraft or a piece of one; the bones of whatever is missing have shrunk to nothing. The seat of a wreck is empty. */
  drawAirframe(uniforms, body, lod) {
    const s = this.game.state, maps = this.library, p = this.programs;
    G.use(p.aircraftSkinned, { ...maps, ...this.maps.kestrel }, { ...uniforms, uGlowPower: body.flown ? 1.5 : 0, uInterior: 0 });
    this.drawMesh(this.meshes[`Airframe_LOD${lod}.Kestrel`]);
    if (!(body.parts & HULL)) return;
    if (lod < 2) {
      G.use(p.aircraftSkinned, { ...maps, ...this.maps.kestrelcockpit }, { ...uniforms, uGlowPower: body.flown ? 0.6 + 0.8 * s[AT.lamps] : 0, uInterior: 1 });
      this.drawMesh(this.meshes[lod === 0 ? 'Cockpit' : 'Cockpit_LOD1']);
      if (body.flown) this.drawMesh(this.meshes.Pilot);
    }
    G.use(p.burner, maps, { ...uniforms, uEngine: body.flown ? [s[AT.burner], s[AT.power], 0] : HERE });
    this.drawMesh(this.meshes[`Airframe_LOD${lod}.KestrelBurner`]);
  }

  drawSky(uniforms, clouds) {
    const gl = this.gl;
    gl.disable(gl.CULL_FACE);
    G.use(clouds ? this.programs.skyClouds : this.programs.sky, this.library, { ...uniforms, uSteps: [clouds, 0, this.frame % 64, 0] });
    gl.bindVertexArray(this.empty);
    gl.depthMask(false);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    gl.depthMask(true);
    gl.enable(gl.CULL_FACE);
  }

  drawLamps(uniforms) {
    const gl = this.gl, p = this.programs.lamps;
    G.use(p, this.library, uniforms);
    for (const [vao, count] of [[this.lamps.vao, this.lamps.count], [this.ownLamps.vao, OWN_LAMPS], [this.fight.lampArray, this.fight.count]]) {
      if (!count) continue;
      gl.bindVertexArray(vao);
      gl.drawElementsInstanced(gl.TRIANGLES, 6, gl.UNSIGNED_SHORT, 0, count);
    }
  }

  // --- Reflections ------------------------------------------------------------------------------------------------------------

  drawMirror(c) {
    const gl = this.gl, q = this.quality, s = this.game.state, eye = c.eye;
    const wetField = s[AT.wetness] > 0.3 && eye[1] < FIELD + 60 && Math.abs(eye[0] + this.origin[0]) < 2600 && Math.abs(eye[2] + this.origin[2]) < 1100;
    // One mirror per frame: the wet runway when low above it, otherwise the sea, which matters less from high up.
    const height = wetField ? FIELD : 0, share = wetField ? 1 : 1 - Math.min(1, Math.max(0, (eye[1] - 900) / 900));
    this.mirrorsField = wetField;
    this.mirrorShare = 0;
    this.library._BH_Reflection = this.library.uMirror = this.blank;
    if (!this.mirror || share <= 0) return;
    this.mirrorShare = share;
    const flip = v => [v[0], -v[1], v[2]];
    const reflect = raise => new Float32Array([1, 0, 0, 0, 0, -1, 0, 0, 0, 0, 1, 0, 0, raise, 0, 1]);
    const below = [eye[0], 2 * height - eye[1], eye[2]];
    const m = {
      ...c, eye: below, right: flip(c.right), up: flip(c.up), forward: flip(c.forward),
      width: this.mirror.width, height: this.mirror.height, matrix: G.multiply(c.matrix, reflect(2 * height)), fromEye: G.multiply(c.fromEye, reflect(0)),
    };
    G.drawInto(this.mirror);
    gl.frontFace(gl.CCW);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    const uniforms = this.cameraUniforms(m, height + 0.02);
    // No light shaft pass here, so the haze has to glow by itself.
    uniforms._BH_Air = [uniforms._BH_Air[0], 1, uniforms._BH_Air[2], uniforms._BH_Air[3]];
    this.drawSolids(m, uniforms, true);
    this.drawSky(uniforms, q.mirrorClouds);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE);
    gl.depthMask(false);
    gl.disable(gl.CULL_FACE);
    this.drawLamps(uniforms);
    if (!this.crashed && s[AT.burner] > 0.01) this.drawPlume(uniforms, null);
    gl.depthMask(true);
    gl.disable(gl.BLEND);
    gl.frontFace(gl.CW);
    gl.enable(gl.CULL_FACE);
    gl.bindTexture(gl.TEXTURE_2D, this.mirror.color.id);
    gl.generateMipmap(gl.TEXTURE_2D);
  }

  // --- Main picture -----------------------------------------------------------------------------------------------------------

  drawScene(c) {
    const gl = this.gl, p = this.programs, s = this.game.state, maps = this.library;
    gl.frontFace(gl.CW);
    G.drawInto(this.scene);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    gl.depthRange(CUT, 1);
    const uniforms = this.cameraUniforms(c, -1000);
    if (this.mirrorShare > 0) {
      maps._BH_Reflection = maps.uMirror = this.mirror.color;
      uniforms._BH_Sea = [s[AT.waves], s[AT.whiteCaps], this.mirrorsField ? 0 : this.mirrorShare, 0];
      uniforms.uMirrorsField = this.mirrorsField ? 1 : 0;
    }
    uniforms.uBeam = [...s.subarray(AT.beamFrom, AT.beamFrom + 3), s[AT.beam]];
    uniforms.uBeamDir = [...s.subarray(AT.beamDirection, AT.beamDirection + 3), 0];

    this.drawSolids(c, uniforms, false);
    this.drawSky(uniforms, 0);

    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    G.use(p.ocean, maps, uniforms);
    gl.bindVertexArray(this.ocean.vao);
    gl.drawElements(gl.TRIANGLES, this.ocean.count, gl.UNSIGNED_SHORT, 0);

    gl.disable(gl.BLEND);
    if (this.cockpit) this.drawCockpit(c, uniforms);
    gl.depthRange(0, 1);
    G.resolve(this.scene);
    this.sceneUniforms = uniforms;
  }

  /** Everything see-through, premultiplied. It comes after the clouds, which would otherwise cover it even from behind. */
  drawEffects(c) {
    const gl = this.gl, p = this.programs, s = this.game.state, maps = this.library, uniforms = this.sceneUniforms;
    gl.enable(gl.DEPTH_TEST);
    gl.depthMask(false);
    gl.depthRange(CUT, 1);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    G.drawInto(this.front);
    if (this.trails.count) {
      G.use(p.ribbon, maps, uniforms);
      gl.bindVertexArray(this.trails.vao);
      let at = 0;
      for (const count of this.trails.parts) {
        if (count > 2) gl.drawArrays(gl.TRIANGLE_STRIP, at, count);
        at += count;
      }
    }
    // Smoke, vapour and flame read the depth themselves: they end softly at a surface instead of being cut by it.
    const flying = !this.crashed, depth = this.scene.depth;
    G.drawInto(this.lit);
    if (this.puffs.count) {
      G.use(p.puffs, { ...maps, uDepth: depth }, uniforms);
      gl.bindVertexArray(this.puffs.vao);
      gl.drawElementsInstanced(gl.TRIANGLES, 6, gl.UNSIGNED_SHORT, 0, this.puffs.count);
    }
    if (flying && s[AT.vapour] > 0.01) this.drawBox(p.vapour, uniforms, [0, 0, 0], [-4.4, 0.05, -4.2], [4.4, 1.5, 1.7], s[AT.vapour], depth);
    if (flying && s[AT.burner] > 0.01) this.drawPlume(uniforms, depth);
    G.drawInto(this.front);
    // Fire bursts the glass of a wreck.
    const glazed = this.pieces.filter(piece => (piece.parts & HULL) && piece.scorch < 0.5);
    if (flying && !this.cockpit) glazed.push(this.body);
    gl.enable(gl.CULL_FACE);
    for (const body of glazed) {
      const canopy = this.meshes[`Canopy_LOD${Math.min(this.detail(body, c), 1)}`];
      G.use(p.glass, maps, { ...uniforms, ...this.pose(body, c.eye), uGlass: [1, 1, 0] });
      gl.cullFace(gl.FRONT);
      this.drawMesh(canopy);
      gl.cullFace(gl.BACK);
      this.drawMesh(canopy);
    }
    gl.disable(gl.CULL_FACE);
    gl.blendFunc(gl.ONE, gl.ONE);
    this.drawLamps(uniforms);
    if (this.cockpit) this.drawCockpitGlass(c, uniforms);
    gl.depthMask(true);
    gl.depthRange(0, 1);
    gl.disable(gl.DEPTH_TEST);
    gl.disable(gl.BLEND);
    gl.disable(gl.CULL_FACE);
  }

  /** A box around a point of the aircraft, all in its axes: right, up, forward. */
  drawBox(program, uniforms, at, low, high, strength, depth) {
    const gl = this.gl;
    G.use(program, { ...this.library, uDepth: depth ?? this.blank }, { ...uniforms, uAt: at, uLow: low, uHigh: high, uStrength: [strength, depth ? 1 : 0] });
    gl.bindVertexArray(this.cube);
    // Of the box only the far side is drawn: one ray per pixel, also from inside.
    gl.enable(gl.CULL_FACE);
    gl.cullFace(gl.FRONT);
    gl.drawElements(gl.TRIANGLES, 36, gl.UNSIGNED_SHORT, 0);
    gl.cullFace(gl.BACK);
    gl.disable(gl.CULL_FACE);
  }

  drawPlume(uniforms, depth) {
    this.drawBox(this.programs.plume, uniforms, this.points.NozzleExit, [-0.85, -0.85, -9.5], [0.85, 0.85, 0.05], this.game.state[AT.burner], depth);
  }

  /** The seat view has its own slice of the depth buffer, because it needs detail from five centimetres on. */
  cockpitUniforms(c, uniforms) {
    return { ...uniforms, uViewProjection: G.multiply(G.perspective(c.tanX, c.tanY, 0.05, 40), G.viewMatrix(HERE, c.right, c.up, c.forward)) };
  }

  drawCockpit(c, uniforms) {
    const gl = this.gl, p = this.programs, s = this.game.state, inside = this.cockpitUniforms(c, uniforms);
    gl.depthRange(0, CUT);
    const maps = this.library;
    G.use(p.aircraftSkinned, { ...maps, ...this.maps.kestrelcockpit }, { ...inside, uGlowPower: 0.6 + 0.9 * s[AT.lamps], uInterior: 1 });
    this.drawMesh(this.meshes.Cockpit);
    G.use(p.aircraftSkinned, { ...maps, ...this.maps.kestrel }, { ...inside, uGlowPower: 1.5, uInterior: 0 });
    this.drawMesh(this.meshes['Airframe_LOD0.Kestrel']);
    this.drawScreens(inside.uViewProjection, this.body.seen);
  }

  drawCockpitGlass(c, uniforms) {
    const gl = this.gl, p = this.programs, maps = this.library, inside = this.cockpitUniforms(c, uniforms);
    gl.depthRange(0, CUT);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    G.use(p.glass, maps, { ...inside, uGlass: [0.55, 0.22, 0] });
    this.drawMesh(this.meshes.Canopy_LOD0);
    G.use(p.glass, maps, { ...inside, uGlass: [1, 1, 1] });
    this.drawMesh(this.meshes.Combiner);
  }

  uploadLines(surface) {
    const gl = this.gl, set = this.lineSets[surface], l = this.game.lines(surface);
    gl.bindVertexArray(set.vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, set.vertices);
    gl.bufferData(gl.ARRAY_BUFFER, l.vertices, gl.STREAM_DRAW);
    gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, l.indices, gl.STREAM_DRAW);
    return l.count;
  }

  drawScreens(matrix, body) {
    const gl = this.gl, axes = this.body.axes;
    const turn = v => { const p = [v.y, -v.z, v.x]; return [0, 1, 2].map(i => axes[i] * p[0] + axes[3 + i] * p[1] + axes[6 + i] * p[2]); };
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    gl.disable(gl.CULL_FACE);
    G.use(this.programs.lines, {}, { uStyle: [0, 1.6 / Math.max(this.exposure, 0.05), 0] });
    this.rig.screens.forEach((screen, i) => {
      const count = this.uploadLines(i + 1);
      const right = turn(screen.right), up = turn(screen.up), out = G.cross(up, right), size = screen.size / 100;
      const centre = turn(screen.center);
      const at = [0, 1, 2].map(k => body[k] + centre[k] - (right[k] + up[k]) * screen.size / 2 + out[k] * 0.0008);
      const place = new Float32Array([...right.map(v => v * size), 0, ...up.map(v => v * size), 0, ...out, 0, ...at, 1]);
      gl.uniformMatrix4fv(this.programs.lines.at.uPlace, false, G.multiply(matrix, place));
      gl.drawElements(gl.TRIANGLES, count, gl.UNSIGNED_INT, 0);
    });
    gl.enable(gl.CULL_FACE);
    gl.disable(gl.BLEND);
  }

  // --- From light to picture ----------------------------------------------------------------------------------------------------

  screenPass(program, target, textures, uniforms) {
    const gl = this.gl;
    if (target) G.drawInto(target);
    G.use(program, textures, uniforms);
    gl.bindVertexArray(this.empty);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
  }

  drawVolume(c) {
    const gl = this.gl, p = this.programs, q = this.quality, s = this.game.state;
    gl.disable(gl.DEPTH_TEST);
    gl.disable(gl.CULL_FACE);
    const uniforms = this.cameraUniforms(c, 0), v = this.volume;
    this.screenPass(p.volume, v, { ...this.library, uDepth: this.scene.depth }, { ...uniforms, uSteps: [q.cloudSteps, q.shaftSteps, this.frame % 64, 0] });
    // Hot exhaust bends the light of what lies behind it.
    const project = point => {
      const w = this.toWorld(point), m = c.matrix, [x, y, z] = w, d = m[3] * x + m[7] * y + m[11] * z + m[15];
      return [(m[0] * x + m[4] * y + m[8] * z + m[12]) / d * 0.5 + 0.5, (m[1] * x + m[5] * y + m[9] * z + m[13]) / d * 0.5 + 0.5, d];
    };
    const nozzle = this.points.NozzleExit, a = project(nozzle), b = project([nozzle[0], nozzle[1], nozzle[2] - 14]);
    const seen = !this.cockpit && !this.crashed && a[2] > 2 && b[2] > 2;
    this.screenPass(p.composite, this.lit, { ...this.library, uScene: this.scene.color, uDepth: this.scene.depth, uVolume: v.color }, {
      ...uniforms, uVolumeSize: [v.width, v.height, 1 / v.width, 1 / v.height], uHeat: [a[0], a[1], b[0], b[1]],
      uHeatShape: [seen ? s[AT.heat] : 0, 0.5 * 0.9 / (a[2] * c.tanY), 0.5 * 2.2 / (b[2] * c.tanY), Math.min(a[2], b[2]) - 0.6],
    });
  }

  drawBloom() {
    const gl = this.gl, p = this.programs, b = this.bloom;
    let from = this.lit;
    b.forEach((t, i) => {
      this.screenPass(p.bloomDown, t, { ...this.library, uSource: from.color }, { ...this.globals, uStep: [1 / from.width, 1 / from.height, i === 0 ? 1 : 0, this.exposure] });
      from = t;
    });
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE);
    for (let i = b.length - 2; i >= 0; i--) {
      this.screenPass(p.bloomUp, b[i], { ...this.library, uSource: b[i + 1].color }, { uStep: [1 / b[i + 1].width, 1 / b[i + 1].height, 0.82, 0] });
    }
    gl.disable(gl.BLEND);
  }

  drawPicture() {
    const gl = this.gl, s = this.game.state, t = this.lit;
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.viewport(0, 0, this.canvas.width, this.canvas.height);
    // Sustained hard turns narrow the view, as they do for a pilot.
    const pull = this.cockpit || s[AT.camera] === CAMERA.chase ? Math.max(0, s[AT.load] - 7.4) * 0.16 : 0;
    this.greying = (this.greying ?? 0) + (Math.min(0.42, pull) - (this.greying ?? 0)) * 0.02;
    this.screenPass(this.programs.final, null, { ...this.library, uScene: t.color, uBloom: this.bloom[0].color },
      { ...this.globals, _BH_GradeShape: [s[AT.contrast], 0.085, 0.30, this.greying], uTexel: [t.width, t.height, 1 / t.width, 1 / t.height] });
  }

  drawOverlay(cockpit) {
    const gl = this.gl, [w, h] = this.points2d, count = this.uploadLines(0);
    if (!count) return;
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    G.use(this.programs.lines, {}, { uStyle: [cockpit ? 0.34 : 0.62, 0, 0], uPlace: new Float32Array([2 / w, 0, 0, 0, 0, 2 / h, 0, 0, 0, 0, 1, 0, -1, -1, 0, 1]) });
    gl.bindVertexArray(this.lineSets[0].vao);
    gl.drawElements(gl.TRIANGLES, count, gl.UNSIGNED_INT, 0);
    gl.disable(gl.BLEND);
  }
}
