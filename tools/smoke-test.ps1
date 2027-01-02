# Smoke test on the GitHub Windows build machine: starts the real server and engine, adds a video file,
# a web page, a test pattern and (if Remote Desktop can be enabled on the runner) an RDP session,
# then reports what the engine says about each source and saves a picture of the wall.
# Only "engine connected" fails the build; everything else is reported for a person to read.
$ErrorActionPreference = 'Stop'
$env:WALLPRO_DATA = "$env:RUNNER_TEMP\wpdata"
$env:WALLPRO_TEST_ADDONS = '1'   # operator PCs and display nodes are paid add-ons; open them for the test (trial only)
$base = 'http://127.0.0.1:8080'

# Optional: a local account with Remote Desktop, so the RDP helper has something to connect to.
$rdpUser = 'wpsmoke'; $rdpPass = 'Wp!' + [guid]::NewGuid().ToString('N').Substring(0, 12)
$rdpOk = $false
try {
  net user $rdpUser $rdpPass /add /y | Out-Null
  net localgroup "Remote Desktop Users" $rdpUser /add | Out-Null
  Set-ItemProperty 'HKLM:\System\CurrentControlSet\Control\Terminal Server' -Name fDenyTSConnections -Value 0
  Set-ItemProperty 'HKLM:\System\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp' -Name UserAuthentication -Value 0
  Start-Service TermService -ErrorAction SilentlyContinue
  $rdpOk = $true
} catch { Write-Host "Remote Desktop not available on this runner: $_" }

Start-Process dist/server/WallPro.Server.exe -WorkingDirectory dist/server
Start-Sleep -Seconds 20
$s = New-Object Microsoft.PowerShell.Commands.WebRequestSession
Invoke-RestMethod -Method Post "$base/api/login" -ContentType 'application/json' -Body '{"username":"admin","password":"admin"}' -WebSession $s | Out-Null

$video = Invoke-RestMethod -Method Post "$base/api/media" -Form @{ file = Get-Item tests/assets/sample.mp4; name = 'Sample video' } -WebSession $s
$web = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Example web page'; type = 'web'; addr = 'https://example.com'; width = 1280; height = 720 } | ConvertTo-Json)
$wins = @(
  @{ src = $video.id; x = 0; y = 0; w = 1920; h = 1080; z = 1; cap = $true; aud = $true },
  @{ src = $web.id; x = 1920; y = 0; w = 1920; h = 1080; z = 2; cap = $true },
  @{ src = 'p-bars'; x = 0; y = 1080; w = 1920; h = 1080; z = 3; cap = $true }
)
if ($rdpOk) {
  $rdp = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Loopback RDP'; type = 'rdp'; addr = '127.0.0.2'; user = $rdpUser; secret = $rdpPass; width = 1280; height = 720 } | ConvertTo-Json)
  $wins += @{ src = $rdp.id; x = 1920; y = 1080; w = 1920; h = 1080; z = 4; cap = $true }
}
$lay = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke test'; desc = ''; wins = $wins } | ConvertTo-Json -Depth 5)
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $lay.id } | ConvertTo-Json) | Out-Null
Invoke-RestMethod -Method Put "$base/api/audio" -ContentType 'application/json' -WebSession $s -Body '{"volume":50}' | Out-Null

Start-Sleep -Seconds 30
$st = Invoke-RestMethod "$base/api/state" -WebSession $s
Write-Host "=== Engine"
$st.engine | Select-Object connected, version, rdpHelper, gstreamer | Format-List | Out-String | Write-Host
$st.engine.status | Select-Object fps, gpu, mode, video, web | Format-List | Out-String | Write-Host
Write-Host "=== Sources on the wall"
foreach ($x in $st.engine.status.sources) { Write-Host ("{0,-10} {1,-12} audio={2,-5} {3}" -f $x.id, $x.state, $x.audio, $x.fmt) }
Write-Host "=== Audio outputs seen by the engine"
$st.engine.audioOut | ForEach-Object { Write-Host " - $($_.name)" }
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot.jpg

# 0.3 window features: a source cycle, clock, ticker, a 2x2 grid inside one display, fit/fill and transparency.
$clock = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Clock'; type = 'clock'; addr = 'datetime' } | ConvertTo-Json)
$tick = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Ticker'; type = 'ticker'; addr = 'Hipersign Wall Pro 0.3 smoke test - grids, cycles, clock and ticker'; color = '#ffd54a'; bg = '#1b1f2e' } | ConvertTo-Json)
$pdf = Invoke-RestMethod -Method Post "$base/api/media" -Form @{ file = Get-Item tests/assets/sample.pdf; name = 'Sample PDF' } -WebSession $s
$np = Start-Process notepad.exe -PassThru
Start-Sleep -Seconds 2
$desk = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Notepad window'; type = 'desktop'; addr = 'window:Notepad' } | ConvertTo-Json)
$cyc = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Cycle'; type = 'cycle'; items = @($video.id, 'p-motion', 'p-grid'); interval = 4 } | ConvertTo-Json)
$wins2 = @(
  @{ src = $cyc.id; x = 0; y = 0; w = 1920; h = 1080; z = 1; cap = $true; fit = 'fit' },
  @{ src = $clock.id; x = 1920; y = 0; w = 1920; h = 810; z = 2; cap = $false },
  @{ src = $tick.id; x = 1920; y = 810; w = 1920; h = 270; z = 3; cap = $false },
  @{ src = 'p-bars'; x = 0; y = 1080; w = 960; h = 540; z = 4; cap = $true },
  @{ src = $pdf.id; x = 960; y = 1080; w = 960; h = 540; z = 5; cap = $true },
  @{ src = $desk.id; x = 0; y = 1620; w = 960; h = 540; z = 6; cap = $true; fit = 'fit' },
  @{ src = $web.id; x = 960; y = 1620; w = 960; h = 540; z = 7; cap = $true; fit = 'fill' },
  @{ src = $video.id; x = 2400; y = 1400; w = 1200; h = 675; z = 8; cap = $true; opacity = 60 }
)
$lay2 = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke test 0.3'; desc = ''; wins = $wins2 } | ConvertTo-Json -Depth 5)
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $lay2.id } | ConvertTo-Json) | Out-Null
Start-Sleep -Seconds 15
$st2 = Invoke-RestMethod "$base/api/state" -WebSession $s
Write-Host "=== 0.3 layout"
$st2.engine.status | Select-Object fps | Format-List | Out-String | Write-Host
foreach ($x in $st2.engine.status.sources) { Write-Host ("{0,-10} {1,-12} {2}" -f $x.id, $x.state, $x.fmt) }
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-2.jpg

Write-Host "=== This PC: monitor capture"
$mon = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Monitor 1'; type = 'desktop'; addr = 'monitor:1' } | ConvertTo-Json)
Invoke-WebRequest "$base/api/sources/$($mon.id)/picture?w=640" -WebSession $s | Out-Null
Start-Sleep -Seconds 6
$r = Invoke-WebRequest "$base/api/sources/$($mon.id)/picture?w=800" -WebSession $s -OutFile monitor-picture.jpg -PassThru
Write-Host ("monitor picture: state={0} detail={1}" -f ($r.Headers['X-Source-State'] -join ''), [uri]::UnescapeDataString(($r.Headers['X-Source-Detail'] -join '')))
$r = Invoke-WebRequest "$base/api/sources/$($desk.id)/picture?w=800" -WebSession $s -OutFile notepad-picture.jpg -PassThru
Write-Host ("notepad picture: state={0} detail={1}" -f ($r.Headers['X-Source-State'] -join ''), [uri]::UnescapeDataString(($r.Headers['X-Source-Detail'] -join '')))
Write-Host "=== PDF page turn, soft KVM"
(Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"DOC NEXT Sample PDF"}').reply | Write-Host
$r = Invoke-WebRequest "$base/api/sources/$($web.id)/picture?w=800" -WebSession $s -OutFile web-picture.jpg -PassThru
Write-Host ("web picture: state={0} control={1} size={2}" -f ($r.Headers['X-Source-State'] -join ''), ($r.Headers['X-Source-Control'] -join ''), ($r.Headers['X-Source-Size'] -join ''))
$ev = @{ events = @(@{ k = 'move'; x = 0.5; y = 0.5 }, @{ k = 'wheel'; dy = 300; x = 0.5; y = 0.5 }) } | ConvertTo-Json -Depth 4
(Invoke-RestMethod -Method Post "$base/api/sources/$($web.id)/input" -ContentType 'application/json' -WebSession $s -Body $ev).ok | ForEach-Object { Write-Host "web input accepted: $_" }
if ($rdpOk) {
  $r = Invoke-WebRequest "$base/api/sources/$($rdp.id)/picture?w=800" -WebSession $s -OutFile rdp-picture.jpg -PassThru
  Write-Host ("rdp picture: state={0} control={1}" -f ($r.Headers['X-Source-State'] -join ''), ($r.Headers['X-Source-Control'] -join ''))
  $ev = @{ events = @(@{ k = 'key'; code = 'MetaLeft'; key = 'Meta'; down = $true }, @{ k = 'key'; code = 'MetaLeft'; key = 'Meta'; down = $false }) } | ConvertTo-Json -Depth 4
  Invoke-RestMethod -Method Post "$base/api/sources/$($rdp.id)/input" -ContentType 'application/json' -WebSession $s -Body $ev | Out-Null
  Start-Sleep -Seconds 3
  Invoke-WebRequest "$base/api/sources/$($rdp.id)/picture?w=800" -WebSession $s -OutFile rdp-picture-after-winkey.jpg | Out-Null
}
Start-Sleep -Seconds 3
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-3.jpg
# 1.6b: sample captions on the wall (English, Hindi, Arabic and Chinese in one band), for a person to look at.
try { Invoke-RestMethod -Method Post "$base/api/ai/captions/preview" -WebSession $s | Out-Null; Start-Sleep -Seconds 2
  Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-captions.jpg } catch { Write-Host "Captions preview: $_" }
if ($np) { Stop-Process -Id $np.Id -Force -ErrorAction SilentlyContinue }

Write-Host "=== 0.4: background picture, rotation, fade"
$bgimg = Invoke-RestMethod -Method Post "$base/api/media" -Form @{ file = Get-Item tests/assets/background.png; name = 'Background' } -WebSession $s
Invoke-RestMethod -Method Put "$base/api/settings" -ContentType 'application/json' -WebSession $s -Body '{"transitionMs":800}' | Out-Null
$wins3 = @(
  @{ src = $video.id; x = 300; y = 200; w = 1500; h = 844; z = 1; cap = $true; fit = 'fit' },
  @{ src = 'p-bars'; x = 2400; y = 100; w = 1080; h = 1920; z = 2; cap = $true; rotate = 90 },
  @{ src = $clock.id; x = 300; y = 1300; w = 1500; h = 600; z = 3; cap = $false; rotate = 180 },
  @{ src = 'p-id'; x = 2000; y = 1300; w = 800; h = 450; z = 4; cap = $true; flipH = $true; flipV = $true; locked = $true; group = 'g1' }
)
$lay3 = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke test 0.4'; desc = ''; bgImage = $bgimg.id; wins = $wins3 } | ConvertTo-Json -Depth 5)
$fw = $lay3.wins | Where-Object { $_.src -eq 'p-id' }
Write-Host ("1.1 mirrored window saved: flipH={0} flipV={1} locked={2} group={3}" -f $fw.flipH, $fw.flipV, $fw.locked, $fw.group)
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $lay3.id } | ConvertTo-Json) | Out-Null
Start-Sleep -Seconds 6
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-5-background-rotation.jpg
(Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"SCREENS STATUS"}').reply | Write-Host

Write-Host "=== Meeting room"
Invoke-RestMethod -Method Put "$base/api/room" -ContentType 'application/json' -WebSession $s -Body '{"name":"Board room","wifi":"Hipersign-Guest","layout":"auto"}' | Out-Null
$room = Invoke-RestMethod "$base/api/room" -WebSession $s
Write-Host ("room code {0}; sharing addresses: {1}" -f $room.code, ($room.urls -join ', '))
try { $h = Invoke-WebRequest "https://127.0.0.1:8443/share" -SkipCertificateCheck; Write-Host "HTTPS share page: $($h.StatusCode)" } catch { Write-Host "HTTPS share page failed: $_" }
Start-Sleep -Seconds 10
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-4-room.jpg
Write-Host "=== 0.8: window labels, borders, crop and zoom"
Invoke-RestMethod -Method Put "$base/api/settings" -ContentType 'application/json' -WebSession $s -Body '{"labelSize":44,"labelColor":"#ffd54a","labelBg":"#101828","labelBgOpacity":80}' | Out-Null
$wins8 = @(
  @{ src = 'p-bars'; x = 0; y = 0; w = 1920; h = 1080; z = 1; cap = $true; label = 'Gate 3 camera'; labelPos = 'bl'; border = $true; bcol = '#e5484d'; borderW = 16; blink = $true },
  @{ src = 'p-bars'; x = 1920; y = 0; w = 1920; h = 1080; z = 2; cap = $true; label = 'Zoom 3x on the centre'; labelPos = 'tr'; crop = @(33.3, 33.3, 33.3, 33.3) },
  @{ src = $clock.id; x = 0; y = 1080; w = 1920; h = 1080; z = 3; cap = $true; labelPos = 'bc'; rotate = 90; border = $true; bcol = '#30a46c' },
  @{ src = 'p-grid'; x = 1920; y = 1080; w = 960; h = 1080; z = 4; cap = $true; label = 'Grid, top-left quarter'; labelPos = 'tc'; crop = @(0, 0, 50, 50) },
  @{ src = $video.id; x = 2880; y = 1080; w = 960; h = 1080; z = 5; cap = $true; label = 'Video, right half'; labelPos = 'br'; crop = @(50, 0, 0, 0) }
)
$lay8 = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke test 0.8'; desc = ''; wins = $wins8 } | ConvertTo-Json -Depth 5)
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $lay8.id } | ConvertTo-Json) | Out-Null
Start-Sleep -Seconds 4
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-8-labels-crop.jpg

