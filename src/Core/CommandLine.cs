using System;
using System.IO;
using System.Text.RegularExpressions;

namespace FreedomISO.Core;

/// <summary>Un desinstalador listo para ejecutar, sacado del texto que cada programa deja en el registro.</summary>
public sealed class CommandLine
{
    public string File { get; }
    public string Arguments { get; }

    public CommandLine(string file, string arguments) { File = file; Arguments = arguments; }

    static readonly Regex Guid = new(@"\{[0-9A-F]{8}(-[0-9A-F]{4}){3}-[0-9A-F]{12}\}", RegexOptions.IgnoreCase);

    public static string? ProductCode(string text)
    {
        var match = Guid.Match(text);
        return match.Success ? match.Value : null;
    }

    /// <summary>
    /// Muchos MSI registran "/I{código}", que abre "modificar o reparar" en vez de desinstalar:
    /// por eso todo MSI se convierte en /X.
    /// </summary>
    public static CommandLine ForMsi(string productCode) => new("msiexec.exe", $"/x {productCode} /passive /norestart");

    public static CommandLine ForMsiQuiet(string productCode) => new("msiexec.exe", $"/x {productCode} /qn /norestart");

    /// <summary>
    /// Copilot, Chrome, Brave y demás hijos de Chromium usan el mismo setup.exe: sin --force-uninstall
    /// abre una ventana de confirmación y, si el navegador está abierto, se rinde.
    /// </summary>
    public CommandLine? ForceChromium() =>
        File.EndsWith(@"\Installer\setup.exe", StringComparison.OrdinalIgnoreCase) && Arguments.Contains("--uninstall") && !Arguments.Contains("--force-uninstall")
            ? new CommandLine(File, Arguments + " --force-uninstall") : null;

    public override string ToString() => $"\"{File}\" {Arguments}";

    /// <param name="exists">Comprueba si un archivo existe; se necesita para rutas con espacios y sin comillas.</param>
    public static CommandLine? Parse(string? raw, Func<string, bool> exists)
    {
        var text = Environment.ExpandEnvironmentVariables(raw ?? "").Trim();
        if (text.Length == 0) return null;

        if (Regex.IsMatch(text, @"^""?([^""]*\\)?msiexec(\.exe)?""?\s", RegexOptions.IgnoreCase))
        {
            var code = ProductCode(text);
            if (code != null) return ForMsi(code);
        }

        if (text[0] == '"')
        {
            var close = text.IndexOf('"', 1);
            if (close <= 1) return null;
            return new CommandLine(text.Substring(1, close - 1), text.Substring(close + 1).Trim());
        }

        // Sin comillas: "C:\Program Files\X\quitar.exe /S". Gana el primer corte que sea un archivo real.
        for (var space = text.IndexOf(' '); space > 0; space = text.IndexOf(' ', space + 1))
        {
            var file = text.Substring(0, space);
            if (exists(file)) return new CommandLine(file, text.Substring(space + 1).Trim());
        }
        if (exists(text)) return new CommandLine(text, "");

        var exe = Regex.Match(text, @"^(.+?\.exe)(\s+(.*))?$", RegexOptions.IgnoreCase);
        return exe.Success ? new CommandLine(exe.Groups[1].Value, exe.Groups[3].Value.Trim()) : null;
    }
}
