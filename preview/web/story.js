// The story on the screen: pages over the live picture, what is said and wanted in flight, and the book in which one can look things up. What
// happens is decided by Campaign in the C# core. This only shows its pages and says when the player wants to go on.

import { t, language } from './texts.js';
import { AT } from './game.js';
import { Portrait, Stage } from './portrait.js';
import { Films } from './films.js';

const $ = id => document.getElementById(id);
// PageKind of the core.
const KINDS = ['none', 'title', 'card', 'talk', 'choice', 'meet', 'learn', 'brief', 'flight', 'failed', 'report', 'fate', 'end', 'watch'];
const [NONE, TITLE, CARD, TALK, CHOICE, MEET, LEARN, BRIEF, FLIGHT, FAILED, REPORT, FATE, END, WATCH] = KINDS.keys();
/** These cover the picture, so nothing has to move behind them. */
const COVERING = new Set([TITLE, CARD, REPORT, FATE, END]);
const GAUGES = ['', 'task', 'seen', 'clock', 'signal'];       // GaugeKind of the core.
const CLOCK = 3;
const AT_LEAST = 0.35;          // Nobody has read a page before that: it was a tap for the one before.
const COVERS = 65536;           // Metres from edge to edge of the picture of the map.

function el(tag, name = '', ...inside) {
  const e = document.createElement(tag);
  if (name) e.className = name;
  e.append(...inside.filter(Boolean));
  return e;
}

