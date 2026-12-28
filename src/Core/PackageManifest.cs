using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FreedomISO.Core;

/// <summary>Lo que interesa del AppxManifest.xml de una app de Windows: si aparece en Inicio y cuál es su icono.</summary>
public sealed class PackageManifest
{
    public bool HasVisibleApp { get; private set; }
    /// <summary>Solo si viene escrito tal cual; muchas apps ponen una referencia a otro archivo.</summary>
    public string? DisplayName { get; private set; }
    public string? IconFile { get; private set; }
    public string? IconPlate { get; private set; }

    public static PackageManifest Read(string packageFolder)
    {
        var result = new PackageManifest();
        var file = Path.Combine(packageFolder, "AppxManifest.xml");
        if (!File.Exists(file)) return result;

        var document = XDocument.Load(file);
        var title = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "DisplayName" && e.Parent?.Name.LocalName == "Properties")?.Value;
        if (!string.IsNullOrWhiteSpace(title) && !title!.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase)) result.DisplayName = title;

        var visuals = document.Descendants().Where(e => e.Name.LocalName == "VisualElements").ToList();
        static string? Attr(XElement e, string name) => (string?)e.Attribute(name);
        var visible = visuals.FirstOrDefault(e => !string.Equals(Attr(e, "AppListEntry"), "none", StringComparison.OrdinalIgnoreCase));
        result.HasVisibleApp = visible != null;

        var visual = visible ?? visuals.FirstOrDefault();
        if (visual == null) return result;
        foreach (var name in new[] { "Square44x44Logo", "Square150x150Logo" })
        {
            var logo = Attr(visual, name);
            if (string.IsNullOrEmpty(logo)) continue;
            var found = FindLogo(packageFolder, logo!);
            if (found == null) continue;
            result.IconFile = found;
            var background = Attr(visual, "BackgroundColor");
            var unplated = Path.GetFileName(found).IndexOf("unplated", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!unplated && !string.Equals(background, "transparent", StringComparison.OrdinalIgnoreCase)) result.IconPlate = background;
            break;
        }
        return result;
    }

    /// <summary>
    /// El manifiesto dice "Logo.png", pero en disco hay variantes: Logo.scale-200.png,
    /// Logo.targetsize-48_altform-unplated.png... Elige la más nítida para un fondo oscuro.
    /// </summary>
    public static string? FindLogo(string packageFolder, string logo)
    {
        var path = Path.Combine(packageFolder, logo.Replace('\\', Path.DirectorySeparatorChar));
        var folder = Path.GetDirectoryName(path)!;
        if (!Directory.Exists(folder)) return null;
        var stem = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        return Directory.EnumerateFiles(folder)
            .Where(f => string.Equals(Path.GetExtension(f), extension, StringComparison.OrdinalIgnoreCase))
            .Select(f => (File: f, Name: Path.GetFileNameWithoutExtension(f)))
            .Where(f => f.Name.Equals(stem, StringComparison.OrdinalIgnoreCase) || f.Name.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase))
            .Select(f => (f.File, Score: Score(f.Name.Substring(stem.Length).ToLowerInvariant())))
            .Where(f => f.Score > 0)
            .OrderByDescending(f => f.Score).ThenBy(f => f.File, StringComparer.OrdinalIgnoreCase)
            .Select(f => f.File).FirstOrDefault();
    }

    static int Score(string variant)
    {
        if (variant.Contains("contrast-") && !variant.Contains("contrast-standard")) return 0;
        var score = 1000;
        if (variant.Contains("altform-unplated")) score += 3000;
        else if (variant.Contains("altform-lightunplated")) score += 2000;
        var target = Regex.Match(variant, @"targetsize-(\d+)");
        var scale = Regex.Match(variant, @"scale-(\d+)");
        var pixels = target.Success ? int.Parse(target.Groups[1].Value)
            : scale.Success ? 44 * int.Parse(scale.Groups[1].Value) / 100 : 44;
        // Se dibuja a 40 px, hasta 80 en pantallas al 200 %: mejor pasarse que quedarse corto.
        return score + (pixels >= 64 ? 900 - Math.Min(pixels, 600) : pixels * 5);
    }
}
