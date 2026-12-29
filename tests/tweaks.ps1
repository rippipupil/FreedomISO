# Ejecuta los guiones reales de TweakScript contra un Windows de mentira: aplicar, comprobar y deshacer.
# Uso: FREEDOMISO_SCRIPTS=carpeta dotnet test tests ; pwsh tests/tweaks.ps1 carpeta
param([string]$Folder)
$failed = 0; $services = 'HKLM:\SYSTEM\CurrentControlSet\Services\'
$hvciKey = 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity'
$dxKey = 'Registry::HKEY_USERS\S-1-5-21-1\Software\Microsoft\DirectX\UserGpuPreferences'
$balanced = '381b4222-f694-41f0-9685-ff5bb260df2e'
$wifi = '12bbebe6-58d6-4636-95bb-3217ef867c1a'; $usb = '48e6b7a6-50f5-4782-a5d4-53bb8f07e226'
$saving = $wifi, $usb, 'ee12f906-d277-404b-b6da-e5fa1a576df5', '6738e2c4-e8a5-4a42-b16a-e040e769756e', 'bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d', 'f15576e8-98b7-4186-b944-eafa664402d9', '0b2d69d7-a2a1-449c-9680-f91c70521c60', 'be337238-0d82-4146-a960-4f3749d470c7'
$gamesKey = 'Registry::HKEY_USERS\S-1-5-21-1\System\GameConfigStore\Children\*'
$games = 'a.exe', "b d'Ana.exe", 'nota.txt' | ForEach-Object { $f = [IO.Path]::Combine([IO.Path]::GetTempPath(), 'juego-' + $PID + '-' + $_); [IO.File]::WriteAllText($f, ''); $f }
$caches = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\'

# --- registro ---
function Get-ItemProperty { [CmdletBinding()] param([Parameter(Position = 0)]$Path) if ($w.Reg.ContainsKey($Path)) { [pscustomobject]$w.Reg[$Path] } else { Write-Error 'no existe' } }
function Set-ItemProperty { [CmdletBinding()] param([Parameter(Position = 0)]$Path, $Name, $Value, $Type) if (!$w.Reg.ContainsKey($Path)) { throw 'no existe la clave' }; $w.Reg[$Path][$Name] = $Value }
function Test-Path { param($Path) $w.Reg.ContainsKey($Path) }
function New-Item { [CmdletBinding()] param([Parameter(Position = 0)]$Path, [switch]$Force) $w.Reg[$Path] = @{} }
# --- servicios y tareas ---
function sc.exe { $o, $n, $null, $tipo = $args; if ($w.ScBroken) { $global:LASTEXITCODE = 5; return }; $global:LASTEXITCODE = 0
    $w.Reg[$services + $n].Start = @{ 'auto' = 2; 'delayed-auto' = 2; 'demand' = 3; 'disabled' = 4 }[$tipo]; $w.Reg[$services + $n].DelayedAutostart = [int]($tipo -eq 'delayed-auto') }
