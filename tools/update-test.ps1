# 1.4 update test on the GitHub Windows build machine, with the real keeper and the helper started by hand.
# Packages are signed with a key made for this run only (WALLPRO_UPDATE_PUBKEY), never with Hipersign's key.
#   1. a good update installs, reports healthy and keeps a backup
#   2. the installation check finds changed and missing files
#   3. a broken update is rolled back automatically
#   4. "Go back" returns to the version before
$ErrorActionPreference = 'Stop'
$base = 'http://127.0.0.1:8080'
$T = Join-Path $env:RUNNER_TEMP 'updtest'; $app = Join-Path $env:RUNNER_TEMP 'wpapp'
Remove-Item -Recurse -Force $T, $app -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $T | Out-Null
foreach ($n in 'WallPro.Server', 'WallEngine', 'WallRdp', 'uxplay') { Stop-Process -Name $n -Force -ErrorAction SilentlyContinue }
Start-Sleep -Seconds 2

python -m pip install --quiet cryptography | Out-Null
python -c @"
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import ec
import base64
k = ec.generate_private_key(ec.SECP256R1())
open(r'$T\key.pem','wb').write(k.private_bytes(serialization.Encoding.PEM, serialization.PrivateFormat.PKCS8, serialization.NoEncryption()))
open(r'$T\pub.b64','w').write(base64.b64encode(k.public_key().public_bytes(serialization.Encoding.DER, serialization.PublicFormat.SubjectPublicKeyInfo)).decode())
"@
$pub = (Get-Content "$T\pub.b64" -Raw).Trim()

# Installed copy (0.9.1) and two packages: 0.9.2 (one console file changed, one added) and 0.9.3 (broken server).
$d = "$T\dist"; Copy-Item dist $d -Recurse
Remove-Item "$d\manifest.json", "$d\manifest.sig" -ErrorAction SilentlyContinue
python tools/make-update.py --dist $d --version 0.9.1 --manifest-only --key "$T\key.pem"
Copy-Item $d $app -Recurse
if (Test-Path "$app\connect-setup") { Remove-Item -Recurse -Force "$app\connect" -ErrorAction SilentlyContinue; Rename-Item "$app\connect-setup" 'connect' }   # as the installer lays it out
Add-Content "$d\console\extra.css" "/* 0.9.2 */"; Set-Content "$d\console\new-in-092.txt" "added in 0.9.2"
python tools/make-update.py --dist $d --version 0.9.2 --out "$T\good.wpu" --key "$T\key.pem"
Set-Content "$d\server\WallPro.Server.dll" "not a dll"
python tools/make-update.py --dist $d --version 0.9.3 --out "$T\broken.wpu" --key "$T\key.pem"

$env:WALLPRO_APP_DIR = $app
$env:WALLPRO_DATA = Join-Path $env:RUNNER_TEMP 'wpupd'
$env:WALLPRO_UPDATE_PUBKEY = $pub
$env:WALLPRO_UPDATE_HEALTH_SEC = '150'
Remove-Item Env:WALLPRO_NO_KEEPER -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force $env:WALLPRO_DATA -ErrorAction SilentlyContinue
$kdir = Join-Path $env:ProgramData 'Hipersign\WallPro'; Remove-Item "$kdir\keeper.log", "$kdir\keeper.stop" -ErrorAction SilentlyContinue

$helper = Start-Process "$app\server\WallPro.Server.exe" -ArgumentList '--helper', '--console' -WorkingDirectory "$app\server" -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 3
Start-Process "$app\server\WallPro.Server.exe" -WorkingDirectory "$app\server"   # starts the keeper itself

$script:ok = $true
function Check($c, $what) { if ($c) { Write-Host "PASS $what" } else { Write-Host "FAIL $what"; $script:ok = $false } }
function Status { try { Get-Content "$app\updates\status.json" -Raw | ConvertFrom-Json } catch { $null } }
function WaitState($states, $sec) { $t = Get-Date; while (((Get-Date) - $t).TotalSeconds -lt $sec) { $x = Status; if ($x -and $x.state -in $states) { return $x }; Start-Sleep 1 }; Status }
function WaitUp($sec = 90) {
  $t = Get-Date
  while (((Get-Date) - $t).TotalSeconds -lt $sec) {
    try {
      $script:s = New-Object Microsoft.PowerShell.Commands.WebRequestSession
      Invoke-RestMethod -Method Post "$base/api/login" -ContentType 'application/json' -Body '{"username":"admin","password":"admin"}' -WebSession $script:s -TimeoutSec 5 | Out-Null
      return $true
    } catch { Start-Sleep 1 }
  }
  $false
}
function Api($m, $p, $body) {
  try {
    if ($body) { $r = Invoke-RestMethod -Method $m "$base$p" -ContentType 'application/json' -Body ($body | ConvertTo-Json -Depth 5) -WebSession $script:s }
    else { $r = Invoke-RestMethod -Method $m "$base$p" -WebSession $script:s }
    @{ code = 200; r = $r }
  } catch { @{ code = [int]$_.Exception.Response.StatusCode; r = $_.ErrorDetails.Message } }
}
function Upload($f) {
  try { @{ code = 200; r = (Invoke-RestMethod -Method Post "$base/api/updates/upload" -Form @{ file = Get-Item $f } -WebSession $script:s -TimeoutSec 120) } }
  catch { @{ code = [int]$_.Exception.Response.StatusCode; r = $_.ErrorDetails.Message } }
}

