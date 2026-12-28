using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Cierra un programa antes de desinstalarlo, sin perder nada que esté a medio guardar.</summary>
static class RunningApp
{
    /// <returns>false si tiene una ventana que no se deja cerrar: seguramente está preguntando si guardar.</returns>
    public static async Task<bool> CloseAsync(string? folder)
    {
        foreach (var process in Find(folder))
            using (process) Try(() => process.CloseMainWindow());

        for (var i = 0; i < 20; i++)
        {
            var open = Find(folder);
            var anyWindow = open.Any(p => p.MainWindowHandle != IntPtr.Zero);
            // Sin ventana no hay nada que guardar: son los procesos que se quedan en segundo plano.
            if (!anyWindow) foreach (var process in open) Try(process.Kill);
            foreach (var process in open) process.Dispose();
            if (open.Count == 0 || !anyWindow && i >= 4) return true; // lo que no se deja cerrar lo cerrará su desinstalador
            await Task.Delay(250).ConfigureAwait(false);
        }
        return false;
    }

    static List<Process> Find(string? folder)
    {
        var found = new List<Process>();
        foreach (var process in Process.GetProcesses())
        {
            if (PathOf(process.Id) is { } path && InstallFolder.Owns(folder, path)) found.Add(process);
            else process.Dispose();
        }
        return found;
    }

    static void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
    }

    static string? PathOf(int processId)
    {
        const int queryLimitedInformation = 0x1000;
        var handle = OpenProcess(queryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var path = new StringBuilder(1024);
            var length = path.Capacity;
            return QueryFullProcessImageNameW(handle, 0, path, ref length) ? path.ToString() : null;
        }
        finally { CloseHandle(handle); }
    }

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr process, int flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
}
