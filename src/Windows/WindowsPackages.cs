using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FreedomISO.Core;
using Windows.ApplicationModel;
using Windows.Foundation;
using Windows.Management.Deployment;

namespace FreedomISO.Windows;

/// <summary>
/// Lo único que habla con el gestor de paquetes de Windows. Va en su propia clase a propósito: si esa parte
/// del sistema falla, se cae solo esto y StoreApps sigue con PowerShell.
/// </summary>
static class WindowsPackages
{
    public static List<AppItem> Load()
    {
        var apps = new List<AppItem>();
        foreach (var package in new PackageManager().FindPackagesForUser(SessionUser.IsMe ? "" : SessionUser.Sid))
        {
            // Un paquete a medio instalar no debe impedir ver los demás.
            var app = StoreApps.Tolerant(() => package.IsFramework || package.IsResourcePackage || package.SignatureKind == PackageSignatureKind.System ? null
                : StoreApps.Read(package.Id.Name, package.Id.FullName, package.Id.FamilyName, package.InstalledPath,
                    Localized(() => package.DisplayName), Localized(() => package.PublisherDisplayName)));
            if (app != null) apps.Add(app);
        }
        return apps;
    }

    static string? Localized(Func<string> read)
    {
        try
        {
            var text = read();
            return string.IsNullOrWhiteSpace(text) || text.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase) ? null : text;
        }
        catch (Exception) { return null; }
    }

    public static async Task RemoveForMeAsync(string family, IProgress<Step> progress)
    {
        var manager = new PackageManager();
        // Se pregunta otra vez: la Store puede haberla actualizado desde que se cargó la lista.
        foreach (var package in manager.FindPackagesForUser("", family).Select(p => p.Id.FullName).ToList())
        {
            var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var operation = manager.RemovePackageAsync(package);
            operation.Progress = (_, p) => { if (p.percentage > 0) progress.Report(new Step($"Quitando… {p.percentage} %", (int)p.percentage)); };
            operation.Completed = (op, status) => done.TrySetResult(status == AsyncStatus.Completed ? "ok" : $"{status} 0x{op.ErrorCode?.HResult ?? 0:X8}");
            RunLog.Add($"  Windows, {package}: {await done.Task.ConfigureAwait(false)}");
        }
    }
}
