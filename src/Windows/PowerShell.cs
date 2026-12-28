using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace FreedomISO.Windows;

/// <summary>Ejecuta un guion con el PowerShell que trae Windows, sin ventana, y devuelve lo que escribe.</summary>
static class PowerShell
{
    public static async Task<List<string>> RunAsync(string script)
    {
        if (script.IndexOf('"') >= 0) throw new ArgumentException("El guion no puede llevar comillas dobles.");
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var start = new ProcessStartInfo(Path.Combine(system, @"WindowsPowerShell\v1.0\powershell.exe"),
            $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{script}\"")
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = system,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
        };
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var lines = new List<string>();
        while (await process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (line.Trim().Length == 0) continue;
            lines.Add(line);
            if (!line.StartsWith("APP\t")) RunLog.Add("  PowerShell: " + line);
        }
        var error = (await errors.ConfigureAwait(false)).Trim();
        if (error.Length > 0) RunLog.Add("  PowerShell (error): " + (error.Length > 600 ? error.Substring(0, 600) : error));
        return lines;
    }
}
