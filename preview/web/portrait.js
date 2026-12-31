// Faces that speak. One picture holds everything a face does: five moods side by side, and for each of them seven mouths and three looks, which
// are laid over it. What is said, and which shape the mouth has meanwhile, comes from the C# core. Here faces breathe, blink and look around.

const MOUTHS = 'maeiouf';       // As the core writes them. An x is a closed mouth: the big picture has that already.
const SHUT = 0, HALF = 1, AWAY = 2;
const BLEND = 0.16;             // Seconds from one mood to the next.
const KEEP = 4;                 // Sheets in memory. Each of them is as large as a whole screen.
const LEAVES = 260;             // Milliseconds in which somebody goes, as in style.css.
const SOFT = 0.07;              // Share of the width on which each side fades away: that is where the shoulders are cut.

const between = (low, high) => low + Math.random() * (high - low);

export class Faces {
  #sheets = new Map();

  /** The index says where on their sheets the mouths and eyes are. */
  constructor(index) {
    Object.assign(this, { wide: index.wide, high: index.high, small: index.small });
    this.shapes = new Map(index.faces.map((f, i) => [f.id, { ...f, place: i }]));
    this.work = Object.assign(document.createElement('canvas'), { width: this.wide, height: this.high });
  }

  has(name) { return this.shapes.has(name); }

