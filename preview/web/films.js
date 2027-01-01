// The films of the story: moving pictures between the live view and the words. Every film has a beginning and then a part that goes round and
// round, so that people can go on talking over it for as long as they like. A film that is missing, or may not play, only leaves the live view.

const KEEP = 6;                 // Films in memory. Each of them is a few hundred kilobytes.
const PATIENCE = 5;             // Seconds in which a film has to begin. After that the story goes on without it.
const AFTER = 0.8;              // What one still sees of the round before the story goes on.
const FADE = 0.4;               // As in style.css, and a little more.

export class Films {
  #kept = new Map();
  #videos;
  #top = 0;
  #film = null;
  #age = 0;
  #seen = 0;
  #held = false;
  #asleep = 0;
  #free = false;
  #heard = -1;

  /**
   * `box` is where they are to be seen, `index` says how long they are, where they go round and what they sound like, and `play(name, loudness)`
   * lets one of these sounds be heard. The films themselves are silent: so they may begin without a tap.
   */
  constructor(box, index, play) {
    this.rate = index.rate;
    this.play = play;
    this.index = new Map(index.films.map(f => [f.name, f]));
    // Two of them, so that one film can fade into the next, and always the same two: see free().
    this.#videos = [0, 1].map(() => {
      const video = document.createElement('video');
      Object.assign(video, { muted: true, defaultMuted: true, playsInline: true, disableRemotePlayback: true, preload: 'auto' });
      for (const mark of ['muted', 'playsinline', 'disablepictureinpicture']) video.setAttribute(mark, '');
      video.setAttribute('aria-hidden', 'true');
      video.addEventListener('playing', () => this.#begins(video));
      video.addEventListener('ended', () => { if (video === this.#now) this.#round(); });
      video.addEventListener('error', () => { if (video === this.#now && video.hasAttribute('src')) this.#lose(); });
      return video;
    });
    box.append(...this.#videos);
  }

  get #now() { return this.#videos[this.#top]; }

  has(name) { return this.index.has(name); }

  /** The film that is to be seen, even if it is still on its way. */
  get name() { return this.#film?.name ?? ''; }
  /** What the place sounds like, or null where there is no film. Empty: what was to be heard before goes on. */
  get air() { return this.#film ? this.#film.air : null; }
  /** Nothing can be seen of it yet, but it will come. */
  get coming() { return !!this.#film && !this.#seen && this.#age <= PATIENCE; }
  /** Nothing of the live view can be seen any more. */
  get full() { return this.#seen > FADE; }
  /** What the page has to leave room for: nothing, a film "behind" the people, or one that tells something itself and is "alone". */
  get place() { return !this.#film || (!this.#seen && this.#age > PATIENCE) ? '' : this.#film.stage ? 'behind' : 'alone'; }

  /** The film has told what it has to tell, or there is nothing to wait for. */
  get over() {
    if (!this.#film) return true;
    if (!this.#seen) return this.#age > PATIENCE;
    const { seconds, loop } = this.#film;
    return this.#age >= (loop ? Math.min(seconds, loop + AFTER) : seconds);
  }

  /** Fetches films that may be wanted soon. */
  expect(names) {
    for (const name of names) if (this.has(name)) this.#fetch(name);
  }

  #fetch(name) {
    let kept = this.#kept.get(name);
    if (!kept) {
      kept = { address: '', lost: false };
      // Whole, and not piece by piece: Safari insists on asking for parts of a film, and not every host can give them.
      kept.ready = fetch(`films/${name}.mp4`).then(r => { if (!r.ok) throw new Error(r.status); return r.blob(); })
        .then(data => { kept.address = URL.createObjectURL(new Blob([data], { type: 'video/mp4' })); }).catch(() => { kept.lost = true; });
    }
    this.#kept.delete(name);
    this.#kept.set(name, kept);
    for (const [other, { address }] of this.#kept) {
      if (this.#kept.size <= KEEP) break;
      if (other === this.name) continue;
      URL.revokeObjectURL(address);
      this.#kept.delete(other);
    }
    return kept;
  }

  /** What is to be seen from now on, or nothing. The same film simply goes on, and the last one stays until the new one is there. */
  show(name) {
    if (!this.has(name)) name = '';
    if (name === this.name) return;
    const film = this.#film = this.index.get(name) ?? null;
    this.#age = this.#seen = 0;
    this.#heard = -1;
    if (!film) return this.#clear();
    const kept = this.#fetch(name);
    kept.ready.then(() => {
      if (this.#film !== film) return;                          // Something else is wanted by now.
      if (kept.lost) return this.#lose();
      this.#top = 1 - this.#top;
      this.#now.classList.remove('there');
      this.#now.src = kept.address;
      this.wake();
    });
  }

  #lose() {
    this.#film = null;
    this.#clear();
  }

  // The live view comes back.
  #clear() {
    for (const video of this.#videos) video.classList.remove('there');
    this.#rest(...this.#videos);
  }

  /** Once they cannot be seen any more, they do not have to move either. */
  #rest(...videos) {
    setTimeout(() => {
      for (const video of videos) {
        if (this.#film && video === this.#now) continue;
        video.pause();
        video.classList.remove('there');
        if (!video.hasAttribute('src')) continue;
        video.removeAttribute('src');
        video.load();
      }
    }, FADE * 1000);
  }

  // It moves: it comes over the last one, and that can go.
  #begins(video) {
    if (video !== this.#now || !this.#film || this.#seen) return;
    this.#seen = 1e-6;
    this.#age = 0;
    const last = this.#videos[1 - this.#top];
    video.style.zIndex = 1;
    last.style.zIndex = 0;
    video.classList.add('there');
    this.#rest(last);
  }

  // Back to where it goes round: into the middle of a picture, so that no rounding shows the one before.
  #round() {
    this.#now.currentTime = this.#film.loop + 0.4 / this.rate;
    this.wake();
  }

  // Everything between the last moment and this one. When the film has gone round, that is its end and the beginning of the part that goes round.
  #hear(now) {
    const before = this.#heard, { sounds, loop } = this.#film;
    this.#heard = now;
    for (const { at, name, loud } of sounds) {
      if (now >= before ? at > before && at <= now : at > before || (at >= loop && at <= now)) this.play(name, loud);
    }
  }

  /** A phone that saves power only lets a film begin after a tap. What has begun once in that way may go on with other films. */
  free() {
    if (this.#free) return;
    this.#free = true;
    for (const video of this.#videos) {
      video.play().catch(() => {});
      if (video !== this.#now || !this.#film || this.#held) video.pause();
    }
  }

  wake() {
    if (this.#held || !this.#film || !this.#now.paused || !this.#now.hasAttribute('src')) return;
    this.#now.play().catch(() => {});
  }

  /** The picture stands still, because somebody is introduced or a menu is open. */
  hold(held) {
    if (this.#held === held) return;
    this.#held = held;
    if (held) this.#now.pause();
    else this.wake();
  }

  /** Once a frame. */
  update(dt) {
    if (!this.#film || this.#held) return;
    this.#age += dt;
    if (!this.#seen) return;
    this.#seen += dt;
    const video = this.#now;
    this.#hear(video.currentTime);
    if (video.currentTime > this.#film.seconds - 0.03) this.#round();
    // Something has stopped it, such as a look at another app. Ask again, but not in every frame.
    this.#asleep = video.paused ? this.#asleep + dt : 0;
    if (this.#asleep > 0.5) {
      this.#asleep = 0;
      this.wake();
    }
  }
}
