using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace FreedomISO.Core;

/// <summary>El antes y el después, con números del propio PC. No adorna: si casi no cambia, lo dice.</summary>
public static class Comparison
{
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    /// <summary>Un arranque suelto engaña: puede haber una actualización por medio. Se mira el del centro de los últimos.</summary>
    const int Boots = 5;

    /// <param name="before">RAM y procesos guardados, como "5,8 GB y 210 procesos".</param>
    /// <param name="now">Lo mismo, ahora.</param>
    /// <param name="since">Cuándo se guardó <paramref name="before"/>.</param>
    /// <param name="facts">Líneas "DATO, arranque, fecha~milisegundos" de <see cref="TweakScript.Facts"/>.</param>
    public static List<(string Title, string Text)> Lines(string before, string now, DateTime since, IEnumerable<string> facts)
    {
        var boots = facts.Select(l => l.Split('\t')).Where(p => p.Length == 3 && p[0] == "DATO" && p[1] == "arranque").Select(p => p[2].Split('~'))
            .Where(p => p.Length == 2).Select(p => (When: Number(p[0]), Seconds: Number(p[1]) / 1000)).Where(b => b.When > 0 && b.Seconds > 0).OrderByDescending(b => b.When).ToList();
        var mark = since.ToFileTimeUtc();
        var old = boots.Where(b => b.When <= mark).Take(Boots).Select(b => b.Seconds).ToList();
        var recent = boots.Where(b => b.When > mark).Take(Boots).Select(b => b.Seconds).ToList();
        var lines = new List<(string, string)>
        {
            ("Tiempo de arranque", boots.Count == 0 ? "Windows no tiene apuntado ningún arranque"
                : recent.Count == 0 ? "Todavía no hay ningún arranque apuntado desde entonces. Reinicia y vuelve a mirar"
                : old.Count == 0 ? $"Ahora: {Seconds(Middle(recent))}. No hay ninguno apuntado de antes para comparar"
                : Change(Middle(old), Middle(recent), Seconds, 2) + $" ({Count(old.Count)} de antes y {recent.Count} de ahora)"),
        };
        if (Read(before) is { } a && Read(now) is { } b)
        {
            lines.Add(("RAM en uso", Change(a.Gigabytes, b.Gigabytes, v => v.ToString("0.0", Spanish) + " GB", 0.2)));
            lines.Add(("Procesos abiertos", Change(a.Processes, b.Processes, v => v.ToString("0", Spanish), 5)));
        }
        return lines;
    }

    static string Count(int boots) => boots == 1 ? "1 arranque" : boots + " arranques";
    static string Seconds(double value) => value.ToString("0", Spanish) + " s";
    static double Number(string text) => double.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0;

    static double Middle(List<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
    }

    /// <param name="noise">Una diferencia menor no significa nada.</param>
    static string Change(double before, double now, Func<double, string> show, double noise)
    {
        var gap = Math.Abs(before - now);
        return $"Antes: {show(before)}. Ahora: {show(now)}. " + (gap < noise || gap < before * 0.05 ? "Casi igual" : show(gap) + (now < before ? " menos" : " más"));
    }

    static (double Gigabytes, double Processes)? Read(string text)
    {
        var match = Regex.Match(text, @"^(\d+,\d) (?:de \d+,\d )?GB y (\d+) procesos$");
        return match.Success ? (double.Parse(match.Groups[1].Value, Spanish), double.Parse(match.Groups[2].Value, Spanish)) : null;
    }
}
