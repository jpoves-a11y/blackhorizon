// The page around the game: loading, menus, pause, results and the frame loop. The rules of the game live in the C# core.

import * as G from './gl.js';
import { loadLibrary, buildSources } from './shaders.js';
import { Files, loadTextures } from './assets.js';
import { startGame, AT, CAMERA } from './game.js';
import { Renderer } from './renderer.js';
import { Sound } from './sound.js';
import { Input } from './input.js';
import { Fingers } from './fingers.js';
import { Story } from './story.js';
import { Keeper } from './keeper.js';
import { Faces } from './portrait.js';
import { useTexts, speak, t, number, language } from './texts.js';

const $ = id => document.getElementById(id);
const stage = $('stage'), canvas = $('view');
const SAVE = 'black-horizon-preview';
const TILT = 0, ARCADE = 2;     // ControlScheme.Gyroscope and Arcade
const JOYSTICK = 60;            // ControlSettings.StandardStickRadius
const GUIDE_DONE = 16;          // GuideStep.Finished
const SCHEMES = ['tilt', 'stick', 'arcade', 'advanced'], EASIEST_FIRST = [2, 1, 3, 0];
const STARTS = ['runway', 'approach', 'islands', 'fjord'];
const WEATHERS = ['clear', 'breezy', 'afterRain'];
const DETAILS = ['simple', 'full'];                              // HudDetail
const LEVELS = ['easy', 'normal', 'hard'];                       // Difficulty
const QUALITIES = ['automatic', 'low', 'medium', 'high', 'ultra'];
const LEVEL = { 1: 3, 2: 2, 3: 1, 4: 0 };                       // Renderer level for each fixed quality.

let bridge, game, renderer, settings, story, files;
const keeper = new Keeper(SAVE, () => { if (bridge && story) story.told(keeper.state); });
let screenName = 'loading', back = null, plan = { start: 0, hour: 17, weather: 0, guided: false };
let turned = false, unit = 1, size = { w: 0, h: 0 }, box = { left: 0, top: 0 };
let last = 0, clock = 0, due = null, lesson = 0;
const painters = [];
const sound = new Sound();
const input = new Input(command);

// --- Screen ----------------------------------------------------------------------------------------------------------------------

const probe = document.body.appendChild(document.createElement('div'));
probe.style.cssText = 'position:fixed;visibility:hidden;pointer-events:none;padding:env(safe-area-inset-top,0px) env(safe-area-inset-right,0px) env(safe-area-inset-bottom,0px) env(safe-area-inset-left,0px)';

/** Fits the stage to the window. A phone held upright gets the picture sideways, so it also works with the rotation lock on. */
function layout() {
  const W = document.documentElement.clientWidth, H = document.documentElement.clientHeight, s = getComputedStyle(probe);
  const inset = { t: parseFloat(s.paddingTop), r: parseFloat(s.paddingRight), b: parseFloat(s.paddingBottom), l: parseFloat(s.paddingLeft) };
  turned = input.turned = H > W && matchMedia('(pointer: coarse)').matches;
  let w = turned ? H : W, h = turned ? W : H;
  if (!turned && w / h < 1.5) h = w / 1.6;
  box = { left: 0, top: turned ? 0 : (H - h) / 2, W };
  size = { w, h };
  const safe = turned ? { l: inset.t, r: inset.b, t: inset.r, b: inset.l } : h < H ? { l: 0, r: 0, t: 0, b: 0 } : inset;
  stage.classList.toggle('turned', turned);
  Object.assign(stage.style, { width: `${w}px`, height: `${h}px`, transformOrigin: '0 0', transform: turned ? `translateX(${W}px) rotate(90deg)` : `translateY(${box.top}px)` });
  for (const [k, v] of Object.entries(safe)) stage.style.setProperty(`--${k}`, `${v}px`);
  // The core lays out controls for a phone. On a larger screen one of its points covers several of ours.
  unit = Math.max(1, Math.min(w / 900, h / 420));
  if (!game) return;
  bridge.Layout(w / unit, h / unit, safe.l / unit, safe.r / unit, safe.t / unit, safe.b / unit);
  lesson = -1;
  story?.place(unit, h);
  renderer.resize(w / unit, h / unit, (devicePixelRatio || 1) * unit);
}

