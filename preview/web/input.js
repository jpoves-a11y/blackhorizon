// Keyboard, gamepad and tilt, turned into the few numbers the C# core reads each frame. Touches are in fingers.js.

const HELD = {
  ArrowUp: ['pitch', -1], KeyW: ['pitch', -1], ArrowDown: ['pitch', 1], KeyS: ['pitch', 1], ArrowLeft: ['roll', -1], KeyA: ['roll', -1],
  ArrowRight: ['roll', 1], KeyD: ['roll', 1], KeyQ: ['yaw', -1], KeyE: ['yaw', 1], ShiftLeft: ['throttle', 1], ShiftRight: ['throttle', 1],
  KeyZ: ['throttle', -1], Space: ['brake', 1], KeyB: ['brake', 1], KeyF: ['cannon', 1], KeyX: ['bomb', 1],
};
const PRESSED = { KeyG: 'gear', KeyC: 'camera', Escape: 'pause', KeyP: 'pause', KeyR: 'recentre', KeyV: 'missile', KeyT: 'flares' };
const PAD = { 0: 'gear', 3: 'camera', 9: 'pause', 10: 'flares', 11: 'missile' };

export class Input {
  constructor(onCommand) {
    this.onCommand = onCommand;
    this.down = new Set();
    this.smooth = { pitch: 0, roll: 0, yaw: 0 };
    this.padDown = {};
    this.gravity = [0, 0, 0];
    this.tilt = 'unknown';        // unknown, asking, on, unavailable
    addEventListener('keydown', e => {
      if (e.target instanceof HTMLInputElement || e.metaKey || e.altKey || e.ctrlKey) return;
      if (HELD[e.code]) {
        this.down.add(e.code);
        if (this.active) e.preventDefault();
      } else if (PRESSED[e.code] && !e.repeat) {
        this.onCommand(PRESSED[e.code]);
      }
    });
    addEventListener('keyup', e => this.down.delete(e.code));
    addEventListener('blur', () => this.down.clear());
  }

  /** Angle of the picture against the upright phone: 90 when the phone lies on its left side. */
  get angle() { return ((screen.orientation?.angle ?? window.orientation ?? 0) + (this.turned ? 90 : 0) + 360) % 360; }

  /** Asks for the motion sensor. Must be called from a tap; resolves to whether readings arrive. */
  async startTilt() {
    if (this.tilt === 'on') return true;
    this.tilt = 'asking';
    try {
      const permissions = await Promise.race([window.claude?.use?.('permissions') ?? null, new Promise(r => setTimeout(r, 1500, null))]);
      if (permissions) await permissions.request(['motion']);
      if (window.DeviceOrientationEvent?.requestPermission && await DeviceOrientationEvent.requestPermission() !== 'granted') throw new Error('refused');
      if (!this.listening) {
        this.listening = true;
        addEventListener('deviceorientation', e => this.read(e));
      }
      await new Promise((ok, no) => {
        const timer = setTimeout(no, 1200, new Error('silent')), wait = setInterval(() => {
          if (this.tilt !== 'on') return;
          clearTimeout(timer);
          clearInterval(wait);
          ok();
        }, 50);
        setTimeout(clearInterval, 1300, wait);
      });
      return true;
    } catch {
      if (this.tilt !== 'on') this.tilt = 'unavailable';
      return this.tilt === 'on';
    }
  }

  read({ beta, gamma }) {
    if (beta === null || gamma === null) return;
    this.tilt = 'on';
    const b = beta * Math.PI / 180, g = gamma * Math.PI / 180;
    // Direction of gravity in the phone's own axes: right, top, out of the glass. Then turned into the axes of the picture.
    const x = Math.cos(b) * Math.sin(g), y = -Math.sin(b), z = -Math.cos(b) * Math.cos(g);
    this.gravity = { 0: [x, y, z], 90: [-y, x, z], 180: [-x, -y, z], 270: [y, -x, z] }[Math.round(this.angle / 90) % 4 * 90];
  }

  /** Keys move the stick gradually, so that a tap is a small correction. */
  frame(dt) {
    const raw = { pitch: 0, roll: 0, yaw: 0, throttle: 0, brake: 0, cannon: 0, bomb: 0 };
    for (const code of this.down) raw[HELD[code][0]] += HELD[code][1];
    for (const axis of ['pitch', 'roll', 'yaw']) {
      const to = Math.max(-1, Math.min(1, raw[axis])), rate = (to ? 3.2 : 7) * dt;
      this.smooth[axis] += Math.max(-rate, Math.min(rate, to - this.smooth[axis]));
    }
    const out = { ...this.smooth, throttle: Math.max(-1, Math.min(1, raw.throttle)), brake: raw.brake > 0, cannon: raw.cannon > 0, bomb: raw.bomb > 0 };
    for (const pad of navigator.getGamepads?.() ?? []) {
      if (!pad?.connected || pad.mapping !== 'standard') continue;
      const axis = v => Math.abs(v) < 0.09 ? 0 : v, value = i => pad.buttons[i]?.value ?? 0;
      if (axis(pad.axes[0]) || axis(pad.axes[1])) [out.roll, out.pitch] = [axis(pad.axes[0]), axis(pad.axes[1])];
      out.yaw = out.yaw || value(5) - value(4);
      out.throttle = out.throttle || value(7) - value(6);
      out.brake ||= value(1) > 0.5;
      out.cannon ||= value(2) > 0.5;
      out.bomb ||= value(13) > 0.5;
      for (const [i, command] of Object.entries(PAD)) {
        const pressed = value(i) > 0.5;
        if (pressed && !this.padDown[i]) this.onCommand(command);
        this.padDown[i] = pressed;
      }
    }
    return out;
  }
}
