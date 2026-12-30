// Plays what the C# core asks for: six loops whose gain, pitch and filter follow the aircraft, and one-shots for single moments.

const LOOPS = ['Roar', 'Whine', 'Burner', 'Wind', 'Tyres', 'Cabin'];
const SHOTS = {
  click: 'Click', throttleGate: 'ThrottleGate', throttleGateThrough: 'ThrottleGateThrough', gearMoving: 'GearMoving', gearLocked: 'GearLocked',
  gearBlocked: 'GearBlocked', liftoff: 'Liftoff', touchdown: 'Touchdown', scrape: 'Scrape', overStress: 'OverStress', crash: 'Crash', landed: 'Landed',
  guideStep: 'GuideStep', warning: 'Caution', partLost: 'Tear', debris: 'Debris', repaired: 'Repaired',
  cannonShot: 'Cannon', missileAway: 'MissileLaunch', bombAway: 'BombRelease', flaresAway: 'Flares', lockedOn: 'LockOn', weaponRefused: 'GearBlocked',
  explosion: 'Explosion', targetDestroyed: 'TargetDestroyed', targeted: 'Targeted', missileComing: 'MissileComing', dodged: 'Dodged', aircraftHit: 'AircraftHit',
  rearmed: 'Repaired', fightersComing: 'FightersComing', flyBy: 'FlyBy', skyClear: 'SkyClear',
};
const PULL_UP = 1, WATER = 2;   // Bits of Warning.PullUp and value of CrashCause.Water in the C# core.
const APPLE = /iP(hone|ad|od)/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);

/** Half a second in which nothing is heard, as a file that is its own address. */
function silence(rate) {
  const samples = rate / 2, bytes = new Uint8Array(44 + samples).fill(128, 44), view = new DataView(bytes.buffer);
  const word = (at, letters) => bytes.set([...letters].map(l => l.charCodeAt(0)), at);
  word(0, 'RIFF');
  word(8, 'WAVEfmt ');
  word(36, 'data');
  for (const [at, value] of [[4, 36 + samples], [16, 16], [24, rate], [28, rate], [40, samples]]) view.setUint32(at, value, true);
  for (const [at, value] of [[20, 1], [22, 1], [32, 1], [34, 8]]) view.setUint16(at, value, true);
  return `data:audio/wav;base64,${btoa(Array.from(bytes, b => String.fromCharCode(b)).join(''))}`;
}

export class Sound {
  constructor() {
    this.volumes = { master: 0.8, engine: 1, effects: 1 };
    this.data = {};
    this.buffers = {};
    this.nextWhoop = 0;
  }

  async load(files) {
    const names = [...LOOPS, ...Object.values(SHOTS), 'Splash', 'PullUp'];
    await Promise.all([...names.map(n => `${n}.wav`), 'Theme.mp3'].map(async f => { this.data[f.split('.')[0]] = await files.binary(`sound/${f}`); }));
    this.loaded = true;
  }

  /** Browsers only allow sound after a tap, and a phone takes it away again after a call or a look at another app. So this runs at every tap. */
  async unlock() {
    if (!this.loaded) return;
    if (this.context) {
      if (this.context.state !== 'running') this.context.resume().catch(() => {});
      this.#speaker();
      return;
    }
    const Context = window.AudioContext || window.webkitAudioContext;
    if (!Context) return;
    const c = this.context = new Context({ latencyHint: 'interactive' });
    c.resume().catch(() => {});
    this.#speaker();
    const limiter = c.createDynamicsCompressor();
    limiter.threshold.value = -8;
    limiter.ratio.value = 8;
    limiter.connect(c.destination);
    const bus = () => { const g = c.createGain(); g.gain.value = 0; g.connect(limiter); return g; };
    this.engine = bus();
    this.effects = bus();
    this.music = bus();
    await Promise.all(Object.entries(this.data).map(async ([name, bytes]) => {
      this.buffers[name] = await new Promise((done, failed) => c.decodeAudioData(bytes, done, failed)).catch(() => null);
    }));
    this.data = {};
    this.layers = LOOPS.map(name => {
      const source = c.createBufferSource(), filter = c.createBiquadFilter(), gain = c.createGain();
      source.buffer = this.buffers[name];
      source.loop = true;
      filter.type = 'lowpass';
      gain.gain.value = 0;
      source.connect(filter).connect(gain).connect(this.engine);
      source.start();
      return { source, filter, gain };
    });
    const theme = c.createBufferSource();
    theme.buffer = this.buffers.Theme;
    theme.loop = true;
    theme.connect(this.music);
    theme.start();
    this.setVolumes(this.volumes);
  }