Write-Host "=== AirPlay receiver (0.5)"
$room = Invoke-RestMethod "$base/api/room" -WebSession $s
Write-Host ("AirPlay: installed={0} on={1} state={2}: {3}" -f $room.airplayInstalled, $room.airplay, $room.airplayStatus.state, $room.airplayStatus.detail)
$room.airplayStatus.log | Select-Object -First 25 | ForEach-Object { Write-Host "  uxplay: $_" }
Get-Process uxplay -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  uxplay.exe running, pid $($_.Id), started $($_.StartTime)" }
Get-NetTCPConnection -State Listen -LocalPort 7000, 7001, 7100 -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  listening on TCP $($_.LocalPort) (pid $($_.OwningProcess))" }
$uxp = Get-Process uxplay -ErrorAction SilentlyContinue | Select-Object -First 1
if ($uxp) { Get-NetUDPEndpoint -OwningProcess $uxp.Id -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  uxplay UDP $($_.LocalAddress):$($_.LocalPort)" } }
# What a phone does: ask the network (mDNS) for AirPlay receivers.
try {
  python -m pip install -q --disable-pip-version-check zeroconf 2>&1 | Out-Null
  @'
import time
from zeroconf import Zeroconf, ServiceBrowser
found = []
class L:
    def add_service(self, zc, t, n):
        i = zc.get_service_info(t, n); found.append(n); print("  mDNS found:", n, "port", i.port if i else "?", flush=True)
    def update_service(self, *a): pass
    def remove_service(self, *a): pass
zc = Zeroconf(); ServiceBrowser(zc, ["_airplay._tcp.local.", "_raop._tcp.local."], L()); time.sleep(8); zc.close()
print("  mDNS: %d AirPlay services seen" % len(found))
'@ | Out-File -Encoding ascii "$env:RUNNER_TEMP\mdns.py"
  python "$env:RUNNER_TEMP\mdns.py" | ForEach-Object { Write-Host $_ }
} catch { Write-Host "mDNS check could not run: $_" }
# The phone's side cannot run here, so play the helper's part: H.264 RTP into the engine's AirPlay port.
$gl = if ($env:MSYS2_ROOT) { Join-Path $env:MSYS2_ROOT 'ucrt64\bin\gst-launch-1.0.exe' } else { '' }
if ($gl -and (Test-Path $gl)) {
  $wa = @(@{ src = 'r-airplay'; x = 0; y = 0; w = 3840; h = 2160; z = 1; cap = $true; fit = 'fit' })
  $layA = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke test AirPlay'; desc = ''; wins = $wa } | ConvertTo-Json -Depth 5)
  Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $layA.id } | ConvertTo-Json) | Out-Null
  Start-Sleep -Seconds 4
  $env:GST_PLUGIN_SYSTEM_PATH_1_0 = Join-Path $env:MSYS2_ROOT 'ucrt64\lib\gstreamer-1.0'; $env:GST_REGISTRY_1_0 = "$env:RUNNER_TEMP\msys-gst-registry.bin"
  $tx = Start-Process $gl -ArgumentList 'videotestsrc pattern=ball is-live=true ! video/x-raw,width=886,height=1920,framerate=30/1 ! x264enc tune=zerolatency key-int-max=30 ! rtph264pay config-interval=1 ! udpsink host=127.0.0.1 port=5300' -PassThru -WindowStyle Hidden
  Remove-Item Env:GST_PLUGIN_SYSTEM_PATH_1_0, Env:GST_REGISTRY_1_0
  Start-Sleep -Seconds 12
  $stA = Invoke-RestMethod "$base/api/state" -WebSession $s
  foreach ($x in $stA.engine.status.sources | Where-Object { $_.id -eq 'r-airplay' }) { Write-Host ("r-airplay  {0,-12} {1}" -f $x.state, $x.fmt) }
  Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-6-airplay.jpg
  # A phone whose screen does not change sends nothing: the picture must stay (no "lost" restart).
  Stop-Process -Id $tx.Id -Force -ErrorAction SilentlyContinue
  Start-Sleep -Seconds 14
  $stA = Invoke-RestMethod "$base/api/state" -WebSession $s
  foreach ($x in $stA.engine.status.sources | Where-Object { $_.id -eq 'r-airplay' }) { Write-Host ("r-airplay after 14 s of silence  {0,-12} {1}" -f $x.state, $x.fmt) }
  Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-7-airplay-still.jpg
} else { Write-Host "MSYS2 gst-launch not found; skipping the AirPlay video test" }

Write-Host "=== 0.6: window capture with Windows.Graphics.Capture, Miracast"
$np2 = Start-Process notepad.exe -PassThru
Start-Sleep -Seconds 2
$wgcSrc = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Notepad (WGC)'; type = 'desktop'; addr = 'wgc:Notepad' } | ConvertTo-Json)
Invoke-WebRequest "$base/api/sources/$($wgcSrc.id)/picture?w=640" -WebSession $s | Out-Null
Start-Sleep -Seconds 5
$r = Invoke-WebRequest "$base/api/sources/$($wgcSrc.id)/picture?w=800" -WebSession $s -OutFile notepad-wgc-picture.jpg -PassThru
Write-Host ("notepad via WGC: state={0} detail={1}" -f ($r.Headers['X-Source-State'] -join ''), [uri]::UnescapeDataString(($r.Headers['X-Source-Detail'] -join '')))
if ($np2) { Stop-Process -Id $np2.Id -Force -ErrorAction SilentlyContinue }
Invoke-RestMethod -Method Put "$base/api/room" -ContentType 'application/json' -WebSession $s -Body '{"miracast":true}' | Out-Null
Start-Sleep -Seconds 15
$room = Invoke-RestMethod "$base/api/room" -WebSession $s
Write-Host ("Miracast: name={0} state={1}: {2} | {3}" -f $room.miracastName, $room.miracastStatus.state, $room.miracastStatus.detail, $room.miracastStatus.wifi)
$stM = Invoke-RestMethod "$base/api/state" -WebSession $s
foreach ($x in $stM.engine.status.sources | Where-Object { $_.id -eq 'r-miracast' }) { Write-Host ("r-miracast  {0,-12} {1}" -f $x.state, $x.fmt) }

Write-Host "=== 0.8: licence, rights per user"
$lic = Invoke-RestMethod "$base/api/licence" -WebSession $s
Write-Host ("licence: {0} | machine {1} | {2}" -f $lic.state, $lic.machine, $lic.message)
$op = Invoke-RestMethod -Method Post "$base/api/users" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke operator'; username = 'smokeop'; password = 'smokeop123'; role = 'Operator'; sources = @('p-id'); layouts = @('L-ident') } | ConvertTo-Json)
$so = New-Object Microsoft.PowerShell.Commands.WebRequestSession
Invoke-RestMethod -Method Post "$base/api/login" -ContentType 'application/json' -Body '{"username":"smokeop","password":"smokeop123"}' -WebSession $so | Out-Null
$sto = Invoke-RestMethod "$base/api/state" -WebSession $so
Write-Host ("operator sees layouts: {0}" -f (($sto.layouts | ForEach-Object { $_.name }) -join ', '))
try { Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $so -Body '{"id":"L-test"}' | Out-Null; throw "An operator recalled a layout they have no right to." } catch { if ($_.Exception.Message -like '*no right*') { throw } ; Write-Host "operator recall of L-test refused: OK" }

Write-Host "=== 0.8: hardware health, SNMP, API description"
Start-Sleep -Seconds 12
$hl = Invoke-RestMethod "$base/api/health" -WebSession $s
Write-Host ("health: {0} | cpu {1} % temp {2} | memory {3} % of {4} GB | gpus {5} | disks {6}" -f $hl.status, $hl.hardware.cpuLoad, $hl.hardware.cpuTemp, $hl.hardware.memUsedPct, $hl.hardware.memTotalGb, (($hl.hardware.gpus | ForEach-Object { "$($_.name) $($_.temp)C" }) -join ', '), (($hl.hardware.disks | ForEach-Object { "$($_.name) $($_.freePct)%" }) -join ', '))
Invoke-RestMethod -Method Put "$base/api/snmp" -ContentType 'application/json' -WebSession $s -Body '{"on":true,"port":161,"community":"smoke"}' | Out-Null
Start-Sleep -Seconds 4
$udp = New-Object System.Net.Sockets.UdpClient; $udp.Client.ReceiveTimeout = 4000
[byte[]]$get = 48,73,2,1,1,4,5,115,109,111,107,101,160,61,2,1,42,2,1,0,2,1,0,48,50,48,12,6,8,43,6,1,2,1,1,1,0,5,0,48,16,6,12,43,6,1,4,1,131,227,44,1,2,1,0,5,0,48,16,6,12,43,6,1,4,1,131,227,44,1,2,9,0,5,0
$udp.Send($get, $get.Length, '127.0.0.1', 161) | Out-Null
try { $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0); $ans = $udp.Receive([ref]$ep); Write-Host ("SNMP answered {0} bytes: {1}" -f $ans.Length, (([System.Text.Encoding]::UTF8.GetString($ans)) -replace '[^\x20-\x7e]', '.')) }
catch { Write-Host "SNMP: no answer ($($_.Exception.Message)); status: $((Invoke-RestMethod "$base/api/health" -WebSession $s).snmp)" }
$udp.Close()
$oa = Invoke-RestMethod "$base/api/openapi.json"
Write-Host ("openapi: {0} {1}, {2} paths" -f $oa.info.title, $oa.info.version, @($oa.paths.PSObject.Properties).Count)
Write-Host ("sdk: " + (@('wallpro.py', 'wallpro.js', 'WallProClient.cs', 'HIPERSIGN-WALLPRO-MIB.txt') | ForEach-Object { "$_ " + (Invoke-WebRequest "$base/sdk/$_" -UseBasicParsing).StatusCode }) -join ', ')
$hc = Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"HEALTH?"}'
Write-Host $hc.reply

