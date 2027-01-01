// Plays the built preview the way a phone does: real touches on the buttons the game draws, in a browser without a window.
//
//     node preview/check.js [folder, normally preview/dist]
//
// Needs Playwright with its Chromium. Ends with 1 when something does not work.

const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');

const folder = path.resolve(process.argv[2] ?? path.join(__dirname, 'dist'));
const PHONES = { 'phone on its side': [844, 390], 'phone upright': [390, 844], 'small phone': [667, 375] };
/** What an iPhone calls itself. The page helps its speaker along. */
const IPHONE = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.5 Mobile/15E148 Safari/604.1';
const TYPES = {
  '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.wasm': 'application/wasm', '.mp3': 'audio/mpeg', '.mp4': 'video/mp4',
};

const wait = ms => new Promise(done => setTimeout(done, ms));

function serve() {
  const server = http.createServer((request, response) => {
    const file = path.join(folder, decodeURIComponent(new URL(request.url, 'http://x').pathname).replace(/\/$/, '/index.html'));
    if (!file.startsWith(folder) || !fs.existsSync(file)) return response.writeHead(404).end();
    response.writeHead(200, { 'Content-Type': TYPES[path.extname(file)] ?? 'application/octet-stream' });
    fs.createReadStream(file).pipe(response);
  });
  return new Promise(done => server.listen(0, '127.0.0.1', () => done(server)));
}

/** The account of a player as claude.ai offers it to a page: one document, which every phone that is signed in reads and writes. */
class Account {
  saved = null;
  writes = 0;
  /** Whether phones that ask get no answer. */
  silent = false;

  async signIn(context) {
    await context.exposeFunction('accountGet', async () => { if (this.silent) await new Promise(() => {}); return this.saved; });
    await context.exposeFunction('accountSet', data => { this.saved = data; this.writes++; });
    await context.addInitScript(() => {
      const snap = data => ({ exists: !!data, data: () => data ?? undefined, metadata: { fromCache: false, hasPendingWrites: false } });
      const doc = path => {
        if (path !== 'data/users/somebody/save') throw new TypeError(path);
        return { onSnapshot: next => { next({ ...snap(null), metadata: { fromCache: true } }); window.answer = d => next(snap(d)); window.accountGet().then(window.answer); }, set: data => window.accountSet(JSON.parse(JSON.stringify(data))) };
      };
      window.claude = { use: async name => ({ db: { doc }, user: { id: async () => 'somebody' } })[name] ?? null };
    });
  }

  get story() { return JSON.parse(this.saved?.story || '{}'); }
}

/** Progress has to outlive the storage of a browser, which a phone empties after some days. */
async function progress(browser, url, report) {
  const account = new Account(), size = PHONES['small phone'], check = (what, run) => run().then(() => report(what), e => report(what, e.message));
  const standing = phone => phone.page.evaluate(() => [window.preview.keeper.state, document.getElementById('standing').textContent]);
  const away = async phone => { await phone.page.evaluate(() => { window.preview.story.leave(); window.preview.menu(); }); await wait(300); };
  await check('the story is written to the account of the player', async () => {
    const phone = await Phone.open(browser, url, size, account);
    expect('something was written before anything happened', account.writes === 0);
    await phone.tell('soup/broom');
    await away(phone);
    expect(`in the account: ${JSON.stringify(account.saved)?.slice(0, 120)}`, account.story.chapter === 'soup' && account.story.begun);
    expect(`it takes ${JSON.stringify(account.saved).length} letters`, JSON.stringify(account.saved).length < 200000);
    await phone.page.context().close();
  });
  const first = JSON.stringify(account.saved);
  await check('another phone, or one whose browser was emptied, finds the story again', async () => {
    const phone = await Phone.open(browser, url, size, account), [state, where] = await standing(phone);
    expect(`state ${state}, standing "${where}"`, state === 'account' && where);
    expect('it was overwritten', JSON.stringify(account.saved) === first);
    await phone.page.context().close();
  });
  await check('an account that answers late is not overwritten with a story that has only begun', async () => {
    const far = account.story;
    far.beginnings = ['prologue', 'lamps', 'soup'].map(chapter => ({ chapter, names: [], values: [] }));
    account.saved = { ...account.saved, stamp: 'other phone', story: JSON.stringify(far) };
    account.silent = true;
    const phone = await Phone.open(browser, url, size, account);
    expect('it did not begin without the account', (await standing(phone))[0] === 'asking' && !(await standing(phone))[1]);
    await phone.page.evaluate(() => window.preview.story.begin());
    await phone.until(() => window.preview.story.on, 'new story');
    expect('something was written before the account had answered', account.saved.stamp === 'other phone');
    account.silent = false;
    await phone.page.evaluate(async () => window.answer(await window.accountGet()));
    await wait(300);
    await away(phone);
    expect(`in the account: ${account.saved.story.slice(0, 120)}`, account.story.chapter === 'soup' && account.story.beginnings.length === 3);
    expect('the phone did not take it over', (await phone.page.evaluate(() => JSON.parse(window.preview.game.bridge.StorySaveJson()).chapter)) === 'soup');
    await phone.page.evaluate(() => window.preview.story.begin());
    await wait(300);
    await away(phone);
    expect('whoever begins again on purpose does not get a new story', account.story.chapter === 'prologue');
    await phone.page.context().close();
  });
}

