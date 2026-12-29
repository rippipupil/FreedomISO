using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace FreedomISO.Core;

/// <summary>Qué servicios y tareas de otras marcas se pueden apagar en Arranque, y qué decir de cada uno.</summary>
public static class BackgroundRules
{
    /// <summary>Antivirus y antitrampas: se defienden solos, y sin ellos el PC queda expuesto o el juego no abre.</summary>
    static readonly string[] Untouchable =
    {
        "Antivirus", "Anti-Virus", "Avast", "AVG Technologies", "Avira", "Bitdefender", "Kaspersky", "ESET", "Malwarebytes", "Norton", "Symantec", "McAfee", "Sophos", "Trend Micro", "F-Secure", "WithSecure",
        "Panda Security", "G DATA", "Webroot", "CrowdStrike", "SentinelOne", "Gen Digital", "Vanguard", "EasyAntiCheat", "Easy Anti-Cheat", "BattlEye", "FACEIT", "PunkBuster", "Ricochet", "nProtect", "Xigncode",
        "FreedomISO",
    };

    /// <summary>Los apaga del todo el ajuste «Sin telemetría de HP, Intel y NVIDIA»: aquí se pisarían.</summary>
    static readonly string[] Tuned = { "HpTouchpointAnalyticsService", "SystemUsageReportSvc_QUEENCREEK", "ESRV_SVC_QUEENCREEK", "NvTelemetryContainer" };

    static readonly string[] Expendable = { "Adobe Genuine", "AGSService", "AGMService", "SupportAssist", "FrameView", "Origin Web Helper", "Bonjour", "Wondershare", "CCleaner" };

    static readonly string[] Hardware =
    {
        "Razer", "Corsair", "Logi", "Logitech", "SteelSeries", "ASUS", "Armoury", "ROG", "Micro-Star", "MSI", "GIGABYTE", "AORUS", "ASRock", "NZXT", "HyperX", "Turtle Beach", "ROCCAT", "Alienware", "Dell", "HP", "Hewlett", "OMEN",
        "Lenovo", "Acer", "Samsung", "Wacom", "Elgato", "Nahimic", "A-Volute", "Realtek", "Dolby", "DTS", "Intel", "Advanced Micro", "AMD", "NVIDIA", "Killer", "Rivet", "Synaptics", "ELAN", "Fan Control", "SignalRGB",
        "Epson", "Canon", "Brother",
    };

    static readonly string[] Needed = { "VPN", "WireGuard", "Tailscale", "ZeroTier", "Mullvad", "Proton", "Cloudflare", "Docker", "VMware", "VirtualBox", "Acronis", "Macrium", "Veeam", "Backup", "Apple Mobile Device", "MySQL", "PostgreSQL", "SQL Server" };

    /// <summary>La marca como palabra suelta o pegada a otra con mayúscula ("LogiOptions"), pero no dentro de otra: "ESET" no está en "Preset".</summary>
    static bool Brand(string[] names, string[] texts) => names.Any(n => texts.Any(t => Regex.IsMatch(t, "(?<![A-Za-z])(?i:" + Regex.Escape(n) + ")(?![a-z])")));
    static bool Any(string[] names, string[] texts) => names.Any(n => texts.Any(t => t.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0));

    /// <param name="company">La empresa que firma el archivo en sus propiedades, o vacío.</param>
    /// <param name="windows">La carpeta de Windows: lo que cuelga de ella son piezas del sistema y drivers.</param>
    public static bool Offer(string name, string title, string file, string company, string windows) =>
        file.Length > 0 && !file.StartsWith(windows.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)
        && !company.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) && !Tuned.Contains(name, StringComparer.OrdinalIgnoreCase)
        && !Brand(Untouchable, new[] { name, title, file, company });

    public static (Verdict Verdict, string Note) Judge(string name, string title, string file, string company)
    {
        var texts = new[] { name, title, company, Path.GetFileName(file.Replace('\\', '/')) };
        if (Regex.IsMatch(name + " " + title, @"updat|upgrade|AdobeARM", RegexOptions.IgnoreCase)) return (Verdict.Expendable, "Busca versiones nuevas de su programa. Casi todos lo hacen también al abrirlos");
        if (Brand(Expendable, texts)) return (Verdict.Expendable, "Casi nadie lo necesita encendido todo el día");
        if (Any(Needed, texts)) return (Verdict.Careful, "Su programa lo necesita. Apágalo solo si no lo usas a diario");
        if (Brand(Hardware, texts)) return (Verdict.Careful, "Acompaña a tu hardware: luces, perfiles, teclas o ventiladores pueden dejar de ir");
        return (Verdict.None, (company.Length > 0 ? $"De {company.TrimEnd('.')}. " : "") + "Si su programa falla, vuelve a encenderlo");
    }

    /// <summary>Una tarea programada que se abre al encender el PC o al entrar en la sesión. Las demás dan null.</summary>
    public static (bool On, string Command)? Task(string xml)
    {
        XElement root;
        try { root = XDocument.Parse(xml.TrimStart('\uFEFF')).Root!; }
        catch (XmlException) { return null; }
        var ns = root.Name.Namespace;
        bool Enabled(XElement? e) => !string.Equals(e?.Element(ns + "Enabled")?.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase);
        var starts = root.Element(ns + "Triggers")?.Elements().Any(t => t.Name.LocalName is "LogonTrigger" or "BootTrigger" && Enabled(t)) == true;
        var command = root.Element(ns + "Actions")?.Element(ns + "Exec")?.Element(ns + "Command")?.Value.Trim().Trim('"');
        return starts && !string.IsNullOrEmpty(command) ? (Enabled(root.Element(ns + "Settings")), command!) : null;
    }

    /// <summary>Cómo arrancaba un servicio, para guardarlo: "2,1" es automático retrasado.</summary>
    public static bool WasDelayed(string? saved) => saved == "2,1";

    /// <summary>El pie de la tarjeta: de qué tipo es y cuánta RAM ocupa ahora mismo.</summary>
    public static string Foot(string kind, long bytes) => bytes >= 1L << 20 ? $"{kind} · {Format.Size(bytes)}" : kind;
}
