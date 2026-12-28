using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FreedomISO.Core;

/// <summary>Traduce una entrada de "Uninstall" del registro a un programa de la lista.</summary>
public static class DesktopEntry
{
    /// <returns>null si no es algo que el usuario deba ver o pueda quitar.</returns>
    public static AppItem? Read(string id, string keyName, IReadOnlyDictionary<string, object?> values, Func<string, bool> exists)
    {
        string Text(string name) => values.TryGetValue(name, out var v) ? Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim() ?? "" : "";
        long Number(string name) => long.TryParse(Text(name), out var n) ? n : 0;

        var name = Text("DisplayName");
        if (name.Length == 0 || Number("SystemComponent") == 1 || Number("NoRemove") == 1) return null;
        if (Text("ParentKeyName").Length > 0 || Text("ParentDisplayName").Length > 0) return null;
        if (Text("ReleaseType").IndexOf("Update", StringComparison.OrdinalIgnoreCase) >= 0 || Text("ReleaseType") == "Hotfix") return null;
        if (Catalog.IsProtectedDesktop(name)) return null;

        var isMsi = Number("WindowsInstaller") == 1 && CommandLine.ProductCode(keyName) == keyName;
        var uninstaller = isMsi ? CommandLine.ForMsi(keyName) : CommandLine.Parse(Text("UninstallString"), exists);
        if (uninstaller == null) return null;
        var quiet = isMsi ? CommandLine.ForMsiQuiet(keyName) : CommandLine.Parse(Text("QuietUninstallString"), exists) ?? uninstaller.ForceChromium();

        var (verdict, note) = Catalog.ForDesktop(name);
        var kilobytes = Number("EstimatedSize");
        return new AppItem
        {
            Id = id,
            Kind = AppKind.Desktop,
            Name = name,
            Publisher = Text("Publisher"),
            Verdict = verdict,
            Note = note,
            SizeBytes = kilobytes > 0 ? kilobytes * 1024 : null,
            Icon = Text("DisplayIcon") is { Length: > 0 } icon ? Environment.ExpandEnvironmentVariables(icon) : null,
            InstallPath = Text("InstallLocation").Trim('"') is { Length: > 0 } path ? path : null,
            Uninstaller = uninstaller,
            QuietUninstaller = quiet,
        };
    }

    /// <summary>El mismo programa puede estar apuntado en el registro de 64 y en el de 32 bits.</summary>
    public static List<AppItem> Deduplicate(IEnumerable<AppItem> items) => items
        .GroupBy(a => (a.Name.ToUpperInvariant(), a.Uninstaller?.File.ToUpperInvariant(), a.Uninstaller?.Arguments.ToUpperInvariant()))
        .Select(g => g.First()).ToList();

    /// <summary>Separa "C:\x\app.exe,-101" en archivo e índice.</summary>
    public static (string File, int Index) SplitIcon(string icon)
    {
        var comma = icon.LastIndexOf(',');
        if (comma > 0 && int.TryParse(icon.Substring(comma + 1).Trim(), out var index))
            return (icon.Substring(0, comma).Trim().Trim('"'), index);
        return (icon.Trim().Trim('"'), 0);
    }

    /// <summary>Windows Installer guarda los códigos de producto con cada bloque dado la vuelta.</summary>
    public static string PackProductCode(string productCode)
    {
        var hex = productCode.Trim('{', '}').Replace("-", "").ToUpperInvariant();
        var blocks = new[] { 8, 4, 4, 2, 2, 2, 2, 2, 2, 2, 2 };
        var result = "";
        var at = 0;
        foreach (var length in blocks)
        {
            result += new string(hex.Substring(at, length).Reverse().ToArray());
            at += length;
        }
        return result;
    }
}
