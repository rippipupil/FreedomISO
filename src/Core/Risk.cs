namespace FreedomISO.Core;

/// <summary>El riesgo de cada ajuste, con las mismas palabras en la tarjeta y antes de aplicar.</summary>
public static class Risk
{
    public const string Minimal = "Riesgo mínimo", Low = "Riesgo bajo", Medium = "Riesgo medio", High = "Riesgo alto";

    /// <summary>Mínimo: no se pierde nada. Bajo: se pierde una comodidad. Medio: algo puede dejar de funcionar. Alto: menos seguridad o estabilidad.</summary>
    public static string Of(Level level, string cost) => level switch
    {
        Level.Extreme => High,
        Level.Careful => Medium,
        _ => cost.Length > 0 ? Low : Minimal,
    };

    /// <summary>La línea que se enseña antes de aplicar.</summary>
    public static string Explain(SwitchItem item) => Of(item.Level, item.Cost) + "." + (item.Cost.Length > 0 ? " A cambio: " + item.Cost + "." : "") + (item.Once ? " No se puede deshacer." : "");
}
