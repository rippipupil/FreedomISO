using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Lee, pone y deshace los ajustes del catálogo. Antes de cambiar algo guarda cómo estaba.</summary>
sealed class Tweaks : ISwitchSource
{
    /// <summary>Cómo estaba lo que lee PowerShell, por ajuste.</summary>
    readonly Dictionary<string, (string State, string Raw)> _states = new();
    Dictionary<string, (int Now, int Best)> _screens = new();
    bool _prepared;

    public string Notice { get; private set; } = "";

    public async Task<List<SwitchItem>> LoadAsync()
    {
        try
        {
            foreach (var state in TweakScript.ReadStates(await PowerShell.RunAsync(TweakScript.ReadAll(TweakCatalog.All, SessionUser.Sid)).ConfigureAwait(false)))
                _states[state.Key] = state.Value;
        }
        catch (Exception e) { RunLog.Add($"Ajustes: {e.GetType().Name} {e.Message}"); }
        try { _screens = Screens.Read(); }
        catch (Exception e) { RunLog.Add($"Pantallas: {e.GetType().Name} {e.Message}"); }
        Notice = Retire();
        return TweakCatalog.All.Select(t =>
        {
            var item = ToItem(t, IsOn(t), WhyBlocked(t));
            item.Lost = !item.On && !t.Once && item.Blocked.Length == 0 && t.Id != TweakCatalog.Screen && Values.HasBackup(t.Id); // los Hz cambian solos al cambiar de monitor
            if (item.Lost) RunLog.Add("Ya no está puesto: " + t.Id);
            return item;
        }).ToList();
    }

    /// <summary>Deshace el ajuste que puede romper las capturas de pantalla, si lo puso una versión anterior.</summary>
    static string Retire()
    {
        const string id = TweakCatalog.QuietStoreApps;
        try
        {
            var found = false;
            for (var i = 0; i < TweakCatalog.QuietStoreAppsRegistry.Length; i++)
            {
                var r = TweakCatalog.QuietStoreAppsRegistry[i];
                if (Values.Before(id, "R" + i) is not { } before) continue;
                if (!found) RunLog.Add("Se deshace «Apps de la Store, quietas»: puede romper las capturas de pantalla");
                found = true;
                // Si ya estaba puesto antes de FreedomISO, devolverlo dejaría las capturas rotas.
                WriteAndCheck(r, before == r.WantedText ? r.FactoryText : before);
            }
            if (!found) return "";
            Values.Forget(id);
            return "He quitado el ajuste «Apps de la Store, quietas», porque puede impedir las capturas de pantalla. Reinicia y prueba a hacer una.";
        }
        catch (Exception e)
        {
            RunLog.Add($"  No se pudo: {e.Message}");
            return "";
        }
    }

    static Tweak Find(SwitchItem item) => TweakCatalog.All.First(t => t.Id == item.Id);

    internal static SwitchItem ToItem(Tweak tweak, bool on, string blocked) => new()
    {
        Id = tweak.Id, Name = tweak.Name, Detail = tweak.Detail, Cost = tweak.Cost, Group = tweak.Group, Level = tweak.Level,
        Foot = tweak.Once ? "Se hace una vez" : tweak.Impact, Badge = tweak.Level switch { Level.Careful => "Cuidado", Level.Extreme => "Extremo", _ => "" },
        Recommended = tweak.Recommended, Restart = tweak.Restart, Once = tweak.Once, On = on, Blocked = blocked, MustConfirm = tweak.Id == TweakCatalog.Screen,
    };

    (string State, string Raw) StateOf(Tweak tweak, int index) => _states.TryGetValue(TweakScript.Key(tweak, index), out var state) ? state : ("na", "No se pudo leer");
    IEnumerable<int> Usable(Tweak tweak) => Enumerable.Range(0, tweak.Scripts.Length).Where(i => StateOf(tweak, i).State != "na");

    bool ScreensAtBest => _screens.Values.Any(s => s.Now > 1) && _screens.Values.All(s => s.Now == s.Best);

    bool IsOn(Tweak tweak) => tweak.Id == TweakCatalog.Screen ? ScreensAtBest : !tweak.Once && WhyBlocked(tweak).Length == 0
        && tweak.Registry.All(r => Values.Read(r.User, r.Key, r.Name) == r.WantedText) && Usable(tweak).All(i => StateOf(tweak, i).State == "si");

