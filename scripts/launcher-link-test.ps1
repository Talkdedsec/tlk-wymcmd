# Starts the console launcher the way winget and Scoop do: through a link named wymcmd.exe in
# another folder. Before 0.4.3 the launcher took the link for the tool and started itself until
# the machine ran out of processes. cmd.exe stands in for the tool, so only the launcher is tested.
param([Parameter(Mandatory)][string]$Launcher)

$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) "wymcmd-link-$PID"
$pkg = New-Item -ItemType Directory -Force (Join-Path $root 'pkg')
$links = New-Item -ItemType Directory -Force (Join-Path $root 'links')
Copy-Item $Launcher (Join-Path $pkg 'wymcmd.com')
Copy-Item "$env:WINDIR\System32\cmd.exe" (Join-Path $pkg 'wymcmd.exe')
$link = Join-Path $links 'wymcmd.exe'
New-Item -ItemType SymbolicLink -Path $link -Target (Join-Path $pkg 'wymcmd.com') | Out-Null
$out = Join-Path $root 'out.txt'

try {
    $p = Start-Process $link -ArgumentList '/c', 'echo through-link& exit 7' `
        -RedirectStandardOutput $out -NoNewWindow -PassThru
    $null = $p.Handle
    if (-not $p.WaitForExit(15000)) {
        Remove-Item $link -Force   # stops a loop from starting more copies
        taskkill /T /F /PID $p.Id 2>&1 | Out-Null   # most of the chain has already exited
        throw 'the launcher did not finish when started through a link'
    }
    if ($p.ExitCode -ne 7) { throw "exit code $($p.ExitCode) came back instead of 7" }
    if ((Get-Content $out -Raw) -notmatch 'through-link') { throw 'the output did not reach the redirection' }
    Write-Host 'launcher through a link: ok'
}
finally {
    Remove-Item $root -Recurse -Force -ErrorAction SilentlyContinue
}