function Stop-Service { [CmdletBinding()] param($Name, [switch]$Force) $w.Running.Remove($Name) }
function Start-Service { [CmdletBinding()] param($Name) $w.Running[$Name] = 1 }
function Get-ScheduledTask { [CmdletBinding()] param($TaskPath) $w.Tasks | Where-Object { $_.TaskPath -eq $TaskPath } }
function Remove-ItemProperty { [CmdletBinding()] param([Parameter(Position = 0)]$Path, $Name) $w.Reg[$Path].Remove($Name) }
function Get-MMAgent { [CmdletBinding()] param() [pscustomobject]@{ ApplicationPreLaunch = $w.Prelaunch } }
function Disable-MMAgent { [CmdletBinding()] param([switch]$ApplicationPreLaunch) $w.Prelaunch = $false }
function Enable-MMAgent { [CmdletBinding()] param([switch]$ApplicationPreLaunch) $w.Prelaunch = $true }
function Get-MpComputerStatus { [CmdletBinding()] param() [pscustomobject]@{ AntivirusEnabled = !$w.OtherAv } }
function Get-MpPreference { [CmdletBinding()] param() [pscustomobject]@{ ScanAvgCPULoadFactor = [byte]$w.Scan; EnableLowCpuPriority = $w.Low } }
function Set-MpPreference { [CmdletBinding()] param($ScanAvgCPULoadFactor, $EnableLowCpuPriority) if ($null -ne $ScanAvgCPULoadFactor) { $w.Scan = $ScanAvgCPULoadFactor }; if ($null -ne $EnableLowCpuPriority) { $w.Low = $EnableLowCpuPriority } }
function Start-Process { [CmdletBinding()] param([Parameter(Position = 0)]$File, $ArgumentList, [switch]$Wait) $w.Started = "$File $ArgumentList " + (@($w.Reg.Keys | Where-Object { $w.Reg[$_].StateFlags0077 -eq 2 } | ForEach-Object { $_.Split('\')[-1] } | Sort-Object) -join ',') }
function defrag.exe { $global:LASTEXITCODE = $w.Defrag }
function Disable-ScheduledTask { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$T) process { $T.State = 'Disabled'; $T } }
function Enable-ScheduledTask { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$T) process { $T.State = 'Ready'; $T } }
# --- energía ---
function powercfg.exe { $global:LASTEXITCODE = 0
    switch ($args[0]) {
        '/getactivescheme' { "GUID de plan de energía: $($w.Plan)  (Equilibrado)" }
        '/list' { $w.Plans | ForEach-Object { "GUID de plan: $_  (x)" } }
        '/duplicatescheme' { $w.Plans += $args[2]; foreach ($s in $saving) { $w.Power[$args[2] + $s] = @(0, 0) } }
        '/qh' { $v = $w.Power[$w.Plan + $args[3]]; if ($v) { 'Índices posibles: 000 001 002 003'; 'Máximo posible: 0xffffffff'; 'Corriente alterna actual: 0x{0:x8}' -f $v[0]; 'Corriente continua actual: 0x{0:x8}' -f $v[1] } }
        '/setacvalueindex' { $w.Power[$args[1] + $args[3]][0] = [int]$args[4] }
        '/setdcvalueindex' { $w.Power[$args[1] + $args[3]][1] = [int]$args[4] }
        '/setactive' { if ($args[1] -in $w.Plans) { $w.Plan = $args[1] } else { $global:LASTEXITCODE = 1 } }
        '/delete' { $gone = $args[1]; $w.Plans = @($w.Plans | Where-Object { $_ -ne $gone }); foreach ($s in $saving) { $w.Power.Remove($gone + $s) } }
        '/hibernate' { $k = $w.Reg['HKLM:\SYSTEM\CurrentControlSet\Control\Power']
            switch ($args[1]) {
                '/size' { $k.HiberFileSizePercent = [int]$args[2] }
                '/type' { if ($args[2] -eq 'full') { $k.HiberFileType = 2; $k.HiberFileSizePercent = 40 } elseif ($k.HiberFileSizePercent -eq 0) { $k.HiberFileType = 1; $k.HiberFileSizePercent = 20 } else { $global:LASTEXITCODE = 1 } }
                default { $k.HibernateEnabled = [int]($args[1] -eq 'on') }
            } }
    } }
function Get-CimInstance { [CmdletBinding()] param($Namespace, $ClassName) if ($ClassName -eq 'Win32_PhysicalMemory') { return [pscustomobject]@{ Capacity = [uint64]17179869184; Speed = 6000; ConfiguredClockSpeed = 4800; FormFactor = 8 } }
    if ($ClassName -eq 'Win32_OperatingSystem') { return [pscustomobject]@{ LastBootUpTime = (Get-Date).AddDays(-9.5) } }
    if ($ClassName -eq 'Win32_ComputerSystem') { return [pscustomobject]@{ AutomaticManagedPagefile = $w.AutoPage; Manufacturer = 'ACME'; Model = "Raro~1`t"; PCSystemType = 2; TotalPhysicalMemory = [uint64]17000000000 } }
    if ($ClassName -eq 'Win32_SystemEnclosure') { return [pscustomobject]@{ ChassisTypes = [uint16[]](10, 3) } }
    if ($ClassName -eq 'Win32_Processor') { return [pscustomobject]@{ Name = 'Intel(R) Core(TM) i5'; NumberOfCores = 6; NumberOfLogicalProcessors = 12 } }
    if ($ClassName -eq 'BatteryStaticData') { if (!$w.Battery) { throw 'no compatible' }; return [pscustomobject]@{ DesignedCapacity = [uint32]50000 } }
    if ($ClassName -eq 'BatteryFullChargedCapacity') { return [pscustomobject]@{ FullChargedCapacity = [uint32]40000 } }
    if ($ClassName -eq 'Win32_PageFileSetting') { return $w.PageFiles }
    if ($ClassName -eq 'AntiVirusProduct') { return @(('Windows Defender', 0x61100), ('Avast', 0x41000), ('Viejo', 0x40000) | ForEach-Object { [pscustomobject]@{ displayName = $_[0]; productState = [uint32]$_[1] } }) }
    if ($ClassName -eq 'Win32_VideoController' -and $w.OneCard) { return [pscustomobject]@{ Name = 'NVIDIA GeForce RTX 4070' } }
    if ($ClassName -eq 'Win32_VideoController') { return @(('NVIDIA GeForce RTX 4070', $null, 'oem7.inf'), ('Intel(R) UHD Graphics 770', [uint32]1920, 'oem9.inf') | ForEach-Object { [pscustomobject]@{ Name = $_[0]; CurrentHorizontalResolution = $_[1]; InfFilename = $_[2]; DriverDate = $(if ($_[1]) { $null } else { (Get-Date).AddDays(-400.5) }) } }) }
    if ($ClassName -eq 'Win32_PerfRawData_PerfProc_Process') { return @(('chrome', 600MB), ('chrome#1', 500MB), ('chrome#12', 100MB), ('svchost', 900MB), ('Discord', 1MB) | ForEach-Object { [pscustomobject]@{ Name = $_[0]; WorkingSetPrivate = [uint64]$_[1] } }) }
    if ($ClassName -eq 'Win32_Battery') { return $w.Battery }
    if ($ClassName -eq 'MSPower_DeviceEnable') { return $w.PowerDown }
    [pscustomobject]@{ SecurityServicesRunning = $w.Vbs } }
function Set-CimInstance { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$I, $Property) process { $I.Enable = $Property.Enable } }
function Get-WindowsReservedStorageState { [CmdletBinding()] param() [pscustomobject]@{ ReservedStorageState = $w.Reserve } }
function Set-WindowsReservedStorageState { [CmdletBinding()] param($State) $w.Reserve = $State }
function Get-WindowsOptionalFeature { [CmdletBinding()] param([switch]$Online, $FeatureName) if (!$w.NoVmp) { [pscustomobject]@{ State = $w.Vmp } } }
function Disable-WindowsOptionalFeature { [CmdletBinding()] param([switch]$Online, $FeatureName, [switch]$NoRestart) $w.Vmp = 'DisablePending' }
function Enable-WindowsOptionalFeature { [CmdletBinding()] param([switch]$Online, $FeatureName, [switch]$All, [switch]$NoRestart) $w.Vmp = 'Enabled' }
function Get-Partition { [CmdletBinding()] param($DriveLetter) if ($DriveLetter -ne 'C') { throw $DriveLetter }; 1 }
function Get-Disk { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$P) process { [pscustomobject]@{ FriendlyName = 'Disco Uno'; BusType = 'SATA'; Size = [uint64]1000204886016 } } }
function Get-BitLockerVolume { [CmdletBinding()] param($MountPoint) [pscustomobject]@{ VolumeStatus = 'FullyEncrypted'; EncryptionMethod = 'XtsAes128' } }
function Get-PhysicalDisk { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$P) process { if ($w.Raid) { throw 'raro' }; [pscustomobject]@{ MediaType = 'HDD'; BusType = $w.Bus; FriendlyName = 'Disco Uno'; HealthStatus = 'Warning' } } }
function Get-AppxPackage { [CmdletBinding()] param([switch]$AllUsers, $Name) if ($w.Xbox) { 1 } }
function Dism.exe { $global:LASTEXITCODE = $w.Dism }
# --- red ---
function Get-NetAdapterAdvancedProperty { [CmdletBinding()] param($Name, $RegistryKeyword) $w.Eee }
# El modo de energía va por una función de Windows: aquí la sustituye una clase con el mismo nombre.
Add-Type -TypeDefinition 'using System; namespace Energia { public static class Modo { public static Guid Actual; public static uint Error; public static uint PowerGetUserConfiguredACPowerMode(out Guid m) { m = Actual; return Error; } public static uint PowerSetUserConfiguredACPowerMode(ref Guid m) { if (Error == 0) Actual = m; return Error; } } }'
function Set-NetAdapterAdvancedProperty { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$P, $RegistryValue) process { $P.RegistryValue = @([string]$RegistryValue) } }
function Get-WinEvent { [CmdletBinding()] param($FilterHashtable, $MaxEvents) if ($w.NoBoots) { Write-Error 'no hay eventos'; return }
    $dia = [DateTime]'2026-12-01T08:00:00'
    if ($FilterHashtable.Id -contains 129) { return [pscustomobject]@{ TimeCreated = $dia; ProviderName = 'Microsoft-Windows-Time-Service'; Id = 129 }, [pscustomobject]@{ TimeCreated = $dia.AddDays(1); ProviderName = 'stornvme'; Id = 129 } }
    if ($FilterHashtable.Id -contains 18) { return [pscustomobject]@{ TimeCreated = $dia; ProviderName = $FilterHashtable.ProviderName; Id = 19 } }
    if ($FilterHashtable.Id -contains 101) { return [pscustomobject]@{} | Add-Member -PassThru ScriptMethod ToXml { "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><EventData><Data Name='Name'>upd.exe</Data><Data Name='FriendlyName'>Update~Helper  X</Data><Data Name='TotalTime'>9000</Data><Data Name='DegradationTime'>7000</Data><Data Name='CompanyName'>ACME</Data></EventData></Event>" } }
    [pscustomobject]@{ TimeCreated = ([DateTime]'2026-12-01T08:00:00') } | Add-Member -PassThru ScriptMethod ToXml { "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><EventID>100</EventID></System><EventData><Data Name='MainPathBootTime'>20000</Data><Data Name='BootTime'>41234</Data></EventData></Event>" } }
