# Smoke test on the GitHub Windows build machine: starts the real server and engine, adds a video file,
# a web page, a test pattern and (if Remote Desktop can be enabled on the runner) an RDP session,
# then reports what the engine says about each source and saves a picture of the wall.
# Only "engine connected" fails the build; everything else is reported for a person to read.
$ErrorActionPreference = 'Stop'
$env:WALLPRO_DATA = "$env:RUNNER_TEMP\wpdata"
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
if ($np) { Stop-Process -Id $np.Id -Force -ErrorAction SilentlyContinue }

Write-Host "=== 0.4: background picture, rotation, fade"
$bgimg = Invoke-RestMethod -Method Post "$base/api/media" -Form @{ file = Get-Item tests/assets/background.png; name = 'Background' } -WebSession $s
Invoke-RestMethod -Method Put "$base/api/settings" -ContentType 'application/json' -WebSession $s -Body '{"transitionMs":800}' | Out-Null
$wins3 = @(
  @{ src = $video.id; x = 300; y = 200; w = 1500; h = 844; z = 1; cap = $true; fit = 'fit' },
  @{ src = 'p-bars'; x = 2400; y = 100; w = 1080; h = 1920; z = 2; cap = $true; rotate = 90 },
  @{ src = $clock.id; x = 300; y = 1300; w = 1500; h = 600; z = 3; cap = $false; rotate = 180 }
)
$lay3 = Invoke-RestMethod -Method Post "$base/api/layouts" -ContentType 'application/json' -WebSession $s -Body (@{ name = 'Smoke test 0.4'; desc = ''; bgImage = $bgimg.id; wins = $wins3 } | ConvertTo-Json -Depth 5)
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
Write-Host "=== engine.log"
Get-Content "$env:ProgramData\Hipersign\WallPro\engine.log" -ErrorAction SilentlyContinue | Select-Object -Last 40 | Out-String | Write-Host
Stop-Process -Name WallPro.Server, WallEngine, WallRdp -Force -ErrorAction SilentlyContinue
if ($rdpOk) { net user $rdpUser /delete | Out-Null }
if (-not $st.engine.connected) { throw "The wall engine did not connect to the control server." }
