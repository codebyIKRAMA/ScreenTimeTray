param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = "$fw\csc.exe"
New-Item -ItemType Directory -Force "$root\bin" | Out-Null

if ($Test) {
    & $csc /nologo /codepage:65001 /target:exe "/out:$root\bin\Tests.exe" "$root\src\Core.cs" "$root\tests\Tests.cs"
    if ($LASTEXITCODE -ne 0) { exit 1 }
    & "$root\bin\Tests.exe"
    exit $LASTEXITCODE
}

$refs = 'UIAutomationClient.dll', 'UIAutomationTypes.dll', 'WindowsBase.dll' | ForEach-Object { "/reference:$fw\WPF\$_" }
$sources = Get-ChildItem "$root\src\*.cs" | ForEach-Object { $_.FullName }
$icon = "/win32icon:$root\assets\app.ico"
& $csc /nologo /codepage:65001 /target:winexe /optimize+ $icon "/out:$root\bin\ScreenTimeTray.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll $refs $sources
if ($LASTEXITCODE -ne 0) { exit 1 }
"Built $root\bin\ScreenTimeTray.exe"

# The installer carries the app inside itself, so there is one file to share.
& $csc /nologo /codepage:65001 /target:winexe /optimize+ $icon "/out:$root\bin\ScreenTimeSetup.exe" /reference:System.Windows.Forms.dll "/resource:$root\bin\ScreenTimeTray.exe,ScreenTimeTray.exe" "$root\installer\Setup.cs"
if ($LASTEXITCODE -ne 0) { exit 1 }
"Built $root\bin\ScreenTimeSetup.exe"
