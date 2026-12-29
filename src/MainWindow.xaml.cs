using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FreedomISO.Core;
using FreedomISO.Windows;

namespace FreedomISO;

public partial class MainWindow
{
    static readonly CompareInfo Compare = CultureInfo.GetCultureInfo("es-ES").CompareInfo;
    const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    readonly ObservableCollection<AppRow> _rows = new();
    readonly Dictionary<AppKind, IAppSource> _sources;
    readonly ICollectionView _view;
    CancellationTokenSource? _stop;
    bool _loading = true;
    string _summary = "";

    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(nameof(Columns), typeof(int), typeof(MainWindow), new PropertyMetadata(3));
    /// <summary>Tarjetas por fila, según lo ancha que sea la ventana.</summary>
    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }

    public MainWindow()
    {
        var demo = Environment.GetCommandLineArgs().Contains("--demo");
        _sources = (demo
            ? new IAppSource[] { new DemoApps(AppKind.Store), new DemoApps(AppKind.Desktop) }
            : new IAppSource[] { new StoreApps(), new DesktopApps() }).ToDictionary(s => s.Kind);
        InitializeComponent();
        if (demo) Title += " (demostración: no toca nada)";
        _view = CollectionViewSource.GetDefaultView(_rows);
        _view.Filter = Matches;
        List.ItemsSource = _view;
        SizeChanged += (_, e) => Columns = Math.Max(1, (int)((ActualWidth - 16) / 240));

        ISwitchSource startup = demo ? DemoSwitches.Startup() : new StartupApps(() => _rows.Select(r => r.App).ToList());
        Startup.Setup(startup, new (string, Func<SwitchItem, bool>)[]
        {
            ("Todos", _ => true), ("Prescindibles", i => i.Badge == "Prescindible"), ("Programas", i => i.Foot == "Programa"), ("Servicios y tareas", i => i.Foot != "Programa"), ("Encendidos", i => i.On),
        }, "Buscando qué se abre con Windows…", "Nada se abre con Windows.");
        ISwitchSource tweaks = demo ? DemoSwitches.Tweaks() : new Tweaks();
        Tuning.Setup(tweaks, new[] { ("Todos", (Func<SwitchItem, bool>)(_ => true)) }.Concat(TweakCatalog.Groups.Select(g => (g, (Func<SwitchItem, bool>)(i => i.Group == g)))),
            "Mirando cómo está tu PC…", "", tuning: true);
        Analyze.Setup(demo ? new DemoExaminer() : new Examiner(), Tuning);
        SourceInitialized += (_, _) => TitleBar.MakeBlack(this);
        VersionText.Text = "Versión " + Updater.Mine.ToString(3);
        if (demo) VersionLink.IsEnabled = false;
        Loaded += async (_, _) =>
        {
            if (!demo) _ = Updater.CleanAsync().ContinueWith(_ => { });
            if (!demo) _ = CheckVersionAsync(false);
            var tuning = Tuning.LoadAsync();
            await LoadAsync();
            Analyze.Suggest(_rows.Any(r => GameStores.IsMatch(r.App.Name)));
            await Startup.LoadAsync(); // después: usa los nombres e iconos de las apps
            await tuning;
            _ = Tuning.TellNoticeAsync();
            await MeasureAsync();
        };
        Closing += OnClosing;
    }

    async Task LoadAsync()
    {
        var problems = new List<string>();
        var rows = new List<AppRow>();
        foreach (var source in _sources.Values)
        {
            try
            {
                rows.AddRange(await Task.Run(() => source.Load().Select(app =>
                {
                    var icon = Icons.Load(app);
                    return new AppRow(app, icon, icon != null && Icons.IsDarkGlyph(icon), Refresh);
                }).ToList()));
            }
            catch (Exception e)
            {
                problems.Add((source.Kind == AppKind.Store ? "No se pudieron leer las apps de Windows: " : "No se pudieron leer los programas: ") + e.Message);
            }
        }
        TellReturned(rows);
        foreach (var row in rows.OrderBy(r => r.App.Name, StringComparer.Create(CultureInfo.GetCultureInfo("es-ES"), true))) _rows.Add(row);

        _loading = false;
        ProblemText.Text = string.Join("\n", problems);
        Problem.Visibility = ReportButton.Visibility = problems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Refresh();
    }

    const string Returned = "quitadas";

    /// <summary>Las apps de Windows que se quitaron aquí y han vuelto con una actualización. Se dice una vez.</summary>
    void TellReturned(List<AppRow> rows)
    {
        if (!_sources.Values.OfType<StoreApps>().Any()) return; // demostración
        try
        {
            var back = rows.Select(r => r.App).Where(a => a.Family.Length > 0 && Values.Before(Returned, a.Family) != null).ToList();
            foreach (var app in back)
            {
                if (app.Verdict != Verdict.Careful) app.Note = $"La quitaste el {Values.Before(Returned, app.Family)} y ha vuelto";
                Values.Forget(Returned, app.Family);
            }
            if (back.Count > 0) _summary = (back.Count == 1 ? "Ha vuelto una app que quitaste: " : "Han vuelto apps que quitaste: ") + string.Join(", ", back.Select(a => a.Name));
        }
        catch (Exception e) { RunLog.Add($"Apps que vuelven: {e.GetType().Name} {e.Message}"); }
    }

    /// <summary>Medir carpetas es lento: la lista se enseña antes y los tamaños van llegando.</summary>
    async Task MeasureAsync()
    {
        foreach (var row in _rows.Where(r => r.App.SizeBytes == null && r.App.Kind == AppKind.Store && r.App.InstallPath != null).ToList())
        {
            var bytes = await Task.Run(() => FolderSize(row.App.InstallPath!));
            if (bytes > 0) row.SetSize(bytes);
            if (row.Selected) Refresh();
        }
    }

    static long FolderSize(string folder)
    {
        try { return new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; }
    }

    bool Matches(object item)
    {
        var app = ((AppRow)item).App;
        if (Expendable.IsChecked == true && app.Verdict != Verdict.Expendable) return false;
        if (Store.IsChecked == true && app.Kind != AppKind.Store) return false;
        if (Desktop.IsChecked == true && app.Kind != AppKind.Desktop) return false;
        var text = Search.Text.Trim();
        return text.Length == 0 || Compare.IndexOf(app.Name, text, Loose) >= 0 || Compare.IndexOf(app.Publisher, text, Loose) >= 0;
    }

    void OnFilter(object sender, RoutedEventArgs e)
    {
        if (_view == null) return; // salta durante InitializeComponent
        _view.Refresh();
        Refresh();
    }

    List<AppRow> Chosen() => _rows.Where(r => r.Selected).ToList();

    void Refresh()
    {
        SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = _view.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = _loading ? "Buscando programas…" : _rows.Count == 0 ? "No hay programas que quitar." : "Ningún programa coincide.";

        All.Content = Count("Todos", _ => true);
        Expendable.Content = Count("Prescindibles", a => a.Verdict == Verdict.Expendable);
        Store.Content = Count("Apps de Windows", a => a.Kind == AppKind.Store);
        Desktop.Content = Count("Programas", a => a.Kind == AppKind.Desktop);

        if (_stop != null) return; // mientras se quitan, manda el progreso
        var chosen = Chosen();
        RemoveButton.IsEnabled = chosen.Count > 0;
        RemoveButton.Content = chosen.Count == 0 ? "Quitar" : "Quitar " + Format.Programs(chosen.Count);
        ClearButton.Visibility = chosen.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var size = Format.Size(chosen.Sum(r => r.App.SizeBytes ?? 0));
        Status.Text = chosen.Count == 0 ? _summary.Length > 0 ? _summary : _loading ? "" : "Todo encendido"
            : (chosen.Count == 1 ? "1 apagado" : chosen.Count + " apagados") + (size.Length > 0 ? " · " + size : "");
    }

    string Count(string label, Func<AppItem, bool> match) => _loading ? label : label + "  " + _rows.Count(r => match(r.App));

    void OnClear(object sender, RoutedEventArgs e)
    {
        foreach (var row in Chosen()) row.Selected = false;
    }

    async void OnAskRemove(object sender, RoutedEventArgs e)
    {
        var chosen = Chosen();
        var careful = chosen.Where(r => r.App.Verdict == Verdict.Careful).ToList();
        var notes = new List<string>();
        if (chosen.Any(r => r.App.Kind == AppKind.Store)) notes.Add("Las apps de Windows se quitan del todo: con sus datos y para todos los usuarios de este PC. Casi todas se pueden volver a instalar desde Microsoft Store.");
        if (chosen.Any(r => r.App.Kind == AppKind.Desktop)) notes.Add("Los programas se cierran si están abiertos y se desinstalan solos. Si alguno no sabe hacerlo solo, se abrirá su desinstalador.");
        var agreed = await AskAsync($"¿Quitar {Format.Programs(chosen.Count)}?", chosen.Select(r => (r.App.Name, "", false)),
            string.Join("\n", careful.Select(r => $"{r.App.Name}: {r.App.Note}.")), string.Join("\n\n", notes), "Quitar " + Format.Programs(chosen.Count), "RemoveButton");
        if (agreed) await RemoveAsync(chosen);
    }

    TaskCompletionSource<bool>? _answer;
    public bool IsBusy => Confirm.Visibility == Visibility.Visible || !Tabs.IsEnabled;

    /// <summary>La única ventana de preguntas de la app. Cada línea puede llevar debajo una explicación.</summary>
    /// <param name="seconds">Si no es 0, al agotarse cuenta como un no.</param>
    public async Task<bool> AskAsync(string title, IEnumerable<(string Name, string Cost, bool Careful)> lines, string warning, string note, string button, string buttonStyle, string cancel = "Cancelar", int seconds = 0)
    {
        var before = Keyboard.FocusedElement;
        ConfirmTitle.Text = title;
        ConfirmNames.Inlines.Clear();
        foreach (var (name, cost, careful) in lines)
        {
            if (ConfirmNames.Inlines.Count > 0) ConfirmNames.Inlines.Add(new LineBreak());
            ConfirmNames.Inlines.Add(new Run(name));
            if (cost.Length == 0) continue;
            ConfirmNames.Inlines.Add(new LineBreak());
            ConfirmNames.Inlines.Add(new Run(cost) { FontSize = 12.5, Foreground = (Brush)FindResource(careful ? "Warn" : "Muted") });
        }
        ConfirmWarning.Visibility = warning.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ConfirmWarningText.Text = warning;
        ConfirmNote.Text = note.Replace("{0}", seconds.ToString());
        CancelButton.Content = cancel;
        ConfirmButton.Content = button;
        ConfirmButton.Style = (Style)FindResource(buttonStyle);
        Main.IsEnabled = false;
        Confirm.Visibility = Visibility.Visible;
        CancelButton.Focus();
        _answer = new TaskCompletionSource<bool>();
        var answer = _answer;
        var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1), IsEnabled = seconds > 0 };
        clock.Tick += (_, _) =>
        {
            ConfirmNote.Text = note.Replace("{0}", (--seconds).ToString());
            if (seconds <= 0) answer.TrySetResult(false);
        };
        var agreed = await answer.Task;
        clock.Stop();
        Confirm.Visibility = Visibility.Collapsed;
        Main.IsEnabled = true;
        before?.Focus();
        return agreed;
    }

    void OnCancel(object sender, RoutedEventArgs e) => _answer?.TrySetResult(false);
    void OnConfirm(object sender, RoutedEventArgs e) => _answer?.TrySetResult(true);

    void OnSection(object sender, RoutedEventArgs e)
    {
        if (Analyze == null) return; // salta durante InitializeComponent
        void Show(UIElement view, bool visible) => view.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        Show(Programs, ProgramsTab.IsChecked == true);
        Show(SearchBox, ProgramsTab.IsChecked == true);
        Show(Startup, StartupTab.IsChecked == true);
        Show(Tuning, TweaksTab.IsChecked == true);
        Show(Analyze, AnalyzeTab.IsChecked == true);
        Hint.Text = StartupTab.IsChecked == true ? "Apaga lo que no necesites nada más encender el PC. No se desinstala nada."
            : TweaksTab.IsChecked == true ? "Enciende lo que quieras mejorar y pulsa Aplicar. Para deshacerlo, apágalo y aplica otra vez."
            : AnalyzeTab.IsChecked == true ? "Pon a prueba tu PC y deja que elija lo que le conviene."
            : "Apaga lo que no quieras en tu PC.";
    }

    static readonly System.Text.RegularExpressions.Regex GameStores = new(@"^(Steam|Epic Games Launcher|Battle\.net|EA app|Ubisoft Connect|GOG GALAXY|Riot Client|VALORANT|League of Legends|Roblox)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public void ShowTuning() => TweaksTab.IsChecked = true;

    /// <summary>Mientras una pestaña trabaja no se puede cambiar a otra ni cerrar.</summary>
    public void SetWorking(bool working)
    {
        Tabs.IsEnabled = UpdateButton.IsEnabled = !working;
        if (!working) OnSection(this, new RoutedEventArgs());
    }

    Release? _release;

    async void OnCheckVersion(object sender, RoutedEventArgs e) => await CheckVersionAsync(true);

    /// <param name="asked">Al abrir se mira en silencio: sin internet no hay nada que contar.</param>
    async Task CheckVersionAsync(bool asked)
    {
        var mine = "Versión " + Updater.Mine.ToString(3);
        VersionLink.IsEnabled = false;
        if (asked) VersionText.Text = "Buscando…";
        try
        {
            _release = await Updater.CheckAsync();
            VersionText.Text = _release == null && asked ? mine + ", la última" : mine;
            UpdateText.Text = _release == null ? "" : $"Hay una versión nueva de FreedomISO: la {_release.Version}";
            UpdateBox.Visibility = _release == null ? Visibility.Collapsed : Visibility.Visible;
        }
        catch (Exception e)
        {
            RunLog.Add($"Buscar versión nueva: {e.GetType().Name} {e.Message}");
            VersionText.Text = asked ? mine + ". No se pudo buscar otra" : mine;
        }
        VersionLink.IsEnabled = true;
    }

    async void OnUpdate(object sender, RoutedEventArgs e)
    {
        if (_release is not { } release || IsBusy) return;
        if (!await AskAsync($"¿Actualizar a la {release.Version}?", release.News.Select(n => (n, "", false)), "",
                $"Tienes la {Updater.Mine.ToString(3)}. FreedomISO se cambia solo y se vuelve a abrir. Lo que ya aplicaste sigue igual; lo marcado sin aplicar se pierde.", "Actualizar", "ApplyButton", "Ahora no")) return;
        SetWorking(true);
        VersionLink.IsEnabled = false;
        try
        {
            UpdateText.Text = "Descargando…";
            await Updater.InstallAsync(release, new Progress<int>(p => { if (!Tabs.IsEnabled) UpdateText.Text = $"Descargando… {p} %"; }));
            Updater.Reopen();
            SetWorking(false);
            Close();
        }
        catch (Exception error)
        {
            RunLog.Add($"Actualizar: {error.GetType().Name} {error.Message}");
            SetWorking(false);
            VersionLink.IsEnabled = true;
            UpdateText.Text = "No se pudo actualizar: " + error.Message.TrimEnd('.') + ".";
        }
    }

    public void CopyReport(TextBlock status)
    {
        try
        {
            Clipboard.SetDataObject(RunLog.Report(), true);
            status.Text = "Informe copiado. Pégalo donde quieras enviarlo.";
        }
        catch (System.Runtime.InteropServices.ExternalException) { status.Text = "Otro programa está usando el portapapeles. Prueba otra vez."; }
    }

    void OnCopyReport(object sender, RoutedEventArgs e) => CopyReport(Status);

    void OnStop(object sender, RoutedEventArgs e)
    {
        _stop?.Cancel();
        StopButton.IsEnabled = false;
    }

    async Task RemoveAsync(List<AppRow> chosen)
    {
        using var stop = new CancellationTokenSource();
        _stop = stop;
        SetWorking(true);
        RemoveButton.Visibility = ClearButton.Visibility = ReportButton.Visibility = Visibility.Collapsed;
        StopButton.Visibility = Visibility.Visible;
        StopButton.IsEnabled = true;
        foreach (var row in _rows) row.SetBusy(true);
        foreach (var row in chosen) row.Wait();

        int removed = 0, failed = 0;
        foreach (var row in chosen)
        {
            if (stop.IsCancellationRequested) { row.Forget(); continue; }
            Status.Text = $"Quitando {row.App.Name} ({removed + failed + 1} de {chosen.Count})…";
            row.Report(new Step("Quitando…"));
            RunLog.Add($"{row.App.Name} ({(row.App.Kind == AppKind.Store ? row.App.Id : row.App.Id + ", programa")})");
            var running = true;
            var progress = new Progress<Step>(step => { if (running) row.Report(step); });
            RemoveResult result;
            try { result = await Task.Run(() => _sources[row.App.Kind].RemoveAsync(row.App, progress, stop.Token)); }
            catch (Exception error) { result = RemoveResult.Fail("No se pudo quitar: " + error.Message); }
            running = false;
            row.Finish(result);
            if (result.Removed) removed++; else failed++;
            RunLog.Add("  Resultado: " + result.Message);
            if (!result.Removed || row.App.Family.Length == 0 || _sources[AppKind.Store] is not StoreApps) continue;
            try { Values.Remember(Returned, row.App.Family, DateTime.Now.ToString("d/M/yyyy", CultureInfo.InvariantCulture)); }
            catch (Exception error) { RunLog.Add("  No se pudo apuntar: " + error.Message); }
        }

        await Task.Delay(900); // que dé tiempo a ver la última barra llena
        _stop = null;
        SetWorking(false);
        foreach (var row in _rows) row.SetBusy(false);
        foreach (var row in chosen) row.HideBar();
        foreach (var row in chosen.Where(r => r.Gone)) _rows.Remove(row);
        StopButton.Visibility = Visibility.Collapsed;
        RemoveButton.Visibility = Visibility.Visible;

        var pending = chosen.Count - removed - failed;
        _summary = (removed == 1 ? "1 programa quitado" : removed + " programas quitados")
            + (failed > 0 ? $" · {failed} sin quitar (mira el motivo en su tarjeta)" : "")
            + (pending > 0 ? $" · {pending} sin empezar" : "");
        Refresh();
        Status.Text = _summary; // aunque queden apagados: se cambia en cuanto toques algo
        if (failed > 0) ReportButton.Visibility = Visibility.Visible;
    }

    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (Tabs.IsEnabled) return;
        e.Cancel = true;
        Hint.Text = "Espera a que termine, o pulsa Parar.";
    }
}