function Get-NetAdapter { [CmdletBinding()] param([switch]$Physical) $w.Nets }
function Get-DnsClientServerAddress { [CmdletBinding()] param($InterfaceIndex, $AddressFamily) [pscustomobject]@{ ServerAddresses = @(if ($f = Fixed 'Tcpip') { $f.Split(',') } else { '192.168.1.1' }) } }
function Fixed($v) { $w.Reg["$services$v\Parameters\Interfaces\{N1}"].NameServer }
function Set-DnsClientServerAddress { [CmdletBinding()] param($InterfaceIndex, $ServerAddresses, [switch]$ResetServerAddresses)
    if ($w.NoV6 -and ($ServerAddresses -match ':')) { throw 'sin IPv6' }
    if ($ResetServerAddresses) { $ServerAddresses = @() }
    $w.Reg["$($services)Tcpip\Parameters\Interfaces\{N1}"].NameServer = @($ServerAddresses -notmatch ':') -join ','
    $w.Reg["$($services)Tcpip6\Parameters\Interfaces\{N1}"].NameServer = @($ServerAddresses -match ':') -join ',' }
function Clear-DnsClientCache { [CmdletBinding()] param() }
function Resolve-DnsName { [CmdletBinding()] param([Parameter(Position = 0)]$Name, $Type, $Server, [switch]$DnsOnly, [switch]$NoHostsFile, [switch]$QuickTimeout)
    $ms = $w.Speed[$Server]; if ($null -eq $ms) { throw 'no responde' }; Start-Sleep -Milliseconds $ms }
function Checkpoint-Computer { [CmdletBinding()] param($Description, $RestorePointType) if ($w.NoRestore) { throw "apagado`r`nen este PC" } }
function Delete-DeliveryOptimizationCache { [CmdletBinding()] param([switch]$Force) }

