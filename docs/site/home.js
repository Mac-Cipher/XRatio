import { createApp, mount, scrub, span, ease, out, lerp, clamp, fmt, at, sharpen } from './app.js';
const { tr, num, GB, MB, linux } = window.XRatio;
const $ = s => document.querySelector(s), $$ = s => [...document.querySelectorAll(s)];
const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
const seen = (el, fn, threshold = 0) => new IntersectionObserver(e => fn(e[e.length - 1].isIntersecting), { threshold }).observe(el);

/* ---------- light: volumetric beams on black ---------- */
const VS = '#version 300 es\nvoid main(){vec2 p=vec2(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.);gl_Position=vec4(p,0.,1.);}';
const FS = `#version 300 es
precision highp float;uniform vec2 R;uniform float T,K,M;out vec4 o;
float h(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float n(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y);}
float fbm(vec2 p){float a=.5,s=0.;for(int i=0;i<4;i++){s+=a*n(p);p=p*2.1+3.7;a*=.5;}return s;}
void main(){vec2 u=(gl_FragCoord.xy-vec2(.5,1.)*R)/R.y;u.x-=(M-.5)*.16;float d=length(u+vec2(0.,-.16)),a=atan(u.x,-(u.y-.16));
float r=fbm(vec2(a*7.+T*.05,T*.07))*.65+fbm(vec2(a*21.-T*.04,T*.05+9.))*.35;r=pow(r,2.4)*3.4;
float dust=.8+.4*fbm(gl_FragCoord.xy/R.y*5.+vec2(T*.03,-T*.05)),l=(r*exp(-a*a*2.1)*exp(-d*1.75)*.95+exp(-d*d*9.)*.38)*dust*K;
vec3 c=mix(vec3(.62,.7,.82),vec3(1.),clamp(l*1.2,0.,1.))*l+vec3(.031,.035,.039);c+=(h(gl_FragCoord.xy+T)-.5)/150.;o=vec4(c,1.);}`;
let aim = .5;
class Light {
  constructor(c, k) {
    this.c = c; this.k = k; this.m = .5; const g = this.g = c.getContext('webgl2', { alpha: false, antialias: false, powerPreference: 'high-performance' }); if (!g) return;
    const p = g.createProgram(); for (const [t, s] of [[g.VERTEX_SHADER, VS], [g.FRAGMENT_SHADER, FS]]) { const x = g.createShader(t); g.shaderSource(x, s); g.compileShader(x); g.attachShader(p, x); }
    g.linkProgram(p); if (!g.getProgramParameter(p, g.LINK_STATUS)) { this.g = null; return; }
    g.useProgram(p); g.bindVertexArray(g.createVertexArray()); this.u = Object.fromEntries(['R', 'T', 'K', 'M'].map(n => [n, g.getUniformLocation(p, n)]));
    /* The beams are soft: a small buffer is enough, whatever the screen */
    new ResizeObserver(() => { const w = c.clientWidth, h = c.clientHeight, s = Math.min(.5, 720 / Math.max(w, h)); c.width = Math.max(1, w * s); c.height = Math.max(1, h * s); this.draw(6000); }).observe(c);
    if (reduced) return;
    let on = false, last = 0; const loop = n => { if (!on) return; if (n - last > 30) { last = n; this.draw(n); } requestAnimationFrame(loop); };
    seen(c, v => { if (v && !on) { on = true; requestAnimationFrame(loop); } else on = v; });
  }
  draw(n) { const { g, u, c } = this; if (!g) return; this.m += (aim - this.m) * .08; g.viewport(0, 0, c.width, c.height); g.uniform2f(u.R, c.width, c.height); g.uniform1f(u.T, n / 1000); g.uniform1f(u.K, this.k); g.uniform1f(u.M, this.m); g.drawArrays(g.TRIANGLES, 0, 3); }
}
const beam = new Light($('.stage .light'), 1.1); new Light($('.final .light'), 1.15);
addEventListener('pointermove', e => { aim = e.clientX / innerWidth; }, { passive: true });

