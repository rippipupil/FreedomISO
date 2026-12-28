using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FreedomISO.Core;

public enum AppKind { Store, Desktop }

public enum Verdict { None, Expendable, Careful }

/// <summary>Un programa que el usuario puede quitar.</summary>
public sealed class AppItem
{
    /// <summary>Nombre completo del paquete (Store) o ruta de su clave de registro (Desktop).</summary>
    public string Id { get; set; } = "";
    /// <summary>Identidad de la app de Windows sin la versión: no cambia cuando se actualiza.</summary>
    public string Family { get; set; } = "";
    public string Package { get; set; } = "";
    public string Name { get; set; } = "";
    public string Publisher { get; set; } = "";
    public AppKind Kind { get; set; }
    public Verdict Verdict { get; set; }
    public string Note { get; set; } = "";
    public long? SizeBytes { get; set; }
    /// <summary>Ruta de una imagen, o "archivo.exe,índice" en los programas clásicos.</summary>
    public string? Icon { get; set; }
    /// <summary>Color de fondo que la app declara para su icono, si lo necesita.</summary>
    public string? IconPlate { get; set; }
    public string? InstallPath { get; set; }
    public CommandLine? Uninstaller { get; set; }
    /// <summary>La misma desinstalación sin ventanas ni preguntas, si el programa la ofrece.</summary>
    public CommandLine? QuietUninstaller { get; set; }
}

public sealed class RemoveResult
{
    public bool Removed { get; private set; }
    public string Message { get; private set; } = "";
    public static RemoveResult Ok(string message = "Quitado") => new() { Removed = true, Message = message };
    public static RemoveResult Fail(string message) => new() { Message = message };
}

/// <summary>Por dónde va: lo que se lee en la tarjeta y, si se sabe, el porcentaje.</summary>
public sealed class Step
{
    public string Text { get; }
    public int? Percent { get; }
    public Step(string text, int? percent = null) { Text = text; Percent = percent; }
}

public interface IAppSource
{
    AppKind Kind { get; }
    List<AppItem> Load();
    Task<RemoveResult> RemoveAsync(AppItem app, IProgress<Step> progress, CancellationToken stopWaiting);
}
