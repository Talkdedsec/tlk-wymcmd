# The optional recorder starts with Windows from the user's folder; it must not outlive the package.
$exe = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Definition) 'wymcmd.exe'
if (Test-Path $exe) {
  $p = Start-Process $exe '--uninstall' -Wait -PassThru
  if ($p.ExitCode) { Write-Warning 'Some wymcmd files could not be removed. Look in %LOCALAPPDATA%\wymcmd2.' }
}
