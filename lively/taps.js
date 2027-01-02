// A theme's wallpaper that answers clicks. The page knows the theme's world block by block and where its camera is at every moment, so a click finds the block
// it really hit: leaves fall out of a tree and lie on the ground, something grows out of the grass, a lamp sends up a rocket, the animals jump.
// The animals are pictures rendered with the film's own light: the film's animal is covered with the ground behind it while its jump plays.
'use strict';
const taps = { dir: '', land: null, on: 0, bits: [], props: [], acts: [], glows: [], rings: [], birds: [], fish: [], dark: [], at: 0, last: 0, asked: 0 };
{
  const cv = document.createElement('canvas'), c = cv.getContext('2d'); cv.id = 'taps'; cv.style.cssText = 'position:absolute;inset:0;width:100%;height:100%;display:none;pointer-events:none'; document.getElementById('season').before(cv);
  const SUN = [-.735, .403, .545], { floor, abs, min, max, sin, cos, sqrt, PI, hypot } = Math, rnd = (a = 1, b = 0) => b + Math.random() * (a - b), pick = a => a[floor(Math.random() * a.length)], ease = x => { x = min(1, max(0, x)); return x * x * (3 - 2 * x); };
  let L = null, cam = null, W = 0, H = 0, S = 1, hand = null, lastProp = '';
  const pics = {}, pic = n => { if (!pics[n]) { pics[n] = new Image(); pics[n].src = taps.dir + n + '.png'; } return pics[n]; }, ready = i => i.complete && i.naturalWidth > 0;
  const stop = () => { taps.on++; for (const k of ['bits', 'props', 'acts', 'glows', 'rings', 'birds', 'fish', 'dark']) taps[k] = []; cv.style.display = 'none'; cv.width = cv.height = 0; for (const k in pics) delete pics[k]; };   // the pictures too: they are quick to read again
  // another wallpaper: everything goes. The world itself is asked for with the first touch
  window.germuTaps = dir => { if (dir === taps.dir) return; stop(); taps.dir = dir || ''; taps.land = L = null; taps.asked = 0; };
  const ask = () => { if (!taps.dir || L || performance.now() - taps.asked < 4000 && taps.asked) return !!L; taps.asked = performance.now(); if (window.chrome && chrome.webview) chrome.webview.postMessage('land?'); return false; };
  window.germuLand = async (dir, j) => {
    if (dir !== taps.dir || L) return; const raw = Uint8Array.from(atob(j.vox), ch => ch.charCodeAt(0)), v = new Uint8Array(await new Response(new Blob([raw]).stream().pipeThrough(new DecompressionStream('deflate'))).arrayBuffer());
    if (dir !== taps.dir || v.length !== j.dim[2] * j.dim[3] * j.dim[4]) return; j.v = v; j.kind = []; for (const k in j.names) j.kind[j.names[k]] = k; taps.land = L = j; if (taps.wait) { const w = taps.wait; taps.wait = null; if (performance.now() - w[2] < 2500) window.germuTap(w[0], w[1]); }
  };
  // ---- where things are ----
  const block = (x, y, z) => { const [x0, y0, w, l, h] = L.dim, i = floor(x) - x0, j = floor(y) - y0, k = floor(z); return i < 0 || j < 0 || k < 0 || i >= w || j >= l || k >= h ? 0 : L.v[(i * l + j) * h + k]; };
  const solid = (x, y, z) => { const b = block(x, y, z); return b && b !== L.names.WATER; };
  const look = () => {
    const n = L.cam.length, f = (taps.at * 15) % n, a = L.cam[floor(f) % n], b = L.cam[(floor(f) + 1) % n], k = f % 1, q = a.map((v, i) => v + (b[i] - v) * k), p = q.slice(0, 3); let d = q.slice(3); const m = hypot(...d); d = d.map(v => v / m);
    const rl = hypot(d[0], d[1]), r = [d[1] / rl, -d[0] / rl, 0], u = [r[1] * d[2] - r[2] * d[1], r[2] * d[0] - r[0] * d[2], r[0] * d[1] - r[1] * d[0]]; cam = { p, d, r, u, f: 22 / 36 * 1920 * S };
  };
  const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
  const see = p => { const v = [p[0] - cam.p[0], p[1] - cam.p[1], p[2] - cam.p[2]], z = dot(v, cam.d), k = cam.f / max(.1, z); return [W / 2 + dot(v, cam.r) * k, H / 2 - dot(v, cam.u) * k, z, k]; };
  // along a straight line from block to block, until one is hit
  const shoot = (o, d, far) => {
    const at = o.map(floor), st = d.map(Math.sign), dt = d.map(v => v ? abs(1 / v) : 1e9), nx = d.map((v, i) => v > 0 ? (at[i] + 1 - o[i]) * dt[i] : v < 0 ? (o[i] - at[i]) * dt[i] : 1e9); let side = 2, t = 0;
    for (let n = 0; n < 400 && t < far; n++) { const b = block(...at); if (b) return { b, at, side, t, p: o.map((v, i) => v + d[i] * t), from: -st[side] }; side = nx[0] < nx[1] ? (nx[0] < nx[2] ? 0 : 2) : nx[1] < nx[2] ? 1 : 2; t = nx[side]; nx[side] += dt[side]; at[side] += st[side]; }
    return null;
  };
  const ray = (x, y) => { const a = (x * W - W / 2) / cam.f, b = (H / 2 - y * H) / cam.f, d = [0, 1, 2].map(i => cam.d[i] + cam.r[i] * a + cam.u[i] * b), m = hypot(...d); return d.map(v => v / m); };
  const hidden = p => { const v = p.map((q, i) => q - cam.p[i]), m = hypot(...v), h = shoot(cam.p, v.map(q => q / m), m - .6); return !!h && h.b !== L.names.WATER; };
  // ---- what flies: little blocks, lit like the film ----
  const PAL = { GRASS: ['6fae3a', '4f8a2c', '7a5636', '5c3f28'], DIRT: ['7a5636', '5c3f28', '936a45'], STONE: ['8d8f96', '6d7078', 'a5a7ad'], COB: ['7d8290', '5b606e', '9a9eab'], PATH: ['c79b63', 'a87c4b', 'dbb27c'], SAND: ['d9c48b', 'c4ab70'], OAK: ['b98a4c', '97693a', 'd0a262'], DARK: ['4a3120', '35220f', '5d402b'], LOG: ['5a4029', '433020', '8d6a42'], LOGH: ['5a4029', '433020'], LEAF: ['4f8a2c', '3a6d22', '6fae3a'], CHL: ['3c2a33', '553b45'], CHER: ['f3a6c8', 'e27fae', 'fbd0e2', 'd76a9c'], SPR: ['2f5a3c', '244a33', '3e6f4a'], SNOW: ['ffffff', 'dfe8f5'], WHITE: ['ffffff', 'dfe8f5'], HAY: ['e0b52c', 'c4931f', 'f2d05a'], FARM: ['d9b04a', 'b98a2c', '6b4a2e'], WATER: ['6fa8ff', 'a8ccff', 'e8f3ff', '3d7be0'], WIN: ['ffd98a', '8a6238'], LAMP: ['ffd98a', 'ffb347'], DLO: ['97693a', '5d402b'], DUP: ['97693a', '5d402b'] };
  for (const k in PAL) PAL[k] = PAL[k].map(h => [0, 2, 4].map(i => parseInt(h.slice(i, i + 2), 16)));
  const many = n => Math.round(n * (window.GERMU_LOW || window.GERMU_CALM ? .5 : 1));
  const bit = (p, v, s, col, o) => { if (taps.bits.length < 420) taps.bits.push({ p, v, s, col, r: [rnd(6), rnd(6)], w: [rnd(9, -9), rnd(9, -9)], t: 0, life: rnd(2.6, 1.6), g: 19, drag: .4, seed: rnd(9), ...o }); };
  const burst = (p, n, cols, big, o = {}) => { const f = o.f || 1; for (let i = 0; i < many(n); i++) { const a = rnd(2 * PI), q = rnd(3.2, .8) * f; bit([p[0] + rnd(.35, -.35) * f, p[1] + rnd(.35, -.35) * f, p[2] + rnd(.3) * f], [cos(a) * q, sin(a) * q, rnd(7.5, 3) * sqrt(f)], rnd(.19, .08) * big, pick(cols), o); } };
  const FACES = [[0, 0, 1], [0, 0, -1], [0, 1, 0], [0, -1, 0], [1, 0, 0], [-1, 0, 0]], EDGE = [[[1, 0, 0], [0, 1, 0]], [[1, 0, 0], [0, -1, 0]], [[1, 0, 0], [0, 0, 1]], [[1, 0, 0], [0, 0, -1]], [[0, 1, 0], [0, 0, 1]], [[0, 1, 0], [0, 0, -1]]];
  const cube = (b, al) => {
    const q = see(b.p); if (q[2] < 2) return; const s = b.s * q[3] * b.k / 2; if (s < .4 || q[0] < -50 || q[0] > W + 50 || q[1] > H + 50) return; const [ca, sa, cb, sb] = [cos(b.r[0]), sin(b.r[0]), cos(b.r[1]), sin(b.r[1])], hz = min(.5, max(0, (q[2] - 45) / 110)), flat = b.flat || 1;
    const turn = v => { const x = v[0] * ca - v[1] * sa, y = v[0] * sa + v[1] * ca; return [x, y * cb - v[2] * flat * sb, y * sb + v[2] * flat * cb]; }; c.globalAlpha = al;
    FACES.forEach((f, i) => {
      const n = turn(f); if (flat < 1) { const m = hypot(...n); n[0] /= m; n[1] /= m; n[2] /= m; } if (dot(n, cam.d) >= -.02) return; const l = b.lit ? 1.1 : .5 + .78 * max(0, dot(n, SUN)) + .12 * max(0, n[2]); const o = turn(f), e = turn(EDGE[i][0]), g = turn(EDGE[i][1]);
      c.fillStyle = `rgb(${b.col.map((v, j) => min(255, (v * l * (b.lit ? 1 : [1.04, .98, .9][j])) * (1 - hz) + [205, 190, 186][j] * hz) | 0)})`; c.beginPath();
      for (const [m, k] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) { const v = [0, 1, 2].map(j => o[j] + e[j] * m + g[j] * k); c.lineTo(q[0] + dot(v, cam.r) * s, q[1] - dot(v, cam.u) * s); } c.fill();
    });
    if (b.lit) { c.globalCompositeOperation = 'lighter'; c.globalAlpha = al * .5; const r = s * 7; c.drawImage(soft(b.col), q[0] - r, q[1] - r, r * 2, r * 2); c.globalCompositeOperation = 'source-over'; }
  };
  const softs = {}, soft = col => { const k = col.join(); if (!softs[k]) { const x = softs[k] = document.createElement('canvas'), g = x.getContext('2d'); x.width = x.height = 64; const a = g.createRadialGradient(32, 32, 0, 32, 32, 32); a.addColorStop(0, `rgba(${k},1)`); a.addColorStop(.25, `rgba(${k},.35)`); a.addColorStop(1, `rgba(${k},0)`); g.fillStyle = a; g.fillRect(0, 0, 64, 64); } return softs[k]; };
  const HEART = ['.##.##.', '#######', '#######', '.#####.', '..###..', '...#...'];
  // ---- what each thing does ----
  const say = (kind, x) => { if (window.chrome && chrome.webview) chrome.webview.postMessage('tap ' + kind + ' ' + x.toFixed(2)); };
  const leaf = (p, cols, o) => bit(p, [rnd(1, -1), rnd(.6, -1), rnd(.6, -.6)], rnd(.36, .2), pick(cols), { g: 2.6, drag: 1.7, sway: rnd(2.4, 1.2), flat: .28, life: rnd(9, 6), w: [rnd(3, -3), rnd(3, -3)], ...o });
  const shake = h => {   // the leaves of this tree that can be seen from below or from the front
    const out = [], k = h.b; for (let n = 0; n < 900 && out.length < many(130); n++) { const q = [h.at[0] + floor(rnd(7, -6)), h.at[1] + floor(rnd(6, -4)), h.at[2] + floor(rnd(4, -4))]; if (block(...q) !== k) continue; if (!block(q[0], q[1] - 1, q[2])) out.push([q[0] + rnd(), q[1] - .15, q[2] + rnd()]); else if (!block(q[0], q[1], q[2] - 1)) out.push([q[0] + rnd(), q[1] + rnd(), q[2] - .15]); }
    out.forEach((p, i) => leaf(p, PAL[L.kind[k]], { wait: abs(p[0] - h.p[0]) * .07 + rnd(.5) })); burst(h.p, 12, PAL[L.kind[k]], 1.2, { f: max(1, h.t / 45) });
  };
  const rocket = (p, far) => { const col = pick([[255, 92, 92], [255, 196, 70], [104, 214, 255], [170, 130, 255], [120, 255, 150], [255, 130, 200]]); bit([...p], [rnd(.7, -.7), 0, 13], .26, [255, 224, 150], { lit: 1, g: 9, drag: .1, life: 1.15, trail: 1, boom: col, free: 1 }); };
  const boom = b => { const two = [255, 240, 210]; for (let i = 0; i < many(84); i++) { const z = 1 - 2 * (i + .5) / many(84), a = i * 2.39996, r = sqrt(1 - z * z), q = (i % 3 ? 7.5 : 4.2) * rnd(1.08, .92); bit([...b.p], [cos(a) * r * q, sin(a) * r * q, z * q + 1], .2, i % 3 ? b.boom : two, { lit: 1, g: 3.4, drag: 1.25, life: rnd(1.7, 1.1), free: 1 }); } taps.glows.push({ p: [...b.p], t: 0, life: .7, r: 9, col: b.boom }); };
  const grow = (h, at) => {
    const near = taps.props.find(q => abs(q.p[0] - at[0]) < 1 && abs(q.p[1] - at[1]) < 1); if (near) { near.hop = .001; near.t = min(near.t, 2); if (near.n === 'chest') coins(near); return; }
    let n; do n = Math.random() < .17 ? 'chest' : pick(['tulip', 'sunny', 'shroom', 'pump', 'sapl', 'tulip', 'sunny']); while (n === lastProp); lastProp = n; if (taps.props.length > 13) { const o = taps.props[0]; o.t = max(o.t, 24); } taps.props.push({ n, p: at, t: 0, far: h.t }); taps.props.sort((a, b) => b.p[1] - a.p[1]);
  };
  const coins = q => { for (let i = 0; i < many(22); i++) bit([q.p[0] + rnd(.3, -.3), q.p[1], q.p[2] + .7], [rnd(2.6, -2.6), rnd(1, -2.2), rnd(8.5, 5)], .15, i % 4 ? [255, 200, 60] : [90, 255, 160], { lit: 1, life: rnd(2.4, 1.5) }); };
  const windows = h => { const list = []; for (let x = -9; x < 10; x++) for (let y = -9; y < 10; y++) for (let z = -6; z < 8; z++) if (block(h.at[0] + x, h.at[1] + y, h.at[2] + z) === L.names.WIN && !block(h.at[0] + x, h.at[1] + y - 1, h.at[2] + z)) list.push([h.at[0] + x, h.at[1] + y, h.at[2] + z]); list.forEach(q => taps.dark.push({ q, t: -.12 * hypot(q[0] - h.at[0], q[2] - h.at[2]) * .6 })); const s = L.smoke.slice().sort((a, b) => hypot(a[0] - h.p[0], a[1] - h.p[1]) - hypot(b[0] - h.p[0], b[1] - h.p[1]))[0]; if (s && hypot(s[0] - h.p[0], s[1] - h.p[1]) < 14) for (let i = 0; i < many(26); i++) bit([s[0] + rnd(.3, -.3), s[1] + rnd(.3, -.3), s[2] - .5], [rnd(1.2, -.2), rnd(.4, -.4), rnd(5, 3)], rnd(.75, .4), pick([[236, 232, 230], [206, 202, 202]]), { g: -.4, drag: .9, life: rnd(3.4, 2), wait: i * .035, swell: 1, free: 1 }); };
  const splash = (p, n, f = 1) => { burst(p, n, PAL.WATER, 1, { life: 1.3, sink: 1, f }); taps.rings.push({ p: [p[0], p[1], p[2]], t: 0 }); };
  const act = (a, i) => { a.t = 0; taps.acts.push(a); const p = foot(a), k = a.name; const n = k === 'hen' ? 16 : k === 'sheep' ? 26 : 0; for (let j = 0; j < many(n); j++) bit([p[0] + rnd(.5, -.5), p[1] + rnd(.5, -.5), p[2] + rnd(1.5, .8)], [rnd(3, -3), rnd(3, -3), rnd(4.5, 1.5)], rnd(.2, .1), pick([[255, 255, 255], [240, 236, 228]]), { g: 3, drag: 2, sway: 1.4, flat: k === 'hen' ? .3 : 1, life: rnd(3.5, 2), wait: .45 }); };
  const foot = a => { const n = a.at.length, f = (taps.at * 15) % n, p = a.at[floor(f) % n], q = a.at[(floor(f) + 1) % n], k = f % 1; return p.map((v, i) => v + (q[i] - v) * k); };
  const time = () => { if (!taps.seen || performance.now() - taps.seenAt > 300) taps.at = vid.currentTime || 0; };
  const frame = (now, m) => { taps.at = m.mediaTime; taps.seen = 1; taps.seenAt = performance.now(); if (cv.width) vid.requestVideoFrameCallback(frame); else taps.seen = 0; };
  const wake = () => {
    if (!cv.width) { W = cv.width = innerWidth * (window.GERMU_LOW ? 1 : min(1.5, devicePixelRatio || 1)) | 0; H = cv.height = W * innerHeight / innerWidth | 0; S = max(W / 1920, H / 1080); cv.style.display = 'block'; taps.last = 0; if (vid.requestVideoFrameCallback) vid.requestVideoFrameCallback(frame); const mine = ++taps.on, go = t => { if (mine !== taps.on) return; if (window.GERMU_RESTING || window.GERMU_OVER) return stop(); requestAnimationFrame(go); if (t - taps.last < (window.GERMU_LOW ? 30 : 14)) return; const dt = taps.last ? min(.05, (t - taps.last) / 1000) : .016; taps.last = t; draw(dt); }; requestAnimationFrame(go); }
    time(); look();
  };
  const who = (x, y, far) => { let best = null; for (const a of L.acts) { const q = see(foot(a)), r = a.size; if (q[2] > far + 1.2) continue; const dx = abs(x * W - q[0]) / q[3], dy = (q[1] - y * H) / q[3]; if (dx < r[0] + .25 && dy > -.45 && dy < r[1] + .25 && (!best || q[2] < best.z)) { const p = foot(a); if (!hidden([p[0], p[1], p[2] + r[1] * .5])) best = { a, z: q[2] }; } } return best && best.a; };
  const inside = (x, y) => x >= 0 && y >= 0 && x <= 1 && y <= 1;
  {
    const tap = window.germuTap, move = window.germuHand;
    window.germuTap = (x, y) => {
      if (!taps.dir || !inside(x, y)) { if (tap) tap(x, y); return; } if (!L) { taps.wait = [x, y, performance.now()]; ask(); return; } wake(); const d = ray(x, y), h = shoot(cam.p, d, 190), a = who(x, y, h ? see(h.p)[2] : 1e9)   /* as deep as the block in front of it, or nearer */;
      if (a) { say('pet', x); if (taps.acts.includes(a)) { a.love = 3; return; } act(a); return; }
      if (!h) { say('Petals', x); const q = [0, 1, 2].map(i => cam.p[i] + d[i] * 62), way = x < .5 ? 1 : -1; for (let i = 0; i < many(11); i++) { const r = (i + 1 >> 1); taps.birds.push({ p: [q[0] - way * r * 2 + rnd(.6, -.6), q[1] + (i % 2 ? r : -r) * 1.5, q[2] + rnd(1, -1)], way, t: -r * .06, s: rnd(1.15, .85), seed: rnd(6) }); } return; }
      const k = L.kind[h.b], f = max(1, h.t / 45);
      if (k === 'LEAF' || k === 'CHER' || k === 'SPR') { say('Petals', x); shake(h); }
      else if (k === 'LAMP') { say('city', x); const p = h.at.map(v => v + .5); taps.glows.push({ p, t: 0, life: 1.5, r: 7, col: [255, 190, 90] }); for (let i = 0; i < many(30); i++) bit([p[0], p[1] - .3, p[2] + .5], [rnd(3, -3), rnd(3, -3), rnd(8, 3)], .12, pick([[255, 210, 110], [255, 150, 50]]), { lit: 1, life: rnd(1.3, .6) }); rocket([p[0], p[1] - .2, p[2] + .7]); }
      else if (k === 'WATER') { const falls = h.side !== 2; say('pond', x); splash(h.p, falls ? 46 : 26, f); if (!falls && h.t < 75) taps.fish.push({ p: [...h.p], t: 0, way: Math.random() < .5 ? 1 : -1 }); }
      else if (k === 'GRASS' && h.side === 2 && h.t < 80) { const by = L.acts.find(a => { const p = foot(a); return hypot(p[0] - h.p[0], p[1] - h.p[1]) < (a.name === 'hen' ? .9 : 1.5); }); if (by) { say('pet', x); if (!taps.acts.includes(by)) act(by); burst(h.p, 10, PAL.GRASS, 1); return; } say('Hearts', x); burst(h.p, 16, PAL.GRASS, 1, { f }); grow(h, [h.at[0] + .5, h.at[1] + .5, h.at[2] + 1]); }
      else if (k === 'WIN' || k === 'DLO' || k === 'DUP') { say('pet', x); windows(h); }
      else if (k === 'FARM') { say('Petals', x); const carrot = L.plants.find(p => p[0] === h.at[0] && p[1] === h.at[1] && p[3] === 'carrot'); burst(h.p, 30, carrot ? [[240, 120, 30], [255, 150, 50], [80, 150, 50]] : PAL.HAY, 1.1, {}); }
      else { say('room', x); const p = [...h.p]; p[h.side] += h.from * .2; burst(p, 24, PAL[k] || PAL.STONE, 1.15 * f, { f }); }
    };
    window.germuHand = (x, y) => { if (move) move(x, y); if (!taps.dir || !inside(x, y) || !L && !ask()) return; const was = hand; hand = [x, y]; if (!was || hypot(x - was[0], y - was[1]) < .004 || Math.random() > .4) return; if (!cv.width) { const r = innerWidth; W = r; H = innerHeight; S = max(W / 1920, H / 1080); } time(); look(); const h = shoot(cam.p, ray(x, y), 110); if (!h) return; const k = L.kind[h.b]; if (k === 'LEAF' || k === 'CHER' || k === 'SPR') { wake(); leaf([h.p[0], h.p[1] - .2, h.p[2]], PAL[k]); } };
  }
  // ---- one picture ----
  const draw = dt => {
    time(); look(); c.clearRect(0, 0, W, H); c.imageSmoothingQuality = 'high'; const mix = (c.globalAlpha = 1, 15 * taps.at);
    taps.dark = taps.dark.filter(w => { w.t += dt; if (w.t < 0) return 1; if (w.t > .9) return 0; const k = w.t < .22 ? -.72 * sin(w.t / .22 * PI) : w.t < .3 ? 0 : .6 * sin((w.t - .3) / .6 * PI), a = see([w.q[0], w.q[1], w.q[2]]), b = see([w.q[0] + 1, w.q[1], w.q[2] + 1]); c.globalCompositeOperation = k < 0 ? 'source-over' : 'lighter'; c.globalAlpha = abs(k); c.fillStyle = k < 0 ? '#150c06' : '#ffb04a'; c.fillRect(a[0], b[1], b[0] - a[0], a[1] - b[1]); c.globalCompositeOperation = 'source-over'; return 1; });
    taps.rings = taps.rings.filter(r => { r.t += dt; if (r.t > 1.5) return 0; for (let n = 0; n < 2; n++) { const u = r.t * 1.25 - n * .28; if (u < 0 || u > 1) continue; const d = .3 + u * 2.2; c.globalAlpha = (1 - u) * .75; c.fillStyle = '#e6f2ff'; for (let i = 0; i < 28; i++) { const a = i / 28 * 2 * PI, x = Math.round((r.p[0] + cos(a) * d) * 8) / 8, y = Math.round((r.p[1] + sin(a) * d) * 8) / 8, q = see([x, y, r.p[2] + .02]), s = q[3] * .125; c.fillRect(q[0] - s / 2, q[1] - s * .28, s, s * .56); } } return 1; });
    const list = [];
    taps.acts = taps.acts.filter(a => {
      a.t += dt; const hole = pic(a.file); if (!ready(hole)) { if (a.t > 1) return 0; a.t = 0; return 1; } const n = floor(a.t * 30); if (n >= a.n) return 0; const al = min(1, (a.n - a.t * 30) / 4), i = floor(mix + .01) % a.at.length, h = a.hole;
      c.globalAlpha = al; const gx = W / 2 + (a.xy[i][0] - 960) * S, gy = H / 2 + (a.xy[i][1] - 540) * S; c.drawImage(hole, (i % h[2]) * h[0], h[3] + floor(i / h[2]) * h[1], h[0], h[1], gx, gy, h[0] * S, h[1] * S);
      if (a.love === undefined && a.t > .95 || a.love > 0) { if (a.love === undefined) a.love = 3; a.love--; a.hearts = a.hearts || []; a.hearts.push({ t: -a.love * .16, x: rnd(.7, -.7) }); }
      list.push([foot(a)[1], () => { const q = see(foot(a)), k = a.far / q[2] * S, r = a.cell; c.globalAlpha = al; c.drawImage(hole, (n % r[2]) * r[0], floor(n / r[2]) * r[1], r[0], r[1], q[0] - a.foot[0] * k, q[1] - a.foot[1] * k, r[0] * k, r[1] * k); }]); if (n >= a.n - 1) { const p = foot(a); (a.hearts || []).forEach(e => taps.props.push({ n: 'heart', t: e.t, x: e.x, p, top: a.size[1], man: a.name === 'man' })); a.hearts = a.love = undefined; } return 1;
    });
    taps.props = taps.props.filter(o => {
      o.t += dt; if (o.n === 'heart') { if (o.t > 1.5) return 0; if (o.t > 0) list.push([o.p[1] - 1, () => { const q = see([o.p[0] + o.x + .15 * sin(o.t * 6), o.p[1], o.p[2] + o.top + .2 + o.t * 1.3]), s = q[3] * .085 * (1 + .6 * Math.exp(-o.t * 7)) * min(1, o.t * 9); c.globalAlpha = min(1, (1.5 - o.t) * 3); HEART.forEach((r, j) => [...r].forEach((e, i) => { if (e === '#') { c.fillStyle = o.man ? (i < 3 && j < 2 ? '#b8ffd6' : j > 3 ? '#0f9a55' : '#2fe08a') : i === 1 && j === 1 ? '#fff' : j > 3 ? '#b8142e' : '#ff3350'; c.fillRect(q[0] + (i - 3.5) * s, q[1] + (j - 6) * s, s + .6, s + .6); } })); }]); return 1; }
      const i = pic('props'), r = L.props[o.n]; if (!ready(i)) { o.t = min(o.t, 0); return 1; } if (o.t > 25.4) return 0; if (o.hop) { o.hop += dt; if (o.hop > .5) o.hop = 0; }
      const u = o.t, k0 = u < .7 ? 1 - Math.exp(-u * 9) * cos(u * 19) : 1, out = u > 25 ? 1 - ease((u - 25) / .4) : 1, j = o.hop ? sin(o.hop / .5 * PI) : 0, kx = k0 * out * (1 - .12 * j), ky = (2 * k0 - k0 * k0 * (u < .7 ? 1 : 1)) * out * (1 + .2 * j); let n = 0;
      if (o.n === 'chest') { n = min(11, max(0, floor((u - .75) * 20))); if (u > .95 && !o.open) { o.open = 1; coins(o); } }
      list.push([o.p[1], () => { if (kx <= 0) return; const q = see(o.p), k = r.far / q[2] * S / 2, w = r.r[2], h = r.r[3], sway = o.n === 'tulip' || o.n === 'sunny' || o.n === 'sapl' ? .02 * sin(u * 2.1 + o.p[0]) : 0; c.save(); c.globalAlpha = 1; c.translate(q[0], q[1] - j * .25 * q[3]); c.transform(1, 0, sway, 1, 0, 0); c.scale(kx, max(0, ky)); c.drawImage(i, r.r[0] + n * w, r.r[1], w, h, -r.foot[0] * k, -r.foot[1] * k, w * k, h * k); c.restore(); if (o.n === 'pump' && u > .5) { const g = .35 + .12 * sin(u * 9) + .1 * sin(u * 23), s = q[3] * 1.1; c.globalCompositeOperation = 'lighter'; c.globalAlpha = g * out; c.drawImage(soft([255, 150, 40]), q[0] - s, q[1] - s * 1.35, s * 2, s * 2); c.globalCompositeOperation = 'source-over'; } }]); return 1;
    });
    taps.fish = taps.fish.filter(f => { f.t += dt; const T = 1.15, u = f.t / T; if (u >= 1) { splash([f.p[0] + f.way * 2.4, f.p[1], f.p[2]], 16); return 0; } const r = L.props.fish, i = pic('props'); if (ready(i)) list.push([f.p[1], () => { const q = see([f.p[0] + f.way * 2.4 * u, f.p[1], f.p[2] + 3 * 4 * u * (1 - u) * .8]), k = r.far / q[2] * S / 2 * 1.15; c.save(); c.globalAlpha = 1; c.translate(q[0], q[1]); c.scale(-f.way, 1); c.rotate((u - .5) * -2.1 * 1); c.transform(1, .12 * sin(f.t * 34), 0, 1, 0, 0); c.drawImage(i, r.r[0], r.r[1], r.r[2], r.r[3], -r.mid[0] * k, -r.mid[1] * k, r.r[2] * k, r.r[3] * k); c.restore(); }]); return 1; });
    taps.birds = taps.birds.filter(b => { b.t += dt; if (b.t < 0) return 1; b.p[0] += b.way * 11 * dt; b.p[2] += (1.5 + .8 * sin(b.t * 2 + b.seed)) * dt; const q = see(b.p); if (b.t > 9 || q[0] < -60 || q[0] > W + 60) return 0; list.push([b.p[1], () => { const s = q[3] * b.s * min(1, b.t * 4), f = sin(b.t * 15 + b.seed) * (sin(b.t * 1.7 + b.seed) > -.5 ? 1 : .15); c.globalAlpha = .92; c.fillStyle = '#3a3440'; c.fillRect(q[0] - s * .5, q[1] - s * .12, s, s * .24); c.fillRect(q[0] + b.way * s * .4 - s * .12, q[1] - s * .2, s * .28, s * .22); c.fillStyle = '#4c4553'; for (const k of [-1, 1]) { c.beginPath(); c.moveTo(q[0] - s * .25, q[1]); c.lineTo(q[0] + s * .25, q[1]); c.lineTo(q[0] + s * .18 - b.way * .1 * s, q[1] - f * s * .75 * (k > 0 ? 1 : .8)); c.lineTo(q[0] - s * .3 - b.way * .1 * s, q[1] - f * s * .75 * (k > 0 ? 1 : .8)); c.fill(); } }]); return 1; });
    const booms = [];
    taps.bits = taps.bits.filter((b, i) => {
      if (b.wait > 0) { b.wait -= dt; return 1; } b.t += dt; if (b.t > b.life) { if (b.boom) booms.push(b); return 0; }
      if (!b.lies) { const d = Math.exp(-b.drag * dt); b.v[0] *= d; b.v[1] *= d; b.v[2] = b.v[2] * d - b.g * dt; const sw = b.sway ? sin(b.t * 2.6 + b.seed * 4) * b.sway : 0, n = [b.p[0] + (b.v[0] + sw) * dt, b.p[1] + (b.v[1] + sw * .4) * dt, b.p[2] + b.v[2] * dt]; b.r[0] += b.w[0] * dt; b.r[1] += b.w[1] * dt;
        if (!b.free && b.sink && block(...n) === L.names.WATER && b.v[2] < 0) return 0; if (!b.free && solid(...n)) { if (b.v[2] < 0 && !solid(b.p[0], b.p[1], b.p[2])) { if (b.v[2] < -4) { b.v[2] *= -.32; b.v[0] *= .6; b.v[1] *= .6; } else { b.lies = 1; b.p[2] = floor(n[2]) + 1 + b.s * .5 * (b.flat || 1); b.r[1] = 0; b.life = min(b.life, b.t + (b.flat ? 3.5 : 1)); } } else { b.v[0] *= -.3; b.v[1] *= -.3; if (solid(...b.p)) b.p[2] += dt * 2; } } else b.p = n;
        if (b.trail) bit([...b.p], [rnd(.8, -.8), rnd(.8, -.8), -1], .11, [255, 180, 80], { lit: 1, g: 3, life: .5, free: 1 }); }
      b.k = b.swell ? .5 + min(1.4, b.t) * 1.0 : 1; const fade = min(1, (b.life - b.t) / .45); if (!b.swell) b.k *= fade; if (((i + (taps.tick | 0)) & 3) === 0 || b.hid === undefined) b.hid = !b.free && hidden(b.p); if (!b.hid) list.push([b.p[1], () => cube(b, b.swell ? fade * .8 : 1)]); return 1;
    }); taps.tick = (taps.tick | 0) + 1; booms.forEach(boom);
    list.sort((a, b) => b[0] - a[0]).forEach(l => l[1]());
    taps.glows = taps.glows.filter(g => { g.t += dt; if (g.t > g.life) return 0; const q = see(g.p), u = g.t / g.life, r = g.r * q[3] * (.6 + .4 * ease(u * 4)); c.globalCompositeOperation = 'lighter'; c.globalAlpha = .85 * min(1, u * 12) * (1 - u) ** 1.6 * (.85 + .15 * sin(g.t * 50)); c.drawImage(soft(g.col), q[0] - r, q[1] - r, r * 2, r * 2); c.globalCompositeOperation = 'source-over'; return 1; });
    c.globalAlpha = 1; if (!taps.bits.length && !taps.props.length && !taps.acts.length && !taps.glows.length && !taps.rings.length && !taps.birds.length && !taps.fish.length && !taps.dark.length) stop();
  };
}
