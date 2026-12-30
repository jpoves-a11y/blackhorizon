// Turns the game's HLSL library (Assets/BlackHorizon/Shaders/Library) into GLSL ES 3.00 and adds the small vertex and
// fragment programs around it. Unity has its own wrappers around the same library.

const PRELUDE = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
precision highp sampler3D;
precision highp sampler2DArray;
precision highp sampler2DShadow;
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define lerp mix
#define frac fract
#define ddx dFdx
#define ddy dFdy
#define atan2(y, x) atan(y, x)
#define saturate(x) clamp(x, 0.0, 1.0)
#define TEXTURE2D(name) uniform sampler2D name
#define TEXTURE2D_ARRAY(name) uniform sampler2DArray name
#define TEXTURE3D(name) uniform sampler3D name
#define SAMPLER(name) precision highp float
#define SAMPLE_TEXTURE2D(t, s, uv) texture(t, uv)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, lod) textureLod(t, uv, lod)
#define SAMPLE_TEXTURE2D_ARRAY(t, s, uv, i) texture(t, vec3(uv, i))
#define SAMPLE_TEXTURE2D_ARRAY_GRAD(t, s, uv, i, gx, gy) textureGrad(t, vec3(uv, i), gx, gy)
#define SAMPLE_TEXTURE3D_LOD(t, s, uvw, lod) textureLod(t, uvw, lod)
`;

const LIBRARY = ['Common', 'Atmosphere', 'Clouds', 'Surface', 'FieldLight', 'Ground', 'Airfield', 'Ocean', 'Effects', 'Grade', 'Lines'];

export async function loadLibrary(base, extension = 'txt') {
  const files = await Promise.all(LIBRARY.map(async name => {
    const response = await fetch(`${base}${name}.${extension}`);
    if (!response.ok) throw new Error(`Shader ${name} is missing (${response.status})`);
    return [name, await response.text()];
  }));
  return Object.fromEntries(files);
}

/** Pastes a library file and everything it includes, each file once. */
function include(library, names, done = new Set()) {
  let out = '';
  for (const name of names) {
    if (done.has(name)) continue;
    done.add(name);
    out += library[name].replace(/^#(ifndef|define) BH_\w+_INCLUDED$|^#endif$/gm, '')
      .replace(/^#include "(\w+)\.hlsl"$/gm, (_, inner) => include(library, [inner], done)) + '\n';
  }
  return out;
}

// --- Shared pieces ---------------------------------------------------------------------------------------------------

const CAMERA = `
uniform mat4 uViewProjection; // from a place relative to the eye to clip space
uniform vec3 uRight, uUp, uForward;
uniform vec4 uLens;      // tan of half the field of view (x, y), near, far
uniform vec4 uTarget;    // size of the picture in pixels, and its inverse
// The parts of the aircraft are placed relative to the eye from the start; see Shaders/Include/View.hlsl.
vec4 seenToClip(vec3 fromEye) { return uViewProjection * vec4(fromEye, 1.0); }
vec4 toClip(vec3 position) { return seenToClip(position - _BH_Eye.xyz); }
`;

const SHADOWS = `
uniform sampler2DShadow uShadowNear, uShadowWide;
uniform mat4 uShadowNearMatrix, uShadowWideMatrix;
uniform vec4 uShadowInfo; // texel sizes (near, wide); metres off the surface at which the near map is read, 0 without one; 1 with a wide map
float soft(sampler2DShadow map, vec3 p, float texel) {
  float sum = 0.0;
  for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) sum += texture(map, vec3(p.xy + vec2(float(x), float(y)) * texel * 1.1, p.z));
  return sum / 9.0;
}
float castShadow(vec3 position, vec3 normal) {
  vec3 a = (uShadowNearMatrix * vec4(position + normal * uShadowInfo.z, 1.0)).xyz;
  if (uShadowInfo.z > 0.0 && all(greaterThan(a, vec3(0.01, 0.01, 0.0))) && all(lessThan(a, vec3(0.99, 0.99, 1.0)))) return soft(uShadowNear, a, uShadowInfo.x);
  vec3 b = (uShadowWideMatrix * vec4(position + normal * 0.35, 1.0)).xyz;
  if (uShadowInfo.w > 0.5 && all(greaterThan(b, vec3(0.0))) && all(lessThan(b, vec3(1.0)))) {
    float fade = smoothstep(0.42, 0.5, max(abs(b.x - 0.5), abs(b.y - 0.5)));
    return mix(soft(uShadowWide, b, uShadowInfo.y), 1.0, fade);
  }
  return 1.0;
}
float sunlight(vec3 position, vec3 normal) { return castShadow(position, normal) * BHCloudShadow(position); }
`;

const OUTPUT = `
layout(location = 0) out vec4 oColor;
`;

const PARKED_OR_SKINNED = `
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec2 aUv;
#ifdef SKINNED
layout(location = 3) in vec2 aBones;
layout(location = 7) in float aShare;
uniform vec4 uBones[120];
#else
layout(location = 5) in vec4 iPlace;
layout(location = 6) in vec4 iTurn;
uniform vec3 uAt;        // of the render origin
#endif
uniform mat3 uAxes;      // columns: right, up, forward of the aircraft
uniform vec3 uBodyAt;    // from the eye to the aircraft
void place(out vec3 fromEye, out vec3 normal) {
#ifdef SKINNED
  int a = int(aBones.x + 0.5) * 3, b = int(aBones.y + 0.5) * 3;
  vec4 p = vec4(aPosition, 1.0), n = vec4(aNormal, 0.0);
  vec4 x = mix(uBones[b], uBones[a], aShare), y = mix(uBones[b + 1], uBones[a + 1], aShare), z = mix(uBones[b + 2], uBones[a + 2], aShare);
  fromEye = uAxes * vec3(dot(x, p), dot(y, p), dot(z, p)) + uBodyAt;
  normal = uAxes * vec3(dot(x, n), dot(y, n), dot(z, n));
#else
  vec3 q = aPosition * iPlace.w, m = aNormal;
  fromEye = vec3(q.x * iTurn.y + q.z * iTurn.x, q.y, q.z * iTurn.y - q.x * iTurn.x) + iPlace.xyz - uAt - _BH_Eye.xyz;
  normal = vec3(m.x * iTurn.y + m.z * iTurn.x, m.y, m.z * iTurn.y - m.x * iTurn.x);
#endif
}
`;

// The cockpit view keeps the first two percent of the depth range for the cockpit itself.
const METRES = `
float metresAhead(float z) {
  float d = max((z - 0.02) / 0.98, 0.0);
  return z >= 1.0 ? 1e6 : z < 0.02 ? 0.0 : uLens.z * uLens.w / (uLens.w - d * (uLens.w - uLens.z));
}
`;

const CLIP = `
uniform float uClipHeight;
`;

// --- Programs --------------------------------------------------------------------------------------------------------

const FULLSCREEN = `
out vec2 vUv;
void main() {
  vec2 p = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2));
  vUv = p;
  gl_Position = vec4(p * 2.0 - 1.0, DEPTH, 1.0);
}`;

const PROGRAMS = {
  sky: {
    use: ['Clouds'],
    vertex: `#define DEPTH 1.0\n${CAMERA}${FULLSCREEN}`,
    fragment: `${CAMERA}${OUTPUT} in vec2 vUv;
uniform vec4 uSteps;
void main() {
  vec2 c = (vUv * 2.0 - 1.0) * uLens.xy;
  vec3 dir = normalize(uForward + uRight * c.x + uUp * c.y), color = BHSkyDome(dir);
#ifdef CLOUDS
  vec4 cloud = BHMarchClouds(dir, 1e6, fract(texture(_BH_Noise, gl_FragCoord.xy / 512.0).a + uSteps.z * 0.618034), int(uSteps.x));
  color = color * cloud.a + cloud.rgb;
#endif
  oColor = vec4(color, 1.0);
}`,
  },

  terrain: {
    use: ['Ground', 'Clouds'],
    vertex: `${CAMERA}
layout(location = 0) in vec3 aPosition;
uniform vec3 uChunk;
out vec3 vPosition;
void main() { vPosition = aPosition + uChunk; gl_Position = toClip(vPosition); }`,
    fragment: `${SHADOWS}${CLIP}${OUTPUT}
in vec3 vPosition;
uniform vec2 uTreeFade;
void main() {
  if (vPosition.y < uClipHeight) discard;
  vec3 world = vPosition + vec3(_BH_Origin.x, 0.0, _BH_Origin.z), ray = _BH_Eye.xyz - vPosition;
  float distance = length(ray);
  BHSurface s = BHGround(world, smoothstep(uTreeFade.x, uTreeFade.y, distance));
  vec3 color = BHLit(s, ray / distance, sunlight(vPosition, vec3(0.0, 1.0, 0.0)), BHAmbient(s.normal));
  oColor = vec4(BHApplyHaze(color, vPosition), 1.0);
}`,
  },

  airfield: {
    use: ['Airfield', 'Clouds'],
    vertex: `${CAMERA}
layout(location = 0) in vec3 aPosition;
uniform vec3 uChunk;
out vec3 vPosition;
void main() { vPosition = aPosition + uChunk; gl_Position = toClip(vPosition); }`,
    fragment: `${CAMERA}${SHADOWS}${CLIP}${OUTPUT}
in vec3 vPosition;
uniform sampler2D uMirror;
uniform float uMirrorsField;
uniform vec4 uBeam, uBeamDir;
void main() {
  if (vPosition.y < uClipHeight) discard;
  vec3 world = vPosition + vec3(_BH_Origin.x, 0.0, _BH_Origin.z), ray = _BH_Eye.xyz - vPosition;
  float distance = length(ray);
  vec3 view = ray / distance;
  BHSurface s = BHAirfield(world, 1.0);
  vec3 mirrored = BHSurroundings(reflect(-view, s.normal), 1.0 - s.smoothness);
  if (uMirrorsField > 0.5) {
    vec2 at = gl_FragCoord.xy * uTarget.zw + s.normal.xz * vec2(0.10, 0.16);
    mirrored = mix(mirrored, textureLod(uMirror, clamp(at, 0.002, 0.998), 8.0 * (1.0 - s.smoothness)).rgb, smoothstep(0.55, 0.85, s.smoothness));
  }
  vec3 color = BHLit(s, view, sunlight(vPosition, vec3(0.0, 1.0, 0.0)), mirrored);
  vec3 toLamp = uBeam.xyz - vPosition;
  float reach = length(toLamp);
  float cone = smoothstep(0.955, 0.992, dot(-toLamp / reach, uBeamDir.xyz));
  color += s.albedo * uBeam.w * cone * saturate(dot(s.normal, toLamp / reach)) * 900.0 / (reach * reach + 40.0);
  oColor = vec4(BHApplyHaze(color, vPosition), 1.0);
}`,
  },

  ocean: {
    use: ['Ocean'],
    vertex: `${CAMERA}
layout(location = 0) in vec3 aPosition;
#include_ocean
out vec3 vPosition;
void main() {
  vec3 p = vec3(aPosition.x + _BH_Eye.x, 0.0, aPosition.z + _BH_Eye.z);
  p += BHSwell(p.xz + _BH_Origin.xz, length(vec3(aPosition.x, _BH_Eye.y, aPosition.z)));
  vPosition = p;
  gl_Position = toClip(p);
}`,
    vertexUse: ['Ocean'],
    fragment: `${CAMERA}${SHADOWS}${OUTPUT}
in vec3 vPosition;
uniform sampler2D uCover;
void main() {
  vec2 at = (vPosition.xz + _BH_Origin.xz + 32768.0) / 65536.0;
  float ground = texture(uCover, at).b * 32.0 - 24.0;
  vec2 outside = max(abs(at - 0.5) - 0.49, 0.0) * 100.0;
  float depth = mix(-ground, 24.0, saturate(max(outside.x, outside.y)));
  float shadow = sunlight(vPosition, vec3(0.0, 1.0, 0.0));
  oColor = BHOcean(vPosition, gl_FragCoord.xy * uTarget.zw, depth, shadow);
}`,
  },

  props: {
    use: ['Surface', 'Clouds', 'FieldLight'],
    vertex: `${CAMERA}
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec2 aUv;
layout(location = 4) in vec4 aColor;
layout(location = 5) in vec4 iPlace;
layout(location = 6) in vec4 iTurn;
uniform vec3 uAt;
out vec3 vPosition, vNormal; out vec2 vUv; out vec4 vColor;
void main() {
  vec3 q = aPosition * iPlace.w, n = aNormal;
#ifdef CLOTH
  q.x += sin(_BH_Origin.w * 7.0 + aPosition.z * 2.2) * 0.05 * aPosition.z;
#endif
  // How far the right side and the front hang down: a fighter in a turn, cloth in still air, a bomb on its way. Nothing for what stands on the ground.
  float r = sin(iTurn.w), k = cos(iTurn.w), s = sin(iTurn.z), c = cos(iTurn.z);
  q = vec3(q.x * k + q.y * r, q.y * k - q.x * r, q.z);
  n = vec3(n.x * k + n.y * r, n.y * k - n.x * r, n.z);
  q = vec3(q.x, q.y * c - q.z * s, q.z * c + q.y * s);
  n = vec3(n.x, n.y * c - n.z * s, n.z * c + n.y * s);
  vPosition = vec3(q.x * iTurn.y + q.z * iTurn.x, q.y, q.z * iTurn.y - q.x * iTurn.x) + iPlace.xyz - uAt;
  vNormal = vec3(n.x * iTurn.y + n.z * iTurn.x, n.y, n.z * iTurn.y - n.x * iTurn.x);
  vUv = aUv; vColor = aColor;
  gl_Position = toClip(vPosition);
}`,
    fragment: `${SHADOWS}${CLIP}${OUTPUT}
in vec3 vPosition, vNormal; in vec2 vUv; in vec4 vColor;
uniform sampler2DArray uWallColor, uWallDetail;
void main() {
  if (vPosition.y < uClipHeight) discard;
  float tile = floor(vColor.a * 15.0 + 0.5);
  vec4 paint = texture(uWallColor, vec3(vUv, tile));
  vec4 detail = texture(uWallDetail, vec3(vUv, tile));
  vec3 ray = _BH_Eye.xyz - vPosition, normal = normalize(vNormal);
  float distance = length(ray);
  BHSurface s;
  s.albedo = paint.rgb * vColor.rgb;
  float close = saturate(1.6 - distance / 900.0);
  vec2 slope = (detail.rg * 2.0 - 1.0) * close;
  s.normal = BHBumpedNormal(normal, vPosition, vUv, vec3(slope, 1.0));
  s.occlusion = detail.b * (0.55 + 0.45 * max(vColor.r, max(vColor.g, vColor.b)));
  s.metal = 0.0;
  s.smoothness = detail.a * 0.92;
  s.emission = paint.rgb * paint.a * _BH_Air.z * 5.0 + s.albedo * BHFieldLight(vPosition + vec3(_BH_Origin.x, 0.0, _BH_Origin.z), normal);
  vec3 color = BHLitBySky(s, ray / distance, sunlight(vPosition, normal));
  oColor = vec4(BHApplyHaze(color, vPosition), 1.0);
}`,
  },

  trees: {
    use: ['Surface', 'Clouds'],
    vertex: `${CAMERA}
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 4) in vec4 aColor;
layout(location = 5) in vec4 iPlace;
uniform vec3 uChunk;
uniform vec4 uTree;      // height, spread, first and last distance of the fade
out vec3 vPosition, vNormal, vColor, vOn;
out float vLeaf;
void main() {
  float seed = iPlace.w, turn = seed * 43.0;
  float s = sin(turn), c = cos(turn), tall = uTree.x * (0.65 + 0.7 * fract(seed * 7.13));
  vec3 root = iPlace.xyz + uChunk;
  float away = distance(root, _BH_Eye.xyz);
  float grow = 1.0 - smoothstep(uTree.z, uTree.w, away);
  vec3 q = aPosition * tall * vec3(uTree.y, 1.0, uTree.y) * vec3(1.0, grow, 1.0);
  float sway = aColor.a * sin(_BH_Origin.w * (1.3 + seed) + root.x * 0.13 + root.z * 0.11) * 0.012 * tall;
  vPosition = vec3(q.x * c + q.z * s + sway * _BH_Drift.z, q.y, q.z * c - q.x * s + sway * _BH_Drift.w) + root;
  vNormal = vec3(aNormal.x * c + aNormal.z * s, aNormal.y, aNormal.z * c - aNormal.x * s);
  vOn = vPosition - root + seed * 90.0;
  vLeaf = aColor.a;
  vColor = aColor.rgb * mix(vec3(1.12, 1.0, 0.72), vec3(0.78, 0.94, 0.96), fract(seed * 3.7)) * (0.62 + 0.38 * fract(seed * 11.9));
  gl_Position = grow <= 0.0 ? vec4(0.0, 0.0, -9.0, 1.0) : toClip(vPosition);
}`,
    fragment: `${SHADOWS}${CLIP}${OUTPUT}
in vec3 vPosition, vNormal, vColor, vOn;
in float vLeaf;
void main() {
  if (vPosition.y < uClipHeight) discard;
  vec3 normal = normalize(vNormal), view = normalize(_BH_Eye.xyz - vPosition);
  vec4 leaves = BHLeaves(vOn, normal);
  float leaf = step(0.15, vLeaf);
  // Ragged rim, dark gaps, clusters that catch the light differently.
  if (leaf > 0.5 && leaves.w < 0.62 - 1.5 * abs(dot(normal, view))) discard;
  normal = normalize(normal + leaves.xyz * leaf);
  vec3 color = BHFoliage(vColor * mix(1.0, 0.42 + 0.86 * leaves.w, leaf), normal, view, 0.55 + 0.45 * saturate(normal.y * 0.5 + 0.5), sunlight(vPosition, normal));
  oColor = vec4(BHApplyHaze(color, vPosition), 1.0);
}`,
  },

  aircraft: {
    use: ['Surface', 'Clouds', 'FieldLight'],
    vertex: `${CAMERA}${PARKED_OR_SKINNED}
out vec3 vFromEye, vNormal, vBuilt; out vec2 vUv;
void main() {
  place(vFromEye, vNormal);
  vUv = aUv;
#ifdef SKINNED
  vBuilt = aPosition;
#else
  vBuilt = vec3(1000.0, 0.0, 0.0);  // nobody has ever hit these
#endif
  gl_Position = seenToClip(vFromEye);
}`,
    fragment: `${SHADOWS}${CLIP}${OUTPUT}
in vec3 vFromEye, vNormal, vBuilt; in vec2 vUv;
uniform sampler2D uBase, uBump, uMask, uGlow;
uniform float uGlowPower, uInterior, uScorch;
void main() {
  vec3 position = vFromEye + _BH_Eye.xyz;
  if (position.y < uClipHeight) discard;
  vec3 mask = texture(uMask, vUv).rgb, bump = texture(uBump, vUv).rgb * 2.0 - 1.0;
  vec3 view = -normalize(vFromEye), normal = normalize(vNormal);
  if (!gl_FrontFacing) normal = -normal;
  BHSurface s;
  s.albedo = texture(uBase, vUv).rgb;
  s.metal = mask.r;
  s.occlusion = mask.g;
  s.smoothness = mask.b;
  s.normal = BHBumpedNormal(normal, vFromEye, vUv, bump);
  s.emission = texture(uGlow, vUv).rgb * uGlowPower + s.albedo * BHFieldLight(position + vec3(_BH_Origin.x, 0.0, _BH_Origin.z), normal);
  s = BHScorched(s, uScorch, vUv);
  if (uInterior < 0.5) s = BHWounded(s, vBuilt);
  float shadow = sunlight(position, normal);
  vec3 mirrored = BHSurroundings(reflect(-view, s.normal), 1.0 - s.smoothness) * mix(1.0, 0.25, uInterior);
  vec3 color = BHLit(s, view, shadow, mirrored);
  oColor = vec4(BHApplyHaze(color, position), 1.0);
}`,
  },

  burner: {
    use: ['Effects'],
    vertex: `${CAMERA}${PARKED_OR_SKINNED}
out vec3 vFromEye, vNormal; out vec2 vUv;
void main() { place(vFromEye, vNormal); vUv = aUv; gl_Position = seenToClip(vFromEye); }`,
    fragment: `${CLIP}${OUTPUT}
in vec3 vFromEye, vNormal; in vec2 vUv;
uniform vec3 uEngine;   // afterburner, power
void main() {
  vec3 position = vFromEye + _BH_Eye.xyz;
  if (position.y < uClipHeight) discard;
  float flicker = 0.9 + 0.1 * sin(_BH_Origin.w * 90.0 + vUv.x * 20.0);
  vec3 color = vec3(0.045, 0.040, 0.038) * (BHAmbient(normalize(vNormal)) * 0.5) + BHBurnerGlow(clamp(1.0 - vUv.x, 0.0, 1.0), uEngine.x * flicker, uEngine.y);
  oColor = vec4(BHApplyHaze(color, position), 1.0);
}`,
  },

  glass: {
    use: ['Surface', 'Clouds'],
    vertex: `${CAMERA}${PARKED_OR_SKINNED}
out vec3 vFromEye, vNormal;
void main() { place(vFromEye, vNormal); gl_Position = seenToClip(vFromEye); }`,
    fragment: `${SHADOWS}${CLIP}${OUTPUT}
in vec3 vFromEye, vNormal;
uniform vec3 uGlass;    // reflection strength, tint, 1 for the combiner
void main() {
  vec3 view = -normalize(vFromEye);
  vec4 c = BHGlass(normalize(vNormal), view, sunlight(vFromEye + _BH_Eye.xyz, view));
  if (uGlass.z > 0.5) c = vec4(_BH_AmbientSky.rgb * vec3(0.03, 0.06, 0.045), 0.24);
  oColor = vec4(c.rgb * uGlass.x, c.a * uGlass.y);
}`,
  },

  plume: {
    use: ['Effects'],
    vertex: `${CAMERA}
layout(location = 0) in vec3 aPosition;
uniform mat3 uAxes;
uniform vec3 uBodyAt, uAt, uLow, uHigh; // from the eye to the aircraft; a point of it (right, up, forward) and a box around that
out vec3 vFromEye;
void main() {
  vFromEye = uAxes * (uAt + mix(uLow, uHigh, aPosition)) + uBodyAt;
  gl_Position = seenToClip(vFromEye);
  // The box may reach through the near plane.
  gl_Position.z = max(gl_Position.z, -0.9999 * gl_Position.w);
}`,
    fragment: `${CAMERA}${METRES}${CLIP}${OUTPUT}
in vec3 vFromEye;
uniform mat3 uAxes; uniform vec3 uBodyAt, uAt; uniform vec2 uStrength; // strength, 1 when the depth of the scene can be read
uniform highp sampler2D uDepth;
void main() {
  vec3 position = vFromEye + _BH_Eye.xyz;
  if (position.y < uClipHeight) discard;
  float jitter = texture(_BH_Noise, gl_FragCoord.xy / 512.0).a;
  vec3 ray = normalize(vFromEye);
  float limit = uStrength.y > 0.5 ? metresAhead(texture(uDepth, gl_FragCoord.xy * uTarget.zw).r) / max(dot(ray, uForward), 0.05) : 1e6;
  vec3 from = -uBodyAt * uAxes - uAt, dir = ray * uAxes;
#ifdef VAPOUR
  vec4 c = BHWingVapour(from, dir, limit, uStrength.x, jitter, BHCloudShadow(position));
  oColor = vec4(c.rgb * c.a, c.a);
#else
  oColor = vec4(BHPlume(from, dir, limit, uStrength.x, jitter), 0.0);
#endif
}`,
  },

  puffs: {
    use: ['Effects'],
    vertex: `${CAMERA}
layout(location = 0) in vec2 aCorner;
layout(location = 5) in vec4 iPlace;
layout(location = 6) in vec4 iLook;
out vec2 vCorner; out vec4 vLook; out vec3 vPosition;
void main() {
  vCorner = aCorner; vLook = iLook;
  vPosition = iPlace.xyz + (uRight * aCorner.x + uUp * aCorner.y) * iPlace.w;
  gl_Position = toClip(vPosition);
}`,
    fragment: `${CAMERA}${METRES}${OUTPUT}
in vec2 vCorner; in vec4 vLook; in vec3 vPosition;
uniform highp sampler2D uDepth;
void main() {
  float gap = metresAhead(texture(uDepth, gl_FragCoord.xy * uTarget.zw).r) - dot(vPosition - _BH_Eye.xyz, uForward);
  if (gap <= 0.0) discard;
  vec4 c = BHPuff(vCorner, vLook.x, vLook.y, vLook.z, vLook.w, vPosition, uRight, uUp, BHCloudShadow(vPosition));
  c.a *= saturate(gap / 1.6);
  oColor = vec4(c.rgb * c.a, c.a);
}`,
  },

  ribbon: {
    use: ['Effects'],
    vertex: `${CAMERA}
layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aLook;  // -1..1 across, opacity, 0 black smoke to 1 vapour
out vec3 vLook; out vec3 vPosition;
void main() { vPosition = aPosition; vLook = aLook; gl_Position = toClip(vPosition); }`,
    fragment: `${OUTPUT}
in vec3 vLook; in vec3 vPosition;
void main() { vec4 c = BHRibbon(vLook.x, vLook.y, vLook.z, vPosition, BHCloudShadow(vPosition)); oColor = vec4(c.rgb * c.a, c.a); }`,
  },

  lamps: {
    use: ['Effects'],
    vertexUse: ['Effects'],
    vertex: `${CAMERA}
layout(location = 0) in vec2 aCorner;
layout(location = 5) in vec4 iPlace;
layout(location = 6) in vec4 iColor;
layout(location = 7) in vec4 iHow;
uniform vec3 uAt;
uniform float uPixel;
out vec2 vCorner; out vec3 vLight;
void main() {
  vec3 at = iPlace.xyz - uAt, toEye = _BH_Eye.xyz - at;
  float distance = length(toEye);
  vec2 size = BHLampSize(iPlace.w, distance, uPixel);
  vLight = BHLampLight(toEye, iColor.rgb, iColor.a, iHow.xyz) * size.y;
  vCorner = aCorner;
  // Moved a little towards the eye, so that the lamp's own housing does not cut the glow in half.
  vec3 p = at + toEye / distance * min(iPlace.w * 1.5, distance * 0.3) + (uRight * aCorner.x + uUp * aCorner.y) * size.x * 2.4;
  gl_Position = max(vLight.r, max(vLight.g, vLight.b)) < 0.002 ? vec4(0.0, 0.0, -9.0, 1.0) : toClip(p);
}`,
    fragment: `${OUTPUT}
in vec2 vCorner; in vec3 vLight;
void main() { oColor = vec4(vLight * BHLampGlow(vCorner), 0.0); }`,
  },

  lines: {
    use: ['Lines'],
    vertex: `
layout(location = 0) in vec2 aPosition;
layout(location = 1) in vec2 aEdge;
layout(location = 2) in vec4 aColor;
uniform mat4 uPlace;
out vec2 vEdge; out vec4 vColor;
void main() { vEdge = aEdge; vColor = aColor; gl_Position = uPlace * vec4(aPosition, 0.0, 1.0); }`,
    fragment: `${OUTPUT}
in vec2 vEdge; in vec4 vColor;
uniform vec3 uStyle;    // halo, brightness, 1 for light that only adds
vec3 toLinear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
void main() {
  vec4 color = uStyle.y > 0.0 ? vec4(toLinear(vColor.rgb) * uStyle.y, vColor.a) : vColor;
  vec4 c = BHLine(vEdge, color, uStyle.x);
  oColor = vec4(c.rgb, uStyle.z > 0.5 ? 0.0 : c.a);
}`,
  },

  // Depth only, for the shadow maps.
  depthTrees: {
    use: [],
    vertex: `${CAMERA}
layout(location = 0) in vec3 aPosition;
layout(location = 5) in vec4 iPlace;
uniform vec3 uChunk;
uniform vec4 uTree;
void main() {
  float seed = iPlace.w, turn = seed * 43.0, s = sin(turn), c = cos(turn), tall = uTree.x * (0.65 + 0.7 * fract(seed * 7.13));
  vec3 q = aPosition * tall * vec3(uTree.y, 1.0, uTree.y);
  gl_Position = toClip(vec3(q.x * c + q.z * s, q.y, q.z * c - q.x * s) + iPlace.xyz + uChunk);
}`,
    fragment: `void main() {}`,
  },

  depthAircraft: {
    use: [],
    vertex: `${CAMERA}${PARKED_OR_SKINNED}
void main() { vec3 p, n; place(p, n); gl_Position = seenToClip(p); }`,
    fragment: `void main() {}`,
  },

  volume: {
    use: ['Clouds'],
    vertex: `#define DEPTH 0.0\n${FULLSCREEN}`,
    fragment: `${CAMERA}${METRES}${OUTPUT} in vec2 vUv;
uniform highp sampler2D uDepth;
uniform vec4 uSteps;     // cloud steps, shaft steps, frame number
void main() {
  vec2 c = (vUv * 2.0 - 1.0) * uLens.xy;
  vec3 ray = uForward + uRight * c.x + uUp * c.y;
  float stretch = length(ray);
  float ahead = metresAhead(texture(uDepth, vUv).r);
  float jitter = fract(texture(_BH_Noise, gl_FragCoord.xy / 512.0).a + uSteps.z * 0.618034);
  vec3 dir = ray / stretch;
  float limit = ahead * stretch;
  vec4 cloud = BHMarchClouds(dir, limit, jitter, int(uSteps.x));
  vec3 shafts = BHSunShafts(dir, min(limit, 90000.0), jitter, int(uSteps.y));
  oColor = vec4(cloud.rgb + shafts * mix(1.0, cloud.a, 0.6), cloud.a);
}`,
  },

  composite: {
    use: ['Common'],
    vertex: `#define DEPTH 0.0\n${FULLSCREEN}`,
    fragment: `${CAMERA}${METRES}${OUTPUT} in vec2 vUv;
uniform sampler2D uScene, uVolume; uniform highp sampler2D uDepth;
uniform vec4 uVolumeSize;
uniform vec4 uHeat, uHeatShape; // axis of the hot jet on the screen; strength, half width at both ends, distance
float metres(vec2 uv) { return metresAhead(texture(uDepth, uv).r) + 0.1; }
vec2 shimmer(vec2 uv) {
  if (uHeatShape.x <= 0.0) return uv;
  float wide = uTarget.x * uTarget.w;
  vec2 axis = (uHeat.zw - uHeat.xy) * vec2(wide, 1.0), p = (uv - uHeat.xy) * vec2(wide, 1.0);
  float along = clamp(dot(p, axis) / max(dot(axis, axis), 1e-6), 0.0, 1.0), half_ = mix(uHeatShape.y, uHeatShape.z, along);
  float inside = smoothstep(half_, 0.0, length(p - axis * along)) * (1.0 - along) * smoothstep(0.0, 0.08, along);
  if (inside <= 0.0 || metres(uv) < uHeatShape.w) return uv;
  vec4 a = textureLod(_BH_Noise, uv * vec2(wide, 1.0) * 1.3 / max(uHeatShape.z, 0.02) * 0.05 + vec2(0.0, _BH_Origin.w * 0.9), 0.0);
  return uv + (a.rb - 0.5) * inside * half_ * 0.22 * uHeatShape.x;
}
void main() {
  // The volume is drawn at low resolution. Of the four nearest samples, those at a similar depth count most.
  vec2 at = vUv * uVolumeSize.xy - 0.5, base = floor(at), part = at - base;
  float here = metres(vUv), total = 0.0;
  vec4 sum = vec4(0.0);
  for (int i = 0; i < 4; i++) {
    vec2 o = vec2(float(i & 1), float(i >> 1)), uv = (base + o + 0.5) * uVolumeSize.zw;
    float apart = abs(log2(metres(uv) / here));
    float w = (mix(1.0 - part.x, part.x, o.x) * mix(1.0 - part.y, part.y, o.y) + 0.02) / (0.02 + apart);
    sum += texture(uVolume, uv) * w;
    total += w;
  }
  vec4 v = sum / total;
  oColor = vec4(texture(uScene, shimmer(vUv)).rgb * v.a + v.rgb, 1.0);
}`,
  },

  bloomDown: {
    use: ['Grade'],
    vertex: `#define DEPTH 0.0\n${FULLSCREEN}`,
    fragment: `${OUTPUT} in vec2 vUv;
uniform sampler2D uSource; uniform vec4 uStep; // texel size, 1 for the first pass, exposure
vec3 pick(vec2 o) { vec3 c = texture(uSource, vUv + o * uStep.xy).rgb; return uStep.z > 0.5 ? BHBloomSource(c, uStep.w) : c; }
void main() {
  vec3 c = pick(vec2(0.0)) * 0.125;
  c += (pick(vec2(-1.0, -1.0)) + pick(vec2(1.0, -1.0)) + pick(vec2(-1.0, 1.0)) + pick(vec2(1.0, 1.0))) * 0.125;
  c += (pick(vec2(-2.0, 0.0)) + pick(vec2(2.0, 0.0)) + pick(vec2(0.0, -2.0)) + pick(vec2(0.0, 2.0))) * 0.0625;
  c += (pick(vec2(-2.0, -2.0)) + pick(vec2(2.0, -2.0)) + pick(vec2(-2.0, 2.0)) + pick(vec2(2.0, 2.0))) * 0.03125;
  oColor = vec4(c, 1.0);
}`,
  },

  bloomUp: {
    use: [],
    vertex: `#define DEPTH 0.0\n${FULLSCREEN}`,
    fragment: `${OUTPUT} in vec2 vUv;
uniform sampler2D uSource; uniform vec4 uStep;
void main() {
  vec3 c = texture(uSource, vUv).rgb * 4.0;
  for (int i = 0; i < 4; i++) {
    vec2 a = vec2(i == 0 ? 1.0 : i == 1 ? -1.0 : 0.0, i == 2 ? 1.0 : i == 3 ? -1.0 : 0.0);
    vec2 b = vec2((i & 1) == 0 ? 1.0 : -1.0, i < 2 ? 1.0 : -1.0);
    c += texture(uSource, vUv + a * uStep.xy).rgb * 2.0 + texture(uSource, vUv + b * uStep.xy).rgb;
  }
  oColor = vec4(c / 16.0 * uStep.z, 1.0);
}`,
  },

  final: {
    use: ['Grade'],
    vertex: `#define DEPTH 0.0\n${FULLSCREEN}`,
    fragment: `${OUTPUT} in vec2 vUv;
uniform sampler2D uScene, uBloom; uniform vec4 uTexel; // size of the scene and its inverse
void main() {
  vec3 c = texture(uScene, vUv).rgb;
  // A light sharpening, limited to the range of the neighbours, makes up for the lower resolution.
  vec3 n = texture(uScene, vUv + vec2(0.0, uTexel.w)).rgb, s = texture(uScene, vUv - vec2(0.0, uTexel.w)).rgb;
  vec3 e = texture(uScene, vUv + vec2(uTexel.z, 0.0)).rgb, w = texture(uScene, vUv - vec2(uTexel.z, 0.0)).rgb;
  c = clamp(c * 1.6 - (n + s + e + w) * 0.15, min(c, min(min(n, s), min(e, w))), max(c, max(max(n, s), max(e, w))));
  vec3 color = BHToScreen(BHGrade(c, texture(uBloom, vUv).rgb, vUv));
  oColor = vec4(color + (texture(_BH_Noise, gl_FragCoord.xy / 512.0).a - 0.5) / 255.0, 1.0);
}`,
  },
};

