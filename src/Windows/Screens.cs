using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Los Hz de cada monitor. Solo ofrece modos que Windows da por buenos para esa pantalla.</summary>
static class Screens
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Device
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Mode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields, X, Y, Orientation, FixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int Bits, Width, Height, Flags, Hz, IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }

    const int Attached = 1, Current = -1, HzField = 0x400000, Save = 1, Test = 2;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string? device, int index, ref Device info, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsExW(string device, int index, ref Mode mode, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string device, ref Mode mode, IntPtr window, int flags, IntPtr extra);

    static Mode Blank() => new() { Size = (short)Marshal.SizeOf<Mode>() };
    static ScreenMode Simple(Mode m) => new(m.Width, m.Height, m.Hz, m.Bits + "/" + m.Flags);

    /// <returns>Por monitor encendido: los Hz de ahora y los máximos con su resolución.</returns>
    public static Dictionary<string, (int Now, int Best)> Read()
    {
        var screens = new Dictionary<string, (int, int)>();
        var device = new Device { Size = Marshal.SizeOf<Device>() };
        for (var i = 0; EnumDisplayDevicesW(null, i, ref device, 0); i++, device = new Device { Size = Marshal.SizeOf<Device>() })
        {
            var mode = Blank();
            if ((device.Flags & Attached) == 0 || !EnumDisplaySettingsExW(device.Name, Current, ref mode, 0)) continue;
            var now = Simple(mode);
            var modes = new List<ScreenMode>();
            for (var m = 0; EnumDisplaySettingsExW(device.Name, m, ref mode, 0); m++) modes.Add(Simple(mode));
            screens[device.Name] = (now.Hz, Hertz.Best(now, modes));
        }
        return screens;
    }

    public static void Set(string device, int hz)
    {
        var mode = Blank();
        if (!EnumDisplaySettingsExW(device, Current, ref mode, 0)) return; // ese monitor ya no está conectado
        if (mode.Hz == hz) return;
        (mode.Hz, mode.Fields) = (hz, HzField);
        var result = ChangeDisplaySettingsExW(device, ref mode, IntPtr.Zero, Test, IntPtr.Zero);
        if (result == 0) result = ChangeDisplaySettingsExW(device, ref mode, IntPtr.Zero, Save, IntPtr.Zero);
        RunLog.Add($"  Pantalla {device}: {hz} Hz, resultado {result}");
        if (result != 0) throw new IOException($"La pantalla no acepta {hz} Hz");
    }
}
