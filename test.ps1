# Otomatik testler. -Gercek: gerçek pencereler açar ve geçici iki zamanlanmış görev kurup siler.
param([switch]$Gercek)
$ErrorActionPreference = 'Stop'
$k = Join-Path $PSScriptRoot 'kaynak'
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$exe = Join-Path ([IO.Path]::GetTempPath()) "wymcmd-test-$PID.exe"
& "$net\csc.exe" /nologo /codepage:65001 /platform:x64 /target:exe /main:Wymcmd.Testler "/lib:$net\WPF" "/out:$exe" `
  /r:System.Management.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.Core.dll /r:System.Xml.Linq.dll `
  /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll "$k\*.cs" "$k\konsol\Konsol.cs" "$PSScriptRoot\testler\*.cs"
if ($LASTEXITCODE) { throw 'Testler derlenemedi' }
$arg = @($k); if ($Gercek) { $arg += '--gercek' }
& $exe @arg
$kod = $LASTEXITCODE
Remove-Item $exe
if ($kod) { throw 'Test kaldı' }
