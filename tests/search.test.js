const assert = require('node:assert/strict');
const test = require('node:test');
const { defaultBrowserUrl } = require('../resources/search/search.js');

test('Google and Scholar preserve the query and use their own search pages', () => {
  const query = 'metode A & B + 研究';
  const google = new URL('https://www.google.com/search');
  const scholar = new URL('https://scholar.google.com/scholar');
  google.searchParams.set('q', query);
  scholar.searchParams.set('q', query);
  assert.equal(defaultBrowserUrl('gtranslate-google', google.href), google.href);
  assert.equal(defaultBrowserUrl('gtranslate-scholar', scholar.href), scholar.href);
});

test('only declared searches with a nonempty query can open externally', () => {
  assert.equal(defaultBrowserUrl('gtranslate-google', 'https://www.google.com/search?q=+'), null);
  assert.equal(defaultBrowserUrl('gtranslate-scholar', 'https://www.google.com/search?q=halo'), null);
  assert.equal(defaultBrowserUrl('gtranslate-google', 'https://www.google.com.evil.invalid/search?q=halo'), null);
  assert.equal(defaultBrowserUrl('gtranslate-google', 'https://www.google.com/search?q=halo&other=1'), null);
  assert.equal(defaultBrowserUrl('gtranslate-google', 'https://www.google.com/search?q=' + 'x'.repeat(2081)), null);
  assert.equal(defaultBrowserUrl('another-window', 'https://www.google.com/search?q=halo'), null);
});