    /// <summary>Un ajuste con varias partes sirve mientras alguna se pueda usar.</summary>
    string WhyBlocked(Tweak tweak) => tweak.Id == TweakCatalog.Screen ? WhyNoScreens() : tweak.Registry.Length > 0 || tweak.Scripts.Length == 0 || Usable(tweak).Any() ? "" : StateOf(tweak, 0).Raw;

    string WhyNoScreens() => !_screens.Values.Any(s => s.Now > 1) ? "Esta pantalla no dice a cuántos Hz va"
        : ScreensAtBest && Values.Before(TweakCatalog.Screen, "S0") == null ? "Ya va a su máximo: " + string.Join(" y ", _screens.Values.Select(s => s.Now + " Hz")) : "";

    /// <summary>Sube los Hz, o los devuelve a los guardados (60 si no hay copia).</summary>
    SwitchResult SetScreens(bool on)
    {
        _screens = Screens.Read();
        if (on && Values.Before(TweakCatalog.Screen, "S0") == null) Values.Remember(TweakCatalog.Screen, "S0", Hertz.Encode(_screens.ToDictionary(s => s.Key, s => s.Value.Now)));
        var before = Hertz.Decode(Values.Before(TweakCatalog.Screen, "S0") ?? "");
        var problem = "";
        foreach (var screen in _screens)
        {
            try { Screens.Set(screen.Key, on ? screen.Value.Best : before.TryGetValue(screen.Key, out var hz) ? hz : Math.Min(60, screen.Value.Now)); }
            catch (Exception e) { problem = e.Message; }
        }
        if (problem.Length > 0 && on) SetScreens(false);
        else if (problem.Length == 0 && !on) Values.Forget(TweakCatalog.Screen);
        _screens = Screens.Read();
        return problem.Length > 0 ? new SwitchResult(Outcome.Failed, problem + (on ? ". Sigue como antes" : "")) : new SwitchResult(Outcome.Done, string.Join(" y ", _screens.Values.Select(s => s.Now + " Hz")));
    }

    public async Task<string> PrepareAsync(IProgress<Step> progress)
    {
        if (_prepared) return "";
        _prepared = true;
        progress.Report(new Step("Creando un punto de restauración…"));
        var (done, error, _) = TweakScript.ReadChange(await PowerShell.RunAsync(TweakScript.RestorePoint).ConfigureAwait(false));
        RunLog.Add("Punto de restauración: " + (done ? "ok" : error));
        return done ? "" : "Windows no ha creado un punto de restauración, pero FreedomISO guarda los valores de antes";
    }

    public async Task<SwitchResult> SetAsync(SwitchItem item, bool on)
    {
        var tweak = Find(item);
        if (tweak.Id == TweakCatalog.Screen) return SetScreens(on);
        if (tweak.Once) return await CleanAsync(tweak).ConfigureAwait(false);
        if (!on) return await UndoAsync(tweak).ConfigureAwait(false);

        // Una copia que ya existe es de verdad la de antes: no se pisa con un estado a medias.
        for (var i = 0; i < tweak.Registry.Length; i++)
        {
            var r = tweak.Registry[i];
            if (Values.Before(tweak.Id, "R" + i) == null) Values.Remember(tweak.Id, "R" + i, Values.Read(r.User, r.Key, r.Name));
        }
        foreach (var i in Usable(tweak))
            if (Values.Before(tweak.Id, "S" + i) == null) Values.Remember(tweak.Id, "S" + i, StateOf(tweak, i).Raw);

        string problem = "", note = "";
        try
        {
            foreach (var r in tweak.Registry) WriteAndCheck(r, r.WantedText);
            foreach (var i in Usable(tweak).ToList())
            {
                if (StateOf(tweak, i).State == "si") continue;
                var (error, said) = await RunAsync(tweak, i, true, "").ConfigureAwait(false);
                note = said;
                if (error.Length > 0) { problem = error; break; }
            }
        }
        catch (Exception e) { problem = e.Message; }

        if (problem.Length == 0 && IsOn(tweak)) return new SwitchResult(Outcome.Done, note.Length > 0 ? note : tweak.Restart ? "Puesto. Falta reiniciar" : "Puesto");

        // Nada de dejarlo a medias: si una parte falla, se vuelve a como estaba.
        var undone = await UndoAsync(tweak).ConfigureAwait(false);
        if (problem.Length == 0 && note.Length > 0) return new SwitchResult(Outcome.Skipped, note);
        return new SwitchResult(Outcome.Failed, (problem.Length > 0 ? problem : "Windows no ha aceptado el cambio") + (undone.Outcome == Outcome.Done ? ". Sigue como antes" : ". Pulsa «Copiar informe»"));
    }

