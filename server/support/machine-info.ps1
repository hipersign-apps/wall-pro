# Hipersign Pro Suite: machine information for support (22 Dec 2026).
# Collects the PC, motherboard, BIOS, processor (with its microcode), memory, graphics cards, capture cards, network,
# disks and displays, with driver versions and dates, and prints one JSON document. Read-only: it changes nothing.
# Used by the control server (System → Support) and by "Hipersign Support Pack" in the Start menu, which works even
# when the server does not run. Needs no internet and no administrator rights (a few items are richer with them).
#   powershell -NoProfile -ExecutionPolicy Bypass -File machine-info.ps1 [-Events] [-Days 14]
param([switch]$Events, [int]$Days = 14)
$ErrorActionPreference = 'SilentlyContinue'
$ProgressPreference = 'SilentlyContinue'

function Get-Cim($class, $ns = 'root/cimv2') { try { @(Get-CimInstance -Namespace $ns -ClassName $class -ErrorAction Stop) } catch { @() } }
function Date-Str($d) { if ($d) { try { ([datetime]$d).ToString('yyyy-MM-dd') } catch { "$d" } } else { $null } }
function Clean($s) { if ($null -eq $s) { $null } else { ("$s" -replace '\s+', ' ').Trim() } }

$out = [ordered]@{ schema = 1; collectedAt = (Get-Date).ToString('o'); timeZone = [System.TimeZoneInfo]::Local.Id }

# --- the PC and Windows ---
$cs = Get-Cim Win32_ComputerSystem | Select-Object -First 1
$csp = Get-Cim Win32_ComputerSystemProduct | Select-Object -First 1
$os = Get-Cim Win32_OperatingSystem | Select-Object -First 1
$cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$out.computer = [ordered]@{
  name = $env:COMPUTERNAME; maker = Clean $cs.Manufacturer; model = Clean $cs.Model; serial = Clean $csp.IdentifyingNumber
  windows = Clean $os.Caption; edition = $cv.EditionID; displayVersion = $cv.DisplayVersion
  build = "$($cv.CurrentBuild).$($cv.UBR)"; installed = Date-Str $os.InstallDate; lastBoot = if ($os.LastBootUpTime) { ([datetime]$os.LastBootUpTime).ToString('o') } else { $null }
  memoryGb = if ($cs.TotalPhysicalMemory) { [math]::Round($cs.TotalPhysicalMemory / 1GB, 1) } else { $null }
  powerPlan = (Get-Cim Win32_PowerPlan 'root/cimv2/power' | Where-Object { $_.IsActive } | Select-Object -First 1).ElementName
  lastWindowsUpdate = Date-Str ((Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 1).InstalledOn)
  timeService = (Get-Service w32time).Status.ToString(); timeServiceStart = (Get-Service w32time).StartType.ToString()
}

# --- motherboard and BIOS ---
$bb = Get-Cim Win32_BaseBoard | Select-Object -First 1
$bios = Get-Cim Win32_BIOS | Select-Object -First 1
$out.motherboard = [ordered]@{ maker = Clean $bb.Manufacturer; model = Clean $bb.Product; revision = Clean $bb.Version; serial = Clean $bb.SerialNumber }
$out.bios = [ordered]@{
  maker = Clean $bios.Manufacturer; version = Clean $bios.SMBIOSBIOSVersion; date = Date-Str $bios.ReleaseDate
  smbios = "$($bios.SMBIOSMajorVersion).$($bios.SMBIOSMinorVersion)"
  secureBoot = try { [bool](Confirm-SecureBootUEFI -ErrorAction Stop) } catch { $null }
}