/** One phone with the game on it, and as many fingers as wanted. */
class Phone {
  static async open(browser, url, [width, height], account) {
    const phone = new Phone();
    const context = await browser.newContext({ viewport: { width, height }, hasTouch: true, isMobile: true, locale: 'es-ES', userAgent: IPHONE });
    await context.addInitScript(() => Object.defineProperty(navigator, 'audioSession', { value: { type: 'auto' } }));
    if (account) await account.signIn(context);
    phone.page = await context.newPage();
    phone.problems = [];
    phone.fingers = new Map();
    phone.page.on('console', m => { if (m.type() === 'error') phone.problems.push(m.text()); });
    phone.page.on('pageerror', e => phone.problems.push(e.message));
    await phone.page.goto(url);
    await phone.until(() => window.preview?.screen === 'menu', 'the menu', 90000);
    phone.devtools = await context.newCDPSession(phone.page);
    // Without a graphics card a picture takes most of a second. A few were drawn, the rest is not needed here.
    await phone.page.evaluate(() => { window.preview.renderer.draw = () => {}; });
    return phone;
  }

  async until(condition, what, timeout = 5000) {
    await this.page.waitForFunction(condition, null, { timeout }).catch(() => { throw new Error(`no ${what}`); });
  }

  send(type, fingers = [...this.fingers]) {
    return this.devtools.send('Input.dispatchTouchEvent', { type, touchPoints: fingers.map(([id, [x, y]]) => ({ id, x, y })) });
  }

  async down(finger, control) {
    const at = await this.page.evaluate(name => window.preview.find(name), control);
    if (!at) throw new Error(`${control} is not on the screen`);
    this.fingers.set(finger, at);
    await this.send('touchStart');
  }

  /** The browser lifts the fingers that it is told about, not those that are missing. */
  async up(finger) {
    const lifted = [finger, this.fingers.get(finger)];
    this.fingers.delete(finger);
    await this.send('touchEnd', [lifted]);
  }

  async tap(control) {
    await this.down(9, control);
    await wait(60);
    await this.up(9);
  }

  /** Drags a finger that is down so many points from the middle of its control, right and up as the player sees them. */
  async drag(finger, control, right, up) {
    const from = this.fingers.get(finger);
    const to = await this.page.evaluate(([name, right, up]) => {
      const [x, y] = window.preview.find(name);
      return document.getElementById('stage').classList.contains('turned') ? [x + up, y + right] : [x + right, y - up];
    }, [control, right, up]);
    for (const part of [0.5, 1]) {
      this.fingers.set(finger, from.map((v, i) => v + (to[i] - v) * part));
      await this.send('touchMove');
    }
  }

  async press(text) {
    await this.page.getByRole('button', { name: text, exact: true }).tap();
  }

  /**
   * What is left of cannon, missiles, bombs and flares, points, targets standing, one bit for each button that says "now", fighters in the
   * air and fighters shot down.
   */
  fight() {
    return this.page.evaluate(() => [...window.preview.game.bridge.Fight()]);
  }

  /** Flies straight on, faster than the clock, until so many pictures have passed or one of these numbers of the fight is above zero. */
  wait(pictures, number) {
    return this.page.evaluate(([pictures, number]) => {
      const { bridge } = window.preview.game;
      for (let i = 0; i < pictures; i++) {
        if (bridge.Fight()[number] > 0) return true;
        bridge.Frame(1 / 60, 0, 0, 0, 0.1, 0, 0, 0, false, false, false);
      }
      return false;
    }, [pictures, number]);
  }

  /** Flies to the nearest target of these kinds until a button says "now". */
  hunt(button, kinds = ON_THE_GROUND) {
    return this.fly({ button, kinds });
  }

  /**
   * Flies faster than the clock, with the axes of a gamepad: to the nearest model of some kinds, this much above it, or to a place (east, up,
   * north), or just on. Or nobody steers. It ends when a button says "now", when the lesson has come to this step, this near the place, or
   * once it is as slow as this, in knots.
   */
  fly({ kinds = [], above = 0, place = null, loose = false, button = -1, step = 99, near = 0, slow = -1 }) {
    return this.page.evaluate(([kinds, above, place, loose, bit, step, near, slow]) => {
      const { game, AT } = window.preview, NUMBERS = 8;
      const nearest = (east, north) => {
        let first = 0, best = null, least = Infinity;
        [...game.fightCounts].forEach((count, kind) => {
          for (let i = first; i < first + count && kinds.includes(kind); i++) {
            const [x, y, z] = game.fightModels.subarray(i * NUMBERS, i * NUMBERS + 3), away = Math.hypot(x - east, z - north);
            if (away < least) [best, least] = [[x, y, z], away];
          }
          first += count;
        });
        return best;
      };
      for (let frame = 0; frame < 9000; frame++) {
        const s = game.state;
        const [east, up, north] = [0, 1, 2].map(i => s[AT.eye + i] + s[AT.body + i] + (i === 0 ? s[AT.originEast] : i === 2 ? s[AT.originNorth] : 0));
        const [fx, fy, fz] = s.subarray(AT.bodyForward, AT.bodyForward + 3), model = nearest(east, north);
        const goal = place ?? (model ? [model[0], model[1] + above, model[2]] : [east + 1000 * fx, up, north + 1000 * fz]);
        const turn = Math.atan2(goal[0] - east, goal[2] - north) - Math.atan2(fx, fz), far = Math.hypot(goal[0] - east, goal[2] - north);
        const limit = v => Math.max(-1, Math.min(1, v)), slope = Math.max(-0.3, Math.min(0.3, Math.atan2(goal[1] - up, far)));
        const climb = loose ? 0 : limit((slope - Math.asin(fy)) * 2), side = loose ? 0 : limit(Math.atan2(Math.sin(turn), Math.cos(turn)) * 1.6);
        if (s[AT.step] >= step || far < near || s[AT.knots] < slow) return true;
        game.bridge.Frame(1 / 60, 0, 0, 0, climb, side, 0, 0, false, false, false);
        if (bit >= 0 && game.bridge.Fight()[6] >> bit & 1) return true;
      }
      return false;
    }, [kinds, above, place, loose, button, step, near, slow]);
  }

