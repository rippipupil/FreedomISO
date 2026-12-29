using System;
using System.IO;
using System.Runtime.InteropServices;
using FreedomISO.Core;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace FreedomISO.Windows;

/// <summary>Leer y escribir el registro: de todo el PC o del usuario que tiene la sesión abierta.</summary>
static class Values
{
    const string Backup = @"SOFTWARE\FreedomISO\";

    static (RegistryKey Hive, string Path) Place(bool user, string key) =>
        user ? (Registry.Users, SessionUser.Sid + "\\" + key) : (Registry.LocalMachine, key);

    public static string Read(bool user, string key, string name)
    {
        var (hive, path) = Place(user, key);
        using var open = hive.OpenSubKey(path);
        var value = open?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        return value == null ? Saved.Absent : Saved.Encode(value, open!.GetValueKind(name));
    }

    public static void Write(bool user, string key, string name, string text)
    {
        var (hive, path) = Place(user, key);
        if (Saved.Decode(text) is { } saved)
        {
            using var open = hive.CreateSubKey(path) ?? throw new IOException("Windows no deja escribir en " + path);
            open.SetValue(name, saved.Value, saved.Kind);
        }
        else
        {
            using var open = hive.OpenSubKey(path, true);
            open?.DeleteValue(name, false);
        }
    }

    public static bool HasBackup(string id)
    {
        using var key = Registry.LocalMachine.OpenSubKey(Backup + id);
        return key?.ValueCount > 0;
    }

    /// <summary>Lo que había antes de tocar un ajuste. Vive en el registro, así que sobrevive a borrar o actualizar FreedomISO.</summary>
    public static string? Before(string id, string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(Backup + id);
        return key?.GetValue(name) as string;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int RegQueryInfoKey(SafeRegistryHandle key, IntPtr name, IntPtr nameLength, IntPtr reserved, IntPtr keys, IntPtr maxKey, IntPtr maxClass,
        IntPtr values, IntPtr maxName, IntPtr maxValue, IntPtr security, out long written);

    /// <summary>Cuándo se tocó por última vez la copia de un ajuste.</summary>
    public static DateTime? Written(string id)
    {
        using var key = Registry.LocalMachine.OpenSubKey(Backup + id);
        var none = IntPtr.Zero;
        return key != null && RegQueryInfoKey(key.Handle, none, none, none, none, none, none, none, none, none, none, out var written) == 0 ? DateTime.FromFileTimeUtc(written) : null;
    }

    public static void Remember(string id, string name, string value)
    {
        using var key = Registry.LocalMachine.CreateSubKey(Backup + id) ?? throw new IOException("No se pudo guardar el valor anterior");
        key.SetValue(name, value);
    }

    public static void Forget(string id, string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(Backup + id, true);
        key?.DeleteValue(name, false);
    }

    public static void Forget(string id) => Registry.LocalMachine.DeleteSubKeyTree(Backup + id, false);

    /// <summary>Una carpeta del usuario de la sesión, que puede no ser quien ejecuta FreedomISO.</summary>
    public static string? UserFolder(string name) => Saved.Decode(Read(true, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders", name)) is { Value: string folder } ? folder : null;
}
