param([string]$Cikti = "$PSScriptRoot\wymcmd.exe")
$ErrorActionPreference = 'Stop'
$k = Join-Path $PSScriptRoot 'kaynak'
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$gecici = Join-Path ([IO.Path]::GetTempPath()) "wymcmd-nobetci-$PID.exe"
& "$net\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe "/out:$gecici" "/win32icon:$k\ikon.ico" "/win32manifest:$k\app.manifest" `
  /r:System.Management.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.Core.dll `
  "$k\nobetci\Nobetci.cs" "$k\Izleyici.cs" "$k\Cozucu.cs" "$k\Denetim.cs" "$k\Adaylar.cs" "$k\Kontrol.cs" "$k\Kayit.cs" "$k\Gunluk.cs" "$k\Dil.cs"
if ($LASTEXITCODE) { throw 'Nöbetçi derlenemedi' }
& "$net\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe "/lib:$net\WPF" `
  "/out:$Cikti" "/win32icon:$k\ikon.ico" "/win32manifest:$k\app.manifest" `
  /r:System.Management.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.Core.dll /r:System.Xml.Linq.dll `
  /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll `
  "/res:$k\Stil.xaml,Stil.xaml" "/res:$k\Ana.xaml,Ana.xaml" "/res:$k\Bildirim.xaml,Bildirim.xaml" "/res:$k\logo.png,logo.png" "/res:$gecici,nobetci.exe" "$k\*.cs"
$hata = $LASTEXITCODE
Remove-Item $gecici
if ($hata) { throw 'Derleme hatası' }
$cli = Join-Path (Split-Path ([IO.Path]::GetFullPath($Cikti))) 'wymcmd-cli.exe'
& "$net\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:exe "/out:$cli" "/win32icon:$k\ikon.ico" "/win32manifest:$k\app.manifest" `
  /r:System.Management.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.Core.dll /r:System.Xml.Linq.dll `
  "$k\konsol\*.cs" "$k\Izler.cs" "$k\Yazim.cs" "$k\Disa.cs" "$k\Izleyici.cs" "$k\Cozucu.cs" "$k\Denetim.cs" "$k\Adaylar.cs" "$k\Kontrol.cs" "$k\Kayit.cs" "$k\Gunluk.cs" "$k\Dil.cs"
if ($LASTEXITCODE) { throw 'Komut satırı sürümü derlenemedi' }
"Tamam: $Cikti, $cli"