try {
  Check (WaitUp) "server up"
  $u = (Api GET /api/updates).r; Check ($u.package -eq '0.9.1' -and $u.signed) "installed 0.9.1, signed ($($u.package) $($u.signed))"
  $x = Upload "$T\good.wpu"; Check ($x.code -eq 200 -and $x.r.version -eq '0.9.2') "good package accepted"
  # 1. install
  $x = Api POST /api/updates/apply @{ file = 'good.wpu' }; Check ($x.code -eq 200) "apply accepted $($x.r)"
  $st = WaitState @('done', 'rolledback', 'failed') 300; Check ($st.state -eq 'done') "new version reported healthy: $($st.state) $($st.message)"
  Check (WaitUp) "server back after the update"
  $u = (Api GET /api/updates).r
  Check ($u.package -eq '0.9.2' -and (Test-Path "$app\console\new-in-092.txt") -and ((Get-Content "$app\console\extra.css" -Raw) -match '0\.9\.2')) "0.9.2 running with its files ($($u.package))"
  Check (@($u.backups).Count -eq 1) "backup kept for going back"
  $eng = (Api GET /api/state).r.engine; Check ($eng.connected) "wall engine running after the update"
  # 2. installation check
  Add-Content "$app\console\app.css" "/* tampered */"; Remove-Item "$app\console\new-in-092.txt" -ErrorAction SilentlyContinue
  $c = (Api GET /api/updates/check).r
  Check ((-not $c.ok) -and (@($c.problems | Where-Object { $_.path -eq 'console/app.css' -and $_.problem -eq 'changed' }).Count -eq 1) -and (@($c.problems | Where-Object { $_.path -eq 'console/new-in-092.txt' -and $_.problem -eq 'missing' }).Count -eq 1)) "installation check finds a changed and a missing file"
  Set-Content "$app\console\new-in-092.txt" "added in 0.9.2"
  # 3. broken update -> automatic rollback
  $x = Upload "$T\broken.wpu"; Check ($x.code -eq 200) "broken package accepted (its signature is good)"
  $x = Api POST /api/updates/apply @{ file = 'broken.wpu' }; Check ($x.code -eq 200) "broken update started"
  $st = WaitState @('rolledback', 'failed') 360; Check ($st.state -eq 'rolledback') "automatic rollback: $($st.message)"
  Check (WaitUp 120) "previous version running again"
  $u = (Api GET /api/updates).r; Check ($u.package -eq '0.9.2') "back on 0.9.2 ($($u.package))"
  # 4. going back by hand
  $x = Api POST /api/updates/rollback; Check ($x.code -eq 200) "go back accepted"
  Start-Sleep 5
  $st = WaitState @('rolledback', 'failed') 180; Check ($st.state -eq 'rolledback' -and $st.manual) "manual rollback done: $($st.message)"
  Check (WaitUp 120) "server up after going back"
  $u = (Api GET /api/updates).r; Check ($u.package -eq '0.9.1' -and -not (Test-Path "$app\console\new-in-092.txt")) "0.9.1 again, its files restored ($($u.package))"
  # 5. central management: this server is its own central console and sends itself 0.9.2 through a rollout
  Api PUT /api/central @{ on = $true; name = 'CI central' } | Out-Null
  $code = (Api POST /api/fleet/codes @{ site = 'CI' }).r.code
  $j = Api POST /api/central/join @{ url = '127.0.0.1:8443'; code = $code; site = '' }; Check ($j.code -eq 200) "joined its own central console"
  Start-Sleep 20
  $dev = @((Api GET /api/fleet).r.devices)[0]; Check ($dev -and $dev.online) "controller online on the central console"
  $x = Api POST /api/fleet/rollouts @{ file = 'good.wpu'; devices = @($dev.id); batch = 1; waitIdle = $false }; Check ($x.code -eq 200) "rollout started $($x.r)"
  $rid = $x.r.id; $t = Get-Date; $ro = $null
  while (((Get-Date) - $t).TotalSeconds -lt 420) {
    Start-Sleep 5
    if (-not (WaitUp 30)) { continue }
    $ro = @((Api GET /api/fleet/rollouts).r | Where-Object { $_.id -eq $rid })[0]
    if ($ro -and $ro.state -ne 'running') { break }
  }
  Check ($ro.state -eq 'done' -and $ro.targets[0].state -eq 'done') "rollout finished: $($ro.state) $($ro.targets[0].state) $($ro.targets[0].message)"
  $u = (Api GET /api/updates).r; Check ($u.package -eq '0.9.2') "0.9.2 installed by the rollout ($($u.package))"
}
finally {
  Write-Host "=== keeper.log"; Get-Content "$kdir\keeper.log" -ErrorAction SilentlyContinue | Write-Host
  Write-Host "=== helper.log"; Get-Content "$kdir\edid\helper.log" -Tail 80 -ErrorAction SilentlyContinue | Write-Host
  Set-Content "$kdir\keeper.stop" 'stop'
  foreach ($n in 'WallPro.Server', 'WallEngine', 'WallRdp') { Stop-Process -Name $n -Force -ErrorAction SilentlyContinue }
  if ($helper) { Stop-Process -Id $helper.Id -Force -ErrorAction SilentlyContinue }
}
if (-not $script:ok) { throw "Update test failed" }
Write-Host "Update test passed"