/** Window position to the core's points: origin bottom left. */
function toPoints(e) {
  const x = turned ? e.clientY : e.clientX - box.left, y = turned ? box.W - e.clientX : e.clientY - box.top;
  return [x / unit, (size.h - y) / unit];
}

/** The other way round: where a control of the core lies in the window, or nothing while it is hidden. */
function find(control) {
  const [x, y] = bridge.Control(control).map(v => v * unit);
  return x === undefined ? null : turned ? [box.W - size.h + y, x] : [x + box.left, size.h - y + box.top];
}

/** In flight, and while the controls are being arranged, the core gets every finger. In the menus a finger looks around. */
const steering = () => screenName === 'flight' || screenName === 'arrange';
const fingers = new Fingers(canvas, {
  place: toPoints,
  down: (n, p) => {
    if (steering()) bridge.TouchDown(n, ...p);
  },
  move: (n, p, from) => {
    if (steering()) bridge.TouchMove(n, ...p);
    else bridge?.Look(p[0] - from[0], p[1] - from[1]);
  },
  up: n => {
    if (steering()) bridge.TouchUp(n);
  },
  lost: n => bridge?.TouchLost(n),
});
for (const type of ['gesturestart', 'contextmenu', 'dblclick']) stage.addEventListener(type, e => e.preventDefault());
// A phone lets a page start its sound when a finger lifts, not when it lands. The same goes for films while it saves power.
for (const type of ['touchend', 'click', 'keydown']) addEventListener(type, () => { sound.unlock(); story?.films.free(); }, { capture: true, passive: true });

let hintTimer;
function hint(text) {
  $('hint').textContent = text;
  $('hint').classList.add('show');
  clearTimeout(hintTimer);
  hintTimer = setTimeout(() => $('hint').classList.remove('show'), 4200);
}

// --- Saving ----------------------------------------------------------------------------------------------------------------------

/** Everything that has to be there again next time. */
const all = () => ({ settings: bridge.SettingsJson(), log: bridge.LogJson(), story: story ? bridge.StorySaveJson() : '' });

function save() { keeper.save(); }

// --- Language ------------------------------------------------------------------------------------------------------------------

/** 0 follows the browser, 1 is English, 2 Spanish, as in LanguageChoice of the core. */
function setLanguage(choice) {
  settings.language = choice;
  speak(bridge.SetLanguage(choice, navigator.language ?? ''));
  repaint();
}

function repaint() {
  $('go-first').textContent = t(settings.firstFlightDone ? 'menu.again' : 'menu.first');
  $('standing').textContent = story?.standing() ?? '';
  if (screenName === 'book') story.book();
  $('full').textContent = t(document.fullscreenElement ? 'menu.leaveFullScreen' : 'menu.fullScreen');
  painters.forEach(paint => paint());
}

// --- Screens -------------------------------------------------------------------------------------------------------------------

const PANELS = ['menu', 'free', 'settings', 'record', 'about', 'card', 'arrange', 'book'];

function show(name, element = name) {
  screenName = name;
  for (const id of PANELS) $(id).hidden = id !== element;
  stage.classList.toggle('menu', ['menu', 'free', 'record', 'about', 'book'].includes(name) || (name === 'settings' && back === 'menu'));
  // A page of the story stays where it is behind the card with the menu.
  $('telling').hidden = !story?.on || !['scene', 'flight', 'pause'].includes(name);
  $('telling').inert = name === 'pause';
  stage.classList.toggle('scene', !$('telling').hidden && !story.flying);
  sound.setMenu(stage.classList.contains('menu'));
  if (stage.classList.contains('menu')) frameAircraft();
  ($(element)?.querySelector('.lead') ?? $(element)?.querySelector('button'))?.focus({ preventScroll: true });
}

/** The standing aircraft, or the place in the air where a flight starts, circled by the camera. */
function backdrop(start) {
  bridge.Begin(start, plan.hour, plan.weather, false);
  bridge.SetCamera(CAMERA.orbit);
  bridge.Pause(true);
  frameAircraft();
}

/** Keeps the aircraft in the part of the picture that no menu covers. */
function frameAircraft() {
  const panel = screenName !== 'menu' && stage.classList.contains('menu'), low = plan.start === 0 || !panel;
  bridge.Orbit(panel ? 25 : 17, low ? 0.13 : 0.22, panel ? 0.42 : 0.2);
}