Write-Host "=== 0.8: capture routes and multiple graphics cards (split test)"
$gr = if ($env:GSTREAMER_1_0_ROOT_MSVC_X86_64) { $env:GSTREAMER_1_0_ROOT_MSVC_X86_64 } else { 'C:\Program Files\gstreamer\1.0\msvc_x86_64' }
foreach ($pl in 'gstmediafoundation', 'gstdshowsrcwrapper', 'gstdecklink') {
  $f = Join-Path $gr "lib\gstreamer-1.0\$pl.dll"; Write-Host ("plugin {0}: {1}" -f $pl, (Test-Path $f))
}
$gi = Join-Path $gr 'bin\gst-inspect-1.0.exe'
foreach ($el in 'mfvideosrc', 'dshowvideosrc', 'decklinkvideosrc', 'decklinkaudiosrc') { & $gi --exists $el; Write-Host ("element {0}: {1}" -f $el, ($LASTEXITCODE -eq 0)) }
Stop-Process -Name WallPro.Server, WallEngine -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 3
$env:WALLPRO_SPLIT_TEST = '1'
Start-Process dist/server/WallPro.Server.exe -WorkingDirectory dist/server
Start-Sleep -Seconds 20
$s = New-Object Microsoft.PowerShell.Commands.WebRequestSession
Invoke-RestMethod -Method Post "$base/api/login" -ContentType 'application/json' -Body '{"username":"admin","password":"admin"}' -WebSession $s | Out-Null
Invoke-RestMethod -Method Put "$base/api/settings" -ContentType 'application/json' -WebSession $s -Body '{"engineMode":"span"}' | Out-Null
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body '{"id":"L-ident"}' | Out-Null
Start-Sleep -Seconds 10
$es = (Invoke-RestMethod "$base/api/state" -WebSession $s).engine.status
Write-Host ("engine mode {0}, fps {1}, surfaces: {2}" -f $es.mode, $es.fps, (($es.surfaces | ForEach-Object { "$($_.adapter) $($_.x),$($_.y) $($_.w)x$($_.h)" }) -join ' | '))
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$vs = [System.Windows.Forms.SystemInformation]::VirtualScreen
$bmp = New-Object System.Drawing.Bitmap $vs.Width, $vs.Height
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($vs.Left, $vs.Top, 0, 0, $bmp.Size); $g.Dispose()
$bmp.Save((Join-Path (Get-Location) 'wall-desktop-split.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$lit = 0; $tot = 0
foreach ($fx in 0.1, 0.3, 0.45, 0.55, 0.7, 0.9) { foreach ($fy in 0.2, 0.5, 0.8) { $c = $bmp.GetPixel([int]($vs.Width * $fx), [int]($vs.Height * $fy)); $tot++; if ($c.R + $c.G + $c.B -gt 60) { $lit++ } } }
Write-Host ("desktop {0}x{1}: {2} of {3} sample points show the wall (left and right halves drawn by separate devices)" -f $vs.Width, $vs.Height, $lit, $tot)
$bmp.Dispose()
# 31 Dec 2026: with two graphics cards, changing the output mode stopped the engine, and it restarted for ever.
$ep = (Get-Process WallEngine).Id
foreach ($m in 'window', 'span', 'window', 'span') {
  Invoke-RestMethod -Method Put "$base/api/settings" -ContentType 'application/json' -WebSession $s -Body (@{ engineMode = $m } | ConvertTo-Json) | Out-Null
  Start-Sleep -Seconds 6
  $en = Get-Process WallEngine -ErrorAction SilentlyContinue
  $md = (Invoke-RestMethod "$base/api/state" -WebSession $s).engine.status.mode
  Write-Host ("output mode {0}: engine process {1} (was {2}), mode {3}" -f $m, $en.Id, $ep, $md)
  if (-not $en -or $en.Id -ne $ep) { throw "two graphics cards: the engine stopped when the output mode changed to $m" }
  if ($md -ne $m) { throw "the output mode did not change to $m" }
}
# 1 Jan 2027: a preview window that was minimised stayed minimised when the entire wall was chosen: the wall was covered only
# partly until the engine was restarted. A warning here, not a stop: read it after the build.
Add-Type -Namespace CiWin -Name U -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowExW(IntPtr p, IntPtr a, string c, string t);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
public struct RECT { public int L, T, R, B; }
'@
foreach ($how in @(@('minimised', 6), @('maximised', 3))) {
  Invoke-RestMethod -Method Put "$base/api/settings" -ContentType 'application/json' -WebSession $s -Body (@{ engineMode = 'window' } | ConvertTo-Json) | Out-Null
  Start-Sleep -Seconds 3
  $h = [CiWin.U]::FindWindowExW([IntPtr]::Zero, [IntPtr]::Zero, 'HipersignWallEngine', 'Hipersign Wall Engine')
  # PowerShell turns $null into an empty title, which matched no window: build 0.9.291 tested nothing here.
  if ($h -eq [IntPtr]::Zero) { Write-Host "::warning::The engine's window was not found: the $($how[0]) preview was not tested"; continue }
  [CiWin.U]::ShowWindow($h, $how[1]) | Out-Null; Start-Sleep -Seconds 3
  Invoke-RestMethod -Method Put "$base/api/settings" -ContentType 'application/json' -WebSession $s -Body (@{ engineMode = 'span' } | ConvertTo-Json) | Out-Null
  Start-Sleep -Seconds 5
  $h = [IntPtr]::Zero; $wins = @(); $area = 0
  while (($h = [CiWin.U]::FindWindowExW([IntPtr]::Zero, $h, 'HipersignWallEngine', 'Hipersign Wall Engine')) -ne [IntPtr]::Zero) {
    $r = New-Object CiWin.U+RECT; [CiWin.U]::GetWindowRect($h, [ref]$r) | Out-Null; $ic = [CiWin.U]::IsIconic($h)
    $wins += "$($r.L),$($r.T) $($r.R - $r.L)x$($r.B - $r.T)$(if ($ic) { ' MINIMISED' })"; if (-not $ic) { $area += ($r.R - $r.L) * ($r.B - $r.T) }
  }
  Write-Host "preview $($how[0]), then the entire wall: $($wins -join ' | ') on a desktop of $($vs.Width)x$($vs.Height)"
  if ($area -ne $vs.Width * $vs.Height) { Write-Host "::warning::After a $($how[0]) preview the entire wall is not covered" }
}
Get-Content "$env:ProgramData\Hipersign\WallPro\engine.log" | Select-String 'Graphics:|Display mode' | Select-Object -Last 4 | ForEach-Object { Write-Host $_.Line }
Write-Host "=== 0.9: touch panel"
$pair = Invoke-RestMethod -Method Post "$base/panel/pair"
Write-Host "panel shows code $($pair.code)"
Invoke-RestMethod -Method Post "$base/api/panels" -ContentType 'application/json' -WebSession $s -Body (@{ code = $pair.code; name = 'CI tablet' } | ConvertTo-Json) | Out-Null
$pk = (Invoke-RestMethod "$base/panel/pair/$($pair.id)").key
if (-not $pk) { throw 'panel did not receive its key' }
$ph = @{ 'X-Panel-Key' = $pk }
$room = Invoke-RestMethod "$base/api/room" -Headers $ph
Write-Host "panel sees room '$($room.name)', volume $($room.volume)"
Invoke-RestMethod -Method Put "$base/api/room" -ContentType 'application/json' -WebSession $s -Body '{"panelPin":"2468"}' | Out-Null
$listener = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 4999); $listener.Start()
$btns = @(@{ group = 'Lights'; label = 'All on'; actions = @(@{ kind = 'tcp'; target = '127.0.0.1:4999'; data = 'LIGHTS ON\r' }, @{ kind = 'command'; data = 'STATUS' }) })
Invoke-RestMethod -Method Put "$base/api/room/buttons" -ContentType 'application/json' -WebSession $s -Body (@{ buttons = $btns } | ConvertTo-Json -Depth 5) | Out-Null
$bid = (Invoke-RestMethod "$base/api/room" -Headers $ph).buttons[0].id
$press = Start-Job { param($u, $k) Invoke-RestMethod -Method Post $u -Headers @{ 'X-Panel-Key' = $k } } -ArgumentList "$base/api/room/buttons/$bid", $pk
$acc = $listener.AcceptTcpClientAsync(); if (-not $acc.Wait(20000)) { $listener.Stop(); throw 'room button never connected' }
$cl = $acc.Result; $buf = New-Object byte[] 64; $n = $cl.GetStream().Read($buf, 0, 64); $cl.Close(); $listener.Stop()
$got = [System.Text.Encoding]::ASCII.GetString($buf, 0, $n)
Write-Host "lighting controller received: $($got.Replace("`r", '\r'))"
if ($got -ne "LIGHTS ON`r") { throw 'room button did not send the command' }
$r = $press | Wait-Job | Receive-Job; Write-Host "button result: ok=$($r.ok) $($r.results -join ' | ')"
try { Invoke-RestMethod -Method Post "$base/api/panel/pin" -Headers $ph -ContentType 'application/json' -Body '{"pin":"1111"}' | Out-Null; throw 'wrong PIN accepted' } catch { if ($_.Exception.Message -eq 'wrong PIN accepted') { throw } }
Invoke-RestMethod -Method Post "$base/api/panel/pin" -Headers $ph -ContentType 'application/json' -Body '{"pin":"2468"}' | Out-Null
try { Invoke-RestMethod -Method Post "$base/api/recall" -Headers $ph -ContentType 'application/json' -Body '{"id":"L-ident"}' | Out-Null; throw 'panel recalled a wall layout' } catch { if ($_.Exception.Message -eq 'panel recalled a wall layout') { throw } }
Write-Host 'panel: room view, button, PIN and limits OK'

Write-Host "=== 0.9: room booking (Wall Pro calendar)"
Invoke-RestMethod -Method Put "$base/api/room/calendar" -ContentType 'application/json' -WebSession $s -Body '{"source":"local","checkInMin":10}' | Out-Null
$rv = Invoke-RestMethod -Method Post "$base/api/room/book" -Headers $ph -ContentType 'application/json' -Body '{"minutes":30,"title":"CI meeting"}'
Write-Host "booked: $($rv.booking.now.title) until $($rv.booking.now.end)"
if ($rv.booking.now.title -ne 'CI meeting') { throw 'booking did not appear' }
try { Invoke-RestMethod -Method Post "$base/api/room/book" -Headers $ph -ContentType 'application/json' -Body '{"minutes":30}' | Out-Null; throw 'double booking accepted' } catch { if ($_.Exception.Message -eq 'double booking accepted') { throw } }
$rv = Invoke-RestMethod -Method Post "$base/api/room/extend" -Headers $ph -ContentType 'application/json' -Body '{"minutes":15}'
Write-Host "extended until $($rv.booking.now.end)"
$rv = Invoke-RestMethod -Method Post "$base/api/room/release" -Headers $ph
if ($rv.booking.now) { throw 'room still booked after End now' }
Write-Host 'booking: book, refuse double booking, extend, end now OK'
Invoke-RestMethod -Method Put "$base/api/room/calendar" -ContentType 'application/json' -WebSession $s -Body '{"source":"none"}' | Out-Null

Write-Host "=== 1.9: RoomBook (a bookable room without its own PC, and its door panel)"
$sp = Invoke-RestMethod -Method Post "$base/api/spaces" -ContentType 'application/json' -WebSession $s -Body '{"name":"CI huddle","site":"Build machine","capacity":4,"source":"local"}'
$pp = Invoke-RestMethod -Method Post "$base/panel/pair"
Invoke-RestMethod -Method Post "$base/api/panels" -ContentType 'application/json' -WebSession $s -Body (@{ code = $pp.code; name = 'CI door'; mode = 'door'; space = $sp.id } | ConvertTo-Json) | Out-Null
$dk = @{ 'X-Panel-Key' = (Invoke-RestMethod "$base/panel/pair/$($pp.id)").key }
$dv = Invoke-RestMethod -Method Post "$base/api/door/book" -Headers $dk -ContentType 'application/json' -Body '{"minutes":30}'
if ($dv.state -ne 'busy' -or $dv.room.name -ne 'CI huddle') { throw 'RoomBook: booking at the door did not work' }
$dv = Invoke-RestMethod -Method Post "$base/api/door/end" -Headers $dk
if ($dv.state -ne 'free') { throw 'RoomBook: End now at the door did not free the room' }
try { Invoke-RestMethod "$base/api/sources" -Headers $dk | Out-Null; throw 'door panel reached the sources' } catch { if ($_.Exception.Message -eq 'door panel reached the sources') { throw } }
$ai = Invoke-RestMethod "$base/app/roombook-panel/info"
Write-Host "RoomBook: door book and end OK, door panel kept to its room; RoomBook Panel app in the install: $($ai.available) (version $($ai.versionName))"
Invoke-RestMethod -Method Delete "$base/api/spaces/$($sp.id)" -WebSession $s | Out-Null

Write-Host "=== 0.9: bring your own meeting (room media window in Edge)"
Invoke-RestMethod -Method Put "$base/api/room/byom" -ContentType 'application/json' -WebSession $s -Body '{"on":true}' | Out-Null
$bv = $null
for ($i = 0; $i -lt 20; $i++) { Start-Sleep -Seconds 2; $bv = (Invoke-RestMethod "$base/api/room" -WebSession $s).byom; if ($bv.roomPage) { break } }
Write-Host "room media window online: $($bv.roomPage); browser note: $($bv.browser); cameras: $(($bv.devices.cams) -join ', '); microphones: $(($bv.devices.mics) -join ', '); speakers: $(($bv.devices.speakers) -join ', ')"
if (-not $bv.roomPage) { Write-Warning 'room media window did not come online (Edge missing on this machine?)' }
Invoke-RestMethod -Method Put "$base/api/room/byom" -ContentType 'application/json' -WebSession $s -Body '{"on":false}' | Out-Null

Write-Host "=== 0.9: drawing page"
$dr = Invoke-WebRequest "$base/draw" -UseBasicParsing
if ($dr.StatusCode -ne 200 -or $dr.Content -notmatch 'ws/ink') { throw 'drawing page missing' }
Write-Host 'drawing page served'

Write-Host "=== 0.8: hardware check"
$hc = Invoke-RestMethod "$base/api/hwcheck" -WebSession $s
Write-Host "verdict: $($hc.verdict) - $($hc.summary)"
$hc.items | ForEach-Object { Write-Host ("  [{0}] {1}: {2}" -f $_.result, $_.area, $_.detail) }
if (-not ($hc.items | Where-Object { $_.area -eq 'Graphics card' })) { throw 'hardware check did not list a graphics card' }

Write-Host "=== 0.8: several walls (the split desktop reports two outputs)"
$outs = (Invoke-RestMethod "$base/api/state" -WebSession $s).engine.status.outputs
Write-Host ("outputs: " + (($outs | ForEach-Object { "$($_.name) $($_.x),$($_.y) $($_.w)x$($_.h)" }) -join ' | '))
$left = ($outs | Where-Object { $_.name -like '*-L' }).name; $right = ($outs | Where-Object { $_.name -like '*-R' }).name
Invoke-RestMethod -Method Put "$base/api/wall" -ContentType 'application/json' -WebSession $s -Body (@{ id = 'main'; name = 'Main wall'; cols = 2; rows = 2; dw = 1920; dh = 1080; bg = '#000000'; monitors = @($left) } | ConvertTo-Json) | Out-Null
$w2 = Invoke-RestMethod -Method Post "$base/api/walls" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Lobby wall'; cols = 1; rows = 1; dw = 1920; dh = 1080; bg = '#000000'; monitors = @($right) } | ConvertTo-Json)
$l2 = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Lobby bars'; wallId = $w2.id; wins = @(@{ src = 'p-bars'; x = 0; y = 0; w = 1920; h = 1080 }) } | ConvertTo-Json -Depth 4)
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $l2.id } | ConvertTo-Json) | Out-Null
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body '{"id":"L-ident"}' | Out-Null
Start-Sleep -Seconds 6
$bmp = New-Object System.Drawing.Bitmap $vs.Width, $vs.Height
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($vs.Left, $vs.Top, 0, 0, $bmp.Size); $g.Dispose()
$bmp.Save((Join-Path (Get-Location) 'wall-desktop-two-walls.png'), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
Invoke-WebRequest "$base/api/engine/snapshot?w=960&wall=$($w2.id)" -WebSession $s -OutFile wall-snapshot-11-lobby-wall.jpg
$c = Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"LAYOUT LIST"}'; Write-Host $c.reply
Invoke-RestMethod -Method Delete "$base/api/walls/$($w2.id)" -WebSession $s | Out-Null
Invoke-RestMethod -Method Put "$base/api/wall" -ContentType 'application/json' -WebSession $s -Body '{"id":"main","name":"Main wall","cols":2,"rows":2,"dw":1920,"dh":1080,"bg":"#000000","monitors":[]}' | Out-Null

