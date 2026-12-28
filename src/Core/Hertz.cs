using System;
using System.Collections.Generic;
using System.Linq;

namespace FreedomISO.Core;

/// <summary>Un modo de pantalla. Rest agrupa lo que no se puede mezclar (colores, entrelazado, giro).</summary>
public readonly struct ScreenMode
{
    public int Width { get; }
    public int Height { get; }
    public int Hz { get; }
    public string Rest { get; }
    public ScreenMode(int width, int height, int hz, string rest = "") { Width = width; Height = height; Hz = hz; Rest = rest; }
}

public static class Hertz
{
    /// <summary>Los Hz más altos sin cambiar la resolución. Si ya está al máximo, devuelve los que tiene: 59 y 60 son lo mismo.</summary>
    public static int Best(ScreenMode now, IEnumerable<ScreenMode> modes)
    {
        if (now.Hz <= 1) return now.Hz; // 0 y 1 significan «lo que decida la pantalla» (máquinas virtuales, escritorio remoto)
        var best = modes.Where(m => m.Width == now.Width && m.Height == now.Height && m.Rest == now.Rest).Select(m => m.Hz).DefaultIfEmpty(now.Hz).Max();
        return best > now.Hz + 1 ? best : now.Hz;
    }

    public static string Encode(IEnumerable<KeyValuePair<string, int>> screens) => string.Join("|", screens.Select(s => s.Key + "=" + s.Value));

    public static Dictionary<string, int> Decode(string text)
    {
        var screens = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in text.Split('|'))
        {
            var cut = part.LastIndexOf('=');
            if (cut > 0 && int.TryParse(part.Substring(cut + 1), out var hz)) screens[part.Substring(0, cut)] = hz;
        }
        return screens;
    }
}
