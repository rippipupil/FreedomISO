namespace FreedomISO.Core;

/// <summary>Explica los errores de Windows al quitar una app. El código va siempre, para poder buscarlo.</summary>
public static class StoreError
{
    public static RemoveResult Explain(int code, string? windowsText = null)
    {
        var hex = $"0x{code:X8}";
        return unchecked((uint)code) switch
        {
            0x80073CFA or 0x80070032 => RemoveResult.Fail($"Windows 11 la protege ({hex})"),
            0x80070005 => RemoveResult.Fail($"Windows ha denegado el permiso ({hex})"),
            0x80073D02 => RemoveResult.Fail($"Está en uso. Ciérrala y prueba otra vez ({hex})"),
            0 => RemoveResult.Fail("Windows dice que la quitó, pero sigue instalada"),
            _ => RemoveResult.Fail(string.IsNullOrWhiteSpace(windowsText) ? $"No se pudo quitar ({hex})" : $"{hex}: {windowsText!.Trim()}"),
        };
    }
}