    async Task<SwitchResult> UndoAsync(Tweak tweak)
    {
        var problem = "";
        for (var i = 0; i < tweak.Registry.Length; i++)
        {
            try { WriteAndCheck(tweak.Registry[i], Values.Before(tweak.Id, "R" + i) ?? tweak.Registry[i].FactoryText); }
            catch (Exception e) { problem = e.Message; }
        }
        foreach (var i in Usable(tweak).ToList())
        {
            var before = Values.Before(tweak.Id, "S" + i);
            if (StateOf(tweak, i).State == "no" && (before == null || before == StateOf(tweak, i).Raw)) continue; // esta parte no llegó a cambiar
            var (error, _) = await RunAsync(tweak, i, false, before ?? "").ConfigureAwait(false);
            if (error.Length > 0) problem = error;
        }
        if (problem.Length > 0) return new SwitchResult(Outcome.Failed, problem);
        Values.Forget(tweak.Id);
        return new SwitchResult(Outcome.Done, tweak.Restart ? "Como antes. Falta reiniciar" : "Como antes");
    }

    static void WriteAndCheck(RegistrySetting r, string text)
    {
        Values.Write(r.User, r.Key, r.Name, text);
        var now = Values.Read(r.User, r.Key, r.Name);
        RunLog.Add($"  Registro {(r.User ? "usuario" : "PC")} {r.Key}\\{r.Name} = {now}");
        if (now != text) throw new IOException("Windows no ha guardado " + r.Name);
    }

    async Task<(string Error, string Note)> RunAsync(Tweak tweak, int index, bool on, string before)
    {
        var output = await PowerShell.RunAsync(TweakScript.Change(tweak, index, on, before, SessionUser.Sid)).ConfigureAwait(false);
        foreach (var state in TweakScript.ReadStates(output)) _states[state.Key] = state.Value;
        var (done, error, note) = TweakScript.ReadChange(output);
        return (done ? "" : error.Length > 0 ? error : "PowerShell no terminó el trabajo", note);
    }

    public Task<List<string>> FactsAsync() => PowerShell.RunAsync(TweakScript.Facts);

    static async Task<SwitchResult> CleanAsync(Tweak tweak)
    {
        var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
        var free = drive.AvailableFreeSpace;
        var problem = "";
        var note = "";
        if (tweak.Clean.Length > 0)
        {
            var (done, error, said) = TweakScript.ReadChange(await PowerShell.RunAsync(TweakScript.Clean(tweak)).ConfigureAwait(false));
            if (!done) problem = error.Length > 0 ? error : "PowerShell no terminó el trabajo";
            note = said;
        }
        else if (tweak.Id == TweakCatalog.RecycleBin)
        {
            RecycleBin.Empty();
            note = "Vacía";
        }
        else if (Values.UserFolder("Local AppData") is not { } local) problem = "No se encuentran tus carpetas";
        else if (tweak.Id == TweakCatalog.ShaderCache)
        {
            foreach (var folder in Cleaner.ShaderCaches(local)) Clean(folder, DateTime.MaxValue);
        }
        else
        {
            var yesterday = DateTime.Now.AddDays(-1);
            Clean(Path.Combine(local, "Temp"), yesterday);
            Clean(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), yesterday);
            // Si esto falla no pasa nada: es una caché que Windows acaba vaciando sola.
            await PowerShell.RunAsync(TweakScript.CleanDownloads).ConfigureAwait(false);
        }
        if (problem.Length > 0) return new SwitchResult(Outcome.Failed, problem);
        var freed = new DriveInfo(drive.Name).AvailableFreeSpace - free;
        return new SwitchResult(Outcome.Done, freed >= 1048576 ? Format.Size(freed) + " liberados" : note.Length > 0 ? note : "Ya estaba limpio");
    }

    static void Clean(string folder, DateTime before) => RunLog.Add($"  {folder}: {Cleaner.Clean(folder, before)} bytes");
}
