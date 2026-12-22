# Hipersign Support Pack (22 Dec 2026): makes the diagnose file WITHOUT the control server, for a V-Server whose
# server or console does not start. Start menu → Hipersign → "Hipersign Support Pack", or run it from a USB stick:
#   powershell -NoProfile -ExecutionPolicy Bypass -File support-pack.ps1 [-OutDir D:\] [-Quiet]
# It collects the machine information, the Windows events of the last 14 days, the support log and the other logs,
# the engine crash records and the newest memory dumps into one zip (on the Desktop unless -OutDir is given), and
# prints a short summary to read over the phone. Read-only: nothing on the PC is changed. No passwords are collected
# (the configuration database and the licence keys are not included).
param([string]$OutDir = '', [switch]$Quiet, [int]$Days = 14)
$ErrorActionPreference = 'SilentlyContinue'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$data = Join-Path $env:ProgramData 'Hipersign\WallPro'
if (-not $OutDir) { $OutDir = [Environment]::GetFolderPath('Desktop') }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$work = Join-Path $env:TEMP "hipersign-pack-$stamp"
New-Item -ItemType Directory -Force -Path $work, "$work\logs", "$work\crash" | Out-Null
function Say($t) { if (-not $Quiet) { Write-Host $t } }
Say 'Hipersign Support Pack: collecting (about a minute)...'

# Machine information and Windows events
$mi = $null
$script = Join-Path $here 'machine-info.ps1'
if (Test-Path $script) {
  $txt = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $script -Events -Days $Days
  $txt = ($txt -join "`n"); $i = $txt.IndexOf('{')
  if ($i -ge 0) { $txt = $txt.Substring($i); Set-Content -Path "$work\machine.json" -Value $txt -Encoding UTF8; try { $mi = $txt | ConvertFrom-Json } catch {} }
}

# Logs: the support log (last $Days days), the engine, keeper, update and helper logs
Get-ChildItem (Join-Path $data 'logs') -Filter 'support-*.log' | Sort-Object Name -Descending | Select-Object -First $Days | Copy-Item -Destination "$work\logs"
foreach ($n in 'engine.log', 'keeper.log', 'helper.log', 'update.log', 'updates.log') { $p = Join-Path $data $n; if (Test-Path $p) { Copy-Item $p "$work\logs" } }
# Crash records and the two newest memory dumps
Get-ChildItem (Join-Path $data 'crash') -Filter '*.json' | Copy-Item -Destination "$work\crash"
Get-ChildItem (Join-Path $data 'crash') -Filter '*.dmp' | Sort-Object LastWriteTime -Descending | Select-Object -First 2 | Copy-Item -Destination "$work\crash"
# Windows Error Reporting for our programs (the newest 10 reports, text only)
$wer = Join-Path $env:ProgramData 'Microsoft\Windows\WER\ReportArchive'
Get-ChildItem $wer -Directory | Where-Object { $_.Name -match 'WallEngine|WallPro' } | Sort-Object LastWriteTime -Descending | Select-Object -First 10 | ForEach-Object {
  $r = Join-Path $_.FullName 'Report.wer'; if (Test-Path $r) { Copy-Item $r (Join-Path $work ("logs\wer-" + $_.Name + '.txt')) } }
# The installed version and the update state
$app = Join-Path $env:ProgramFiles 'Hipersign\WallPro'
foreach ($n in 'manifest.json') { $p = Join-Path $app $n; if (Test-Path $p) { Copy-Item $p "$work\installed-manifest.json" } }
foreach ($n in 'update-status.json', 'installed.json') { $p = Join-Path $data $n; if (Test-Path $p) { Copy-Item $p $work } }

# Summary
$sum = New-Object System.Collections.ArrayList
[void]$sum.Add("Hipersign Support Pack, made $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz') on $env:COMPUTERNAME (the control server was not asked)")
if ($mi) {
  $c = $mi.processor | Select-Object -First 1
  [void]$sum.Add("PC: $($mi.computer.maker) $($mi.computer.model); Windows $($mi.computer.windows) $($mi.computer.build)")
  [void]$sum.Add("Motherboard: $($mi.motherboard.maker) $($mi.motherboard.model); BIOS $($mi.bios.version) ($($mi.bios.date))")
  [void]$sum.Add("Processor: $($c.name), microcode $($c.microcode)")
  foreach ($g in $mi.graphics) { [void]$sum.Add("Graphics: $($g.name), driver $($g.driver) ($($g.driverDate))") }
  foreach ($g in ($mi.capture | Sort-Object name -Unique)) { [void]$sum.Add("Capture: $($g.name), driver $($g.driver) ($($g.driverDate))") }
  $ev = @($mi.events)
  foreach ($grp in ($ev | Group-Object why | Sort-Object Count -Descending)) { [void]$sum.Add("Windows events ($Days days): $($grp.Count) x $($grp.Name)") }
}
$cj = Join-Path $data 'crash\engine-crash.json'
if (Test-Path $cj) { try { $x = Get-Content $cj -Raw | ConvertFrom-Json; [void]$sum.Add("Last wall engine crash: $($x.time) $($x.code) in $($x.module) $($x.what)") } catch {} }
$svc = Get-Process WallPro.Server -ErrorAction SilentlyContinue
[void]$sum.Add("Control server running now: $(if ($svc) { 'yes' } else { 'NO' }); wall engine running now: $(if (Get-Process WallEngine -ErrorAction SilentlyContinue) { 'yes' } else { 'NO' })")
$sum | Set-Content -Path "$work\README.txt" -Encoding UTF8

$zip = Join-Path $OutDir "hipersign-supportpack-$env:COMPUTERNAME-$stamp.zip"
Compress-Archive -Path "$work\*" -DestinationPath $zip -Force
Remove-Item $work -Recurse -Force
# A line in the support log, so the next diagnose shows the pack was made
try { Add-Content -Path (Join-Path $data ("logs\support-" + (Get-Date -Format 'yyyy-MM-dd') + '.log')) -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz') + ' INFO  SUPPORT  Support pack made without the server: ' + $zip) } catch {}
if (-not $Quiet) {
  Write-Host ''; $sum | ForEach-Object { Write-Host $_ }
  Write-Host ''; Write-Host "Saved: $zip"
  Write-Host 'Send this file to Hipersign support (email, WhatsApp or a USB stick).'
  Read-Host 'Press Enter to close'
}
$zip
