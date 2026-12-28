using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>"FreedomISO.exe --demo": una lista inventada para probar la app sin tocar el PC.</summary>
sealed class DemoApps : IAppSource
{
    public AppKind Kind { get; }
    public DemoApps(AppKind kind) => Kind = kind;

    static readonly (string Package, string Publisher, int Megabytes)[] Store =
    {
        ("Clipchamp.Clipchamp", "Microsoft Corp.", 412), ("Microsoft.BingNews", "Microsoft Corporation", 38), ("Microsoft.BingWeather", "Microsoft Corporation", 41),
        ("Microsoft.Copilot", "Microsoft Corporation", 214), ("Microsoft.GamingApp", "Microsoft Corporation", 327), ("Microsoft.MicrosoftSolitaireCollection", "Microsoft Studios", 268),
        ("MSTeams", "Microsoft", 540), ("Microsoft.OutlookForWindows", "Microsoft Corporation", 96), ("Microsoft.WindowsCalculator", "Microsoft Corporation", 14),
        ("Microsoft.Windows.Photos", "Microsoft Corporation", 603), ("Microsoft.XboxIdentityProvider", "Microsoft Corporation", 9), ("Microsoft.YourPhone", "Microsoft Corporation", 455),
        ("MicrosoftWindows.Client.WebExperience", "Microsoft Windows", 187), ("Microsoft.WindowsTerminal", "Microsoft Corporation", 33),
    };

    static readonly (string Name, string Publisher, int Megabytes)[] Desktop =
    {
        ("McAfee LiveSafe", "McAfee, LLC", 890), ("VLC media player", "VideoLAN", 176), ("NVIDIA Controlador de gráficos 566.36", "NVIDIA Corporation", 1240),
        ("7-Zip 24.08 (x64)", "Igor Pavlov", 5), ("Microsoft Visual C++ 2015-2022 Redistributable (x64)", "Microsoft Corporation", 20),
    };

    public List<AppItem> Load() => Kind == AppKind.Store
        ? Store.Select(a => Item(a.Package, Catalog.StoreName(a.Package)!, a.Publisher, a.Megabytes, Catalog.ForStore(a.Package))).ToList()
        : Desktop.Select(a => Item(a.Name, a.Name, a.Publisher, a.Megabytes, Catalog.ForDesktop(a.Name))).ToList();

    AppItem Item(string id, string name, string publisher, int megabytes, (Verdict Verdict, string Note) known) => new()
    {
        Id = id, Name = name, Publisher = publisher, Kind = Kind, SizeBytes = megabytes * 1048576L, Verdict = known.Verdict, Note = known.Note,
    };

    public async Task<RemoveResult> RemoveAsync(AppItem app, IProgress<Step> progress, CancellationToken stopWaiting)
    {
        for (var percent = 5; percent <= 100; percent += 5)
        {
            if (Kind == AppKind.Store) progress.Report(new Step($"Quitando… {percent} %", percent));
            await Task.Delay(70).ConfigureAwait(false);
        }
        if (Kind == AppKind.Store) progress.Report(new Step("Borrando la copia de fábrica para que no vuelva…"));
        await Task.Delay(900).ConfigureAwait(false);
        RunLog.Add("  Demostración: no se ha tocado nada");
        return app.Verdict == Verdict.Careful ? RemoveResult.Fail("Ejemplo de error: Windows no la dejó quitar") : RemoveResult.Ok();
    }
}
