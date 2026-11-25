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
Write-Host "=== engine.log"
Get-Content "$env:ProgramData\Hipersign\WallPro\engine.log" -ErrorAction SilentlyContinue | Select-Object -Last 40 | Out-String | Write-Host
Stop-Process -Name WallPro.Server, WallEngine, WallRdp -Force -ErrorAction SilentlyContinue
if ($rdpOk) { net user $rdpUser /delete | Out-Null }
if (-not $st.engine.connected) { throw "The wall engine did not connect to the control server." }