function menu() {
  back = null;
  if (story?.on) return story.leave();                    // It says when it has ended.
  plan.start = 0;
  backdrop(0);
  repaint();
  show('menu');
  keeper.settle();
}

// --- The story -----------------------------------------------------------------------------------------------------------------------

/** What the story wants to be on the screen: a page, a flight, the menu of a scene, or nothing more because it has ended. */
function tell(screen) {
  due = null;
  if (screen === 'menu') pause();
  else if (screen === 'ended') library();
  else {
    if (screen === 'flight') navigator.wakeLock?.request('screen').catch(() => {});
    show(screen, null);
  }
}

/** The book of the story, over the aircraft of the main menu. */
function library() {
  plan.start = 0;
  backdrop(0);
  repaint();
  back = 'menu';
  story.open();
  show('book');
  keeper.settle();
}

function fly(start, guided) {
  navigator.wakeLock?.request('screen').catch(() => {});
  if (settings.controls.scheme === TILT) {
    input.startTilt().then(ok => { if (!ok) { chooseScheme(1); hint(t('hint.noTilt')); } bridge.Command(2); });
  }
  plan = { ...plan, start, guided };
  due = null;
  bridge.Begin(start, plan.hour, plan.weather, guided);
  bridge.SetCamera(CAMERA.chase);
  bridge.ShowDisplay(true);
  show('flight', null);
}

function resume() {
  if (story.on) return story.resume();
  bridge.Pause(false);
  show('flight', null);
}

function card({ name, title, text = '', figures = [], buttons }) {
  $('cardtitle').textContent = title;
  $('cardtext').textContent = text;
  rows($('cardfigures'), figures);
  $('card').classList.toggle('wide', figures.length > 0);
  $('cardbuttons').replaceChildren(...buttons.map(([key, action], i) => {
    const b = document.createElement('button');
    b.textContent = t(key);
    b.className = i ? '' : 'lead';
    b.onclick = action;
    return b;
  }));
  show(name, 'card');
}

function rows(list, figures) {
  list.replaceChildren(...figures.flatMap(([key, value]) => {
    const dt = document.createElement('dt'), dd = document.createElement('dd');
    dt.textContent = t(key);
    dd.textContent = value;
    return [dt, dd];
  }));
}

function pause() {
  bridge.Pause(true);
  save();
  if (story.on) story.hold(true);
  const told = story.on, flying = !told || story.flying, buttons = [['pause.resume', resume]];
  if (flying) buttons.push([told ? 'story.lastPlace' : 'pause.again', again]);
  else if (story.skippable) buttons.push(['story.skip', () => { story.resume(); story.tell('hurry'); }]);
  buttons.push(['menu.settings', () => openSettings('pause')]);
  if (flying) buttons.push(['settings.arrange', arrange]);
  buttons.push([told ? 'story.leave' : 'pause.leave', menu]);
  card({ name: 'pause', title: t('pause.title'), buttons });
}

function arrange() {
  bridge.Arrange(true, false);
  show('arrange');
}

function again() {
  bridge.Restart();
  story.hold(false);
  due = null;
  show('flight', null);
}

function landed() {
  const r = JSON.parse(bridge.LandingReport());
  const flaws = [
    [r.off, 'Off'], [r.sink > 480, 'Sink'], [r.centre > 6, 'Centre'], [Math.abs(r.aim) > 260, r.aim > 0 ? 'Long' : 'Short'], [r.bounces > 0, 'Bounce'], [true, 'None'],
  ];
  bridge.Pause(true);
  save();
  card({
    name: 'landed', title: t(`landing.${r.grade.toLowerCase()}`), text: t(`landing.advice${flaws.find(f => f[0])[1]}`),
    figures: [
      ['landing.score', t('landing.points', r.score)], ['landing.touchdown', t('landing.touchdownValue', bridge.Figure('sinking', r.sink), bridge.Figure('speed', r.knots))],
      ['landing.centre', t('landing.metres', number(r.centre, 1))], [r.aim >= 0 ? 'landing.beyond' : 'landing.before', t('landing.metres', Math.abs(r.aim))],
      ['landing.rollout', t('landing.metres', number(r.rollout))],
    ],
    buttons: [['landing.again', again], ['landing.stay', resume], ['pause.leave', menu]],
  });
}

