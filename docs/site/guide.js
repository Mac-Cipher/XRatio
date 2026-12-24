/* Marks the section being read in the table of contents */
(() => {
  const links = [...document.querySelectorAll('.toc a')], parts = links.map(a => document.querySelector(a.hash));
  const mark = () => { const end = innerHeight + scrollY >= document.documentElement.scrollHeight - 4, i = end ? parts.length - 1 : Math.max(0, parts.findLastIndex(p => p.getBoundingClientRect().top < innerHeight * .35)); links.forEach((a, k) => k === i ? a.setAttribute('aria-current', 'true') : a.removeAttribute('aria-current')); };
  addEventListener('scroll', mark, { passive: true }); mark();
})();
