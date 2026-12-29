// Plays the built preview the way a phone does: real touches on the buttons the game draws, in a browser without a window.
//
//     node preview/check.js [folder, normally preview/dist]
//
// Needs Playwright with its Chromium. Ends with 1 when something does not work.

const { chromium } = require('playwright');
const fs = require('fs'), http = require('http'), path = require('path');

const folder = path.resolve(process.argv[2] ?? path.join(__dirname, 'dist'));
const PHONES = { 'phone on its side': [844, 390], 'phone upright': [390, 844], 'small phone': [667, 375] };
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.wasm': 'application/wasm' };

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

/** One phone with the game on it, and as many fingers as wanted. */
class Phone {
  static async open(browser, url, [width, height]) {
    const phone = new Phone(), context = await browser.newContext({ viewport: { width, height }, hasTouch: true, isMobile: true, locale: 'es-ES' });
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

  send(type) {
    return this.devtools.send('Input.dispatchTouchEvent', { type, touchPoints: [...this.fingers].map(([id, [x, y]]) => ({ id, x, y })) });
  }

  async down(finger, control) {
    const at = await this.page.evaluate(name => window.preview.find(name), control);
    if (!at) throw new Error(`${control} is not on the screen`);
    this.fingers.set(finger, at);
    await this.send('touchStart');
  }

  async up(finger) {
    this.fingers.delete(finger);
    await this.send('touchEnd');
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

  /** What is left of cannon, missiles, bombs and flares, points, targets standing, and one bit for each button that says "now". */
  fight() {
    return this.page.evaluate(() => [...window.preview.game.bridge.Fight()]);
  }

  /** Flies to the nearest target, faster than the clock and with the axes of a gamepad, until a button says "now". */
  hunt(button) {
    return this.page.evaluate(bit => {
      const { game, AT } = window.preview, s = game.state, STANDING = [2, 3, 4, 5, 6], NUMBERS = 8;
      const nearest = (east, north) => {
        let first = 0, best = null, least = Infinity;
        [...game.fightCounts].forEach((count, kind) => {
          for (let i = first; i < first + count && STANDING.includes(kind); i++) {
            const [x, y, z] = game.fightModels.subarray(i * NUMBERS, i * NUMBERS + 3), away = Math.hypot(x - east, z - north);
            if (away < least) [best, least] = [[x, y, z], away];
          }
          first += count;
        });
        return best;
      };
      for (let frame = 0; frame < 9000; frame++) {
        const [east, up, north] = [0, 1, 2].map(i => s[AT.eye + i] + s[AT.body + i] + (i === 0 ? s[AT.originEast] : i === 2 ? s[AT.originNorth] : 0));
        const [fx, fy, fz] = s.subarray(AT.bodyForward, AT.bodyForward + 3), goal = nearest(east, north);
        const turn = Math.atan2(goal[0] - east, goal[2] - north) - Math.atan2(fx, fz), slope = Math.atan2(goal[1] - up, Math.hypot(goal[0] - east, goal[2] - north));
        const limit = v => Math.max(-1, Math.min(1, v));
        game.bridge.Frame(1 / 60, 0, 0, 0, limit((Math.max(-0.3, slope) - Math.asin(fy)) * 2), limit(Math.atan2(Math.sin(turn), Math.cos(turn)) * 1.6), 0, 0, false, false);
        if (game.bridge.Fight()[6] >> bit & 1) return true;
      }
      return false;
    }, button);
  }
}

const expect = (what, holds) => { if (!holds) throw new Error(what); };
const [CANNON, MISSILE, BOMB, FLARES] = [0, 1, 2, 3], IN_THE_AIR = 2;

const CHECKS = {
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

  async 'a tap drops a bomb, another one lights the flares'(phone) {
    for (const [name, weapon] of [['Bomb', BOMB], ['Flares', FLARES]]) {
      const before = (await phone.fight())[weapon];
      await phone.tap(name);
      await wait(250);
      expect(`${name}: ${before} before, ${(await phone.fight())[weapon]} after`, (await phone.fight())[weapon] === before - 1);
    }
  },

  async 'the missile leaves once its button is green, and destroys something'(phone) {
    await phone.page.evaluate(start => window.preview.fly(start, false), IN_THE_AIR);
    const [, before, , , , standing] = await phone.fight();
    expect('no target came into the circle', await phone.hunt(MISSILE));
    await phone.tap('Missile');
    await wait(200);
    expect('the missile did not leave', (await phone.fight())[MISSILE] === before - 1);
    for (let i = 0; i < 6 && (await phone.fight())[5] === standing; i++) {
      await phone.hunt(MISSILE);
      await phone.tap('Missile');
      await phone.page.evaluate(() => { for (let k = 0; k < 420; k++) window.preview.game.bridge.Frame(1 / 60, 0, 0, 0, 0.1, 0, 0, 0, false, false); });
    }
    expect('nothing was destroyed', (await phone.fight())[5] < standing);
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
  await browser.close();
  server.close();
  process.exitCode = failed ? 1 : 0;
})();
