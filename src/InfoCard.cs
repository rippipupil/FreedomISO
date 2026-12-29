using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace FreedomISO;

/// <summary>Una tarjeta de Analizar: una pieza del PC, una prueba en marcha o su resultado.</summary>
public sealed class InfoCard : INotifyPropertyChanged
{
    public InfoCard(string title, string value = "", string note = "") => (Title, Value, Note) = (title, value, note);

    public string Title { get; }
    public string Value { get; private set; }
    public string Note { get; private set; }
    public bool HasValue => Value.Length > 0;
    public bool Working { get; private set; }
    public int Percent { get; private set; }
    public Brush BarInk { get; private set; } = Theme("Ink");
    public string Spoken => string.Join(". ", Title, Value, Note);

    public void Report(string note, int percent) => Set(note, percent, "Ink");
    public void Finish(string note, bool well) => Set(note, 100, well ? "On" : "Off");

    void Set(string note, int percent, string ink)
    {
        (Note, Percent, BarInk, Working) = (note, percent, Theme(ink), true);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }

    static Brush Theme(string key) => (Brush)Application.Current.Resources[key];
    public event PropertyChangedEventHandler? PropertyChanged;
}
