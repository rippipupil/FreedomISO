using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FreedomISO.Core;

/// <summary>Lo que se mide en Analizar.</summary>
public enum Measure
{
    /// <summary>% del procesador ocupado sin hacer nada.</summary>
    Idle,
    /// <summary>% de la RAM en uso.</summary>
    RamLoad,
    OneCore, AllCores,
    /// <summary>% que pierde el procesador tras un rato a tope.</summary>
    Drop,
    /// <summary>GB/s.</summary>
    RamCopy,
    /// <summary>Nanosegundos.</summary>
    RamDelay,
    /// <summary>MB/s.</summary>
    DiskRead, DiskWrite,
    /// <summary>Milisegundos por lectura pequeña y suelta.</summary>
    DiskDelay,
    /// <summary>Milisegundos hasta el router, cuánto baila y % perdido.</summary>
    Router, RouterJitter, RouterLoss,
    Ping, Jitter, Loss,
    /// <summary>Mbps.</summary>
    Down, Up,
    /// <summary>Ping mientras se descarga y mientras se sube.</summary>
    PingDown, PingUp,
}

public sealed class Measures
{
    readonly Dictionary<Measure, double> _values = new();

    /// <summary>null si esa prueba no se hizo o no salió.</summary>
    public double? this[Measure what]
    {
        get => _values.TryGetValue(what, out var value) ? value : null;
        set
        {
            if (value is { } v && !double.IsNaN(v) && !double.IsInfinity(v)) _values[what] = v;
            else _values.Remove(what);
        }
    }

    public string Encode() => string.Join("|", _values.OrderBy(v => v.Key).Select(v => v.Key + "=" + v.Value.ToString("0.###", CultureInfo.InvariantCulture)));

    public static Measures Decode(string text)
    {
        var measures = new Measures();
        foreach (var pair in text.Split('|').Select(p => p.Split('=')).Where(p => p.Length == 2))
            if (Enum.TryParse<Measure>(pair[0], out var what) && Enum.IsDefined(typeof(Measure), what) && double.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) measures[what] = value;
        return measures;
    }

    /// <summary>El valor del centro: un tirón suelto no lo mueve.</summary>
    public static double? Middle(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? null : (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
    }

    /// <summary>Cuánto cambia, de media, entre una respuesta y la siguiente.</summary>
    public static double? Shake(IReadOnlyList<double> values) => values.Count < 2 ? null : values.Skip(1).Zip(values, (b, a) => Math.Abs(b - a)).Average();

    /// <summary>% que baja del principio al final. El primer segundo no cuenta: el procesador aún está subiendo de marcha.</summary>
    public static double? Fall(IReadOnlyList<double> perSecond)
    {
        if (perSecond.Count < 9) return null;
        var start = Middle(perSecond.Skip(1).Take(3))!.Value;
        var end = Middle(perSecond.Skip(perSecond.Count - 5))!.Value;
        return start <= 0 ? null : Math.Max(0, (1 - end / start) * 100);
    }
}
