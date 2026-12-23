// The page of the MAUI host: it shows what the game sends (the town, the moment, the picture over it) and sends back
// the size of the page and the keys. Opened with ?replay=<file> it plays a recording of the snapshot tool instead
// (Mtf.Games.Snapshot --host scene --record <file>), without a host: &frame=<n> stops at a moment, &view=<view>
// overrides the view.
import { TownRenderer } from './town.js';
import { drawHud } from './hud.js';

const view = document.getElementById('view'), hud = document.getElementById('hud'), pad = document.getElementById('pad');
const mobile = /Android|iPhone|iPad/i.test(navigator.userAgent);
const town = new TownRenderer(view, { shadows: !mobile });
const query = new URLSearchParams(location.search);
const send = message => window.HybridWebView?.SendRawMessage(message);
let shapes = [], shown = false, frames = 0, since = performance.now(), fps = 0, sceneryReady = false, logged = 0;
const carReady = town.loadCar('models/car.glb', Number(query.get('turn') ?? 0)).catch(error => console.warn('No car model:', error));

function resize() {
  const width = window.innerWidth, height = window.innerHeight, scale = window.devicePixelRatio || 1;
  town.resize(width, height);
  hud.width = Math.round(width * scale);
  hud.height = Math.round(height * scale);
  drawHud(hud, shapes, scale);
  send(`size:${width},${height}`);
}

// A message of the game: which game it is ({"game":"rescue"}), the scenery ({"scenery":{...}}, when a town game starts), or a frame: the moment of the town
// while a town game runs, and the picture over it ({"moment":{...},"hud":[...]}). A frame without a moment (the menu,
// the end of a game) shows the picture alone, on white as the other hosts do.
function frame(data) {
  if (data.game) showButtons(data.game);
  if (data.scenery) { town.setScenery(data.scenery); sceneryReady = true; }
  if (!('hud' in data) && !('moment' in data)) return;
  if (data.moment && sceneryReady) town.setMoment(data.moment);
  shown = !!data.moment && sceneryReady;
  view.style.visibility = shown ? 'visible' : 'hidden';
  document.body.style.background = shown ? '#16202a' : '#ffffff';
  if ('hud' in data) { shapes = data.hud; drawHud(hud, shapes, window.devicePixelRatio || 1); }
}

window.addEventListener('HybridWebViewMessageReceived', event => frame(JSON.parse(event.detail.message)));
window.addEventListener('resize', resize);

// The keys by the names the host knows: the arrows, Space, Enter, Escape, letters and digits.
const NAMES = { ArrowUp: 'Up', ArrowDown: 'Down', ArrowLeft: 'Left', ArrowRight: 'Right', ' ': 'Space', Enter: 'Enter', Escape: 'Escape' };
const nameOf = key => NAMES[key] ?? (key.length === 1 && /[a-z0-9]/i.test(key) ? key.toUpperCase() : null);
const meter = document.getElementById('meter');
window.addEventListener('keydown', event => {
  // F2: the frames a second, the draws and the triangles of a frame, the triangles of the car's model.
  if (event.key === 'F2') { meter.hidden = !meter.hidden; event.preventDefault(); return; }
  const name = nameOf(event.key);
  if (!name) return;
  event.preventDefault();
  if (!event.repeat) send(`down:${name}`);
});
window.addEventListener('keyup', event => {
  const name = nameOf(event.key);
  if (name) { event.preventDefault(); send(`up:${name}`); }
});
window.addEventListener('blur', () => send('release'));

// The buttons on a touch screen: held while a finger is on them. The host is told there are buttons (it puts the small
// map at the top then), and which game runs (the buttons of the other game hide).
const touch = mobile || matchMedia('(pointer: coarse)').matches;
function showButtons(game) {
  for (const button of pad.querySelectorAll('button')) {
    button.hidden = !!button.dataset.games && !button.dataset.games.split(' ').includes(game);
  }
}
showButtons(query.get('game') ?? 'driving');
if (touch) {
  pad.hidden = false;
  send('touch');
  // A finger held on a button is a long press to the browser: its menu would take the touch and let the button go.
  window.addEventListener('contextmenu', event => event.preventDefault());
  for (const button of pad.querySelectorAll('button')) {
    const name = button.dataset.key;
    button.addEventListener('pointerdown', event => { event.preventDefault(); button.setPointerCapture(event.pointerId); send(`down:${name}`); });
    for (const end of ['pointerup', 'pointercancel']) button.addEventListener(end, () => send(`up:${name}`));
  }
}

function loop(now) {
  if (shown) town.render();
  frames++;
  if (now - since > 1000) {
    fps = Math.round(frames * 1000 / (now - since)); frames = 0; since = now; window.townStats = { fps, ...town.stats };
    // (in the console every ten seconds while the town is shown: Android's log shows it, adb logcat reads it)
    if (shown && (logged = (logged + 1) % 10) === 0) console.info('town ' + JSON.stringify(window.townStats));
    if (!meter.hidden) {
      const { calls, triangles, car } = window.townStats;
      meter.textContent = `${fps} fps   ${calls} draws   ${Math.round(triangles / 1000)}k triangles   car ${Math.round(car / 1000)}k`;
    }
  }
  requestAnimationFrame(loop);
}

resize();
requestAnimationFrame(loop);

// (the car's model comes when it is loaded: the game does not wait for it, the next moment shows it)
if (query.get('replay')) {
  // Without a host: the recording of a run, the moments at 30 a second (the game's own pace).
  const record = await (await fetch(query.get('replay'))).json();
  const forced = query.get('view'), stop = query.has('frame') ? Number(query.get('frame')) : null;
  const moments = record.moments.map(moment => (forced ? { ...moment, view: forced } : moment));
  let index = stop ?? 0;
  frame({ scenery: record.scenery, moment: moments[index] });
  // (the counts of a frame in the title: a page without a window, as the snapshot tool's tests take it, reads them there)
  const count = () => { town.render(); document.title = JSON.stringify(town.stats); };
  count();
  carReady.then(() => { frame({ moment: moments[index] }); count(); });
  if (stop === null) setInterval(() => { index = (index + 1) % moments.length; frame({ moment: moments[index] }); }, 1000 / 30);
} else {
  send('ready');
}
