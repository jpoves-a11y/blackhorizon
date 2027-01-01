// Starts the C# core (compiled to WebAssembly) and gives the page typed views of its memory.

// Sizes of the shared arrays, as in preview/host/Bridge.cs.
const PUFFS = 512, TRAIL_VERTICES = 4508, TRAILS = 30, FIGHT_MODELS = 48, FIGHT_KINDS = 24, EVENTS = 64, EVENT_SIZE = 8, PIECES = 24, PIECE_HEAD = 16, BONES = 12 * 40;

/** Where each value sits in the state block that preview/host/Bridge.cs writes once per frame. `body` counts from the eye. */
export const AT = {
  eye: 0, right: 3, up: 6, forward: 9, fov: 12, originEast: 13, originNorth: 14, moved: 15,
  sun: 16, light: 19, lightColor: 22, zenith: 25, horizon: 28, glow: 31, ambientSky: 34, ambientGround: 37, shadows: 40, highlights: 43,
  haze: 46, stars: 47, lamps: 48, exposure: 49, saturation: 50, contrast: 51, cover: 52, wetness: 53, driftEast: 54, driftNorth: 55, windEast: 56, windNorth: 57,
  body: 58, bodyRight: 61, bodyUp: 64, bodyForward: 67, burner: 70, heat: 71, vapour: 72, strobe: 73, power: 74, gear: 75,
  camera: 76, phase: 77, paused: 78, sinceCrash: 79, knots: 80, altitude: 81, radarAltitude: 82, load: 83, mach: 84, onGround: 85, step: 86, throttle: 87,
  sound: 88, fightLamps: 106, puffs: 107, trailVertices: 108, lampGroups: 109, low: 110, high: 111, cloudBase: 112, cloudTop: 113, waves: 114, whiteCaps: 115, warnings: 116, message: 117, lost: 118, over: 119,
  beam: 120, beamFrom: 121, beamDirection: 124, targets: 127, ownLamps: 128, wounds: 400, bones: 512,
  // Kind of the page, its revision, share of the time to answer, darkness, gauge, its value, whether the picture stands still, and how often the story was saved.
  story: 992,
};

export const CAMERA = { chase: 0, cockpit: 1, flyby: 2, orbit: 3, wreck: 4, bomb: 5, scene: 6 };

export const CUES = ['click', 'throttleGate', 'throttleGateThrough', 'gearMoving', 'gearLocked', 'gearBlocked', 'liftoff', 'touchdown', 'scrape', 'overStress',
  'crash', 'landed', 'guideStep', 'pauseRequested', 'warning', 'partLost', 'debris', 'repaired', 'cannonShot', 'missileAway', 'bombAway', 'flaresAway', 'lockedOn',
  'weaponRefused', 'explosion', 'targetDestroyed', 'targeted', 'missileComing', 'dodged', 'aircraftHit', 'rearmed', 'fightersComing', 'flyBy', 'skyClear',
  'radio', 'vanished', 'photo', 'signal', 'parcelLanded'];

export async function startGame({ aircraft, rig, texts, weapons, kept, onProgress }) {
  const { dotnet } = await import('./runtime/dotnet.js');
  const runtime = await dotnet.withDiagnosticTracing(false)
    .withModuleConfig({ onDownloadResourceProgress: (done, total) => onProgress?.(done / Math.max(1, total)) }).create();
  const config = runtime.getConfig();
  const exports = await runtime.getAssemblyExports(config.mainAssemblyName);
  const bridge = exports.BlackHorizon.Preview.Bridge;
  const { settings, log } = await kept;                     // The account may take longer than everything else.
  bridge.Create(aircraft, rig, texts, weapons, settings ?? '', log ?? '');
  const [state, chunk, chunkIndices, lists, puffs, trails, trailCounts, events, , , bulk, pieces, fightLamps, fightModels, fightCounts] = bridge.Addresses();
  // WebAssembly memory can move when it grows, so views are made when they are needed.
  const view = (address, length, heap) => heap.subarray(address / heap.BYTES_PER_ELEMENT, address / heap.BYTES_PER_ELEMENT + length);
  const now = new Float32Array(1024);
  return {
    bridge,
    /** A copy: it is looked at all through a frame, and any call in between may move the memory of the core. */
    get state() {
      now.set(view(state, 1024, runtime.localHeapViewF32()));
      return now;
    },
    get chunk() { return view(chunk, 1221 * 3, runtime.localHeapViewF32()); },
    chunkIndices: count => view(chunkIndices, count, runtime.localHeapViewI32()),
    get lists() { return view(lists, 4096, runtime.localHeapViewI32()); },
    /** The moving parts of the player's aircraft. */
    get bones() { return new Float32Array(this.state.subarray(AT.bones, AT.bones + BONES)); },
    /** What has come off an aircraft: where it lies from the eye, its axes and bones, and how much soot is on it. */
    get pieces() {
      const size = PIECE_HEAD + BONES, all = view(pieces, PIECES * size, runtime.localHeapViewF32()), out = [];
      for (let i = 0; i < PIECES * size; i += size) {
        if (all[i]) out.push({ parts: all[i + 1], scorch: all[i + 2], seen: Array.from(all.subarray(i + 4, i + 7)), axes: all.slice(i + 7, i + 16), bones: all.slice(i + PIECE_HEAD, i + size) });
      }
      return out;
    },
    puffs: count => view(puffs, Math.min(count, PUFFS) * 32, runtime.localHeapViewU8()),
    trails: count => view(trails, Math.min(count, TRAIL_VERTICES) * 24, runtime.localHeapViewU8()),
    get trailCounts() { return view(trailCounts, TRAILS, runtime.localHeapViewI32()); },
    /** Lights of the fight, twelve numbers each, and its models: eight numbers each, sorted by kind. */
    fightLamps: count => view(fightLamps, count * 12, runtime.localHeapViewF32()),
    get fightModels() { return view(fightModels, FIGHT_MODELS * 8, runtime.localHeapViewF32()); },
    get fightCounts() { return view(fightCounts, FIGHT_KINDS, runtime.localHeapViewI32()); },
    events(count) {
      const data = view(events, EVENTS * EVENT_SIZE, runtime.localHeapViewF64()), out = [];
      for (let i = 0; i < count; i++) {
        const [cue, value, cause, loudness, parts, x, y, z] = data.subarray(i * EVENT_SIZE, (i + 1) * EVENT_SIZE);
        out.push({ cue: CUES[cue], value, cause, loudness, parts, position: [x, y, z] });
      }
      return out;
    },
    bulkFloats: count => view(bulk, count, runtime.localHeapViewF32()),
    bulkInts: (skip, count) => view(bulk + skip * 4, count, runtime.localHeapViewI32()),
    /** Lines of a surface: 0 overlay, 1 to 3 cockpit displays. */
    lines(surface) {
      const vertices = bridge.Lines(surface), l = this.lists;
      const [count, vertexAt, indexAt] = [l[0], l[1], l[2]];
      return { count, vertices: view(vertexAt, vertices * 20, runtime.localHeapViewU8()), indices: view(indexAt, count, runtime.localHeapViewI32()) };
    },
  };
}