const button = (name, text, action) => Object.assign(el('button', name, text), { type: 'button', onclick: e => { e.stopPropagation(); action(); } });
const list = (lines, name = '') => lines.length ? el('ul', name, ...lines.map(l => el('li', '', l))) : '';
const clock = s => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, '0')}`;

export class Story {
  #revision = -1;
  #page = null;
  #kind = NONE;
  #typed = null;
  #age = 0;
  #still = 0;
  #saves = 0;
  #tab = 'story';
  #chosen = null;
  #held = false;
  #waits = false;
  #voice = 0;
  #single = null;

  /**
   * `faces` draws the people, `films` is the list of films, `show(screen)` changes the screen and `keep()` saves. `goesOn` says whether pages turn
   * by themselves, and `setGoesOn` changes that.
   */
  constructor({ game, sound, faces, films, show, keep, goesOn, setGoesOn }) {
    Object.assign(this, { game, bridge: game.bridge, sound, faces, show, keep, goesOn, setGoesOn });
    this.stage = new Stage($('people'), faces);
    this.films = new Films($('picture'), films, (name, loud) => sound.shot(name, loud));
    $('goeson').addEventListener('click', e => { e.stopPropagation(); this.setGoesOn(!this.goesOn()); this.#light(); });
    $('page').addEventListener('click', () => this.tap());
    $('scenemenu').addEventListener('click', e => { e.stopPropagation(); this.show('menu'); });
    addEventListener('keydown', e => {
      if (e.repeat || e.metaKey || e.altKey || e.ctrlKey || $('telling').hidden || $('telling').inert || e.target.closest?.('button, input')) return;
      const answer = this.#page?.answers[+e.key - 1];
      if (answer?.open) this.tell('choose', answer.index);
      else if (['Enter', 'Space', 'ArrowRight'].includes(e.code) && this.#kind !== FLIGHT) this.tap();
    });
  }

  /** Whether a story is being told at the moment. */
  get on() { return this.#kind !== NONE; }
  get flying() { return this.#kind === FLIGHT; }
  /** Scenes one may leave out: whatever has nothing to decide and nothing to fly. */
  get skippable() { return [TALK, CARD, MEET, LEARN, WATCH].includes(this.#kind); }
  /** The live view behind the page does not have to be drawn again. */
  get covered() { return this.#still > 2 || (this.on && this.films.full); }

  tell(wish, what = '') {
    this.bridge.Tell(wish, String(what));
    this.update(0);
  }

  /** Fetches what has been spoken in the language of the player. Until then, and without it, one only reads. */
  async listen(open) {
    const folder = `voices/${language}`;
    this.folder = folder;
    this.sound.setVoices(null);
    this.bridge.LoadVoices('');
    const index = await open(`${folder}/Voices.json`).catch(() => '');
    if (this.folder !== folder || !index) return;               // Somebody has changed the language meanwhile, or there are none.
    this.sound.setVoices(JSON.parse(index), folder);
    this.bridge.LoadVoices(index);
  }

  /** While a menu lies over the page, nobody goes on speaking. */
  hold(held) {
    this.#held = held;
    this.#wait();
  }

  #wait() {
    this.bridge.HoldStory(this.#held, this.#waits);
    this.films.hold(this.#held || this.#kind === MEET);         // Whoever is introduced makes the picture stand still.
    if (this.#held) {
      this.sound.voice('');
      this.#voice = 0;
    }
  }

  /** Back from the menu to where one was. */
  resume() {
    this.hold(false);
    this.bridge.Pause(COVERING.has(this.#kind) || this.#kind === FAILED);
    this.show(this.flying ? 'flight' : 'scene');
  }

  begin() { this.tell('begin'); }
  goOn() { this.tell('continue'); }
  leave() { this.tell('leave'); }

  /** A tap on the page finishes the line that is being written, and the next one turns the page. */
  tap() {
    if (this.#kind === WATCH && this.#age > AT_LEAST) this.tell('next');
    else this.tell('tap');
  }

  /** Once a frame, after the core. */
  update(dt) {
    const state = this.game.state, at = AT.story;
    if (!state[at] && !this.on) return;
    if (state[at + 7] !== this.#saves) {
      this.#saves = state[at + 7];
      this.keep();
    }
    this.#age += dt;
    this.films.update(dt);
    if (state[at] !== this.#kind || state[at + 1] !== this.#revision || !this.#page) this.#turn(JSON.parse(this.bridge.StoryPageJson()));
    if (this.films.air !== '') this.sound.setAir(this.films.air ?? this.#page.air);
    if (!this.on) return;
    const [, , share, dark, gauge, value, frozen, , letters, lips, voice, heard] = state.subarray(at, at + 12), hurry = document.querySelectorAll('#telling .hurry i');
    if (this.#typed) this.#write(letters);
    if (this.#waits !== this.sound.expect(this.#page.voices)) {
      this.#waits = !this.#waits;
      this.#wait();
    }
    // The core says who is to be heard, and from which moment on. After a menu that is in the middle of a line.
    if (voice !== this.#voice && !this.#held && this.sound.voice(voice ? this.bridge.StorySays() : '', heard)) this.#voice = voice;
    const letter = String.fromCharCode(lips || 120);
    this.stage.update(dt, letter);
    this.#single?.update(dt, letter, this.#single.speaks);
    for (const bar of hurry) bar.style.transform = `scaleX(${share})`;
    $('fade').style.opacity = this.flying ? dark : 0;
    this.#still = COVERING.has(this.#kind) || (this.flying && frozen) ? this.#still + 1 : 0;
    if (this.flying) this.#measure(gauge, value);
    if ($('telling').dataset.film !== this.films.place) $('telling').dataset.film = this.films.place;
    if (this.#kind === WATCH && !this.#held && this.films.over) this.tell('next');
  }

  // ---- Pages -------------------------------------------------------------------------------------------------------------------

  #turn(p) {
    const state = this.game.state, before = this.#kind, box = $('page');
    this.#kind = p.kind;
    this.#revision = state[AT.story + 1];
    this.#page = p;
    this.sound.setSong(p.music);
    this.#waits = this.sound.expect(p.voices);
    this.#wait();
    for (const name of p.sounds) this.sound.page(name);
    $('news').textContent = p.news || $('news').textContent;
    $('news').classList.toggle('show', !!p.news);
    this.stage.show(p.stage);
    this.films.show(p.picture);
    this.films.expect(p.ahead);
    if (!this.on) {
      this.#typed = this.#single = null;
      this.sound.voice('');
      this.#voice = 0;
      box.dataset.key = '';
      box.replaceChildren();
      this.show('ended');
      return;
    }
    if (this.#kind !== before) {
      // Nothing flies on by itself into a mountain while somebody reads.
      this.bridge.Pause(COVERING.has(this.#kind) || (this.#kind === FAILED && !state[AT.lost]));
      this.bridge.ShowDisplay(this.flying);
      this.show(this.flying ? 'flight' : 'scene');
    }
    this.#radio(p);
    $('telling').dataset.sight = this.flying ? p.sight : 0;
    const introduced = this.flying && p.last, look = this.flying ? (introduced ? MEET : NONE) : this.#kind;
    const key = [look, p.title, p.who, p.name, p.text, p.where, p.lines.length, p.last].join('|');
    if (box.dataset.key === key && look !== NONE) {
      return;                   // Only the news has changed.
    }
    Object.assign(box.dataset, { key, who: p.who, kind: KINDS[look] });
    box.className = p.side;
    box.classList.toggle('peopled', !this.stage.empty);
    box.hidden = look === NONE;
    $('telling').dataset.kind = KINDS[look];
    this.#light();
    this.#age = 0;
    this.#typed = null;
    if (!this.flying || introduced) this.#single = null;
    const make = { [TITLE]: this.#title, [CARD]: this.#card, [TALK]: this.#talk, [CHOICE]: this.#choice, [MEET]: this.#meet, [LEARN]: this.#learn,
      [BRIEF]: this.#brief, [FAILED]: this.#failed, [REPORT]: this.#report, [FATE]: this.#fate, [END]: this.#end }[look];
    box.replaceChildren(...(make ? make.call(this, p).filter(Boolean) : []));
    box.querySelector('.lead')?.focus({ preventScroll: true });
  }

  #title(p) {
    return [el('div', 'number', p.chapter), el('h2', '', p.title), el('p', 'when', p.when), ...p.lines.map(l => el('p', 'sofar', l)), this.#more()];
  }

  #card(p) { return [el('h2', '', p.text), this.#more()]; }

  #talk(p) { return [p.where && el('p', 'where', p.where), el('div', 'words', this.#speaker(p), this.#type(p.text))]; }

  #speaker(p) { return p.name && el('p', 'name', p.name, p.mood && el('i', '', p.mood)); }

  #choice(p) {
    return [p.where && el('p', 'where', p.where), el('div', 'question', el('p', '', p.text), this.#answers(p))];
  }

  #answers(p) {
    const box = el('div', p.answers.length > 3 ? 'answers many' : 'answers');
    for (const a of p.answers) {
      const note = a.open ? a.stakes : a.locked, b = button(a.open ? '' : 'locked', el('b', '', a.text), () => {
        if (this.#age > AT_LEAST || this.flying) this.tell('choose', a.index);
      });
      if (note) b.append(el('small', '', note));
      b.disabled = !a.open;
      box.append(b);
    }
    return el('div', p.hurry ? 'hurry' : '', p.hurry && el('i'), box);
  }

  #meet(p) {
    return [el('div', 'colour', this.#face(p, false, true)), el('div', 'words', el('h2', '', p.name), p.call && el('p', 'call', p.call), p.role && el('p', 'role', p.role), el('p', 'says', p.text)),
      this.#more()];
  }

  #learn(p) {
    return [el('div', 'paper', el('p', 'stamp', t('story.evidence')), el('h2', '', p.name), el('p', '', p.text), el('p', 'count', p.role)), this.#more()];
  }

  #brief(p) {
    return [el('p', 'where', p.title), this.#chart(p.marks, p.start, p.route), this.#face(p, true), el('div', 'words', this.#speaker(p), this.#type(p.text)),
      p.last && button('lead', t('story.fly'), () => this.tell('next'))];
  }

  #failed(p) {
    const buttons = el('div', 'buttons', button('lead', t('story.retry'), () => this.tell('retry')),
      p.skip && button('', t('story.without'), () => this.tell('skip')), button('', t('story.leave'), () => this.leave()));
    return [el('div', 'words', el('h2', '', p.name), el('p', '', p.text), buttons)];
  }

  #report(p) {
    return [el('div', 'words', el('p', 'number', p.chapter), el('h2', '', p.title), p.lines.length > 0 && el('h3', '', t('story.came')), list(p.lines),
      p.changed.length > 0 && el('h3', '', t('story.remember')), list(p.changed, 'changed')), button('lead', t('story.next'), () => this.tell('next'))];
  }

  #fate(p) { return [this.#face(p, false), el('div', 'words', this.#speaker(p), this.#type(p.text))]; }

  #end(p) {
    return [el('div', 'words', el('p', 'count', p.role), el('h2', '', p.name), el('p', '', p.text), button('lead', t('story.closeBook'), () => this.tell('next')))];
  }

  #more() { return el('i', 'more'); }

  /** Somebody who is alone on a page. The picture goes on moving from one page to the next. */
  #face({ portrait, face }, speaks, whole = false) {
    if (!this.faces.has(portrait)) return '';
    if (this.#single?.name !== portrait || this.#single.whole !== whole) this.#single = new Portrait(this.faces, portrait, face, false, whole);
    Object.assign(this.#single, { mood: face, speaks });
    return this.#single.canvas;
  }

  /** The button that lets the pages turn by themselves, or not. */
  #light() { $('goeson').setAttribute('aria-pressed', !!this.goesOn()); }

  /** The whole text is there from the beginning, only unseen, so that no word jumps to the next line. */
  #type(text) {
    const seen = el('span'), rest = el('span', 'rest', text);
    this.#typed = { seen, rest, text };
    $('page').classList.remove('written');
    return el('p', 'line', seen, rest, this.#more());
  }

  #write(at) {
    const { seen, rest, text } = this.#typed, n = Math.min(text.length, at);
    if (seen.textContent.length !== n) {
      seen.textContent = text.slice(0, n);
      rest.textContent = text.slice(n);
    }
    $('page').classList.toggle('written', n >= text.length);
    if (n >= text.length) this.#typed = null;
  }

  // ---- In flight -----------------------------------------------------------------------------------------------------------------

  /** `unit` pixels make one of the core's points. */
  place(unit, height) {
    this.#still = 0;
    this.size = { unit, height };
    this.#fit();
  }

  /** Between the controls for the two thumbs, and under the readings. The buttons for the weapons come and go. */
  #fit() {
    const { unit, height } = this.size;
    const [left, right, bottom, top] = this.bridge.MessagePlace().map(v => v * unit), middle = `${(left + right) / 2}px`;
    for (const id of ['radio', 'asked']) Object.assign($(id).style, { left: middle, bottom: `${bottom}px` });
    $('radio').style.width = `min(58cqw, ${right - left - 12}px)`;
    $('asked').style.width = `min(62cqw, ${Math.max(right - left - 12, 330 * unit)}px)`;
    $('wish').style.top = `${height - top}px`;
  }

  #radio(p) {
    if (this.flying) this.#fit();
    const speaks = this.flying && !p.last, asked = speaks && p.answers.length > 0, says = speaks && !asked && !!p.text;
    $('radio').classList.toggle('show', says);
    if (says && $('radio').dataset.text !== p.who + p.text) {
      $('radio').dataset.text = p.who + p.text;
      $('radio').dataset.sight = p.sight;
      $('radio').className = `show ${p.side}`;
      if (!this.faces.has(p.portrait)) this.#single = null;
      $('radio').replaceChildren(...[this.#face(p, true), el('div', '', p.name && el('b', '', p.name), el('p', '', p.text))].filter(Boolean));
    }
    if (!asked) $('asked').replaceChildren();
    else if (!$('asked').childElementCount) $('asked').replaceChildren(el('p', '', p.text), this.#answers(p));
    const wish = $('wish');
    wish.hidden = !speaks || !p.goal;
    if (wish.hidden || wish.dataset.text === p.goal + p.hint + p.extra + p.done) return;
    const fresh = wish.dataset.goal !== p.goal;
    Object.assign(wish.dataset, { text: p.goal + p.hint + p.extra + p.done, goal: p.goal });
    wish.replaceChildren(...[el('b', '', p.goal), el('i', 'gauge', el('i')), p.hint && el('p', '', p.hint), p.extra && el('p', 'extra', p.extra)].filter(Boolean));
    wish.classList.toggle('fresh', fresh);
    wish.classList.toggle('done', p.done);
    this.gauge = '';
  }

  /** The bar or the clock beside the goal. */
  #measure(kind, value) {
    const gauge = $('wish').querySelector('.gauge');
    if (!gauge) return;
    const text = kind === CLOCK ? clock(value) : '';
    if (this.gauge !== GAUGES[kind] + text) {
      this.gauge = GAUGES[kind] + text;
      gauge.className = `gauge ${GAUGES[kind]}`;
      gauge.dataset.time = text;
      gauge.classList.toggle('late', kind === CLOCK && value < 10);
    }
    if (kind && kind !== CLOCK) gauge.firstChild.style.transform = `scaleX(${Math.min(1, value)})`;
  }

  // ---- The map --------------------------------------------------------------------------------------------------------------------

  /** The part of the region in which all this takes place, with a pin for every place, and with a line if the flight leads from one to the next. */
  #chart(marks, start, route) {
    const points = start ? [start, ...marks] : marks, ratio = 1.5;
    const range = (key, whole) => points.length ? [Math.min(...points.map(m => m[key])), Math.max(...points.map(m => m[key]))] : whole;
    const [west, east] = range('east', [-30000, 26000]), [south, north] = range('north', [-24000, 26000]);
    const wide = Math.max(15000, (east - west) * 1.5, (north - south) * 1.6 * ratio), high = wide / ratio, unit = wide / 100;
    const left = (west + east - wide) / 2, top = -(north + south) / 2 - high / 2;
    const svg = (tag, values, text) => {
      const e = document.createElementNS('http://www.w3.org/2000/svg', tag);
      for (const [k, v] of Object.entries(values)) e.setAttribute(k, v);
      if (text) e.textContent = text;
      return e;
    };
    const map = svg('svg', { class: 'chart', viewBox: `${left} ${top} ${wide} ${high}`, preserveAspectRatio: 'xMidYMid slice', 'aria-hidden': true });
    map.append(svg('image', { href: 'art/map.jpg', x: -COVERS / 2, y: -COVERS / 2, width: COVERS, height: COVERS }));
    if (route) map.append(svg('polyline', { points: points.map(m => `${m.east},${-m.north}`).join(' '), 'stroke-width': 0.5 * unit, 'stroke-dasharray': `${1.6 * unit} ${1.2 * unit}` }));
    if (start) map.append(svg('circle', { cx: start.east, cy: -start.north, r: 1.3 * unit, class: 'start', 'stroke-width': 0.55 * unit }));
    // Names go where no other name is yet: to the right, to the left, below or above.
    const size = 4.1 * unit, taken = [];
    for (const m of points.filter(m => m.name)) {
      const x = m.east, y = -m.north, long = m.name.length * size * 0.5;
      const spots = [[x + 2 * unit, y + size * 0.35, 'start'], [x - 2 * unit, y + size * 0.35, 'end'], [x, y + size * 1.35, 'middle'], [x, y - size * 0.7, 'middle']].map(([tx, ty, anchor]) => {
        const from = anchor === 'start' ? tx : anchor === 'end' ? tx - long : tx - long / 2;
        return { tx, ty, anchor, box: [from, ty - size, from + long, ty + size * 0.25] };
      });
      const fits = ({ box: [a, b, c, d] }) => a > left + unit && c < left + wide - unit && b > top && d < top + high && !taken.some(o => a < o[2] && c > o[0] && b < o[3] && d > o[1]);
      const spot = spots.find(fits);
      if (m !== start) map.append(svg('circle', { cx: x, cy: y, r: 1.1 * unit, class: 'pin' }));
      taken.push([x - 1.4 * unit, y - 1.4 * unit, x + 1.4 * unit, y + 1.4 * unit]);
      if (!spot) continue;
      taken.push(spot.box);
      map.append(svg('text', { x: spot.tx, y: spot.ty, 'font-size': size, 'text-anchor': spot.anchor, 'stroke-width': 0.9 * unit, class: m === start ? 'here' : '' }, m.name));
    }
    return map;
  }

  // ---- The book --------------------------------------------------------------------------------------------------------------------

  /** Everything that one can look up: how far one has come, chapters, people, evidence and endings. */
  open(tab = 'story') {
    this.#tab = tab;
    this.#chosen = null;
    this.book();
  }

  book() {
    const b = JSON.parse(this.bridge.StoryBookJson());
    const tabs = [['story', 'story.tabStory'], ['chapters', 'story.tabChapters'], ['people', 'story.tabPeople'], ['proofs', 'story.tabProofs'], ['endings', 'story.tabEndings']];
    $('booktabs').replaceChildren(...tabs.map(([name, key]) => {
      const e = button('', t(key), () => this.open(name));
      e.setAttribute('aria-pressed', name === this.#tab);
      return e;
    }));
    $('bookbody').replaceChildren(...{ story: this.#front, chapters: this.#chapters, people: this.#people, proofs: this.#proofs, endings: this.#endings }[this.#tab].call(this, b).filter(Boolean));
    $('bookbody').className = `body ${this.#tab}`;
    $('bookbody').scrollTop = 0;
  }

  /** Where the story stands, for the main menu. */
  standing() {
    const b = JSON.parse(this.bridge.StoryBookJson());
    return b.begun ? `${b.chapter}. ${b.title}` : '';
  }

  #front(b) {
    if (this.#chosen === 'again') {
      return [el('p', '', t('story.againSure')), el('div', 'buttons', button('lead', t('story.again'), () => this.begin()), button('', t('menu.back'), () => this.open()))];
    }
    if (!b.begun) {
      return [el('h3', '', t('story.name')), el('p', 'pitch', t('story.pitch')), el('div', 'buttons', button('lead', t(b.finished ? 'story.again' : 'story.begin'), () => this.begin()))];
    }
    return [el('p', 'number', b.chapter), el('h3', 'big', b.title), b.soFar.length > 0 && el('p', 'label', t('story.soFar')), ...b.soFar.map(l => el('p', '', l)),
      el('div', 'buttons', button('lead', t('story.goOn'), () => this.goOn()), button('', t('story.again'), () => { this.#chosen = 'again'; this.book(); }))];
  }

  #chapters(b) {
    const seen = b.chapters.filter(c => c.seen), chosen = b.chapters.find(c => c.id === this.#chosen) ?? b.chapters.find(c => c.now) ?? seen[seen.length - 1], rows = [];
    let act = 0;
    for (const c of b.chapters) {
      if (c.act !== act) rows.push(el('p', 'label', t(`story.act${act = c.act}`)));
      if (c.side && !c.seen) continue;                          // Nobody has to know what they have not found.
      const e = button(c.seen ? '' : 'later', el('small', '', c.number), () => { this.#chosen = c.id; this.book(); });
      e.append(c.seen ? c.title : '· · ·');
      e.disabled = !c.seen;
      e.setAttribute('aria-pressed', c === chosen);
      rows.push(e);
    }
    const page = chosen ? [this.#chart(chosen.marks), el('h3', '', chosen.title), el('p', 'label', chosen.when), list(chosen.changed, 'changed'),
      el('div', 'buttons', button('lead', t('story.goBack'), () => this.tell('back', chosen.id))), el('p', 'note', t('story.goBackNote'))] : [el('p', '', t('story.later'))];
    return [el('div', 'column', ...rows), el('div', 'column', ...page.filter(Boolean))];
  }

  #people(b) {
    if (!b.people.length) return [el('p', '', t('story.nobodyYet'))];
    return b.people.map(p => el('article', p.side, this.faces.still(p.portrait) || el('span', 'noface', p.name[0]), el('div', '',
      el('h3', '', p.name, p.call && p.call !== p.name && el('i', '', p.call)), el('p', 'label', p.role),
      p.feeling && el('p', `feeling w${p.warmth + 2}`, p.feeling), ...p.about.map(a => el('p', '', a)))));
  }

  #proofs(b) { return b.proofs.map(p => el('article', p.have ? 'have' : 'missing', el('h3', '', p.have ? p.name : '· · ·'), el('p', '', p.text))); }

  #endings(b) { return b.endings.map(e => el('article', e.seen ? 'have' : 'missing', el('h3', '', e.seen ? e.name : '· · ·'), el('p', '', e.text))); }
}
