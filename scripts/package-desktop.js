const { execFileSync } = require('node:child_process');
const fs = require('node:fs/promises');
const path = require('node:path');
const { buildNativefierApp } = require('nativefier');

const root = path.resolve(__dirname, '..');
const name = 'Google Translate';
const platform = process.platform;
const arch = platform === 'win32' ? 'x64' : process.arch;
const out = process.argv[2] ? path.resolve(process.argv[2]) : path.join(root, 'build', 'desktop');

async function packageDesktop() {
  if (!['win32', 'darwin', 'linux'].includes(platform) || !['x64', 'arm64'].includes(arch)) {
    throw new Error('Build on Windows, macOS, or Linux using an x64 or arm64 Node.js installation.');
  }
  await fs.mkdir(out, { recursive: true });
  const app = await buildNativefierApp({
    name,
    targetUrl: 'https://translate.google.com',
    out,
    platform,
    arch,
    electronVersion: '43.0.0',
    honest: true,
    singleInstance: true,
    inject: [path.join(root, 'resources', 'styles', 'custom.css')],
    icon: path.join(root, 'resources', 'images', platform === 'win32' ? 'icon.ico' : 'icon.png'),
  });
  if (!app) throw new Error('A build already exists. Pass a new output directory to build another copy.');

  const bundle = path.join(app, name + '.app');
  const appResources = platform === 'darwin'
    ? path.join(bundle, 'Contents', 'Resources', 'app')
    : path.join(app, 'resources', 'app');
  const manifestPath = path.join(appResources, 'package.json');
  const manifest = JSON.parse(await fs.readFile(manifestPath, 'utf8'));
  if (manifest.main !== 'lib/main.js') throw new Error('Unexpected Nativefier entry point: ' + manifest.main);

  await Promise.all([
    fs.copyFile(path.join(root, 'resources', 'hotkey', 'main.js'), path.join(appResources, 'lib', 'gtranslate-hotkey.js')),
    fs.copyFile(path.join(root, 'resources', 'search', 'search.js'), path.join(appResources, 'lib', 'gtranslate-search.js')),
  ]);
  manifest.main = 'lib/gtranslate-hotkey.js';
  await fs.writeFile(manifestPath, JSON.stringify(manifest, null, 2) + '\n');

  if (platform === 'darwin') {
    // Seal the local app again after adding the wrapper files.
    execFileSync('codesign', ['--force', '--deep', '--sign', '-', bundle], { stdio: 'inherit' });
  }
}

packageDesktop().catch(error => {
  console.error(error.message);
  process.exitCode = 1;
});