  /** Waits until the picture comes from this camera, as in CAMERA of the page. */
  async view(camera, what) {
    await this.page.waitForFunction(wanted => window.preview.game.state[window.preview.AT.camera] === wanted, camera, { timeout: 5000 })
      .catch(() => { throw new Error(`no ${what}`); });
  }

  /** With the button of the bomb held: pushes its mark towards the nearest model of a kind until it sticks to a target. Faster than the clock. */
  aim(kind) {
    return this.page.evaluate(kind => {
      const { game, AT } = window.preview, first = [...game.fightCounts].slice(0, kind).reduce((a, b) => a + b, 0);
      for (let frame = 0; frame < 1200; frame++) {
        const [east, , north, on] = game.bridge.Mark();
        if (on >= 0) return true;
        const all = Array.from({ length: game.fightCounts[kind] }, (_, i) => game.fightModels.subarray((first + i) * 8, (first + i) * 8 + 3));
        const [de, dn] = all.map(m => [m[0] - east, m[2] - north]).sort((a, b) => Math.hypot(...a) - Math.hypot(...b))[0];
        const [fx, , fz] = game.state.subarray(AT.bodyForward, AT.bodyForward + 3), flat = Math.hypot(fx, fz), hard = 1 / Math.max(200, Math.hypot(de, dn));
        const ahead = (de * fx + dn * fz) / flat * hard, right = (de * fz - dn * fx) / flat * hard;
        game.bridge.Frame(1 / 60, 0, 0, 0, -ahead, right, 0, 0, false, false, false);
      }
      return false;
    }, kind);
  }

  /** Step of the guided flight, as in GuideStep. */
  lesson() {
    return this.page.evaluate(() => window.preview.game.state[window.preview.AT.step]);
  }

  /** What the story shows: how the page calls it, everything that the core says about it, and whether all of it is written. */
  told() {
    return this.page.evaluate(() => {
      const { game, story, screen } = window.preview, page = document.getElementById('page');
      const look = story.on ? document.getElementById('telling').dataset.kind : 'over';
      return { ...JSON.parse(game.bridge.StoryPageJson()), look, screen, written: !page.querySelector('.line') || page.classList.contains('written') };
    });
  }

  /** Opens the story at a label of its screenplay, "chapter/scene", as if one had come so far. */
  async tell(label) {
    await this.page.evaluate(async label => {
      const { game: { bridge }, story } = window.preview, get = async name => (await fetch(name)).text();
      const { names, texts } = JSON.parse(await get('data/story.json')), chapter = label.split('/')[0];
      if (story.on) story.leave();
      bridge.LoadStory(names, texts, JSON.stringify({ version: 2, begun: true, chapter, label, names: [], values: [], beginnings: [], endings: [] }));
      story.goOn();
    }, label);
    await this.until(() => window.preview.story.on, 'page of the story');
  }

  /** Turns pages faster than anybody reads, until there is one that looks like this. Every question gets its first answer. */
  async turn(look) {
    const there = await this.page.evaluate(look => {
      const { game, story } = window.preview;
      for (let i = 0; i < 60; i++) {
        if (document.getElementById('telling').dataset.kind === look) return true;
        const { answers } = JSON.parse(game.bridge.StoryPageJson());
        if (answers.length) story.tell('choose', answers.find(a => a.open).index);
        else story.tell('next');
      }
      return false;
    }, look);
    expect(`no page of the kind "${look}"`, there);
    // Whoever taps at once meant the page before.
    await wait(450);
  }
}

const expect = (what, holds) => { if (!holds) throw new Error(what); };
const [CANNON, MISSILE, BOMB, FLARES] = [0, 1, 2, 3], [STANDING, COMING, DOWN] = [5, 7, 8], IN_THE_AIR = 2;
/** Places in the list of models that the core counts: what can be aimed at. */
const ON_THE_GROUND = [2, 3, 4, 5, 6], DEPOT = 5, FIGHTER = 12;
/** Views, as in CameraMode. */
const CHASE = 0, FROM_THE_BOMB = 5;
/** Steps of the guided flight, as in GuideStep. */
const STEP = { raiseGear: 4, steer: 5, cannon: 7, missile: 8, flares: 9, bomb: 10, home: 11, lowerGear: 13, final: 14, brake: 15 };
/** A flight of the story in which all weapons may be used. */
const FULLY_ARMED = 'ninety/convoy';
/** East, up, north: beside the lighthouse, west of the runway in line with it, and its far end. */
const LIGHTHOUSE = [-8250, 420, 2900], IN_LINE = [-9500, 500, 0], RUNWAY = [1500, 60, 0];

