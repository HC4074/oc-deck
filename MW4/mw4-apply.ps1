# OC deck - MW4 preset
#  1. Installs the MW4 game config (s.1.0.cod26.txt) into the Call of Duty players folder
#  2. Opens NVIDIA Profile Inspector with the MW4 profile (.nip) to import
#  3. Turns OFF Resizable BAR and Above 4G Decoding in the BIOS via SCEWIN
#     (setting names differ per motherboard, so they are matched by pattern)
# Everything it replaces is backed up to .\backups\<date-time>\ first.
#
#   -DryRun              show what would change, write nothing
#   -TestExport <file>   only run the BIOS matching against a saved SCEWIN export (no admin, writes nothing)

param([switch]$DryRun, [string]$TestExport)
if ($TestExport) { $DryRun = $true }

$ErrorActionPreference = 'Stop'
$here    = Split-Path -Parent $MyInvocation.MyCommand.Path
$tools   = Join-Path $here 'tools'
$scewin  = Join-Path $tools 'SCEWIN\SCEWIN_64.exe'
$npi     = Join-Path $tools 'nvidiaProfileInspector\nvidiaProfileInspector.exe'
$config  = Join-Path $here 's.1.0.cod26.txt'
$nip     = Join-Path $here 'mw4-profile.nip'
$players = Join-Path $env:LOCALAPPDATA 'Activision\Call of Duty\players'

# ---- elevate -------------------------------------------------------------
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $TestExport) {
    $argList = '-NoProfile -ExecutionPolicy Bypass -File "{0}"' -f $PSCommandPath
    if ($DryRun) { $argList += ' -DryRun' }
    Start-Process powershell.exe -ArgumentList $argList -Verb RunAs
    exit
}

$Host.UI.RawUI.WindowTitle = 'OC deck - MW4 preset'

