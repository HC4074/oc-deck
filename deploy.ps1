# Builds, closes a running copy (and its sensor worker), copies OC-deck.exe + MW4 + tools to the target folder, launches it.
param([string]$Target = (Join-Path ([Environment]::GetFolderPath('Desktop')) 'OC deck custom'))
$w = $PSScriptRoot
& "$w\build.ps1"
if ($LASTEXITCODE -ne 0) { "BUILD FAILED"; exit 1 }
Get-Process OC-deck -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | ForEach-Object { $_.CloseMainWindow() | Out-Null }
$t = 0; while ((Get-Process OC-deck -ErrorAction SilentlyContinue) -and $t -lt 30) { Start-Sleep 1; $t++ }
New-Item -ItemType Directory -Force $Target | Out-Null
Copy-Item "$w\bin\OC-deck.exe" (Join-Path $Target 'OC-deck.exe') -Force
foreach ($dir in 'MW4', 'tools') { Copy-Item "$w\$dir" $Target -Recurse -Force }
"deployed to $Target"
Start-Process (Join-Path $Target 'OC-deck.exe')