function lost() {
  const [title, text] = bridge.LossReport().split('\n');
  save();
  card({ name: 'lost', title, text, buttons: [['lost.again', again], ['pause.leave', menu]] });
}

function record() {
  const log = JSON.parse(bridge.LogJson()), minutes = Math.floor(log.flightSeconds / 60), none = t('record.none');
  rows($('figures'), [
    ['record.time', minutes < 60 ? t('record.minutes', minutes) : t('record.hours', Math.floor(minutes / 60), minutes % 60)],
    ['record.takeoffs', log.takeoffs], ['record.landings', log.landings], ['record.superb', log.superbLandings],
    ['record.best', log.landings ? t('landing.points', log.bestScore) : none],
    ['record.softest', log.softestSinkFpm > 0 ? bridge.Figure('sinking', log.softestSinkFpm) : none],
    ['record.speed', `Mach ${number(log.topMach, 2)}`], ['record.altitude', bridge.Figure('height', log.topAltitudeFt)],
    ['record.load', `${number(log.topLoadFactor, 1)} g`], ['record.fighters', log.fightersDowned], ['record.targets', log.targetsDestroyed],
    ['record.beaten', log.missilesBeaten], ['record.lost', log.aircraftLost],
  ]);
  back = 'menu';
  show('record');
}

function command(name) {
  if (!game) return;
  if (name === 'pause') {
    if (screenName === 'flight' || screenName === 'scene') pause();
    else if (screenName === 'pause') resume();
    else if (screenName === 'arrange') doneArranging();
    else if (!['menu', 'lost', 'landed'].includes(screenName)) goBack();
  } else if (screenName === 'scene') {
    if (name === 'gear') story.tap();                       // The button that says yes on a gamepad.
  } else if (screenName === 'flight') {
    bridge.Command({ gear: 0, camera: 1, recentre: 2, missile: 3, flares: 5 }[name]);
  }
}

function doneArranging() {
  bridge.Arrange(false, false);
  pause();
}

function goBack() {
  save();
  if (back === 'pause') pause();
  else menu();
}

// --- Choices -------------------------------------------------------------------------------------------------------------------

/** A row of buttons of which one is chosen. Options are { value, label, note }; the texts are looked up again when the language changes. */
function choices(id, options, get, set) {
  const paint = () => $(id).replaceChildren(...options().map(o => {
    const b = document.createElement('button');
    b.type = 'button';
    b.append(o.label);
    if (o.note) b.append(Object.assign(document.createElement('small'), { textContent: o.note }));
    b.setAttribute('aria-pressed', o.value === get());
    b.onclick = () => { set(o.value); paint(); };
    return b;
  }));
  painters.push(paint);
  return paint;
}

const listed = (prefix, names, note) => () => names.map((name, value) => ({ value, label: t(`${prefix}.${name}`), note: note && t(`${prefix}.${name}.note`) }));
const hourText = h => `${String(Math.floor(h)).padStart(2, '0')}:${String(Math.round(h % 1 * 60)).padStart(2, '0')}`;

function chooseScheme(scheme) {
  settings.controls.scheme = scheme;
  apply();
  repaint();
}

function apply() {
  const c = settings.controls;
  bridge.ApplyControls(c.scheme, c.invertPitch, c.leftHanded, c.stickRadius, c.stickSensitivity, c.keepTurning, c.landingHelp, c.groundGuard, c.haptics);
  bridge.ApplyDisplay(settings.display.detail, settings.display.transparency);
  bridge.ApplyDifficulty(settings.difficulty);
  bridge.ApplyOptions(settings.quality, settings.frameRate, settings.masterVolume, settings.engineVolume, settings.effectsVolume, settings.musicVolume, settings.autoPages,
    settings.firstFlightDone);
  sound.setVolumes({ master: settings.masterVolume, engine: settings.engineVolume, effects: settings.effectsVolume, music: settings.musicVolume });
  save();
}

/** Fixed qualities still let the resolution breathe a little; Automatic may also switch effects off. */
function applyPicture() {
  const small = matchMedia('(pointer: coarse)').matches, automatic = settings.quality === 0;
  renderer.base = automatic ? (small ? 1 : 0) : LEVEL[settings.quality];
  bridge.TuneQuality(settings.frameRate || 60, automatic ? 0.5 : 0.7, 1);
}