Invoke-RestMethod -Method Put "$base/api/settings" -ContentType 'application/json' -WebSession $s -Body '{"engineMode":"auto"}' | Out-Null
Remove-Item Env:WALLPRO_SPLIT_TEST

Write-Host "=== 0.8: ONVIF camera discovery and pan/tilt/zoom (simulated camera)"
$mock = Start-Process python -ArgumentList 'tools/onvif-mock.py', '--port', '8099' -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 3
$cams = Invoke-RestMethod -Method Post "$base/api/onvif/discover" -WebSession $s
Write-Host ("discovered: " + (($cams | ForEach-Object { "$($_.name) ($($_.hardware)) $($_.xaddr)" }) -join '; '))
$xa = if ($cams) { $cams[0].xaddr } else { 'http://127.0.0.1:8099/onvif/device_service' }
try { Invoke-RestMethod -Method Post "$base/api/onvif/inspect" -ContentType 'application/json' -WebSession $s -Body (@{ xaddr = $xa; user = 'admin'; password = 'wrong' } | ConvertTo-Json) | Out-Null; Write-Host 'wrong password accepted?!' }
catch { Write-Host "wrong password refused: OK" }
$cam = Invoke-RestMethod -Method Post "$base/api/onvif/add" -ContentType 'application/json' -WebSession $s -Body (@{ xaddr = $xa; user = 'admin'; password = 'cam123'; profile = 'sub'; name = 'Smoke PTZ' } | ConvertTo-Json)
Write-Host ("added {0}: {1} ptz={2}" -f $cam.name, $cam.addr, $cam.ptz)
Invoke-RestMethod -Method Post "$base/api/sources/$($cam.id)/ptz" -ContentType 'application/json' -WebSession $s -Body '{"action":"move","pan":0.4,"tilt":0.2}' | Out-Null
$cam = Invoke-RestMethod 'http://127.0.0.1:8099/state'; Write-Host ("camera moving: pan {0} tilt {1}" -f $cam.moving.pan, $cam.moving.tilt)
$r = Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"PTZ \"Smoke PTZ\" PRESET Stage"}'; Write-Host $r.reply
$cam = Invoke-RestMethod 'http://127.0.0.1:8099/state'; Write-Host ("camera calls: " + ($cam.calls -join ','))
Stop-Process -Id $mock.Id -Force -ErrorAction SilentlyContinue

Write-Host "=== 0.8: alarm triggers"
$key = (Invoke-RestMethod "$base/api/state" -WebSession $s).settings.apiKey
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body '{"id":"L-test"}' | Out-Null
Invoke-RestMethod -Method Post "$base/api/alarms" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Fire zone 3'; trigger = 'webhook'; layout = 'L-test'; highlight = @('p-bars', 'p-grid'); commands = @('AUDIO VOLUME 70'); priority = 2 } | ConvertTo-Json) | Out-Null
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body '{"id":"L-ident"}' | Out-Null
$r = Invoke-RestMethod -Method Post "$base/api/alarm/Fire%20zone%203?key=$key&reason=Smoke%20detector%20D12"
Start-Sleep -Seconds 4
$stAl = Invoke-RestMethod "$base/api/status" -WebSession $s
Write-Host ("alarm {0}; wall shows {1}" -f $r.state, $stAl.layout)
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-10-alarm.jpg
$t = Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"ALARMS?"}'; Write-Host $t.reply
Invoke-RestMethod "$base/api/alarm/Fire%20zone%203?key=$key&state=clear" | Out-Null
Start-Sleep -Seconds 2
Write-Host ("after clear the wall shows {0}" -f (Invoke-RestMethod "$base/api/status" -WebSession $s).layout)

Write-Host "=== 1.0: LED wall (LED area inside each output) and the LED cabinets pattern"
$w0 = (Invoke-RestMethod "$base/api/state" -WebSession $s).wall
$ledw = @{ id = 'main'; name = $w0.name; cols = 2; rows = 2; dw = 1536; dh = 576; bg = '#000000'; bezel = 0; led = $true; outW = 1920; outH = 1080; ledX = 0; ledY = 0; cabW = 192; cabH = 192 }
$r = Invoke-RestMethod -Method Put "$base/api/wall" -ContentType 'application/json' -WebSession $s -Body ($ledw | ConvertTo-Json)
Write-Host ("LED wall: {0}x{1} LED areas of {2}x{3} in {4}x{5} outputs, cabinets {6}x{7}" -f $r.cols, $r.rows, $r.dw, $r.dh, $r.outW, $r.outH, $r.cabW, $r.cabH)
try { Invoke-RestMethod -Method Put "$base/api/wall" -ContentType 'application/json' -WebSession $s -Body (($ledw + @{ ledX = 800 }) | ConvertTo-Json) | Out-Null; throw "an LED area outside the output was accepted" } catch { if ($_.Exception.Message -like '*was accepted*') { throw }; Write-Host "LED area that does not fit refused: OK" }
$layL = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke LED cabinets'; desc = ''; wins = @(@{ src = 'p-cab'; x = 0; y = 0; w = 3072; h = 1152; z = 1; cap = $false }) } | ConvertTo-Json -Depth 5)
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $layL.id } | ConvertTo-Json) | Out-Null
Start-Sleep -Seconds 4
Invoke-WebRequest "$base/api/engine/snapshot?w=1536" -WebSession $s -OutFile wall-snapshot-14-led-cabinets.jpg
$st14 = Invoke-RestMethod "$base/api/state" -WebSession $s; Write-Host ("engine fps with LED wall: {0}" -f $st14.engine.status.fps)
Invoke-RestMethod -Method Put "$base/api/wall" -ContentType 'application/json' -WebSession $s -Body (@{ id = 'main'; name = $w0.name; cols = $w0.cols; rows = $w0.rows; dw = 1920; dh = 1080; bg = $w0.bg; bezel = 0; led = $false } | ConvertTo-Json) | Out-Null

Write-Host "=== 1.0: video loop setting, restart/pause/play, live previews"
Invoke-RestMethod -Method Put "$base/api/sources/$($video.id)" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Sample video'; type = 'media'; addr = $video.addr; loop = $false } | ConvertTo-Json) | Out-Null
foreach ($act in 'pause', 'play', 'restart') { $r = Invoke-RestMethod -Method Post "$base/api/sources/$($video.id)/playback" -ContentType 'application/json' -WebSession $s -Body (@{ action = $act } | ConvertTo-Json); Write-Host "video ${act}: $($r.ok)" }
Invoke-WebRequest "$base/api/sources/$($video.id)/picture?w=160&thumb=1" -WebSession $s -OutFile wall-snapshot-13-video-thumb.jpg
Invoke-RestMethod -Method Put "$base/api/sources/$($video.id)" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Sample video'; type = 'media'; addr = $video.addr; loop = $true } | ConvertTo-Json) | Out-Null

Write-Host "=== 1.1: web page controls"
$eng = (Invoke-RestMethod "$base/api/state" -WebSession $s).engine
Write-Host ("engine before web controls: connected={0} restarts={1}" -f $eng.connected, $eng.restarts)
for ($i = 0; $i -lt 30 -and -not $eng.connected; $i++) { Start-Sleep 1; $eng = (Invoke-RestMethod "$base/api/state" -WebSession $s).engine }
if ($eng.restarts -gt 0) { Write-Host "::warning::The wall engine was restarted $($eng.restarts) time(s) during the smoke test" }
for ($i = 0; $i -lt 20; $i++) { $ws0 = (Invoke-RestMethod "$base/api/state" -WebSession $s).sources | Where-Object { $_.id -eq $web.id }; if ($ws0.state -eq 'playing') { break }; Start-Sleep 1 }
Start-Sleep -Seconds 3
Invoke-WebRequest "$base/api/sources/$($web.id)/picture?w=640" -WebSession $s -OutFile wall-snapshot-15-web-before.jpg
foreach ($b in @(@{ action = 'zoom'; zoom = 200 }, @{ action = 'scroll'; dy = 300 }, @{ action = 'pause' }, @{ action = 'hard' })) {
  $r = Invoke-RestMethod -Method Post "$base/api/sources/$($web.id)/web" -ContentType 'application/json' -WebSession $s -Body ($b | ConvertTo-Json); Write-Host "web $($b.action): $($r.ok)"
}
Start-Sleep -Seconds 4
Invoke-WebRequest "$base/api/sources/$($web.id)/picture?w=640" -WebSession $s -OutFile wall-snapshot-16-web-zoomed.jpg
$ws = (Invoke-RestMethod "$base/api/state" -WebSession $s).sources | Where-Object { $_.id -eq $web.id }; Write-Host "web page status: $($ws.state) $($ws.fmt)"
foreach ($act in 'zoomreset', 'resume', 'home') { Invoke-RestMethod -Method Post "$base/api/sources/$($web.id)/web" -ContentType 'application/json' -WebSession $s -Body (@{ action = $act } | ConvertTo-Json) | Out-Null }

