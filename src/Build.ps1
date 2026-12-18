# Build offline, exclusively from the listed .cs and eight unmodified PNG resources.
# Paths are relative to this checkout. No network, admin rights or NuGet feeds required.
param([switch]$TestsOnly)
Set-StrictMode -Version 2
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $root 'build'
$null = New-Item -Path $stage -Force -ItemType Directory
$out = Join-Path $stage '颜书齐桌宠.exe'
$runtime=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if(-not (Test-Path -LiteralPath $runtime)){$runtime=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'}
$csc=Join-Path $runtime 'csc.exe'
$verification=Get-AuthenticodeSignature -FilePath $csc
if($verification.Status -ne 'Valid' -or $verification.SignerCertificate.Subject -notmatch 'Microsoft') { throw 'System compiler signature validation failed.' }
$base=@('/nologo','/utf8output','/codepage:65001','/optimize+','/platform:anycpu','/warn:4','/warnaserror+','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xaml.dll')
foreach($name in @('WindowsBase','PresentationCore','PresentationFramework')) {
    $base+="/r:$runtime\WPF\$name.dll"
}
if($TestsOnly) {
    if (-not (Test-Path -LiteralPath $out)) {throw 'First build the application with .\src\Build.ps1'}
    $suite=Join-Path $stage 'YanShuqi.WpfTests.exe'
    & $csc @base /target:exe "/r:$out" "/out:$suite" (Join-Path $PSScriptRoot 'Tests.cs')
    if($LASTEXITCODE -ne 0){throw 'Test build failed'}
    Get-FileHash -LiteralPath $suite
} else {
    $manifest=Join-Path $PSScriptRoot 'app.manifest'
    $icon=Join-Path $root 'src\assets\head.ico'
    $sources=@('Program.cs','Art.cs','Companion.cs','PetWindow.cs','Menu.cs','Options.cs') | ForEach-Object {Join-Path $PSScriptRoot $_}
    $sources+=Join-Path $PSScriptRoot 'Motion.cs'
    $assets=[ordered]@{
      'red.png'='dot\red\YanShuqi-v2.png'
      'relaxed.png'='dot\relaxed\YanShuqi-Relaxed-v2.png'
      'shihu.png'='dot\shihu\YanShuqi-Shihu-v2.png'
      'pickup-red.png'='src\assets\pickup-red.png'
      'pickup-relaxed.png'='src\assets\pickup-relaxed.png'
      'pickup-shihu.png'='src\assets\pickup-shihu.png'
      'clicks.png'='src\assets\clicks.png'
      'transfer.png'='src\assets\transfer.png'
    }
    foreach($name in $assets.Keys) {
        $file=Join-Path $root $assets[$name]
        if(-not (Test-Path -LiteralPath $file -PathType Leaf)){ throw "Missing $name. Check the source archive." }
        $base+="/resource:$file,$name"
    }
    & $csc @base /target:winexe "/win32manifest:$manifest" "/win32icon:$icon" "/out:$out" @sources
    if($LASTEXITCODE -ne 0){throw 'Application build failed'}
    Get-FileHash -LiteralPath $out
    Get-Item -LiteralPath $out | Select-Object Name,Length,@{Name='Version';Expression={$_.VersionInfo.FileVersion}}
}
