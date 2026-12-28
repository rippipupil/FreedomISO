using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Apps de Windows 11: las de la Store y las que trae el sistema.</summary>
public sealed class StoreApps : IAppSource
{
    public AppKind Kind => AppKind.Store;

    public List<AppItem> Load()
    {
        try
        {
            var apps = WindowsPackages.Load();
            RunLog.Add($"Lista de apps de Windows: {apps.Count}");
            if (apps.Count > 0) return apps;
        }
        catch (Exception e) { RunLog.Add($"Lista de apps de Windows: {e.GetType().Name} {e.Message}"); }

        // Plan B: preguntar a PowerShell. Salen las mismas, aunque alguna con un nombre más técnico.
        var output = PowerShell.RunAsync(StoreScript.List(SessionUser.Sid)).GetAwaiter().GetResult();
        var listed = StoreScript.ReadList(output).Select(p => Tolerant(() => Read(p.Name, p.FullName, p.Family, p.Folder, null, null))).OfType<AppItem>().ToList();
        RunLog.Add($"Lista de apps con PowerShell: {listed.Count}");
        if (output.Count == 0) throw new IOException("ni Windows ni PowerShell han dado la lista");
        return listed;
    }

    internal static AppItem? Tolerant(Func<AppItem?> read)
    {
        try { return read(); }
        catch (Exception) { return null; }
    }

    internal static AppItem? Read(string package, string fullName, string family, string folder, string? name, string? publisher)
    {
        if (!StoreScript.IsSafe(package, family)) return null;
        var manifest = PackageManifest.Read(folder);
        if (!manifest.HasVisibleApp && !Catalog.IsKnownStore(package)) return null;

        var (verdict, note) = Catalog.ForStore(package);
        return new AppItem
        {
            Id = fullName,
            Package = package,
            Family = family,
            Kind = AppKind.Store,
            Name = name ?? Catalog.StoreName(package) ?? manifest.DisplayName ?? package,
            Publisher = publisher ?? "",
            Verdict = verdict,
            Note = note,
            Icon = manifest.IconFile,
            IconPlate = manifest.IconPlate,
            InstallPath = folder,
        };
    }

    public async Task<RemoveResult> RemoveAsync(AppItem app, IProgress<Step> progress, CancellationToken stopWaiting)
    {
        // 1. La vía de Windows, que es la única que dice el porcentaje. Si falla no importa: la siguiente es más fuerte.
        if (SessionUser.IsMe)
        {
            try { await WindowsPackages.RemoveForMeAsync(app.Family, progress).ConfigureAwait(false); }
            catch (Exception e) { RunLog.Add($"  Windows: {e.GetType().Name} {e.Message}"); }
        }

        // 2. PowerShell: copia de fábrica, todos los usuarios y, si se resiste, desbloqueo y otra vuelta.
        progress.Report(new Step("Borrando la copia de fábrica para que no vuelva…"));
        var output = await PowerShell.RunAsync(StoreScript.Remove(app.Package, app.Family, SessionUser.Sid)).ConfigureAwait(false);

        // Lo que cuenta es si la app sigue ahí, no lo que diga cada paso.
        var (left, code, text) = StoreScript.ReadOutcome(output);
        return left switch
        {
            0 => RemoveResult.Ok(),
            null => RemoveResult.Fail("PowerShell no terminó el trabajo. Pulsa «Copiar informe»"),
            _ => StoreError.Explain(code, text),
        };
    }
}
