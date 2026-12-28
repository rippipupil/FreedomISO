using System;
using System.Text;
using Microsoft.Win32;

namespace FreedomISO.Windows;

/// <summary>Lo que ha hecho FreedomISO paso a paso, para poder copiarlo cuando algo falla.</summary>
static class RunLog
{
    static readonly StringBuilder Text = new();

    public static void Add(string line)
    {
        lock (Text) Text.AppendLine($"{DateTime.Now:HH:mm:ss}  {line}");
    }

    public static string Report()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var version = typeof(RunLog).Assembly.GetName().Version;
        lock (Text)
            return $"FreedomISO {version.Major}.{version.Minor} · {key?.GetValue("EditionID")} {key?.GetValue("DisplayVersion")} · compilación {key?.GetValue("CurrentBuild")}.{key?.GetValue("UBR")}\r\n{Text}";
    }
}
