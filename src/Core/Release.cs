using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FreedomISO.Core;

/// <summary>
/// La última versión publicada, tal como la cuenta "ultima.txt": en la primera línea la versión, en la segunda
/// el SHA-256 del .exe y después las novedades, una por línea.
/// </summary>
public sealed class Release
{
    public Version Version { get; }
    public string Sha256 { get; }
    public IReadOnlyList<string> News { get; }
    Release(Version version, string sha256, IReadOnlyList<string> news) { Version = version; Sha256 = sha256; News = news; }

    /// <returns>null si el texto no es lo esperado: por ejemplo, la página de entrada del Wi-Fi de un hotel.</returns>
    public static Release? Read(string text)
    {
        var lines = text.TrimStart('\uFEFF').Split('\n').Select(l => l.Trim()).ToList();
        if (lines.Count < 2 || !Regex.IsMatch(lines[0], @"^\d{1,4}\.\d{1,4}\.\d{1,4}$") || !Regex.IsMatch(lines[1], "^[0-9a-fA-F]{64}$")) return null;
        return new Release(Version.Parse(lines[0]), lines[1].ToLowerInvariant(), lines.Skip(2).Where(l => l.Length > 0).Take(10).ToList());
    }

    /// <summary>Solo hacia delante: una versión igual o más vieja nunca se ofrece.</summary>
    public bool IsNewerThan(Version mine) => Version > new Version(mine.Major, mine.Minor, Math.Max(0, mine.Build));

    /// <summary>Abierto desde dentro del ZIP, Windows usa una copia temporal: actualizarla no serviría de nada.</summary>
    public static bool IsTemporary(string exe) => exe.IndexOf(@"\AppData\Local\Temp\", StringComparison.OrdinalIgnoreCase) >= 0;
}