const VARIANTS = {
  aircraftSkinned: ['aircraft', 'SKINNED'], aircraftParked: ['aircraft', 'PARKED'],
  burner: ['burner', 'SKINNED'], glass: ['glass', 'SKINNED'],
  depthSkinned: ['depthAircraft', 'SKINNED'], depthParked: ['depthAircraft', 'PARKED'],
  cloth: ['props', 'CLOTH'], vapour: ['plume', 'VAPOUR'], skyClouds: ['sky', 'CLOUDS'],
};

/** Source of every program, ready for the compiler. */
export function buildSources(library) {
  const sources = {};
  const names = new Set([...Object.keys(PROGRAMS), ...Object.keys(VARIANTS)]);
  names.delete('aircraft');
  names.delete('depthAircraft');
  for (const name of names) {
    const [from, define] = VARIANTS[name] ?? [name, null];
    const p = PROGRAMS[from], flag = define ? `#define ${define}\n` : '';
    const needsCommon = p.vertex.includes('_BH_') && !p.vertexUse ? ['Common'] : p.vertexUse ?? [];
    sources[name] = {
      vertex: PRELUDE.replace('#define ddx dFdx', '#define ddx(x) (x)').replace('#define ddy dFdy', '#define ddy(x) (x)') + flag
        + FLAT + include(library, needsCommon) + p.vertex.replace('#include_ocean', ''),
      fragment: PRELUDE + flag + include(library, p.use) + p.fragment,
    };
  }
  return sources;
}

// Vertex programs have no screen derivatives; functions that use them are compiled but never called there.
const FLAT = `
float fwidth(float x) { return 1.0; }
vec2 fwidth(vec2 x) { return vec2(1.0); }
`;
