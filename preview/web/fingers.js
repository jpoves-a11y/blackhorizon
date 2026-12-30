// Fingers and the mouse on the picture, passed on as down, move and up with small numbers counted from zero.

/**
 * Browsers number fingers as they please. On the iPhone the numbers are huge, and many of them negative. A browser may also never say
 * that a finger has gone, for example after a notification. Touch events name every finger on the glass each time, so one that was
 * forgotten is let go with the next touch instead of holding a control down for ever.
 */
export class Fingers {
  #held = new Map();              // The browser's name of a finger, to our number and its last place.

  /**
   * `place` turns an event or a touch into a point of the picture. `down(n, p)`, `move(n, p, from)` and `up(n)` hear about each finger, and
   * `lost(n)` instead of `up(n)` when the browser or the system has taken it away: then nobody has let go of anything on purpose.
   */
  constructor(element, { place, down, move, up, lost }) {
    Object.assign(this, { place, down, move, up, lost });
    const touching = 'ontouchstart' in window, on = (type, act) => element.addEventListener(type, act, { passive: false });
    on('touchstart', e => {
      if (e.cancelable) e.preventDefault();
      this.#keep(e.touches);
      for (const t of e.changedTouches) this.#press(t.identifier, t);
    });
    on('touchmove', e => {
      if (e.cancelable) e.preventDefault();
      for (const t of e.changedTouches) this.#shift(t.identifier, t);
    });
    for (const type of ['touchend', 'touchcancel']) on(type, e => {
      if (e.cancelable) e.preventDefault();
      for (const t of e.changedTouches) this.#release(t.identifier, type === 'touchcancel');
      this.#keep(e.touches);
    });
    // The mouse, and fingers in a browser without touch events. Elsewhere a finger sends both kinds and must not count twice.
    const mine = e => e.pointerType === 'mouse' || !touching, name = e => `pointer ${e.pointerId}`;
    on('pointerdown', e => {
      if (!mine(e)) return;
      e.preventDefault();
      try { element.setPointerCapture(e.pointerId); } catch { /* already gone */ }
      this.#press(name(e), e);
    });
    on('pointermove', e => this.#shift(name(e), e));
    for (const type of ['pointerup', 'pointercancel']) on(type, e => this.#release(name(e), type === 'pointercancel'));
  }

  get count() { return this.#held.size; }

  #press(key, e) {
    this.#release(key, true);
    const taken = new Set([...this.#held.values()].map(f => f.number));
    let number = 0;
    while (taken.has(number)) number++;
    const at = this.place(e);
    this.#held.set(key, { number, at });
    this.down(number, at);
  }

  #shift(key, e) {
    const finger = this.#held.get(key);
    if (!finger) return;
    const from = finger.at;
    finger.at = this.place(e);
    this.move(finger.number, finger.at, from);
  }

  #release(key, lost) {
    const finger = this.#held.get(key);
    if (!finger) return;
    this.#held.delete(key);
    if (lost) this.lost(finger.number);
    else this.up(finger.number);
  }

  /** Lets go of every finger that is not on the glass any more. */
  #keep(touches) {
    const there = new Set(Array.from(touches, t => t.identifier));
    for (const key of [...this.#held.keys()]) if (typeof key === 'number' && !there.has(key)) this.#release(key, true);
  }
}
