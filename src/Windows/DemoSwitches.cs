using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Arranque y Optimizar en "--demo": se comportan igual, pero no tocan nada.</summary>
sealed class DemoSwitches : ISwitchSource
{
    readonly List<SwitchItem> _items;
    string[] _facts = { };
    DemoSwitches(IEnumerable<SwitchItem> items) => _items = items.ToList();

    public static DemoSwitches Tweaks() => new(TweakCatalog.All.Select(t =>
    {
        var item = Windows.Tweaks.ToItem(t, t.Id == "subir", t.Id == "cable" ? "Tu tarjeta de red no tiene este ajuste" : "");
        item.Lost = t.Id is "widgets" or "telemetria";
        return item;
    }))
        { _facts = new[] { "DATO\tversion\t26200", "DATO\tram\t17179869184~6000~4800~8", "DATO\tnvidia\t1", "DATO\tdias\t12",
            "DATO\tlento\tEjemplo Updater~3200~X", "DATO\tlento\tEjemplo Updater~3200~X", "DATO\tuso\tchrome~3221225472", "DATO\tuso\tDiscord~734003200", "DATO\tuso\tms-teams~314572800" } };

    public static DemoSwitches Startup() => new(new[] { "Discord", "Microsoft OneDrive", "Microsoft Teams", "Realtek HD Audio Universal Service", "Spotify", "Steam", "Windows Security notification icon (SecurityHealth)", "Logitech G HUB" }
        .Select(n => StartupApps.Item(n, n, new AppItem { Name = n }, true, StartupApproval.Judge(n)))
        .Concat(new[] { ("AdobeARMservice", "Adobe Acrobat Update Service", "Adobe Inc.", "Servicio", 6), ("CorsairService", "Corsair Service", "Corsair Memory, Inc.", "Servicio", 45), ("Ejemplo", "Ejemplo Sync Helper", "Ejemplo S.L.", "Servicio", 118), ("MSIAfterburner", "MSI Afterburner", "MSI", "Tarea", 0) }
            .Select(s => StartupApps.Item(s.Item1, s.Item2, new AppItem { Name = s.Item2 }, true, BackgroundRules.Judge(s.Item1, s.Item2, "", s.Item3), BackgroundRules.Foot(s.Item4, (long)s.Item5 << 20)))));

    public Task<List<SwitchItem>> LoadAsync() => Task.FromResult(_items);
    public string Notice => "";
    public Task<List<string>> FactsAsync() => Task.FromResult(_facts.ToList());
    public Task<string> PrepareAsync(IProgress<Step> progress) => Task.FromResult("");

    public async Task<SwitchResult> SetAsync(SwitchItem item, bool on)
    {
        await Task.Delay(700).ConfigureAwait(false);
        return item.Id == "integridad" ? new SwitchResult(Outcome.Failed, "Ejemplo de error: está bloqueada desde la BIOS. Sigue como antes")
            : new SwitchResult(Outcome.Done, item.Once ? "1,8 GB liberados" : item.MustConfirm ? (on ? "144 Hz" : "60 Hz") : item.Restart ? "Puesto. Falta reiniciar" : on ? "Puesto" : "Como antes");
    }
}
