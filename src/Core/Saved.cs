using System;
using System.Globalization;
using Microsoft.Win32;

namespace FreedomISO.Core;

/// <summary>Un valor del registro escrito como texto, para guardarlo antes de cambiarlo y poder devolverlo igual.</summary>
public static class Saved
{
    public const string Absent = "-";

    public static string Encode(object? value, RegistryValueKind kind) => value switch
    {
        null => Absent,
        int number => $"{(int)kind}:{number.ToString(CultureInfo.InvariantCulture)}",
        long number => $"{(int)kind}:{number.ToString(CultureInfo.InvariantCulture)}",
        string text => $"{(int)kind}:{text}",
        string[] lines => $"{(int)kind}:{string.Join("\0", lines)}",
        byte[] bytes => $"{(int)kind}:{Convert.ToBase64String(bytes)}",
        _ => throw new ArgumentException("Tipo de valor desconocido: " + value.GetType().Name),
    };

    /// <returns>null si antes no existía: hay que borrarlo.</returns>
    public static (object Value, RegistryValueKind Kind)? Decode(string text)
    {
        if (text == Absent) return null;
        var colon = text.IndexOf(':');
        var kind = (RegistryValueKind)int.Parse(text.Substring(0, colon), CultureInfo.InvariantCulture);
        var value = text.Substring(colon + 1);
        return (kind switch
        {
            RegistryValueKind.DWord => int.Parse(value, CultureInfo.InvariantCulture),
            RegistryValueKind.QWord => long.Parse(value, CultureInfo.InvariantCulture),
            RegistryValueKind.MultiString => value.Split('\0'),
            RegistryValueKind.String or RegistryValueKind.ExpandString => value,
            _ => Convert.FromBase64String(value),
        }, kind);
    }
}