# --- processor, with the microcode revision (Intel 13th/14th gen need 0x12F or newer) ---
$cpus = Get-Cim Win32_Processor
$mc = $null; $mcRaw = $null
foreach ($vn in 'Update Revision', 'Previous Update Revision') {
  if ($mc) { break }
  try {
    $raw = (Get-ItemProperty 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0' -Name $vn -ErrorAction Stop).$vn
    if ($null -eq $raw) { continue }
    if ($raw -is [byte[]]) {
      if (-not $mcRaw) { $mcRaw = "$vn " + (($raw | ForEach-Object { $_.ToString('X2') }) -join ' ') }
      $v = 0
      if ($raw.Length -ge 8) { $v = [BitConverter]::ToUInt32($raw, 4); if ($v -eq 0) { $v = [BitConverter]::ToUInt32($raw, 0) } }
      elseif ($raw.Length -ge 4) { $v = [BitConverter]::ToUInt32($raw, 0) }
    } else { $mcRaw = "$vn $raw ($($raw.GetType().Name))"; $v = [uint64]$raw; if ($v -gt [uint32]::MaxValue) { $v = $v -shr 32 } }
    if ($v -ne 0) { $mc = '0x{0:X}' -f $v }   # 0 = hidden (virtual machines)
  } catch {}
}
if (-not $mc) {   # reg.exe reads it when PowerShell cannot
  try { $line = (& reg.exe query 'HKLM\HARDWARE\DESCRIPTION\System\CentralProcessor\0' /v 'Update Revision' 2>$null) | Where-Object { $_ -match 'REG_' } | Select-Object -First 1
    if ($line -match 'REG_BINARY\s+([0-9A-Fa-f]{16})') { $h = $Matches[1]; $b = for ($i = 0; $i -lt 16; $i += 2) { [Convert]::ToByte($h.Substring($i, 2), 16) }; $v = [BitConverter]::ToUInt32([byte[]]$b, 4); if ($v -ne 0) { $mc = '0x{0:X}' -f $v } }
    if (-not $mcRaw) { $mcRaw = "reg: $line" } } catch {}
}
$out.processor = @($cpus | ForEach-Object { [ordered]@{
  name = Clean $_.Name; maker = Clean $_.Manufacturer; cores = $_.NumberOfCores; threads = $_.NumberOfLogicalProcessors
  maxMhz = $_.MaxClockSpeed; socket = Clean $_.SocketDesignation; microcode = $mc; microcodeRaw = $mcRaw } })

# --- memory modules ---
$out.memory = @(Get-Cim Win32_PhysicalMemory | ForEach-Object { [ordered]@{
  slot = Clean $_.DeviceLocator; gb = [math]::Round($_.Capacity / 1GB, 1); mhz = $_.ConfiguredClockSpeed; ratedMhz = $_.Speed
  maker = Clean $_.Manufacturer; part = Clean $_.PartNumber } })

# --- graphics cards ---
$out.graphics = @(Get-Cim Win32_VideoController | ForEach-Object { [ordered]@{
  name = Clean $_.Name; maker = Clean $_.AdapterCompatibility; driver = Clean $_.DriverVersion; driverDate = Date-Str $_.DriverDate
  memoryMb = if ($_.AdapterRAM -gt 0) { [math]::Round($_.AdapterRAM / 1MB) } else { $null }
  mode = if ($_.CurrentHorizontalResolution) { "$($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution)@$($_.CurrentRefreshRate)" } else { $null }
  status = Clean $_.Status; pnp = Clean $_.PNPDeviceID } })
$smi = @("$env:ProgramFiles\NVIDIA Corporation\NVSMI\nvidia-smi.exe", "$env:SystemRoot\System32\nvidia-smi.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($smi) {
  $q = & $smi --query-gpu=name,driver_version,vbios_version,pcie.link.gen.current,pcie.link.width.current,temperature.gpu,clocks_throttle_reasons.active --format=csv,noheader 2>$null
  $out.nvidia = @($q | Where-Object { $_ } | ForEach-Object { $p = $_ -split ',\s*'; [ordered]@{ name = $p[0]; driver = $p[1]; vbios = $p[2]; pcieGen = $p[3]; pcieWidth = $p[4]; tempC = $p[5]; throttle = $p[6] } })
}

# --- capture cards and other video hardware (Magewell, Datapath, Blackmagic, AVerMedia, Yuan, Epiphan, Vision) ---
$capRx = 'Magewell|Pro Capture|USB Capture|Eco Capture|Datapath|Vision|Blackmagic|DeckLink|AVerMedia|Yuan|Epiphan|Elgato|Matrox|Osprey|Deltacast|AJA'
$drv = Get-Cim Win32_PnPSignedDriver
$out.capture = @($drv | Where-Object { "$($_.DeviceName) $($_.Manufacturer)" -match $capRx } | ForEach-Object { [ordered]@{
  name = Clean $_.DeviceName; maker = Clean $_.Manufacturer; driver = Clean $_.DriverVersion; driverDate = Date-Str $_.DriverDate
  inf = Clean $_.InfName; class = Clean $_.DeviceClass; id = Clean $_.DeviceID } })
# Devices Windows lists with a problem (yellow mark in Device Manager)
$out.problemDevices = @(Get-Cim Win32_PnPEntity | Where-Object { $_.ConfigManagerErrorCode -and $_.ConfigManagerErrorCode -ne 0 } | Select-Object -First 30 | ForEach-Object { [ordered]@{
  name = Clean $_.Name; code = $_.ConfigManagerErrorCode; id = Clean $_.DeviceID } })

# --- network ---
$out.network = @(Get-Cim Win32_NetworkAdapter | Where-Object { $_.PhysicalAdapter } | ForEach-Object {
  $n = $_; $d = $drv | Where-Object { $_.DeviceID -eq $n.PNPDeviceID } | Select-Object -First 1
  [ordered]@{ name = Clean $n.Name; connected = ($n.NetConnectionStatus -eq 2); wireless = ($n.Name -match 'Wireless|Wi-?Fi|WLAN|802\.11' -or $n.AdapterType -match 'Wireless'); usb = ($n.PNPDeviceID -match '^USB'); speedMbps = if ($n.Speed) { [math]::Round($n.Speed / 1e6) } else { $null }
    mac = $n.MACAddress; driver = Clean $d.DriverVersion; driverDate = Date-Str $d.DriverDate } })

# --- disks ---
$pd = @(); try { $pd = @(Get-PhysicalDisk -ErrorAction Stop) } catch {}
$out.disks = @(Get-Cim Win32_DiskDrive | ForEach-Object {
  $w = $_; $p = $pd | Where-Object { $_.SerialNumber -and $w.SerialNumber -and $_.SerialNumber.Trim() -eq $w.SerialNumber.Trim() } | Select-Object -First 1
  [ordered]@{ model = Clean $w.Model; gb = [math]::Round($w.Size / 1GB); firmware = Clean $w.FirmwareRevision; status = Clean $w.Status
    health = if ($p) { "$($p.HealthStatus)" } else { $null }; media = if ($p) { "$($p.MediaType)" } else { $null }; bus = if ($p) { "$($p.BusType)" } else { $null } } })
$out.volumes = @(Get-Cim Win32_LogicalDisk | Where-Object { $_.DriveType -eq 3 } | ForEach-Object { [ordered]@{ drive = $_.DeviceID; gb = [math]::Round($_.Size / 1GB); freeGb = [math]::Round($_.FreeSpace / 1GB, 1) } })

# --- displays (the monitors' own names and serials) ---
function Dec($a) { if ($a) { (($a | Where-Object { $_ -ne 0 } | ForEach-Object { [char]$_ }) -join '').Trim() } else { $null } }
$out.displays = @(Get-Cim WmiMonitorID 'root/wmi' | ForEach-Object { [ordered]@{
  maker = Dec $_.ManufacturerName; model = Dec $_.UserFriendlyName; serial = Dec $_.SerialNumberID; year = $_.YearOfManufacture; active = $_.Active } })

# --- Hipersign software on this PC ---
$app = Join-Path $env:ProgramFiles 'Hipersign\WallPro'
$out.software = [ordered]@{
  wallPro = (Get-Item (Join-Path $app 'server\WallPro.Server.exe')).VersionInfo.ProductVersion
  engine = (Get-Item (Join-Path $app 'engine\WallEngine.exe')).VersionInfo.ProductVersion
  gstreamer = (Get-ItemProperty 'HKLM:\SOFTWARE\GStreamer1.0\x86_64').Version
  vcRuntime = (Get-Item (Join-Path $env:SystemRoot 'System32\msvcp140.dll')).VersionInfo.FileVersion
  vcRuntimeOwn = (Get-Item (Join-Path $app 'engine\crt\msvcp140.dll')).VersionInfo.FileVersion
  webview2 = (Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}').pv
  others = @(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*' |
    Where-Object { $_.DisplayName -match 'Magewell|OBS Studio|NVIDIA Graphics Driver|Datapath|Blackmagic|AnyDesk|TeamViewer|Capture Express' } |
    ForEach-Object { [ordered]@{ name = $_.DisplayName; version = $_.DisplayVersion } })
}

# --- Windows events that explain crashes (optional, -Events) ---
if ($Events) {
  $since = (Get-Date).AddDays(-$Days)
  # Each event is matched by its id AND the program that writes it (the same ids are used by unrelated programs).
  $want = @(
    @{ log = 'System'; id = 41; src = 'Microsoft-Windows-Kernel-Power'; why = 'Unexpected restart or power loss (Kernel-Power 41)' },
    @{ log = 'System'; id = 6008; src = 'EventLog'; why = 'The previous shutdown was unexpected' },
    @{ log = 'System'; id = 1001; src = 'Microsoft-Windows-WER-SystemErrorReporting'; why = 'Blue screen (BugCheck)' },
    @{ log = 'System'; id = 4101; src = 'Display'; why = 'Display driver stopped responding and recovered (TDR)' },
    @{ log = 'System'; id = 7; src = 'disk'; why = 'Disk: bad block' }, @{ log = 'System'; id = 51; src = 'disk'; why = 'Disk: paging error' }, @{ log = 'System'; id = 153; src = 'disk'; why = 'Disk: IO retried' },
    @{ log = 'System'; id = 55; src = 'Ntfs'; why = 'File system corrupt (NTFS)' }, @{ log = 'System'; id = 55; src = 'Microsoft-Windows-Ntfs'; why = 'File system corrupt (NTFS)' },
    @{ log = 'System'; id = 7031; src = 'Service Control Manager'; why = 'A service stopped unexpectedly' }, @{ log = 'System'; id = 7034; src = 'Service Control Manager'; why = 'A service stopped unexpectedly' },
    @{ log = 'Application'; id = 1000; src = 'Application Error'; why = 'Application crash' }, @{ log = 'Application'; id = 1002; src = 'Application Hang'; why = 'Application hang' },
    @{ log = 'Application'; id = 1026; src = '.NET Runtime'; why = '.NET runtime error' })
  $ev = New-Object System.Collections.ArrayList
  foreach ($w in $want) {
    try { Get-WinEvent -FilterHashtable @{ LogName = $w.log; Id = $w.id; ProviderName = $w.src; StartTime = $since } -MaxEvents 200 -ErrorAction Stop | ForEach-Object {
      [void]$ev.Add([ordered]@{ time = $_.TimeCreated.ToString('o'); log = $w.log; id = $_.Id; source = $_.ProviderName; why = $w.why; message = Clean ("$($_.Message)".Substring(0, [math]::Min(600, "$($_.Message)".Length))) }) } } catch {}
  }
  # Hardware errors reported by the processor or PCIe (WHEA): a strong sign of a hardware or BIOS problem
  try { Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-WHEA-Logger'; StartTime = $since } -MaxEvents 200 -ErrorAction Stop | ForEach-Object {
    [void]$ev.Add([ordered]@{ time = $_.TimeCreated.ToString('o'); log = 'System'; id = $_.Id; source = 'WHEA-Logger'; why = 'Hardware error (processor, memory or PCIe)'; message = Clean ("$($_.Message)".Substring(0, [math]::Min(600, "$($_.Message)".Length))) }) } } catch {}
  $out.events = @($ev | Sort-Object { $_.time } -Descending | Select-Object -First 400)
}

$out | ConvertTo-Json -Depth 6 -Compress
