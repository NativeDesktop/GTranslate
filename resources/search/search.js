const maxUrlLength = 2081;
const searchProviders = [
  { label: 'Google', frame: 'gtranslate-google', endpoint: 'https://www.google.com/search' },
  { label: 'Google Scholar', frame: 'gtranslate-scholar', endpoint: 'https://scholar.google.com/scholar' },
];

function defaultBrowserUrl(frame, href) {
  const provider = searchProviders.find(item => item.frame === frame);
  if (!provider || typeof href !== 'string' || href.length > maxUrlLength) return null;

  let requested;
  try { requested = new URL(href); }
  catch { return null; }
  const destination = new URL(provider.endpoint);
  const query = requested.searchParams.get('q')?.trim();
  if (requested.origin !== destination.origin || requested.pathname !== destination.pathname ||
      requested.username || requested.password || requested.hash || requested.searchParams.size !== 1 || !query) {
    return null;
  }
  destination.searchParams.set('q', query);
  return destination.href.length <= maxUrlLength ? destination.href : null;
}

function mountSearchButtons(providers, urlLimit) {
  if (document.getElementById('gtranslate-search')) return;

  const toolbar = document.createElement('div');
  toolbar.id = 'gtranslate-search';
  toolbar.setAttribute('role', 'group');
  toolbar.setAttribute('aria-label', 'Search translated text');

  const actions = document.createElement('div');
  actions.className = 'gtranslate-search-actions';
  const status = document.createElement('div');
  status.className = 'gtranslate-search-status';
  status.setAttribute('role', 'status');

  function queryText() {
    const source = Array.from(document.querySelectorAll('textarea'))
      .find(field => field.getClientRects().length && !field.disabled && !field.readOnly);
    if (source && source === document.activeElement && source.selectionStart !== source.selectionEnd) {
      const selected = source.value.slice(source.selectionStart, source.selectionEnd).trim();
      if (selected) return selected;
    }
    return document.getSelection()?.toString().trim() || source?.value.trim() || '';
  }

  for (const provider of providers) {
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = provider.label;
    button.setAttribute('aria-label', 'Search on ' + provider.label);
    button.addEventListener('mousedown', event => {
      if (event.button === 0) event.preventDefault();
    });
    button.addEventListener('click', event => {
      if (!event.isTrusted) return;
      status.textContent = '';
      const query = queryText();
      if (!query) {
        status.textContent = 'Select text or enter a search query.';
        return;
      }
      const url = new URL(provider.endpoint);
      url.searchParams.set('q', query);
      if (url.href.length > urlLimit) {
        status.textContent = 'Select a shorter passage to search.';
        return;
      }
      window.open(url.href, provider.frame);
    });
    actions.append(button);
  }
  toolbar.append(actions, status);
  document.body.append(toolbar);
}

module.exports = { defaultBrowserUrl, maxUrlLength, mountSearchButtons, searchProviders };
