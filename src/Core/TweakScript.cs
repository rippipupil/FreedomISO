using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FreedomISO.Core;

/// <summary>El PowerShell de los ajustes que no son solo registro. Sin comillas dobles, porque viaja dentro de unas.</summary>
public static class TweakScript
{
    /// <summary>Lee de una vez cómo está todo: arrancar PowerShell para cada ajuste sería lentísimo.</summary>
    public static string ReadAll(IEnumerable<Tweak> tweaks, string userSid) =>
        Start(userSid) + string.Join("\n", tweaks.SelectMany(t => t.Scripts.Select((s, i) => Reading(Key(t, i), s))));

    public static string Change(Tweak tweak, int index, bool on, string before, string userSid)
    {
        var setting = tweak.Scripts[index];
        // En base64 para que ningún nombre raro (el de una tarjeta de red, por ejemplo) pueda romper el guion.
        var saved = Convert.ToBase64String(Encoding.UTF8.GetBytes(before));
        return Start(userSid) + $"$antes = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{saved}'))\n"
            + $"try {{ $null = & {{ {(on ? setting.Apply : setting.Undo)} }}; 'HECHO' }} catch {{ 'FALLO' + [char]9 + ($_.Exception.Message -replace '\\s+', ' ') }}\n"
            + "if ($global:nota) { 'NOTA' + [char]9 + $global:nota }\n" + Reading(Key(tweak, index), setting);
    }

    public static string RestorePoint => Start("") + """
        try { Checkpoint-Computer -Description 'Antes de FreedomISO' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop -WarningAction SilentlyContinue; 'HECHO' }
        catch { 'FALLO' + [char]9 + ($_.Exception.Message -replace '\s+', ' ') }
        """;

    public static string CleanDownloads => Start("") + """
        try { $null = Delete-DeliveryOptimizationCache -Force -ErrorAction Stop; 'HECHO' }
        catch { 'FALLO' + [char]9 + ($_.Exception.Message -replace '\s+', ' ') }
        """;

    /// <summary>Una limpieza que hace PowerShell entera.</summary>
    public static string Clean(Tweak tweak) => Start("") + $"try {{ $null = & {{ {tweak.Clean} }}; 'HECHO' }} catch {{ 'FALLO' + [char]9 + ($_.Exception.Message -replace '\\s+', ' ') }}\n"
        + "if ($global:nota) { 'NOTA' + [char]9 + $global:nota }";