$extra = @{ WSAIFabricSvc = 2; InventorySvc = 3; MapsBroker = 2; TrkWks = 2; WMPNetworkSvc = 3; RetailDemo = 3; WalletService = 3; XblAuthManager = 3; XblGameSave = 3; XboxNetApiSvc = 3; whesvc = 2; Ndu = 2; LanmanServer = 2; SSDPSRV = 3; upnphost = 3; fdPHost = 3; FDResPub = 3; HpTouchpointAnalyticsService = 2; SystemUsageReportSvc_QUEENCREEK = 2; ESRV_SVC_QUEENCREEK = 2; NvTelemetryContainer = 2 }
$scripts = @(Get-ChildItem $Folder -Filter '*.?.si.ps1' | ForEach-Object { $_.Name -replace '\.si\.ps1$' })
$discordKey = 'Registry::HKEY_USERS\S-1-5-21-1\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders'
$roaming = [IO.Path]::Combine([IO.Path]::GetTempPath(), 'fiso-' + $PID); $null = [IO.Directory]::CreateDirectory([IO.Path]::Combine($roaming, 'discord')); $discordFile = [IO.Path]::Combine($roaming, 'discord', 'settings.json')
function Get-Process { [CmdletBinding()] param($Name) if ($w.DiscordOpen) { 1 } }
function New-World {
    [IO.File]::WriteAllText($discordFile, '{ "IS_MAXIMIZED": true, "MINIMIZE_TO_TRAY": true, "x": { "y": 1 } }')
    [Energia.Modo]::Actual = [Guid]::Empty; [Energia.Modo]::Error = 0
    $script:w = @{
        Reg = @{
            "$($services)DiagTrack" = @{ Start = 2; DelayedAutostart = 0 }; "$($services)WSearch" = @{ Start = 2; DelayedAutostart = 1 }; "$($services)Spooler" = @{ Start = 2 }; "$($services)AppXSVC" = @{ Start = 2; DelayedAutostart = 0 }
            'HKLM:\SYSTEM\CurrentControlSet\Control\Power' = @{ HibernateEnabled = 1; HiberFileType = 2; HiberFileSizePercent = 40 }; $hvciKey = @{ Enabled = 1 }; $discordKey = @{ AppData = $roaming }; $dxKey = @{ DirectXUserGlobalSettings = 'AutoHDREnable=0;' }; $gamesKey = @{ MatchedExeFullPath = $games + 'Z:/no/existe.exe' }
            "$($services)Tcpip\Parameters\Interfaces\{N1}" = @{ NameServer = '' }; "$($services)Tcpip6\Parameters\Interfaces\{N1}" = @{ NameServer = '' }
        }
        Running = @{ AppXSVC = 1; DiagTrack = 1; WSearch = 1; Spooler = 1 }; Tasks = @(('Windows\Application Experience', 'Microsoft Compatibility Appraiser', 'Ready'), ('Windows\Application Experience', 'Microsoft Compatibility Appraiser Exp', 'Disabled'), ('Windows\Application Experience', 'Otra', 'Ready'),
            ('Windows\Customer Experience Improvement Program', 'Consolidator', 'Ready'), ('Windows\Customer Experience Improvement Program', 'UsbCeip', 'Disabled'), ('Windows\DiskDiagnostic', 'Microsoft-Windows-DiskDiagnosticResolver', 'Ready'),
            ('Windows\Autochk', 'Proxy', 'Ready'), ('Windows\Application Experience', 'MareBackup', 'Ready'), ('Windows\Power Efficiency Diagnostics', 'AnalyzeSystem', 'Ready'), ('Office', 'Office Startup Boost', 'Ready'), ('Office', 'Office Automatic Updates 2.0', 'Ready') | ForEach-Object { [pscustomobject]@{ TaskPath = '\Microsoft\' + $_[0] + '\'; TaskName = $_[1]; State = $_[2] } })
        AutoPage = $true; PageFiles = @(); Prelaunch = $true; Scan = 50; Low = $false; OtherAv = $false; Defrag = 0; Battery = @(1); PowerDown = @('PCI\VEN_8086&DEV_1\3&1_0', 'USB\VID_1\5_0' | ForEach-Object { [pscustomobject]@{ InstanceName = $_; Enable = $true } })
        Bus = 'SATA'; Plan = $balanced; Plans = @($balanced); Vbs = @(2); Reserve = 'Enabled'; Dism = 0; Vmp = 'Enabled'; Power = @{ ($balanced + $wifi) = @(0, 2); ($balanced + $usb) = @(1, 1); ($balanced + $saving[2]) = @(1, 2); ($balanced + $saving[3]) = @(1200, 600); ($balanced + $saving[4]) = @(1, 0); ($balanced + $saving[5]) = @(1, 2); ($balanced + $saving[6]) = @(1, 3); ($balanced + $saving[7]) = @(2, 2) }
        Eee = @([pscustomobject]@{ Name = "Ethernet d'Ana"; RegistryKeyword = '*EEE'; RegistryValue = @('1') }, [pscustomobject]@{ Name = 'Raro'; RegistryKeyword = 'AdvancedEEE'; RegistryValue = @('1') }, [pscustomobject]@{ Name = 'Raro'; RegistryKeyword = 'GigaLite'; RegistryValue = @('0') }, [pscustomobject]@{ Name = 'Raro'; RegistryKeyword = 'PowerSavingMode'; RegistryValue = @('2') },
            [pscustomobject]@{ Name = 'Wi-Fi'; DisplayName = 'Preferred Band'; RegistryKeyword = 'RoamingPreferredBandType'; RegistryValue = @('1'); DefaultRegistryValue = '0'; ValidDisplayValues = '1. No Preference', '2. Prefer 2.4GHz band', '3. Prefer 5GHz band', '4. Prefer 6GHz band'; ValidRegistryValues = '0', '1', '2', '3' })
        Nets = @([pscustomobject]@{ InterfaceGuid = '{N1}'; PnPDeviceID = 'pci\ven_8086&dev_1\3&1'; ifIndex = 7; Status = 'Up'; NdisPhysicalMedium = 14; ReceiveLinkSpeed = [uint64]100000000 }, [pscustomobject]@{ InterfaceGuid = '{N2}'; ifIndex = 8; Status = 'Disconnected'; NdisPhysicalMedium = 9 })
        Speed = @{ '192.168.1.1' = 40; '1.1.1.1' = 5; '8.8.8.8' = 15; '9.9.9.9' = 25 }
    }
    foreach ($s in $extra.Keys) { $w.Reg[$services + $s] = @{ Start = $extra[$s]; DelayedAutostart = 0 }; if ($extra[$s] -eq 2) { $w.Running[$s] = 1 } } }
function Run($file, $before) {
    $text = [IO.File]::ReadAllText("$Folder/$file.ps1")
    if ($null -ne $before) { $text = $text.Replace([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes('ANTES')), [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($before))) }
    $global:LASTEXITCODE = 0; $script:out = @(Invoke-Expression $text) }
function State($id) { $l = @($out | Where-Object { $_ -like "LEE`t$id`t*" }); if ($l.Count -ne 1) { return 'lineas=' + $l.Count }; $p = $l[0].Split("`t"); $script:raw = $p[3]; $p[2] }
function Check($what, $ok) { if ($ok) { "bien  $what" } else { $script:failed++; "MAL   $what"; $script:out | ForEach-Object { "        $_" } } }
function Sorted($x) { if ($x -is [hashtable]) { $o = [ordered]@{}; foreach ($k in $x.Keys | Sort-Object) { $o[$k] = Sorted $x[$k] }; $o } else { , $x } }
function Shot { [IO.File]::ReadAllText($discordFile) + [string][Energia.Modo]::Actual + (Sorted $w | ConvertTo-Json -Depth 6 -Compress) }

New-World; Run 'read'; $all = @($out | Where-Object { $_ -like "LEE`t*" })
Check "lee los $($all.Count) ajustes de una vez y ninguno está puesto" ($all.Count -eq $scripts.Count -and !($all -notmatch "^LEE`t[a-z.0-9-]+`tno`t"))

# Todos: aplicar deja 'si', deshacer con lo guardado deja el PC exactamente igual.
foreach ($id in $scripts) {
    New-World; $w.Reg["$($services)Spooler"].DelayedAutostart = 0
    Run 'read'; $null = State $id; $before = $raw; $original = Shot
    Run "$id.si" ''; $on = State $id; $doneOn = 'HECHO' -in $out; $changed = (Shot) -ne $original
    Run "$id.no" $before; $off = State $id
    Check "$id aplicar y deshacer" ($doneOn -and $changed -and $on -eq 'si' -and 'HECHO' -in $out -and $off -eq 'no' -and (Shot) -eq $original)
}

New-World; Run 'dns.0.si' '';  Check 'DNS: gana el más rápido, con IPv6' ((Fixed 'Tcpip') -eq '1.1.1.1,1.0.0.1' -and (Fixed 'Tcpip6') -like '2606:*' -and ($out -match "^NOTA`tCloudflare: \d+ ms \(antes \d+ ms\)$"))
New-World; $w.NoV6 = $true; Run 'dns.0.si' ''; Check 'DNS: tarjeta sin IPv6' ((State 'dns.0') -eq 'si' -and (Fixed 'Tcpip') -eq '1.1.1.1,1.0.0.1')
New-World; $w.Speed['192.168.1.1'] = 4; Run 'dns.0.si' ''; Check 'DNS: si el tuyo ya es rápido, no toca nada' ((State 'dns.0') -eq 'no' -and !(Fixed 'Tcpip') -and ($out -match '^NOTA.*No se cambia'))
New-World; $w.Speed = @{ '192.168.1.1' = 10 }; Run 'dns.0.si' ''; Check 'DNS: red que bloquea los públicos' ('HECHO' -notin $out -and ($out -match "^FALLO`tNingún DNS") -and !(Fixed 'Tcpip'))
New-World; $w.Reg["$($services)Tcpip\Parameters\Interfaces\{N1}"].NameServer = '10.0.0.1,10.0.0.2'; $w.Speed['10.0.0.1'] = 40; Run 'read'; $null = State 'dns.0'; $b = $raw; Run 'dns.0.si' ''; Run 'dns.0.no' $b; Check 'DNS: recupera uno puesto a mano' ((Fixed 'Tcpip') -eq '10.0.0.1,10.0.0.2')
New-World; $w.Reg[$hvciKey].Locked = 1; Run 'integridad.0.si' ''; Check 'integridad de memoria bloqueada en la BIOS: lo dice y no toca' (($out -match "^FALLO`t.*BIOS") -and $w.Reg[$hvciKey].Enabled -eq 1)
New-World; $w.Reg.Remove($hvciKey); $w.Vbs = @(0); Run 'read'; Check 'integridad de memoria que nunca estuvo activa' ((State 'integridad.0') -eq 'si')
New-World; $w.ScBroken = $true; Run 'indice.0.si' ''; Check 'servicio que no se deja: error y sigue en marcha' (($out -match "^FALLO`t") -and (State 'indice.0') -eq 'no' -and $w.Running.WSearch)
New-World; Run 'indice.0.si' ''; Check 'servicio apagado y parado' (!$w.Running.ContainsKey('WSearch'))
New-World; Run 'indice.0.no' ''; Check 'sin copia: vuelve a lo de fábrica' ($w.Reg["$($services)WSearch"].DelayedAutostart -eq 1)
New-World; $w.Eee = @(); Run 'read'; Check 'tarjeta de red sin ese ajuste' ((State 'cable.0') -eq 'na' -and $raw)
New-World; $w.Eee = @(); $w.Nets = @(); $w.Reg.Remove("$($services)Spooler"); Run 'read'; Check 'PC sin red ni cola de impresión: los demás se leen igual' ((State 'dns.0') -eq 'na' -and (State 'impresora.0') -eq 'na' -and (State 'energia.0') -eq 'no')
New-World; Run 'cable.0.si' ''; Check 'cable: no toca ajustes con nombre parecido' ($w.Eee[1].RegistryValue[0] -eq '1')
New-World; Run 'telemetria.1.si' ''; Check 'tareas: no toca otras' ($w.Tasks[2].State -eq 'Ready')
New-World; $env:SystemDrive = 'C:'; Run 'piezas'; $a = $out -join ';'; $w.Battery = @(); $w.Raid = $true; Run 'piezas'; $b = $out -join ';'
$out += $a; Check 'piezas del PC, y uno sin batería y con un disco raro' ($a -eq "DATO`tequipo`tACME~Raro 1~2;DATO`tramtotal`t17000000000;DATO`tcaja`t10 3;DATO`tnucleos`tIntel(R) Core(TM) i5~6~12;DATO`talmacen`tDisco Uno~SATA~HDD~1000204886016;DATO`tcarga`t50000~40000" -and $b -match 'nucleos' -and $b -notmatch 'carga|almacen')
New-World; Run 'punto'; $a = 'HECHO' -in $out; $w.NoRestore = $true; Run 'punto'; Check 'punto de restauración, y qué pasa si está apagado' ($a -and $out[-1] -eq "FALLO`tapagado en este PC")
New-World; Run 'componentes'; $a = $out[-1] -eq 'HECHO'; $w.Dism = 87; Run 'componentes'; Check 'limpieza de componentes, bien y mal' ($a -and $out[-1] -like "FALLO`t*87*")
New-World; Run 'descargas'; Check 'limpieza de descargas' ($out[-1] -eq 'HECHO')
New-World; $w.Reg["$($services)AppXSVC"].Start = 3; Run 'read'; Check 'instalador de la Store que ya iba a ratos' ((State 'tienda.0') -eq 'si')
New-World; $w.ScBroken = $true; Run 'tienda.0.si' ''; Check 'instalador de la Store protegido: lo dice' (($out -match "^FALLO`tWindows no deja") -and (State 'tienda.0') -eq 'no')
New-World; $w.NoVmp = $true; $w.Nets = @(); Run 'read'; Check 'PC sin máquinas virtuales ni Wi-Fi' ((State 'maquinas.0') -eq 'na' -and (State 'wifi.0') -eq 'na')
New-World; Run 'read'; $null = State 'wifi.0'; $b = $raw; Run 'energia.0.si' ''; $w.Power[$w.Plan + $wifi] = @(1, 3); Run 'wifi.0.si' ''; Run 'energia.0.no' $balanced; Run 'wifi.0.no' $b
Check 'Wi-Fi: si cambias de plan de energía, también se deshace' ($w.Plan -eq $balanced -and "$($w.Power[$balanced + $wifi])" -eq '0 2')
New-World; $env:SystemDrive = 'C:'; $w.Reg['HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'] = @{ DisplayName = 'NVIDIA App 11.0' }; Run 'datos'; $d = $out -join ';'
Check 'datos del PC para los consejos' ($d -match "DATO`tversion`t\d+" -and $d -match "DATO`tram`t17179869184~6000~4800~8" -and $d -match "DATO`tdisco`tHDD" -and $d -match "DATO`tcable`t100000000" -and $d -match "DATO`tnvidia`t1" -and $d -match "DATO`tcifrado`tFullyEncrypted~XtsAes128")
$w.Reg['HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'] = @{ UBR = 9711 }; $w.AutoPage = $false; Run 'datos'; $d = $out -join ';'
Check 'datos: lo que frena el PC' ($d -match "DATO`trevision`t9711" -and $d -match "DATO`tdias`t9(;|$)" -and $d -match "DATO`tpaginacion`tno" -and $d -match "DATO`tsalud`tDisco Uno~Warning" -and ($out -like "DATO`tantivirus*").Count -eq 2 -and $d -match "DATO`tbateria`t1" -and
    $d -match "DATO`tgrafica`tNVIDIA GeForce RTX 4070~0~oem7.inf;DATO`tgrafica`tIntel\(R\) UHD Graphics 770~1920~" -and $d -match "DATO`tuso`tchrome~$(1200MB);" -and $d -match "DATO`tlento`tUpdate Helper X~7000~ACME")
$w.PageFiles = @(1); Run 'datos'; $a = $out -match 'paginacion'; $w.PageFiles = @(); $w.AutoPage = $true; Run 'datos'; Check 'memoria virtual puesta a mano o automática: no avisa' (!$a -and !($out -match 'paginacion'))
New-World; $w.Reg['HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0'] = @{ ProcessorNameString = 'i7-13700K'; Identifier = 'Model 183'; 'Update Revision' = [byte[]](0, 0, 0, 0, 0x29, 1, 0, 0) }; Run 'datos'; $d = $out -join ';'
Check 'datos: disco que no contesta, errores y procesador' (@($out -like "DATO`treintento*").Count -eq 1 -and $d -match "DATO`treintento`t20261202" -and $d -match "DATO`tfallo`t20261201~19" -and $d -match "DATO`tprocesador`ti7-13700K~Model 183~297")
New-World; $env:SystemRoot = [IO.Path]::GetTempPath() + 'smi-' + $PID; $smi = $env:SystemRoot + '\System32\nvidia-smi.exe'; $real = $smi.Replace('\', '/'); $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($real))
[IO.File]::WriteAllText($real, "#!/bin/sh`necho 'FB Memory Usage'; echo ' Total : 12282 MiB'; echo 'BAR1 Memory Usage'; echo '   Total      : 256 MiB'`n"); chmod +x $real
Run 'datos'; $a = $out -match 'barra'; $w.Reg[$smi] = @{ X = 1 }; Run 'datos'; Check 'datos: Resizable BAR, solo con gráfica NVIDIA' (!$a -and ($out -contains "DATO`tbarra`t256")); [IO.Directory]::Delete($env:SystemRoot, $true); $env:SystemRoot = ''
New-World; [IO.File]::WriteAllText($discordFile, "{`n  `"BACKGROUND_COLOR`": `"#202225`"`n}"); Run 'read'; $a = State 'discord.0'; Run 'discord.0.si' ''; $j = [IO.File]::ReadAllText($discordFile) | ConvertFrom-Json
Check 'Discord: sin el ajuste escrito, lo añade y respeta lo demás' ($a -eq 'no' -and $j.MINIMIZE_TO_TRAY -eq $false -and $j.BACKGROUND_COLOR -eq '#202225')
[IO.File]::WriteAllText($discordFile, '{}'); Run 'discord.0.si' ''; $a = [IO.File]::ReadAllText($discordFile) -eq '{"MINIMIZE_TO_TRAY": false}'; [IO.File]::WriteAllText($discordFile, 'roto'); Run 'discord.0.si' ''
Check 'Discord: archivo vacío y archivo roto' ($a -and ($out -match "^FALLO`t") -and [IO.File]::ReadAllText($discordFile) -eq 'roto')
New-World; $a = Shot; $w.DiscordOpen = $true; Run 'discord.0.si' ''; $w.Remove('DiscordOpen'); Check 'Discord abierto: no toca nada y lo dice' (($out -match "^FALLO`t.*está abierto") -and (Shot) -eq $a)
New-World; $w.Reg.Remove($discordKey); Run 'read'; Check 'PC sin Discord' ((State 'discord.0') -eq 'na')
New-World; $w.Nets = @([pscustomobject]@{ Status = 'Up'; NdisPhysicalMedium = 9; ReceiveLinkSpeed = [uint64]72200000 }); Run 'datos'; $a = $out -contains "DATO`twifi`t72200000"; New-World; $w.Nets += [pscustomobject]@{ Status = 'Up'; NdisPhysicalMedium = 9; ReceiveLinkSpeed = [uint64]72200000 }; Run 'datos'
Check 'datos: Wi-Fi solo si no hay cable, y edad del driver' ($a -and !($out -match "`twifi`t") -and ($out -contains "DATO`tdriver`tNVIDIA GeForce RTX 4070~400"))
New-World; [Energia.Modo]::Error = 50; Run 'read'; $a = State 'modo-energia.0'; Run 'modo-energia.0.si' ''; Check 'modo de energía que Windows no deja cambiar: lo dice' ($a -eq 'na' -and ($out -match "^FALLO`t.*error 50"))
New-World; [Energia.Modo]::Actual = '961cc777-2547-4f9d-8174-7d86181b8a7a'; Run 'read'; $null = State 'modo-energia.0'; $b = $raw; Run 'modo-energia.0.si' ''; Run 'modo-energia.0.no' $b; Check 'modo de energía: vuelve al que tenías' ([string][Energia.Modo]::Actual -eq $b -and $b -like '961c*')
New-World; $w.Eee = @($w.Eee[0]); Run 'read'; Check 'tarjeta de red sin modos ecológicos' ((State 'cable-verde.0') -eq 'na' -and (State 'cable.0') -eq 'no')
New-World; foreach ($s in 'HpTouchpointAnalyticsService', 'ESRV_SVC_QUEENCREEK') { $w.Reg.Remove($services + $s) }; Run 'read'; Check 'marcas: se ofrece con que esté una' ((State 'marcas.0') -eq 'na' -and (State 'marcas.3') -eq 'no')
New-World; $w.Raid = $true; Run 'datos'; Check 'datos: si uno falla, salen los demás' (($out -match 'ram') -and ($out -match 'cable') -and !($out -match "DATO`tdisco"))
New-World; Run 'datos'; $a = $out -match "^DATO`tarranque`t"; $w.NoBoots = $true; Run 'datos'; Check 'arranques apuntados por Windows, y PC sin ninguno' ("$a" -eq "DATO`tarranque`t$(([DateTime]'2026-12-01T08:00:00').ToFileTimeUtc())~41234" -and !($out -match 'arranque') -and ($out -match 'ram'))
New-World; Run 'recogida.0.si' ''; Check 'tareas que recogen datos: solo esas' ((@($w.Tasks | Where-Object { $_.State -eq 'Ready' } | ForEach-Object { $_.TaskName }) -join ',') -eq 'Microsoft Compatibility Appraiser,Otra,Microsoft-Windows-DiskDiagnosticResolver,MareBackup,AnalyzeSystem,Office Startup Boost,Office Automatic Updates 2.0')
New-World; $w.Tasks | Where-Object { $_.TaskName -in 'Consolidator', 'Proxy' } | ForEach-Object { $_.State = 'Disabled' }; Run 'read'; $a = State 'recogida.0'; Run 'recogida.0.no' $raw; Check 'tareas que ya habías apagado tú: siguen apagadas' ($a -eq 'si' -and (State 'recogida.0') -eq 'si')
New-World; $w.Tasks = @(); $w.OtherAv = $true; $w.Battery = @(); $w.PowerDown = @(); $w.Power.Remove($balanced + $usb); Run 'read'; $a = 'office.0', 'antivirus.0', 'dormido.0', 'red-despierta.0', 'usb.0' | ForEach-Object { State $_ }
Check 'PC sin Office, con otro antivirus, sin batería: no se ofrecen' (("$a" -eq 'na na na na na') -and (State 'pcie.0') -eq 'no')
New-World; Run 'red-despierta.0.si' ''; Check 'red despierta: no toca otros aparatos' (!$w.PowerDown[0].Enable -and $w.PowerDown[1].Enable)
New-World; $w.PowerDown[0].Enable = $false; Run 'read'; $null = State 'red-despierta.0'; Run 'red-despierta.0.no' $raw; Check 'red que ya estaba despierta: sigue igual' (!$w.PowerDown[0].Enable)
New-World; $w.Reg['HKLM:\SYSTEM\CurrentControlSet\Control\Power'].HiberFileSizePercent = 75; Run 'read'; $null = State 'hibernacion-media.0'; $b = $raw; Run 'hibernacion-media.0.si' ''; Run 'hibernacion-media.0.no' $b; Check 'hibernación con un tamaño puesto a mano: vuelve al suyo' ($w.Reg['HKLM:\SYSTEM\CurrentControlSet\Control\Power'].HiberFileSizePercent -eq 75)
New-World; Run 'hibernacion.0.si' ''; Run 'hibernacion-media.0.si' ''; Check 'las dos opciones de hibernación a la vez: queda quitada' ($w.Reg['HKLM:\SYSTEM\CurrentControlSet\Control\Power'].HibernateEnabled -eq 0 -and ($out -match '^NOTA.*quitada') -and (State 'hibernacion-media.0') -eq 'na')
New-World; Run 'xbox.0.no' ''; Run 'sobrantes.0.no' ''; Check 'servicios sin copia: cada uno a lo suyo' ($w.Reg["$($services)XblAuthManager"].Start -eq 3 -and $w.Reg["$($services)MapsBroker"].DelayedAutostart -eq 1)
New-World; Run 'descubrir.0.no' ''; Run 'salud.0.no' ''; Check 'sin copia, los servicios nuevos vuelven como de fábrica' ($w.Reg["$($services)SSDPSRV"].Start -eq 3 -and $w.Reg["$($services)whesvc"].DelayedAutostart -eq 1)
New-World; $w.Low = $null; Run 'read'; Check 'antivirus antiguo sin baja prioridad' ((State 'antivirus-cede.0') -eq 'na')
New-World; $w.Reg[$dxKey].DirectXUserGlobalSettings = 'VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;'; Run 'vrr.0.si' ''; Check 'frecuencia variable: respeta lo demás' ($w.Reg[$dxKey].DirectXUserGlobalSettings -eq 'SwapEffectUpgradeEnable=1;VRROptimizeEnable=1;')
New-World; Run 'optimizar'; $a = $out[0] -eq 'HECHO' -and $out[1] -eq "NOTA`tDisco a punto"; $w.Defrag = 9; Run 'optimizar'; Check 'poner a punto el disco, bien y mal' ($a -and $out[0] -like "FALLO`t*9")
New-World; 'Previous Installations', 'Windows Error Reporting Files', 'DownloadsFolder', 'Recycle Bin' | ForEach-Object { $w.Reg[$caches + $_] = @{} }; Run 'windows-viejo'
Check 'Windows anterior: ni Descargas ni papelera, y no deja rastro' ($out[-1] -eq 'HECHO' -and $w.Started -eq 'cleanmgr.exe /sagerun:77 Previous Installations,Windows Error Reporting Files' -and !($w.Reg.Values | Where-Object { $_.ContainsKey('StateFlags0077') }))
function Band { [string]$w.Eee[-1].RegistryValue }
New-World; Run 'banda.0.si' ''; $a = Band; Run 'banda.0.no' ''; Check 'banda: elige 5 GHz, y sin copia vuelve a la de fábrica' ($a -eq '2' -and (Band) -eq '0')
New-World; $w.Eee[-1].RegistryValue = @('3'); Run 'read'; Check 'banda: si ya prefieres 6 GHz, está bien así' ((State 'banda.0') -eq 'si')
New-World; $w.Eee[-1].DisplayName = 'Banda'; $w.Eee[-1].RegistryKeyword = 'PreferredBand'; $w.Eee[-1].ValidDisplayValues = 'Auto', '2.4G first', '5G first', '5G only'; Run 'banda.0.si' ''; Check 'banda: otra marca, con otros textos' ((Band) -eq '2')
New-World; $w.Eee[-1].ValidDisplayValues = 'Auto', '2.4GHz', '2.5G', '5GHz only'; Run 'read'; Check 'banda: tarjeta que no tiene esa opción' ((State 'banda.0') -eq 'na')
New-World; $w.Reg[$dxKey][$games[0]] = 'GpuPreference=1;'; $w.Reg[$dxKey][$games[1]] = 'SwapEffectUpgradeEnable=1;'; Run 'read'; $null = State 'juegos-grafica.0'; $b = $raw; Run 'juegos-grafica.0.si' ''; $a = $w.Reg[$dxKey][$games[0]] + $w.Reg[$dxKey][$games[1]] + $w.Reg[$dxKey].Count; Run 'juegos-grafica.0.no' $b
Check 'juegos: respeta el que elegiste tú y lo demás' ($a -eq 'GpuPreference=1;SwapEffectUpgradeEnable=1;GpuPreference=2;3' -and $w.Reg[$dxKey][$games[0]] -eq 'GpuPreference=1;' -and $w.Reg[$dxKey][$games[1]] -eq 'SwapEffectUpgradeEnable=1;')
New-World; $w.Reg.Remove($dxKey); Run 'juegos-grafica.0.si' ''; Check 'juegos: sin ninguna elección previa, y dice cuántos' ($w.Reg[$dxKey].Count -eq 2 -and ($out -match "^NOTA`tJuegos cambiados: 2"))
New-World; $w.Reg[$gamesKey].MatchedExeFullPath = $games[0]; Run 'read'; $null = State 'juegos-grafica.0'; $b = $raw; Run 'juegos-grafica.0.si' ''; $w.Reg[$gamesKey].MatchedExeFullPath = $games; Run 'read'; $a = State 'juegos-grafica.0'; Run 'juegos-grafica.0.si' ''; Run 'juegos-grafica.0.no' $b
Check 'juegos: uno nuevo se añade, y se deshacen los dos' ($a -eq 'no' -and $w.Reg[$dxKey].Count -eq 1)
New-World; $w.Reg.Remove($gamesKey); $w.Bus = 'NVMe'; $w.Battery = @(); Run 'read'; $a = 'juegos-grafica.0', 'disco-sata.0', 'turbo-bateria.0' | ForEach-Object { State $_ }; Check 'PC sin juegos, sin disco SATA y sin batería: no se ofrecen' ("$a" -eq 'na na na')
New-World; $w.OneCard = $true; Run 'read'; Check 'PC con una sola gráfica: no se ofrece' ((State 'juegos-grafica.0') -eq 'na')
New-World; $w.Power[$balanced + $saving[7]] = @(4, 2); Run 'turbo-bateria.0.si' ''; Check 'turbo: enchufado sigue como estaba' ("$($w.Power[$balanced + $saving[7]])" -eq '4 0')
New-World; $k = 'HKLM:\SYSTEM\CurrentControlSet\Control\Power\PowerSettings\0012ee47-9041-4b5d-9b77-535fba8b1442\' + $saving[6] + '\DefaultPowerSchemeValues\' + $balanced; Run 'disco-sata.0.no' ''; $a = "$($w.Power[$balanced + $saving[6]])"; $w.Reg[$k] = @{ AcSettingIndex = 0; DcSettingIndex = 4 }; Run 'disco-sata.0.no' ''
Check 'disco SATA sin copia: lo que traiga tu Windows' ($a -eq '1 2' -and "$($w.Power[$balanced + $saving[6]])" -eq '0 4')
New-World; Run 'datos'; $a = $out -match "`txbox`t"; $w.Xbox = $true; Run 'datos'; Check 'datos: app de Xbox' (!$a -and ($out -contains "DATO`txbox`t1"))
$games | ForEach-Object { [IO.File]::Delete($_) }
New-World; Run 'windows-viejo'; Check 'Windows sin Liberador de espacio: lo dice' ($out[-1] -like "FALLO`t*Liberador*")
exit $failed
