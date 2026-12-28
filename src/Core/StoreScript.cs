using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FreedomISO.Core;

/// <summary>
/// El PowerShell que quita una app de Windows del todo. Quitarla solo a un usuario no basta: Windows guarda
/// una copia de fábrica y la vuelve a poner. No puede llevar comillas dobles, porque viaja dentro de unas.
/// </summary>
public static class StoreScript
{
    public static bool IsSafe(string name, string family) =>
        Regex.IsMatch(name, @"^[A-Za-z0-9.\-]+$") && Regex.IsMatch(family, @"^[A-Za-z0-9.\-]+_[a-z0-9]{13}$") && !Catalog.IsProtectedStore(name);

    public static string Remove(string name, string family, string userSid)
    {
        if (!IsSafe(name, family)) throw new ArgumentException("Paquete no permitido: " + name);
        return Common + $"$name = '{name}'; $family = '{family}'; $user = '{userSid}'\n" + RemoveBody;
    }

    public static string List(string userSid) => Common + $"$user = '{userSid}'\n" + ListBody;

    const string Common = """
        $ProgressPreference = 'SilentlyContinue'
        try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch { }

        """;

    const string RemoveBody = """
        function Has($command, $parameter) {
            $found = Get-Command $command -ErrorAction SilentlyContinue
            [bool]($found -and $found.Parameters.ContainsKey($parameter))
        }
        function Step($title, [scriptblock]$work) {
            try { $null = & $work; 'PASO ' + $title + ': ok' }
            catch { 'PASO ' + $title + ': 0x' + $_.Exception.HResult.ToString('X8') + ' ' + ($_.Exception.Message -replace '\s+', ' ') }
        }
        function Mine { Get-AppxPackage -User $user -Name $name -ErrorAction SilentlyContinue }
        function Remove-Everywhere {
            foreach ($type in 'Bundle', 'Main') {
                foreach ($package in @(Get-AppxPackage -AllUsers -PackageTypeFilter $type -Name $name -ErrorAction SilentlyContinue)) {
                    Step ('todos los usuarios (' + $type + ')') { Remove-AppxPackage -Package $package.PackageFullName -AllUsers -ErrorAction Stop }
                }
            }
            foreach ($package in @(Mine)) {
                Step 'tu usuario' { Remove-AppxPackage -Package $package.PackageFullName -User $user -ErrorAction Stop }
            }
        }
        Step 'copia de fábrica' {
            foreach ($package in @(Get-AppxProvisionedPackage -Online -ErrorAction Stop | Where-Object { $_.DisplayName -eq $name })) {
                $extra = @{}
                if (Has 'Remove-AppxProvisionedPackage' 'AllUsers') { $extra.AllUsers = $true }
                Remove-AppxProvisionedPackage -Online -PackageName $package.PackageName -ErrorAction Stop @extra
            }
        }
        Remove-Everywhere
        if (@(Mine).Count -gt 0) {
            if (Has 'Set-NonRemovableAppsPolicy' 'NonRemovable') {
                Step 'desbloqueo' { Set-NonRemovableAppsPolicy -Online -PackageFamilyName $family -NonRemovable $false -ErrorAction Stop }
            }
            Remove-Everywhere
        }
        'QUEDAN ' + @(Mine).Count
        """;

    const string ListBody = """
        foreach ($p in Get-AppxPackage -User $user -PackageTypeFilter Main) {
            'APP' + [char]9 + $p.Name + [char]9 + $p.PackageFullName + [char]9 + $p.PackageFamilyName + [char]9 + $p.InstallLocation + [char]9 + $p.SignatureKind + [char]9 + $p.IsFramework
        }
        """;

    /// <returns>Cuántas copias quedan para el usuario, o null si PowerShell no llegó al final; y el último error, si lo hubo.</returns>
    public static (int? Left, int Code, string Text) ReadOutcome(IEnumerable<string> output)
    {
        int? left = null;
        var code = 0;
        var text = "";
        foreach (var line in output)
        {
            if (line.StartsWith("QUEDAN ") && int.TryParse(line.Substring(7), out var count)) left = count;
            var error = Regex.Match(line, @"^PASO .*?: 0x([0-9A-F]{8}) (.*)$");
            if (!error.Success) continue;
            code = unchecked((int)uint.Parse(error.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            text = error.Groups[2].Value;
        }
        return (left, code, text);
    }

    public static IEnumerable<(string Name, string FullName, string Family, string Folder)> ReadList(IEnumerable<string> output)
    {
        foreach (var line in output)
        {
            var parts = line.Split('\t');
            if (parts.Length != 7 || parts[0] != "APP" || parts[5] == "System" || parts[6] == "True") continue;
            yield return (parts[1], parts[2], parts[3], parts[4]);
        }
    }
}
