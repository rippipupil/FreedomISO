using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FreedomISO.Core;

public enum Level { Safe, Careful, Extreme }

/// <summary>Algo que se enciende y se apaga: un ajuste de Windows o un programa que arranca solo.</summary>
public sealed class SwitchItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Detail { get; set; } = "";
    /// <summary>Lo que se pierde a cambio. Se enseña antes de aplicar.</summary>
    public string Cost { get; set; } = "";
    public string Group { get; set; } = "";
    /// <summary>Texto pequeño del pie de la tarjeta.</summary>
    public string Foot { get; set; } = "";
    public Level Level { get; set; }
    /// <summary>Texto de la etiqueta; vacío si no lleva.</summary>
    public string Badge { get; set; } = "";
    public bool Recommended { get; set; }
    public bool Restart { get; set; }
    /// <summary>Se hace una vez y el interruptor vuelve a su sitio, como una limpieza.</summary>
    public bool Once { get; set; }
    public bool On { get; set; }
    /// <summary>Se cambió desde FreedomISO y algo lo ha devuelto a como estaba: una actualización de Windows o su propio programa.</summary>
    public bool Lost { get; set; }
    /// <summary>Al encenderlo hay que preguntar si se ve bien, y deshacerlo si nadie contesta.</summary>
    public bool MustConfirm { get; set; }
    /// <summary>Por qué no se puede usar en este PC, o vacío.</summary>
    public string Blocked { get; set; } = "";
    /// <summary>De dónde sacar el icono, si lo tiene.</summary>
    public AppItem? App { get; set; }
}

public enum Outcome { Done, Skipped, Failed }

public sealed class SwitchResult
{
    public Outcome Outcome { get; }
    public string Message { get; }
    public SwitchResult(Outcome outcome, string message) { Outcome = outcome; Message = message; }
}

public interface ISwitchSource
{
    Task<List<SwitchItem>> LoadAsync();
    /// <summary>Lo que hay que hacer antes de tocar nada. Devuelve un aviso, o vacío.</summary>
    Task<string> PrepareAsync(IProgress<Step> progress);
    Task<SwitchResult> SetAsync(SwitchItem item, bool on);
    /// <summary>Datos del PC, en líneas "DATO, clave, valor": los usan los consejos y el antes y después.</summary>
    Task<List<string>> FactsAsync();
    /// <summary>Algo que se ha arreglado al cargar y pide reiniciar, o vacío.</summary>
    string Notice { get; }
}
