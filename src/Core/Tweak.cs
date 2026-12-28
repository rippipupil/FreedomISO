using Microsoft.Win32;

namespace FreedomISO.Core;

/// <summary>Un valor del registro que un ajuste cambia.</summary>
public sealed class RegistrySetting
{
    /// <summary>true: del usuario que tiene la sesión abierta. false: de todo el PC.</summary>
    public bool User { get; }
    public string Key { get; }
    public string Name { get; }
    public object Wanted { get; }
    /// <summary>Lo que trae Windows de fábrica, por si el ajuste ya estaba puesto y no hay copia del valor anterior. null: no existe.</summary>
    public object? Factory { get; }

    public RegistrySetting(bool user, string key, string name, object wanted, object? factory = null)
    {
        (User, Key, Name, Wanted, Factory) = (user, key, name, wanted, factory);
    }

    public string WantedText => Saved.Encode(Wanted, KindOf(Wanted));
    public string FactoryText => Factory == null ? Saved.Absent : Saved.Encode(Factory, KindOf(Factory));
    static RegistryValueKind KindOf(object value) => value switch { int => RegistryValueKind.DWord, string[] => RegistryValueKind.MultiString, _ => RegistryValueKind.String };
}

/// <summary>
/// Un cambio que no es solo un valor del registro. Lee devuelve 'si', 'no' o 'na' y, detrás, cómo estaba;
/// Quita recibe eso mismo en $antes (vacío si no hay copia).
/// </summary>
public sealed class ScriptSetting
{
    public string Read { get; }
    public string Apply { get; }
    public string Undo { get; }
    public ScriptSetting(string read, string apply, string undo) { Read = read; Apply = apply; Undo = undo; }

    public static ScriptSetting Service(string name) => new($"Servicio {name}", $"Apaga {name}", $"Restaura {name} $antes");
}

public sealed class Tweak
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Cost { get; set; } = "";
    public string Group { get; set; } = "";
    /// <summary>Cuánto se nota, sin adornos.</summary>
    public string Impact { get; set; } = "";
    public Level Level { get; set; }
    public bool Recommended { get; set; }
    public bool Restart { get; set; }
    /// <summary>Limpieza de una sola vez: no tiene estado que leer ni que deshacer.</summary>
    public bool Once { get; set; }
    /// <summary>El PowerShell de una limpieza. Vacío si la hace el programa.</summary>
    public string Clean { get; set; } = "";
    public RegistrySetting[] Registry { get; set; } = { };
    public ScriptSetting[] Scripts { get; set; } = { };
}