Write-Host "=== web page control: mouse and keyboard on a busy page"
# The self-test page repaints all the time (like a video) and reports clicks, typed text and focus in its title,
# which comes back in the source detail of each picture.
$kt = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Control test page'; type = 'web'; addr = "$base/selftest/web-control.html"; width = 1920; height = 1080 } | ConvertTo-Json)
$kw = [Diagnostics.Stopwatch]::StartNew()
function KvmDetail { $r = Invoke-WebRequest "$base/api/sources/$($kt.id)/picture?w=320" -WebSession $s; [uri]::UnescapeDataString([string]$r.Headers['X-Source-Detail']) }
function KvmSend($events) { Invoke-RestMethod -Method Post "$base/api/sources/$($kt.id)/input" -ContentType 'application/json' -WebSession $s -Body (@{ events = $events } | ConvertTo-Json -Depth 5) | Out-Null }
$d = ''
for ($i = 0; $i -lt 60 -and $d -notmatch 'clicks='; $i++) { $d = KvmDetail; if ($d -notmatch 'clicks=') { Start-Sleep -Milliseconds 500 } }
Write-Host ("page loaded after {0:N1} s: {1}" -f ($kw.ElapsedMilliseconds / 1000), $d)
$kw.Restart(); $srv = @(); for ($i = 0; $i -lt 5; $i++) { $r = Invoke-WebRequest "$base/api/sources/$($kt.id)/picture?w=320" -WebSession $s; $srv += ($r.Headers['X-Elapsed-Ms'] -join '') }
Write-Host ("one picture round trip: {0} ms (server: {1} ms)" -f [int]($kw.ElapsedMilliseconds / 5), ($srv -join ', '))
Write-Host ("machine: {0} cores, engine CPU {1:N0} s" -f [Environment]::ProcessorCount, (Get-Process WallEngine -ErrorAction SilentlyContinue | Select-Object -First 1).CPU)
# Exact delays on the server clock: the input call returns `at`, the page reports each click and key to /selftest/hit.
function KvmAt($events) { (Invoke-RestMethod -Method Post "$base/api/sources/$($kt.id)/input" -ContentType 'application/json' -WebSession $s -Body (@{ events = $events } | ConvertTo-Json -Depth 5)).at }
function Hits { (Invoke-RestMethod "$base/selftest/hits") | ForEach-Object { $_ } }   # one item per report
$lat = @()
for ($i = 1; $i -le 5; $i++) {
  $at = KvmAt @(@{ k = 'move'; x = 0.15; y = 0.18 }, @{ k = 'down'; b = 0; x = 0.15; y = 0.18 }, @{ k = 'up'; b = 0; x = 0.15; y = 0.18 })
  $h = $null; $kw.Restart()
  while (-not $h -and $kw.ElapsedMilliseconds -lt 15000) { $h = Hits | Where-Object { $_.kind -eq 'click' -and $_.at -ge $at } | Select-Object -First 1; if (-not $h) { Start-Sleep -Milliseconds 100 } }
  $lat += $(if ($h) { [long]$h.at - [long]$at } else { -1 })
}
Write-Host ("click reached the page after: {0} ms (server clock; -1 = not in 15 s)" -f ($lat -join ', '))
KvmSend @(@{ k = 'down'; b = 0; x = 0.2; y = 0.4 }, @{ k = 'up'; b = 0; x = 0.2; y = 0.4 })
Start-Sleep -Milliseconds 500
$evs = @(); foreach ($ch in 'wallpro'.ToCharArray()) { $c = [string]$ch; $evs += @{ k = 'key'; code = 'Key' + $c.ToUpper(); key = $c; down = $true }; $evs += @{ k = 'key'; code = 'Key' + $c.ToUpper(); key = $c; down = $false } }
$at = KvmAt $evs
$kw.Restart(); $keys = @()
while ($keys.Count -lt 7 -and $kw.ElapsedMilliseconds -lt 15000) { $keys = @(Hits | Where-Object { $_.kind -eq 'key' -and $_.at -ge $at }); if ($keys.Count -lt 7) { Start-Sleep -Milliseconds 100 } }
Write-Host ("typing: {0} of 7 keys reached the page, the last after {1} ms (server clock)" -f $keys.Count, $(if ($keys.Count) { [long]($keys | Measure-Object -Property at -Maximum).Maximum - [long]$at } else { -1 }))
Start-Sleep -Seconds 1
Write-Host ("page says: {0}" -f (KvmDetail))
Get-Content "$env:ProgramData\Hipersign\WallPro\engine.log" -ErrorAction SilentlyContinue | Select-String 'Web input|Slow engine loop|Web page frames' | Select-Object -Last 14 | ForEach-Object { Write-Host ("  engine: " + $_.Line) }
Invoke-WebRequest "$base/api/sources/$($kt.id)/picture?w=960" -WebSession $s -OutFile wall-snapshot-19-web-control.jpg
# 2 Jan 2027: every web page taken off the wall left 8 MB in the engine (10.7 GB after a night with a layout tour).
# The page comes and goes 20 times after 5 rounds of warming up. A warning, not a stop: read it after the build.
$lmWas = (Invoke-RestMethod "$base/api/state" -WebSession $s).onWall
$lm1 = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Memory: page'; desc = ''; wins = @(@{ src = $kt.id; x = 0; y = 0; w = 1920; h = 1080 }) } | ConvertTo-Json -Depth 4)
$lm0 = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Memory: bars'; desc = ''; wins = @(@{ src = 'p-bars'; x = 0; y = 0; w = 1920; h = 1080 }) } | ConvertTo-Json -Depth 4)
function EngMb { [int](((Get-Process WallEngine | Select-Object -First 1).PrivateMemorySize64) / 1MB) }
$played = 0; $mb = 0
foreach ($i in 1..25) {
  Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $lm1.id } | ConvertTo-Json) | Out-Null; Start-Sleep -Seconds 4
  if (((Invoke-RestMethod "$base/api/state" -WebSession $s).engine.status.sources | Where-Object { $_.id -eq $kt.id }).state -eq 'playing') { $played++ }
  Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $lm0.id } | ConvertTo-Json) | Out-Null; Start-Sleep -Seconds 1
  if ($i -eq 5) { Start-Sleep -Seconds 3; $mb = EngMb }
}
Start-Sleep -Seconds 4; $mb2 = EngMb
Write-Host "web page on and off the wall 20 times ($played of 25 played): engine memory $mb -> $mb2 MB"
if ($mb2 - $mb -gt 80) { Write-Host "::warning::The engine grew by $($mb2 - $mb) MB while a web page came and went 20 times" }
if ($played -lt 20) { Write-Host "::warning::The web page played only $played of 25 times: the memory check says little" }
# The layout on the wall cannot be deleted (this stopped the whole test in build 0.9.292): the one from before comes back first.
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $lmWas } | ConvertTo-Json) | Out-Null
foreach ($l in $lm1, $lm0) { Invoke-RestMethod -Method Delete "$base/api/layouts/$($l.id)" -WebSession $s | Out-Null }
Invoke-RestMethod -Method Delete "$base/api/sources/$($kt.id)" -WebSession $s | Out-Null
Write-Host "=== 1.4: a page's own full screen (player button, console 'Video full screen')"
# Uses the engine's own full-screen state (the source detail); the page title is only read when a page loads.
# Fails at the end of the test (after every other section has run).
$fsSrc = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Full-screen test page'; type = 'web'; addr = "$base/selftest/fullscreen.html"; width = 1920; height = 1080 } | ConvertTo-Json)
$fsDetail = { [uri]::UnescapeDataString([string](Invoke-WebRequest "$base/api/sources/$($fsSrc.id)/picture?w=640" -WebSession $s).Headers['X-Source-Detail']) }
for ($i = 0; $i -lt 30; $i++) { if ((& $fsDetail) -match 'fs=none') { break }; Start-Sleep -Milliseconds 500 }
$fsSteps = @(
  @{ n = 'console button on'; do = { Invoke-RestMethod -Method Post "$base/api/sources/$($fsSrc.id)/web" -ContentType 'application/json' -WebSession $s -Body '{"action":"fullvideo"}' | Out-Null }; want = 'video full screen' },
  @{ n = 'console button off'; do = { Invoke-RestMethod -Method Post "$base/api/sources/$($fsSrc.id)/web" -ContentType 'application/json' -WebSession $s -Body '{"action":"fullvideo"}' | Out-Null }; want = '^(?!.*video full screen)' },
  @{ n = 'page button (a click on the wall)'; do = { Invoke-RestMethod -Method Post "$base/api/sources/$($fsSrc.id)/input" -ContentType 'application/json' -WebSession $s -Body (@{ events = @(@{ k = 'move'; x = 0.72; y = 0.37 }, @{ k = 'down'; b = 0; x = 0.72; y = 0.37 }, @{ k = 'up'; b = 0; x = 0.72; y = 0.37 }) } | ConvertTo-Json -Depth 5) | Out-Null }; want = 'video full screen' }
)
$fsOk = $true; $k = 24
foreach ($fst in $fsSteps) {
  & $fst.do; $d = ''
  for ($i = 0; $i -lt 16; $i++) { Start-Sleep -Milliseconds 500; $d = & $fsDetail; if ($d -match $fst.want) { break } }
  $hit = $d -match $fst.want
  Write-Host ("full screen, {0}: {1} -> {2}" -f $fst.n, $(if ($hit) { 'ok' } else { 'WRONG' }), $d)
  Invoke-WebRequest "$base/api/sources/$($fsSrc.id)/picture?w=640" -WebSession $s -OutFile ("wall-snapshot-{0}-fullscreen-{1}.jpg" -f $k++, ($fst.n -replace '[^a-z]+', '-'))
  if (-not $hit) { $fsOk = $false }
}
Get-Content "$env:ProgramData\Hipersign\WallPro\engine.log" -ErrorAction SilentlyContinue | Select-String 'Web page full screen' | Select-Object -Last 4 | ForEach-Object { Write-Host ("  engine: " + $_.Line) }
Invoke-RestMethod -Method Delete "$base/api/sources/$($fsSrc.id)" -WebSession $s | Out-Null
# A real YouTube player (needs the internet): pictures before and after a click on the video and the K key (play/pause).
try {
  $yt = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'YouTube test'; type = 'web'; addr = 'https://www.youtube.com/watch?v=aqz-KE-bpKQ'; width = 1920; height = 1080 } | ConvertTo-Json)
  $ytPic = { param($n) Invoke-WebRequest "$base/api/sources/$($yt.id)/picture?w=960" -WebSession $s -OutFile "wall-snapshot-$n.jpg" }
  for ($i = 0; $i -lt 40; $i++) { $r = Invoke-WebRequest "$base/api/sources/$($yt.id)/picture?w=320" -WebSession $s; if ($r.Headers['X-Source-State'] -eq 'playing') { break }; Start-Sleep -Milliseconds 500 }
  Start-Sleep -Seconds 12
  & $ytPic '20-youtube-loaded'
  Write-Host ("YouTube: {0}" -f [uri]::UnescapeDataString([string](Invoke-WebRequest "$base/api/sources/$($yt.id)/picture?w=320" -WebSession $s).Headers['X-Source-Detail']))
  Invoke-RestMethod -Method Post "$base/api/sources/$($yt.id)/input" -ContentType 'application/json' -WebSession $s -Body (@{ events = @(@{ k = 'move'; x = 0.33; y = 0.35 }, @{ k = 'down'; b = 0; x = 0.33; y = 0.35 }, @{ k = 'up'; b = 0; x = 0.33; y = 0.35 }) } | ConvertTo-Json -Depth 5) | Out-Null
  Start-Sleep -Seconds 3
  & $ytPic '21-youtube-after-click'
  Invoke-RestMethod -Method Post "$base/api/sources/$($yt.id)/input" -ContentType 'application/json' -WebSession $s -Body (@{ events = @(@{ k = 'key'; code = 'KeyK'; key = 'k'; down = $true }, @{ k = 'key'; code = 'KeyK'; key = 'k'; down = $false }) } | ConvertTo-Json -Depth 5) | Out-Null
  Start-Sleep -Seconds 3
  & $ytPic '22-youtube-after-k'
  # YouTube's own full screen, from the console button: the page must keep answering (an earlier version locked it up).
  Invoke-RestMethod -Method Post "$base/api/sources/$($yt.id)/web" -ContentType 'application/json' -WebSession $s -Body '{"action":"fullvideo"}' | Out-Null
  Start-Sleep -Seconds 3
  & $ytPic '27-youtube-full-screen'
  Write-Host ("YouTube after 'Video full screen': {0}" -f [uri]::UnescapeDataString([string](Invoke-WebRequest "$base/api/sources/$($yt.id)/picture?w=320" -WebSession $s).Headers['X-Source-Detail']))
  Invoke-RestMethod -Method Delete "$base/api/sources/$($yt.id)" -WebSession $s | Out-Null
} catch { Write-Host "YouTube test skipped: $($_.Exception.Message)" }

