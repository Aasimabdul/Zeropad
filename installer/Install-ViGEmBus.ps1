# ZeroPad optional virtual gamepad driver bootstrap.
# Downloads the pinned official release and verifies hash plus Authenticode before execution.
$ErrorActionPreference = 'Stop'
$driverServiceKey = 'HKLM:\SYSTEM\CurrentControlSet\Services\ViGEmBus'
if (Test-Path $driverServiceKey) { Write-Host 'ViGEmBus is already installed; skipping.'; exit 0 }
$downloadUrl = 'https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe'
$expectedSha256 = '89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A'
$tempInstaller = Join-Path $env:TEMP 'ZeroPad-ViGEmBus-1.22.0-Setup.exe'
try {
  Invoke-WebRequest -Uri $downloadUrl -OutFile $tempInstaller -UseBasicParsing
  $actualSha256 = (Get-FileHash -LiteralPath $tempInstaller -Algorithm SHA256).Hash
  if ($actualSha256 -ne $expectedSha256) { throw 'SHA-256 mismatch; installer will not be run.' }
  $signature = Get-AuthenticodeSignature -FilePath $tempInstaller
  if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Nefarius') { throw 'Valid Nefarius Authenticode signature not found; installer will not be run.' }
  $process = Start-Process -FilePath $tempInstaller -ArgumentList '/passive' -Wait -PassThru
  if ($process.ExitCode -notin @(0, 3010)) { throw ('ViGEmBus installer failed with exit code {0}.' -f $process.ExitCode) }
  if ($process.ExitCode -eq 3010) { Write-Warning 'Driver installed; Windows reports a restart may be required.' }
  exit 0
} catch {
  Write-Error $_
  Add-Type -AssemblyName System.Windows.Forms
  [System.Windows.Forms.MessageBox]::Show(('ZeroPad could not install the virtual gamepad driver: {0}`r`n`r`nInstall later from the official release page: https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0' -f $_.Exception.Message), 'ZeroPad - Driver setup failed') | Out-Null
  exit 1
}