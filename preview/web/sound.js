// Plays what the C# core asks for: six loops whose gain, pitch and filter follow the aircraft, and one-shots for single moments.

const LOOPS = ['Roar', 'Whine', 'Burner', 'Wind', 'Tyres', 'Cabin'];
const SHOTS = {
  click: 'Click', throttleGate: 'ThrottleGate', throttleGateThrough: 'ThrottleGateThrough', gearMoving: 'GearMoving', gearLocked: 'GearLocked',
  gearBlocked: 'GearBlocked', liftoff: 'Liftoff', touchdown: 'Touchdown', scrape: 'Scrape', overStress: 'OverStress', crash: 'Crash', landed: 'Landed',
  guideStep: 'GuideStep', warning: 'Caution', partLost: 'Tear', debris: 'Debris', repaired: 'Repaired',
  cannonShot: 'Cannon', missileAway: 'MissileLaunch', bombAway: 'BombRelease', flaresAway: 'Flares', lockedOn: 'LockOn', weaponRefused: 'GearBlocked',
  explosion: 'Explosion', targetDestroyed: 'TargetDestroyed', targeted: 'Targeted', missileComing: 'MissileComing', dodged: 'Dodged', aircraftHit: 'AircraftHit',
  rearmed: 'Repaired', fightersComing: 'FightersComing', flyBy: 'FlyBy', skyClear: 'SkyClear',
  radio: 'Radio', vanished: 'Vanished', photo: 'Photo', signal: 'Signal', parcelLanded: 'Touchdown',
};
/** What a page of the story may ask for. */
const PAGES = { title: 'PageTitle', card: 'PageCard', meet: 'PageMeet', proof: 'PageProof', remember: 'PageRemember', dark: 'PageDark' };
/** The music of the story. */
const SONGS = { calm: 'SongCalm', dark: 'SongDark', sad: 'SongSad', hope: 'SongHope' };
/** A loop of the story has this much more of itself at both ends, seconds, so that no decoder can leave a gap. As in build.py. */
const LEAD = 0.25;
const RUN_UP = 2;               // Frames of a voice that a decoder needs before the first one that is right.
const PACKS = 2;                // Chapters whose voices stay in memory.
const LOWER = { engine: 0.5, effects: 0.75, music: 0.5 };         // What is left of everything else while somebody speaks.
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
    this.volumes = { master: 0.8, engine: 1, effects: 1, voice: 1 };
    this.data = {};
    this.buffers = {};
    this.packed = {};             // Music stays packed until it is wanted: all of it together would fill a phone.
    this.rounds = {};             // How long one round of every loop of the story is, seconds.
    this.playing = {};            // The loop on each channel.
    this.nextWhoop = 0;
    this.song = '';
    this.air = '';
    this.voices = null;           // Where every line of the story is, and the files of the last chapters.
    this.packs = new Map();
    this.said = null;
  }

  async load(files) {
    const names = [...new Set([...LOOPS, ...Object.values(SHOTS), 'Splash', 'PullUp'])], there = files.names('sound/');
    await Promise.all([
      ...names.filter(n => there.has(n)).map(async n => { this.data[n] = await files.binary(`sound/${n}.wav`); }),
      files.binary('sound/Theme.mp3').then(data => { this.packed.Theme = data; }),
    ]);
    this.loaded = true;
  }

  /** What only the story needs, once everything else is there: its music, its places and its single sounds. */
  async loadStory(files) {
    this.rounds = await files.json('sound/story/rounds.json');
    await Promise.all([...files.names('sound/story/')].filter(n => n !== 'rounds').map(async n => {
      this.packed[n] = await files.binary(`sound/story/${n}.mp3`);
      if (n === SONGS[this.song] || n === this.air) this.#change();
    }));
  }

  /** The original goes away while it is unpacked, so it gets a copy. */
  #unpack(bytes) {
    return new Promise((done, failed) => this.context.decodeAudioData(bytes.slice(0), done, failed)).catch(() => null);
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
    this.speech = bus();
    await Promise.all(Object.entries(this.data).map(async ([name, bytes]) => {
      this.buffers[name] = await this.#unpack(bytes);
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
    this.setVolumes(this.volumes);
    this.#change();
  }

  setVolumes(volumes) {
    this.volumes = { ...this.volumes, ...volumes };
    if (!this.layers) return;
    this.#mix(0.05);
    this.#speaker();
  }

  /** Everything else steps back while somebody speaks. */
  #mix(seconds) {
    const { master, engine, effects, voice } = this.volumes, now = this.context.currentTime, lower = this.said && voice > 0 ? LOWER : { engine: 1, effects: 1, music: 1 };
    this.engine.gain.setTargetAtTime(master * engine * lower.engine, now, seconds);
    this.effects.gain.setTargetAtTime(master * effects * lower.effects, now, seconds);
    this.music.gain.setTargetAtTime(master * 0.5 * lower.music, now, seconds);
    this.speech.gain.setTargetAtTime(master * voice, now, 0.02);
  }

  // ---- Voices ----------------------------------------------------------------------------------------------------------------------

  /** What has been spoken in one language: an index of all lines, and the folder with one file for each chapter. Nothing takes it back. */
  setVoices(index, folder) {
    this.voice('');
    this.packs.clear();
    this.voices = index && { ...index, folder, lines: new Map(index.lines.map(l => [l.id, l])) };
  }

  /** Fetches the file in which these lines are. Returns whether it is still on its way. */
  expect(ids) {
    const line = ids.map(id => this.voices?.lines.get(id)).find(Boolean);
    if (!line) return false;
    let pack = this.packs.get(line.pack);
    if (!pack) {
      this.packs.set(line.pack, pack = { data: null, lost: false });
      fetch(`${this.voices.folder}/${line.pack}.mp3`).then(r => { if (!r.ok) throw new Error(r.status); return r.arrayBuffer(); })
        .then(data => { pack.data = data; }).catch(() => { pack.lost = true; });
      if (this.packs.size > PACKS) this.packs.delete(this.packs.keys().next().value);
    }
    return !pack.data && !pack.lost;
  }

  /**
   * Says a line from `at` seconds on, or is silent without one. All frames of these files are equally long and equally large, so the line is cut
   * out of the file and only that is unpacked. Returns whether it could.
   */
  voice(id, at = 0) {
    this.said?.source?.stop();
    const line = this.voices?.lines.get(id), pack = line && this.packs.get(line.pack), before = this.said;
    this.said = null;
    if (!line || !pack?.data || !this.layers) {
      if (before) this.#mix(0.25);
      return !id;
    }
    const c = this.context, mine = this.said = { source: null }, { frame, rate, bytes } = this.voices, from = Math.max(0, line.at - RUN_UP);
    this.#mix(0.08);
    this.#unpack(pack.data.slice(from * bytes, (line.at + line.count + 1) * bytes)).then(buffer => {
      if (!buffer || this.said !== mine) return;
      mine.source = c.createBufferSource();
      mine.source.buffer = buffer;
      mine.source.connect(this.speech);
      mine.source.start(0, (line.at - from) * frame / rate + at);
    });
    return true;
  }

  setMenu(inMenu) {
    this.inMenu = inMenu;
    this.#change();
  }

  /** The music that the story asks for, or none. */
  setSong(name) {
    this.song = name;
    this.#change();
  }

  /** What the place sounds like in which the story is just now: rain, an old fridge, nothing. */
  setAir(name) {
    if (name === this.air) return;
    this.air = name;
    this.#change();
  }

  #change() {
    if (!this.layers) return;
    this.#round('music', this.inMenu ? 'Theme' : SONGS[this.song] ?? '', this.music, this.inMenu ? 0.8 : 0.3, 0.45);
    this.#round('air', this.inMenu ? '' : this.air, this.effects, 0.25, 0.25);
  }

  /** One loop at a time on every channel: the last one fades out while the next one begins. */
  async #round(channel, name, bus, rise, fall) {
    const c = this.context, last = this.playing[channel];
    if (name === (last?.name ?? '')) return;
    last?.gain.gain.setTargetAtTime(0, c.currentTime, fall);
    last?.source?.stop(c.currentTime + 6 * fall);
    this.playing[channel] = null;
    if (!this.packed[name]) return;
    const mine = this.playing[channel] = { name, gain: c.createGain(), source: null }, buffer = await this.#unpack(this.packed[name]);
    if (!buffer || this.playing[channel] !== mine) return;
    const source = mine.source = c.createBufferSource(), round = this.rounds[name];
    source.buffer = buffer;
    source.loop = true;
    if (round) [source.loopStart, source.loopEnd] = [LEAD, LEAD + round];
    mine.gain.gain.value = 0;
    mine.gain.gain.setTargetAtTime(1, c.currentTime, rise);
    source.connect(mine.gain).connect(bus);
    source.start(0, round ? LEAD : 0);
  }

  /** The sound of a page. */
  page(name) { this.shot(PAGES[name], 0.9); }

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

  /** One sound, once. Those of the story are unpacked when they are wanted for the first time. */
  async shot(name, gain = 1) {
    if (!this.layers) return;
    if (!this.buffers[name] && this.packed[name]) this.buffers[name] = await this.#unpack(this.packed[name]);
    if (!this.buffers[name]) return;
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
