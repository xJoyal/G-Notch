// Record room: a real-looking room with a turntable that plays your song. The room, its light and its shadows are pictures made with Blender
// (lively/room, one for each room, view, light and wood); room-spots.js says where in them the record, the sleeves and the arm are.
// Only what lives is drawn here: the covers on the white sleeves, the turning label, the arm, the needles of the meters, dust in the light.
(() => {
const q = (e, s) => e.querySelector(s), W = 1920, H = 1080, el = (cls, inner = '') => `<div class="${cls}">${inner}</div>`, still = matchMedia('(prefers-reduced-motion: reduce)');
// ---- a flat square seen in the picture: the 3 x 3 numbers that carry it there ----
const mul = (a, b) => { const r = []; for (let i = 0; i < 3; i++) for (let j = 0; j < 3; j++) r.push(a[i * 3] * b[j] + a[i * 3 + 1] * b[j + 3] + a[i * 3 + 2] * b[j + 6]); return r; };
const inv = m => { const [a, b, c, d, e, f, g, h, i] = m, A = e * i - f * h, B = f * g - d * i, C = d * h - e * g, t = a * A + b * B + c * C; return [A, c * h - b * i, b * f - c * e, B, a * i - c * g, c * d - a * f, C, b * g - a * h, a * e - b * d].map(v => v / t); };
// from the square 0..1 (corners in the order left top, right top, right bottom, left bottom) to four points
function onto(p) { const [[x0, y0], [x1, y1], [x2, y2], [x3, y3]] = p, a = x0 - x1 + x2 - x3, b = y0 - y1 + y2 - y3, c = x1 - x2, d = x3 - x2, e = y1 - y2, f = y3 - y2, t = c * f - d * e, g = (a * f - d * b) / t, h = (c * b - a * e) / t; return [x1 - x0 + g * x1, x3 - x0 + h * x3, x0, y1 - y0 + g * y1, y3 - y0 + h * y3, y0, g, h, 1]; }
const css = m => `matrix3d(${[m[0], m[3], 0, m[6], m[1], m[4], 0, m[7], 0, 0, 1, 0, m[2], m[5], 0, m[8]].map(v => +v.toFixed(9)).join()})`, big = p => p.map(([x, y]) => [x * W, y * H]), sized = (m, s) => mul(m, [1 / s, 0, 0, 0, 1 / s, 0, 0, 0, 1]), at = (m, x, y) => { const w = m[6] * x + m[7] * y + m[8]; return [(m[0] * x + m[1] * y + m[2]) / w, (m[3] * x + m[4] * y + m[5]) / w]; };

const html = () => el('rkroom', el('rin', '<canvas class="base"></canvas><canvas class="base"></canvas>' + el('hold hgroove', el('groove')) + el('hold hlabel', el('lab', '<canvas width="300" height="300"></canvas>')) + el('hold vu vu0', '<i></i>') + el('hold vu vu1', '<i></i>') + '<img class="armshade"><img class="armpic">' + el('glowing') + '<canvas class="rmotes" width="480" height="270"></canvas>' + el('hits')) + '<div class="pl onwall say wallsay" data-p="wall"></div>');
let host = null, kept = null, recent = [], now = { art: '', title: '', artist: '' }, shown = '', spot = null, look_ = null, turnBy = null, notes = [], pics = {}, round = 0;
let spin = 0, speed = 0, sv = 0, arm = null, av = 0, lift = 1, was = 0, last = null, armed = '', hourly = 0, half = 0, motes = null, level = 0, needles = '';

const lightNow = h => h >= 6 && h < 16 ? 'morning' : h >= 16 && h < 20 ? 'evening' : 'night';
// a cover of our own for a song without one, and for the sleeves before anything was played
const TINTS = [['#d9633b', '#f2c078', '#28314a'], ['#2f6d73', '#e9c46a', '#e76f51'], ['#343a5e', '#e08e79', '#f1d4af'], ['#7a2e3a', '#e8b04b', '#f3e9d2']];
function plain(n) { const c = document.createElement('canvas'), g = c.getContext('2d'), [a, b, d] = TINTS[n % TINTS.length]; c.width = c.height = 320; g.fillStyle = a; g.fillRect(0, 0, 320, 320); g.fillStyle = b; g.beginPath(); g.arc(160, 140, 74, 0, 7); g.fill(); g.fillStyle = d; for (let i = 0; i < 5; i++) { g.globalAlpha = .35 + i * .16; g.beginPath(); g.moveTo(0, 190 + i * 26); g.bezierCurveTo(90, 150 + i * 30, 200, 240 + i * 16, 320, 180 + i * 28); g.lineTo(320, 320); g.lineTo(0, 320); g.fill(); } return c; }
const load_ = src => pics[src] || (pics[src] = new Promise(done => { const i = new Image(); i.onload = () => done(i); i.onerror = () => { delete pics[src]; done(null); }; i.src = src; }));
// a picture laid on a sleeve: small triangles, each a little of it. What is under it, the light and the shadow, stays
function lay(to, pic, quad, blur) {
  const S = 512, c = document.createElement('canvas'), k = c.getContext('2d'); c.width = c.height = S; const w = pic.naturalWidth || pic.width, h = pic.naturalHeight || pic.height, s = Math.min(w, h); const put = () => k.drawImage(pic, (w - s) / 2, (h - s) / 2, s, s, 0, 0, S, S); put(); if (blur) { k.filter = `blur(${blur}px)`; put(); }   // the sharp one below: a blur alone fades out at the rim
  const m = onto(big(quad)), n = 16; all = document.createElement('canvas'), g = all.getContext('2d'); all.width = W; all.height = H;   // the pieces reach over each other, so no line shows between them; the edge is cut once, at the end
  for (let i = 0; i < n; i++) for (let j = 0; j < n; j++) for (const [u, v] of [[[0, 0], [1, 0], [0, 1]], [[1, 1], [0, 1], [1, 0]]].map(t => [t.map(p => [(i + p[0]) / n, (j + p[1]) / n]), 0])) {
    const [A, B, C] = u.map(p => at(m, p[0], p[1])), [a, b, d] = u.map(p => [p[0] * S, p[1] * S]), t = (b[0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (b[1] - a[1]), x1 = ((B[0] - A[0]) * (d[1] - a[1]) - (C[0] - A[0]) * (b[1] - a[1])) / t, x2 = ((C[0] - A[0]) * (b[0] - a[0]) - (B[0] - A[0]) * (d[0] - a[0])) / t, y1 = ((B[1] - A[1]) * (d[1] - a[1]) - (C[1] - A[1]) * (b[1] - a[1])) / t, y2 = ((C[1] - A[1]) * (b[0] - a[0]) - (B[1] - A[1]) * (d[0] - a[0])) / t;
    const mx = (A[0] + B[0] + C[0]) / 3, my = (A[1] + B[1] + C[1]) / 3, o = p => { const l = Math.hypot(p[0] - mx, p[1] - my) || 1; return [p[0] + (p[0] - mx) / l * 3, p[1] + (p[1] - my) / l * 3]; }; g.save(); g.beginPath(); for (const p of [A, B, C]) g.lineTo(...o(p)); g.clip(); g.setTransform(x1, y1, x2, y2, A[0] - x1 * a[0] - x2 * a[1], A[1] - y1 * a[0] - y2 * a[1]); g.drawImage(c, 0, 0); g.restore();
  }
  to.save(); to.beginPath(); for (const p of big(quad)) to.lineTo(...p); to.clip(); to.drawImage(all, 0, 0); to.restore(); all.width = 0;
}
// the still part, put together once: the room and the covers in it. A change fades in over what was there
async function paint() {
  if (!host || !look_ || !spot) return; const my = ++round, name = [look_.place, look_.view, look_.light].join('-'), at_ = spot; const olds = recent.filter(r => !(r.title === now.title && r.artist === now.artist)).slice(0, 3);
  const got = await Promise.all([load_('room/' + name + '-' + look_.wood + '.webp'), load_('room/' + name + '-arm.webp'), now.art ? load_(now.art) : null, ...[0, 1, 2].map(i => olds[i] && olds[i].art ? load_(olds[i].art) : null)]); for (const k of Object.keys(pics)) if (k.startsWith('room/') && !k.includes(name) || Object.keys(pics).length > 12) delete pics[k]; if (my !== round || !host || !got[0]) return;
  const two = [...host.querySelectorAll('.base')], old = two.find(c => c.classList.contains('on')), c = two.find(x => x !== old), g = (c.width = W, c.height = H, c.getContext('2d')); g.drawImage(got[0], 0, 0, W, H);
  const own = document.createElement('canvas'), o = own.getContext('2d'); own.width = W; own.height = H; for (let i = 0; i < 3; i++) lay(o, got[3 + i] || plain(i + 1), at_['old' + i], look_.view === 'close' ? 5 : 0); lay(o, got[2] || plain(0), at_.now, look_.view === 'close' ? 3.5 : 0);
  g.globalCompositeOperation = 'multiply'; g.drawImage(own, 0, 0); g.globalCompositeOperation = 'source-over'; own.width = 0;
  c.classList.add('on'); if (old) { old.classList.remove('on'); setTimeout(() => { if (!old.classList.contains('on')) old.width = old.height = 0; }, 1300); }
  const l = q(host, '.lab canvas').getContext('2d'), p = got[2] || plain(0), w = p.naturalWidth || p.width, h = p.naturalHeight || p.height, s = Math.min(w, h); l.drawImage(p, (w - s) / 2, (h - s) / 2, s, s, 0, 0, 300, 300);
  set(at_, name); host.classList.add('ready');
}
// the moving parts go to their places in this picture
function set(s, name) {
  const put = (c, quad, size) => { const e = q(host, c); e.style.display = quad ? '' : 'none'; if (quad) { e.style.width = e.style.height = size + 'px'; e.style.transform = css(sized(onto(big(quad)), size)); } }; put('.hlabel', s.label, 300); put('.hgroove', s.disc, 500); put('.vu0', s.vu0, 200); put('.vu1', s.vu1, 200);
  for (const c of ['.armpic', '.armshade']) { const e = q(host, c); e.src = 'room/' + name + '-arm.webp'; e.style.width = s.crop[2] + 'px'; e.style.height = s.crop[3] + 'px'; } armed = needles = ''; turnBy = {};
  for (const k of ['arm', 'armshade']) { const m = mul(onto(big(s[k])), [.5, 0, .5, 0, -.5, .5, 0, 0, 1]); turnBy[k] = [m, mul(inv(k === 'arm' ? m : mul(onto(big(s.arm)), [.5, 0, .5, 0, -.5, .5, 0, 0, 1])), [1, 0, s.crop[0], 0, 1, s.crop[1], 0, 0, 1])]; }
  const lamp = s.lamp, g = q(host, '.glowing'); g.style.display = lamp && look_.light !== 'morning' ? '' : 'none'; if (lamp) { const x = lamp.reduce((a, p) => a + p[0], 0) / 4 * W, y = Math.min(...lamp.map(p => p[1])) * H + 80; g.style.transform = `translate(${x - 500}px,${y - 500}px)`; }
  const box = (z, p) => { const x = p.map(v => v[0] * W), y = p.map(v => v[1] * H), a = Math.min(...x), b = Math.min(...y); return `<div class="touch" data-z="${z}" style="left:${a}px;top:${b}px;width:${Math.max(...x) - a}px;height:${Math.max(...y) - b}px"></div>`; };
  const skip = recent.findIndex(r => r.title === now.title && r.artist === now.artist); q(host, '.hits').innerHTML = box('germu', s.germu) + box('play', s.deck) + (lamp ? box('lamp', lamp) : '') + [0, 1, 2].filter(i => recent.length > i + (skip >= 0 ? 1 : 0)).map(i => box('song' + (skip >= 0 && i >= skip ? i + 1 : i), s['old' + i])).join(''); if (window.germuZones) germuZones();
}
function fit() { if (!host) return; const k = Math.max(innerWidth / W, innerHeight / H); q(host, '.rin').style.transform = `translate(${(innerWidth - W * k) / 2}px,${(innerHeight - H * k) / 2}px) scale(${k})`; }
function place(layout) {
  kept = layout; const L = layout && layout.looks || {}; if (!host || !window.GERMU_SPOTS) return; const pick = (v, all) => all.includes(v) ? v : all[0], light = pick(L.light, ['auto', 'morning', 'evening', 'night']);
  look_ = { place: pick(L.place, ['studio', 'hifi', 'winter']), view: pick(L.view, ['wide', 'close', 'top']), light: light === 'auto' ? lightNow(new Date().getHours()) : light, wood: pick(L.wood, ['walnut', 'black', 'cream']) }; spot = GERMU_SPOTS[look_.place + '-' + look_.view + '-' + look_.light]; host.style.setProperty('--ink', (look_.view === 'top' ? look_.wood === 'cream' && look_.light !== 'night' : look_.place === 'studio' && look_.light === 'morning') ? '#3f2c1c' : '#ffedd0'); fit();
  const key = JSON.stringify(look_); if (key !== shown) { shown = key; paint(); }
}
function start(box, layout) { host = q(box, '.rkroom'); shown = armed = needles = ''; last = null; arm = null; place(layout); }
function songs(R) { recent = R || []; if (host) paint(); }
// ---- what moves ----
function frame(t, b, p, m) {
  if (!host) return; if (t - hourly > 60000) { hourly = t; if (kept) place(kept); }   // the light goes with the hour
  if (m.title + m.art !== last) { last = m.title + m.art; now = { art: m.art || '', title: m.title || '', artist: m.artist || '' }; paint(); } const dt = Math.min(.1, (t - was) / 1000 || 0); was = t; if (!turnBy) return; const plays = !!(m.on && m.playing), T = GERMU_SPOTS.turn;
  sv += (((plays ? 1 : 0) - speed) * 9 - sv * 5) * dt; speed += sv * dt; if (Math.abs(speed) > .002) { spin = (spin + speed * 200 * dt) % 360; const r = `rotate(${spin.toFixed(2)}deg)`; q(host, '.lab').style.transform = r; q(host, '.groove').style.transform = r; }
  const down = plays || m.on && p > 0 && m.dur > 0, goal = down ? T.out + (T.in - T.out) * Math.max(0, Math.min(1, p / (m.dur || 1))) : T.rest; if (arm === null) arm = goal; av += ((goal - arm) * 30 - av * 10) * dt; arm += av * dt; lift += ((plays && Math.abs(goal - arm) < .02 ? 0 : 1) - lift) * Math.min(1, dt * 6);
  const key = arm.toFixed(4) + lift.toFixed(2); if (key !== armed) { armed = key; const a = arm - T.mid, c = Math.cos(a), s = Math.sin(a), R = [c, -s, 0, s, c, 0, 0, 0, 1]; for (const [k, e, dx, dy] of [['arm', '.armpic', 0, -7 * lift], ['armshade', '.armshade', 5 + 5 * lift, 3 + 7 * lift]]) { const [M, B] = turnBy[k]; q(host, e).style.transform = css(mul([1, 0, dx, 0, 1, dy, 0, 0, 1], mul(M, mul(R, B)))); } }
  if (spot.vu0) { level += ((plays ? Math.min(1, .25 + b) : 0) - level) * Math.min(1, dt * (b > level ? 14 : 5)); const n = level.toFixed(2); if (n !== needles) { needles = n; q(host, '.vu0 i').style.transform = `rotate(${(-46 + 84 * level).toFixed(1)}deg)`; q(host, '.vu1 i').style.transform = `rotate(${(-46 + 80 * Math.pow(level, 1.25)).toFixed(1)}deg)`; } }
  notes = notes.filter(o => { const k = Math.max(0, (t - o.t) / 2200); if (k >= 1 || !o.n.isConnected) { o.n.remove(); return false; } const y = 1 - (1 - k) * (1 - k); o.n.style.transform = `translate(${(o.d * y).toFixed(2)}vw,${(-8 * y).toFixed(2)}vw) scale(${(.4 + .6 * y).toFixed(2)})`; o.n.style.opacity = (k < .2 ? k * 4 : .8 * (1 - (k - .2) / .8)).toFixed(2); return true; });
  if (half++ % 2) return;   // what is large and slow moves every other time
  if (spot.lamp && look_.light !== 'morning') q(host, '.glowing').style.opacity = (.34 + .03 * Math.sin(t / 900) + (plays ? .3 * b : 0)).toFixed(3);
  const cv = q(host, '.rmotes'); if (still.matches || look_.light === 'night') { if (motes) { motes = null; cv.getContext('2d').clearRect(0, 0, 480, 270); } return; }
  const c = cv.getContext('2d'); if (!motes) motes = Array.from({ length: 38 }, () => [Math.random(), Math.random(), .4 + Math.random()]); c.clearRect(0, 0, 480, 270); c.fillStyle = look_.light === 'morning' ? '#fff6e2' : '#ffc489'; for (const n of motes) { const x = (n[0] + t / 190000 * n[2] + .012 * Math.sin(t / 2600 + n[1] * 9)) % 1, y = (n[1] + 1 - t / 160000 * n[2] % 1) % 1; c.globalAlpha = .26 * n[2] * (.5 + .5 * Math.sin(t / 1500 + n[0] * 30)) * Math.sin(Math.PI * x); c.beginPath(); c.arc(x * 480, y * 270, .35 + n[2] * .45, 0, 7); c.fill(); }
}
function pet() { const g = host && q(host, '[data-z=germu]'); if (!g) return; const r = g.getBoundingClientRect(); for (let i = 0; i < 5; i++) { const n = document.createElement('i'); n.className = 'heart'; n.textContent = '\u2665'; n.style.cssText = `left:${r.left + r.width * (.1 + .6 * Math.random())}px;top:${r.top}px`; host.append(n); notes.push({ n, t: was + i * 130, d: (Math.random() - .5) * 4 }); } }
addEventListener('resize', fit);
window.germuRoom = { pet, html, start, look: () => {}, place, songs, frame, lightNow, end() { host = null; turnBy = null; shown = ''; pics = {}; round++; } };
})();
