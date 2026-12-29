using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using FreedomISO.Core;
using FreedomISO.Windows;

namespace FreedomISO;

/// <summary>Una cuadrícula de interruptores que se eligen y se aplican juntos. La usan Arranque y Optimizar.</summary>
public partial class SwitchView
{
    readonly ObservableCollection<SwitchRow> _rows = new();
    readonly List<(RadioButton Button, string Label, Func<SwitchItem, bool> Match)> _filters = new();
    readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(3) };
    ICollectionView _view = null!;
    ISwitchSource _source = null!;
    string _loadingText = "", _emptyText = "", _summary = "";
    List<Advice> _advice = new();
    List<string> _facts = new();
    /// <summary>Lo que marcó el último perfil. Al elegir otro se quita esto, y no lo que se marcó a mano.</summary>
    List<SwitchRow> _picked = new();
    bool _loading = true, _working, _stop, _tuning;

    public SwitchView() => InitializeComponent();

    readonly TaskCompletionSource<bool> _ready = new();
    /// <summary>Acaba cuando ya se sabe cómo está cada interruptor.</summary>
    public Task Ready => _ready.Task;

    /// <summary>Los ajustes del último análisis que faltaban por poner.</summary>
    HashSet<string> _plan = new();

    MainWindow Main => (MainWindow)Window.GetWindow(this)!;

    /// <param name="tuning">La pestaña Optimizar: enseña la RAM, ofrece los recomendados y pide confirmación.</param>
    public void Setup(ISwitchSource source, IEnumerable<(string Label, Func<SwitchItem, bool> Match)> filters, string loading, string empty, bool tuning = false)
    {
        (_source, _loadingText, _emptyText, _tuning) = (source, loading, empty, tuning);
        if (!tuning) List.GroupStyle.Clear(); // sin sectores, su panel pondría las tarjetas en una sola columna
        _view = CollectionViewSource.GetDefaultView(_rows);
        _view.Filter = row => _filters.First(f => f.Button.IsChecked == true).Match(((SwitchRow)row).Item);
        foreach (var (label, match) in filters) AddFilter(label, match);
        List.ItemsSource = _view;
        Refresh();
        if (!tuning) return;
        _view.GroupDescriptions.Add(new PropertyGroupDescription("Item.Group"));
        VitalsBox.Visibility = Profiles.Visibility = Visibility.Visible;
        foreach (var profile in Profile.All)
        {
            var button = new Button { Style = (Style)FindResource("Button"), Content = profile.Name, ToolTip = profile.Detail + " No cambia nada hasta que pulses Aplicar.", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(8, 0, 0, 0) };
            button.Click += (_, _) => Pick(profile);
            Profiles.Children.Add(button);
        }
        _clock.Tick += (_, _) => VitalsText.Text = Vitals.Text();
        IsVisibleChanged += (_, _) => { _clock.IsEnabled = IsVisible; if (IsVisible) VitalsText.Text = Vitals.Text(); };
    }

    RadioButton AddFilter(string label, Func<SwitchItem, bool> match)
    {
        var button = new RadioButton { Style = (Style)FindResource("Filter"), GroupName = Name, Content = label, IsChecked = _filters.Count == 0 };
        _filters.Add((button, label, match));
        button.Checked += (_, _) =>
        {
            _view.Refresh();
            Refresh();
            if (VisualTreeHelper.GetChildrenCount(List) > 0) (VisualTreeHelper.GetChild(List, 0) as ScrollViewer)?.ScrollToTop();
        };
        Filters.Children.Add(button);
        return button;
    }

    const string PlanLabel = "Tu plan";

    /// <summary>Marca lo elegido para este PC y lo enseña junto, con su motivo. No aplica nada.</summary>
    /// <returns>Cuántos estaban ya puestos, y los que faltan.</returns>
    internal (int Ready, List<(SwitchItem Item, bool Marked)> Chosen) ShowPlan(IReadOnlyList<Pick> picks)
    {
        foreach (var row in _picked.Where(r => r.Pending)) row.Checked = row.Item.On;
        foreach (var row in _rows.Where(r => r.Why.Length > 0)) row.Explain("");
        var found = picks.Select(p => (Pick: p, Row: _rows.FirstOrDefault(r => r.Item.Id == p.Id))).Where(p => p.Row != null).Select(p => (p.Pick, Row: p.Row!)).ToList();
        var missing = found.Where(p => !p.Row.Item.On && p.Row.CanStart).ToList();
        foreach (var (pick, row) in missing) row.Explain(pick.Why);
        _picked = missing.Where(p => p.Pick.Marked && !p.Row.Checked).Select(p => p.Row).ToList();
        foreach (var row in _picked) row.Checked = true;
        _plan = new HashSet<string>(missing.Select(p => p.Row.Item.Id));
        var button = _filters.FirstOrDefault(f => f.Label == PlanLabel).Button;
        if (button == null)
        {
            button = AddFilter(PlanLabel, i => _plan.Contains(i.Id));
            Filters.Children.Remove(button);
            Filters.Children.Insert(0, button);
        }
        if (button.IsChecked == true) _view.Refresh();
        else button.IsChecked = true;
        Refresh();
        return (found.Count(p => p.Row.Item.On), missing.Select(p => (p.Row.Item, p.Pick.Marked)).ToList());
    }

    public async Task LoadAsync()
    {
        try
        {
            var items = await Task.Run(_source.LoadAsync);
            foreach (var item in items)
            {
                var icon = item.App == null ? null : await Task.Run(() => Icons.Load(item.App));
                _rows.Add(new SwitchRow(item, item.App == null ? null : new AppRow(item.App, icon, icon != null && Icons.IsDarkGlyph(icon), () => { }), Refresh));
            }
        }
        catch (Exception e)
        {
            RunLog.Add($"{Name}: {e.GetType().Name} {e.Message}");
            _emptyText = "No se pudo leer: " + e.Message;
            ReportButton.Visibility = Visibility.Visible;
        }
        _loading = false;
        _ready.TrySetResult(true);
        var lost = Lost().Count;
        if (lost > 0) _summary = lost == 1 ? "1 cambio que hiciste se ha deshecho solo" : lost + " cambios que hiciste se han deshecho solos";
        Refresh();
        try { _facts = await Task.Run(_source.FactsAsync); }
        catch (Exception e) { RunLog.Add($"Datos del PC: {e.GetType().Name} {e.Message}"); }
        _advice = Advice.From(_facts);
        CompareButton.Visibility = _tuning && Vitals.Compare() != null ? Visibility.Visible : Visibility.Collapsed;
        AdviceButton.Content = _advice.Count == 1 ? "Ver 1 consejo" : $"Ver {_advice.Count} consejos";
        AdviceButton.Visibility = _advice.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    async void OnAdvice(object sender, RoutedEventArgs e)
    {
        var update = _advice.Any(a => a.Update);
        var agreed = await Main.AskAsync("Lo que solo puedes hacer tú", _advice.Select(a => (a.Title, a.Detail + ".", false)), "", "FreedomISO lo ha visto mirando tu PC, pero no puede cambiarlo.",
            update ? "Abrir Windows Update" : "Entendido", "ApplyButton", "Cerrar");
        if (agreed && update && _source is Tweaks) Process.Start(new ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true })?.Dispose();
    }

    async void OnCompare(object sender, RoutedEventArgs e)
    {
        if (await Task.Run(Vitals.Compare) is not { } saved) return;
        var agreed = await Main.AskAsync($"Antes y después del {saved.Since.ToLocalTime():d/M/yyyy}", Comparison.Lines(saved.Before, saved.Now, saved.Since, _facts).Select(l => (l.Title, l.Text + ".", false)), "",
            "La RAM y los procesos dependen de lo que tengas abierto: mira recién encendido y sin nada abierto. Para probar un solo ajuste, empieza de cero, aplícalo y reinicia un par de veces; esta comparación se pierde.", "Empezar de cero", "Button", "Cerrar");
        if (!agreed) return;
        await Task.Run(Vitals.Restart);
        VitalsText.Text = Vitals.Text();
    }

    List<SwitchRow> Pending() => _rows.Where(r => r.Pending).ToList();

    void Refresh()
    {
        Empty.Visibility = _view.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = _loading ? _loadingText : _rows.Count == 0 ? _emptyText : "Aquí no hay nada.";
        foreach (var (button, label, match) in _filters) button.Content = _loading || _tuning ? label : $"{label}  {_rows.Count(r => match(r.Item))}";
        if (_working) return;
        var count = Pending().Count;
        ApplyButton.IsEnabled = count > 0;
        ApplyButton.Content = count == 0 ? "Aplicar" : "Aplicar " + Changes(count);
        var lost = Lost().Count;
        RecoverButton.Content = "Recuperar " + lost;
        RecoverButton.Visibility = lost > 0 ? Visibility.Visible : Visibility.Collapsed;
        DiscardButton.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Profiles.IsEnabled = !_loading;
        var on = _rows.Count(r => r.Item.On);
        Status.Text = count > 0 ? Changes(count) + " sin aplicar" : _summary.Length > 0 ? _summary : _loading || _rows.Count == 0 ? "" : on == 1 ? "1 encendido" : on + " encendidos";
    }

    List<SwitchRow> Lost() => _rows.Where(r => r.Item.Lost && !r.Pending).ToList();

    /// <summary>Marca lo que se ha deshecho solo, para volver a dejarlo como la persona lo puso.</summary>
    void OnRecover(object sender, RoutedEventArgs e)
    {
        _filters[0].Button.IsChecked = true; // en «Todos» se ven todos
        foreach (var row in Lost()) row.Checked = !row.Item.On;
    }

    static string Changes(int count) => count == 1 ? "1 cambio" : count + " cambios";

    /// <summary>Marca lo que le falta a un perfil. No apaga nada de lo que ya esté puesto.</summary>
    void Pick(Profile profile)
    {
        foreach (var row in _picked.Where(r => r.Pending)) row.Checked = row.Item.On;
        _picked = _rows.Where(r => profile.Tweaks.Contains(r.Item.Id) && !r.Checked && r.CanChange && !(r.Item.Once && r.HasOutcome)).ToList();
        foreach (var row in _picked) row.Checked = true;
        if (Pending().Count == 0) Status.Text = $"{profile.Name}: ya lo tienes todo puesto";
    }

    void OnDiscard(object sender, RoutedEventArgs e)
    {
        foreach (var row in Pending()) row.Checked = row.Item.On;
    }

    void OnStop(object sender, RoutedEventArgs e)
    {
        _stop = true;
        StopButton.IsEnabled = false;
    }

    void OnCopyReport(object sender, RoutedEventArgs e) => Main.CopyReport(Status);

    async void OnApply(object sender, RoutedEventArgs e)
    {
        var chosen = Pending();
        if (_tuning && !await Main.AskAsync($"¿Aplicar {Changes(chosen.Count)}?",
                chosen.Select(r => ((r.Checked ? "" : "Deshacer: ") + r.Item.Name, r.Checked ? Risk.Explain(r.Item) : "", r.Item.Level != Level.Safe)),
                "", "Antes de empezar se intenta crear un punto de restauración. FreedomISO guarda cómo estaba cada ajuste para poder deshacerlo." + (chosen.Any(r => r.Item.Once) ? " Las limpiezas no se pueden deshacer." : ""), "Aplicar " + Changes(chosen.Count), "ApplyButton")) return;
        await ApplyAsync(chosen);
    }

    async Task ApplyAsync(List<SwitchRow> chosen)
    {
        (_working, _stop, _summary) = (true, false, "");
        Main.SetWorking(true);
        foreach (var button in new[] { ApplyButton, DiscardButton, RecoverButton, ReportButton, RestartButton }) button.Visibility = Visibility.Collapsed;
        StopButton.Visibility = Visibility.Visible;
        StopButton.IsEnabled = true;
        Profiles.IsEnabled = CompareButton.IsEnabled = false;
        foreach (var row in _rows) row.SetBusy(true);
        foreach (var row in chosen) row.Wait();

        int done = 0, skipped = 0, failed = 0;
        bool restart = false, preparing = true;
        var warning = "";
        try
        {
            if (_tuning && _source is Tweaks) await Task.Run(Vitals.SaveBaseline);
            Status.Text = "Preparando…";
            var progress = new Progress<Step>(step => { if (preparing) Status.Text = step.Text; }); // aquí y no dentro de Task.Run: tiene que avisar en el hilo de la ventana
            warning = await Task.Run(() => _source.PrepareAsync(progress));
        }
        catch (Exception error) { RunLog.Add($"Preparación: {error.GetType().Name} {error.Message}"); }
        preparing = false;

        foreach (var row in chosen)
        {
            if (_stop) { row.Forget(); continue; }
            var on = row.Checked;
            Status.Text = $"{row.Item.Name} ({done + skipped + failed + 1} de {chosen.Count})…";
            row.Report(new Step(on ? "Aplicando…" : "Deshaciendo…"));
            RunLog.Add($"{row.Item.Name} ({row.Item.Id}): {(on ? "encender" : "apagar")}");
            SwitchResult result;
            try { result = await Task.Run(() => _source.SetAsync(row.Item, on)); }
            catch (Exception error) { result = new SwitchResult(Outcome.Failed, "No se pudo: " + error.Message); }
            if (on && row.Item.MustConfirm && result.Outcome == Outcome.Done
                && !await Main.AskAsync($"¿Se ve bien la pantalla? ({result.Message})", new (string, string, bool)[0], "", "Si no contestas en {0} segundos, vuelve a como estaba.", "Sí, dejarla así", "ApplyButton", "No, volver", 15))
            {
                var back = await Task.Run(() => _source.SetAsync(row.Item, false));
                result = back.Outcome == Outcome.Done ? new SwitchResult(Outcome.Skipped, "Sin confirmar. Vuelve a como estaba") : back;
            }
            row.Finish(result, on);
            RunLog.Add("  Resultado: " + result.Message);
            if (result.Outcome == Outcome.Done) { done++; restart |= row.Item.Restart; }
            else if (result.Outcome == Outcome.Skipped) skipped++;
            else failed++;
        }

        await Task.Delay(700); // que dé tiempo a ver la última barra llena
        _working = false;
        Main.SetWorking(false);
        foreach (var row in _rows) row.SetBusy(false);
        foreach (var row in chosen) row.HideBar();
        StopButton.Visibility = Visibility.Collapsed;
        ApplyButton.Visibility = Visibility.Visible;
        if (!_tuning) _view.Refresh(); // «Encendidos» cambia; los sectores, no
        _summary = (done == 1 ? "1 cambio hecho" : done + " cambios hechos") + (skipped > 0 ? $" · {skipped} sin cambiar (mira su tarjeta)" : "") + (failed > 0 ? $" · {failed} sin hacer (mira su tarjeta)" : "")
            + (restart ? " · Reinicia para notarlo todo" : "") + (warning.Length > 0 ? ". " + warning : "");
        Refresh();
        Status.Text = _summary;
        CompareButton.IsEnabled = true;
        if (_tuning && Vitals.Compare() != null) CompareButton.Visibility = Visibility.Visible;
        if (failed > 0) ReportButton.Visibility = Visibility.Visible;
        if (restart) RestartButton.Visibility = Visibility.Visible;
    }

    async void OnRestart(object sender, RoutedEventArgs e) => await AskRestartAsync("¿Reiniciar el PC ahora?", "");

    /// <summary>Cuenta lo que se ha arreglado solo al abrir. Espera su turno si hay otra pregunta o un trabajo en marcha.</summary>
    public async Task TellNoticeAsync()
    {
        if (_source.Notice.Length == 0) return;
        while (Main.IsBusy) await Task.Delay(500);
        RestartButton.Visibility = Visibility.Visible;
        await AskRestartAsync("Un arreglo para las capturas de pantalla", _source.Notice, "Más tarde");
    }

    async Task AskRestartAsync(string title, string text, string cancel = "Cancelar")
    {
        if (!await Main.AskAsync(title, new (string, string, bool)[0], "", (text + "\n\nGuarda antes lo que tengas abierto.").Trim(), "Reiniciar", "ApplyButton", cancel)) return;
        if (_source is Tweaks) Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 5") { UseShellExecute = false, CreateNoWindow = true })?.Dispose();
    }
}
