param(
  [Parameter(Mandatory=$true)][string]$Url,
  [Parameter(Mandatory=$true)][string]$Out
)
$ProgressPreference = 'SilentlyContinue'
try {
  Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $Out -TimeoutSec 120
  if (Test-Path $Out) { exit 0 }
} catch { }
try {
  (New-Object System.Net.WebClient).DownloadFile($Url, $Out)
  if (Test-Path $Out) { exit 0 }
} catch { }
exit 1
