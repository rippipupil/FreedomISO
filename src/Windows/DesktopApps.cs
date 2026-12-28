using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FreedomISO.Core;
using Microsoft.Win32;

namespace FreedomISO.Windows;

/// <summary>Programas clásicos: los que se ven en "Aplicaciones instaladas" y traen su propio desinstalador.</summary>
public sealed class DesktopApps : IAppSource
{
    const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    static readonly (string Label, RegistryHive Hive, RegistryView View, string Path)[] Roots =
    {
        ("HKLM64", RegistryHive.LocalMachine, RegistryView.Registry64, Uninstall),
        ("HKLM32", RegistryHive.LocalMachine, RegistryView.Registry32, Uninstall),
        ("USER", RegistryHive.Users, RegistryView.Default, SessionUser.Sid + "\\" + Uninstall),
    };

    public AppKind Kind => AppKind.Desktop;

    public List<AppItem> Load()
    {
        var apps = new List<AppItem>();
        foreach (var root in Roots)
        {
            using var hive = RegistryKey.OpenBaseKey(root.Hive, root.View);
            using var list = hive.OpenSubKey(root.Path);
            if (list == null) continue;
            foreach (var name in list.GetSubKeyNames())
            {
                using var key = list.OpenSubKey(name);
                if (key == null) continue;
                var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var value in key.GetValueNames()) values[value] = key.GetValue(value);
                var app = DesktopEntry.Read(root.Label + "|" + name, name, values, File.Exists);
                if (app == null) continue;
                if (app.InstallPath == null && app.Icon != null) app.InstallPath = FolderOf(DesktopEntry.SplitIcon(app.Icon).File);
                app.Icon ??= MsiIcon(name) ?? MainExecutable(app.InstallPath);
                apps.Add(app);
            }
        }
        RunLog.Add($"Lista de programas: {apps.Count}");
        return DesktopEntry.Deduplicate(apps);
    }

    static string? FolderOf(string file)
    {
        try { return Path.GetDirectoryName(file); }
        catch (ArgumentException) { return null; }
    }

    static string? MsiIcon(string keyName)
    {
        if (CommandLine.ProductCode(keyName) != keyName) return null;
        using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = hive.OpenSubKey(@"SOFTWARE\Classes\Installer\Products\" + DesktopEntry.PackProductCode(keyName));
        return key?.GetValue("ProductIcon") as string;
    }

    static string? MainExecutable(string? folder)
    {
        try
        {
            if (folder == null || !Directory.Exists(folder)) return null;
            return new DirectoryInfo(folder).EnumerateFiles("*.exe")
                .Where(f => f.Name.IndexOf("unins", StringComparison.OrdinalIgnoreCase) < 0)
                .OrderByDescending(f => f.Length).FirstOrDefault()?.FullName;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    static bool IsInstalled(AppItem app)
    {
        var parts = app.Id.Split(new[] { '|' }, 2);
        var root = Roots.First(r => r.Label == parts[0]);
        using var hive = RegistryKey.OpenBaseKey(root.Hive, root.View);
        using var key = hive.OpenSubKey(root.Path + "\\" + parts[1]);
        return key != null;
    }

    public async Task<RemoveResult> RemoveAsync(AppItem app, IProgress<Step> progress, CancellationToken stopWaiting)
    {
        // Con el programa abierto, aunque sea escondido junto al reloj, muchos desinstaladores se rinden.
        progress.Report(new Step("Cerrándolo…"));
        if (!await RunningApp.CloseAsync(app.InstallPath).ConfigureAwait(false))
            return RemoveResult.Fail("Está abierto. Guarda lo que tengas, ciérralo y prueba otra vez");

        if (app.QuietUninstaller != null)
        {
            progress.Report(new Step("Quitando…"));
            var (result, final) = await RunAsync(app, app.QuietUninstaller, stopWaiting).ConfigureAwait(false);
            if (final) return result;
        }
        progress.Report(new Step("Quitando… Sigue los pasos de su desinstalador"));
        return (await RunAsync(app, app.Uninstaller!, stopWaiting).ConfigureAwait(false)).Result;
    }

    /// <returns>Final es false cuando tiene sentido intentarlo de otra manera.</returns>
    static async Task<(RemoveResult Result, bool Final)> RunAsync(AppItem app, CommandLine command, CancellationToken stopWaiting)
    {
        RunLog.Add("  Ejecuta " + command);
        var tree = new ProcessTree();
        int? exitCode = null;
        try
        {
            var start = new ProcessStartInfo(command.File, command.Arguments) { UseShellExecute = true };
            if (Path.IsPathRooted(command.File)) start.WorkingDirectory = Path.GetDirectoryName(command.File)!;
            using var process = Process.Start(start);
            if (process != null)
            {
                tree.Follow(process.Id);
                // Muchos desinstaladores se copian a otro proceso y cierran el primero: hay que esperar a toda la familia.
                while (true)
                {
                    var running = tree.AnyAlive();
                    if (!IsInstalled(app) || !running) break;
                    if (stopWaiting.IsCancellationRequested) return (RemoveResult.Fail("Su desinstalador sigue abierto"), true);
                    await Task.Delay(400).ConfigureAwait(false);
                }
                if (process.HasExited) exitCode = process.ExitCode;
            }
        }
        catch (Win32Exception e)
        {
            RunLog.Add($"  Windows no lo abre: {e.NativeErrorCode} {e.Message}");
            return (RemoveResult.Fail(e.NativeErrorCode is 2 or 3 ? "Su desinstalador ya no existe en el disco" : "No se pudo abrir su desinstalador: " + e.Message), false);
        }

        // La clave del registro puede tardar un instante en desaparecer.
        for (var i = 0; i < 10 && IsInstalled(app); i++) await Task.Delay(300).ConfigureAwait(false);
        var gone = !IsInstalled(app);
        RunLog.Add($"  Termina con código {exitCode?.ToString() ?? "desconocido"}, {(gone ? "quitado" : "sigue instalado")}");
        if (gone) return (RemoveResult.Ok(exitCode == 3010 ? "Quitado. Termina al reiniciar" : "Quitado"), true);
        return exitCode switch
        {
            1602 => (RemoveResult.Fail("Cancelaste la desinstalación"), true),
            1618 => (RemoveResult.Fail("Hay otra instalación en marcha. Espera y prueba otra vez"), true),
            3010 => (RemoveResult.Fail("Se quitará al reiniciar el PC"), true),
            null or 0 => (RemoveResult.Fail("Sigue instalado: su desinstalador se cerró sin quitarlo"), false),
            _ => (RemoveResult.Fail($"Sigue instalado: su desinstalador falló (código {exitCode})"), false),
        };
    }
}
