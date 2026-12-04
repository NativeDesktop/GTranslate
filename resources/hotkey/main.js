const net = require('node:net');
const { setTimeout: sleep } = require('node:timers/promises');
const { app, BrowserWindow, dialog, shell } = require('electron');
const { defaultBrowserUrl, maxUrlLength, mountSearchButtons, searchProviders } = require('./gtranslate-search.js');

const translateOrigin = 'https://translate.google.com';
const maxTextLength = 5000;
let latestRequest = 0;

const searchButtonsScript = '(' + mountSearchButtons.toString() + ')(' +
  JSON.stringify(searchProviders) + ', ' + maxUrlLength + ')';

app.on('web-contents-created', (_event, contents) => {
  if (contents.getType() !== 'window') return;

  contents.on('dom-ready', () => {
    if (!contents.getURL().startsWith(translateOrigin + '/')) return;
    contents.executeJavaScriptInIsolatedWorld(1001, [{ code: searchButtonsScript }]).catch(() => {});
  });

  contents.setWindowOpenHandler(({ frameName, url }) => {
    if (!searchProviders.some(provider => provider.frame === frameName)) return { action: 'allow' };
    if (contents.getURL().startsWith(translateOrigin + '/')) {
      const destination = defaultBrowserUrl(frameName, url);
      if (destination) {
        shell.openExternal(destination).catch(() => {
          dialog.showErrorBox('GTranslate', 'Could not open the default browser.');
        });
      }
    }
    return { action: 'deny' };
  });
});

// Keep Nativefier's window creation and single-instance handling.
require('./main.js');

function getToken(args) {
  for (const arg of args) {
    const match = /^--gtranslate-pipe=([a-f0-9]{32})$/.exec(arg);
    if (match) return match[1];
  }
}

function readSelection(token) {
  return new Promise((resolve, reject) => {
    const pipe = net.createConnection('\\\\.\\pipe\\NativeDesktop.GTranslate.' + token);
    let text = '';
    pipe.setEncoding('utf8');
    pipe.setTimeout(5000, () => pipe.destroy(new Error('Selection transfer timed out')));
    pipe.on('data', chunk => {
      text += chunk;
      if (text.length > maxTextLength) pipe.destroy(new Error('Selection exceeds the text limit'));
    });
    pipe.on('end', () => resolve(text));
    pipe.on('error', reject);
  });
}

function fillSource(text) {
  if (location.origin !== 'https://translate.google.com') return false;
  const source = Array.from(document.querySelectorAll('textarea'))
    .find(field => field.getClientRects().length && !field.disabled && !field.readOnly);
  if (!source) return false;

  source.focus();
  const value = Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value');
  value.set.call(source, text);
  source.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertReplacementText', data: text }));
  return true;
}

function translatePage(currentUrl) {
  const current = currentUrl && new URL(currentUrl);
  if (current && current.origin === translateOrigin && current.pathname === '/') {
    const mode = current.searchParams.get('op');
    if (!mode || mode === 'translate') return null;
  }
  if (!current) return null;

  const url = new URL('/', translateOrigin);
  if (current.origin === translateOrigin) {
    for (const language of ['sl', 'tl']) {
      if (current.searchParams.has(language)) url.searchParams.set(language, current.searchParams.get(language));
    }
  }
  url.searchParams.set('op', 'translate');
  return url.href;
}

async function translateSelection(args) {
  const token = getToken(args);
  if (!token) return;
  const request = ++latestRequest;
  const text = await readSelection(token);
  if (!text.trim() || request !== latestRequest) return;

  const windows = BrowserWindow.getAllWindows();
  const window = windows.find(candidate =>
    candidate.webContents.getURL().startsWith(translateOrigin + '/')) || windows[0];
  if (!window) return;
  if (window.isMinimized()) window.restore();
  window.show();
  window.focus();

  const contents = window.webContents;
  const deadline = Date.now() + 12000;
  const input = '(' + fillSource.toString() + ')(' + JSON.stringify(text) + ')';
  let navigated = false;
  while (!window.isDestroyed() && request === latestRequest && Date.now() < deadline) {
    if (contents.isLoadingMainFrame()) {
      await sleep(150);
      continue;
    }
    const url = translatePage(contents.getURL());
    if (url && !navigated) {
      navigated = true;
      await contents.loadURL(url);
    } else if (contents.getURL().startsWith(translateOrigin + '/')) {
      if (await contents.executeJavaScript(input, true)) return;
    }
    await sleep(150);
  }
}

function handle(args) {
  if (process.platform !== 'win32') return;
  translateSelection(args).catch(() => {
    // Leave the window available for manual input if the page or transfer fails.
  });
}

app.whenReady().then(() => handle(process.argv));
app.on('second-instance', (_event, args) => handle(args));
