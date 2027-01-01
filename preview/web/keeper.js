// Keeps how far somebody has come: in the browser at once, and in the account of whoever plays as soon as it answers. A phone may empty its
// browser after some days; the account stays, and another device finds the same story there.

const PARTS = ['settings', 'log', 'story'];
const PLACE = 'save';           // The name of the one document below data/users/<id>.
const PATIENCE = 12000;         // How long the game waits for the account before it begins without it.

const read = text => { try { return JSON.parse(text) ?? {}; } catch { return {}; } };

/** How much there is to lose in a story: which script it belongs to, endings seen, chapters begun. */
const reach = text => { const s = read(text); return [s.version ?? 0, s.endings?.length ?? 0, s.beginnings?.length ?? 0, s.begun ? 1 : 0]; };
const flown = text => read(text).flightSeconds ?? 0;

/** Whether the first story has come further than the second. */
export function further(a, b) {
  const [x, y] = [reach(a), reach(b)], i = x.findIndex((v, k) => v !== y[k]);
  return i >= 0 && x[i] > y[i];
}

/**
 * What is right when browser and account differ. Whatever was not touched here is taken from the account. What was changed here since the two
 * last agreed is newer. If they never agreed, or another device wrote in between, the story that has come further stays. Flying hours only grow.
 */
export function merge(here, there) {
  const agreed = !!here.base && here.base === there.stamp, out = { base: there.stamp ?? null, changed: [] };
  for (const part of PARTS) {
    const mine = here[part] ?? '', theirs = there[part] ?? '', touched = !!mine && here.changed?.includes(part);
    let keep = touched || !theirs;
    if (part === 'log' && theirs) keep = touched && flown(mine) >= flown(theirs);
    if (part === 'story' && touched && theirs && !agreed) keep = !further(theirs, mine);
    out[part] = keep ? mine : theirs;
    if (touched && out[part] !== theirs) out.changed.push(part);
  }
  return out;
}

export class Keeper {
  #name; #told; #here = {}; #there = null; #doc = null; #busy = false; #sending = null; #pause = 0;
  #now = null; #adopt = null; #found;
  /** 'asking' until the account has answered, 'account', 'browser' when there is only that, or 'nowhere'. */
  state = 'asking';

  /** `told` is called whenever the state changes. */
  constructor(name, told) {
    this.#name = name;
    this.#told = told;
  }

  /** Everything that is known before the game begins. `kept` comes from a page that was replaced by a newer one. */
  async open(kept) {
    let here = kept?.settings ? kept : {};
    if (!here.settings) try { here = read(localStorage.getItem(this.#name)); } catch { /* No storage at all. */ }
    // Saves from before there was an account count as changed.
    this.#here = { ...here, changed: here.changed ?? PARTS.filter(part => here[part]) };
    navigator.storage?.persist?.()?.catch?.(() => {});
    const found = new Promise(done => { this.#found = done; });
    this.#ask().catch(() => this.#alone());
    await Promise.race([found, new Promise(done => setTimeout(done, PATIENCE))]);
    if (this.#there) this.#here = merge(this.#here, this.#there);
    return this.#here;
  }

  async #ask() {
    const claude = window.claude;
    if (!claude?.use) return this.#alone();
    const [db, user] = await Promise.all([claude.use('db'), claude.use('user')]), id = await user?.id();
    if (!db || !id) return this.#alone();
    const doc = db.doc(`data/users/${id}/${PLACE}`);
    doc.onSnapshot(snap => {
      // Only what the account itself says counts: an old copy or silence does not mean that nothing is there.
      if (snap.metadata.fromCache || snap.metadata.hasPendingWrites) return;
      const there = (snap.exists && snap.data()) || {};
      if (this.#there && (there.stamp === this.#there.stamp || there.stamp === this.#sending)) return;
      this.#doc = doc;
      this.#there = there;
      this.#say('account');
      this.#found();
      this.settle();
    }, () => this.#alone());
  }

  #alone() {
    this.#doc = null;
    this.#say(this.#write() ? 'browser' : 'nowhere');
    this.#found();
  }

  #say(state) {
    if (this.state === state) return;
    this.state = state;
    this.#told();
  }

  /** From now on the game runs. `now` tells how it stands; `adopt` takes over another story, or says no while one is being told. */
  begin(now, adopt) {
    this.#now = now;
    this.#adopt = adopt;
    Object.assign(this.#here, now());
    this.settle();
  }

  record() { return { ...this.#here }; }

  save() {
    if (!this.#now) return;
    const now = this.#now();
    for (const part of PARTS) {
      if (now[part] !== this.#here[part] && !this.#here.changed.includes(part)) this.#here.changed.push(part);
    }
    Object.assign(this.#here, now);
    if (!this.#write() && this.state === 'browser') this.#say('nowhere');
    this.#send();
  }

  /** Looks whether the account knows a better story than the one that is open here. */
  settle() {
    if (!this.#now || !this.#there) return;
    if (this.#here.base !== (this.#there.stamp ?? null)) {
      const both = merge(this.#here, this.#there), other = both.story !== this.#here.story;
      if (other && !this.#adopt(both.story)) return;
      this.#here = { ...both, ...this.#now() };
      this.#write();
    }
    this.#send();
  }

  #write() {
    try {
      if (this.#here.settings) localStorage.setItem(this.#name, JSON.stringify(this.#here));
      else localStorage.getItem(this.#name);
      return true;
    } catch { return false; }
  }

  /** One write at a time, and only when something has changed. */
  async #send() {
    if (!this.#doc || this.#busy || !this.#now) return;
    const both = merge(this.#here, this.#there);
    if (!both.changed.length) return;
    const was = { ...this.#here }, agreed = was.base === (this.#there.stamp ?? null), body = { stamp: this.#sending = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}` };
    for (const part of PARTS) body[part] = both[part];
    this.#busy = true;
    try {
      await this.#doc.set(body);
      this.#there = body;
      // A better story in the account waits until nobody is being told one: then the two have not agreed yet.
      if (agreed || body.story === was.story) this.#here.base = body.stamp;
      this.#here.changed = this.#here.changed.filter(part => this.#here[part] !== was[part]);
      this.#pause = 0;
      this.#say('account');
      this.#write();
      this.#busy = false;
      this.#send();
    } catch (error) {
      this.#busy = false;
      if (['revoked', 'not_granted', 'invalid_argument', 'capability_disabled', 'capability_removed'].includes(error?.code)) return this.#alone();
      this.#say(this.#write() ? 'browser' : 'nowhere');      // Until the next attempt succeeds.
      this.#pause = Math.min(60000, (this.#pause || 2500) * 2);
      setTimeout(() => this.#send(), this.#pause);
    }
  }
}