# Turn off QuickEdit for this window: a stray click would otherwise pause the script ("Select" in the title)
try {
    Add-Type -Namespace OcDeck -Name Con -MemberDefinition @'
[DllImport("kernel32.dll")] public static extern IntPtr GetStdHandle(int h);
[DllImport("kernel32.dll")] public static extern bool GetConsoleMode(IntPtr h, out uint m);
[DllImport("kernel32.dll")] public static extern bool SetConsoleMode(IntPtr h, uint m);
'@
    $hIn = [OcDeck.Con]::GetStdHandle(-10); $mode = 0
    if ([OcDeck.Con]::GetConsoleMode($hIn, [ref]$mode)) { [void][OcDeck.Con]::SetConsoleMode($hIn, (($mode -band (-bnot 0x40)) -bor 0x80)) }
} catch { }
$stamp  = Get-Date -Format 'yyyy-MM-dd_HHmmss'
$backup = if ($TestExport) { Join-Path $env:TEMP ("ocdeck-mw4-test-" + $stamp) } else { Join-Path $here ("backups\" + $stamp) }
New-Item -ItemType Directory -Force $backup | Out-Null

function Step($n, $text) { Write-Host ''; Write-Host ("[$n/3] " + $text) -ForegroundColor Cyan }
function Ok($text)   { Write-Host ("  OK    " + $text) -ForegroundColor Green }
function Info($text) { Write-Host ("        " + $text) -ForegroundColor Gray }
function Warn($text) { Write-Host ("  !     " + $text) -ForegroundColor Yellow }
function Fail($text) { Write-Host ("  FAIL  " + $text) -ForegroundColor Red }

Write-Host 'OC deck  -  MW4 preset' -ForegroundColor White
if ($DryRun) { Warn 'DRY RUN: nothing will be written.' }
Info ("Backups: " + $backup)

$results = @{}

# ---- 1. game config ---------------------------------------------------------
Step 1 'Call of Duty config'
if ($TestExport) { Info 'Skipped in test mode.'; $results['config'] = $true } else {
try {
    if (-not (Test-Path $config)) { throw "Bundled config missing: $config" }
    if (-not (Test-Path $players)) {
        if ($DryRun) { Info "Would create $players" } else { New-Item -ItemType Directory -Force $players | Out-Null }
    }
    $target = Join-Path $players 's.1.0.cod26.txt'
    if (Test-Path $target) {
        Copy-Item $target (Join-Path $backup 's.1.0.cod26.txt') -Force
        Info 'Backed up current config.'
    }
    if ($DryRun) { Info "Would copy config to $target" }
    else {
        if (Test-Path $target) { (Get-Item $target).IsReadOnly = $false }
        Copy-Item $config $target -Force
        Ok "Installed $target"
    }
    $results['config'] = $true
} catch { Fail $_.Exception.Message; $results['config'] = $false }
}

# ---- 2. NVIDIA profile ------------------------------------------------------
Step 2 'NVIDIA Profile Inspector'
if ($TestExport) { Info 'Skipped in test mode.'; $results['nvidia'] = $true } else {
try {
    if (-not (Test-Path $npi)) { throw "Profile Inspector missing: $npi" }
    if (-not (Test-Path $nip)) { throw "MW4 profile missing: $nip" }
    if ($DryRun) { Info "Would open Profile Inspector with $nip" }
    else {
        Info 'Opening Profile Inspector with the MW4 profile.'
        Info 'When it asks how to import, choose MERGE, then close Profile Inspector.'
        Info '(If no prompt appears, click the Import button and pick mw4-profile.nip.)'
        $p = Start-Process $npi -ArgumentList ('"' + $nip + '"') -WorkingDirectory (Split-Path $npi) -PassThru
        $p.WaitForExit()
        Ok 'Profile Inspector closed.'
    }
    $results['nvidia'] = $true
} catch { Fail $_.Exception.Message; $results['nvidia'] = $false }
}

# ---- 3. BIOS: ReBAR + Above 4G off -----------------------------------------
Step 3 'BIOS: Resizable BAR and Above 4G Decoding -> Disabled'

# Names vary by board vendor; match generously, then only act on plain on/off switches.
$rebarRx = '(?i)(re-?\s*size\s*bar|resizable\s*bar|resize\s*bar|\bre-?bar\b|\bbar\s*support|smart\s*access\s*memory|clever\s*access\s*memory|\bsam\b\s*support)'
$a4gRx   = '(?i)(above\s*4\s*g|4\s*g\s*(decod|mmio)|crypto\s*currency\s*mining|mmio\s*above\s*4)'
$skipRx  = '(?i)(limit|base|granularity|alignment|size\s*limit|length|\bmax\b|\bmin\b)'

function Get-Blocks([string[]]$lines) {
    $header = New-Object System.Collections.Generic.List[string]
    $blocks = New-Object System.Collections.Generic.List[object]
    $cur = $null
    foreach ($ln in $lines) {
        if ($ln -match '^\s*Setup Question\s*=') {
            if ($null -ne $cur) { $blocks.Add($cur) }
            $cur = New-Object System.Collections.Generic.List[string]
        }
        if ($null -ne $cur) { $cur.Add($ln) } else { $header.Add($ln) }
    }
    if ($null -ne $cur) { $blocks.Add($cur) }
    return ,@($header, $blocks)
}

function Get-Name($block) { ($block[0] -replace '^\s*Setup Question\s*=\s*', '').Trim() }

# Option lines look like:  Options =*[01]Enabled // ...   and continuation lines  *[00]Disabled
function Get-OptionIdx($block) {
    $idx = @(); $inOpts = $false
    for ($i = 0; $i -lt $block.Count; $i++) {
        $l = $block[$i]
        if ($l -match '^\s*Options\s*=') { $inOpts = $true }
        elseif ($inOpts -and $l -notmatch '^\s*\*?\[[0-9A-Fa-f]+\]') { $inOpts = $false }
        if ($inOpts -and $l -match '\[[0-9A-Fa-f]+\]') { $idx += $i }
    }
    return $idx
}

# SCEWIN is an old tool: long paths break it. Run it from a short folder with short file names.
$scewinDir = 'C:\OC\SCEWIN'
function Initialize-Scewin {
    New-Item -ItemType Directory -Force $scewinDir | Out-Null
    foreach ($f in 'SCEWIN_64.exe', 'amifldrv64.sys', 'amigendrv64.sys') {
        Copy-Item (Join-Path (Split-Path $scewin) $f) (Join-Path $scewinDir $f) -Force
    }
}

# Runs SCEWIN with a short file name in $scewinDir; returns its full console output.
function Invoke-Scewin([string]$mode, [string]$shortName, [string]$logPath) {
    $o = Join-Path $scewinDir 'scewin-out.txt'
    $e = Join-Path $scewinDir 'scewin-err.txt'
    $p = Start-Process -FilePath (Join-Path $scewinDir 'SCEWIN_64.exe') -ArgumentList $mode, '/S', $shortName `
        -WorkingDirectory $scewinDir -NoNewWindow -Wait -PassThru -RedirectStandardOutput $o -RedirectStandardError $e
    $text = ("exit code " + $p.ExitCode + "`r`n" + (Get-Content $o -Raw) + (Get-Content $e -Raw))
    Set-Content -Path $logPath -Value $text -Encoding UTF8
    Remove-Item $o, $e -Force -ErrorAction SilentlyContinue
    return $text
}

function Test-MemoryIntegrity {
    try {
        $dg = Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard -ErrorAction Stop
        return (@($dg.SecurityServicesRunning) -contains 2)
    } catch { return $false }
}

function Get-OptText($line) { if ($line -match '\[[0-9A-Fa-f]+\]\s*([^\t/]+)') { $matches[1].Trim() } else { '' } }

try {
    $work = Join-Path $backup 'bios'
    New-Item -ItemType Directory -Force $work | Out-Null
    $exportFile = Join-Path $work 'nvram-before.txt'

    if ($TestExport) {
        Copy-Item $TestExport $exportFile
        Info "Test mode: using $TestExport"
    } else {
        if (-not (Test-Path $scewin)) { throw "SCEWIN missing: $scewin" }
        Initialize-Scewin
        Info 'Reading current BIOS settings (SCEWIN export)...'
        $tmp = Join-Path $scewinDir 'before.txt'
        Remove-Item $tmp -Force -ErrorAction SilentlyContinue
        $log = Invoke-Scewin '/O' 'before.txt' (Join-Path $work 'export-log.txt')
        if (-not (Test-Path $tmp) -or (Get-Item $tmp).Length -lt 1000) {
            Write-Host ''
            Write-Host '  SCEWIN said:' -ForegroundColor Gray
            ($log -split "`r?`n" | Where-Object { $_.Trim() } | Select-Object -Last 12) | ForEach-Object { Write-Host ("    " + $_) -ForegroundColor Gray }
            if (Test-MemoryIntegrity) {
                Warn 'Memory Integrity (Core isolation) is ON. Windows blocks the BIOS driver SCEWIN needs.'
                Warn 'Turn it off: Windows Security > Device security > Core isolation details > Memory integrity: Off,'
                Warn 'restart, then press MW4 again. (You can turn it back on afterwards.)'
            }
            throw 'Could not read BIOS settings, so nothing in the BIOS was changed.'
        }
        Move-Item $tmp $exportFile -Force
        if (-not (Select-String -Path $exportFile -Pattern '^\s*Setup Question' -Quiet)) {
            $board = (Get-CimInstance Win32_BaseBoard | ForEach-Object { $_.Manufacturer + ' ' + $_.Product })
            Warn ("SCEWIN ran but this BIOS returned no settings (" + $board + ").")
            Warn 'This SCEWIN version cannot read this BIOS, so the BIOS was not changed.'
            Info 'Set these by hand in the BIOS instead:'
            if ($board -match '(?i)asus') {
                Info '  Advanced > PCI Subsystem Settings > Above 4G Decoding: Disabled'
                Info '  Advanced > PCI Subsystem Settings > Re-Size BAR Support: Disabled'
            } else {
                Info '  Above 4G Decoding: Disabled   and   Re-Size BAR / Resizable BAR: Disabled'
                Info '  (usually under Advanced > PCI / PCIe settings)'
            }
            $script:biosManual = $true
            throw 'BIOS needs to be set manually.'
        }
        Ok 'Exported (this file is your BIOS backup).'
    }

    $enc   = [Text.Encoding]::Default
    $lines = [IO.File]::ReadAllLines($exportFile, $enc)
    $parsed = Get-Blocks $lines
    $header = $parsed[0]; $blocks = $parsed[1]

    $changed = New-Object System.Collections.Generic.List[object]
    $found = @{ rebar = 0; a4g = 0 }
    foreach ($b in $blocks) {
        $name = Get-Name $b
        $kind = $null
        if ($name -match $rebarRx) { $kind = 'rebar' } elseif ($name -match $a4gRx) { $kind = 'a4g' }
        if (-not $kind -or $name -match $skipRx) { continue }

        $opt = Get-OptionIdx $b
        if ($opt.Count -lt 2 -or $opt.Count -gt 4) { Info "Skipped '$name' (not an on/off switch)"; continue }
        $dis = $opt | Where-Object { (Get-OptText $b[$_]) -match '^(?i)(disabled?|off)$' } | Select-Object -First 1
        if ($null -eq $dis) { Info "Skipped '$name' (no Disabled option)"; continue }
        $others = $opt | Where-Object { $_ -ne $dis } | ForEach-Object { Get-OptText $b[$_] }
        if (@($others | Where-Object { $_ -notmatch '^(?i)(enabled?|on|auto)$' }).Count -gt 0) { Info "Skipped '$name' (options aren't on/off)"; continue }

        $found[$kind]++
        if ($b[$dis] -match '\*\[') { Ok "'$name' already Disabled"; continue }

        $nb = New-Object System.Collections.Generic.List[string]
        for ($i = 0; $i -lt $b.Count; $i++) {
            $l = $b[$i]
            if ($opt -contains $i) {
                $l = $l -replace '\*\[', '['
                if ($i -eq $dis) { $l = [regex]::Replace($l, '\[', '*[', 1) }
            }
            $nb.Add($l)
        }
        $from = ($opt | Where-Object { $b[$_] -match '\*\[' } | ForEach-Object { Get-OptText $b[$_] }) -join ''
        $changed.Add(@{ name = $name; from = $from; block = $nb })
    }

    if ($found.rebar -eq 0) { Warn 'No Resizable BAR switch found in this BIOS.' }
    if ($found.a4g -eq 0)   { Warn 'No Above 4G Decoding switch found in this BIOS.' }

    if ($changed.Count -eq 0) {
        Ok 'Nothing to change in the BIOS.'
        $results['bios'] = ($found.rebar + $found.a4g) -gt 0
    } else {
        Write-Host ''
        Write-Host '  These BIOS settings will be changed:' -ForegroundColor White
        foreach ($c in $changed) { Write-Host ("    {0}:  {1}  ->  Disabled" -f $c.name, $c.from) -ForegroundColor White }

        $importFile = Join-Path $work 'nvram-mw4-changes.txt'
        $out = New-Object System.Collections.Generic.List[string]
        foreach ($h in $header) { $out.Add($h) }
        foreach ($c in $changed) { foreach ($l in $c.block) { $out.Add($l) } }
        [IO.File]::WriteAllLines($importFile, $out, $enc)

        if ($DryRun) {
            Info "Dry run: change file written to $importFile (not imported)."
            $results['bios'] = $true
        } else {
            $ans = Read-Host '  Write these to the BIOS now? (y/N)'
            if ($ans -notmatch '^(?i)y') {
                Warn 'BIOS left unchanged.'
                $results['bios'] = $false
            } else {
                Copy-Item $importFile (Join-Path $scewinDir 'mw4.txt') -Force
                $ilog = Invoke-Scewin '/I' 'mw4.txt' (Join-Path $work 'import-log.txt')
                Remove-Item (Join-Path $scewinDir 'mw4.txt') -Force -ErrorAction SilentlyContinue

                # verify by exporting again
                $verifyFile = Join-Path $work 'nvram-after.txt'
                $vtmp = Join-Path $scewinDir 'after.txt'
                Remove-Item $vtmp -Force -ErrorAction SilentlyContinue
                Invoke-Scewin '/O' 'after.txt' (Join-Path $work 'verify-log.txt') | Out-Null
                if (-not (Test-Path $vtmp)) {
                    ($ilog -split "`r?`n" | Where-Object { $_.Trim() } | Select-Object -Last 12) | ForEach-Object { Write-Host ("    " + $_) -ForegroundColor Gray }
                    throw 'Could not read the BIOS back to confirm the change.'
                }
                Move-Item $vtmp $verifyFile -Force
                $vb = (Get-Blocks ([IO.File]::ReadAllLines($verifyFile, $enc)))[1]
                $allOk = $true
                foreach ($c in $changed) {
                    $blk = $vb | Where-Object { (Get-Name $_) -eq $c.name } | Select-Object -First 1
                    $sel = if ($blk) { (Get-OptionIdx $blk | Where-Object { $blk[$_] -match '\*\[' } | ForEach-Object { Get-OptText $blk[$_] }) -join '' } else { '?' }
                    if ($sel -match '^(?i)(disabled?|off)$') { Ok ("{0} -> Disabled" -f $c.name) }
                    else { Fail ("{0} is still '{1}'. See import-log.txt" -f $c.name, $sel); $allOk = $false }
                }
                $results['bios'] = $allOk
                if ($allOk) { Info 'Takes effect after a restart.' }
                Info ("To undo: import " + $exportFile + " with SCEWIN.")
            }
        }
    }
} catch { Fail $_.Exception.Message; $results['bios'] = $false }

# ---- summary ---------------------------------------------------------------
Write-Host ''
Write-Host 'Summary' -ForegroundColor White
foreach ($k in 'config', 'nvidia', 'bios') {
    $label = @{ config = 'Game config'; nvidia = 'NVIDIA profile'; bios = 'BIOS (ReBAR / Above 4G)' }[$k]
    if ($results[$k]) { Ok $label } else { Fail $label }
}

if (-not $DryRun -and $script:biosManual) {
    $r = Read-Host 'Restart straight into the BIOS now to change them? (y/N)'
    if ($r -match '^(?i)y') { shutdown.exe /r /fw /t 5 /c 'OC deck: opening BIOS for MW4 settings'; exit }
}

if (-not $DryRun -and $results['bios'] -and $changed.Count -gt 0) {
    $r = Read-Host 'Restart now so the BIOS changes apply? (y/N)'
    if ($r -match '^(?i)y') { shutdown.exe /r /t 5 /c 'OC deck: applying MW4 BIOS changes'; exit }
}
if (-not $TestExport) { Read-Host 'Press Enter to close' }