function openSettings(from) {
  back = from;
  show('settings');
}

function wire() {
  $('go-story').onclick = () => { back = 'menu'; story.open(); show('book'); };
  $('go-first').onclick = () => { plan = { ...plan, hour: 17, weather: 0 }; $('hour').value = 17; fly(0, true); };
  $('go-free').onclick = () => { back = 'menu'; show('free'); repaint(); };
  $('go-record').onclick = record;
  $('go-settings').onclick = () => openSettings('menu');
  $('go-about').onclick = () => { back = 'menu'; show('about'); };
  $('takeoff').onclick = () => fly(plan.start, false);
  for (const b of document.querySelectorAll('[data-back]')) b.onclick = goBack;
  $('arrange-reset').onclick = () => bridge.Arrange(true, true);
  $('arrange-done').onclick = doneArranging;

  const switches = [...document.querySelectorAll('[data-language]')];
  for (const b of switches) b.onclick = () => { setLanguage(+b.dataset.language); save(); };
  painters.push(() => switches.forEach(b => b.setAttribute('aria-pressed', b.lang === language)));
  choices('language', () => [{ value: 0, label: t('settings.automatic') }, { value: 1, label: 'English' }, { value: 2, label: 'Español' }],
    () => settings.language, choice => { setLanguage(choice); save(); });

  const conditions = () => { $('hourtext').textContent = hourText(plan.hour); bridge.SetConditions(plan.hour, plan.weather); };
  choices('starts', listed('start', STARTS), () => plan.start, start => { plan.start = start; backdrop(start); });
  choices('weathers', listed('weather', WEATHERS), () => plan.weather, weather => { plan.weather = weather; conditions(); });
  $('hour').value = plan.hour;
  $('hourtext').textContent = hourText(plan.hour);
  $('hour').oninput = e => { plan.hour = +e.target.value; conditions(); };

  choices('difficulties', listed('difficulty', LEVELS, true), () => settings.difficulty, level => { settings.difficulty = level; apply(); });
  const schemes = listed('scheme', SCHEMES, true);
  choices('schemes', () => EASIEST_FIRST.map(i => schemes()[i]), () => settings.controls.scheme, async scheme => {
    $('tiltnote').hidden = true;
    const before = settings.controls.scheme;
    chooseScheme(scheme);
    if (scheme === TILT && !await input.startTilt()) {
      $('tiltnote').hidden = false;
      chooseScheme(before === TILT ? ARCADE : before);
    }
  });
  const slider = (id, owner, key, whole = 1) => {
    const e = $(id), paint = () => { e.value = owner[key] / whole; $(`${id}text`).textContent = `${Math.round(owner[key] / whole * 100)} %`; };
    e.oninput = () => { owner[key] = +e.value * whole; paint(); apply(); };
    painters.push(paint);
  };
  slider('sticksize', settings.controls, 'stickRadius', JOYSTICK);
  slider('sensitivity', settings.controls, 'stickSensitivity');
  choices('details', listed('display', DETAILS, true), () => settings.display.detail, detail => { settings.display.detail = detail; apply(); });
  slider('transparency', settings.display, 'transparency');
  slider('master', settings, 'masterVolume');
  slider('engine', settings, 'engineVolume');
  slider('effects', settings, 'effectsVolume');
  slider('music', settings, 'musicVolume');
  for (const [id, key] of [['invert', 'invertPitch'], ['left', 'leftHanded'], ['turning', 'keepTurning'], ['landing', 'landingHelp'], ['guard', 'groundGuard']]) {
    $(id).checked = settings.controls[key];
    $(id).onchange = e => { settings.controls[key] = e.target.checked; apply(); };
  }
  choices('qualities', listed('settings', QUALITIES), () => settings.quality, v => { settings.quality = v; apply(); applyPicture(); });
  choices('rates', () => [{ value: 0, label: t('settings.automatic') }, { value: 30, label: '30' }, { value: 60, label: '60' }],
    () => settings.frameRate, v => { settings.frameRate = v; apply(); applyPicture(); });

  if (document.fullscreenEnabled) {
    $('full').hidden = false;
    $('full').onclick = async () => {
      try {
        if (document.fullscreenElement) await document.exitFullscreen();
        else {
          await document.documentElement.requestFullscreen();
          await screen.orientation?.lock?.('landscape');
        }
      } catch { /* not every browser turns the screen */ }
    };
    document.addEventListener('fullscreenchange', repaint);
  }
  document.addEventListener('visibilitychange', () => {
    sound.suspend(document.hidden);
    if (document.hidden) save();
    if (document.hidden && (screenName === 'flight' || screenName === 'scene')) pause();
    last = 0;
  });
  // Whoever goes to another window lets go of every key, and that must not drop a bomb that was only aimed.
  addEventListener('blur', () => bridge.Release());
  canvas.addEventListener('webglcontextlost', e => { e.preventDefault(); failed(new Error(t('loading.contextLost'))); });
}

