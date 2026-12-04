[CmdletBinding()]
param([switch]$InstallHotkey)

$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath $PSScriptRoot).FullName
$outputName = 'Google Translate-win32-x64'
$output = Join-Path $root $outputName
$buildRoot = Join-Path $root 'build'
$stage = Join-Path $buildRoot ([guid]::NewGuid().ToString('N'))
$stagedApp = Join-Path $stage $outputName
$previousApp = Join-Path $stage 'previous-build'
$exeName = 'Google Translate.exe'
$helperName = 'GTranslate Hotkey.exe'
$nativefier = Join-Path $root 'node_modules/nativefier/package.json'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'

if (!(Test-Path -LiteralPath $nativefier -PathType Leaf)) {
    throw 'Run npm install from the GTranslate repository before building.'
}
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The Windows .NET Framework compiler is required to build GTranslate Hotkey.'
}

foreach ($directory in @($root, $buildRoot, $output)) {
    $existing = Get-Item -LiteralPath $directory -ErrorAction SilentlyContinue
    if ($existing -and ($existing.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Build directories must use local paths: $directory"
    }
}
foreach ($path in @($output, $stagedApp, $previousApp)) {
    if (![IO.Path]::GetFullPath($path).StartsWith("$root\", [StringComparison]::OrdinalIgnoreCase)) {
        throw "Build path is outside the repository: $path"
    }
}

New-Item -ItemType Directory -Path $stage -Force | Out-Null
Push-Location -LiteralPath $root
try {
    & node (Join-Path $root 'scripts/package-desktop.js') $stage
    if ($LASTEXITCODE -ne 0) { throw "Desktop packaging exited with code $LASTEXITCODE." }
    if (!(Test-Path -LiteralPath (Join-Path $stagedApp $exeName) -PathType Leaf)) {
        throw "Nativefier did not create $exeName."
    }

    $stagedHelper = Join-Path $stagedApp $helperName
    $source = Get-ChildItem -LiteralPath 'resources/hotkey' -Filter '*.cs' -File
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ '/reference:System.Windows.Forms.dll' `
        '/reference:System.Drawing.dll' "/out:$stagedHelper" '/win32icon:resources/images/icon.ico' @($source.FullName)
    if ($LASTEXITCODE -ne 0) { throw "Hotkey compilation exited with code $LASTEXITCODE." }
} finally {
    Pop-Location
}

$helper = Join-Path $output $helperName
$exe = Join-Path $output $exeName
$runningHelper = @(Get-Process -Name 'GTranslate Hotkey' -ErrorAction SilentlyContinue | Where-Object Path -EQ $helper)
foreach ($process in $runningHelper) {
    Stop-Process -InputObject $process
    if (!$process.WaitForExit(5000)) { throw "Could not stop $helperName before updating the build." }
}

try {
    $runningApp = @(Get-Process -Name 'Google Translate' -ErrorAction SilentlyContinue | Where-Object Path -EQ $exe)
    foreach ($process in $runningApp | Where-Object MainWindowHandle -NE 0) {
        if (!$process.CloseMainWindow()) { throw "Close $exeName before updating the build." }
    }
    foreach ($process in $runningApp) {
        if (!$process.WaitForExit(8000)) { throw "Close $exeName before updating the build." }
    }
    if (Test-Path -LiteralPath $output) { Move-Item -LiteralPath $output -Destination $previousApp }
    Move-Item -LiteralPath $stagedApp -Destination $output
} catch {
    if ((Test-Path -LiteralPath $previousApp) -and !(Test-Path -LiteralPath $output)) {
        Move-Item -LiteralPath $previousApp -Destination $output
    }
    if ($runningHelper.Count -and (Test-Path -LiteralPath $helper -PathType Leaf)) {
        Start-Process -FilePath $helper -WorkingDirectory $output -WindowStyle Hidden
    }
    throw
}

if ($InstallHotkey) {
    $startup = [Environment]::GetFolderPath('Startup')
    if (!$startup) { throw 'Windows did not report a per-user Startup folder.' }
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut((Join-Path $startup 'GTranslate Hotkey.lnk'))
    $shortcut.TargetPath = $helper
    $shortcut.WorkingDirectory = $output
    $shortcut.Description = 'GTranslate clipboard translation shortcut'
    $shortcut.WindowStyle = 7
    $shortcut.Save()
}
if ($InstallHotkey -or $runningHelper.Count) {
    Start-Process -FilePath $helper -WorkingDirectory $output -WindowStyle Hidden
}
Write-Output "Built $exe"