  /** Calls back with the sheet, at once if it is there. The ones that nobody has asked for in a while are forgotten. */
  sheet(name, there) {
    let kept = this.#sheets.get(name);
    if (!kept) {
      const image = new Image();
      image.src = `art/faces/${name}.webp`;
      kept = { image, ready: false, waiting: [] };
      image.decode().then(() => {
        kept.ready = true;
        kept.waiting.splice(0).forEach(call => call(image));
      }).catch(() => this.#sheets.delete(name));
    }
    this.#sheets.delete(name);
    this.#sheets.set(name, kept);
    if (this.#sheets.size > KEEP) this.#sheets.delete(this.#sheets.keys().next().value);
    if (kept.ready) there(kept.image);
    else kept.waiting.push(there);
  }

  /** A small picture that stands still, for lists. */
  still(name) {
    if (!this.has(name)) return null;
    const [w, h, row] = this.small, { place } = this.shapes.get(name), face = document.createElement('i'), rows = Math.ceil(this.shapes.size / row);
    face.className = 'face';
    Object.assign(face.style, { backgroundSize: `${row * 100}% ${rows * 100}%`, backgroundPosition: `${place % row / (row - 1) * 100}% ${Math.floor(place / row) / Math.max(1, rows - 1) * 100}%` });
    face.style.aspectRatio = `${w} / ${h}`;
    return face;
  }
}

/** Somebody who can be seen. Put `canvas` where they are to be. */
export class Portrait {
  #image = null;
  #drawn = '';
  #mood = 0;
  #before = 0;
  #blend = 0;
  #age = between(0, 9);
  #blink = between(0.8, 3);
  #look = between(1.5, 5);
  #talk = 0;
  #size = 1;

  /** `right`: they stand on the right side and look to the left. `whole`: the sides do not fade away, because something else cuts them off. */
  constructor(faces, name, mood = 0, right = false, whole = false) {
    Object.assign(this, { faces, name, right, whole, shape: faces.shapes.get(name) });
    this.#mood = this.#before = this.#known(mood);
    this.canvas = Object.assign(document.createElement('canvas'), { width: faces.wide, height: faces.high, className: 'face' });
    this.canvas.setAttribute('aria-hidden', 'true');
    this.context = this.canvas.getContext('2d');
    faces.sheet(name, image => {
      this.#image = image;
      this.canvas.classList.add('there');
      this.update(0);
    });
  }

  #known(mood) { return mood < this.shape.moods ? mood : 0; }

  set mood(mood) {
    mood = this.#known(mood);
    if (mood === this.#mood) return;
    this.#before = this.#mood;
    this.#mood = mood;
    this.#blend = 1;
  }

  /** The letter of the mouth, whether they are the one who speaks, and whether somebody else does. */
  update(dt, letter = 'x', speaks = false, listens = false) {
    this.#age += dt;
    this.#blend = Math.max(0, this.#blend - dt / BLEND);
    this.#talk += ((speaks && letter !== 'x' ? 1 : speaks ? 0.35 : 0) - this.#talk) * Math.min(1, dt * 6);
    this.#size += ((listens ? 0.955 : 1) - this.#size) * Math.min(1, dt * 9);
    this.#move();
    if (!this.#image) return;
    const mouth = speaks ? MOUTHS.indexOf(letter) : -1, eyes = this.#eyes(dt, speaks), key = `${this.#mood},${mouth},${eyes},${this.#blend ? this.#blend : ''}`;
    if (key === this.#drawn) return;
    this.#drawn = key;
    const c = this.context, { wide, high, work } = this.faces;
    if (this.#blend > 0) {
      const w = work.getContext('2d');
      this.#paint(w, this.#mood, mouth, eyes);
      this.#paint(c, this.#before, mouth, eyes);
      c.globalAlpha = 1 - this.#blend;
      c.drawImage(work, 0, 0, wide, high);
      c.globalAlpha = 1;
    } else {
      this.#paint(c, this.#mood, mouth, eyes);
    }
    if (!this.whole) this.#soften(c);
  }

  #soften(c) {
    const { wide, high } = this.faces, side = SOFT * wide;
    c.globalCompositeOperation = 'destination-out';
    for (const [from, to] of [[0, side], [wide, wide - side]]) {
      const away = c.createLinearGradient(from, 0, to, 0);
      away.addColorStop(0, '#000');
      away.addColorStop(1, '#0000');
      c.fillStyle = away;
      c.fillRect(Math.min(from, to), 0, side, high);
    }
    c.globalCompositeOperation = 'source-over';
  }

  // They breathe, and whoever speaks moves the head with it. A helmet hides the rest, so it has to nod more.
  #move() {
    const t = this.#age, talk = this.#talk * (this.shape.moods > 1 ? 1 : 2.4);
    const turn = Math.sin(t * 0.7) * 0.22 + (Math.sin(t * 5.3) * 0.32 + Math.sin(t * 8.9) * 0.2) * talk, up = Math.sin(t * 1.7) * 0.0035 + Math.max(0, Math.sin(t * 6.7)) * 0.004 * talk;
    this.canvas.style.transform = `scale(${(this.right ? -1 : 1) * this.#size},${this.#size * (1 + up)}) rotate(${turn}deg)`;
  }

  #eyes(dt, speaks) {
    if (this.shape.moods < 2) return -1;
    this.#blink -= dt;
    this.#look -= dt;
    if (this.#blink < -0.17) this.#blink = Math.random() < 0.16 ? 0.12 : between(1.8, 5.5);
    if (this.#blink < 0) return this.#blink < -0.05 && this.#blink > -0.12 ? SHUT : HALF;
    // One looks away now and then, for a moment, and less while one speaks.
    if (this.#look < 0) {
      if (this.#look < -1.1 || this.#blend) this.#look = between(3, speaks ? 11 : 7);
      else return AWAY;
    }
    return -1;
  }

  #paint(c, mood, mouth, eyes) {
    const { wide, high } = this.faces, { shape } = this;
    c.clearRect(0, 0, wide, high);
    c.drawImage(this.#image, mood * wide, 0, wide, high, 0, 0, wide, high);
    const lay = ([x, y, w, h], places, i) => {
      c.clearRect(x, y, w, h);
      c.drawImage(this.#image, places[2 * i], places[2 * i + 1], w, h, x, y, w, h);
    };
    if (shape.moods < 2) return;
    if (mouth >= 0) lay(shape.mouth, shape.mouths, mood * MOUTHS.length + mouth);
    if (eyes >= 0) lay(shape.eyes, shape.looks, mood * 3 + eyes);
  }
}

/** The people of a scene, two at most, who stay where they are from page to page. */
export class Stage {
  #here = [];

  constructor(box, faces) { Object.assign(this, { box, faces }); }

  /** Everybody as the core places them. Whoever is not among them goes. */
  show(actors) {
    for (const p of this.#here.filter(p => !actors.some(a => a.portrait === p.name && a.right === p.right))) {
      p.canvas.classList.add('gone');
      setTimeout(() => p.canvas.remove(), LEAVES);
    }
    this.#here = actors.filter(a => this.faces.has(a.portrait)).map(a => {
      const p = this.#here.find(p => a.portrait === p.name && a.right === p.right) ?? new Portrait(this.faces, a.portrait, a.face, a.right);
      p.mood = a.face;
      p.speaks = a.speaks;
      if (!p.canvas.parentNode) this.box.append(p.canvas);
      p.canvas.classList.toggle('right', a.right);
      p.canvas.classList.toggle('quiet', !a.speaks);
      return p;
    });
  }

  get empty() { return !this.#here.length; }

  update(dt, letter) { for (const p of this.#here) p.update(dt, letter, p.speaks, !p.speaks); }
}
