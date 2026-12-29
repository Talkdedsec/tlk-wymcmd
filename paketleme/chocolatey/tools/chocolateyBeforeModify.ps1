# Runs before an upgrade and before an uninstall: an open wymcmd.exe would lock its own file.
$exe = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Definition) 'wymcmd.exe'
if (Test-Path $exe) {
  Start-Process $exe '--kapat' -Wait
  for ($i = 0; $i -lt 50 -and (Get-Process wymcmd -ErrorAction SilentlyContinue | Where-Object Path -eq $exe); $i++) { Start-Sleep -Milliseconds 200 }
}
