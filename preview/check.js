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

  async press(text) {
    await this.page.getByRole('button', { name: text, exact: true }).tap();
  }
}

const CHECKS = {
  async 'the pause button stops the flight, and it goes on'(phone) {
    await phone.page.evaluate(() => window.preview.fly(0, false));
    await wait(300);
    await phone.tap('Pause');
    await phone.until(() => window.preview.screen === 'pause', 'pause');
    await phone.press('Continuar');
    await phone.until(() => window.preview.screen === 'flight', 'flight after the pause');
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
