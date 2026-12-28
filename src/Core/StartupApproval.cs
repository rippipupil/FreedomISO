using System;
using System.Linq;

namespace FreedomISO.Core;

/// <summary>Cómo apunta Windows si un programa puede arrancar solo: lo mismo que hace el Administrador de tareas.</summary>
public static class StartupApproval
{
    /// <summary>Sin apunte, arranca. Con apunte, el primer byte manda: par arranca, impar no.</summary>
    public static bool IsOn(byte[]? value) => value == null || value.Length == 0 || (value[0] & 1) == 0;

    public static byte[] Write(bool on, DateTime now)
    {
        var value = new byte[12];
        value[0] = (byte)(on ? 2 : 3);
        if (!on) BitConverter.GetBytes(now.ToFileTimeUtc()).CopyTo(value, 4);
        return value;
    }

    static readonly string[] Expendable =
    {
        "OneDrive", "Teams", "MicrosoftEdge", "msedge", "Copilot", "Skype", "Spotify", "Discord", "Steam", "EpicGames", "EADM", "EADesktop", "Ubisoft", "Uplay", "GogGalaxy",
        "Battle.net", "RiotClient", "Opera", "GoogleChrome", "chrome.exe", "Brave", "Adobe", "AcroTray", "CCleaner", "uTorrent", "BitTorrent", "Zoom", "Slack", "WhatsApp", "Telegram",
        "iTunesHelper", "Java Update", "jusched", "Dropbox", "GoogleDrive", "Phone Link", "YourPhone", "CrossDevice", "Cortana", "Lively", "Wallpaper",
    };

    static readonly string[] Careful =
    {
        "SecurityHealth", "Defender", "Antivirus", "Avast", "AVG", "Bitdefender", "Kaspersky", "ESET", "Malwarebytes", "Norton", "Realtek", "RtkAud", "RtHD", "Synaptics", "SynTP", "ELAN",
        "ETDCtrl", "Audio", "Touchpad", "NVIDIA", "AMD", "Radeon", "Intel",
    };

    public static (Verdict Verdict, string Note) Judge(params string[] texts)
    {
        bool Any(string[] names) => names.Any(n => texts.Any(t => t.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0));
        if (Any(new[] { "SecurityHealth" })) return (Verdict.Careful, "Es el aviso de Seguridad de Windows. Mejor dejarlo");
        if (Any(Expendable)) return (Verdict.Expendable, "Puedes abrirlo tú cuando lo necesites");
        return Any(Careful) ? (Verdict.Careful, "Parte de tu antivirus o de tu hardware. Apágalo solo si sabes qué hace") : (Verdict.None, "");
    }
}
