using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using FreedomISO.Core;
using Microsoft.Win32;

namespace FreedomISO.Windows;

/// <summary>Los servicios de otras marcas que arrancan con el PC. Apagar uno es pasarlo a manual: no se para ni se borra, y su programa puede pedirlo.</summary>
static class Services
{
    const string Root = @"SYSTEM\CurrentControlSet\Services\", Backup = "arranque";
    const uint Automatic = 2, Manual = 3, Same = 0xFFFFFFFF;

    public static IEnumerable<(string Name, string Title, string File, bool On)> Read()
    {
        using var root = Registry.LocalMachine.OpenSubKey(Root);
        foreach (var name in root?.GetSubKeyNames() ?? new string[0])
        {
            using var key = root!.OpenSubKey(name);
            if (key?.GetValue("Start") is not int start || key.GetValue("Type") is not int type) continue;
            if ((type & 0x30) == 0 || (type & 0xC0) != 0 || key.GetValue("LaunchProtected") is int and not 0) continue; // drivers, servicios por usuario y protegidos
            if (start != Automatic && Values.Before(Backup, name) == null) continue;
            if (key.GetValue("ImagePath") is not string text || CommandLine.Parse(text, File.Exists) is not { } command || !File.Exists(command.File)) continue;
            yield return (name, Title(key.GetValue("DisplayName") as string, name), command.File, start == Automatic);
        }
    }

    /// <summary>Algunos nombres son una referencia a un texto de otro archivo ("@algo.dll,-100"): entonces vale el nombre corto.</summary>
    static string Title(string? display, string name) => string.IsNullOrWhiteSpace(display) || display![0] == '@' ? name : display.Trim();

    public static bool IsOn(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(Root + name);
        return key?.GetValue("Start") is 2;
    }

    /// <summary>Si FreedomISO lo pasó a manual y nadie lo ha encendido desde aquí.</summary>
    public static bool Changed(string name) => Values.Before(Backup, name) != null;

    static int Delayed(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(Root + name);
        return key?.GetValue("DelayedAutostart") is 1 ? 1 : 0;
    }

    public static void Set(string name, bool on)
    {
        if (!on)
        {
            if (!IsOn(name)) throw new IOException("ese servicio ya no está o ya no arranca solo");
            Values.Remember(Backup, name, $"{Automatic},{Delayed(name)}");
        }
        var manager = Check(OpenSCManager(null, null, 1));
        try
        {
            var service = Check(OpenService(manager, name, 2)); // 2: permiso para cambiar su configuración
            try
            {
                if (!ChangeServiceConfig(service, Same, on ? Automatic : Manual, Same, null, null, IntPtr.Zero, null, null, null, null)) throw Problem();
                if (!on) return;
                var delayed = BackgroundRules.WasDelayed(Values.Before(Backup, name)) ? 1 : 0;
                if (Delayed(name) != delayed && !ChangeServiceConfig2(service, 3, ref delayed)) throw Problem(); // 3: arranque retrasado
                Values.Forget(Backup, name);
            }
            finally { CloseServiceHandle(service); }
        }
        catch when (!on && IsOn(name)) { Values.Forget(Backup, name); throw; } // no se cambió nada: no hay nada que recordar
        finally { CloseServiceHandle(manager); }
    }

    /// <summary>La RAM que ocupa ahora mismo, o cero si está parado.</summary>
    public static long Memory(string name)
    {
        var manager = OpenSCManager(null, null, 1);
        var service = manager == IntPtr.Zero ? IntPtr.Zero : OpenService(manager, name, 4); // 4: permiso para ver su estado
        try
        {
            var state = new int[9];
            if (service == IntPtr.Zero || !QueryServiceStatusEx(service, 0, state, 36, out _) || state[7] == 0) return 0;
            using var process = Process.GetProcessById(state[7]);
            return process.WorkingSet64;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { return 0; }
        finally
        {
            if (service != IntPtr.Zero) CloseServiceHandle(service);
            if (manager != IntPtr.Zero) CloseServiceHandle(manager);
        }
    }

    static IntPtr Check(IntPtr handle) => handle == IntPtr.Zero ? throw Problem() : handle;
    static Exception Problem() => Marshal.GetLastWin32Error() is 5 ? new IOException("su programa no deja cambiar este servicio") : new IOException(new Win32Exception().Message.Trim());

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManager(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenService(IntPtr manager, string name, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool ChangeServiceConfig(IntPtr service, uint type, uint start, uint error, string? path, string? group, IntPtr tag, string? depends, string? account, string? password, string? display);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ChangeServiceConfig2(IntPtr service, uint level, ref int info);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool QueryServiceStatusEx(IntPtr service, int level, [Out] int[] status, int size, out int needed);
    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr handle);
}
