# Ejecuta los guiones reales de TweakScript contra un Windows de mentira: aplicar, comprobar y deshacer.
# Uso: FREEDOMISO_SCRIPTS=carpeta dotnet test tests ; pwsh tests/tweaks.ps1 carpeta
param([string]$Folder)
$failed = 0; $services = 'HKLM:\SYSTEM\CurrentControlSet\Services\'
$hvciKey = 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity'
$dxKey = 'Registry::HKEY_USERS\S-1-5-21-1\Software\Microsoft\DirectX\UserGpuPreferences'
$balanced = '381b4222-f694-41f0-9685-ff5bb260df2e'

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
function Get-ScheduledTask { [CmdletBinding()] param($TaskPath) $w.Tasks }
function Disable-ScheduledTask { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$T) process { $T.State = 'Disabled'; $T } }
function Enable-ScheduledTask { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$T) process { $T.State = 'Ready'; $T } }
# --- energía ---
function powercfg.exe { $global:LASTEXITCODE = 0
    switch ($args[0]) {
        '/getactivescheme' { "GUID de plan de energía: $($w.Plan)  (Equilibrado)" }
        '/list' { $w.Plans | ForEach-Object { "GUID de plan: $_  (x)" } }
        '/duplicatescheme' { $w.Plans += $args[2]; $w.Wifi[$args[2]] = @(0, 0) }
        '/qh' { 'Índices posibles: 000 001 002 003'; 'Corriente alterna actual: 0x{0:x8}' -f $w.Wifi[$w.Plan][0]; 'Corriente continua actual: 0x{0:x8}' -f $w.Wifi[$w.Plan][1] }
        '/setacvalueindex' { $w.Wifi[$args[1]][0] = [int]$args[4] }
        '/setdcvalueindex' { $w.Wifi[$args[1]][1] = [int]$args[4] }
        '/setactive' { if ($args[1] -in $w.Plans) { $w.Plan = $args[1] } else { $global:LASTEXITCODE = 1 } }
        '/delete' { $gone = $args[1]; $w.Plans = @($w.Plans | Where-Object { $_ -ne $gone }); $w.Wifi.Remove($gone) }
        '/hibernate' { $w.Reg['HKLM:\SYSTEM\CurrentControlSet\Control\Power'].HibernateEnabled = [int]($args[1] -eq 'on') }
    } }
function Get-CimInstance { [CmdletBinding()] param($Namespace, $ClassName) if ($ClassName -eq 'Win32_PhysicalMemory') { return [pscustomobject]@{ Capacity = [uint64]17179869184; Speed = 6000; ConfiguredClockSpeed = 4800; FormFactor = 8 } }
    [pscustomobject]@{ SecurityServicesRunning = $w.Vbs } }
