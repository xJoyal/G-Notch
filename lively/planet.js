// The music as a planet of light: sixty thousand grains, every ring of them a pitch. Low sounds push the bottom out, voices run through the middle, high ones throw sparks off the top.
// Every song has a body of its own: the seed of its name picks the shape, how it folds, how it leans and its colours, and one body flies apart into the next.
'use strict';
window.germuPlanet = (() => {
const VS = `#version 300 es
precision highp float; in vec3 a; uniform vec2 R; uniform float T,B,GO,MIX,PLAY,PX,SHOCK; uniform float L[20]; uniform vec4 WAY; uniform vec4 S0,S1,F0,F1; uniform vec3 HAND; uniform vec3 C[5]; out vec4 c; // a: round it, up it, a number of its own. S: shape, folds, twist, wobble. F: lean, spread, ring, size. HAND: x, y and how strong
const float PI=3.14159265; float h(float n){ return fract(sin(n*127.1+3.3)*43758.5453); }
float band(float v){ float x=clamp(v,0.,.999)*19.; int i=int(x); return mix(L[i],L[min(i+1,19)],fract(x)); }
vec3 turn(vec3 p,float x,float y,float z){ float s=sin(y),k=cos(y); p.xz=mat2(k,-s,s,k)*p.xz; s=sin(x);k=cos(x); p.yz=mat2(k,-s,s,k)*p.yz; s=sin(z);k=cos(z); p.xy=mat2(k,-s,s,k)*p.xy; return p; }
vec3 body(vec4 S,vec4 F,float u,float v,float id,float e){ float f=S.y, t=u*2.*PI, y=v*2.-1.; int k=int(S.x+.5); vec3 p; t+=S.z*y+T*.05*F.z;
 float fold=1.+S.w*(.10+.9*e)*sin(f*t+y*5.+T*1.3)+.16*e*sin((f*2.+1.)*t-T*2.1+id*.4);
 if(k==0){ float r=sqrt(max(0.,1.-y*y)); p=vec3(cos(t)*r,y,sin(t)*r)*fold*(1.+.75*e*r); }
 else if(k==1){ float q=y*PI*1.0; float r=.42*(1.+1.3*e); p=vec3(cos(t)*(1.+r*cos(q)),r*sin(q)*1.2,sin(t)*(1.+r*cos(q)))*fold*.86; }
 else if(k==2){ float r=.12+1.35*pow(v,.62); float g=t+r*3.4+floor(f)*.0; float arm=pow(.5+.5*cos(g*floor(2.+mod(f,4.))-r*5.),2.); r*=1.-.10*arm; p=vec3(cos(t+r*2.2)*r,(h(id)-.5)*.16*(1.5-r)+.42*e*sin(r*7.-T*2.6),sin(t+r*2.2)*r); }
 else if(k==3){ float r=sqrt(max(0.,1.-y*y))*(.42+.70*pow(1.-v,1.4)); p=vec3(cos(t)*r,y*1.12,sin(t)*r)*vec3(fold,1.,fold)*(1.+.6*e); p.x+=.24*sin(y*3.+T*.6); p.z+=.24*cos(y*3.+T*.6); }
 else if(k==4){ float petal=pow(abs(cos(f*.5*t)),.55); float r=sin(v*PI*.5)*(.35+1.0*petal); p=vec3(cos(t)*r,(.9-1.5*v*v)*.55+.5*petal*v+.32*e*sin(t*f+T*3.),sin(t)*r)*(1.+.4*e); }
 else if(k==5){ if(v<.62){ float w=v/.62*2.-1., r=sqrt(max(0.,1.-w*w)); p=vec3(cos(t)*r,w,sin(t)*r)*.66*fold*(1.+.6*e); } else { float r=1.02+.56*(v-.62)/.38; r+=.05*sin(r*60.); p=vec3(cos(t)*r,.10*e*sin(t*5.+T*3.),sin(t)*r); } }
 else if(k==6){ float s=y*PI*1.0, o=id>.5?PI:0.; float r=.52+.5*e; vec3 q=vec3(cos(s*2.+T*.4+o)*r,y*1.35,sin(s*2.+T*.4+o)*r); p=q+.15*(1.+2.*e)*vec3(cos(t),sin(t)*.6,sin(t*1.0+1.)); }
 else { float x=(u*2.-1.)*1.7, z=y*1.15; p=vec3(x,.16*sin(x*f*.7+T)*cos(z*3.-T*.8)+1.0*e*exp(-x*x*.55)*(.35+.65*sin(x*6.+z*4.-T*3.)),z); }
 return turn(p,F.x,T*.14+F.w,F.y); }
void main(){ float u=a.x,v=a.y,id=a.z, e=band(v)*(.35+.65*PLAY); vec3 p=body(S0,F0,u,v,id,e); if(MIX<1.){ float m=smoothstep(0.,1.,clamp(MIX*1.6-id*.6,0.,1.)); vec3 q=body(S1,F1,u,v,id,e); p=mix(q,p,m); p+=(vec3(h(id*7.1),h(id*3.7),h(id*9.3))-.5)*3.4*sin(m*PI)*(.3+id); }
 float hi=smoothstep(.62,1.,v)*(L[15]+L[17]+L[19])*.55; float fly=step(.72,id)*hi; float age=fract(T*(.35+.4*h(id*5.))+id*9.); p+=normalize(p+vec3(0.,.35,0.))*fly*age*1.9+fly*age*.5*vec3(sin(id*90.+T),cos(id*70.),sin(id*50.));
 p*=1.+.085*B; float d0=length(p); p*=1.+SHOCK*.55*exp(-pow((d0-1.9+1.9*SHOCK)*3.2,2.)); vec3 q=p; q.z+=4.2; float k=2.45/q.z; vec2 s=q.xy*k*.53*GO*min(1.,R.x/R.y*1.22); vec2 w=s-HAND.xy; float near=HAND.z*exp(-dot(w,w)*26.); s+=normalize(w+1e-4)*near*.16; s+=WAY.xy;
 gl_Position=vec4(s.x*2.*R.y/R.x,s.y*2.,0.,1.); vec3 n=normalize(p); float rim=pow(1.-abs(n.z),1.7); float x=clamp(v*.86+.07+.10*sin(u*6.283+T*.3),0.,1.)*4.; int i=int(min(x,3.)); vec3 col=mix(C[i],C[i+1],smoothstep(0.,1.,x-float(i)));
 float li=(.10+.95*rim+.75*e+.5*near)*(1.-.75*fly*age)*(.65+.35*smoothstep(5.4,3.0,q.z)); float tw=.75+.25*sin(T*3.+id*80.); gl_PointSize=max(1.,PX*(1.+1.4*id*id+1.5*e+2.2*fly*(1.-age))*4.2/q.z); c=vec4(mix(col,vec3(1.),.35*clamp(e-.35,0.,1.))*li*tw,1.)*(.55+.45*PLAY); }`;
const FS = `#version 300 es
precision mediump float; in vec4 c; uniform float K; out vec4 o; void main(){ vec2 d=gl_PointCoord-.5; float r=dot(d,d); if(r>.25) discard; o=c*K*(1.-r*3.2); }`;
const FULL = '#version 300 es\nvoid main(){ gl_Position=vec4(gl_VertexID==1?3.:-1., gl_VertexID==2?3.:-1.,0,1); }';
const OLD = `#version 300 es
precision mediump float; uniform sampler2D P; uniform vec2 R; uniform vec2 K; out vec4 o; void main(){ vec2 u=gl_FragCoord.xy/R; vec2 z=(u-.5)*K.y+.5; o=max(texture(P,z)*K.x-.004,0.); }`;
const SHOW = `#version 300 es
precision highp float; uniform sampler2D P,G; uniform vec2 R; uniform float B; uniform vec3 A; out vec4 o; float n(vec2 p){ return fract(sin(dot(p,vec2(12.9898,78.233)))*43758.5453); }
void main(){ vec2 u=gl_FragCoord.xy/R; vec3 c=texture(P,u).rgb, g=vec3(0.); float w=0.; for(int i=0;i<9;i++){ float a=float(i)*2.4, r=sqrt(float(i)+.5)*.013; g+=texture(G,u+vec2(cos(a)*R.y/R.x,sin(a))*r).rgb; w+=1.; } g/=w; vec2 q=(u-.5)*vec2(R.x/R.y,1.); vec3 back=A*.055*exp(-dot(q,q)*3.)+vec3(.008,.006,.014); c=c*1.15+g*(1.05+.5*B)+back; c=1.-exp(-c*1.5); c+=(n(gl_FragCoord.xy)-.5)/200.; o=vec4(c,1.); }`;
// violet over gold to red, as light in fog; the others are moods of their own. From the bottom up
const INKS = [['ff2a12', 'ff7a1e', 'f7c04a', 'e65ab8', '6a3cff'], ['0b4dff', '16b8ff', '7dfff0', 'c9a6ff', 'ff5fd2'], ['ff0f3c', 'ff4f2a', 'ffd08a', 'fff3dc', '9ad8ff'], ['00c46a', '7dff6a', 'f4ff9a', '5ef0ff', '3a6bff'], ['7a1cff', 'd62bff', 'ff6aa8', 'ffc07a', 'fff2b0'], ['ff9a1f', 'ffd34d', 'fff6cf', 'b7e3ff', '4f8dff'], ['12d6c5', '2a8bff', '6a4dff', 'e04dff', 'ff7a6a'], ['ffffff', 'cfd6e6', '8fa0c0', 'dfe8ff', 'ffffff'], ['ff3d7f', 'ff8a5c', 'ffe08a', '9dffb0', '32d6ff'], ['b8001f', 'ff2a2a', 'ff6a3d', 'ffb03a', 'ffe9a0']];
const rgb = h => [0, 2, 4].map(i => Math.pow(parseInt(h.slice(i, i + 2), 16) / 255, 1.25));
let cv, gl, A, O, W, vao, n = 0, tex = [], pw = 0, ph = 0, was = 0, at = 0, took = 0, ask = null, ext = null, level = new Float32Array(20), kick = 0, play = 0, go = 0, mix = 1, one = null, two = null, ink = null, inkTo = null, hand = [0, 0], held = -1e9, warm = 0, shock = 0, flip = 0, T = 0;
function make(vs, fs) { const p = gl.createProgram(); for (const [k, s] of [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]]) { const h = gl.createShader(k); gl.shaderSource(h, s); gl.compileShader(h); if (!gl.getShaderParameter(h, gl.COMPILE_STATUS)) { console.error('planet: ' + gl.getShaderInfoLog(h)); return null; } gl.attachShader(p, h); } gl.linkProgram(p); const u = {}; for (let i = 0, k = gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i < k; i++) { const q = gl.getActiveUniform(p, i).name.replace('[0]', ''); u[q] = gl.getUniformLocation(p, q); } return { p, u }; }
function end() { if (gl) { const x = gl.getExtension('WEBGL_lose_context'); if (x) x.loseContext(); } gl = cv = null; }
function start(canvas) {
  if (canvas === cv && gl) return true; end(); cv = canvas; gl = cv.getContext('webgl2', { alpha: false, antialias: false, powerPreference: 'low-power' }); if (!gl) { cv = null; return false; } A = make(VS, FS); O = make(FULL, OLD); W = make(FULL, SHOW); if (!A || !O || !W) { gl = cv = null; return false; }
  const rings = 200, round = 300; n = rings * round; const d = new Float32Array(n * 3); for (let i = 0; i < n; i++) { const r = Math.floor(i / round); d[i * 3] = (i % round + (r % 2) * .5) / round; d[i * 3 + 1] = (r + .5) / rings; d[i * 3 + 2] = (i * .61803399) % 1; }
  vao = gl.createVertexArray(); gl.bindVertexArray(vao); gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, d, gl.STATIC_DRAW); const l = gl.getAttribLocation(A.p, 'a'); gl.enableVertexAttribArray(l); gl.vertexAttribPointer(l, 3, gl.FLOAT, false, 0, 0); gl.bindVertexArray(null);
  tex = []; pw = 0; was = at = took = 0; ask = null; go = 0; mix = 1; one = null; ext = gl.getExtension('EXT_disjoint_timer_query_webgl2'); return true;
}
const number = s => { let h = 2166136261; for (const c of s) h = Math.imul(h ^ c.codePointAt(0), 16777619); return h >>> 0; };
// what this song looks like: the same name gives the same planet
function look(name) { let s = number(name || 'G-Notch') || 1; const r = () => { s = Math.imul(s ^ s >>> 15, 2246822507); s = Math.imul(s ^ s >>> 13, 3266489909); s ^= s >>> 16; return (s >>> 0) / 4294967296; }; r(); const kind = [0, 0, 0, 1, 2, 3, 4, 5, 5, 6, 7][Math.floor(r() * 11)]; return { S: [kind, 2 + Math.floor(r() * 7), (r() - .5) * 5, .25 + r() * .75], F: [kind === 2 || kind === 4 || kind === 7 ? -.95 + r() * .5 : -.6 + r() * .8, (r() - .5) * 1.1, r() < .5 ? -1 : 1, r() * 6.28], ink: Math.floor(r() * INKS.length) }; }
// colour: "r,g,b" of the cover, or nothing
function inks(colour) { if (!one) return; 
  const l = one, c = (colour || '').split(',').map(v => v / 255), hi = Math.max(...c), lo = Math.min(...c); inkTo = INKS[l.ink].map(rgb).flat();
  if (c.length === 3 && hi > .2 && (hi - lo) / hi > .28) { const m = c.map(v => Math.pow(v / hi, 1.25)); for (const [i, k] of [[1, .55], [2, .8], [3, .45]]) for (let j = 0; j < 3; j++) inkTo[i * 3 + j] += (m[j] - inkTo[i * 3 + j]) * k; } if (!ink) ink = inkTo.slice();
}
function song(name, colour) { const l = look(name); two = one || l; one = l; mix = go > 0 ? 0 : 1; inks(colour); }
{ const h = window.germuHand, t = window.germuTap; window.germuHand = (x, y) => { if (gl) { hand = [(x - .5) * innerWidth / innerHeight, .5 - y]; held = performance.now(); } if (h) h(x, y); }; window.germuTap = (x, y) => { if (gl) shock = 1; if (t) t(x, y); }; }
function frame(now, s) {
  if (!gl || !cv.isConnected || now - at < Math.max(window.GERMU_CALM ? 60 : 30, took * 2.4)) return; const dt = Math.min(.1, was ? (now - was) / 1000 : .03); was = at = now; if (!one) song('', ''); const w0 = cv.clientWidth || innerWidth, h0 = cv.clientHeight || innerHeight, k = Math.min(devicePixelRatio || 1, 1920 / w0) * (took > 14 ? .75 : 1), w = Math.round(w0 * k), h = Math.round(h0 * k); if (cv.width !== w || cv.height !== h) { cv.width = w; cv.height = h; }
  if (pw !== w || ph !== h) { for (const t of tex) { gl.deleteTexture(t.t); gl.deleteFramebuffer(t.f); } tex = [[w, h], [w, h], [w >> 3, h >> 3]].map(([a, b]) => { const t = gl.createTexture(), f = gl.createFramebuffer(); gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, a, b, 0, gl.RGBA, gl.UNSIGNED_BYTE, null); for (const [q, v] of [[gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, q, v); gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t, 0); gl.clearColor(0, 0, 0, 1); gl.clear(gl.COLOR_BUFFER_BIT); return { t, f, w: a, h: b }; }); pw = w; ph = h; }
  const b = s.bands || []; for (let i = 0; i < 20; i++) { const v = Math.pow(b[i] || 0, 1.5) * (.75 + .5 * i / 19); level[i] += (v - level[i]) * Math.min(1, dt * (v > level[i] ? 20 : 5)); } kick = Math.max(s.beat || 0, kick * Math.exp(-dt * 6)); play += ((s.playing ? 1 : 0) - play) * Math.min(1, dt * 2); go += (1 - go) * Math.min(1, dt * 2.6); mix = Math.min(1, mix + dt / 2.6); shock = Math.max(0, shock - dt * .85); warm += ((now - held < 1200 ? 1 : 0) - warm) * Math.min(1, dt * 5); T += dt * (.35 + .65 * play); for (let i = 0; i < 15; i++) ink[i] += (inkTo[i] - ink[i]) * Math.min(1, dt * 1.6);
  let query = null; if (ext && !ask && Math.random() < .1) { query = gl.createQuery(); gl.beginQuery(ext.TIME_ELAPSED_EXT, query); } const from = tex[flip], to = tex[flip = 1 - flip]; gl.disable(gl.BLEND);
  const bind = (t, i, u) => { gl.activeTexture(gl.TEXTURE0 + i); gl.bindTexture(gl.TEXTURE_2D, t); gl.uniform1i(u, i); };
  gl.bindFramebuffer(gl.FRAMEBUFFER, to.f); gl.viewport(0, 0, w, h); gl.useProgram(O.p); bind(from.t, 0, O.u.P); gl.uniform2f(O.u.R, w, h); gl.uniform2f(O.u.K, Math.pow(.62, dt * 30), 1 - .010 * (dt * 30) * (.4 + kick)); gl.drawArrays(gl.TRIANGLES, 0, 3);
  gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE); gl.useProgram(A.p); gl.bindVertexArray(vao); gl.uniform2f(A.u.R, w, h); for (const [q, v] of [['T', T], ['B', kick], ['GO', go], ['MIX', mix], ['PLAY', play], ['PX', h / 1080 * 1.35], ['SHOCK', shock]]) if (A.u[q]) gl.uniform1f(A.u[q], v); gl.uniform1f(A.u.K, .36); gl.uniform1fv(A.u.L, level); gl.uniform4f(A.u.WAY, .10, .015, 0, 0); gl.uniform4fv(A.u.S0, one.S); gl.uniform4fv(A.u.S1, two.S); gl.uniform4fv(A.u.F0, one.F); gl.uniform4fv(A.u.F1, two.F); gl.uniform3f(A.u.HAND, hand[0] - .10, hand[1], warm); gl.uniform3fv(A.u.C, ink); gl.drawArrays(gl.POINTS, 0, n); gl.bindVertexArray(null); gl.disable(gl.BLEND);
  gl.bindFramebuffer(gl.FRAMEBUFFER, tex[2].f); gl.viewport(0, 0, tex[2].w, tex[2].h); gl.useProgram(O.p); bind(to.t, 0, O.u.P); gl.uniform2f(O.u.R, tex[2].w, tex[2].h); gl.uniform2f(O.u.K, 1, 1); gl.drawArrays(gl.TRIANGLES, 0, 3);
  gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, w, h); gl.useProgram(W.p); bind(to.t, 0, W.u.P); bind(tex[2].t, 1, W.u.G); gl.uniform2f(W.u.R, w, h); gl.uniform1f(W.u.B, kick); gl.uniform3f(W.u.A, ink[9], ink[10], ink[11]); gl.drawArrays(gl.TRIANGLES, 0, 3);
  if (query) { gl.endQuery(ext.TIME_ELAPSED_EXT); ask = query; } else if (ask && gl.getQueryParameter(ask, gl.QUERY_RESULT_AVAILABLE)) { const ms = gl.getQueryParameter(ask, gl.QUERY_RESULT) / 1e6; took = took ? took * .7 + ms * .3 : ms; gl.deleteQuery(ask); ask = null; }
}
return { start, end, frame, song, ink: inks, look, get took() { return took; } };
})();
