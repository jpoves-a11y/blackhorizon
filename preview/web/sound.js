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
  }

  /** Browsers only allow sound after a tap, so this runs from the first one. */
  async unlock() {
    if (this.context) {
      if (this.context.state !== 'running') this.context.resume().catch(() => {});
      return;
    }
    const Context = window.AudioContext || window.webkitAudioContext;
    if (!Context) return;
    const c = this.context = new Context({ latencyHint: 'interactive' });
    c.resume().catch(() => {});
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
    if (this.context) (asleep ? this.context.suspend() : this.context.resume()).catch(() => {});
  }
}
