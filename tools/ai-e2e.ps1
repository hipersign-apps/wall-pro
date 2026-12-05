# 1.6 meeting-room AI, end to end on the GitHub Windows build machine (no graphics: the processor does the work).
# Starts the real server, installs a test-signed AI pack, downloads the two smallest models through the server,
# switches the AI on, runs "Test the AI", stops a program to see it come back, and switches the AI off.
param([Parameter(Mandatory)] [string]$Pack, [Parameter(Mandatory)] [string]$PubKey)
$ErrorActionPreference = 'Stop'
$data = "$env:RUNNER_TEMP\aidata"; New-Item -ItemType Directory -Force $data | Out-Null
$env:WALLPRO_DATA = $data
$env:WALLPRO_UPDATE_PUBKEY = $PubKey
# Captions: a recording played in real time stands in for the room microphone.
$env:WALLPRO_AI_AUDIO = "-re -stream_loop -1 -i `"$((Resolve-Path speech.wav).Path)`""
$base = 'http://127.0.0.1:8080'
$fail = @()
function Check($ok, $what) { if ($ok) { Write-Host "ok    $what" } else { Write-Host "FAIL  $what"; $script:fail += $what } }

$srv = Start-Process dist/server/WallPro.Server.exe -WorkingDirectory dist/server -PassThru -RedirectStandardOutput "$data\server.log" -RedirectStandardError "$data\server-err.log"
Start-Sleep -Seconds 15
$s = New-Object Microsoft.PowerShell.Commands.WebRequestSession
Invoke-RestMethod -Method Post "$base/api/login" -ContentType 'application/json' -Body '{"username":"admin","password":"admin"}' -WebSession $s | Out-Null
function Ai { Invoke-RestMethod "$base/api/ai" -WebSession $s }
function Put($b) { Invoke-RestMethod -Method Put "$base/api/ai" -ContentType 'application/json' -Body ($b | ConvertTo-Json) -WebSession $s }

try {
  $a = Ai
  Write-Host "Hardware: $($a.hardware.graphics) ($($a.hardware.kind)), $($a.hardware.memGb) GB, tier $($a.hardware.tier): $($a.hardware.advice)"
  Check (-not $a.runtime.installed) 'no AI pack at first'

  $r = Invoke-RestMethod -Method Post "$base/api/ai/pack" -Form @{ file = Get-Item $Pack } -WebSession $s
  Check ($r.version -like '1.6.0-test*') "AI pack installed ($($r.version))"
  Check ((Ai).runtime.installed) 'AI pack shows as installed'

  foreach ($m in 'speech-base', 'text-small') { Invoke-RestMethod -Method Post "$base/api/ai/models/$m/download" -WebSession $s | Out-Null }
  $deadline = (Get-Date).AddMinutes(20)
  do {
    Start-Sleep -Seconds 10; $a = Ai
    $want = $a.models | Where-Object { $_.id -in 'speech-base', 'text-small' }
    $want | ForEach-Object { if ($_.download) { Write-Host "  $($_.id): $($_.download.state) $([math]::Round(100 * $_.download.done / $_.download.total))% $($_.download.error)" } }
  } until (($want | Where-Object { -not $_.installed }).Count -eq 0 -or (Get-Date) -gt $deadline -or ($want | Where-Object { $_.download.state -eq 'error' }))
  Check (($want | Where-Object { -not $_.installed }).Count -eq 0) 'both models downloaded and checked'

  Put @{ on = $true; speechModel = 'speech-base'; textModel = 'text-small' } | Out-Null
  $deadline = (Get-Date).AddMinutes(5)
  do { Start-Sleep -Seconds 5; $a = Ai; Write-Host "  speech: $($a.speech.state) $($a.speech.detail) | text: $($a.text.state) $($a.text.detail)" }
  until (($a.speech.state -eq 'running' -and $a.text.state -eq 'running') -or (Get-Date) -gt $deadline)
  Check ($a.speech.state -eq 'running') "speech program running: $($a.speech.detail)"
  Check ($a.text.state -eq 'running') "text program running: $($a.text.detail)"
  if ($a.speech.state -ne 'running') { $a.speech.recent | ForEach-Object { Write-Host "    whisper: $_" } }
  if ($a.text.state -ne 'running') { $a.text.recent | ForEach-Object { Write-Host "    llama: $_" } }

  $t = Invoke-RestMethod -Method Post "$base/api/ai/test" -WebSession $s -TimeoutSec 600
  Write-Host "Test: speech $($t.speech)"; Write-Host "Test: text $($t.text)"
  Check ($t.speech -match 'country') 'the speech model heard the sample'
  Check ($t.text -like 'answered*' -and $t.text.Length -gt 15) 'the text model answered'

  # 1.6b captions during a meeting, 1.6c notes when it ends.
  Put @{ faces = $true; voiceCommands = $true } | Out-Null
  $t = Invoke-RestMethod -Method Post "$base/api/ai/commands/try" -ContentType 'application/json' -Body '{"text":"Wall Pro, side by side please"}' -WebSession $s
  Check ($t.command -eq 'layout-side') "a typed voice command is understood ($($t.command): $($t.result))"
  Invoke-RestMethod -Method Post "$base/api/room/start" -WebSession $s | Out-Null
  # 1.6e: three made-up people pass the camera (frames sent as the room's video-call page would).
  $frames = 'faceA.jpg', 'faceC.jpg', 'faceA.jpg', 'faceC.jpg', 'faceB.jpg', 'faceC.jpg', 'faceA.jpg', 'faceC.jpg'
  foreach ($f in $frames) { Invoke-RestMethod -Method Post "$base/api/ai/faces/frame" -InFile $f -ContentType 'image/jpeg' -WebSession $s | Out-Null; Start-Sleep -Seconds 4 }
  $fm = (Ai).faceModel; Write-Host "  faces: $($fm.state) $($fm.detail) $($fm.error)"
  $mt = @(Invoke-RestMethod "$base/api/ai/meetings" -WebSession $s)[0]
  Check ($mt.people -eq 3) "three people seen by the camera ($($mt.people))"
  # 1.7: counting people (counts only).
  $src = Invoke-RestMethod -Method Post "$base/api/sources" -ContentType 'application/json' -Body '{"type":"hdmi","name":"Room camera","uri":"Cam"}' -WebSession $s
  Invoke-RestMethod -Method Put "$base/api/room" -ContentType 'application/json' -Body (@{ camera = $src.id } | ConvertTo-Json) -WebSession $s | Out-Null
  Put @{ presence = $true } | Out-Null
  foreach ($i in 1..3) { Invoke-RestMethod -Method Post "$base/api/ai/faces/frame" -InFile faceA.jpg -ContentType 'image/jpeg' -WebSession $s | Out-Null; Start-Sleep -Seconds 6 }
  $people = (Invoke-RestMethod "$base/api/room" -WebSession $s).people
  Check ($people -eq 2) "two people counted in the room ($people)"
  # 1.7c: auto framing closes in on one person.
  Put @{ framing = $true } | Out-Null
  foreach ($i in 1..3) { Invoke-RestMethod -Method Post "$base/api/ai/faces/frame" -InFile faceB.jpg -ContentType 'image/jpeg' -WebSession $s | Out-Null; Start-Sleep -Seconds 3 }
  $fs = (Ai).framingStatus; Write-Host "  framing: $($fs.detail) crop $($fs.crop -join ',')"
  Check ((($fs.crop | Measure-Object -Sum).Sum) -gt 20) 'auto framing closes in on the person'
  Put @{ framing = $false } | Out-Null
  $heard = ''; $deadline = (Get-Date).AddSeconds(90)
  do { Start-Sleep -Seconds 3; $c = Invoke-RestMethod "$base/api/ai/captions" -WebSession $s; if ($c.lines) { $heard = $c.lines -join ' ' }; Write-Host "  captions: $($c.state) $($heard)" }
  until ($heard -match 'country' -or (Get-Date) -gt $deadline)
  Check ($c.on) 'captions start with the meeting'
  Check ($heard -match 'country') "captions heard the speech: $heard"
  # Notes need about 40 words: let the recording play on (the processor of the build machine is slow).
  $deadline = (Get-Date).AddMinutes(4)
  do { Start-Sleep -Seconds 10; $w = (@(Invoke-RestMethod "$base/api/ai/meetings" -WebSession $s)[0]).words; Write-Host "  transcript: $w words" } until ($w -ge 60 -or (Get-Date) -gt $deadline)
  Invoke-RestMethod -Method Post "$base/api/room/end" -WebSession $s | Out-Null
  $deadline = (Get-Date).AddMinutes(8)
  do { Start-Sleep -Seconds 10; $m = @(Invoke-RestMethod "$base/api/ai/meetings" -WebSession $s)[0]; Write-Host "  notes: $($m.notes) ($($m.words) words) $($m.error)" }
  until ($m.notes -in 'done', 'failed', 'short' -or (Get-Date) -gt $deadline)
  Check ($m.notes -eq 'done') "meeting notes written ($($m.notes) $($m.error))"
  Check ($m.speakers -eq 1) "one voice told apart in the recording ($($m.speakers))"
  $tr = Invoke-WebRequest "$base/api/ai/meetings/$($m.id)/transcript" -WebSession $s
  Check ($tr.Content -match 'Speaker 1: ') 'the transcript names the speaker'
  if ($m.notes -eq 'done') { $n = Invoke-RestMethod "$base/api/ai/meetings/$($m.id)/notes" -WebSession $s; Write-Host $n; Check ($n -match '## Summary' -and $n -match '## Action items') 'the notes have their sections' }
  Check ((Invoke-RestMethod "$base/api/ai/captions" -WebSession $s).on -eq $false) 'captions stop when the meeting ends'

  # 1.8: action items to Hipersign ERP (a stand-in ERP), ask the room, a shift report, the MCP server.
  $erp = Start-Process python -ArgumentList 'tools/frappe-mock.py', '8098' -PassThru -RedirectStandardOutput "$data\erp.log"
  Start-Sleep -Seconds 2
  Put @{ erpUrl = 'http://127.0.0.1:8098'; erpKey = 'testkey'; erpSecret = 'testsecret' } | Out-Null
  $u = Invoke-RestMethod -Method Post "$base/api/ai/erp/test" -WebSession $s
  Check ($u.user -eq 'wallpro@hipersign.test') "connected to the ERP ($($u.user))"
  if ($m.notes -eq 'done') {
    try {
      $r = Invoke-RestMethod -Method Post "$base/api/ai/meetings/$($m.id)/erp" -WebSession $s -TimeoutSec 300
      $r.made | ForEach-Object { Write-Host "  ERP: $_" }
      Check (@($r.made).Count -ge 1) "action items sent to the ERP ($(@($r.made).Count))"
    } catch { $msg = $_.ErrorDetails.Message; Write-Host "  ERP: $msg"; Check ($msg -match 'no action items') "action items to the ERP: $msg" }
  }
  # A meeting whose notes have action items (written here as the notes would be), to see them arrive in the ERP.
  $mid = (Get-Date).AddDays(-1).ToString('yyyy-MM-dd') + '_0930'
  $md = "$data\ai\meetings"
  Set-Content "$md\$mid.jsonl" ('{"at":"' + (Get-Date).AddDays(-1).ToUniversalTime().ToString('o') + '","text":"Priya will send the budget to finance by Friday."}') -Encoding utf8
  Set-Content "$md\$mid.notes.md" "# Budget review`n`n## Summary`nThe budget was reviewed.`n## Decisions`n- Keep the Q1 budget.`n## Action items`n- Priya: send the budget to finance by Friday.`n- Ravi: book the training room for next Monday.`n## Open questions`n- None" -Encoding utf8
  Set-Content "$md\$mid.meta.json" '{"title":"Budget review","notes":"done"}' -Encoding utf8
  $r = Invoke-RestMethod -Method Post "$base/api/ai/meetings/$mid/erp" -WebSession $s -TimeoutSec 300
  $r.made | ForEach-Object { Write-Host "  ERP: $_" }
  $got = Invoke-RestMethod "http://127.0.0.1:8098/made" -Headers @{ Authorization = 'token testkey:testsecret' }
  Check (@($got).Count -ge 2 -and ($got | Where-Object { $_.description -match 'budget' })) "action items arrived in the ERP as ToDos ($(@($got).Count))"
  Stop-Process $erp -Force -ErrorAction SilentlyContinue
  $ans = Invoke-RestMethod -Method Post "$base/api/ai/ask" -ContentType 'application/json' -Body '{"question":"What did the speaker ask people to do for their country?"}' -WebSession $s -TimeoutSec 300
  Write-Host "  ask: $($ans.text) [$($ans.meetings -join '; ')]"
  Check (@($ans.meetings).Count -ge 1 -and $ans.text.Length -gt 10) 'the room answers a question about a past meeting'
  $sh = Invoke-RestMethod -Method Post "$base/api/ai/shift" -ContentType 'application/json' -Body '{"hours":2}' -WebSession $s -TimeoutSec 300
  Check ($sh.text -match '## Summary') 'a shift report is written from the log'
  Put @{ mcp = $true; mcpNotes = $true } | Out-Null
  $key = (Invoke-RestMethod "$base/api/state" -WebSession $s).settings.apiKey
  $hdr = @{ Authorization = "Bearer $key" }
  $tl = Invoke-RestMethod -Method Post "$base/mcp" -Headers $hdr -ContentType 'application/json' -Body '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
  Check (@($tl.result.tools).Count -ge 15) "the MCP server lists its tools ($(@($tl.result.tools).Count))"
  $rs = Invoke-RestMethod -Method Post "$base/mcp" -Headers $hdr -ContentType 'application/json' -Body '{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"room_status","arguments":{}}}'
  Check (-not $rs.result.isError -and $rs.result.content[0].text -match '"name"') 'an agent reads the room status over MCP'
  if (Test-Path cmd.wav) {
    $h = @((Ai).heard)
    $h | ForEach-Object { Write-Host "  heard: $($_.text) -> $($_.command) $($_.result)" }
    Check (@($h | Where-Object { $_.command -eq 'camera-off' }).Count -gt 0) 'the spoken voice command was carried out'
  }

  Get-Process llama-server -ErrorAction SilentlyContinue | Stop-Process -Force
  $deadline = (Get-Date).AddMinutes(3)
  do { Start-Sleep -Seconds 5; $a = Ai } until ($a.text.state -eq 'running' -or (Get-Date) -gt $deadline)
  Check ($a.text.state -eq 'running') 'the text program came back after it was stopped'

  Put @{ on = $false } | Out-Null
  Start-Sleep -Seconds 5
  Check (-not (Get-Process whisper-server, llama-server -ErrorAction SilentlyContinue)) 'switching the AI off stops both programs'
}
catch { Check $false "error: $_" }
finally { Stop-Process $srv -Force -ErrorAction SilentlyContinue; Get-Process whisper-server, llama-server -ErrorAction SilentlyContinue | Stop-Process -Force }

if ($fail.Count) { Write-Host "`n$($fail.Count) AI check(s) failed"; exit 1 }
Write-Host "`nAll AI checks passed"
