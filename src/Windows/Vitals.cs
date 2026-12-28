using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace FreedomISO.Windows;

/// <summary>RAM en uso y procesos abiertos, para ver con números si los ajustes sirven.</summary>
static class Vitals
{
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");

    [StructLayout(LayoutKind.Sequential)]
    struct Memory
    {
        public uint Length, Load;
        public ulong Total, Available, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, Extended;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory memory);

    static string Gigabytes(ulong bytes) => (bytes / 1073741824.0).ToString("0.0", Spanish);

    static string Now(bool total)
    {
        var memory = new Memory { Length = (uint)Marshal.SizeOf<Memory>() };
        if (!GlobalMemoryStatusEx(ref memory)) return "";
        var processes = Process.GetProcesses();
        foreach (var process in processes) process.Dispose();
        return $"{Gigabytes(memory.Total - memory.Available)}{(total ? " de " + Gigabytes(memory.Total) : "")} GB y {processes.Length} procesos";
    }

    /// <summary>Se guarda una sola vez, justo antes del primer cambio.</summary>
    public static void SaveBaseline()
    {
        if (Values.Before("medida", "antes") == null) Restart();
    }

    /// <summary>Empieza a comparar desde este momento. Sirve para probar un ajuste suelto.</summary>
    public static void Restart()
    {
        Values.Remember("medida", "antes", Now(false));
        Values.Remember("medida", "cuando", DateTime.UtcNow.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Lo guardado, lo de ahora y desde cuándo; o null si aún no hay nada guardado.</summary>
    public static (string Before, string Now, DateTime Since)? Compare()
    {
        if (Values.Before("medida", "antes") is not { Length: > 0 } before) return null;
        // Hasta la 0.5 no se guardaba la fecha, pero Windows apunta cuándo se escribió la clave, y solo se escribía una vez.
        var since = long.TryParse(Values.Before("medida", "cuando"), NumberStyles.None, CultureInfo.InvariantCulture, out var saved) ? DateTime.FromFileTimeUtc(saved) : Values.Written("medida");
        return since is { } date ? (before, Now(false), date) : null;
    }

    public static string Text() => "RAM en uso: " + Now(true) + (Values.Before("medida", "antes") is { Length: > 0 } before ? $"   ·   Antes de optimizar: {before}" : "");
}
