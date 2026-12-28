// Lyric styles that move whole words through space. A look only says where word j stands while word c is sung, in ems from the middle of the lyrics' place; the way there is a CSS transition, so nothing runs between two words.
// A look returns { x, y, s: size, o: opacity, t: more transforms, blur }; t has the same functions for every word of a look, or the browser can't glide between them.
(() => {
  const at = (x, y, s, o, t, blur) => ({ x, y, s, o, t, blur }), fit = (w, room, most) => Math.min(most, room / w), dice = n => { const v = Math.sin(n * 127.1 + 11.7) * 43758.5; return v - Math.floor(v); };
  // the line in rows of about the same length: for each word its row and its middle, at size 1; s makes it fill the place
  const rows = (w, gap, most) => {
    const n = w.length, all = w.reduce((a, b) => a + b + gap, 0), k = Math.min(n, Math.max(1, Math.round(Math.sqrt(all / 4)))), r = [[]]; let len = 0;
    for (let j = 0; j < n; j++) { if (len && len + w[j] / 2 > all / k && r.length < k) { r.push([]); len = 0; } r[r.length - 1].push(j); len += w[j] + gap; }
    const long = r.map(q => q.reduce((a, j) => a + w[j] + gap, -gap)), of = []; r.forEach((q, i) => { let x = -long[i] / 2; for (const j of q) { of[j] = { row: i, x: x + w[j] / 2 }; x += w[j] + gap; } });
    return { of, long, n: r.length, s: Math.min(most, 23 / Math.max(...long), 7 / (r.length * 1.15)) };
  };
  // word j in one row that has word c in its middle
  const beside = (w, j, c, size, gap) => { let x = 0; for (let k = c; k !== j; k += Math.sign(j - c)) x += Math.sign(j - c) * ((w[k] * size(k) + w[k + Math.sign(j - c)] * size(k + Math.sign(j - c))) / 2 + gap); return x; };
  const looks = {
    lens: (d, j, w) => d > 0 ? at(0, 2.4, 1.2, 0) : d === 0 ? at(0, .6, fit(w[j], 19, 3.7), 1) : d === -1 ? at(0, -1.9, fit(w[j], 10, 1.5), .85) : at(0, -3.1, .75, d === -2 ? .5 : 0),
    wheel: (d, j, w) => { const a = Math.min(3, Math.abs(d)); return at(0, Math.sign(d) * [0, 2.2, 3.5, 4.2][a], fit(w[j], 20, [2.5, 1.15, .7, .4][a]), [1, .7, .3, 0][a]); },
    corner: (d, j, w, c) => { const h = p => 4 * Math.pow(.66, p), p = (c >> 1) - (j >> 1); let y = 1.7; for (let q = 0; q < p; q++) y -= (h(q) + h(q + 1)) * .5; const left = j % 2 === 0; return d > 0 ? at(left ? -.15 : .15, 4, 1.6, 0, 'rotateY(' + (left ? -44 : 44) + 'deg)') : at(left ? -.15 : .15, y, fit(w[j], 17, h(p)), p > 5 ? 0 : 1, 'rotateY(' + (left ? -44 : 44) + 'deg)'); },
    echoes: (d, j, w, c, L) => { const s = Math.min(2.8, 23 / L.long[L.of[j].row]); return at(L.of[j].x * s, 0, s, d > 0 || L.of[j].row !== L.of[c].row ? 0 : 1); },
    // a long line starts afresh every 17 em, or it would shrink until nobody can read it
    fill: (d, j, w, c) => { let a = 0, len = 0, z = -1; const from = []; for (let k = 0; k < w.length; k++) { if (len && len + w[k] > 17) { a = k; len = 0; } from[k] = a; len += w[k] + .25; } z = from[c]; let all = -.25, x = 0; for (let k = Math.min(z, j); k <= Math.max(c, j); k++) { if (k >= z && k <= c) all += w[k] + .25; if (k < j) x += w[k] + .25; } if (j < z) x = -w[j]; else for (let k = Math.min(z, j); k < z; k++) x -= w[k] + .25; const s = Math.min(4.2, 25 / all); return at((x + w[j] / 2 - all / 2) * s, 0, s, d > 0 || j < z ? 0 : 1); },
    tilt: (d, j, w, c, L) => { const q = L.of[j], x = q.x * L.s, y = (q.row - (L.n - 1) / 2) * 1.12 * L.s, a = -.12; return at(x * Math.cos(a) - y * Math.sin(a) - (d > 0 ? 5 : 0), x * Math.sin(a) + y * Math.cos(a), L.s, d > 0 ? 0 : 1, 'rotate(-6.9deg) skewX(' + (d > 0 ? -40 : -8) + 'deg)'); },
    thrown: (d, j, w) => { const n = w.length, k = n < 3 ? n : n < 5 ? 2 : n < 13 ? 3 : 4, r = Math.ceil(n / k), row = Math.floor(j / k), m = row === r - 1 ? n - row * k : k, room = 24 / m, s = fit(w[j], room * .86, Math.min(2.7, 7.4 / r)), x = (j % k - (m - 1) / 2) * room, y = (row - (r - 1) / 2) * 7.6 / r; return d > 0 ? at(0, 0, .2, 0, 'rotate(' + (dice(j) * 300 - 150) + 'deg)') : at(x + (dice(j + 3) - .5) * Math.max(0, room - w[j] * s) * .6, y + (dice(j + 5) - .5) * (r > 2 ? .9 : 2.6), d ? s * (.62 + .3 * dice(j + 13)) : s, d ? .8 : 1, 'rotate(' + ((dice(j + 9) - .5) * 34).toFixed(1) + 'deg)'); },
    prism: (d, j, w) => { const k = Math.max(-2, Math.min(2, d)); return at(0, 0, fit(w[j], 15, 3), Math.abs(d) > 1 ? 0 : d ? .55 : 1, 'translateZ(-8em) rotateY(' + k * 80 + 'deg) translateZ(8em)'); },
    focus: (d, j, w, c) => { const size = k => k === c ? Math.min(3, 18 / w[k]) : 1.7; return at(beside(w, j, c, size, .7), 0, size(j), Math.abs(d) > 3 ? 0 : 1 - Math.abs(d) * .2, '', Math.min(3, Math.abs(d)) * .055); },
    hinge: (d, j, w, c, L) => at(L.of[j].x * L.s, (L.of[j].row - L.n / 2) * 1.15 * L.s, L.s, d > 0 ? 0 : 1, 'rotateX(' + (d > 0 ? -110 : 0) + 'deg)'),
    stamp: (d, j, w) => { const s = fit(w[j], 22, 4.8); return d > 0 ? at(0, 0, s * 2.6, 0, 'rotate(9deg)') : at(0, 0, d ? s * .92 : s, d ? 0 : 1, 'rotate(' + (dice(j) * 8 - 4).toFixed(1) + 'deg)'); },
    rush: (d, j, w) => d < 0 ? at((dice(j) - .5) * 16, (dice(j + 2) - .5) * 8, fit(w[j], 20, 3.4), 0, 'translateZ(16em)') : d === 0 ? at(0, 0, fit(w[j], 20, 3.4), 1, 'translateZ(0em)') : at((dice(j) - .5) * 26, (dice(j + 2) - .5) * 13, 2.4, d > 4 ? 0 : .5 - d * .08, 'translateZ(' + -14 * d + 'em)'),
    tiles: (d, j, w, c, L) => { const size = r => Math.min(3.4, 23 / L.long[r]) * L.k, high = r => size(r) * 1.12 + .14, q = L.of[j]; let y = 0, all = 0; for (let r = 0; r < L.n; r++) { if (r < q.row) y += high(r); all += high(r); } return at(q.x * size(q.row), y + high(q.row) / 2 - all / 2, size(q.row) * (d > 0 ? .9 : 1), d > 0 ? .28 : 1); },
    glide: (d, j, w, c) => { const s = 3; return at(beside(w, j, c, () => s, .8), 0, s, Math.abs(d) > 3 ? 0 : 1); } };
  const gaps = { tiles: .06 };
  document.head.append(Object.assign(document.createElement('style'), { textContent: `
  #lyric .vs { position: absolute; left: 50%; top: 1.95em; width: 0; height: 0; perspective: 26em; font-weight: 900; letter-spacing: -.035em; transition: opacity .28s; } #lyric .vs.gone { opacity: 0; }
  #lyric .v { position: absolute; left: 0; top: 0; line-height: 1.12; white-space: nowrap; will-change: transform; transition: transform .46s cubic-bezier(.2,1.35,.35,1), opacity .24s, color .25s, background-color .25s, filter .3s; } #lyric .v.cur { color: var(--accent); }
  body.moving #lyric .v { transition: none !important; }
  #lyric .v s { display: inline-block; text-decoration: none; transform: scaleY(calc(.78 + .62 * var(--u) * var(--u))) skewX(calc(var(--u) * -9deg)); }
  #lyric .wheel .v { padding: 0 .28em; border-radius: .12em; } #lyric .wheel .v.cur, #lyric .tiles .v.cur { background: var(--accent); color: var(--on); text-shadow: none; }
  #lyric .corner { perspective: 20em; text-transform: uppercase; } #lyric .corner .v:nth-child(odd) { transform-origin: 100% 50%; } #lyric .corner .v:nth-child(even) { transform-origin: 0 50%; }
  #lyric .echoes .v { text-shadow: 0 1.1em color-mix(in srgb, currentColor 34%, transparent), 0 -1.1em color-mix(in srgb, currentColor 34%, transparent), 0 2.2em color-mix(in srgb, currentColor 13%, transparent), 0 -2.2em color-mix(in srgb, currentColor 13%, transparent) !important; }
  #lyric .tilt { font-style: italic; text-transform: uppercase; } #lyric .tilt .v { text-shadow: .025em .025em #0a0a10, .05em .05em #0a0a10, .075em .075em #0a0a10; } #lyric .tilt .v.alt { color: color-mix(in srgb, var(--accent) 60%, #fff); }
  #lyric .prism .v { padding: .1em .5em; border-radius: .18em; background: linear-gradient(150deg, rgba(255,255,255,.2), rgba(255,255,255,.05) 45%, rgba(255,255,255,.14)); box-shadow: inset 0 0 0 .02em rgba(255,255,255,.4); backface-visibility: hidden; transition-duration: .6s; transition-timing-function: cubic-bezier(.3,.9,.3,1); }
  #lyric .hinge .v { transform-origin: 50% 0; transition: transform .7s cubic-bezier(.3,2.1,.4,.9), opacity .12s, color .25s; }
  #lyric .stamp { text-transform: uppercase; } #lyric .stamp .v { transition: transform .2s cubic-bezier(.5,0,.9,.6), opacity .12s; } #lyric .stamp .v.cur::after { content: ''; position: absolute; inset: -.05em -.2em; border: .05em solid var(--accent); border-radius: .16em; animation: vring .5s .16s ease-out both; } @keyframes vring { from { opacity: .9; transform: scale(.96); } to { opacity: 0; transform: scale(1.35, 1.7); } }
  #lyric .rush .v { transition-timing-function: cubic-bezier(.3,.8,.3,1), ease; }
  #lyric .tiles .v { padding: 0 .3em; border-radius: .13em; background: rgba(18,18,26,.72); } 
  #lyric .glide .v { color: transparent; -webkit-text-stroke: .018em color-mix(in srgb, var(--accent) 75%, transparent); text-shadow: none; transition-timing-function: cubic-bezier(.3,1,.3,1); } #lyric .glide .v.cur { color: var(--accent); }
  @media (prefers-reduced-motion: reduce) { #lyric .v { transition: opacity .2s !important; } #lyric .stamp .v.cur::after { animation: none; opacity: 0; } }` }));
  let now = null;
  const put = (e, p) => { e.style.transform = 'translate(-50%,-50%) translate(' + p.x.toFixed(3) + 'em,' + p.y.toFixed(3) + 'em) ' + (p.t || '') + ' scale(' + p.s.toFixed(3) + ')'; e.style.opacity = p.o; if (p.blur !== undefined) e.style.filter = p.blur ? 'blur(' + p.blur + 'em)' : 'none'; };
  const word = c => { if (now) now.els.forEach((e, j) => { const p = now.look(j - Math.max(c, 0), j, now.w, Math.max(c, 0), now.rows); if (c < 0 && j === 0) p.o = Math.min(p.o, .3); if (now.edge) { p.t = (p.t || ''); p.x += (j % 2 ? .5 : -.5) * now.w[j]; } put(e, p); e.classList.toggle('on', j <= c); e.classList.toggle('cur', j === c); }); };
  // letters of their own, unless the script joins or stacks them (Arabic, Hindi, Malayalam, Thai ...)
  const letters = (e, text) => { if (/[\u0590-\u109f\u1780-\u17ff]/.test(text)) { e.textContent = text; return; } const l = Array.from(text); l.forEach((ch, i) => { const s = document.createElement('s'); s.textContent = ch; s.style.setProperty('--u', l.length < 2 ? 0 : (i / (l.length - 1) * 2 - 1).toFixed(2)); e.append(s); }); };
  const line = (host, name, words) => {
    for (const e of [...host.children]) if (e.classList.contains('vs') && !e.classList.contains('gone')) { e.classList.add('gone'); setTimeout(() => e.remove(), 300); } else if (!e.classList.contains('vs')) e.remove();
    const box = document.createElement('div'); box.className = 'vs ' + name; host.append(box);
    const els = words.map(t => { const e = document.createElement('b'); e.className = 'v'; if (name === 'lens') letters(e, t); else e.textContent = t; box.append(e); return e; }), em = parseFloat(getComputedStyle(box).fontSize) || 1, w = els.map(e => Math.max(.3, e.offsetWidth / em)), r = rows(w, gaps[name] === undefined ? .28 : gaps[name], 2.8);
    if (name === 'tiles') { let h = 0; for (const l of r.long) h += Math.min(3.4, 23 / l) * 1.12 + .14; r.k = Math.min(1, 8 / h); } if (name === 'tilt') els.forEach((e, j) => e.classList.toggle('alt', r.of[j].row % 2 === 1));
    now = { els, w, rows: r, look: looks[name], edge: name === 'corner' }; word(-1); void box.offsetWidth;
  };
  window.germuVerse = { looks, line, word };
})();
