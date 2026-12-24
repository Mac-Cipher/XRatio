/* Picks the language before first paint. English lives in the pages; the others are loaded from site/lang/. */
(() => {
  const root = document.documentElement, known = ['en', 'fr', 'es', 'de'];
  let lang = 'en';
  try {
    const asked = new URLSearchParams(location.search).get('lang');
    if (known.includes(asked)) localStorage.setItem('xratio-language', asked);
    lang = asked || localStorage.getItem('xratio-language') || 'en';
  } catch {}
  if (!known.includes(lang)) lang = 'en';
  root.lang = lang;
  if (lang === 'en') return;
  root.classList.add('wait');
  document.write(`<script src="site/lang/${lang}.js"><\/script>`);
})();