    /// <summary>Datos del PC para <see cref="Advice"/>. Cada uno por su cuenta: si uno falla, los demás salen igual.</summary>
    public static string Facts => """
        $ProgressPreference = 'SilentlyContinue'; $ErrorActionPreference = 'SilentlyContinue'
        function Dato($clave, $valor) { 'DATO' + [char]9 + $clave + [char]9 + $valor }
        try { Dato 'version' ([Environment]::OSVersion.Version.Build) } catch { }
        try { Dato 'revision' (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').UBR } catch { }
        try { $e = Get-CimInstance -ClassName Win32_OperatingSystem; if ($e.LastBootUpTime) { Dato 'dias' ([int][Math]::Floor(((Get-Date) - $e.LastBootUpTime).TotalDays)) } } catch { }
        try { Dato 'libre' ([IO.DriveInfo]$env:SystemDrive).AvailableFreeSpace } catch { }
        try { $e = Get-CimInstance -ClassName Win32_ComputerSystem; if ($e.AutomaticManagedPagefile -eq $false -and !@(Get-CimInstance -ClassName Win32_PageFileSetting -ErrorAction Stop).Count) { Dato 'paginacion' 'no' } } catch { }
        try { Get-PhysicalDisk | ForEach-Object { Dato 'salud' ([string]$_.FriendlyName + '~' + [string]$_.HealthStatus) } } catch { }
        try { Get-CimInstance -Namespace root\SecurityCenter2 -ClassName AntiVirusProduct | Where-Object { $_.productState -band 0x1000 } | ForEach-Object { Dato 'antivirus' $_.displayName } } catch { }
        try { if (@(Get-CimInstance -ClassName Win32_Battery).Count) { Dato 'bateria' 1 } } catch { }
        try { Get-CimInstance -ClassName Win32_VideoController | ForEach-Object { Dato 'grafica' ([string]$_.Name + '~' + [int]$_.CurrentHorizontalResolution + '~' + [string]$_.InfFilename) } } catch { }
        try { Get-CimInstance -ClassName Win32_VideoController | Where-Object { $_.DriverDate } | ForEach-Object { Dato 'driver' ([string]$_.Name + '~' + [int][Math]::Floor(((Get-Date) - $_.DriverDate).TotalDays)) } } catch { }
        try { Get-CimInstance -ClassName Win32_PerfRawData_PerfProc_Process | Group-Object { $_.Name -replace '#\d+$', '' } | ForEach-Object { Dato 'uso' ($_.Name + '~' + ($_.Group | Measure-Object WorkingSetPrivate -Sum).Sum) } } catch { }
        try { Get-WinEvent -FilterHashtable @{ LogName = 'Microsoft-Windows-Diagnostics-Performance/Operational'; Id = 101, 103; StartTime = (Get-Date).AddDays(-30) } -MaxEvents 100 | ForEach-Object {
            $d = @{}; ([xml]$_.ToXml()).Event.EventData.Data | ForEach-Object { $d[$_.Name] = $_.'#text' }
            Dato 'lento' ((@($(if ($d.FriendlyName) { $d.FriendlyName } else { $d.Name }), $d.DegradationTime, $d.CompanyName) | ForEach-Object { ([string]$_ -replace '[~\s]+', ' ').Trim() }) -join '~') } } catch { }
        $mes = (Get-Date).AddDays(-30)
        try { Get-WinEvent -FilterHashtable @{ LogName = 'System'; Id = 129, 153; StartTime = $mes } -MaxEvents 300 | Where-Object { $_.ProviderName -match '^(disk|stor|iaStor|nvme|secnvme|amd_sata|rcraid)' } |
            ForEach-Object { Dato 'reintento' $_.TimeCreated.ToString('yyyyMMdd') } } catch { }
        try { Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-WHEA-Logger'; Id = 18, 19, 47; StartTime = $mes } -MaxEvents 100 |
            ForEach-Object { Dato 'fallo' ($_.TimeCreated.ToString('yyyyMMdd') + '~' + $_.Id) } } catch { }
        try { $c = Get-ItemProperty 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0'; $r = [byte[]]$c.'Update Revision'
            Dato 'procesador' ([string]$c.ProcessorNameString + '~' + [string]$c.Identifier + '~' + [BitConverter]::ToUInt32($r, $r.Length - 4)) } catch { }
        try { $n = $env:SystemRoot + '\System32\nvidia-smi.exe'
            if ((Test-Path $n) -and ((& $n -q -d MEMORY) -join ' ') -match 'BAR1 Memory Usage\s+Total\s*:\s*(\d+) MiB') { Dato 'barra' $Matches[1] } } catch { }
        try { Get-CimInstance -ClassName Win32_PhysicalMemory | ForEach-Object { Dato 'ram' ((@($_.Capacity, $_.Speed, $_.ConfiguredClockSpeed, $_.FormFactor) | ForEach-Object { [string]$_ }) -join '~') } } catch { }
        try { Get-Partition -DriveLetter $env:SystemDrive[0] | Get-Disk | Get-PhysicalDisk | ForEach-Object { Dato 'disco' $_.MediaType } } catch { }
        try { $c = Get-BitLockerVolume -MountPoint $env:SystemDrive; Dato 'cifrado' ([string]$c.VolumeStatus + '~' + [string]$c.EncryptionMethod) } catch { }
        try { Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.NdisPhysicalMedium -eq 14 } | ForEach-Object { Dato 'cable' $_.ReceiveLinkSpeed } } catch { }
        try { $r = @(Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' }); if (!@($r | Where-Object { $_.NdisPhysicalMedium -eq 14 }).Count) { $r | Where-Object { $_.NdisPhysicalMedium -eq 9 } | ForEach-Object { Dato 'wifi' $_.ReceiveLinkSpeed } } } catch { }
        try { if (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object { $_.DisplayName -like 'NVIDIA App*' }) { Dato 'nvidia' 1 } } catch { }
        try { if (@(Get-AppxPackage -AllUsers -Name Microsoft.GamingApp).Count) { Dato 'xbox' 1 } } catch { }
        try { Get-WinEvent -FilterHashtable @{ LogName = 'Microsoft-Windows-Diagnostics-Performance/Operational'; Id = 100 } -MaxEvents 60 | ForEach-Object {
            $total = (([xml]$_.ToXml()).Event.EventData.Data | Where-Object { $_.Name -eq 'BootTime' }).'#text'
            Dato 'arranque' ([string]$_.TimeCreated.ToFileTimeUtc() + '~' + $total) } } catch { }
        """;

    /// <summary>Las piezas del PC para <see cref="Machine"/>. No se leen números de serie ni nombres de usuario.</summary>
    public static string Parts => """
        $ProgressPreference = 'SilentlyContinue'; $ErrorActionPreference = 'SilentlyContinue'
        try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch { }
        function Dato($clave, $valor) { 'DATO' + [char]9 + $clave + [char]9 + ([string]$valor -replace '\s+', ' ') }
        function Une($partes) { (@($partes) | ForEach-Object { ([string]$_ -replace '~', ' ').Trim() }) -join '~' }
        try { $e = Get-CimInstance -ClassName Win32_ComputerSystem; Dato 'equipo' (Une @($e.Manufacturer, $e.Model, $e.PCSystemType)); Dato 'ramtotal' $e.TotalPhysicalMemory } catch { }
        try { Get-CimInstance -ClassName Win32_SystemEnclosure | ForEach-Object { Dato 'caja' (@($_.ChassisTypes) -join ' ') } } catch { }
        try { $c = @(Get-CimInstance -ClassName Win32_Processor); if ($c.Count) { Dato 'nucleos' (Une @($c[0].Name, ($c | Measure-Object NumberOfCores -Sum).Sum, ($c | Measure-Object NumberOfLogicalProcessors -Sum).Sum)) } } catch { }
        try { $d = Get-Partition -DriveLetter $env:SystemDrive[0] | Get-Disk; $f = $d | Get-PhysicalDisk; Dato 'almacen' (Une @($d.FriendlyName, $d.BusType, $f.MediaType, $d.Size)) } catch { }
        try { $n = (Get-CimInstance -Namespace root\wmi -ClassName BatteryStaticData | Measure-Object DesignedCapacity -Sum).Sum
            $l = (Get-CimInstance -Namespace root\wmi -ClassName BatteryFullChargedCapacity | Measure-Object FullChargedCapacity -Sum).Sum; if ($n -and $l) { Dato 'carga' (Une @($n, $l)) } } catch { }
        """;

    public static string Key(Tweak tweak, int index) => tweak.Id + "." + index;

    static string Reading(string key, ScriptSetting setting) => $"Lee '{key}' {{ {setting.Read} }}";

