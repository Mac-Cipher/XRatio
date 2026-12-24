const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const docs = path.join(__dirname, '..', 'docs');
const read = file => fs.readFileSync(path.join(docs, file), 'utf8');
const pages = ['index.html', 'documentation.html'];
const clean = text => text.replace(/\s+/g, ' ').trim();
const words = language => {
  const context = { window: {} };
  vm.runInNewContext(read(`site/lang/${language}.js`), context);
  return context.window.XRatioWords;
};

/* Everything a visitor can read: marked elements, labels, titles and the strings of home.js */
function texts() {
  const found = new Set();
  for (const page of pages) {
    const html = read(page);
    for (const [, , text] of html.matchAll(/<([a-z0-9]+)\b[^>]*\bdata-t(?=[\s>])[^>]*>([\s\S]*?)<\/\1>/g)) found.add(clean(text));
    for (const [tag] of html.matchAll(/<[a-z]+\b[^>]*\bdata-t-aria\b[^>]*>/g)) found.add(tag.match(/aria-label="([^"]*)"/)[1]);
    found.add(html.match(/<title>(.*?)<\/title>/)[1]);
    for (const [, text] of html.matchAll(/<meta (?:name="description"|property="og:(?:title|description)") content="([^"]*)"/g)) found.add(text);
  }
  for (const [, text] of read('site/home.js').matchAll(/\b(?:tr|say)\('([^']*)'/g)) found.add(text);
  return [...found];
}

for (const language of ['fr', 'es', 'de']) {
  test(`every text of the site exists in ${language}`, () => {
    const { page, app } = words(language);
    assert.deepEqual(texts().filter(text => !page[text]), []);
    for (const [, text] of read('site/app.js').matchAll(/\b[af]\('([^']*)'/g)) assert.ok(app[text], text);
    for (const [from, to] of [...Object.entries(page), ...Object.entries(app)]) {
      assert.deepEqual((to.match(/\{\d\}|<\/?[a-z]+/g) || []).sort(), (from.match(/\{\d\}|<\/?[a-z]+/g) || []).sort(), from);
    }
  });
}
test('local links, files and anchors of the pages exist', () => {
  for (const page of pages) {
    for (const [, link] of read(page).matchAll(/(?:href|src)="(?!https?:|data:|mailto:)([^"]+)"/g)) {
      const [file, anchor] = link.split('#');
      assert.ok(fs.existsSync(path.join(docs, file || page)), `${page}: ${link}`);
      if (anchor) assert.match(read(file || page), new RegExp(`id="${anchor}"`), `${page}: ${link}`);
    }
  }
});
