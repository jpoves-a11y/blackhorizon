// Starts the C# core (compiled to WebAssembly) and gives the page typed views of its memory.

const PUFF_CAPACITY = 320, TRAIL_CAPACITY = 700, EVENT_CAPACITY = 64;

/** Where each value sits in the state block that preview/host/Bridge.cs writes once per frame. `body` counts from the eye. */
export const AT = {
  eye: 0, right: 3, up: 6, forward: 9, fov: 12, originEast: 13, originNorth: 14, moved: 15,
  sun: 16, light: 19, lightColor: 22, zenith: 25, horizon: 28, glow: 31, ambientSky: 34, ambientGround: 37, shadows: 40, highlights: 43,
  haze: 46, stars: 47, lamps: 48, exposure: 49, saturation: 50, contrast: 51, cover: 52, wetness: 53, driftEast: 54, driftNorth: 55, windEast: 56, windNorth: 57,
  body: 58, bodyRight: 61, bodyUp: 64, bodyForward: 67, burner: 70, heat: 71, vapour: 72, strobe: 73, power: 74, gear: 75,
  camera: 76, phase: 77, paused: 78, sinceCrash: 79, knots: 80, altitude: 81, radarAltitude: 82, load: 83, mach: 84, onGround: 85, step: 86, throttle: 87,
  sound: 88, puffs: 107, trailVertices: 108, low: 110, high: 111, cloudBase: 112, cloudTop: 113, waves: 114, whiteCaps: 115, warnings: 116, message: 117,
  bones: 512,
};

export const CAMERA = { chase: 0, cockpit: 1, flyby: 2, orbit: 3, wreck: 4 };

export const CUES = ['click', 'throttleGate', 'throttleGateThrough', 'gearMoving', 'gearLocked', 'gearBlocked', 'liftoff', 'touchdown', 'scrape', 'overStress',
  'crash', 'landed', 'guideStep', 'pauseRequested', 'warning'];

export async function startGame({ aircraft, rig, texts, settings, log, onProgress }) {
  const { dotnet } = await import('./runtime/dotnet.js');
  const runtime = await dotnet.withDiagnosticTracing(false)
    .withModuleConfig({ onDownloadResourceProgress: (done, total) => onProgress?.(done / Math.max(1, total)) }).create();
  const config = runtime.getConfig();
  const exports = await runtime.getAssemblyExports(config.mainAssemblyName);
  const bridge = exports.BlackHorizon.Preview.Bridge;
  bridge.Create(aircraft, rig, texts, settings, log);
  const [state, chunk, chunkIndices, lists, puffs, trails, trailCounts, events, , , bulk] = bridge.Addresses();
  // WebAssembly memory can move when it grows, so views are made when they are needed.
  const view = (address, length, heap) => heap.subarray(address / heap.BYTES_PER_ELEMENT, address / heap.BYTES_PER_ELEMENT + length);
  return {
    bridge,
    get state() { return view(state, 1024, runtime.localHeapViewF32()); },
    get chunk() { return view(chunk, 1221 * 3, runtime.localHeapViewF32()); },
    chunkIndices: count => view(chunkIndices, count, runtime.localHeapViewI32()),
    get lists() { return view(lists, 4096, runtime.localHeapViewI32()); },
    puffs: count => view(puffs, Math.min(count, PUFF_CAPACITY) * 32, runtime.localHeapViewU8()),
    trails: count => view(trails, Math.min(count, TRAIL_CAPACITY) * 20, runtime.localHeapViewU8()),
    get trailCounts() { return view(trailCounts, 3, runtime.localHeapViewI32()); },
    events(count) {
      const data = view(events, EVENT_CAPACITY * 6, runtime.localHeapViewF64()), out = [];
      for (let i = 0; i < count; i++) {
        const [cue, value, cause, x, y, z] = data.subarray(i * 6, i * 6 + 6);
        out.push({ cue: CUES[cue], value, cause, position: [x, y, z] });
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
