# GTranslate-desktop
Desktop version of Google Translate

This app is made by using nativefier, npm and ElectronJS

If you want to know details about current release you can take a look at our [Change Log](./CHANGELOG.md)

![GTranslate on Windows with Google and Google Scholar search buttons](./resources/images/gtranslate-search.png)

## Build and run from a terminal

Install Git and Node.js with npm. Clone this repository using the URL in GitHub's **Code** menu, then run the commands below from the checkout. GTranslate needs internet access to open Google Translate.

### Windows

Use PowerShell on Windows x64. The build uses the Windows .NET Framework compiler for the shortcut companion.

```powershell
npm install
.\build.ps1 -InstallHotkey
Start-Process '.\Google Translate-win32-x64\Google Translate.exe'
```

Use `.\build.ps1` by itself for a portable build. `-InstallHotkey` starts the companion and adds it to your Windows Startup folder.

### macOS

Use a native x64 Node.js installation on Intel Macs or an arm64 installation on Apple silicon.

```sh
bash build.sh
open "build/desktop/Google Translate-darwin-$(node -p 'process.arch')/Google Translate.app"
```

### Linux

Use an x64 or arm64 Node.js installation and run these commands from a graphical desktop session.

```sh
bash build.sh
"./build/desktop/GoogleTranslate-linux-$(node -p 'process.arch')/GoogleTranslate"
```

On macOS and Linux, `bash build.sh build/desktop-next` builds into a new directory. Use that directory in the launch command to run the new copy.

## Translate selected text on Windows

Select text in another application. Hold `Ctrl+Shift`, tap `C` twice within 650 ms, then release the keys. GTranslate opens and translates up to 5,000 characters using the languages selected in Google Translate. The companion tries `Ctrl+Insert` first and falls back to a single `Ctrl+C` if the clipboard stays unchanged. It passes the copied text to GTranslate on your computer, and Google Translate processes the translation online.

`-InstallHotkey` starts the companion now and at each Windows sign-in. Its **GTranslate Hotkey** tray menu lets you pause it or switch to `Ctrl+Shift+F9` twice. Windows reserves the selected combination while the companion is enabled. To remove startup launch, exit the companion and remove the **GTranslate Hotkey** shortcut from your Windows Startup folder.

## Search from GTranslate

The **Google** and **Google Scholar** buttons search the selected text or, when nothing is selected, the text in the source field. Results open in your default browser. The search buttons are available on Windows, macOS, and Linux.

![Windows demo showing selected text translated with the hotkey, then searched in Google and Google Scholar](./resources/images/gtranslate-windows-demo.gif)

## Checks

Run `npm test` to check search URL routing.

## Packaging
You can make setup file with Inno-setup script provided.
To execute it, you can use:

```
sh node_modules/.bin/innosetup-compiler resources/scripts/installer.iss
```

Enjoy :smile:

Feel free to contribute.

License: [MIT](./LICENSE)