/* ---------- the window: tilt, explode, zoom ---------- */
const win = $('.win'), app = createApp({ theme: 'soft' }); app.el.classList.add('base'); win.append(app.el);
const layers = document.createElement('div'); layers.className = 'layers'; win.append(layers);
const plates = Object.entries({ title: 60, top: 60, nav: 130, proxy: 160, modes: 250 }).map(([k, z]) => {
  const n = app.part(k), [x, y, w, h] = at(n, app.el), box = document.createElement('div'), copy = n.cloneNode(true);
  box.className = 'xr layer'; box.dataset.theme = 'soft'; box.style.cssText = `position:absolute;left:${x}px;top:${y}px;width:${w}px;height:${h}px`;
  if (k === 'proxy' || k === 'modes') { const wrap = document.createElement('div'); wrap.className = 'xr-ov'; wrap.append(copy); box.append(wrap); } else box.append(copy);
  layers.append(box); return [box, z];
});
app.view('interception'); const [rx, ry, rw, rh] = at(app.q('[data-row="0"]'), app.el), focus = [rx + rw / 2, ry + rh / 2]; app.view('overview');
const sharp = sharpen(app.el, innerWidth <= 900 ? 1 : clamp(innerWidth * .92 / 960 * devicePixelRatio, 1.25, 2)); win.prepend(sharp);
const intro = $('.intro'), c1 = $('.c1'), c2 = $('.c2'), scrim = $('.scrim'), world = $('.world');
let last = -1, moved = 0, state = '';
const caption = (el, o) => { el.style.opacity = o; el.style.visibility = o ? '' : 'hidden'; el.style.transform = `translateY(${(1 - out(o)) * 50}px)`; };
const frame = (p, now) => {
  /* one cached texture while moving, a fresh sharp render at rest */
  if (p !== last) { last = p; moved = now; if (state !== 'moving') { state = 'moving'; sharp.style.willChange = 'transform'; } } else if (state === 'rest') return; else if (now - moved > 180) { state = 'rest'; sharp.style.willChange = 'auto'; }
  const W = innerWidth, H = innerHeight, m = W <= 900, base = Math.min(W * (m ? .94 : .8) / 1280, H * .8 / 830);
  const a = ease(span(p, 0, .2)), b = ease(span(p, .27, .42)) * (1 - ease(span(p, .56, .68))), z = ease(span(p, .72, .85));
  world.classList.toggle('exploded', b > .002); if (b > .002) for (const [e, d] of plates) e.style.transform = `translateZ(${d * b * (m ? .55 : 1)}px)`;
  app.view(p > .69 ? 'interception' : 'overview'); if (win.classList.contains('zoom') !== z > .3) { win.classList.toggle('zoom', z > .3); app.row(0, z > .3); }
  const hero = Math.max(W * (m ? 1.25 : .86) / 1280, base), s = lerp(lerp(lerp(hero, base, a), base * (m ? .74 : .78), b), Math.min(W * (m ? 1.75 : .92) / 960, 2.4), z);
  const tx = lerp(0, W * (m ? 0 : .19), b) - (focus[0] - 640 + (m ? 130 : 0)) * s * z, ty = lerp(H * (m ? .34 : .47), H * .025, a) - H * (m ? .13 : 0) * b - ((focus[1] - 415) * s + H * .06) * z;
  win.style.transform = `translate3d(${tx}px,${ty}px,0) rotateX(${lerp(58, 0, a) + 50 * b}deg) rotateZ(${-30 * b}deg) scale(${s})`; scrim.style.opacity = z; scrim.style.visibility = z ? '' : 'hidden';
  const f = 1 - span(p, .02, .1); intro.style.opacity = f; intro.style.transform = `translateY(${(f - 1) * 70}px)`; intro.style.visibility = f ? '' : 'hidden';
  caption(c1, span(p, .36, .43) * (1 - span(p, .53, .58))); caption(c2, span(p, .84, .9));
  app.reported(0, lerp(4, 12, ease(span(p, .86, .97)))); beam.k = lerp(1.1, .55, a) + .25 * b;
};
if (reduced) { /* a still picture, then the captions as plain text */ document.documentElement.classList.add('still'); const caps = document.createElement('div'); caps.className = 'caps wide'; caps.append(c1, c2); $('.film').after(caps); const still = () => { last = -1; frame(0, 0); c1.style.cssText = c2.style.cssText = ''; }; still(); addEventListener('resize', still); }
else { scrub($('.film'), frame); addEventListener('resize', () => { last = -1; }); }
const bar = $('.bar'); new IntersectionObserver(e => bar.classList.toggle('solid', !e[0].isIntersecting), { rootMargin: '-64px 0px 0px' }).observe($('.film'));

/* ---------- details ---------- */
$$('.t').forEach(t => t.addEventListener('pointermove', e => { const r = t.getBoundingClientRect(); t.style.setProperty('--x', e.clientX - r.left + 'px'); t.style.setProperty('--y', e.clientY - r.top + 'px'); }));
const feed = $('#feed'), feeder = createApp(); let live = false;
const push = (ago = 0) => { const x = feeder.announce(), d = document.createElement('div'); d.innerHTML = `<span>${new Date(Date.now() - ago).toTimeString().slice(0, 8)}</span><b>${x.n}</b><span>↑ ${fmt(x.u)} <i>${fmt(x.r)}</i></span>`; feed.append(d); while (feed.children.length > 9) feed.firstChild.remove(); };
for (let i = 9; i > 0; i--) push(i * 7300); seen(feed, v => { live = v; }); if (!reduced) setInterval(() => live && !document.hidden && push(), 1700);