    /// <returns>Por ajuste: "si", "no" o "na", y cómo estaba (o el motivo, si es "na").</returns>
    public static Dictionary<string, (string State, string Raw)> ReadStates(IEnumerable<string> output)
    {
        var states = new Dictionary<string, (string, string)>();
        foreach (var line in output)
        {
            var parts = line.Split(new[] { '\t' }, 4);
            if (parts.Length == 4 && parts[0] == "LEE") states[parts[1]] = (parts[2], parts[3]);
        }
        return states;
    }

    /// <returns>Si acabó bien, el error y la nota para el usuario.</returns>
    public static (bool Done, string Error, string Note) ReadChange(IEnumerable<string> output)
    {
        var done = false;
        string error = "", note = "";
        foreach (var line in output)
        {
            if (line == "HECHO") done = true;
            else if (line.StartsWith("FALLO\t")) error = line.Substring(6).Trim();
            else if (line.StartsWith("NOTA\t")) note = line.Substring(5).Trim();
        }
        return (done, error, note);
    }

    static string Start(string userSid) => $"$user = '{userSid}'\n" + Tools;

    const string Tools = """
        $ProgressPreference = 'SilentlyContinue'; $global:nota = ''
        try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch { }
        $maximo = 'f4eed015-0f4e-4c1b-9d5a-1505f4eed015'
        function Lee($id, [scriptblock]$como) {
            try { $r = @(& $como); $estado = [string]$r[0]; $detalle = [string]$r[1] } catch { $estado = 'na'; $detalle = 'No se pudo leer: ' + ($_.Exception.Message -replace '\s+', ' ') }
            'LEE' + [char]9 + $id + [char]9 + $estado + [char]9 + $detalle
        }
        function Comprueba($que) { if ($LASTEXITCODE) { throw ($que + ': error ' + $LASTEXITCODE) } }

        function Servicio($n) {
            $k = Get-ItemProperty ('HKLM:\SYSTEM\CurrentControlSet\Services\' + $n) -ErrorAction SilentlyContinue
            if (!$k) { 'na'; 'Este PC no lo tiene'; return }
            if ($k.Start -eq 4) { 'si' } else { 'no' }
            [string]$k.Start + ',' + [int]$k.DelayedAutostart
        }
        function Apaga($n) {
            sc.exe config $n start= disabled | Out-Null; Comprueba 'servicio'
            Stop-Service -Name $n -Force -ErrorAction SilentlyContinue -WarningAction SilentlyContinue
        }
        $manual = 'WMPNetworkSvc', 'RetailDemo', 'WalletService', 'InventorySvc', 'XblAuthManager', 'XblGameSave', 'XboxNetApiSvc', 'SSDPSRV', 'upnphost', 'fdPHost', 'FDResPub'
        function Restaura($n, $antes) {
            $tipo = switch ($antes) { '2,1' { 'delayed-auto' } '3,0' { 'demand' } '3,1' { 'demand' } '4,0' { 'disabled' } default { 'auto' } }
            if (!$antes) { if ($n -in 'WSearch', 'MapsBroker', 'whesvc') { $tipo = 'delayed-auto' } elseif ($n -in $manual) { $tipo = 'demand' } } # como vienen de fábrica
            sc.exe config $n start= $tipo | Out-Null; Comprueba 'servicio'
            if ($tipo -like '*auto') { Start-Service -Name $n -ErrorAction SilentlyContinue -WarningAction SilentlyContinue }
        }
        function A-Ratos($n) { $r = @(Servicio $n); if ($r[0] -eq 'na') { $r } else { if ($r[1] -like '2,*') { 'no' } else { 'si' }; $r[1] } }

        $listas = @{
            telemetria = @('\Microsoft\Windows\Application Experience\'), 'Microsoft Compatibility Appraiser*'
            office = @('\Microsoft\Office\'), 'Office Startup Boost*'
            repasos = @('\Microsoft\Windows\Application Experience\', '\Microsoft\Windows\Power Efficiency Diagnostics\'), 'MareBackup', 'AnalyzeSystem'
            recogida = @('\Microsoft\Windows\Customer Experience Improvement Program\', '\Microsoft\Windows\Autochk\', '\Microsoft\Windows\DiskDiagnostic\', '\Microsoft\Windows\Feedback\Siuf\', '\Microsoft\Windows\Application Experience\'),
                'Consolidator', 'UsbCeip', 'Proxy', 'Microsoft-Windows-DiskDiagnosticDataCollector', 'DmClient', 'DmClientOnScenarioDownload', 'StartupAppTask'
        }
        function Tareas($lista) {
            $rutas, $nombres = $listas[$lista]
            foreach ($ruta in $rutas) { Get-ScheduledTask -TaskPath $ruta -ErrorAction SilentlyContinue | Where-Object { $t = $_.TaskName; @($nombres | Where-Object { $t -like $_ }).Count } }
        }
        function Tareas-Lee($lista) {
            $todas = @(Tareas $lista); $t = @($todas | Where-Object { $_.State -ne 'Disabled' })
            if (!$todas.Count) { 'na'; 'Este PC no tiene esas tareas'; return }
            if ($t.Count) { 'no' } else { 'si' }
            if ($t.Count) { @($t | ForEach-Object { $_.TaskName }) -join '|' } else { '-' } # ya estaban todas apagadas
        }
        function Tareas-Quita($lista) { Tareas $lista | Where-Object { $_.State -ne 'Disabled' } | Disable-ScheduledTask -ErrorAction Stop }
        function Tareas-Vuelve($lista, $antes) { Tareas $lista | Where-Object { !$antes -or $_.TaskName -in $antes.Split('|') } | Enable-ScheduledTask -ErrorAction Stop }

        function Antivirus {
            if (!(Get-MpComputerStatus -ErrorAction Stop).AntivirusEnabled) { 'na'; 'Usas otro antivirus'; return }
            $v = (Get-MpPreference -ErrorAction Stop).ScanAvgCPULoadFactor
            if ($v -gt 0 -and $v -le 20) { 'si' } else { 'no' }
            [string]$v
        }
        function Antivirus-Vuelve($antes) { if (!$antes) { $antes = 50 }; Set-MpPreference -ScanAvgCPULoadFactor ([int]$antes) -ErrorAction Stop }

        function Antivirus-Cede {
            if (!(Get-MpComputerStatus -ErrorAction Stop).AntivirusEnabled) { 'na'; 'Usas otro antivirus'; return }
            $v = (Get-MpPreference -ErrorAction Stop).EnableLowCpuPriority
            if ($null -eq $v) { 'na'; 'Tu antivirus de Windows no tiene este ajuste'; return }
            if ($v) { 'si' } else { 'no' }
            [string]$v
        }

        $cierra = [char]34 + 'MINIMIZE_TO_TRAY' + [char]34
        function Discord-Archivo {
            $c = (Get-ItemProperty ('Registry::HKEY_USERS\' + $user + '\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders') -ErrorAction SilentlyContinue).AppData
            if ($c) { $a = [IO.Path]::Combine($c, 'discord', 'settings.json'); if ([IO.File]::Exists($a)) { $a } }
        }
        function Discord {
            $a = Discord-Archivo; if (!$a) { 'na'; 'No usas Discord'; return }
            $v = if ([IO.File]::ReadAllText($a) -match ($cierra + '\s*:\s*(true|false)')) { $Matches[1] } else { 'true' } # así viene de fábrica
            if ($v -eq 'false') { 'si' } else { 'no' }; $v
        }
        function Discord-Pon($v) {
            if (Get-Process -Name Discord -ErrorAction SilentlyContinue) { throw 'Discord está abierto. Ciérralo con clic derecho en su icono, junto al reloj, y repite' }
            $a = Discord-Archivo; $t = [IO.File]::ReadAllText($a); $nuevo = $cierra + ': ' + $v
            if ($t -match ($cierra + '\s*:\s*(true|false)')) { $t = $t -replace ($cierra + '\s*:\s*(true|false)'), $nuevo }
            elseif ($t -match '^\s*\{\s*\}\s*$') { $t = '{' + $nuevo + '}' }
            elseif ($t -match '^\s*\{') { $t = $t -replace '^\s*\{', ('{' + $nuevo + ',') }
            else { throw 'no se entiende el archivo de ajustes de Discord' }
            [IO.File]::WriteAllText($a, $t)
        }

        $dx = 'Registry::HKEY_USERS\' + $user + '\Software\Microsoft\DirectX\UserGpuPreferences'
        function Grafica { [string](Get-ItemProperty $dx -ErrorAction SilentlyContinue).DirectXUserGlobalSettings }
        function Grafica-Lee($n) { if ((Grafica) -match ($n + '=(\d)')) { $v = $Matches[1] } else { $v = '' }; if ($v -eq '1') { 'si' } else { 'no' }; $v }
        function Grafica-Pon($n, $valor) {
            $texto = (Grafica) -replace ($n + '=\d;?'), ''
            if ($valor) { if ($texto -and !$texto.EndsWith(';')) { $texto += ';' }; $texto += $n + '=' + $valor + ';' }
            if (!(Test-Path $dx)) { $null = New-Item $dx -Force -ErrorAction Stop }
            Set-ItemProperty $dx -Name DirectXUserGlobalSettings -Value $texto -ErrorAction Stop
        }

        # Los juegos que Windows ha reconocido, y la gráfica que tiene elegida cada uno. Si ya elegiste tú, no se toca.
        $fuerte = 'NVIDIA|GeForce|Radeon.* RX|Arc.* [AB]\d{3}'
        function Juegos-Lista {
            $r = (Get-ItemProperty ('Registry::HKEY_USERS\' + $user + '\System\GameConfigStore\Children\*') -ErrorAction SilentlyContinue).MatchedExeFullPath
            $r | Where-Object { $_ -like '*.exe' -and $_ -notlike '*\WindowsApps\*' -and [IO.File]::Exists($_) } | Sort-Object -Unique
        }
        function Juegos-Valor($j) { $p = Get-ItemProperty $dx -ErrorAction SilentlyContinue; if ($p) { $v = $p.PSObject.Properties[$j]; if ($v) { [string]$v.Value } } }
        function Juegos-Sin { Juegos-Lista | Where-Object { [string](Juegos-Valor $_) -notmatch 'GpuPreference=0*[1-9]' } }
        function Juegos {
            $g = @(Get-CimInstance -ClassName Win32_VideoController -ErrorAction SilentlyContinue | ForEach-Object { [string]$_.Name })
            if (!@($g -match $fuerte).Count -or !@(@($g -notmatch $fuerte) -match 'Intel|AMD|Radeon').Count) { 'na'; 'Este PC no tiene dos gráficas entre las que elegir'; return }
            $l = @(Juegos-Lista); $sin = @(Juegos-Sin)
            if (!$l.Count) { 'na'; 'Windows aún no ha reconocido ningún juego. Juega a uno y vuelve'; return }
            if ($sin.Count) { 'no' } else { 'si' }
            $ya = @($l | Where-Object { $_ -notin $sin })
            if ($ya.Count) { $ya -join '|' } else { '-' }
        }
        function Juegos-Pon {
            $sin = @(Juegos-Sin)
            if (!(Test-Path $dx)) { $null = New-Item $dx -Force -ErrorAction Stop }
            foreach ($j in $sin) {
                $texto = [string](Juegos-Valor $j) -replace 'GpuPreference=\d+;?', ''
                if ($texto -and !$texto.EndsWith(';')) { $texto += ';' }
                Set-ItemProperty $dx -Name $j -Value ($texto + 'GpuPreference=2;') -ErrorAction Stop
            }
            $global:nota = 'Juegos cambiados: ' + $sin.Count + '. Si instalas más, repítelo'
        }
        function Juegos-Vuelve($antes) {
            foreach ($j in @(Juegos-Lista)) {
                $v = [string](Juegos-Valor $j)
                if ($j -in ([string]$antes).Split('|') -or $v -notmatch 'GpuPreference=2(;|$)') { continue }
                $texto = $v -replace 'GpuPreference=2;?', ''
                if ($texto) { Set-ItemProperty $dx -Name $j -Value $texto -ErrorAction Stop }
                else { Remove-ItemProperty $dx -Name ([Management.Automation.WildcardPattern]::Escape($j)) -ErrorAction Stop }
            }
        }

        function Plan { [regex]::Match(((powercfg.exe /getactivescheme) -join ' '), '[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}').Value }
        function Plan-Maximo {
            if (((powercfg.exe /list) -join ' ') -notmatch $maximo) {
                powercfg.exe /duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61 $maximo | Out-Null; Comprueba 'powercfg'
                powercfg.exe /changename $maximo 'FreedomISO' | Out-Null
            }
            powercfg.exe /setactive $maximo; Comprueba 'powercfg'
        }
        function Plan-Vuelve($antes) {
            if (!$antes -or $antes -eq $maximo) { $antes = '381b4222-f694-41f0-9685-ff5bb260df2e' }
            powercfg.exe /setactive $antes; Comprueba 'powercfg'
            powercfg.exe /delete $maximo | Out-Null
        }

        # Ahorros del plan de energía: grupo, ajuste. En todos, 0 es no ahorrar.
        $ahorros = @{
            wifi = '19cbb8fa-5279-450e-9fac-8a3d5fedd0c1', '12bbebe6-58d6-4636-95bb-3217ef867c1a'
            usb = '2a737441-1930-4402-8d77-b2bebba308a3', '48e6b7a6-50f5-4782-a5d4-53bb8f07e226'
            pcie = '501a4d13-42af-4429-9fd1-a8218c268e20', 'ee12f906-d277-404b-b6da-e5fa1a576df5'
            discos = '0012ee47-9041-4b5d-9b77-535fba8b1442', '6738e2c4-e8a5-4a42-b16a-e040e769756e'
            despertar = '238c9fa8-0aad-41ed-83f4-97be242c8f20', 'bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d'
            dormido = 'fea3413e-7e05-4911-9a71-700331f1c294', 'f15576e8-98b7-4186-b944-eafa664402d9'
            sata = '0012ee47-9041-4b5d-9b77-535fba8b1442', '0b2d69d7-a2a1-449c-9680-f91c70521c60'
            turbo = '54533251-82be-4824-96c1-47b60b740d00', 'be337238-0d82-4146-a960-4f3749d470c7'
        }
        function Ahorro($n) {
            if ($n -eq 'wifi' -and !@(Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.NdisPhysicalMedium -eq 9 }).Count) { 'na'; 'Este PC no tiene Wi-Fi'; return }
            if ($n -eq 'dormido' -and !@(Get-CimInstance -ClassName Win32_Battery -ErrorAction SilentlyContinue).Count) { 'na'; 'Este PC no tiene batería'; return }
            $a = $ahorros[$n]
            $v = @([regex]::Matches(((powercfg.exe /qh SCHEME_CURRENT $a[0] $a[1]) -join ' '), '0x([0-9a-fA-F]{8})') | ForEach-Object { [Convert]::ToInt32($_.Groups[1].Value, 16) })
            if ($v.Count -lt 2) { 'na'; 'Tu plan de energía no tiene este ajuste'; return }
            if ($v[-2] -eq 0 -and $v[-1] -eq 0) { 'si' } else { 'no' }
            (Plan) + ',' + $v[-2] + ',' + $v[-1]
        }
        function Ahorro-Pon($n, $plan, $enchufado, $bateria) {
            $a = $ahorros[$n]
            powercfg.exe /setacvalueindex $plan $a[0] $a[1] $enchufado; Comprueba 'powercfg'
            powercfg.exe /setdcvalueindex $plan $a[0] $a[1] $bateria; Comprueba 'powercfg'
            powercfg.exe /setactive (Plan); Comprueba 'powercfg'
        }
        function Ahorro-Vuelve($n, $antes, $enchufado, $bateria) {
            $b = if ($antes) { $antes.Split(',') } else { (Plan), $enchufado, $bateria }
            Ahorro-Pon $n (Plan) $b[1] $b[2]
            if ($b[0] -ne (Plan) -and ((powercfg.exe /list) -join ' ') -match $b[0]) { Ahorro-Pon $n $b[0] $b[1] $b[2] } # se puso con otro plan de energía
        }

        # Lo que trae el plan Equilibrado de este Windows, por si no hay copia.
        function Fabrica($n, $toma, $si_no) {
            $a = $ahorros[$n]; $k = 'HKLM:\SYSTEM\CurrentControlSet\Control\Power\PowerSettings\' + $a[0] + '\' + $a[1] + '\DefaultPowerSchemeValues\381b4222-f694-41f0-9685-ff5bb260df2e'
            $v = (Get-ItemProperty $k -ErrorAction SilentlyContinue).($toma + 'SettingIndex')
            if ($null -eq $v) { $si_no } else { $v }
        }
        function Sata {
            if (!@(Get-PhysicalDisk -ErrorAction Stop | Where-Object { $_.BusType -eq 'SATA' }).Count) { 'na'; 'Este PC no tiene discos SATA'; return }
            Ahorro 'sata'
        }
        function Turbo {
            if (!@(Get-CimInstance -ClassName Win32_Battery -ErrorAction SilentlyContinue).Count) { 'na'; 'Este PC no tiene batería'; return }
            $r = @(Ahorro 'turbo'); if ($r[0] -eq 'na') { $r; return }
            if ($r[1].Split(',')[2] -eq '0') { 'si' } else { 'no' }
            $r[1]
        }
        function Turbo-Pon { $r = @(Turbo); if ($r[0] -eq 'na') { throw $r[1] }; Ahorro-Pon 'turbo' (Plan) $r[1].Split(',')[1] 0 } # enchufado, como estaba

        # El modo de energía de Configuración, con la función que Microsoft documenta. El signo # es una comilla doble.
        $rapido = 'ded574b5-45a0-4f42-8737-46345c09c238'
        function Modo-Listo {
            if ('Energia.Modo' -as [type]) { return }
            $api = '[DllImport(#powrprof.dll#)] public static extern uint PowerGetUserConfiguredACPowerMode(out Guid modo); [DllImport(#powrprof.dll#)] public static extern uint PowerSetUserConfiguredACPowerMode(ref Guid modo);'
            Add-Type -Namespace Energia -Name Modo -MemberDefinition $api.Replace('#', [string][char]34) -ErrorAction Stop
        }
        function Modo {
            $g = [Guid]::Empty
            try { Modo-Listo; $fallo = [Energia.Modo]::PowerGetUserConfiguredACPowerMode([ref]$g) } catch { $fallo = 1 }
            if ($fallo) { 'na'; 'Tu Windows no tiene modos de energía'; return }
            if ([string]$g -eq $rapido) { 'si' } else { 'no' }
            [string]$g
        }
        function Modo-Pon($modo) {
            $g = if ($modo) { [Guid]$modo } else { [Guid]::Empty } # todo ceros: Equilibrado, el de fábrica
            Modo-Listo
            $fallo = [Energia.Modo]::PowerSetUserConfiguredACPowerMode([ref]$g)
            if ($fallo) { throw ('Windows no deja cambiar el modo de energía (error ' + $fallo + ')') }
        }

        $hiber = 'HKLM:\SYSTEM\CurrentControlSet\Control\Power'
        function Media {
            $k = Get-ItemProperty $hiber -ErrorAction Stop
            if ($k.HibernateEnabled -eq 0) { 'na'; 'La hibernación ya está quitada'; return }
            if ($k.HiberFileType -eq 1 -and $k.HiberFileSizePercent -lt 40) { 'si' } else { 'no' }
            [string]$k.HiberFileType + ',' + [int]$k.HiberFileSizePercent
        }
        function Media-Pon {
            if ((Get-ItemProperty $hiber -ErrorAction Stop).HibernateEnabled -eq 0) { $global:nota = 'La hibernación ya está quitada'; return } # si se marcan las dos
            powercfg.exe /hibernate /size 0; Comprueba 'powercfg' # con un tamaño puesto a mano, el tipo no se admite
            powercfg.exe /hibernate /type reduced; Comprueba 'powercfg'
        }
        function Media-Vuelve($antes) {
            powercfg.exe /hibernate /type full; Comprueba 'powercfg'
            $p = [int]($antes + ',0').Split(',')[1]
            if ($p -ge 40) { powercfg.exe /hibernate /size $p; Comprueba 'powercfg' }
        }

        function Red-Lista {
            $ids = @(Get-NetAdapter -Physical -ErrorAction SilentlyContinue | ForEach-Object { [string]$_.PnPDeviceID } | Where-Object { $_ })
            Get-CimInstance -Namespace root\wmi -ClassName MSPower_DeviceEnable -ErrorAction SilentlyContinue | Where-Object { $i = [string]$_.InstanceName; @($ids | Where-Object { $i.StartsWith($_, 'OrdinalIgnoreCase') }).Count }
        }
        function Red {
            $r = @(Red-Lista)
            if (!$r.Count) { 'na'; 'Tu tarjeta de red no tiene este ajuste'; return }
            if (@($r | Where-Object { $_.Enable }).Count) { 'no' } else { 'si' }
            @($r | ForEach-Object { [string]$_.InstanceName + '=' + [string]$_.Enable }) -join '|'
        }
        function Red-Vuelve($antes) {
            foreach ($d in @(Red-Lista)) { if ($antes.Split('|') -notcontains ([string]$d.InstanceName + '=False')) { $d | Set-CimInstance -Property @{ Enable = $true } -ErrorAction Stop } }
        }

        function Limpia-Windows {
            $k = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\'
            $que = @('Previous Installations', 'Temporary Setup Files', 'Windows Upgrade Log Files', 'Setup Log Files', 'System error memory dump files', 'System error minidump files', 'Windows Error Reporting Files', 'Device Driver Packages' | Where-Object { Test-Path ($k + $_) })
            if (!$que.Count) { throw 'Tu Windows no trae el Liberador de espacio' }
            try {
                foreach ($q in $que) { Set-ItemProperty ($k + $q) -Name StateFlags0077 -Value 2 -Type DWord -ErrorAction Stop }
                Start-Process cleanmgr.exe -ArgumentList '/sagerun:77' -Wait -ErrorAction Stop
            }
            finally { foreach ($q in $que) { Remove-ItemProperty ($k + $q) -Name StateFlags0077 -ErrorAction SilentlyContinue } }
        }

        function Maquinas {
            $f = Get-WindowsOptionalFeature -Online -FeatureName VirtualMachinePlatform -ErrorAction Stop
            if (!$f) { 'na'; 'Tu Windows no la tiene'; return }
            if ([string]$f.State -like 'Disable*') { 'si' } else { 'no' }
            [string]$f.State
        }

        function Reserva {
            $r = Get-WindowsReservedStorageState -ErrorAction Stop
            $texto = (@($r) + @($r.PSObject.Properties | ForEach-Object { $_.Value }) | ForEach-Object { [string]$_ }) -join ' '
            if ($texto -match 'Disabled') { 'si' } elseif ($texto -match 'Enabled') { 'no' } else { 'na'; 'Windows no dice cómo está' }
        }

        $hvci = 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity'
        function Integridad {
            $v = (Get-ItemProperty $hvci -ErrorAction SilentlyContinue).Enabled
            $activa = @((Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard -ErrorAction SilentlyContinue).SecurityServicesRunning) -contains 2
            if ($v -eq 0 -or ($null -eq $v -and !$activa)) { 'si' } else { 'no' }
            [string]$v
        }
        function Integridad-Quita {
            if ((Get-ItemProperty $hvci -ErrorAction SilentlyContinue).Locked -eq 1) { throw 'Está bloqueada desde la BIOS de tu PC y Windows no deja quitarla' }
            if (!(Test-Path $hvci)) { $null = New-Item $hvci -Force -ErrorAction Stop }
            Set-ItemProperty $hvci -Name Enabled -Value 0 -Type DWord -ErrorAction Stop
        }
        function Integridad-Vuelve($antes) { Set-ItemProperty $hvci -Name Enabled -Value 1 -Type DWord -ErrorAction Stop }

        function Cable-Lista { Get-NetAdapterAdvancedProperty -Name * -RegistryKeyword '*EEE' -ErrorAction SilentlyContinue | Where-Object { $_.RegistryKeyword -eq '*EEE' } }
        function Cable {
            $p = @(Cable-Lista)
            if (!$p.Count) { 'na'; 'Tu tarjeta de red no tiene este ajuste'; return }
            if (@($p | Where-Object { [string]$_.RegistryValue -ne '0' }).Count) { 'no' } else { 'si' }
            @($p | ForEach-Object { $_.Name + '=' + [string]$_.RegistryValue }) -join '|'
        }
        function Cable-Vuelve($antes) {
            foreach ($p in @(Cable-Lista)) {
                $valor = '1'
                foreach ($a in $antes.Split('|')) { if ($a.StartsWith($p.Name + '=')) { $valor = $a.Substring($p.Name.Length + 1) } }
                $p | Set-NetAdapterAdvancedProperty -RegistryValue $valor -ErrorAction Stop
            }
        }

        $verdes = 'EnableGreenEthernet', 'GigaLite', 'PowerSavingMode', 'AdvancedEEE'
        function Verde-Lista { Get-NetAdapterAdvancedProperty -Name * -ErrorAction SilentlyContinue | Where-Object { $_.RegistryKeyword -in $verdes } }
        function Verde-Clave($p) { $p.Name + '/' + $p.RegistryKeyword + '=' }
        function Verde {
            $p = @(Verde-Lista)
            if (!$p.Count) { 'na'; 'Tu tarjeta de red no tiene estos ahorros'; return }
            if (@($p | Where-Object { [string]$_.RegistryValue -ne '0' }).Count) { 'no' } else { 'si' }
            @($p | ForEach-Object { (Verde-Clave $_) + [string]$_.RegistryValue }) -join '|'
        }
        function Verde-Vuelve($antes) {
            foreach ($p in @(Verde-Lista)) {
                $valor = '1'; $clave = Verde-Clave $p
                foreach ($a in $antes.Split('|')) { if ($a.StartsWith($clave)) { $valor = $a.Substring($clave.Length) } }
                if ([string]$p.RegistryValue -ne $valor) { $p | Set-NetAdapterAdvancedProperty -RegistryValue $valor -ErrorAction Stop }
            }
        }

        # La banda preferida del Wi-Fi: cada marca la llama y la numera a su manera, así que se busca por su texto.
        function Banda-Valor($p, $ghz) {
            for ($i = 0; $i -lt @($p.ValidDisplayValues).Count; $i++) {
                $t = [string]@($p.ValidDisplayValues)[$i]
                if ($t -match ('(^|[^.\d])' + $ghz + '(\.\d)?\s*G') -and $t -notmatch '2\.4|only|solo') { return [string]@($p.ValidRegistryValues)[$i] }
            }
        }
        function Banda-Lista {
            Get-NetAdapterAdvancedProperty -Name * -ErrorAction SilentlyContinue |
                Where-Object { ($_.RegistryKeyword -in 'RoamingPreferredBandType', 'PreferredBand', 'PreferBand' -or $_.DisplayName -match '^Prefer(red)? Band|^Banda preferida') -and (Banda-Valor $_ 5) }
        }
        function Banda-Falta { Banda-Lista | Where-Object { [string]$_.RegistryValue -notin @((Banda-Valor $_ 5), (Banda-Valor $_ 6) | Where-Object { $_ }) } }
        function Banda {
            $p = @(Banda-Lista)
            if (!$p.Count) { 'na'; 'Tu tarjeta de red no deja elegir la banda'; return }
            if (@(Banda-Falta).Count) { 'no' } else { 'si' }
            @($p | ForEach-Object { (Verde-Clave $_) + [string]$_.RegistryValue }) -join '|'
        }
        function Banda-Pon { foreach ($p in @(Banda-Falta)) { $p | Set-NetAdapterAdvancedProperty -RegistryValue (Banda-Valor $p 5) -ErrorAction Stop } }
        function Banda-Vuelve($antes) {
            foreach ($p in @(Banda-Lista)) {
                $valor = [string]$p.DefaultRegistryValue; if (!$valor) { $valor = '0' }; $clave = Verde-Clave $p
                foreach ($a in $antes.Split('|')) { if ($a.StartsWith($clave)) { $valor = $a.Substring($clave.Length) } }
                if ([string]$p.RegistryValue -ne $valor) { $p | Set-NetAdapterAdvancedProperty -RegistryValue $valor -ErrorAction Stop }
            }
        }

        $publicos = [ordered]@{
            Cloudflare = '1.1.1.1', '1.0.0.1', '2606:4700:4700::1111', '2606:4700:4700::1001'
            Google = '8.8.8.8', '8.8.4.4', '2001:4860:4860::8888', '2001:4860:4860::8844'
            Quad9 = '9.9.9.9', '149.112.112.112', '2620:fe::fe', '2620:fe::9'
        }
        function Dns-Tarjetas { Get-NetAdapter -Physical -ErrorAction Stop | Where-Object { $_.Status -eq 'Up' } }
        function Dns-Fijo($guid, $v) { [string](Get-ItemProperty ('HKLM:\SYSTEM\CurrentControlSet\Services\' + $v + '\Parameters\Interfaces\' + $guid) -ErrorAction SilentlyContinue).NameServer }
        function Dns {
            $t = @(Dns-Tarjetas)
            if (!$t.Count) { 'na'; 'No hay ninguna red conectada'; return }
            $suyos = @($t | Where-Object { $f = Dns-Fijo $_.InterfaceGuid 'Tcpip'; @($publicos.Values | Where-Object { $f -and $f.StartsWith($_[0]) }).Count })
            if ($suyos.Count -eq $t.Count) { 'si' } else { 'no' }
            @($t | ForEach-Object { [string]$_.InterfaceGuid + '~' + (Dns-Fijo $_.InterfaceGuid 'Tcpip') + '~' + (Dns-Fijo $_.InterfaceGuid 'Tcpip6') }) -join '|'
        }
        function Dns-Mide($servidor) {
            $ms = foreach ($web in 'google.com', 'youtube.com', 'amazon.com', 'wikipedia.org', 'instagram.com', 'microsoft.com', 'github.com', 'twitch.tv', 'reddit.com') {
                $reloj = [Diagnostics.Stopwatch]::StartNew()
                try { $null = Resolve-DnsName $web -Type A -Server $servidor -DnsOnly -NoHostsFile -QuickTimeout -ErrorAction Stop; $reloj.Elapsed.TotalMilliseconds } catch { 2000 }
            }
            [int]@($ms | Sort-Object)[4]
        }
        function Dns-Elige {
            $t = @(Dns-Tarjetas)
            $actual = @($t | ForEach-Object { (Get-DnsClientServerAddress -InterfaceIndex $_.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue).ServerAddresses } | Where-Object { $_ })[0]
            $ahora = if ($actual) { Dns-Mide $actual } else { 2000 }
            $mejor = $publicos.Keys | ForEach-Object { [pscustomobject]@{ Nombre = $_; Ms = Dns-Mide $publicos[$_][0] } } | Sort-Object Ms | Select-Object -First 1
            if ($mejor.Ms -ge 2000) { throw 'Ningún DNS público responde desde tu red' }
            if ($mejor.Ms -gt $ahora * 0.8 -or $ahora - $mejor.Ms -lt 3) { $global:nota = 'El tuyo ya es rápido (' + $ahora + ' ms; ' + $mejor.Nombre + ', ' + $mejor.Ms + ' ms). No se cambia'; return }
            foreach ($a in $t) {
                try { Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ServerAddresses $publicos[$mejor.Nombre] -ErrorAction Stop }
                catch { Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ServerAddresses $publicos[$mejor.Nombre][0, 1] -ErrorAction Stop } # sin IPv6
            }
            Clear-DnsClientCache -ErrorAction SilentlyContinue
            $global:nota = $mejor.Nombre + ': ' + $mejor.Ms + ' ms (antes ' + $ahora + ' ms)'
        }
        function Dns-Vuelve($antes) {
            foreach ($a in @(Dns-Tarjetas)) {
                $fijos = @()
                foreach ($linea in $antes.Split('|')) { $p = $linea.Split('~'); if ($p[0] -eq [string]$a.InterfaceGuid) { $fijos = @(($p[1] + ',' + $p[2]) -split '[, ]+' | Where-Object { $_ }) } }
                Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ResetServerAddresses -ErrorAction Stop
                if ($fijos.Count) { Set-DnsClientServerAddress -InterfaceIndex $a.ifIndex -ServerAddresses $fijos -ErrorAction Stop }
            }
            Clear-DnsClientCache -ErrorAction SilentlyContinue
        }

        """;
}
