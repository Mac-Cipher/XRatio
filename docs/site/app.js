/* Live replica of the XRatio window, labelled with the strings of UiText.cs. Sample torrents; nothing contacts a tracker. */
const a = s => window.XRatio.app(s), f = (s, ...v) => a(s).replace(/\{(\d)\}/g, (_, i) => v[i]);
const I = { home: '<path d="M2 7.2 8 2l6 5.2V14H10v-4H6v4H2z"/>', loop: '<path d="M13.5 6A6 6 0 0 0 2.6 5M2.5 10a6 6 0 0 0 10.9 1M13.8 2.5V6h-3.4M2.2 13.5V10h3.4"/>', play: '<path d="M4 2.5v11l9-5.5z"/>', clock: '<path d="M2.4 6a6 6 0 1 1-.2 3M2.2 2.8V6h3.3M8 5v3.4l2.4 1.4"/>', gear: '<circle cx="8" cy="8" r="2.3"/><path d="M8 1.6v2M8 12.4v2M1.6 8h2M12.4 8h2M3.5 3.5l1.4 1.4M11.1 11.1l1.4 1.4M12.5 3.5l-1.4 1.4M4.9 11.1l-1.4 1.4"/>', shield: '<path d="M8 1.6 13.4 4v4c0 3.4-2.2 5.4-5.4 6.5C4.8 13.4 2.6 11.4 2.6 8V4z"/>', help: '<circle cx="8" cy="8" r="6.2"/><path d="M6.2 6.2A1.9 1.9 0 1 1 8 8.5v1M8 11.4v.2"/>' };
const ico = k => `<svg viewBox="0 0 16 16">${I[k]}</svg>`;
export const fmt = g => { const n = Math.abs(g); return n >= 1000 ? (g / 1024).toFixed(1) + ' TB' : n >= 1 ? g.toFixed(1) + ' GB' : (g * 1024).toFixed(1) + ' MB'; };
const clock = (d = 0) => new Date(Date.now() + d * 1000).toTimeString().slice(0, 8);
const seed = () => [
  { n: 'debian-13-amd64-DVD-1.iso', t: 'https://tracker.example.org/••••••••/announce', p: [214, 12], d: 10, u: 4, r: 12, l: 0 },
  { n: 'ubuntu-26.04-desktop-amd64.iso', t: 'https://tracker.example.org/••••••••/announce', p: [1893, 47], d: 6.1, u: 2.7, r: 8.1, l: 0 },
  { n: 'archlinux-2026.12.01-x86_64.iso', t: 'http://tracker.example.net:6969/announce', p: [402, 9], d: 1.2, u: .9, r: 2.7, l: 0 },
  { n: 'sprite-fright-4k.blend.tar', t: 'https://open.example.com/announce', p: [88, 5], d: 18.4, u: 7.3, r: 21.9, l: 2.2 },
  { n: 'fedora-workstation-43.iso', t: 'https://tracker.example.org/••••••••/announce', p: [611, 21], d: 2.4, u: 1.1, r: 3.3, l: 0 },
];
export function createApp({ theme = 'light', view = 'overview' } = {}) {
  const img = 'assets/xratio-icon.png', el = document.createElement('div'); el.className = 'xr'; el.dataset.theme = theme; el.dataset.view = view; el.setAttribute('aria-hidden', 'true');
  const T = seed(), left = x => `${a('Remaining')}: ${x.l ? fmt(x.l) : '0 B'}`;
  const nav = (id, ic, l) => `<span data-nav="${id}">${ico(ic)}${a(l)}</span>`;
  const sim = (on, name, host, ratio, up, down, peers, next) => `<div class="h"><span class="xr-tag ${on ? '' : 'off'}">${a(on ? '●  Running' : '■  Stopped')}</span><div><b>${name}</b><p>${host}</p></div></div><div class="xr-mets"><div data-p="simratio">Ratio${ratio}</div><div>${a('Uploaded')}${up}</div><div>${a('Downloaded')}${down}</div><div>${a('Peers')}<b>${peers[0]} ${a('seeders')}  ·  ${peers[1]} ${a('leechers')}</b></div><div>${a('Next announce')}<b data-r="next">${next}</b></div></div>`;
  el.innerHTML = `<div class="xr-title" data-p="title"><img src="${img}" alt="">XRatio<svg viewBox="0 0 138 30" fill="none" stroke="currentColor"><path d="M18 15h10M64 10h10v10H64zM110 10l10 10M120 10l-10 10"/></svg></div>
  <div class="xr-top" data-p="top"><img src="${img}" alt=""><div><b>XRatio</b><small>${a('LOCAL RATIO CONTROL')}</small></div><i>${a('LOCAL / MONITORING')}</i><div class="xr-pill" data-p="pill"><span class="xr-dot"></span>${f('HTTP/HTTPS active on 127.0.0.1:{0}', 3773)}</div><div class="xr-btn stop">${a('Stop')}</div><div class="xr-btn">${a('Pause')}</div></div>
  <div class="xr-body"><div class="xr-nav" data-p="nav"><h6>${a('Monitoring')}</h6>${nav('overview', 'home', 'Overview')}${nav('interception', 'loop', 'Interception')}<hr><h6>${a('Control')}</h6>${nav('simulation', 'play', 'Simulation')}${nav('activity', 'clock', 'Activity')}<hr><h6>${a('System')}</h6>${nav('', 'gear', 'Settings')}${nav('', 'shield', 'Platform')}<div class="end"><hr><h6>${a('Support')}</h6>${nav('', 'help', 'Guide')}</div></div>
  <div class="xr-main" data-v="overview"><div><h5>${a('Overview')}</h5><p>${a('Current runtime status.')}</p></div><div class="xr-ov"><div class="xr-card" data-p="proxy"><div class="hd"><span class="k">${a('PROXY CHANNEL')}</span><strong>${a('Active')}</strong><p>${a('Local tracker interception · HTTP / HTTPS')}</p><span class="xr-dot"></span></div><div class="two"><div class="xr-m"><div>${a('Tracked torrents')}<p>${a('Announcements observed')}</p></div><strong>19</strong></div><div class="xr-m"><div>${a('Simulations')}<p>${a('Active / configured')}</p></div><strong>1 / 2</strong></div></div><div class="xr-m"><div>${a('Reported upload')}<p>${a('Current session')}</p></div><strong data-r="total">48.0 GB</strong></div></div>
  <div class="xr-card" data-p="modes"><div class="hd"><span class="k">${a('OPERATING MODES')}</span><p style="color:var(--ink);font-weight:700;font-size:14px;margin-top:5px">${a('Two paths, one local control plane.')}</p></div><div class="mode"><b>${a('Interception')}</b><em>${a('LOCAL')}</em><p>${a('Rewrite tracker announces from a real client through the local proxy.')}</p></div><div class="mode"><b>${a('Simulation')}</b><em>${a('CONTROLLED')}</em><p>${a('Run independent .torrent sessions with controlled counters and rates.')}</p></div></div><p class="xr-foot"><span class="xr-dot"></span>${a('Tracker announces only — payloads and peer traffic remain untouched.')}</p></div></div>
  <div class="xr-main" data-v="interception"><div><h5>${a('Interception')}</h5><p>${a('Tracked sessions stay visible here as announcements arrive.')}</p></div><div class="xr-card xr-list" data-p="list"><p>${a('Torrent name · tracker · peers · status · transfer counters · last announce')}</p>${T.map((x, i) => `<div class="xr-row" data-row="${i}"><b>${x.n}</b><p>${f('{0} · {1}/{2} peers · {3} · last {4}', x.t, ...x.p, a('Ready'), `<u data-c="${i}" style="text-decoration:none">${clock(-i * 47 - 8)}</u>`)}</p><div class="xr-cmp"><div class="act"><b>${a('Actual')}</b><span>↓ ${fmt(x.d)}   ↑ <u data-u="${i}">${fmt(x.u)}</u>   ${left(x)}</span></div><div class="rep"><b>${a('Reported')}</b><span>↓ ${fmt(x.d)}   ↑ <u data-s="${i}">${fmt(x.r)}</u>   ${left(x)}</span></div></div></div>`).join('')}</div></div>
  <div class="xr-main" data-v="simulation"><div><h5>${a('Simulation')}</h5><p>${a('Simulation sessions')}</p></div><div class="xr-card" style="align-self:start"><div class="xr-sim">${sim(1, 'blender-5.0-sources.tar.torrent', 'tracker.example.org', '<b>0.400</b>', '<b>↑  4.0 GB  ·  10.0 MB/s</b>', '<b>↓  10.0 GB  ·  0 B/s</b>', [36, 14], clock(1500))}<div style="display:flex;justify-content:space-between;font-size:11px;color:var(--sub)"><span>${f('Downloaded {0} of {1}', '10.0 GB', '10.0 GB')}</span><b style="color:var(--ink)">100.0%</b></div><div class="xr-bar"><i></i></div></div>
  <div class="xr-sim">${sim(0, 'openstreetmap-planet.pbf.torrent', 'tracker.example.net', '<b>1.250</b>', '<b>↑  92.5 GB  ·  0 B/s</b>', '<b>↓  74.0 GB  ·  0 B/s</b>', [121, 8], '—')}</div></div></div>
  <div class="xr-main" data-v="activity"><div><h5>${a('Activity')}</h5><p>${a('A timestamped view of proxy, simulation and configuration events.')}</p></div><div class="xr-card xr-act" data-p="act"></div></div></div>`;
  const q = s => el.querySelector(s), act = q('[data-p=act]');
  const log = (src, title, detail = '') => { const d = document.createElement('div'); d.innerHTML = `<span>${clock()}</span><em>INFO · ${a(src)}</em><span><b>${title}</b>${detail}</span>`; act.append(d); };
  const api = {
    el, T, q, part: n => q(`[data-p="${n}"]`),
    view(v) { if (el.dataset.view !== v || !api.seen) { el.dataset.view = v; api.seen = 1; el.querySelectorAll('[data-nav]').forEach(n => n.dataset.nav === v ? n.setAttribute('aria-current', 'page') : n.removeAttribute('aria-current')); } return api; },
    row(i, on = true) { el.querySelectorAll('.xr-row').forEach((r, k) => r.classList.toggle('on', on && k === i)); return api; },
    reported(i, g) { const n = q(`[data-s="${i}"]`), s = fmt(g); if (n.textContent !== s) n.textContent = s; },
    /* one real-looking announce: the client's counter moves, the reported one follows at x3 */
    announce() { const i = Math.floor(Math.random() * T.length), x = T[i], add = .02 + Math.random() * .12; x.u += add; x.r += add * 3; return { ...x }; },
  };
  api.view(view);
  log('Startup', f('HTTP/HTTPS active on 127.0.0.1:{0}', 3773)); for (const x of T.slice(0, 2)) log('Interception', x.n, `${a('Actual')} ↑ ${fmt(x.u)}, ${a('Reported')} ↑ ${fmt(x.r)}`); log('Simulation', a('Simulation started.'), 'blender-5.0-sources.tar.torrent');
  return api;
}
/* Puts an app inside a box and scales it to the box width */
export function mount(box, app) { box.classList.add('xr-scale'); box.append(app.el); const fit = () => { const s = box.clientWidth / 1280; app.el.style.transform = `scale(${s})`; box.style.height = 830 * s + 'px'; }; new ResizeObserver(fit).observe(box); fit(); return app; }
export const clamp = (v, lo = 0, hi = 1) => Math.min(hi, Math.max(lo, v));
export const lerp = (x, y, t) => x + (y - x) * t;
export const span = (p, x, y) => clamp((p - x) / (y - x));
export const ease = t => t < .5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
export const out = t => 1 - Math.pow(1 - t, 4);
/* Position of a part in window pixels */
export const at = (n, root) => { let x = 0, y = 0, e = n; while (e && e !== root) { x += e.offsetLeft; y += e.offsetTop; e = e.offsetParent; } return [x, y, n.offsetWidth, n.offsetHeight]; };
/* Renders the window at k× its size so that camera zooms stay sharp */
export function sharpen(el, k = 2) { const w = document.createElement('div'); w.className = 'xr-sharp'; w.style.cssText = `position:absolute;left:0;top:0;width:${1280 * k}px;height:${830 * k}px;transform:scale(${1 / k});transform-origin:0 0`; el.replaceWith(w); w.append(el); el.style.zoom = k; return w; }
/* Smoothed 0..1 progress of a tall section with a sticky stage */
export function scrub(section, fn, smooth = 9) { let cur = -1, last = 0; const step = n => { const dt = Math.min(.05, (n - last) / 1000); last = n; const r = section.getBoundingClientRect(); if (r.bottom > -200 && r.top < innerHeight + 200) { const g = clamp(-r.top / Math.max(1, r.height - innerHeight)); if (cur < 0) cur = g; cur += (g - cur) * (1 - Math.exp(-dt * smooth)); if (Math.abs(g - cur) < .0002) cur = g; fn(cur, n); } requestAnimationFrame(step); }; requestAnimationFrame(step); }
