using System;
using System.Collections.Generic;
using System.Linq;

namespace FreedomISO.Core;

/// <summary>
/// Lo que FreedomISO sabe de cada programa: si es prescindible, si hay que tener cuidado,
/// o si no debe enseñarse porque quitarlo estropea Windows 11.
/// </summary>
public static class Catalog
{
    const Verdict E = Verdict.Expendable, C = Verdict.Careful, N = Verdict.None;

    /// <summary>Apps de Windows, por el nombre de su paquete.</summary>
    static readonly Dictionary<string, (Verdict Verdict, string Name, string Note)> Store = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Clipchamp.Clipchamp"] = (E, "Clipchamp", "Editor de vídeo de Microsoft"),
        ["Microsoft.549981C3F5F10"] = (E, "Cortana", "Asistente antiguo, ya sin soporte"),
        ["Microsoft.BingNews"] = (E, "Noticias", "Titulares de MSN"),
        ["Microsoft.BingFinance"] = (E, "Dinero", "Bolsa y finanzas de MSN"),
        ["Microsoft.BingSports"] = (E, "Deportes", "Resultados de MSN"),
        ["Microsoft.StartExperiencesApp"] = (E, "Inicio de MSN", "Noticias dentro de los widgets"),
        ["Microsoft.Windows.Ai.Copilot.Provider"] = (E, "Copilot en Windows", "Parte de Copilot"),
        ["Microsoft.MSPaint"] = (E, "Paint 3D", "Retirada por Microsoft. No es el Paint normal"),
        ["Microsoft.Microsoft3DViewer"] = (E, "Visor 3D", "Abre modelos 3D"),
        ["Microsoft.Print3D"] = (E, "Print 3D", "Impresión 3D"),
        ["Microsoft.Office.OneNote"] = (E, "OneNote para Windows 10", "Versión antigua, sin soporte"),
        ["Microsoft.MicrosoftJournal"] = (E, "Microsoft Journal", "Notas a mano con lápiz"),
        ["Microsoft.OneConnect"] = (E, "Planes móviles", "Venta de datos para portátiles con SIM"),
        ["Microsoft.BingWeather"] = (E, "El tiempo", "Previsión de MSN"),
        ["Microsoft.BingSearch"] = (E, "Bing en la búsqueda", "Resultados web dentro del menú Inicio"),
        ["Microsoft.Copilot"] = (E, "Copilot", "Asistente de IA de Microsoft"),
        ["Microsoft.Edge.GameAssist"] = (E, "Edge Game Assist", "Navegador superpuesto para juegos"),
        ["Microsoft.GamingApp"] = (E, "Xbox", "Tienda y biblioteca de Xbox. Hace falta para Game Pass"),
        ["Microsoft.GetHelp"] = (E, "Obtener ayuda", "Asistencia de Microsoft. Algunos solucionadores de problemas la usan"),
        ["Microsoft.Getstarted"] = (E, "Consejos", "Trucos y novedades de Windows"),
        ["Microsoft.MicrosoftOfficeHub"] = (E, "Microsoft 365 Copilot", "Acceso a Office. No quita Word ni Excel"),
        ["Microsoft.MicrosoftSolitaireCollection"] = (E, "Solitaire Collection", "Juegos de cartas con anuncios"),
        ["Microsoft.MicrosoftStickyNotes"] = (N, "Notas rápidas", "Notas adhesivas. Guarda las tuyas antes de quitarla"),
        ["Microsoft.MixedReality.Portal"] = (E, "Portal de realidad mixta", "Para visores que ya no tienen soporte"),
        ["Microsoft.OutlookForWindows"] = (E, "Outlook (nuevo)", "Correo y calendario. No quita el Outlook de Office"),
        ["Microsoft.Paint"] = (N, "Paint", "Dibujo y recorte de imágenes"),
        ["Microsoft.People"] = (E, "Contactos", "Agenda antigua de Windows"),
        ["Microsoft.PowerAutomateDesktop"] = (E, "Power Automate", "Automatización de tareas"),
        ["Microsoft.ScreenSketch"] = (C, "Herramienta Recortes", "Sin ella no funcionan las capturas con Win + Mayús + S"),
        ["Microsoft.SkypeApp"] = (E, "Skype", "Servicio cerrado en 2025"),
        ["Microsoft.Todos"] = (E, "Microsoft To Do", "Listas de tareas"),
        ["Microsoft.Whiteboard"] = (E, "Microsoft Whiteboard", "Pizarra compartida"),
        ["Microsoft.Windows.DevHome"] = (E, "Dev Home", "Panel para programadores, retirado por Microsoft"),
        ["Microsoft.Windows.Photos"] = (N, "Fotos", "Abre tus imágenes. Ten otro visor antes de quitarla"),
        ["Microsoft.WindowsAlarms"] = (N, "Reloj", "Alarmas, temporizador y sesiones de concentración"),
        ["Microsoft.WindowsCalculator"] = (N, "Calculadora", "Calculadora y conversor de unidades"),
        ["Microsoft.WindowsCamera"] = (N, "Cámara", "Fotos y vídeo con la webcam"),
        ["microsoft.windowscommunicationsapps"] = (E, "Correo y Calendario", "Sustituida por Outlook, ya no funciona"),
        ["Microsoft.WindowsFeedbackHub"] = (E, "Centro de opiniones", "Envía comentarios a Microsoft"),
        ["Microsoft.WindowsMaps"] = (E, "Mapas", "Retirada por Microsoft"),
        ["Microsoft.WindowsNotepad"] = (N, "Bloc de notas", "Abre archivos de texto"),
        ["Microsoft.WindowsSoundRecorder"] = (N, "Grabadora de sonido", "Graba con el micrófono"),
        ["Microsoft.WindowsTerminal"] = (C, "Terminal", "Es la consola de Windows 11. Mejor conservarla"),
        ["Microsoft.Xbox.TCUI"] = (C, "Xbox (ventanas en juegos)", "Algunos juegos la usan para invitaciones"),
        ["Microsoft.XboxGamingOverlay"] = (E, "Xbox Game Bar", "Barra de juegos con Win + G. Graba partidas"),
        ["Microsoft.XboxGameOverlay"] = (E, "Xbox Game Bar (complemento)", "Parte de la barra de juegos"),
        ["Microsoft.XboxSpeechToTextOverlay"] = (E, "Xbox voz a texto", "Subtítulos del chat de juegos"),
        ["Microsoft.XboxIdentityProvider"] = (C, "Inicio de sesión de Xbox", "Sin ella fallan Minecraft, Game Pass y otros juegos"),
        ["Microsoft.YourPhone"] = (E, "Enlace Móvil", "Conecta tu teléfono con el PC"),
        ["Microsoft.ZuneMusic"] = (N, "Reproductor multimedia", "Abre música y vídeo"),
        ["Microsoft.ZuneVideo"] = (E, "Películas y TV", "Su tienda de vídeo ya cerró"),
        ["MicrosoftCorporationII.MicrosoftFamily"] = (E, "Family Safety", "Control parental de Microsoft"),
        ["MicrosoftCorporationII.QuickAssist"] = (E, "Asistencia rápida", "Control remoto para dar soporte"),
        ["MicrosoftTeams"] = (E, "Teams (personal)", "Chat y videollamadas"),
        ["MSTeams"] = (E, "Microsoft Teams", "Chat y videollamadas. Consérvala si la usas para trabajar"),
        ["MicrosoftWindows.Client.WebExperience"] = (E, "Widgets", "Panel de noticias y tiempo de la barra de tareas"),
        ["MicrosoftWindows.CrossDevice"] = (E, "Host multidispositivo", "Parte de Enlace Móvil"),
    };

    /// <summary>Publicidad de terceros que suele venir instalada: basta con que el paquete contenga el texto.</summary>
    static readonly string[] SponsoredPackages =
    {
        "CandyCrush", "BubbleWitch", "FarmHeroes", "king.com", "TikTok", "Instagram", "Facebook", "LinkedInforWindows",
        "Disney", "AmazonVideo", "PrimeVideo", "Amazon.com.Amazon", "SpotifyAB", "Booking", "Duolingo", "McAfee", "Dropbox",
        "HiddenCity", "MarchofEmpires", "Asphalt8", "RoyalRevolt", "PicsArt", "ACGMediaPlayer", "ExpressVPN",
    };

    static readonly string[] CarefulPackages =
    {
        "NVIDIACorp", "RealtekSemiconductor", "AppUp.IntelGraphics", "AppUp.ThunderboltControl", "AdvancedMicroDevices",
        "DolbyLaboratories", "SynapticsIncorporated", "ELANMicroelectronics", "WavesAudio",
    };

    static readonly string[] ProtectedPackages =
    {
        "Microsoft.WindowsStore", "Microsoft.StorePurchaseApp", "Microsoft.DesktopAppInstaller", "Microsoft.SecHealthUI",
        "Microsoft.Windows.SecHealthUI", "Microsoft.MicrosoftEdge", "Microsoft.LanguageExperiencePack", "Microsoft.WindowsAppRuntime",
        "MicrosoftCorporationII.WinAppRuntime", "Microsoft.WinAppRuntime", "Microsoft.VCLibs", "Microsoft.NET.Native",
        "Microsoft.UI.Xaml", "Microsoft.Services.Store", "Microsoft.WidgetsPlatformRuntime", "Microsoft.ApplicationCompatibilityEnhancements",
    };

    static readonly string[] SponsoredDesktop =
    {
        "McAfee", "Norton 360", "Norton Security", "WebAdvisor", "WildTangent", "ExpressVPN", "Booking.com", "Dropbox Promotion",
        "Ask Toolbar", "Driver Booster", "Reimage", "PC Health Check",
    };

    static readonly string[] CarefulDesktop =
    {
        "NVIDIA", "AMD Software", "AMD Chipset", "Realtek", "Intel(R)", "Intel®", "Driver", "Controlador", "Chipset", "Synaptics",
        "Visual C++", ".NET ", "Windows Desktop Runtime", "Windows Software Development Kit",
    };

    static readonly string[] ProtectedDesktop = { "WebView2 Runtime", "Microsoft Edge Update", "Microsoft Update Health Tools" };

    static bool Contains(string text, string part) => text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

    public static bool IsKnownStore(string package) => Store.ContainsKey(package);

    /// <summary>Nombre de respaldo cuando Windows no sabe decir cómo se llama la app.</summary>
    public static string? StoreName(string package) => Store.TryGetValue(package, out var known) ? known.Name : null;

    public static bool IsProtectedStore(string package) =>
        ProtectedPackages.Any(p => package.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    public static (Verdict Verdict, string Note) ForStore(string package)
    {
        if (Store.TryGetValue(package, out var known)) return (known.Verdict, known.Note);
        if (CarefulPackages.Any(p => Contains(package, p))) return (C, "Controla parte de tu hardware. Quítala solo si sabes que no la usas");
        if (SponsoredPackages.Any(p => Contains(package, p))) return (E, "App de terceros que suele venir preinstalada");
        return (N, "");
    }

    public static bool IsProtectedDesktop(string name) => ProtectedDesktop.Any(p => Contains(name, p));

    public static (Verdict Verdict, string Note) ForDesktop(string name)
    {
        // Primero lo prescindible: "Driver Booster" no es un controlador, por mucho que lo diga su nombre.
        if (SponsoredDesktop.Any(p => Contains(name, p))) return (E, "Suele venir preinstalado o colarse con otros programas");
        if (Contains(name, "Microsoft 365 Copilot")) return ForStore("Microsoft.MicrosoftOfficeHub");
        if (name.Equals("Copilot", StringComparison.OrdinalIgnoreCase) || Contains(name, "Microsoft Copilot")) return (E, "Asistente de IA de Microsoft. Lleva un Edge completo dentro");
        if (Contains(name, "OneDrive")) return (N, "Copia tus archivos en la nube. Comprueba antes que los tienes en el PC");
        if (CarefulDesktop.Any(p => Contains(name, p))) return (C, "Controlador o componente que otros programas necesitan");
        return (N, "");
    }
}
