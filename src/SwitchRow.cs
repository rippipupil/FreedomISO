using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using FreedomISO.Core;

namespace FreedomISO;

/// <summary>Una tarjeta de Arranque o de Optimizar: verde encendido, rojo apagado, y marcada si hay un cambio sin aplicar.</summary>
public sealed class SwitchRow : INotifyPropertyChanged
{
    readonly Action _changed;
    bool _checked, _busy, _working;
    int _percent;
    string _outcome = "", _ink = "Ink";

    public SwitchRow(SwitchItem item, AppRow? look, Action changed)
    {
        (Item, Look, _changed, _checked) = (item, look, changed, item.On);
        if (item.Blocked.Length > 0) (_outcome, _ink) = (item.Blocked, "Muted");
    }

    public SwitchItem Item { get; }
    /// <summary>Icono, fondo e inicial, si la tarjeta es de un programa.</summary>
    public AppRow? Look { get; }
    public bool HasLook => Look != null;
    public bool HasNoLook => Look == null;
    public bool HasBadge => Item.Badge.Length > 0;
    /// <summary>Por qué se ha elegido para este PC, tras analizarlo. Vacío: se enseña la explicación normal.</summary>
    public string Why { get; private set; } = "";
    public string Text => Why.Length > 0 ? Why : Item.Detail;
    public void Explain(string why) { Why = why; Changed(); }

    public Brush BadgeInk => Theme(Item.Level == Level.Safe ? (HasLook ? "Ink" : "Muted") : Item.Level == Level.Extreme ? "OffText" : "Warn");
    public double Opacity => Item.Blocked.Length > 0 ? 0.55 : 1;
    public string Tip => Item.Detail + (Why.Length > 0 ? "\n\nEn tu PC: " + Why : "") + (Item.Cost.Length > 0 ? "\n\nA cambio: " + Item.Cost + "." : "") + (HasOutcome ? "\n\n" + Outcome : "");

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            if (!_working && Item.Blocked.Length == 0) _outcome = "";
            Changed();
            _changed();
        }
    }

    public bool Pending => _checked != Item.On;
    public string Mark => Pending ? "Cambia" : "Igual";
    public bool CanChange => !_busy && Item.Blocked.Length == 0;

    /// <summary>Se puede usar en este PC, aunque ahora esté ocupado.</summary>
    public bool CanStart => Item.Blocked.Length == 0;

    public string Outcome => _outcome;
    public bool HasOutcome => _outcome.Length > 0;
    public bool ShowDetail => !HasOutcome;
    public Brush OutcomeInk => Theme(_ink);
    public bool Working => _working;
    public bool Resting => !_working;
    public int Percent => _percent;
    public bool Unknown { get; private set; }
    public Brush BarInk => Theme(_ink == "OffText" ? "Off" : _ink == "On" ? "On" : "Ink");
    public string Spoken => string.Join(". ", new[] { Item.Name, Item.Badge, Text, Item.Cost, Outcome, Pending ? "Cambio sin aplicar" : "" }.Where(t => t.Length > 0));

    public void SetBusy(bool busy) { _busy = busy; Changed(); }
    public void Wait() => Set("En espera", 0, false, "Ink", true);
    public void Report(Step step) => Set(step.Text, step.Percent ?? 0, step.Percent == null, "Ink", true);
    public void Forget() => Set("", 0, false, "Ink", false);
    public void HideBar() { _working = false; Changed(); }

    public void Finish(SwitchResult result, bool on)
    {
        if (result.Outcome == Core.Outcome.Done && !Item.Once) (Item.On, Item.Lost) = (on, false);
        _checked = Item.On; // si no se pudo, vuelve a como está de verdad
        Set(result.Message, 100, false, result.Outcome switch { Core.Outcome.Done => "On", Core.Outcome.Skipped => "Ink", _ => "OffText" }, true);
    }

    void Set(string outcome, int percent, bool unknown, string ink, bool working)
    {
        (_outcome, _percent, Unknown, _ink, _working) = (outcome, percent, unknown, ink, working);
        Changed();
    }

    void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("")); // todo: son pocas tarjetas

    static Brush Theme(string key) => (Brush)Application.Current.Resources[key];
    public event PropertyChangedEventHandler? PropertyChanged;
}