$opFail = $null
Write-Host "=== 1.4: operator PC pointer on the wall (the Operator app's messages, sent from here)"
try {
  $tok = (Invoke-RestMethod -Method Post "$base/api/login" -ContentType 'application/json' -Body '{"username":"admin","password":"admin"}').token
  $ows = [System.Net.WebSockets.ClientWebSocket]::new(); $ows.Options.SetRequestHeader('Authorization', "Bearer $tok")
  $ows.ConnectAsync([uri]'ws://127.0.0.1:8080/ws/operator', [Threading.CancellationToken]::None).Wait()
  function OpSend($o) { $b = [Text.Encoding]::UTF8.GetBytes(($o | ConvertTo-Json -Compress)); $ows.SendAsync([ArraySegment[byte]]::new($b), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
  OpSend @{ t = 'hello'; machine = 'CI-OPERATOR'; version = 'ci'; edge = 'top'; wall = 'main'; screenW = 1920; screenH = 1080 }
  OpSend @{ t = 'enter'; at = 0.4 }
  for ($i = 0; $i -lt 30; $i++) { OpSend @{ t = 'move'; dx = 3; dy = -25 }; Start-Sleep -Milliseconds 20 }
  Start-Sleep -Seconds 1
  Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-23-operator-pointer.jpg
  $ops = (Invoke-RestMethod "$base/api/operators" -WebSession $s).pcs
  Write-Host ("operator PCs: " + (($ops | ForEach-Object { "{0} ({1}) onWall={2}" -f $_.machine, $_.user, $_.onWall }) -join '; '))
  OpSend @{ t = 'leave' }

  Write-Host "=== 1.5: operator node: an operator PC sends its screen to the wall (SRT, encrypted)"
  function OpRecv([string]$want, [int]$sec = 10) {
    $buf = [byte[]]::new(65536); $end = (Get-Date).AddSeconds($sec)
    while ((Get-Date) -lt $end) {
      $t = $ows.ReceiveAsync([ArraySegment[byte]]::new($buf), [Threading.CancellationToken]::None)
      if (-not $t.Wait(($end - (Get-Date)).TotalMilliseconds)) { return $null }
      $m = [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count) | ConvertFrom-Json
      if ($m.t -eq $want) { return $m }
    }
    return $null
  }
  OpSend @{ t = 'control'; on = $false }
  OpSend @{ t = 'send'; key = 'monitor:1'; label = 'Monitor 1'; w = 1280; h = 720 }
  $go = OpRecv 'send'
  if (-not $go) { throw "The controller did not answer the operator's send" }
  Write-Host ("sender source {0} '{1}' on UDP port {2}" -f $go.id, $go.name, $go.port)
  # The engine starts listening by itself once a PC sends (it is not on the wall yet).
  for ($i = 0; $i -lt 15; $i++) { $snd = (Invoke-RestMethod "$base/api/state" -WebSession $s).sources | Where-Object { $_.id -eq $go.id }; if ($snd.state -and $snd.state -ne 'idle') { break }; Start-Sleep 1 }
  Write-Host ("engine before the picture: {0} {1}" -f $snd.state, $snd.fmt)
  $ff = 'dist/operator/ffmpeg.exe'
  if (-not (Test-Path $ff)) { Write-Host "::warning::No screen sender (ffmpeg) in dist/operator; the picture test is skipped" }
  else {
    $sendOk = $false
    foreach ($enc in 'h264_mf', 'libopenh264') {
      $url = "srt://127.0.0.1:$($go.port)?mode=caller&latency=120000&pkt_size=1316&passphrase=$($go.pass)&pbkeylen=16"
      $ffp = Start-Process $ff -ArgumentList @('-hide_banner', '-loglevel', 'error', '-re', '-f', 'lavfi', '-i', 'testsrc2=size=1280x720:rate=30', '-t', '40', '-pix_fmt', 'yuv420p', '-c:v', $enc, '-b:v', '4000k', '-g', '60', '-an', '-f', 'mpegts', "`"$url`"") -PassThru -NoNewWindow -RedirectStandardError "sender-$enc.log"
      for ($i = 0; $i -lt 20; $i++) {
        Start-Sleep 1
        $snd = (Invoke-RestMethod "$base/api/state" -WebSession $s).sources | Where-Object { $_.id -eq $go.id }
        if ($snd.state -eq 'playing') { $sendOk = $true; break }
        if ($ffp.HasExited) { break }
      }
      Write-Host ("sender with {0}: {1} {2} | {3}" -f $enc, $snd.state, $snd.fmt, ((Get-Content "sender-$enc.log" -ErrorAction SilentlyContinue) -join ' ' ))
      if ($sendOk) {
        OpSend @{ t = 'sendinfo'; key = 'monitor:1'; what = 'Monitor 1'; w = 1280; h = 720; encoder = $enc }
        Start-Sleep 3
        Invoke-WebRequest "$base/api/sources/$($go.id)/picture?w=640" -WebSession $s -OutFile wall-snapshot-24-operator-screen.jpg
        # Control from the wall is refused while the operator has not allowed it.
        try { Invoke-RestMethod -Method Post "$base/api/sources/$($go.id)/input" -ContentType 'application/json' -WebSession $s -Body '{"events":[{"t":"click","x":0.5,"y":0.5}]}' | Out-Null; Write-Host "::warning::control of an operator PC was not refused" } catch { Write-Host "control refused while not allowed: OK" }
        Stop-Process -Id $ffp.Id -Force -ErrorAction SilentlyContinue; break
      }
      Stop-Process -Id $ffp.Id -Force -ErrorAction SilentlyContinue
    }
    # A sender with the wrong passphrase must not get a picture through.
    $bad = Start-Process $ff -ArgumentList @('-hide_banner', '-loglevel', 'error', '-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=30', '-t', '8', '-c:v', 'libopenh264', '-an', '-f', 'mpegts', "`"srt://127.0.0.1:$($go.port)?mode=caller&passphrase=0000000000000000&pbkeylen=16`"") -PassThru -NoNewWindow -RedirectStandardError sender-bad.log
    $bad.WaitForExit(15000) | Out-Null
    Write-Host ("wrong passphrase: exit {0} | {1}" -f $bad.ExitCode, ((Get-Content sender-bad.log -ErrorAction SilentlyContinue) -join ' '))
    if (-not $sendOk) { throw "The operator PC's screen did not play on the controller" }
  }
  OpSend @{ t = 'sendstop'; key = 'monitor:1' }
  try { Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body '{"name":"x","type":"sender","addr":"9100"}' | Out-Null; throw "An Operator PC source was made by hand" } catch { if ($_.Exception.Message -like '*by hand*') { throw }; Write-Host "hand-made Operator PC source refused: OK" }
  $ows.Dispose()
} catch { Write-Host "::error::operator test: $_"; $opFail = "$_" }

Write-Host "=== 1.1: folders, favourites, duplicate, lock, export and import"
Invoke-RestMethod -Method Post "$base/api/folders" -ContentType 'application/json' -WebSession $s -Body (@{ kind = 'source'; ids = @($web.id); folder = 'Lobby/Screens' } | ConvertTo-Json) | Out-Null
$fav = Invoke-RestMethod -Method Post "$base/api/me/favs" -ContentType 'application/json' -WebSession $s -Body (@{ id = $web.id; on = $true } | ConvertTo-Json); Write-Host "favourites: $($fav.favs -join ',')"
$dup = Invoke-RestMethod -Method Post "$base/api/sources/$($web.id)/duplicate" -WebSession $s; Write-Host "duplicate: $($dup.name) in $($dup.folder)"
Invoke-RestMethod -Method Post "$base/api/layouts/$($lay3.id)/lock" -ContentType 'application/json' -WebSession $s -Body '{"locked":true}' | Out-Null
try { Invoke-RestMethod -Method Delete "$base/api/layouts/$($lay3.id)" -WebSession $s | Out-Null; Write-Host "locked layout deleted (wrong)" } catch { Write-Host "locked layout kept: $($_.ErrorDetails.Message)" }
Invoke-RestMethod -Method Post "$base/api/layouts/$($lay3.id)/lock" -ContentType 'application/json' -WebSession $s -Body '{"locked":false}' | Out-Null
$exp = Invoke-RestMethod "$base/api/layouts/$($lay3.id)/export" -WebSession $s
$imp = Invoke-RestMethod -Method Post "$base/api/import" -ContentType 'application/json' -WebSession $s -Body ($exp | ConvertTo-Json -Depth 10)
Write-Host ("import: layout {0} with {1} windows; reused {2}; added {3}" -f $imp.layout.name, $imp.layout.windows, $imp.reused.Count, $imp.added.Count)
Invoke-RestMethod -Method Delete "$base/api/layouts/$($imp.layout.id)" -WebSession $s | Out-Null

Write-Host "=== 1.1: security basics"
Invoke-RestMethod -Method Put "$base/api/security" -ContentType 'application/json' -WebSession $s -Body '{"pwMinLen":10,"pwMix":true,"lockFails":3,"lockMinutes":1}' | Out-Null
try { Invoke-RestMethod -Method Post "$base/api/users" -ContentType 'application/json' -WebSession $s -Body '{"name":"Weak","username":"weak","role":"Operator","password":"weakpass"}' | Out-Null; Write-Host "weak password accepted (wrong)" } catch { Write-Host "weak password refused: $($_.ErrorDetails.Message)" }
$sec = (Invoke-RestMethod "$base/api/state" -WebSession $s).security; Write-Host ("https port {0}, certificate {1} until {2}" -f $sec.httpsPort, $sec.cert.subject, $sec.cert.expires)
Invoke-RestMethod -Method Put "$base/api/security" -ContentType 'application/json' -WebSession $s -Body '{"pwMinLen":8,"pwMix":false,"lockFails":5,"lockMinutes":5}' | Out-Null

Write-Host "=== 1.1: monthly schedules and maintenance"
$sm = Invoke-RestMethod -Method Post "$base/api/schedules" -ContentType 'application/json' -WebSession $s -Body '{"action":"command","cmd":"STATUS?","days":"M:1,15,L","time":"03:00","on":true}'; Write-Host "monthly schedule: $($sm.days) $($sm.cmd)"
Invoke-RestMethod -Method Delete "$base/api/schedules/$($sm.id)" -WebSession $s | Out-Null
$mt = Invoke-RestMethod -Method Put "$base/api/maintenance" -ContentType 'application/json' -WebSession $s -Body '{"minutes":10}'; Write-Host "maintenance: $($mt.maintenance)"
(Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"MAINTENANCE OFF"}').reply | Write-Host

Write-Host "=== 1.2: signal health"
$st12 = Invoke-RestMethod "$base/api/state" -WebSession $s
$st12.picture.PSObject.Properties | ForEach-Object { $n = ($st12.sources | Where-Object id -eq $_.Name).name; Write-Host ("picture {0}: still {1} s, black {2} s" -f $n, $_.Value.still, $_.Value.black) }
Write-Host ("missing displays: {0}" -f (@($st12.missingOutputs) -join ', '))
$fr = Invoke-RestMethod -Method Post "$base/api/alarms" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke frozen'; trigger = 'frozen'; source = $web.id; secs = 5; notify = $false; screensOn = $false } | ConvertTo-Json)
Invoke-RestMethod -Method Delete "$base/api/alarms/$($fr.id)" -WebSession $s | Out-Null

Write-Host "=== 1.2: picture controls"
# Test patterns are drawn as shapes; picture controls work on pictures (inputs, streams, videos, images), so use the image.
$winsP = @(
  @{ src = $bgimg.id; x = 0; y = 0; w = 1920; h = 1080; z = 1; cap = $true; label = 'As is' },
  @{ src = $bgimg.id; x = 1920; y = 0; w = 1920; h = 1080; z = 2; cap = $true; label = 'Grey, brighter, gamma'; sat = -100; bright = 30; gamma = 1.4 },
  @{ src = $bgimg.id; x = 0; y = 1080; w = 1920; h = 1080; z = 3; cap = $true; label = 'Hue 120, contrast, warm'; hue = 120; contrast = 40; temp = 60; sharp = 50 },
  @{ src = $bgimg.id; x = 1920; y = 1080; w = 1920; h = 1080; z = 4; cap = $true; label = 'Blue keyed out (black shows through)'; key = '#0a4a9a'; keyTol = 35 }
)
$layP = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke test 1.2 picture'; desc = ''; bg = '#802080'; wins = $winsP } | ConvertTo-Json -Depth 5)
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $layP.id } | ConvertTo-Json) | Out-Null
Start-Sleep -Seconds 4
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-17-picture-controls.jpg
Write-Host ("picture controls saved: sat={0} bright={1} gamma={2} key={3}" -f $layP.wins[1].sat, $layP.wins[1].bright, $layP.wins[1].gamma, $layP.wins[3].key)

Write-Host "=== 1.2: messages on the wall"
Invoke-RestMethod -Method Post "$base/api/message" -ContentType 'application/json' -WebSession $s -Body '{"text":"Fire drill at 15:00. Leave by the nearest exit.","style":"emergency","pos":"middle","minutes":5}' | Out-Null
Start-Sleep -Seconds 2
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-18-emergency-message.jpg
(Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"MESSAGE"}').reply | Write-Host
(Invoke-RestMethod -Method Post "$base/api/command" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"MESSAGE CLEAR"}').reply | Write-Host
$r = Invoke-RestMethod -Method Post "$base/api/sources/$($tick.id)/text" -ContentType 'application/json' -WebSession $s -Body '{"text":"Text set by a control system"}'; Write-Host "ticker text set: $($r.ok)"

Write-Host "=== 1.2: sound settings and meters"
$st13 = Invoke-RestMethod "$base/api/state" -WebSession $s
@($st13.engine.status.sources) | Where-Object { $_.peak -ne $null } | ForEach-Object { Write-Host ("meter {0}: {1} dB" -f $_.id, $_.peak) }
$winsA = @(@{ src = $video.id; x = 0; y = 0; w = 1920; h = 1080; z = 1; cap = $true; aud = $true; vol = 80; audioDelay = 120; audioPrio = 2 })
$layA = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke test 1.2 sound'; desc = ''; wins = $winsA } | ConvertTo-Json -Depth 5)
Write-Host ("sound window saved: vol={0} delay={1} priority={2}" -f $layA.wins[0].vol, $layA.wins[0].audioDelay, $layA.wins[0].audioPrio)

Write-Host "=== 1.0: idle screen (signage)"
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap 1280, 720; $g = [System.Drawing.Graphics]::FromImage($bmp); $g.Clear([System.Drawing.Color]::SteelBlue)
$g.DrawString('Idle screen test', (New-Object System.Drawing.Font 'Arial', 64), [System.Drawing.Brushes]::White, 80, 300); $bmp.Save("$PWD\sg-test.png", [System.Drawing.Imaging.ImageFormat]::Png)
$up = Invoke-RestMethod -Method Post "$base/api/media" -WebSession $s -Form @{ file = Get-Item "$PWD\sg-test.png"; name = 'Idle test picture' }
$body = @{ on = $true; afterMin = 0; from = '00:00'; to = '23:59'; days = 0..6; items = @(@{ kind = 'source'; src = $up.id; secs = 5 }, @{ kind = 'text'; title = 'Welcome'; text = 'Smoke test'; secs = 5 }) } | ConvertTo-Json -Depth 5
Invoke-RestMethod -Method Post "$base/api/room/end" -WebSession $s | Out-Null
Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body '{"id":"L-room"}' | Out-Null
$sg = Invoke-RestMethod -Method Put "$base/api/room/signage" -ContentType 'application/json' -WebSession $s -Body $body
Write-Host ("idle screen: {0} ({1} slides)" -f $sg.reason, $sg.items.Count)
Start-Sleep -Seconds 12
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-12-idle-screen.jpg
Invoke-RestMethod -Method Put "$base/api/room/signage" -ContentType 'application/json' -WebSession $s -Body '{"on":false}' | Out-Null

Write-Host "=== 1.3: recording"
$sw = [Diagnostics.Stopwatch]::StartNew()
$recW = Invoke-RestMethod -Method Post "$base/api/recordings" -ContentType 'application/json' -WebSession $s -Body '{"kind":"wall","name":"Smoke wall"}'
Write-Host ("wall: {0}x{1} at {2} fps with {3} (answered in {4} ms)" -f $recW.width, $recW.height, $recW.fps, $recW.encoder, $sw.ElapsedMilliseconds)
$sw.Restart(); Invoke-RestMethod "$base/api/state" -WebSession $s | Out-Null; Write-Host ("state while recording 4K: {0} ms; server CPU {1:N1} s" -f $sw.ElapsedMilliseconds, (Get-Process WallPro.Server -ErrorAction SilentlyContinue | Select-Object -First 1).CPU)
$recR = Invoke-RestMethod -Method Post "$base/api/recordings" -ContentType 'application/json' -WebSession $s -Body '{"kind":"region","x":0.5,"y":0,"w":0.5,"h":0.5,"name":"Smoke region"}'
$recS = Invoke-RestMethod -Method Post "$base/api/recordings" -ContentType 'application/json' -WebSession $s -Body (@{ kind = 'source'; source = $bgimg.id; name = 'Smoke source' } | ConvertTo-Json)
Start-Sleep -Seconds 8
$sw.Restart(); $lr = Invoke-WebRequest "$base/api/recordings" -WebSession $s; $live = $lr.Content | ConvertFrom-Json; Write-Host ("recordings list: {0} ms, of which the server {1} ms" -f $sw.ElapsedMilliseconds, ($lr.Headers['X-Elapsed-Ms'] -join ''))
Write-Host ("engine CPU {0:N1} s, server CPU {1:N1} s, cores {2}" -f (Get-Process WallEngine -ErrorAction SilentlyContinue | Select-Object -First 1).CPU, (Get-Process WallPro.Server -ErrorAction SilentlyContinue | Select-Object -First 1).CPU, [Environment]::ProcessorCount)
(Invoke-RestMethod "$base/api/logs?cat=Recording&limit=10" -WebSession $s) | ForEach-Object { Write-Host ("  log {0} {1}" -f $_.t, $_.ev) }
Write-Host ("running: " + (($live.recordings | Where-Object state -eq 'recording' | ForEach-Object { "{0} {1} frames" -f $_.name, $_.frames }) -join '; '))
$sw.Restart()
foreach ($r in @($recW, $recR, $recS)) { Invoke-RestMethod -Method Post "$base/api/recordings/$($r.id)/stop" -WebSession $s | Out-Null }
Write-Host ("stop calls: {0} ms" -f $sw.ElapsedMilliseconds)
# The engine closes the files in the background (the wall keeps drawing); wait until they are saved.
for ($i = 0; $i -lt 60; $i++) { $list = Invoke-RestMethod "$base/api/recordings" -WebSession $s; if (-not ($list.recordings | Where-Object saving)) { break }; Start-Sleep -Milliseconds 500 }
Write-Host ("saved after {0:N1} s" -f ($sw.ElapsedMilliseconds / 1000))
$gstRoots = @($env:GSTREAMER_1_0_ROOT_MSVC_X86_64, 'C:\Program Files\gstreamer\1.0\msvc_x86_64', 'C:\gstreamer\1.0\msvc_x86_64') | Where-Object { $_ -and (Test-Path $_) }
$disc = if ($gstRoots) { Get-ChildItem -Path $gstRoots -Filter gst-discoverer-1.0.exe -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1 } else { $null }
$recOk = $true
foreach ($r in @($recW, $recR, $recS)) {
  $x = $list.recordings | Where-Object id -eq $r.id
  $file = $x.files | Select-Object -First 1
  if (-not $file) { Write-Host ("{0}: NO FILE ({1})" -f $r.name, $x.error); $recOk = $false; continue }
  $path = Join-Path $list.storage.dir $file.name
  $bytes = [IO.File]::ReadAllBytes($path)
  $text = [Text.Encoding]::ASCII.GetString($bytes)
  $closed = $text.Contains('moov')
  $dur = if ($disc) { ((& $disc.FullName $path 2>&1 | Out-String) -split "`n" | Where-Object { $_ -match 'Duration' } | Select-Object -First 1) } else { 'no gst-discoverer' }
  # H.264 profile from the avcC box: 66 Baseline, 77 Main, 100 High play everywhere; 244 (High 4:4:4) does not.
  $ai = $text.IndexOf('avcC'); $prof = if ($ai -gt 0) { [int]$bytes[$ai + 5] } else { -1 }
  Write-Host ("{0}: {1} frames, {2} bytes, closed={3}, state={4}, H.264 profile {5}, {6}" -f $r.name, $x.frames, $bytes.Length, $closed, $x.state, $prof, ("$dur").Trim())
  if (-not $closed -or $bytes.Length -lt 20000 -or $x.frames -lt 50 -or $prof -notin 66, 77, 100) { $recOk = $false }
}
Write-Host ("sound: " + (($list.recordings | Where-Object { $_.id -in @($recW.id, $recR.id, $recS.id) } | ForEach-Object { "{0} asked={1} recorded={2}" -f $_.name, $_.sound, $_.hasSound }) -join '; '))
# 1.3 step 3: one MP4 of the whole region recording, one of 2 s to 6 s, and a part of the wall recording as a video source.
Invoke-RestMethod -Method Post "$base/api/recordings/$($recR.id)/export" -ContentType 'application/json' -WebSession $s -Body '{}' | Out-Null
Invoke-RestMethod -Method Post "$base/api/recordings/$($recR.id)/export" -ContentType 'application/json' -WebSession $s -Body '{"start":2,"end":6}' | Out-Null
Invoke-RestMethod -Method Post "$base/api/recordings/$($recW.id)/export" -ContentType 'application/json' -WebSession $s -Body '{"start":1,"end":5,"toWall":true,"name":"Smoke replay"}' | Out-Null
$sw.Restart()
for ($i = 0; $i -lt 120; $i++) {
  $list = Invoke-RestMethod "$base/api/recordings" -WebSession $s
  $xs = @($list.recordings | Where-Object { $_.id -in @($recR.id, $recW.id) } | ForEach-Object { $_.exports })
  if ($xs.Count -ge 3 -and -not ($xs | Where-Object state -eq 'working')) { break }
  Start-Sleep -Milliseconds 500
}
Write-Host ("exports finished after {0:N1} s" -f ($sw.ElapsedMilliseconds / 1000))
$recDir = $list.storage.dir
foreach ($r in @($recR, $recW)) {
  foreach ($x in @(($list.recordings | Where-Object id -eq $r.id).exports)) {
    $path = if ($x.forWall) { Join-Path (Join-Path (Split-Path $recDir) 'media') "rec-$($r.id)-$($x.id).mp4" } else { Join-Path $recDir "$($r.id).export-$($x.id).mp4" }
    $dur = if ($disc -and (Test-Path $path)) { ((& $disc.FullName $path 2>&1 | Out-String) -split "`n" | Where-Object { $_ -match 'Duration' } | Select-Object -First 1) } else { '' }
    Write-Host ("export {0}: {1} {2} bytes {3} {4}" -f $x.name, $x.state, $x.bytes, ("$dur").Trim(), $x.error)
    if ($x.state -ne 'done') { $recOk = $false }
    if ($x.forWall -and $x.state -eq 'done' -and $x.sourceId) {
      $src = (Invoke-RestMethod "$base/api/state" -WebSession $s).sources | Where-Object id -eq $x.sourceId
      Write-Host ("  as a video source: {0} ({1})" -f $src.name, $src.type)
      for ($k = 0; $k -lt 30; $k++) { $rp = Invoke-WebRequest "$base/api/sources/$($x.sourceId)/picture?w=640" -WebSession $s; if ($rp.Headers['X-Source-State'] -in 'playing', 'paused', 'ended') { break }; Start-Sleep -Milliseconds 500 }
      Invoke-WebRequest "$base/api/sources/$($x.sourceId)/picture?w=640" -WebSession $s -OutFile recording-replay-source.jpg
      Invoke-RestMethod -Method Delete "$base/api/sources/$($x.sourceId)" -WebSession $s | Out-Null
    }
  }
}
Copy-Item (Join-Path $list.storage.dir ($list.recordings | Where-Object id -eq $recR.id).files[0].name) recording-region.mp4 -ErrorAction SilentlyContinue
Invoke-WebRequest "$base/api/snapshot.png" -WebSession $s -OutFile recording-wall.png
$png = [IO.File]::ReadAllBytes((Resolve-Path recording-wall.png))
Write-Host ("wall PNG: {0} bytes, PNG={1}" -f $png.Length, ($png[1] -eq 0x50 -and $png[2] -eq 0x4E -and $png[3] -eq 0x47))
foreach ($r in @($recW, $recR, $recS)) { Invoke-RestMethod -Method Delete "$base/api/recordings/$($r.id)" -WebSession $s | Out-Null }
if (-not $recOk) { throw "A recording did not produce a playable MP4." }

Write-Host "=== 1.0: central management (this server reports to itself)"
Invoke-RestMethod -Method Put "$base/api/central" -ContentType 'application/json' -WebSession $s -Body '{"on":true,"name":"Smoke HQ"}' | Out-Null
$code = Invoke-RestMethod -Method Post "$base/api/fleet/codes" -ContentType 'application/json' -WebSession $s -Body '{"site":"Smoke site"}'
Write-Host ("code {0} for {1}" -f $code.code, $code.address)
$j = Invoke-RestMethod -Method Post "$base/api/central/join" -ContentType 'application/json' -WebSession $s -Body (@{ url = '127.0.0.1:8443'; code = $code.code } | ConvertTo-Json)
Write-Host ("joined {0}, connected={1}, certificate pinned={2}" -f $j.name, $j.connected, [bool]$j.pin)
try { Invoke-RestMethod -Method Post "https://127.0.0.1:8443/fleet/enrol" -SkipCertificateCheck -ContentType 'application/json' -Body (@{ code = $code.code; id = 'again-12345' } | ConvertTo-Json) | Out-Null; throw "a used code was accepted" } catch { if ($_.Exception.Message -like '*was accepted*') { throw }; Write-Host "used code refused: OK" }
Start-Sleep -Seconds 20
$f = Invoke-RestMethod "$base/api/fleet" -WebSession $s
$d = $f.devices | Select-Object -First 1
Write-Host ("Sites: {0} controller(s); {1} at {2}: online={3} engine={4} problems={5}" -f $f.devices.Count, $d.name, $d.site, $d.online, $d.status.engine.running, ($d.status.problems -join '; '))
$r = Invoke-RestMethod -Method Post "$base/api/fleet/$($d.id)/cmd" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"command","text":"STATUS"}'; Write-Host ("remote command: " + $r.text)
$r = Invoke-RestMethod -Method Post "$base/api/fleet/$($d.id)/cmd" -ContentType 'application/json' -WebSession $s -Body '{"cmd":"recall","id":"L-ident"}'; Write-Host ("remote recall: " + $r.text)
Invoke-WebRequest "$base/api/fleet/$($d.id)/thumb" -WebSession $s -OutFile wall-snapshot-11-central-thumb.jpg -ErrorAction SilentlyContinue
Write-Host ("usage CSV: " + ((Invoke-WebRequest "$base/api/fleet/usage?days=7&format=csv" -WebSession $s).Content -split "`n")[0])
Write-Host "=== 1.4: the controller's console through the central console (port 8090)"
$ru = (Invoke-RestMethod -Method Post "$base/api/fleet/$($d.id)/remote" -WebSession $s).url
$rs = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$page = Invoke-WebRequest $ru -WebSession $rs
$rst = Invoke-RestMethod 'http://127.0.0.1:8090/api/state' -WebSession $rs
$t0 = Get-Date; $js = Invoke-WebRequest 'http://127.0.0.1:8090/app.js' -WebSession $rs; $ms = [int]((Get-Date) - $t0).TotalMilliseconds
Write-Host ("remote console: page {0}, signed in as {1} ({2}), app.js {3} KB in {4} ms" -f $page.StatusCode, $rst.me.name, $rst.me.kind, [int]($js.RawContentLength / 1024), $ms)
if ($rst.me.kind -ne 'central') { throw "The remote console did not sign in through the central console." }
Invoke-RestMethod -Method Post "$base/api/central/leave" -WebSession $s | Out-Null
Invoke-RestMethod -Method Delete "$base/api/fleet/$($d.id)" -WebSession $s | Out-Null
if (-not $d.online) { throw "The controller did not come online on the central console." }

Write-Host "=== 1.0: EDID (helper service started by hand here; the installer installs it as a Windows service)"
$hp = Start-Process dist/server/WallPro.Server.exe -ArgumentList '--helper', '--console' -WorkingDirectory dist/server -PassThru
Start-Sleep -Seconds 4
$ed = Invoke-RestMethod "$base/api/edid" -WebSession $s
if ($ed.helperError) { Write-Host ("helper error: " + $ed.helperError) }
Write-Host ("helper={0} nvidia={1} ({2}) magewell={3} ({4}) outputs={5} inputs={6} presets={7}" -f $ed.helper, $ed.nvidia, $ed.nvidiaWhy, $ed.magewell, $ed.magewellWhy, @($ed.outputs).Count, @($ed.inputs).Count, @($ed.presets).Count)
Stop-Process -Id $hp.Id -Force -ErrorAction SilentlyContinue
$hl = Join-Path $env:ProgramData 'Hipersign\WallPro\edid\helper.log'; if (Test-Path $hl) { Get-Content $hl | Write-Host }
if (-not $ed.helper) { throw "The EDID helper did not answer." }

Write-Host "=== 1.5: display nodes (a network wall streamed to a node over SRT)"
$nodeFail = $null
try {
  $tok = (Invoke-RestMethod -Method Post "$base/api/login" -ContentType 'application/json' -Body '{"username":"admin","password":"admin"}').token
  $nw = Invoke-RestMethod -Method Post "$base/api/walls" -ContentType 'application/json' -WebSession $s -Body '{"name":"Lobby network wall","cols":2,"rows":1,"dw":1920,"dh":1080,"bg":"#000000","network":true}'
  Write-Host "network wall $($nw.id) network=$($nw.network)"
  $nws = [System.Net.WebSockets.ClientWebSocket]::new()
  $nws.ConnectAsync([Uri]($base.Replace('http', 'ws') + '/ws/node'), [Threading.CancellationToken]::None).Wait()
  function NSend($o) { $b = [Text.Encoding]::UTF8.GetBytes(($o | ConvertTo-Json -Compress)); $nws.SendAsync([ArraySegment[byte]]::new($b), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
  function NRecv([string]$want, [int]$sec = 15) {
    $buf = [byte[]]::new(65536); $end = (Get-Date).AddSeconds($sec)
    while ((Get-Date) -lt $end) {
      $t = $nws.ReceiveAsync([ArraySegment[byte]]::new($buf), [Threading.CancellationToken]::None)
      if (-not $t.Wait([Math]::Max(1, ($end - (Get-Date)).TotalMilliseconds))) { return $null }
      $m = [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count) | ConvertFrom-Json
      if ($m.t -eq $want) { return $m }
    }
    return $null
  }
  $nid = -join ((1..16) | ForEach-Object { '{0:x}' -f (Get-Random -Maximum 16) }); $nkey = [guid]::NewGuid().ToString('N')
  NSend @{ t = 'hello'; id = $nid; key = $nkey; machine = 'CI-NODE'; kind = 'windows'; version = 'ci'; screenW = 1920; screenH = 1080 }
  $pair = NRecv 'pair'; if (-not $pair) { throw "No pairing code for the node" }
  Write-Host "pairing code $($pair.code)"
  try { Invoke-RestMethod -Method Post "$base/api/nodes/$nid/approve" -ContentType 'application/json' -WebSession $s -Body '{"code":"000001"}' | Out-Null; if ($pair.code -ne '000001') { throw "approved with a wrong code" } } catch { if ($_.Exception.Message -like '*wrong code*') { throw } ; Write-Host "wrong code refused: OK" }
  Invoke-RestMethod -Method Post "$base/api/nodes/$nid/approve" -ContentType 'application/json' -WebSession $s -Body (@{ code = $pair.code; wall = $nw.id; col = 1; row = 0 } | ConvertTo-Json) | Out-Null
  $play = NRecv 'play'; if (-not $play) { throw "The approved node was not told to play" }
  Write-Host ("node plays '{0}' {1}x{2} from UDP port {3}" -f $play.label, $play.w, $play.h, $play.port)
  $live = $null
  for ($i = 0; $i -lt 40; $i++) { Start-Sleep 1; $nv = (Invoke-RestMethod "$base/api/nodes" -WebSession $s).nodes | Where-Object id -eq $nid; if ($nv.stream.live -and $nv.stream.frames -gt 10) { $live = $nv; break } }
  Write-Host ("controller stream: live={0} encoder={1} frames={2} error={3}" -f $nv.stream.live, $nv.stream.encoder, $nv.stream.frames, $nv.stream.error)
  if (-not $live) { throw "The controller did not start the node's stream" }
  $ff = 'dist/operator/ffmpeg.exe'
  if (Test-Path $ff) {
    $u = "srt://127.0.0.1:$($play.port)?mode=caller&passphrase=$($play.pass)&pbkeylen=16&latency=120000"
    $fp = Start-Process $ff -ArgumentList @('-hide_banner', '-loglevel', 'error', '-y', '-i', "`"$u`"", '-frames:v', '1', 'wall-snapshot-25-display-node.jpg') -PassThru -NoNewWindow -RedirectStandardError node-pull.log
    if (-not $fp.WaitForExit(30000)) { Stop-Process -Id $fp.Id -Force }
    Write-Host ("pulled a frame: {0} | {1}" -f (Test-Path wall-snapshot-25-display-node.jpg), ((Get-Content node-pull.log -ErrorAction SilentlyContinue) -join ' '))
    if (-not (Test-Path wall-snapshot-25-display-node.jpg)) { throw "No picture came out of the node's SRT stream" }
    $bp = Start-Process $ff -ArgumentList @('-hide_banner', '-loglevel', 'error', '-y', '-i', "`"srt://127.0.0.1:$($play.port)?mode=caller&passphrase=00000000000000000000&pbkeylen=16`"", '-frames:v', '1', 'node-bad.jpg') -PassThru -NoNewWindow -RedirectStandardError node-bad.log
    if (-not $bp.WaitForExit(20000)) { Stop-Process -Id $bp.Id -Force }
    if (Test-Path node-bad.jpg) { throw "The node stream played with a wrong passphrase" } else { Write-Host "wrong passphrase refused: OK" }
  } else { Write-Host "::warning::No ffmpeg; the node picture is not checked" }
  # A node with the right id but another key is refused.
  $evil = [System.Net.WebSockets.ClientWebSocket]::new(); $evil.ConnectAsync([Uri]($base.Replace('http', 'ws') + '/ws/node'), [Threading.CancellationToken]::None).Wait()
  $eb = [Text.Encoding]::UTF8.GetBytes((@{ t = 'hello'; id = $nid; key = ('x' * 32); machine = 'EVIL' } | ConvertTo-Json -Compress)); $evil.SendAsync([ArraySegment[byte]]::new($eb), 'Text', $true, [Threading.CancellationToken]::None).Wait()
  $buf = [byte[]]::new(4096); $er = $evil.ReceiveAsync([ArraySegment[byte]]::new($buf), [Threading.CancellationToken]::None); $er.Wait(8000) | Out-Null
  $em = [Text.Encoding]::UTF8.GetString($buf, 0, $er.Result.Count) | ConvertFrom-Json; Write-Host "other key: $($em.t)"; if ($em.t -ne 'denied') { throw "A node with another key was accepted" }
  $nws.Dispose(); $evil.Dispose()

  # The real Display Node app on this PC, with its engine as the player.
  if (Test-Path build/node/HipersignDisplayNode.exe) {
    New-Item -ItemType Directory -Force build/node/engine | Out-Null; Copy-Item dist/engine/* build/node/engine/ -Recurse -Force
    $napp = Start-Process build/node/HipersignDisplayNode.exe -ArgumentList '--controller', '127.0.0.1:8080' -PassThru
    $pend = $null
    for ($i = 0; $i -lt 30 -and -not $pend; $i++) { Start-Sleep 1; $pend = (Invoke-RestMethod "$base/api/nodes" -WebSession $s).nodes | Where-Object { -not $_.approved -and $_.online } | Select-Object -First 1 }
    if (-not $pend) { throw "The Display Node app did not ask to join" }
    Write-Host "Display Node app asks to join as $($pend.name), code $($pend.code)"
    Invoke-RestMethod -Method Post "$base/api/nodes/$($pend.id)/approve" -ContentType 'application/json' -WebSession $s -Body (@{ code = $pend.code; wall = $nw.id; col = 0; row = 0 } | ConvertTo-Json) | Out-Null
    $pl = $null
    for ($i = 0; $i -lt 60 -and -not $pl; $i++) { Start-Sleep 1; $nv = (Invoke-RestMethod "$base/api/nodes" -WebSession $s).nodes | Where-Object id -eq $pend.id; if ($nv.player.playing) { $pl = $nv } }
    Write-Host ("Display Node app: playing={0} fmt={1} error={2} | stream {3} {4}" -f $nv.player.playing, $nv.player.fmt, $nv.player.error, $nv.stream.encoder, $nv.stream.error)
    Invoke-RestMethod -Method Post "$base/api/nodes/$($pend.id)/identify" -WebSession $s | Out-Null
    Stop-Process -Id $napp.Id -Force -ErrorAction SilentlyContinue
    if (-not $pl) { throw "The Display Node app did not play its picture" }
  } else { Write-Host "::warning::Display Node app not built; only the stream was checked" }
  Invoke-RestMethod -Method Delete "$base/api/nodes/$nid" -WebSession $s | Out-Null
} catch { Write-Host "::error::display node test: $_"; $nodeFail = "$_" }
Get-Process HipersignDisplayNode -ErrorAction SilentlyContinue | Stop-Process -Force

Write-Host "=== 2 Jan 2027: capture pictures in YUY2, colours made by the graphics card"
# The engine checks each graphics card at its start (engine.log). Then, for a moment, every picture takes that way
# (yuv-test.txt makes the engine turn all of them into YUY2 first): the wall must look the same as before.
# Warnings only: nothing here stops the test. The engine is restarted twice.
$yuvFile = "$env:ProgramData\Hipersign\WallPro\yuv-test.txt"
function EngineUp([int]$sec) {
  for ($i = 0; $i -lt $sec; $i++) {
    try { $e = (Invoke-RestMethod "$base/api/state" -WebSession $s).engine; if ($e.connected -and $e.status.fps -gt 1) { return $true } } catch { }
    Start-Sleep -Seconds 1
  }
  return $false
}
function SourcePlays([string]$id, [int]$sec) {
  for ($i = 0; $i -lt $sec; $i++) {
    try { if (((Invoke-RestMethod "$base/api/state" -WebSession $s).engine.status.sources | Where-Object { $_.id -eq $id }).state -eq 'playing') { return $true } } catch { }
    Start-Sleep -Seconds 1
  }
  return $false
}
function WallDots([string]$file) {
  Invoke-WebRequest "$base/api/engine/snapshot?w=640" -WebSession $s -OutFile $file
  $b = New-Object System.Drawing.Bitmap (Join-Path (Get-Location) $file); $o = @()
  foreach ($fx in 0.1, 0.3, 0.5, 0.7, 0.9) { foreach ($fy in 0.2, 0.5, 0.8) { $c = $b.GetPixel([int]($b.Width * $fx), [int]($b.Height * $fy)); $o += $c.R, $c.G, $c.B } }
  $b.Dispose(); return $o
}
$ySrc = $null; $yLay = $null; $yWas = $null; $yRestarted = $false
try {
  Add-Type -AssemblyName System.Drawing
  $yl = Get-Content "$env:ProgramData\Hipersign\WallPro\engine.log" | Select-String 'Capture inputs' | Select-Object -Last 1
  Write-Host "the engine's check of the graphics card: $($yl.Line)"
  if ("$($yl.Line)" -notmatch 'YUY2') { Write-Host "::warning::YUY2 pictures: the graphics card here did not pass the engine's check" }
  $yWas = (Invoke-RestMethod "$base/api/state" -WebSession $s).onWall
  $ySrc = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'YUY2 check page'; type = 'web'; addr = "$base/" } | ConvertTo-Json)
  $yLay = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'YUY2 check'; desc = ''; wins = @(@{ src = $ySrc.id; x = 0; y = 0; w = 1920; h = 1080 }) } | ConvertTo-Json -Depth 4)
  Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $yLay.id } | ConvertTo-Json) | Out-Null
  if (-not (SourcePlays $ySrc.id 40)) { Write-Host "the page did not play: the check is left out" }
  else {
    Start-Sleep -Seconds 4
    $d0 = WallDots 'wall-snapshot-26-before-yuy2.jpg'
    Set-Content -Path $yuvFile -Value '1'
    try { Invoke-RestMethod -Method Post "$base/api/engine/restart" -WebSession $s | Out-Null; $yRestarted = $true }
    catch { Write-Host "the engine cannot be restarted here ($($_.ErrorDetails.Message)): the rest of this check is left out" }
    if ($yRestarted) {
      Start-Sleep -Seconds 3
      if (-not (EngineUp 60) -or -not (SourcePlays $ySrc.id 40)) { Write-Host "::warning::YUY2 pictures: the engine or the page did not come back with every picture in YUY2" }
      else {
        Start-Sleep -Seconds 5
        $d1 = WallDots 'wall-snapshot-27-through-yuy2.jpg'
        $worst = 0; $off = 0
        for ($i = 0; $i -lt $d0.Count; $i++) { $df = [Math]::Abs([int]$d0[$i] - [int]$d1[$i]); if ($df -gt $worst) { $worst = $df }; if ($df -gt 40) { $off++ } }
        Write-Host "the wall through YUY2 against before: worst difference $worst of 255 at $($d0.Count / 3) points, $off values off by more than 40"
        if ($off -gt 3) { Write-Host "::warning::YUY2 pictures: the wall does not look the same through YUY2 (compare wall-snapshot-26 and -27)" }
        $ylog = Get-Content "$env:ProgramData\Hipersign\WallPro\engine.log" | Select-String 'Capture inputs|full colour' | Select-Object -Last 3
        $ylog | ForEach-Object { Write-Host ("  engine: " + $_.Line) }
      }
    }
  }
} catch { Write-Host "::warning::YUY2 pictures: the check did not finish: $_" }
finally {
  try { Remove-Item $yuvFile -ErrorAction SilentlyContinue } catch { }
  if ($yRestarted) {
    try { Invoke-RestMethod -Method Post "$base/api/engine/restart" -WebSession $s | Out-Null } catch { }
    Start-Sleep -Seconds 3
    if (-not (EngineUp 90)) { Write-Host "::warning::The engine did not come back after the YUY2 check" }
  }
  try { if ($yWas) { Invoke-RestMethod -Method Post "$base/api/recall" -ContentType 'application/json' -WebSession $s -Body (@{ id = $yWas } | ConvertTo-Json) | Out-Null } } catch { }
  try { if ($yLay) { Invoke-RestMethod -Method Delete "$base/api/layouts/$($yLay.id)" -WebSession $s | Out-Null } } catch { }
  try { if ($ySrc) { Invoke-RestMethod -Method Delete "$base/api/sources/$($ySrc.id)" -WebSession $s | Out-Null } } catch { }
}
Write-Host "=== 0.8 / 11 Dec 2026: an expired key: the licence mark, and the product locked"
# Last, because an ended licence locks the product: its changes are refused from here on.
# An expired key (harmless to keep here) makes the engine draw the "Licence expired" mark on every display.
$lic2 = Invoke-RestMethod -Method Post "$base/api/licence" -ContentType 'application/json' -WebSession $s -Body (@{ key = 'HWP1.eyJpZCI6IkwtMEJGMzQ5OEIwOSIsImN1c3RvbWVyIjoiU21va2UgdGVzdCAoZXhwaXJlZCkiLCJlZGl0aW9uIjoiY29udHJvbGxlciIsImRpc3BsYXlzIjowLCJleHBpcmVzIjoiMjAyNi0wMS0wMSIsIm1hY2hpbmUiOiIqIiwiaXNzdWVkIjoiMjAyNi0xMS0yNiJ9.qPbwJ5S3XlvAjPf1rtfgygKM3VI-addnciV8gllaaOMK3CBmuh3Kc-IRSvPvxWNe2KjpXi2ofVrktNrCcwmK1A' } | ConvertTo-Json)
Write-Host ("after expired key: {0} | {1}" -f $lic2.state, $lic2.watermark)
Start-Sleep -Seconds 3
Invoke-WebRequest "$base/api/engine/snapshot?w=1280" -WebSession $s -OutFile wall-snapshot-9-licence-mark.jpg
$lockOk = $false
try { Invoke-RestMethod -Method Post "$base/api/route" -ContentType 'application/json' -WebSession $s -Body '{}' | Out-Null }
catch { $lockOk = $_.Exception.Response.StatusCode.value__ -eq 403 -and "$($_.ErrorDetails.Message)" -match 'locked' }
Write-Host ("after expired key, a routing change: {0}" -f $(if ($lockOk) { "refused (locked), as it should" } else { "NOT refused" }))

Write-Host "=== engine.log"
Get-Content "$env:ProgramData\Hipersign\WallPro\engine.log" -ErrorAction SilentlyContinue | Select-Object -Last 40 | Out-String | Write-Host
Stop-Process -Name WallPro.Server, WallEngine, WallRdp, uxplay -Force -ErrorAction SilentlyContinue
if ($rdpOk) { net user $rdpUser /delete | Out-Null }
if ($opFail) { throw "Operator node: $opFail" }
if ($nodeFail) { throw "Display nodes: $nodeFail" }
if (-not $lockOk) { throw "An expired licence did not lock the product (a routing change was not refused)." }
if (-not $fsOk) { throw "A page's own full screen did not fill the page (see 'full screen' above)." }
# Checked on the state read at the start (later sections reuse other variables).
if (-not $st.engine.connected) { throw "The wall engine did not connect to the control server." }
