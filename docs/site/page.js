/* Shared by every page: translation, language select, menu, download links. */
(() => {
  const root = document.documentElement, words = window.XRatioWords || { page: {}, app: {} }, lang = root.lang;
  const clean = s => s.replace(/\s+/g, ' ').trim();
  const missing = new Set();
  const tr = s => { const v = words.page[s]; if (v == null && lang !== 'en') missing.add(s); return v ?? s; };
  window.XRatio = { lang, tr, app: s => words.app[s] ?? s, missing,
    num: (n, d = 2) => n.toLocaleString(lang, { minimumFractionDigits: d, maximumFractionDigits: d, useGrouping: false }),
    GB: lang === 'fr' ? 'Go' : 'GB', MB: lang === 'fr' ? 'Mo' : 'MB' };
  if (lang !== 'en') {
    document.querySelectorAll('[data-t]').forEach(e => { e.innerHTML = tr(clean(e.innerHTML)); });
    document.querySelectorAll('[data-t-aria]').forEach(e => e.setAttribute('aria-label', tr(e.getAttribute('aria-label'))));
    document.title = tr(document.title);
    for (const m of document.querySelectorAll('meta[name=description],meta[property="og:title"],meta[property="og:description"]')) m.content = tr(m.content);
  }
  root.classList.remove('wait');

  const select = document.querySelector('.lang'); select.value = lang;
  select.addEventListener('change', () => { try { localStorage.setItem('xratio-language', select.value); } catch {} const u = new URL(location.href); u.searchParams.delete('lang'); let kept; try { kept = localStorage.getItem('xratio-language'); } catch {} if (kept !== select.value) u.searchParams.set('lang', select.value); u.href === location.href ? location.reload() : location.replace(u); });
  const menu = document.querySelector('.menu');
  const shut = () => menu.removeAttribute('open');
  menu.querySelectorAll('a').forEach(a => a.addEventListener('click', shut));
  document.addEventListener('click', e => { if (!menu.contains(e.target)) shut(); });
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && menu.open) { shut(); menu.firstElementChild.focus(); } });

  /* Visitors on Linux get the Linux button first */
  const linux = /Linux/.test(navigator.userAgent) && !/Android/.test(navigator.userAgent);
  window.XRatio.linux = linux;
  if (linux) document.querySelectorAll('.cta').forEach(c => { const a = c.querySelector('[data-dl=windows]'), b = c.querySelector('[data-dl=linux]'); if (a && b) { [a.className, b.className] = [b.className, a.className]; c.prepend(b); } });
  /* The Linux archive carries its version in its name, so ask GitHub for the current one. Without an answer the links open the release page. */
  const show = r => { document.querySelectorAll('[data-dl=linux]').forEach(a => { a.href = r.linux; }); const v = document.querySelector('#ver'); if (v) v.textContent = `Version ${r.v}. `; };
  const ask = async () => {
    try { const old = sessionStorage.getItem('xratio-release'); if (old) return show(JSON.parse(old)); } catch {}
    try { const j = await (await fetch('https://api.github.com/repos/Mac-Cipher/XRatio/releases/latest', { signal: AbortSignal.timeout(6000) })).json(), a = j.assets.find(x => /linux-x64\.tar\.gz$/.test(x.name)); if (!a || !a.browser_download_url.startsWith('https://github.com/Mac-Cipher/XRatio/')) return; const r = { v: j.tag_name.replace(/^v/, ''), linux: a.browser_download_url }; show(r); try { sessionStorage.setItem('xratio-release', JSON.stringify(r)); } catch {} } catch {}
  };
  if (document.querySelector('[data-dl=linux]')) ask();
})();