const key = '7f3ac1e09b5d42868e17d0c4', url = $('#url'), mask = k => { url.innerHTML = `https://tracker.example.org/<b>${'•'.repeat(k)}${key.slice(k)}</b>/announce`; }; mask(24);
if (!reduced) { let once = false; seen(url, v => { if (!v || once) return; once = true; let k = 0; mask(0); setTimeout(function next() { mask(++k); if (k < 24) setTimeout(next, 45); }, 700); }, .6); }

const fan = $('#fan'); [['light', 'overview'], ['dim', 'simulation'], ['soft', 'interception'], ['dark', 'activity']].forEach(([theme, view], i) => { const c = document.createElement('div'); c.className = 'card'; c.style.setProperty('--i', i); fan.append(c); mount(c, createApp({ theme, view })); });

/* Canvas helper: crisp at any density, returns the drawing size */
const fit = (c, x) => { const d = Math.min(devicePixelRatio || 1, 2), w = c.clientWidth, h = c.clientHeight; if (c.width !== Math.round(w * d) || c.height !== Math.round(h * d)) { c.width = Math.round(w * d); c.height = Math.round(h * d); } x.setTransform(d, 0, 0, d, 0, 0); x.clearRect(0, 0, w, h); return [w, h]; };
const fade = (x, y0, y1) => { const g = x.createLinearGradient(0, y0, 0, y1); g.addColorStop(0, '#ffffff2e'); g.addColorStop(1, '#ffffff00'); return g; };

/* ---------- local demo ---------- */
const M = new XRatioDemoModel(), run = $('#run'), speed = $('#speed'), ch = $('#chart'), cx = ch.getContext('2d');
const chart = () => { const [w, h] = fit(ch, cx), X = t => t / Math.max(12, M.elapsed) * w, Y = r => h - 10 - (r - .2) / 3 * (h - 30); let y = Y(.4); cx.beginPath(); cx.moveTo(0, y); for (const q of M.history) { cx.lineTo(X(q.time), y); y = Y(q.ratio); cx.lineTo(X(q.time), y); } cx.lineTo(X(M.elapsed), y); cx.strokeStyle = '#e9ebee'; cx.lineWidth = 1.5; cx.stroke(); cx.lineTo(X(M.elapsed), h); cx.lineTo(0, h); cx.fillStyle = fade(cx, 0, h); cx.fill(); };
const paint = () => { $('#r').textContent = num(M.ratio); $('#so').textContent = `${M.speed} ${MB}/s`; const l = tr(M.finished ? 'Start over' : M.running ? 'Pause' : M.elapsed ? 'Resume' : 'Start'); if (run.textContent !== l) run.textContent = l; chart(); };
let t0 = 0; const tick = n => { if (!M.running) return; M.tick(clamp((n - t0) / 1000, 0, .1)); t0 = n; paint(); requestAnimationFrame(tick); };
run.addEventListener('click', () => { if (M.finished) { M.reset(); M.setSpeed(+speed.value); } if (M.running) M.pause(); else { M.start(); t0 = performance.now(); requestAnimationFrame(tick); } paint(); });
speed.addEventListener('input', () => { M.setSpeed(+speed.value); paint(); }); M.setSpeed(+speed.value); new ResizeObserver(chart).observe(ch); paint();
if (!reduced) { let once = false; seen(ch, v => { if (v && !once) { once = true; if (!M.elapsed) run.click(); } }, .5); }