// --- Frames ----------------------------------------------------------------------------------------------------------------------

const BUZZ = { click: 8, throttleGate: 12, throttleGateThrough: 22, gearLocked: 14, touchdown: 30, scrape: 40, crash: 180, partLost: 90, repaired: 14,
  cannonShot: 6, missileAway: 24, bombAway: 18, flaresAway: 10, lockedOn: 10, targetDestroyed: 35, aircraftHit: 80, rearmed: 14, fightersComing: 30, flyBy: 12,
  photo: 10, vanished: 20, parcelLanded: 24 };

function react(e) {
  sound.play(e);
  if (settings.controls.haptics && BUZZ[e.cue]) navigator.vibrate?.(BUZZ[e.cue]);
  if (e.cue === 'pauseRequested' && screenName === 'flight') pause();
  else if (e.cue === 'landed' && !story.on) due = { at: clock + 1.1, run: landed };
  else if (e.cue === 'guideStep' && e.value === GUIDE_DONE) {
    settings.firstFlightDone = true;
    apply();
  }
}

/** The message of the guided flight stands between the controls for the two thumbs. */
function teach(text) {
  const [left, right, bottom] = bridge.MessagePlace().map(v => v * unit), box = $('guide');
  Object.assign(box.style, { left: `${(left + right) / 2}px`, bottom: `${bottom}px`, maxWidth: `min(44cqw, ${right - left - 16}px)` });
  if (text) box.textContent = text;
  box.classList.toggle('show', !!text);
}

function tick(now) {
  requestAnimationFrame(tick);
  if (document.hidden || screenName === 'failed') return;
  const flying = screenName === 'flight', wanted = flying ? settings.frameRate || 60 : 30;
  if (last && now - last < 1000 / wanted - 5) return;
  const dt = last ? Math.min(0.1, (now - last) / 1000) : 1 / 60;
  if (last && flying) {
    const quality = bridge.Quality(now - last), reduction = Math.floor(quality / 10 + 1e-6);
    renderer.scale = quality - 10 * reduction;
    renderer.level = Math.min(3, renderer.base + reduction);
  } else {
    renderer.level = renderer.base;
  }
  last = now;
  clock += dt;

  const keys = input.frame(dt), tilting = settings.controls.scheme === TILT, flip = settings.controls.invertPitch ? -1 : 1;
  input.active = flying;
  if (stage.classList.contains('menu') && !fingers.count) bridge.Look(-dt * 7, 0);
  const events = bridge.Frame(dt, ...(tilting ? input.gravity : [0, 0, 0]), flying ? keys.pitch * flip : 0, flying ? keys.roll : 0, flying ? keys.yaw : 0,
    flying ? keys.throttle : 0, flying && keys.brake, flying && keys.cannon, flying && keys.bomb);
  if (events) game.events(events).forEach(react);
  story.update(dt);
  if (game.state[AT.lost] && !story.on) {
    due = null;
    // The core decides when there was time enough to see what happened.
    if (game.state[AT.over] && screenName === 'flight') lost();
  }
  if (due && clock >= due.at) {
    const { run } = due;
    due = null;
    run();
  }
  renderer.stream(flying ? 3 : 8);
  if (!story.covered) renderer.draw(clock);

  const state = game.state;
  const message = screenName === 'flight' && state[AT.step] ? state[AT.message] : 0;
  if (message !== lesson) {
    lesson = message;
    teach(message ? bridge.GuideMessage() : '');
  }
  sound.update(state.subarray(AT.sound, AT.sound + 18), state[AT.paused] > 0 || screenName === 'scene', flying ? state[AT.warnings] : 0);
}