const CHECKS = {
  async 'the first tap starts the sound, also for the speaker of an iPhone that is switched to silent'(phone) {
    const sound = () => phone.page.evaluate(() => {
      const { context, track } = window.preview.sound;
      return { runs: context?.state === 'running', plays: !!track && track.loop && !track.paused && !track.muted && track.volume === 1, kind: navigator.audioSession.type };
    });
    const turn = away => phone.page.evaluate(away => {
      Object.defineProperty(document, 'hidden', { value: away, configurable: true });
      document.dispatchEvent(new Event('visibilitychange'));
    }, away);
    expect('something plays before the first tap', !(await sound()).runs);
    await phone.page.locator('#go-record').tap();
    await phone.until(() => window.preview.sound.layers && window.preview.sound.track?.currentTime > 0, 'sound');
    const first = await sound();
    expect(`after the first tap: ${JSON.stringify(first)}`, first.runs && first.plays && first.kind === 'playback');
    await turn(true);
    await wait(200);
    const away = await sound();
    expect(`with another app in front: ${JSON.stringify(away)}`, !away.runs && !away.plays);
    await turn(false);
    await wait(200);
    const back = await sound();
    expect(`back again: ${JSON.stringify(back)}`, back.runs && back.plays);
    await phone.page.evaluate(() => window.preview.menu());
  },

  async 'the pause button stops the flight, and it goes on'(phone) {
    await phone.page.evaluate(() => window.preview.fly(0, false));
    await wait(300);
    await phone.tap('Pause');
    await phone.until(() => window.preview.screen === 'pause', 'pause');
    await phone.press('Continuar');
    await phone.until(() => window.preview.screen === 'flight', 'flight after the pause');
  },

  async 'the weapons have buttons in the air, each in its own place'(phone) {
    const places = () => phone.page.evaluate(() => {
      const { game } = window.preview, names = ['Stick', 'Throttle', 'Brake', 'Gear', 'Pause', 'Camera', 'Cannon', 'Missile', 'Bomb', 'Flares'];
      return Object.fromEntries(names.map(name => [name, [...game.bridge.Control(name)]]).filter(([, at]) => at.length));
    });
    expect('buttons for weapons on the ground', !(await places()).Cannon);
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    await phone.until(() => window.preview.game.bridge.Control('Cannon').length, 'button for the cannon');
    const there = Object.entries(await places()), [w, h] = await phone.page.evaluate(() => [innerWidth, innerHeight].sort((a, b) => b - a));
    for (const name of ['Cannon', 'Missile', 'Bomb', 'Flares']) expect(`no button ${name}`, there.some(([other]) => other === name));
    there.forEach(([name, [x, y, wide, high]], i) => {
      expect(`${name} leaves the screen`, x - wide / 2 >= -1 && x + wide / 2 <= w + 1 && y - high / 2 >= -1 && y + high / 2 <= h + 1);
      for (const [other, [ox, oy, owide, ohigh]] of there.slice(i + 1)) {
        const apart = name === 'Throttle' || other === 'Throttle'
          ? Math.abs(x - ox) >= (wide + owide) / 2 - 1 || Math.abs(y - oy) >= (high + ohigh) / 2 - 1 : Math.hypot(x - ox, y - oy) >= (wide + owide) / 2 - 1;
        expect(`${name} and ${other} overlap`, apart);
      }
    });
  },

  async 'one thumb steers while the other fires the cannon'(phone) {
    const bank = () => phone.page.evaluate(() => window.preview.game.state[window.preview.AT.bodyRight + 1]);
    const [before] = await phone.fight(), level = await bank();
    await phone.down(1, 'Stick');
    await phone.drag(1, 'Stick', 45, 0);
    await phone.down(2, 'Cannon');
    await wait(900);
    const [after] = await phone.fight(), banked = await bank();
    await phone.up(2);
    await phone.up(1);
    expect('the cannon did not fire', after < before - 3);
    expect(`the aircraft did not turn right (${level.toFixed(2)}, ${banked.toFixed(2)})`, banked < level - 0.15);
    await wait(200);
    const [released] = await phone.fight();
    await wait(300);
    expect('the cannon goes on by itself', (await phone.fight())[CANNON] >= released);
  },

  async 'let go, the aircraft flies on to where the joystick has pointed it'(phone) {
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    const nose = () => phone.page.evaluate(() => {
      const { game, AT } = window.preview, [east, up, north] = game.state.subarray(AT.bodyForward, AT.bodyForward + 3);
      return { climb: Math.asin(up) * 180 / Math.PI, heading: Math.atan2(east, north) * 180 / Math.PI };
    });
    const turned = (from, to) => (to.heading - from.heading + 540) % 360 - 180, inWords = n => `${n.climb.toFixed(1)}° up, ${n.heading.toFixed(1)}°`;
    const before = await nose();
    // Pulled down like a real one, it climbs.
    await phone.down(1, 'Stick');
    await phone.drag(1, 'Stick', 45, -45);
    await wait(1600);
    await phone.up(1);
    await wait(1200);
    const pointed = await nose();
    await wait(2500);
    const after = await nose(), all = [before, pointed, after].map(inWords).join(', then ');
    expect(`it did not go up to the right (${all})`, pointed.climb > before.climb + 8 && turned(before, pointed) > 8);
    expect(`it did not stay there (${all})`, Math.abs(after.climb - pointed.climb) < 4 && Math.abs(turned(pointed, after)) < 4);
  },

  async 'a tap drops a bomb, another one lights the flares'(phone) {
    for (const [name, weapon] of [['Bomb', BOMB], ['Flares', FLARES]]) {
      const before = (await phone.fight())[weapon];
      await phone.tap(name);
      await wait(250);
      expect(`${name}: ${before} before, ${(await phone.fight())[weapon]} after`, (await phone.fight())[weapon] === before - 1);
    }
  },

  async 'holding the bomb shows the ground below, sliding away cancels it, and letting go drops it on the mark'(phone) {
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    const [, , before, , , standing] = await phone.fight();
    await phone.down(3, 'Bomb');
    await phone.view(FROM_THE_BOMB, 'view of the bomb');
    await phone.drag(3, 'Bomb', -110, 0);
    await phone.view(CHASE, 'way back after sliding away');
    await phone.up(3);
    await wait(300);
    expect('a bomb fell although the finger slid away', (await phone.fight())[BOMB] === before);
    expect('no depot found', await phone.fly({ kinds: [DEPOT], above: 450, near: 3000 }));
    await phone.down(3, 'Bomb');
    await phone.view(FROM_THE_BOMB, 'view of the bomb');
    expect('a bomb fell although the button was held', (await phone.fight())[BOMB] === before);
    expect('the mark does not reach the depot', await phone.aim(DEPOT));
    await phone.up(3);
    await phone.view(CHASE, 'way back after letting go');
    expect('no bomb fell', (await phone.fight())[BOMB] === before - 1);
    for (let i = 0; i < 90 && (await phone.fight())[STANDING] === standing; i++) await phone.wait(10);
    expect('the depot still stands', (await phone.fight())[STANDING] < standing);
  },

  async 'the mark of the bomb stays inside the fence, and the fence with the aircraft'(phone) {
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    const away = () => phone.page.evaluate(() => {
      const { game, AT } = window.preview, s = game.state, [east, , north] = game.bridge.Mark();
      return Math.hypot(east - s[AT.eye] - s[AT.body] - s[AT.originEast], north - s[AT.eye + 2] - s[AT.body + 2] - s[AT.originNorth]);
    });
    await phone.down(3, 'Bomb');
    await phone.view(FROM_THE_BOMB, 'view of the bomb');
    const first = await away();
    await phone.down(1, 'Stick');
    await phone.drag(1, 'Stick', 0, 60);
    await wait(2500);
    const pushed = await away();
    await phone.up(1);
    await wait(1500);
    const later = await away(), all = [first, pushed, later].map(m => `${m.toFixed(0)} m`).join(', then ');
    await phone.drag(3, 'Bomb', -110, 0);
    await phone.up(3);
    expect(`the thumb does not push it onward, or too far (${all})`, pushed > first + 100 && pushed < 620);
    expect(`it did not go along with the aircraft (${all})`, Math.abs(later - pushed) < 60);
  },

  async 'the missile leaves once its button is green, and destroys something'(phone) {
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    const fight = await phone.fight(), before = fight[MISSILE], standing = fight[STANDING];
    expect('no target came into the circle', await phone.hunt(MISSILE));
    await phone.tap('Missile');
    await wait(200);
    expect('the missile did not leave', (await phone.fight())[MISSILE] === before - 1);
    for (let i = 0; i < 6 && (await phone.fight())[STANDING] === standing; i++) {
      await phone.hunt(MISSILE);
      await phone.tap('Missile');
      await phone.wait(420);
    }
    expect('nothing was destroyed', (await phone.fight())[STANDING] < standing);
  },

  async 'a fighter comes after a while, and a missile brings it down'(phone) {
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    expect('somebody is there from the start', (await phone.fight())[COMING] === 0);
    expect('nobody came', await phone.wait(3000, COMING));
    for (let i = 0; i < 8 && !(await phone.fight())[DOWN]; i++) {
      expect('no fighter came into the circle', await phone.hunt(MISSILE, [FIGHTER]));
      await phone.tap('Missile');
      await phone.wait(240, DOWN);
    }
    expect('no fighter was shot down', (await phone.fight())[DOWN] > 0);
  },

  async 'a wing that is hit smokes, then it burns, and a new flight begins with a whole aircraft'(phone) {
    const LEFT_WING = 2, look = () => phone.page.evaluate(() => {
      const { game, AT } = window.preview, marks = [...game.state.subarray(AT.wounds, AT.wounds + 32)].filter((_, i) => i % 4 === 3 && game.state[AT.wounds + i] > 0);
      return { marks: marks.length, puffs: game.state[AT.puffs] };
    });
    const harm = share => phone.page.evaluate(([part, share]) => window.preview.game.bridge.Harm(part, share), [LEFT_WING, share]);
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    await phone.wait(30);
    const whole = await look();
    await harm(0.2);
    await phone.wait(60);
    const hurt = await look();
    await harm(0.4);
    await phone.wait(60);
    const burning = await look();
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    await phone.wait(30);
    const again = await look(), seen = JSON.stringify([whole, hurt, burning, again]);
    expect(`it begins with damage: ${seen}`, !whole.marks && !whole.puffs && !again.marks && !again.puffs);
    expect(`no mark or no smoke: ${seen}`, hurt.marks === 1 && hurt.puffs > 3);
    expect(`it does not burn: ${seen}`, burning.marks === 2 && burning.puffs > 2 * hurt.puffs);
  },

  async 'the first flight teaches every weapon and ends with the card of a landing'(phone) {
    const reach = async (what, how) => expect(`${what}, at step ${await phone.lesson()} of the lesson`, await phone.fly(how));
    await phone.page.evaluate(() => window.preview.menu());
    await phone.page.locator('#go-first').tap();
    await phone.until(() => window.preview.screen === 'flight', 'flight');
    await phone.down(1, 'Throttle');
    await phone.drag(1, 'Throttle', 0, 160);
    await phone.up(1);
    await reach('it does not take off', { step: STEP.raiseGear });
    await phone.tap('Gear');
    await reach('the wheels stay down', { step: STEP.steer });
    await reach('no lesson after the lighthouse', { place: LIGHTHOUSE, step: STEP.cannon });
    await reach('no fighter for the cannon', { kinds: [FIGHTER], button: CANNON });
    await phone.down(2, 'Cannon');
    await reach('the cannon does not bring it down', { kinds: [FIGHTER], step: STEP.missile });
    await phone.up(2);
    await reach('no fighter for the missile', { kinds: [FIGHTER], button: MISSILE });
    await phone.tap('Missile');
    await reach('the missile does not bring it down', { kinds: [FIGHTER], step: STEP.flares });
    expect('two fighters should be down', (await phone.fight())[DOWN] === 2);
    await reach('no missile comes', { button: FLARES });
    await phone.tap('Flares');
    await reach('the flares do not help', { step: STEP.bomb });
    const standing = (await phone.fight())[STANDING];
    await reach('no depot for the bomb', { kinds: [DEPOT], above: 400, button: BOMB });
    await phone.tap('Bomb');
    await reach('the bomb does not end the lesson', { kinds: [DEPOT], above: 400, step: STEP.home });
    expect('the depot still stands', (await phone.fight())[STANDING] === standing - 1);
    await phone.fly({ place: IN_LINE, near: 1200 });
    await reach('the runway is not found', { place: RUNWAY, step: STEP.lowerGear });
    await phone.tap('Gear');
    await reach('it does not touch down', { loose: true, step: STEP.brake });
    await reach('it does not brake', { loose: true, slow: 30 });
    await phone.until(() => window.preview.screen === 'landed', 'card of the landing', 20000);
  },

  async 'the messages of the guided flight cover no button'(phone) {
    await phone.page.evaluate(start => window.preview.fly(start, true), IN_THE_AIR);
    await phone.until(() => document.getElementById('guide').classList.contains('show'), 'message');
    const covered = await phone.page.evaluate(async () => {
      const { bridge } = window.preview.game, box = document.getElementById('guide'), stage = document.getElementById('stage'), found = new Set();
      const names = ['Stick', 'Throttle', 'Brake', 'Gear', 'Pause', 'Camera', 'Cannon', 'Missile', 'Bomb', 'Flares'];
      const { entries } = await (await fetch('data/texts.json')).json(), shown = box.textContent;
      for (const text of entries.filter(e => e.key.startsWith('guide.')).flatMap(e => [e.en, e.es])) {
        box.textContent = text;
        // The box is moved to the left by half its width.
        const middle = box.offsetLeft, up = stage.offsetHeight - box.offsetTop - box.offsetHeight / 2;
        if (middle - box.offsetWidth / 2 < 0 || middle + box.offsetWidth / 2 > stage.offsetWidth) found.add(`the edge: ${text}`);
        for (const name of names) {
          const [x, y, wide, high] = bridge.Control(name);
          if (Math.abs(x - middle) < (wide + box.offsetWidth) / 2 && Math.abs(y - up) < (high + box.offsetHeight) / 2) found.add(`${name}: ${text}`);
        }
      }
      box.textContent = shown;
      return [...found];
    });
    expect(covered.join('; '), !covered.length);
  },

  async 'the story begins in its book, and in its first flight there is a goal and somebody on the radio'(phone) {
    await phone.page.evaluate(() => window.preview.menu());
    await phone.page.locator('#go-story').tap();
    await phone.page.locator('#bookbody .lead').tap();
    // It begins with the radar recording, which is a film without people.
    await phone.until(() => window.preview.story.films.name === 'radarwhite', 'radar recording');
    await phone.turn('none');
    // First it says where one is. Then somebody speaks.
    await phone.until(() => window.preview.screen === 'flight' && document.querySelector('#radio.show b'), 'somebody on the radio', 15000);
    const there = await phone.page.evaluate(() => ['#wish b', '#radio b', '#radio p'].map(name => document.querySelector(name)?.textContent));
    expect(`goal, name and words: ${JSON.stringify(there)}`, there.every(Boolean));
    expect('nobody is to be seen', await phone.page.locator('#radio canvas').count() === 1);
  },

  async 'whoever speaks has a face, and a tap ends the line before the next one turns the page'(phone) {
    await phone.tell('soup/map');
    await phone.turn('talk');
    expect('nobody stands there', await phone.page.locator('#people canvas').count() > 0);
    const first = await phone.told();
    expect('everything was written at once', !first.written);
    await phone.page.locator('#page').tap();
    await phone.until(() => document.getElementById('page').classList.contains('written'), 'end of the line');
    expect('the tap turned the page', (await phone.told()).text === first.text);
    await phone.page.locator('#page').tap();
    await wait(200);
    expect('the second tap did not turn the page', (await phone.told()).text !== first.text);
  },

  async 'a film moves behind the people'(phone) {
    await phone.tell('lamps/recording');
    await phone.until(() => window.preview.story.films.name, 'film');
    await phone.until(() => window.preview.story.films.full, 'picture that moves', 10000);
    const at = () => phone.page.evaluate(() => Math.max(...[...document.querySelectorAll('#picture video')].map(v => v.currentTime)));
    const before = await at();
    await wait(500);
    expect('it stands still', await at() !== before);
  },

  async 'a menu interrupts a scene, and it goes on at the same word'(phone) {
    await phone.tell('lamps/hands');
    await phone.turn('talk');
    await phone.page.locator('#scenemenu').tap();
    await phone.until(() => window.preview.screen === 'pause', 'menu');
    const written = () => phone.page.evaluate(() => window.preview.game.state[window.preview.AT.story + 8]);
    const before = await phone.told(), letters = await written();
    await wait(700);
    expect('the page goes on behind the menu', await written() === letters);
    await phone.press('Continuar');
    await phone.until(() => window.preview.screen === 'scene', 'way back');
    expect('it is another page', (await phone.told()).text === before.text);
  },

  async 'every answer has room, and is answered'(phone) {
    await phone.tell('lamps/hands');
    await phone.turn('choice');
    const outside = await phone.page.evaluate(() => [...document.querySelectorAll('.answers button, .question p')].filter(e => {
      const r = e.getBoundingClientRect();
      return r.left < 0 || r.top < 0 || r.right > innerWidth || r.bottom > innerHeight;
    }).map(e => e.textContent));
    expect(`outside of the screen: ${outside.join('; ')}`, !outside.length);
    // Where one comes from: "De Halvard."
    const { answers } = await phone.told();
    await phone.page.locator('.answers button').nth(1).tap();
    await phone.until(() => document.getElementById('telling').dataset.kind === 'talk', 'reply');
    const { text } = await phone.told();
    expect(`"${answers[1].text}" was answered with "${text}"`, text.startsWith(answers[1].text.split(' ').pop()));
  },

  async 'what is said and wanted in the flights of the story covers no button'(phone) {
    await phone.tell(FULLY_ARMED);
    await phone.turn('none');
    await phone.until(() => window.preview.game.bridge.Control('Cannon').length, 'button for the cannon', 20000);
    const covered = await phone.page.evaluate(async () => {
      const { bridge } = window.preview.game, $ = id => document.getElementById(id), stage = $('stage'), found = new Set();
      const names = ['Stick', 'Throttle', 'Brake', 'Gear', 'Pause', 'Camera', 'Cannon', 'Missile', 'Bomb', 'Flares'];
      // Everything between "flight" and its "end", in both languages: the Spanish stands under the English.
      const said = [], wanted = [], { texts } = await (await fetch('data/story.json')).json();
      for (const lines of texts.map(t => t.split('\n'))) {
        let deep = 0;
        lines.forEach((line, i) => {
          if (deep || line.startsWith('flight ')) deep += /^(flight|choice|if|on)\b/.test(line) ? 1 : line === 'end' ? -1 : 0;
          const [, who, text] = /^([a-z_]+)[^:]*: (.+)$/.exec(line) ?? [];
          if (deep && text) (['goal', 'hint', 'extra'].includes(who) ? wanted : said).push(text, ...lines[i + 1].startsWith('= ') ? [lines[i + 1].slice(2)] : []);
        });
      }
      const longest = texts => texts.sort((a, b) => b.length - a.length).slice(0, 40);
      const test = (box, text) => {
        const x = box.offsetLeft, r = box.getBoundingClientRect(), turned = stage.classList.contains('turned'), s = stage.getBoundingClientRect();
        // Seen by somebody who holds the phone on its side.
        const [left, right, top, bottom] = turned ? [r.top - s.top, r.bottom - s.top, s.right - r.right, s.right - r.left] : [r.left, r.right, r.top, r.bottom];
        const high = stage.offsetHeight;
        if (left < 0 || right > stage.offsetWidth || top < 0 || bottom > high) found.add(`the edge: ${text}`);
        for (const name of names) {
          const [cx, cy, wide, tall] = bridge.Control(name);
          if (cx + wide / 2 > left && cx - wide / 2 < right && high - cy + tall / 2 > top && high - cy - tall / 2 < bottom) found.add(`${name}: ${text}`);
        }
        return x;
      };
      $('radio').classList.add('show');
      for (const text of longest(said)) {
        $('radio').innerHTML = '<div><b>Ruth</b><p></p></div>';
        $('radio').querySelector('p').textContent = text;
        test($('radio').firstChild, text);
      }
      $('wish').hidden = false;
      for (const text of longest(wanted)) {
        $('wish').innerHTML = '<b></b>';
        $('wish').firstChild.textContent = text;
        test($('wish').firstChild, text);
      }
      return [said.length > 200 && wanted.length > 40 ? '' : `only ${said.length} lines and ${wanted.length} goals`, ...found].filter(Boolean);
    });
    expect(covered.slice(0, 5).join('; '), !covered.length);
  },

  async 'after a crash the flight can be begun again'(phone) {
    await phone.tell('lamps/round');
    await phone.turn('none');
    await phone.page.evaluate(() => { for (let part = 0; part < 6; part++) window.preview.game.bridge.Harm(part, 1); });
    await phone.until(() => document.getElementById('telling').dataset.kind === 'failed', 'page after the crash', 15000);
    await phone.page.locator('#page .lead').tap();
    await phone.until(() => window.preview.screen === 'flight' && !window.preview.game.state[window.preview.AT.lost], 'new flight');
  },

  async 'a story that was left goes on from the main menu, also another day'(phone) {
    await phone.tell('soup/broom');
    await phone.turn('talk');
    await phone.page.locator('#scenemenu').tap();
    await phone.until(() => window.preview.screen === 'pause', 'menu');
    await phone.page.locator('#cardbuttons button').last().tap();
    await phone.until(() => !window.preview.story.on, 'end of the story');
    await phone.page.evaluate(() => window.preview.menu());
    expect('the main menu does not say where it stands', await phone.page.locator('#standing').textContent());
    const kept = await phone.page.evaluate(() => JSON.parse(JSON.parse(localStorage.getItem('black-horizon-preview')).story));
    expect(`kept: ${JSON.stringify(kept).slice(0, 200)}`, kept.begun && kept.chapter === 'soup');
    await phone.page.locator('#go-story').tap();
    await phone.page.locator('#bookbody .lead').tap();
    await phone.until(() => window.preview.story.on, 'way back into the story');
    await phone.page.evaluate(() => { window.preview.story.leave(); window.preview.menu(); });
  },

  async 'the display can be changed in the settings'(phone) {
    const display = () => phone.page.evaluate(() => JSON.parse(window.preview.game.bridge.SettingsJson()).display);
    await phone.page.evaluate(() => window.preview.menu());
    await phone.page.locator('#go-settings').tap();
    expect('the easy display is not the first choice', (await display()).detail === 0);
    await phone.page.locator('#details button').nth(1).tap();
    expect('the full display was not chosen', (await display()).detail === 1);
    await phone.page.locator('#details button').nth(0).tap();
    await phone.page.locator('#transparency').fill('0.5');
    const { detail, transparency } = await display();
    expect('the choice was not kept', detail === 0 && Math.abs(transparency - 0.5) < 0.01);
  },

  async 'whoever wants a turn to go on without the thumb can switch that on'(phone) {
    const goesOn = () => phone.page.evaluate(() => JSON.parse(window.preview.game.bridge.SettingsJson()).controls.keepTurning);
    await phone.page.evaluate(() => window.preview.menu());
    await phone.page.locator('#go-settings').tap();
    expect('it is on from the start', (await goesOn()) === false);
    await phone.page.locator('#turning').tap();
    expect('it was not switched on', (await goesOn()) === true);
    await phone.page.locator('#turning').tap();
    expect('it was not switched off again', (await goesOn()) === false);
  },

  async 'the level of the opponents can be chosen and is kept'(phone) {
    const level = () => phone.page.evaluate(() => JSON.parse(window.preview.game.bridge.SettingsJson()).difficulty);
    await phone.page.evaluate(() => window.preview.menu());
    await phone.page.locator('#go-settings').tap();
    expect('easy is not the first choice', (await level()) === 0);
    await phone.page.locator('#difficulties button').nth(2).tap();
    expect('hard was not chosen', (await level()) === 2);
    expect('hard was not kept', await phone.page.evaluate(() => /"difficulty": ?2/.test(JSON.parse(localStorage.getItem('black-horizon-preview')).settings)));
    await phone.page.locator('#difficulties button').nth(0).tap();
    expect('easy was not chosen again', (await level()) === 0);
  },
};

(async () => {
  const server = await serve(), browser = await chromium.launch();
  let failed = 0;
  await Promise.all(Object.entries(PHONES).map(async ([name, size]) => {
    const report = (what, problem) => {
      failed += problem ? 1 : 0;
      console.log(`${problem ? 'FAILED' : 'ok    '} ${name}: ${what}${problem ? ` (${problem})` : ''}`);
    };
    let phone;
    try {
      phone = await Phone.open(browser, `http://127.0.0.1:${server.address().port}/`, size);
    } catch (e) {
      report('the page opens', e.message);
      return;
    }
    for (const [what, check] of Object.entries(CHECKS)) await check(phone).then(() => report(what), e => report(what, e.message));
    report('nothing went wrong in the page', phone.problems.join('; '));
  }));
  await progress(browser, `http://127.0.0.1:${server.address().port}/`, (what, problem) => {
    failed += problem ? 1 : 0;
    console.log(`${problem ? 'FAILED' : 'ok    '} account: ${what}${problem ? ` (${problem})` : ''}`);
  });
  await browser.close();
  server.close();
  process.exitCode = failed ? 1 : 0;
})();