/* ---------- calculator ---------- */
const pl = $('#plot'), x = pl.getContext('2d'); let hover = null, now = null, raf = 0;
const time = m => m < 1 ? tr('under a minute') : m < 60 ? `${Math.round(m)} min` : `${Math.floor(Math.round(m) / 60)} h${Math.round(m) % 60 ? ' ' + String(Math.round(m) % 60).padStart(2, '0') : ''}`;
const say = (s, ...v) => tr(s).replace(/\{(\d)\}/g, (_, i) => `<b>${v[i]}</b>`);
const project = () => {
  const dn = +$('#dn').value, up = +$('#up').value, sp = +$('#sp').value, per = sp * 60 / 1000, r0 = up / dn, need = r => Math.max(0, (r * dn - up) / per);
  $('#odn').textContent = `${dn} ${GB}`; $('#oup').textContent = `${up} ${GB}`; $('#osp').textContent = `${sp} ${MB}/s`;
  $('#ans').innerHTML = r0 >= 3 ? say('Your ratio is already {0}.', num(r0)) : r0 >= 1 ? say('From {0} to a ratio of 3: {1}.', num(r0), time(need(3))) : say('From {0} to a ratio of 1: {1}. And 3 in {2}.', num(r0), time(need(1)), time(need(3)));
  const goal = { r0, slope: per / dn, max: [15, 30, 60, 120, 240, 480, 960, 1440, 2880, 5760].find(k => k >= (need(3) * 1.15 || 30)) || 5760 }; if (!now || reduced) now = { ...goal }; cancelAnimationFrame(raf);
  const go = () => { let far = 0; for (const k in goal) { now[k] += (goal[k] - now[k]) * .18; far += Math.abs(goal[k] - now[k]) / (Math.abs(goal[k]) + 1e-6); } if (far < .004) now = { ...goal }; else raf = requestAnimationFrame(go); plot(); }; go();
};
const plot = () => {
  const [w, h] = fit(pl, x), L = 34, R = w - 10, t = 16, b = h - 34, top = Math.max(3.4, now.r0 * 1.25), X = m => L + m / now.max * (R - L), Y = r => b - r / top * (b - t), font = k => { x.font = `${k} 13px Geist, sans-serif`; };
  font(450); x.textBaseline = 'middle'; x.textAlign = 'right';
  for (const r of [0, 1, 2, 3]) { x.strokeStyle = r === 1 ? '#ffffff52' : '#ffffff17'; x.lineWidth = 1; x.setLineDash(r === 1 ? [4, 4] : []); x.beginPath(); x.moveTo(L, Y(r)); x.lineTo(R, Y(r)); x.stroke(); x.fillStyle = '#9a9fa8'; x.fillText(r, L - 14, Y(r)); } x.setLineDash([]);
  const n = w < 460 ? 2 : 5; for (let i = 0; i <= n; i++) { x.textAlign = i === n ? 'right' : i ? 'center' : 'left'; x.fillText(i ? time(Math.round(now.max * i / n)) : tr('Now'), X(now.max * i / n), h - 10); }
  const end = Math.min(now.max, (top - now.r0) / now.slope), line = () => { x.beginPath(); x.moveTo(X(0), Y(now.r0)); x.lineTo(X(end), Y(now.r0 + now.slope * end)); };
  line(); x.lineTo(X(end), b); x.lineTo(X(0), b); x.fillStyle = fade(x, t, b); x.fill(); line(); x.strokeStyle = '#f4f5f6'; x.lineWidth = 2; x.lineCap = 'round'; x.stroke();
  const dot = (m, label) => { if (m < 0 || m > end) return; const r = now.r0 + now.slope * m, far = X(m) > w - 140; x.beginPath(); x.arc(X(m), Y(r), 6, 0, 7); x.fillStyle = '#f4f5f6'; x.fill(); x.lineWidth = 4; x.strokeStyle = '#0f1113'; x.stroke(); font(560); x.textAlign = far ? 'right' : 'left'; x.fillStyle = '#f4f5f6'; x.fillText(label, X(m) + (far ? -14 : 14), Y(r) + (far ? -14 : Y(r) > b - 30 ? -16 : 18)); };
  if (hover == null) { for (const r of [1, 3]) if (now.r0 < r) dot((r - now.r0) / now.slope, `Ratio ${r}`); } else { const m = Math.min(end, clamp((hover - L) / (R - L)) * now.max); x.strokeStyle = '#ffffff52'; x.lineWidth = 1; x.beginPath(); x.moveTo(X(m), t); x.lineTo(X(m), b); x.stroke(); dot(m, tr('{0} after {1}').replace('{0}', num(now.r0 + now.slope * m)).replace('{1}', time(m))); }
};
$('#f').addEventListener('input', project); $('#f').addEventListener('submit', e => e.preventDefault());
pl.addEventListener('pointermove', e => { hover = e.clientX - pl.getBoundingClientRect().left; plot(); }); pl.addEventListener('pointerleave', () => { hover = null; plot(); });
project(); document.fonts.ready.then(plot); new ResizeObserver(plot).observe(pl);

/* ---------- install ---------- */
const os = v => { $$('[data-os]').forEach(b => b.setAttribute('aria-pressed', b.dataset.os === v)); $$('[data-for]').forEach(l => { l.hidden = l.dataset.for !== v; }); };
$$('[data-os]').forEach(b => b.addEventListener('click', () => os(b.dataset.os))); if (linux) os('linux');
$$('[data-copy]').forEach(b => b.addEventListener('click', async () => { try { await navigator.clipboard.writeText(b.dataset.copy); b.textContent = tr('Copied'); } catch { b.textContent = 'Ctrl+C'; getSelection().selectAllChildren(b.previousElementSibling); } setTimeout(() => { b.textContent = tr('Copy'); }, 1600); }));