// --- Start -------------------------------------------------------------------------------------------------------------------------

function failed(error) {
  console.error(error);
  screenName = 'failed';
  for (const id of PANELS) $(id).hidden = true;
  stage.classList.remove('live', 'menu');
  $('loading').hidden = false;
  $('loadnote').textContent = error.message;
  if (!$('loading').querySelector('.retry')) {
    $('loading').append(Object.assign(document.createElement('button'), { className: 'lead retry', textContent: t('loading.retry'), onclick: () => location.reload() }));
  }
}

const frame = () => new Promise(requestAnimationFrame);

async function boot(kept = {}) {
  try {
    layout();
    const found = keeper.open(kept), saved = keeper.record();
    files = await Files.open(share => { $('progress').style.width = `${share * 100}%`; });
    const texts = await files.text('data/texts.json');
    useTexts(texts);
    let choice = 0;
    try { choice = JSON.parse(saved.settings).language ?? 0; } catch { /* first visit */ }
    speak(choice === 2 || (choice === 0 && /^(es|ca|gl|eu)\b/i.test(navigator.language ?? '')) ? 'es' : 'en');
    $('loadnote').textContent = t('loading.what');

    renderer = new Renderer(canvas);
    const started = loadLibrary('shaders/').then(library => G.startPrograms(buildSources(library)));
    const screenplay = files.json('data/story.json'), faces = files.json('data/Faces.json'), films = files.json('data/Films.json');
    const [aircraft, rig, weapons] = await Promise.all(['kestrel', 'kestrel_rig', 'weapons'].map(name => files.text(`data/${name}.json`)));
    const [textures, models, blob, core] = await Promise.all([
      loadTextures(renderer.gl, files), files.json('art/models.json'), files.raw('art/models.txt'),
      startGame({ aircraft, rig, texts, weapons, kept: found, onProgress: files.group('runtime/') }),
      sound.load(files),
      ...['400 1em Barlow', '500 1em Barlow', '600 1em "Barlow Condensed"'].map(face => document.fonts.load(face).catch(() => {})),
    ]);
    $('loadnote').textContent = t('loading.prepare');
    const programs = await started;
    while (!G.programsReady(programs)) await frame();
    game = core;
    bridge = game.bridge;
    settings = JSON.parse(bridge.SettingsJson());
    renderer.setup(G.finishPrograms(programs), textures, models, blob, game, JSON.parse(rig));
    applyPicture();
    renderer.level = renderer.base;
    layout();
    if (kept.plan) plan = kept.plan;
    setLanguage(settings.language);
    const { names, texts: lines } = await screenplay, wrong = bridge.LoadStory(names, lines, (await found).story ?? '');
    if (wrong) console.error(wrong);
    story = new Story({
      game, sound, faces: new Faces(await faces), films: await films, show: tell, keep: save,
      goesOn: () => settings.autoPages, setGoesOn: on => { settings.autoPages = on; apply(); },
    });
    story.told(keeper.state);
    keeper.begin(all, other => {
      if (story.on || !['loading', 'menu', 'book'].includes(screenName)) return false;
      bridge.LoadStory(names, lines, other);
      repaint();
      if (screenName === 'book') story.book();
      return true;
    });
    story.place(unit, size.h);
    wire();
    repaint();
    backdrop(0);
    bridge.Frame(0, 0, 0, 0, 0, 0, 0, 0, false, false, false);
    for (let i = 0; i < 240 && renderer.stream(24); i++) await frame();
    window.claude?.hot?.snapshot?.(() => ({ ...keeper.record(), plan, flying: !story.on && (screenName === 'flight' || screenName === 'pause') }));
    window.preview = { game, renderer, sound, story, keeper, AT, fly, menu, pause, setLanguage, find, get screen() { return screenName; } };   // For check.js and the console.
    requestAnimationFrame(tick);
    await frame();
    await frame();
    $('loading').hidden = true;
    stage.classList.add('live');
    if (kept.flying) {
      fly(plan.start, plan.guided);
      pause();
    } else {
      menu();
    }
    sound.loadStory(files).catch(error => console.warn('The story has no sound:', error.message));
  } catch (error) {
    failed(error);
  }
}

addEventListener('resize', layout);
if (window.claude?.hot?.ready) window.claude.hot.ready(boot);
else boot(window.claude?.hot?.data ?? {});