function Get-WindowsReservedStorageState { [CmdletBinding()] param() [pscustomobject]@{ ReservedStorageState = $w.Reserve } }
function Set-WindowsReservedStorageState { [CmdletBinding()] param($State) $w.Reserve = $State }
function Get-WindowsOptionalFeature { [CmdletBinding()] param([switch]$Online, $FeatureName) if (!$w.NoVmp) { [pscustomobject]@{ State = $w.Vmp } } }
function Disable-WindowsOptionalFeature { [CmdletBinding()] param([switch]$Online, $FeatureName, [switch]$NoRestart) $w.Vmp = 'DisablePending' }
function Enable-WindowsOptionalFeature { [CmdletBinding()] param([switch]$Online, $FeatureName, [switch]$All, [switch]$NoRestart) $w.Vmp = 'Enabled' }
function Get-Partition { [CmdletBinding()] param($DriveLetter) if ($DriveLetter -ne 'C') { throw $DriveLetter }; 1 }
function Get-Disk { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$P) process { 1 } }
function Get-PhysicalDisk { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$P) process { if ($w.Raid) { throw 'raro' }; [pscustomobject]@{ MediaType = 'HDD' } } }
function Dism.exe { $global:LASTEXITCODE = $w.Dism }
# --- red ---
function Get-NetAdapterAdvancedProperty { [CmdletBinding()] param($Name, $RegistryKeyword) $w.Eee }
function Set-NetAdapterAdvancedProperty { [CmdletBinding()] param([Parameter(ValueFromPipeline)]$P, $RegistryValue) process { $P.RegistryValue = @([string]$RegistryValue) } }
function Get-WinEvent { [CmdletBinding()] param($FilterHashtable, $MaxEvents) if ($w.NoBoots) { Write-Error 'no hay eventos'; return }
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

function New-World {
    $script:w = @{
        Reg = @{
            "$($services)DiagTrack" = @{ Start = 2; DelayedAutostart = 0 }; "$($services)WSearch" = @{ Start = 2; DelayedAutostart = 1 }; "$($services)Spooler" = @{ Start = 2 }; "$($services)AppXSVC" = @{ Start = 2; DelayedAutostart = 0 }
            'HKLM:\SYSTEM\CurrentControlSet\Control\Power' = @{ HibernateEnabled = 1 }; $hvciKey = @{ Enabled = 1 }; $dxKey = @{ DirectXUserGlobalSettings = 'AutoHDREnable=0;' }
            "$($services)Tcpip\Parameters\Interfaces\{N1}" = @{ NameServer = '' }; "$($services)Tcpip6\Parameters\Interfaces\{N1}" = @{ NameServer = '' }
        }
        Running = @{ AppXSVC = 1; DiagTrack = 1; WSearch = 1; Spooler = 1 }; Tasks = @([pscustomobject]@{ TaskName = 'Microsoft Compatibility Appraiser'; State = 'Ready' }, [pscustomobject]@{ TaskName = 'Microsoft Compatibility Appraiser Exp'; State = 'Disabled' }, [pscustomobject]@{ TaskName = 'Otra'; State = 'Ready' })
        Plan = $balanced; Plans = @($balanced); Vbs = @(2); Reserve = 'Enabled'; Dism = 0; Vmp = 'Enabled'; Wifi = @{ $balanced = @(0, 2) }
        Eee = @([pscustomobject]@{ Name = "Ethernet d'Ana"; RegistryKeyword = '*EEE'; RegistryValue = @('1') }, [pscustomobject]@{ Name = 'Raro'; RegistryKeyword = 'AdvancedEEE'; RegistryValue = @('1') })
        Nets = @([pscustomobject]@{ InterfaceGuid = '{N1}'; ifIndex = 7; Status = 'Up'; NdisPhysicalMedium = 14; ReceiveLinkSpeed = [uint64]100000000 }, [pscustomobject]@{ InterfaceGuid = '{N2}'; ifIndex = 8; Status = 'Disconnected'; NdisPhysicalMedium = 9 })
        Speed = @{ '192.168.1.1' = 40; '1.1.1.1' = 5; '8.8.8.8' = 15; '9.9.9.9' = 25 }
    } }
function Run($file, $before) {
    $text = [IO.File]::ReadAllText("$Folder/$file.ps1")
    if ($null -ne $before) { $text = $text.Replace([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes('ANTES')), [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($before))) }
    $global:LASTEXITCODE = 0; $script:out = @(Invoke-Expression $text) }
function State($id) { $l = @($out | Where-Object { $_ -like "LEE`t$id`t*" }); if ($l.Count -ne 1) { return 'lineas=' + $l.Count }; $p = $l[0].Split("`t"); $script:raw = $p[3]; $p[2] }
function Check($what, $ok) { if ($ok) { "bien  $what" } else { $script:failed++; "MAL   $what"; $script:out | ForEach-Object { "        $_" } } }
function Sorted($x) { if ($x -is [hashtable]) { $o = [ordered]@{}; foreach ($k in $x.Keys | Sort-Object) { $o[$k] = Sorted $x[$k] }; $o } else { , $x } }
function Shot { Sorted $w | ConvertTo-Json -Depth 6 -Compress }

New-World; Run 'read'; $all = @($out | Where-Object { $_ -like "LEE`t*" })
Check "lee los $($all.Count) ajustes de una vez y ninguno está puesto" ($all.Count -eq 14 -and !($all -notmatch "^LEE`t[a-z.0-9-]+`tno`t"))

# Todos: aplicar deja 'si', deshacer con lo guardado deja el PC exactamente igual.
foreach ($id in 'telemetria.0', 'telemetria.1', 'indice.0', 'impresora.0', 'ventana.0', 'energia.0', 'integridad.0', 'dns.0', 'cable.0', 'hibernacion.0', 'reserva.0', 'tienda.0', 'maquinas.0', 'wifi.0') {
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
New-World; Run 'punto'; $a = 'HECHO' -in $out; $w.NoRestore = $true; Run 'punto'; Check 'punto de restauración, y qué pasa si está apagado' ($a -and $out[-1] -eq "FALLO`tapagado en este PC")
New-World; Run 'componentes'; $a = $out[-1] -eq 'HECHO'; $w.Dism = 87; Run 'componentes'; Check 'limpieza de componentes, bien y mal' ($a -and $out[-1] -like "FALLO`t*87*")
New-World; Run 'descargas'; Check 'limpieza de descargas' ($out[-1] -eq 'HECHO')
New-World; $w.Reg["$($services)AppXSVC"].Start = 3; Run 'read'; Check 'instalador de la Store que ya iba a ratos' ((State 'tienda.0') -eq 'si')
New-World; $w.ScBroken = $true; Run 'tienda.0.si' ''; Check 'instalador de la Store protegido: lo dice' (($out -match "^FALLO`tWindows no deja") -and (State 'tienda.0') -eq 'no')
New-World; $w.NoVmp = $true; $w.Nets = @(); Run 'read'; Check 'PC sin máquinas virtuales ni Wi-Fi' ((State 'maquinas.0') -eq 'na' -and (State 'wifi.0') -eq 'na')
New-World; Run 'read'; $null = State 'wifi.0'; $b = $raw; Run 'energia.0.si' ''; $w.Wifi[$w.Plan] = @(1, 3); Run 'wifi.0.si' ''; Run 'energia.0.no' $balanced; Run 'wifi.0.no' $b
Check 'Wi-Fi: si cambias de plan de energía, también se deshace' ($w.Plan -eq $balanced -and "$($w.Wifi[$balanced])" -eq '0 2')
New-World; $env:SystemDrive = 'C:'; $w.Reg['HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'] = @{ DisplayName = 'NVIDIA App 11.0' }; Run 'datos'; $d = $out -join ';'
Check 'datos del PC para los consejos' ($d -match "DATO`tversion`t\d+" -and $d -match "DATO`tram`t17179869184~6000~4800~8" -and $d -match "DATO`tdisco`tHDD" -and $d -match "DATO`tcable`t100000000" -and $d -match "DATO`tnvidia`t1")
$w.Raid = $true; Run 'datos'; Check 'datos: si uno falla, salen los demás' (($out -match 'ram') -and ($out -match 'cable') -and !($out -match 'disco'))
New-World; Run 'datos'; $a = $out -match "^DATO`tarranque`t"; $w.NoBoots = $true; Run 'datos'; Check 'arranques apuntados por Windows, y PC sin ninguno' ("$a" -eq "DATO`tarranque`t$(([DateTime]'2026-12-01T08:00:00').ToFileTimeUtc())~41234" -and !($out -match 'arranque') -and ($out -match 'ram'))
exit $failed
