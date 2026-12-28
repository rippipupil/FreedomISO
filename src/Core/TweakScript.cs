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

    public static string CleanComponents => Start("") + """
        Dism.exe /Online /Cleanup-Image /StartComponentCleanup | Out-Null
        if ($LASTEXITCODE -in 0, 3010) { 'HECHO' } else { 'FALLO' + [char]9 + 'Windows no pudo limpiarlos (error ' + $LASTEXITCODE + ')' }
        """;

    /// <summary>Datos del PC para <see cref="Advice"/>. Cada uno por su cuenta: si uno falla, los demás salen igual.</summary>
    public static string Facts => """
        $ProgressPreference = 'SilentlyContinue'; $ErrorActionPreference = 'SilentlyContinue'
        function Dato($clave, $valor) { 'DATO' + [char]9 + $clave + [char]9 + $valor }
        try { Dato 'version' ([Environment]::OSVersion.Version.Build) } catch { }
        try { Get-CimInstance -ClassName Win32_PhysicalMemory | ForEach-Object { Dato 'ram' ((@($_.Capacity, $_.Speed, $_.ConfiguredClockSpeed, $_.FormFactor) | ForEach-Object { [string]$_ }) -join '~') } } catch { }
        try { Get-Partition -DriveLetter $env:SystemDrive[0] | Get-Disk | Get-PhysicalDisk | ForEach-Object { Dato 'disco' $_.MediaType } } catch { }
        try { Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.NdisPhysicalMedium -eq 14 } | ForEach-Object { Dato 'cable' $_.ReceiveLinkSpeed } } catch { }
        try { if (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object { $_.DisplayName -like 'NVIDIA App*' }) { Dato 'nvidia' 1 } } catch { }
        try { Get-WinEvent -FilterHashtable @{ LogName = 'Microsoft-Windows-Diagnostics-Performance/Operational'; Id = 100 } -MaxEvents 60 | ForEach-Object {
            $total = (([xml]$_.ToXml()).Event.EventData.Data | Where-Object { $_.Name -eq 'BootTime' }).'#text'
            Dato 'arranque' ([string]$_.TimeCreated.ToFileTimeUtc() + '~' + $total) } } catch { }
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
        function Restaura($n, $antes) {
            $tipo = switch ($antes) { '2,1' { 'delayed-auto' } '3,0' { 'demand' } '3,1' { 'demand' } '4,0' { 'disabled' } default { 'auto' } }
            if (!$antes -and $n -eq 'WSearch') { $tipo = 'delayed-auto' }
            sc.exe config $n start= $tipo | Out-Null; Comprueba 'servicio'
            if ($tipo -like '*auto') { Start-Service -Name $n -ErrorAction SilentlyContinue -WarningAction SilentlyContinue }
        }
        function A-Ratos($n) { $r = @(Servicio $n); if ($r[0] -eq 'na') { $r } else { if ($r[1] -like '2,*') { 'no' } else { 'si' }; $r[1] } }
        function Tareas { Get-ScheduledTask -TaskPath '\Microsoft\Windows\Application Experience\' -ErrorAction SilentlyContinue | Where-Object { $_.TaskName -like 'Microsoft Compatibility Appraiser*' } }

        $dx = 'Registry::HKEY_USERS\' + $user + '\Software\Microsoft\DirectX\UserGpuPreferences'
        function Grafica { [string](Get-ItemProperty $dx -ErrorAction SilentlyContinue).DirectXUserGlobalSettings }
        function Grafica-Pon($valor) {
            $texto = (Grafica) -replace 'SwapEffectUpgradeEnable=\d;?', ''
            if ($valor) { if ($texto -and !$texto.EndsWith(';')) { $texto += ';' }; $texto += 'SwapEffectUpgradeEnable=' + $valor + ';' }
            if (!(Test-Path $dx)) { $null = New-Item $dx -Force -ErrorAction Stop }
            Set-ItemProperty $dx -Name DirectXUserGlobalSettings -Value $texto -ErrorAction Stop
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

        $wifi = '19cbb8fa-5279-450e-9fac-8a3d5fedd0c1', '12bbebe6-58d6-4636-95bb-3217ef867c1a'
        function Wifi {
            if (!@(Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.NdisPhysicalMedium -eq 9 }).Count) { 'na'; 'Este PC no tiene Wi-Fi'; return }
            $v = @([regex]::Matches(((powercfg.exe /qh SCHEME_CURRENT $wifi[0] $wifi[1]) -join ' '), '0x([0-9a-fA-F]{8})') | ForEach-Object { [Convert]::ToInt32($_.Groups[1].Value, 16) })
            if ($v.Count -lt 2) { 'na'; 'Tu plan de energía no tiene este ajuste'; return }
            if ($v[-2] -eq 0 -and $v[-1] -eq 0) { 'si' } else { 'no' }
            (Plan) + ',' + $v[-2] + ',' + $v[-1]
        }
        function Wifi-Pon($plan, $enchufado, $bateria) {
            powercfg.exe /setacvalueindex $plan $wifi[0] $wifi[1] $enchufado; Comprueba 'powercfg'
            powercfg.exe /setdcvalueindex $plan $wifi[0] $wifi[1] $bateria; Comprueba 'powercfg'
            powercfg.exe /setactive (Plan); Comprueba 'powercfg'
        }
        function Wifi-Vuelve($antes) {
            $a = if ($antes) { $antes.Split(',') } else { (Plan), 0, 2 }
            Wifi-Pon (Plan) $a[1] $a[2]
            if ($a[0] -ne (Plan) -and ((powercfg.exe /list) -join ' ') -match $a[0]) { Wifi-Pon $a[0] $a[1] $a[2] } # se puso con otro plan de energía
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
