using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FreedomISO.Core;
using Microsoft.Win32;

namespace FreedomISO.Windows;

/// <summary>Los programas que se abren al encender el PC. Se apagan igual que en el Administrador de tareas: no se borra nada.</summary>
sealed class StartupApps : ISwitchSource
{
    const string Current = @"Software\Microsoft\Windows\CurrentVersion\";
    const string Approved = Current + @"Explorer\StartupApproved\";
    static readonly string Tasks = SessionUser.Sid + @"\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";

    /// <summary>Dónde se apunta si arranca: en el registro clásico o en el de las apps de la Store.</summary>
    readonly Dictionary<string, (bool User, string Key, string Name, bool Store)> _places = new();
    readonly Func<List<AppItem>> _installed;

    /// <param name="installed">Las apps ya leídas, para ponerles nombre e icono a las de la Store.</param>
    public StartupApps(Func<List<AppItem>> installed) => _installed = installed;

    public Task<string> PrepareAsync(IProgress<Step> progress) => Task.FromResult("");

    public Task<List<SwitchItem>> LoadAsync() => Task.Run(() =>
    {
        _places.Clear();
        var items = new List<SwitchItem>();
        FromRun(items, true, Current + "Run", "Run");
        FromRun(items, false, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Run");
        FromRun(items, false, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32");
        FromFolder(items, true, Values.UserFolder("Startup"));
        FromFolder(items, false, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
        FromStore(items);
        RunLog.Add($"Programas de arranque: {items.Count}");
        return items.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    });

    void FromRun(List<SwitchItem> items, bool user, string key, string approved)
    {
        using var run = user ? Registry.Users.OpenSubKey(SessionUser.Sid + "\\" + key) : Registry.LocalMachine.OpenSubKey(key);
        foreach (var name in run?.GetValueNames() ?? new string[0])
        {
            if (name.Length == 0 || run!.GetValue(name) is not string text || CommandLine.Parse(text, File.Exists) is not { } command) continue;
            Add(items, user, Approved + approved, name, Describe(command.File) ?? name, command.File, command.File + ",0");
        }
    }

    void FromFolder(List<SwitchItem> items, bool user, string? folder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        foreach (var file in Directory.GetFiles(folder))
        {
            var name = Path.GetFileName(file);
            if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
            var target = Shortcut(file) ?? file;
            Add(items, user, Approved + "StartupFolder", name, Path.GetFileNameWithoutExtension(file), target, target + ",0");
        }
    }

    void Add(List<SwitchItem> items, bool user, string key, string name, string title, string file, string icon)
    {
        var id = (user ? "yo|" : "pc|") + key + "|" + name;
        if (_places.ContainsKey(id)) return;
        _places[id] = (user, key, name, false);
        items.Add(Item(id, title, new AppItem { Name = title, Icon = icon }, StartupApproval.IsOn(Approval(user, key, name)), StartupApproval.Judge(name, title, file)));
    }

    void FromStore(List<SwitchItem> items)
    {
        using var apps = Registry.Users.OpenSubKey(Tasks);
        if (apps == null) return;
        var installed = _installed().Where(a => a.Family.Length > 0).GroupBy(a => a.Family, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var family in apps.GetSubKeyNames())
        {
            if (!installed.TryGetValue(family, out var app)) continue; // restos de una app ya quitada
            using var folder = apps.OpenSubKey(family);
            foreach (var task in folder?.GetSubKeyNames() ?? new string[0])
            {
                using var key = folder!.OpenSubKey(task);
                if (key?.GetValue("State") is not int state) continue;
                var id = "store|" + family + "|" + task;
                _places[id] = (true, Tasks + "\\" + family + "\\" + task, "State", true);
                items.Add(Item(id, app.Name, app, state is 2 or 4, StartupApproval.Judge(app.Package, app.Name)));
            }
        }
    }

    internal static SwitchItem Item(string id, string name, AppItem app, bool on, (Verdict Verdict, string Note) known) => new()
    {
        Id = id, Name = name, App = app, On = on, Detail = known.Note.Length > 0 ? known.Note : "Se abre al encender el PC",
        Level = known.Verdict == Verdict.Careful ? Level.Careful : Level.Safe,
        Badge = known.Verdict switch { Verdict.Expendable => "Prescindible", Verdict.Careful => "Cuidado", _ => "" },
    };

    static byte[]? Approval(bool user, string key, string name) => Saved.Decode(Values.Read(user, key, name)) is { Value: byte[] bytes } ? bytes : null;

    public string Notice => "";
    public Task<List<string>> FactsAsync() => Task.FromResult(new List<string>());

    public Task<SwitchResult> SetAsync(SwitchItem item, bool on) => Task.Run(() =>
    {
        var (user, path, name, store) = _places[item.Id];
        if (store)
        {
            using var key = Registry.Users.OpenSubKey(path, true) ?? throw new IOException("la app ya no está");
            key.SetValue(name, on ? 2 : 1, RegistryValueKind.DWord); // 1: apagado por el usuario
        }
        else Values.Write(user, path, name, Saved.Encode(StartupApproval.Write(on, DateTime.Now), RegistryValueKind.Binary));

        var now = store ? Registry.GetValue(@"HKEY_USERS\" + path, name, null) is 2 : StartupApproval.IsOn(Approval(user, path, name));
        RunLog.Add($"  Arranque {item.Id}: {(now ? "encendido" : "apagado")}");
        return now == on ? new SwitchResult(Outcome.Done, on ? "Se abrirá con Windows" : "Ya no se abre solo") : new SwitchResult(Outcome.Failed, "Windows no ha guardado el cambio");
    });

    static string? Describe(string file)
    {
        try { return FileVersionInfo.GetVersionInfo(file).FileDescription is { } text && text.Trim().Length > 0 ? text.Trim() : null; }
        catch (Exception e) when (e is IOException or ArgumentException) { return null; }
    }

    /// <summary>A qué programa apunta un acceso directo.</summary>
    static string? Shortcut(string file)
    {
        if (!file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell")!;
            var link = type.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, Activator.CreateInstance(type), new object[] { file });
            return link.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, link, null) is string target && target.Length > 0 ? target : null;
        }
        catch (Exception) { return null; }
    }
}