  setVolumes(volumes) {
    this.volumes = { ...this.volumes, ...volumes };
    if (!this.layers) return;
    const { master, engine, effects } = this.volumes, now = this.context.currentTime;
    this.engine.gain.setTargetAtTime(master * engine, now, 0.05);
    this.effects.gain.setTargetAtTime(master * effects, now, 0.05);
    this.fadeMusic();
    this.#speaker();
  }

  fadeMusic() {
    if (this.layers) this.music.gain.setTargetAtTime(this.inMenu ? this.volumes.master * 0.5 : 0, this.context.currentTime, this.inMenu ? 0.8 : 0.4);
  }

  setMenu(inMenu) {
    this.inMenu = inMenu;
    this.fadeMusic();
  }

  /** Values: gain, pitch and cutoff of every loop, as the core writes them. */
  update(values, silent, warnings) {
    if (!this.layers) return;
    const now = this.context.currentTime;
    this.layers.forEach((layer, i) => {
      layer.gain.gain.setTargetAtTime(silent ? 0 : values[i * 3], now, 0.05);
      layer.source.playbackRate.setTargetAtTime(Math.min(4, Math.max(0.1, values[i * 3 + 1])), now, 0.05);
      layer.filter.frequency.setTargetAtTime(Math.min(15000, Math.max(60, values[i * 3 + 2])), now, 0.05);
    });
    if (!silent && (warnings & PULL_UP) && now > this.nextWhoop) {
      this.nextWhoop = now + 1.25;
      this.shot('PullUp', 0.9);
    }
  }

  play({ cue, value, cause, loudness }) {
    if (cue === 'warning' && (value & PULL_UP)) return;
    const name = (cue === 'crash' || cue === 'debris') && cause === WATER ? 'Splash' : SHOTS[cue];
    if (name) this.shot(name, loudness);
  }

  shot(name, gain = 1) {
    if (!this.layers || !this.buffers[name]) return;
    const source = this.context.createBufferSource(), level = this.context.createGain();
    source.buffer = this.buffers[name];
    level.gain.value = gain;
    source.connect(level).connect(this.effects);
    source.start();
  }

  suspend(asleep) {
    if (!this.context) return;
    (asleep ? this.context.suspend() : this.context.resume()).catch(() => {});
    this.#speaker(!asleep);
  }

  /**
   * An iPhone that is switched to silent mutes the sounds of a page like a ringtone, but only on its speaker: with headphones they are heard. It
   * does not mute music and films. So the page asks to be treated like those. Inside another page it may not ask, and there an empty track that
   * plays along has the same effect.
   */
  #speaker(wanted = true) {
    if (!APPLE) return;
    if (!wanted || !this.volumes.master) {
      // Whatever else the phone was playing may go on.
      this.track?.pause();
      return;
    }
    try { if (navigator.audioSession) navigator.audioSession.type = 'playback'; } catch { /* the track will do */ }
    if (!this.track) {
      this.track = Object.assign(document.createElement('audio'), { src: silence(this.context.sampleRate), loop: true, preload: 'auto', disableRemotePlayback: true });
      this.track.setAttribute('playsinline', '');
      this.track.setAttribute('x-webkit-airplay', 'deny');
    }
    if (this.track.paused) this.track.play().catch(() => {});
  }
}
