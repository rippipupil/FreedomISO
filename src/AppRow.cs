using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using FreedomISO.Core;

namespace FreedomISO;

/// <summary>Una fila de la lista.</summary>
public sealed class AppRow : INotifyPropertyChanged
{
    // Fondo de la inicial cuando un programa no trae icono.
    static readonly Brush[] Initials = new[] { "#2B3A55", "#3A2F52", "#2A4550", "#4A3A2C", "#45304A", "#34363D" }.Select(Solid).ToArray();

    // Para iconos negros, que en la ventana negra no se verían.
    static readonly Brush LightPlate = Solid("#E6E6E9");

    readonly Action _selectionChanged;
    bool _selected, _busy, _gone, _working;
    int _percent;
    string _outcome = "";
    string _outcomeInk = "Ink";

    public AppRow(AppItem app, ImageSource? icon, bool darkGlyph, Action selectionChanged)
    {
        App = app;
        Icon = icon;
        _selectionChanged = selectionChanged;
        if (icon == null) Plate = Initials[app.Name.Sum(c => c) % Initials.Length];
        else if (app.IconPlate != null) Plate = TryColor(app.IconPlate);
        else if (darkGlyph) Plate = LightPlate;
    }

    public AppItem App { get; }
    public ImageSource? Icon { get; }
    public Brush? Plate { get; }
    public double IconSize => Plate == null ? 40 : 30;
    public string Initial => Icon == null && App.Name.Length > 0 ? App.Name.Substring(0, 1).ToUpperInvariant() : "";
    public string Detail => App.Note.Length > 0 ? App.Note : App.Publisher.Length > 0 ? App.Publisher : App.Kind == AppKind.Store ? "App de Windows" : "Programa";
    public string Size => Format.Size(App.SizeBytes);

    public bool HasBadge => App.Verdict != Verdict.None;
    public string Badge => App.Verdict == Verdict.Expendable ? "Prescindible" : "Cuidado";
    // Ni verde ni rojo: esos colores son solo de los interruptores.
    public Brush BadgeInk => Theme(App.Verdict == Verdict.Expendable ? "Ink" : "Warn");

    public string Outcome => _outcome;
    public bool HasOutcome => _outcome.Length > 0;
    public bool ShowDetail => !HasOutcome;
    public Brush OutcomeInk => Theme(_outcomeInk);
    public string Spoken => string.Join(". ", new[] { App.Name, HasBadge ? Badge : "", Detail, Size, Outcome }.Where(t => t.Length > 0));

    /// <summary>La barra se ve mientras la app espera su turno, se quita y acaba.</summary>
    public bool Working => _working;
    public bool Resting => !_working;
    public int Percent => _percent;
    /// <summary>En marcha, pero sin saber cuánto falta: los desinstaladores clásicos no lo dicen.</summary>
    public bool Unknown { get; private set; }
    public Brush BarInk => Theme(_gone ? "On" : _outcomeInk == "OffText" ? "Off" : "Ink");

    public bool Gone => _gone;
    public bool CanSelect => !_busy && !_gone;

    /// <summary>El interruptor: encendido se queda, apagado se va.</summary>
    public bool Kept
    {
        get => !_selected;
        set => Selected = !value;
    }

    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            Notify(nameof(Kept));
            _selectionChanged();
        }
    }

    public void SetSize(long bytes)
    {
        App.SizeBytes = bytes;
        Notify(nameof(Size));
    }

    public void SetBusy(bool busy)
    {
        _busy = busy;
        Notify(nameof(CanSelect));
    }

    public void Wait() => Set("En espera", working: true);

    public void Report(Step step) => Set(step.Text, working: true, percent: step.Percent ?? 0, unknown: step.Percent == null);

    public void Finish(RemoveResult result)
    {
        _gone = result.Removed;
        if (!result.Removed) Selected = false; // sigue instalado: vuelve a verde
        Set(result.Message, working: true, percent: 100, ink: result.Removed ? "On" : "OffText");
    }

    /// <summary>Se paró antes de que le tocara: queda como estaba.</summary>
    public void Forget() => Set("", working: false);

    public void HideBar()
    {
        _working = false;
        Changed();
    }

    void Set(string outcome, bool working, int percent = 0, bool unknown = false, string ink = "Ink")
    {
        (_outcome, _working, _percent, Unknown, _outcomeInk) = (outcome, working, percent, unknown, ink);
        Changed();
    }

    void Changed()
    {
        foreach (var name in new[] { nameof(Outcome), nameof(HasOutcome), nameof(ShowDetail), nameof(OutcomeInk), nameof(Spoken), nameof(CanSelect),
                     nameof(Working), nameof(Resting), nameof(Percent), nameof(Unknown), nameof(BarInk) }) Notify(name);
    }

    static Brush Theme(string key) => (Brush)Application.Current.Resources[key];

    static Brush Solid(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    static Brush? TryColor(string color)
    {
        try { return Solid(color); }
        catch (FormatException) { return null; }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
