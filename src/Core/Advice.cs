using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace FreedomISO.Core;

/// <summary>Lo que frena al PC y ningún programa puede arreglar solo: hay que entrar en la BIOS, cambiar una pieza o actualizar.</summary>
public sealed class Advice
{
    public string Title { get; }
    public string Detail { get; }
    /// <summary>Se arregla desde Windows Update.</summary>
    public bool Update { get; }
    Advice(string title, string detail, bool update = false) { Title = title; Detail = detail; Update = update; }

    /// <summary>La primera compilación de Windows 11 26H2.</summary>
    const int Build26H2 = 26300;
    /// <summary>La revisión de 26H2 desde la que Microsoft da por hechas sus mejoras de memoria.</summary>
    const int LeanRevision = 9818;

    /// <summary>El microcódigo con el que Intel corrigió el voltaje de los Core de 13.ª y 14.ª generación de sobremesa.</summary>
    const long SafeMicrocode = 0x12B;

    static readonly HashSet<string> OfWindows = new(StringComparer.OrdinalIgnoreCase)
    {
        "_Total", "Idle", "System", "Secure System", "Registry", "Memory Compression", "svchost", "dwm", "explorer", "csrss", "lsass", "wininit", "winlogon", "services", "smss", "fontdrvhost", "sihost",
        "MsMpEng", "WmiPrvSE", "powershell", "conhost", "audiodg", "RuntimeBroker", "SearchIndexer", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "TrustedInstaller", "TiWorker", "FreedomISO",
    };
    static readonly Dictionary<string, string> Friendly = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = "Chrome", ["msedge"] = "Edge", ["firefox"] = "Firefox", ["brave"] = "Brave", ["opera"] = "Opera", ["ms-teams"] = "Teams", ["olk"] = "Outlook", ["steamwebhelper"] = "Steam",
        ["msedgewebview2"] = "el navegador interno de otras apps (WebView2)", ["vmmem"] = "máquinas virtuales", ["vmmemWSL"] = "Linux en Windows (WSL o Docker)",
    };

    /// <summary>Programas que se esconden junto al reloj al cerrarlos, y dónde se quita.</summary>
    static readonly Dictionary<string, string> ClosesFrom = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ms-teams"] = "Teams, en General", ["EpicGamesLauncher"] = "Epic Games, en su configuración general", ["Spotify"] = "Spotify, en el comportamiento de la ventana",
    };

    /// <summary>Programas de luces RGB. Solo SignalRGB y Gigabyte tienen tirones medidos por alguien; con los demás se aconseja probar.</summary>
    static readonly Dictionary<string, string> Lights = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SignalRgb"] = "SignalRGB", ["GCC"] = "Gigabyte Control Center", ["iCUE"] = "iCUE", ["LightingService"] = "ASUS Aura", ["ArmouryCrate"] = "Armoury Crate", ["ArmouryCrate.Service"] = "Armoury Crate", ["OpenRGB"] = "OpenRGB",
    };

    static long Number(string text) => long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;
    static List<string[]> Parts(IEnumerable<string> facts, int count) => facts.Select(f => f.Split('~')).Where(p => p.Length == count).ToList();
    static string Seconds(double ms) => (ms / 1000).ToString("0.#", CultureInfo.GetCultureInfo("es-ES")) + " s";
    static string List(IEnumerable<string> items)
    {
        var all = items.ToList();
        return all.Count < 2 ? string.Concat(all) : string.Join(", ", all.Take(all.Count - 1)) + " y " + all[all.Count - 1];
    }

    /// <param name="output">Líneas "DATO, clave, valor" de <see cref="TweakScript.Facts"/>.</param>
    public static List<Advice> From(IEnumerable<string> output)
    {
        var facts = output.Select(l => l.Split('\t')).Where(p => p.Length == 3 && p[0] == "DATO").ToLookup(p => p[1], p => p[2]);
        var advice = new List<Advice>();

        var failing = Parts(facts["salud"], 2).Where(d => d[1] is "Warning" or "Unhealthy").Select(d => d[0].Trim()).ToList();
        if (failing.Count > 0)
            advice.Add(new Advice("Haz una copia de tus archivos hoy", $"Windows dice que está fallando: {List(failing)}. Un disco así va lento y puede dejar de funcionar sin más aviso. Después, cámbialo"));

        // Un reintento suelto le pasa a cualquiera: cuenta si se repite en días distintos.
        else if (facts["reintento"].Distinct().Count() > 1)
            advice.Add(new Advice("Un disco se queda sin contestar", $"Windows lo ha apuntado en {facts["reintento"].Distinct().Count()} días distintos del último mes. Mientras pasa, el PC se congela unos segundos. Haz una copia de tus archivos, revisa que el disco esté bien enchufado y actualiza su firmware. Si es SATA, prueba también «Disco SATA sin adormecerse» en Optimizar"));

        var errors = Parts(facts["fallo"], 2);
        if (errors.Any(e => e[1] == "18") || errors.Select(e => e[0]).Distinct().Count() > 1)
            advice.Add(new Advice("Tu procesador o tu RAM están dando errores", "Windows los ha apuntado este mes, y acaban en tirones, cierres o pantallas azules. Si usas XMP, EXPO, overclock o undervolt, quítalo unos días para probar. Después, actualiza la BIOS"));

        if (Parts(facts["procesador"], 3).Any(c => Regex.IsMatch(c[0], @"\bi[579]-1[34]\d{3}(K|KF|KS|F)?(\s|$)") && c[1].Contains("Model 183 ") && Number(c[2]) is > 0 and < SafeMicrocode))
            advice.Add(new Advice("Actualiza la BIOS cuanto antes", "Tu procesador Intel es de los que pueden estropearse por un fallo de voltaje, y el tuyo aún no tiene el arreglo. Baja la BIOS nueva de la web de tu placa base o de la marca del PC"));

        if (int.TryParse(facts["version"].FirstOrDefault(), out var build) && build is >= 22000 and < Build26H2)
            advice.Add(new Advice("Pásate a Windows 11 26H2", "Tienes una versión anterior. La 26H2 gestiona mejor la memoria: en varias pruebas usa entre 1 y 2 GB menos recién encendido, aunque no en todos los PC. Es gratis", true));
        else if (build == Build26H2 && Number(facts["revision"].FirstOrDefault() ?? "") is > 0 and < LeanRevision)
            advice.Add(new Advice("Pon Windows al día", "Te faltan las mejoras de finales de 2026: Defender y OneDrive gastan menos memoria, y se arregló un fallo del ratón que daba tirones en algunos juegos. Actualiza también Edge, Office y Teams si los usas", true));

        var cards = Parts(facts["grafica"], 3).Select(c => (Name: c[0], Screen: Number(c[1]) > 0, Inf: c[2],
            Strong: Regex.IsMatch(c[0], @"NVIDIA|GeForce|Radeon.* RX|Arc.* [AB]\d{3}", RegexOptions.IgnoreCase), Weak: Regex.IsMatch(c[0], "Intel|AMD|Radeon", RegexOptions.IgnoreCase))).ToList();
        if (cards.Any(c => c.Inf.Equals("display.inf", StringComparison.OrdinalIgnoreCase)))
            advice.Add(new Advice("Instala el driver de tu gráfica", "Windows está usando uno de emergencia, sin aceleración: todo va a tirones y los juegos no funcionan. Bájalo de la web de NVIDIA, AMD o Intel"));
        // En un portátil es normal que la pantalla cuelgue de la gráfica integrada.
        else if (!facts["bateria"].Any() && cards.FirstOrDefault(c => c.Strong && !c.Screen) is { Name: { } strong } && cards.Any(c => c.Weak && !c.Strong && c.Screen) && !cards.Any(c => c.Strong && c.Screen))
            advice.Add(new Advice("Cambia de sitio el cable del monitor", $"Está enchufado a la placa base y no a tu gráfica ({strong}). Ponlo en las salidas de la gráfica, más abajo por detrás del PC: los juegos pueden ir mucho mejor"));

        else if (Parts(facts["driver"], 2).Where(d => cards.Any(c => c.Strong && c.Name == d[0])).Select(d => Number(d[1])).DefaultIfEmpty().Min() is > 365 and var age)
            advice.Add(new Advice("Mira si hay driver nuevo de tu gráfica", $"El que tienes es de hace {age / 30} meses. Los nuevos traen mejoras para juegos recientes y arreglan tirones. Bájalo de la web de NVIDIA, AMD o Intel"));

        var guards = facts["antivirus"].Where(a => a.Trim().Length > 0 && a.IndexOf("Defender", StringComparison.OrdinalIgnoreCase) < 0).Distinct().ToList();
        if (guards.Count > 1)
            advice.Add(new Advice("Quédate con un solo antivirus", $"Tienes activos {List(guards)}. Cada uno revisa cada archivo que abres, y se estorban. Quita los que sobren en Programas"));

        if (facts["paginacion"].Any())
            advice.Add(new Advice("Vuelve a encender la memoria virtual", "Está quitada, y cuando la RAM se llena los programas se cierran de golpe. Busca «Ajustar la apariencia y rendimiento de Windows» > Opciones avanzadas > Memoria virtual > Cambiar, y marca que Windows la administre"));

        if (Number(facts["libre"].FirstOrDefault() ?? "") is > 0 and < 15L << 30 and var free)
            advice.Add(new Advice("Haz sitio en el disco de Windows", $"Quedan {Format.Size(free)}. Con tan poco fallan las actualizaciones y Windows se queda sin sitio cuando la RAM se llena. Empieza por las limpiezas del sector Disco"));

        if (Number(facts["dias"].FirstOrDefault() ?? "") is >= 7 and var days)
            advice.Add(new Advice("Reinicia el PC", $"Lleva {days} días sin empezar de cero, y algunos programas se van quedando con memoria. Usa «Reiniciar»: con el inicio rápido, «Apagar» no lo limpia todo"));

        var late = Parts(facts["lento"], 3).Where(l => l[0].Length > 0 && !l[2].StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)).GroupBy(l => l[0])
            .Select(g => (Name: g.Key, Times: g.Count(), Ms: g.Average(l => (double)Number(l[1])))).Where(l => l.Times > 1 && l.Ms >= 1000).OrderByDescending(l => l.Ms).Take(3).ToList();
        if (late.Count > 0)
            advice.Add(new Advice("Esto retrasa tu arranque", $"Windows ha apuntado que tardan más de lo normal: {List(late.Select(l => $"{l.Name} ({Seconds(l.Ms)} de más)"))}. Si no los necesitas al encender, apágalos en Arranque o quítalos en Programas"));

        var hungry = Parts(facts["uso"], 2).Where(u => !OfWindows.Contains(u[0])).Select(u => (Name: Friendly.TryGetValue(u[0], out var name) ? name : u[0], Bytes: Number(u[1])))
            .Where(u => u.Bytes >= 500L << 20).OrderByDescending(u => u.Bytes).Take(3).ToList();
        if (hungry.Count > 0)
            advice.Add(new Advice("Lo que más RAM usa ahora", $"{List(hungry.Select(u => $"{u.Name} ({Format.Size(u.Bytes)})"))}. Ciérralo cuando no lo uses y, si se abre con el PC, apágalo en Arranque"));

        var hidden = Parts(facts["uso"], 2).Where(u => ClosesFrom.ContainsKey(u[0]) && Number(u[1]) >= 100L << 20).OrderByDescending(u => Number(u[1])).ToList();
        if (hidden.Count > 0)
            advice.Add(new Advice("Se quedan abiertos al cerrar su ventana", $"Al pulsar la X se esconden junto al reloj y siguen gastando RAM. Se quita en los ajustes de cada uno: {List(hidden.Select(u => ClosesFrom[u[0]]))}"));

        if (Parts(facts["uso"], 2).FirstOrDefault(u => u[0].Equals("vmmemWSL", StringComparison.OrdinalIgnoreCase)) is { } linux && Number(linux[1]) >= 2L << 30)
            advice.Add(new Advice("Ponle un tope a Linux en Windows", $"Ahora ocupa {Format.Size(Number(linux[1]))}, y si no dices nada puede llegar a la mitad de tu RAM. Abre «WSL Settings» desde Inicio y baja la memoria. Si usas Docker, también cuenta"));

        var lights = Parts(facts["uso"], 2).Where(u => Lights.ContainsKey(u[0])).Select(u => Lights[u[0]]).Distinct().ToList();
        if (lights.Count > 0)
            advice.Add(new Advice("Si notas tirones al jugar, prueba sin luces", $"Tienes abierto {List(lights)}. Se han visto microtirones con SignalRGB y con las luces animadas de Gigabyte. Ciérralo o pon un color fijo, juega un rato y compara"));

        if (facts["disco"].Contains("HDD"))
            advice.Add(new Advice("Pasa Windows a un SSD", "Lo tienes en un disco duro mecánico. Es el cambio que más se nota en todo el PC, por encima de cualquier ajuste"));
        // En un disco mecánico el cifrado no se nota, y los procesadores más nuevos lo hacen por hardware.
        else if (facts["cifrado"].Any(c => c.StartsWith("FullyEncrypted~") && c.IndexOf("Hardware", StringComparison.OrdinalIgnoreCase) < 0))
            advice.Add(new Advice("Tu disco está cifrado", "Protege tus archivos si te roban el PC, pero puede frenar un SSD rápido: en una prueba, hasta un 45 %. Si tu PC no sale de casa, puedes quitarlo en Configuración > Privacidad y seguridad > Cifrado de dispositivo"));

        // capacidad ~ velocidad que admite ~ velocidad a la que va ~ formato (8: PC de sobremesa, 12: portátil; el resto va soldada)
        var modules = facts["ram"].Select(r => r.Split('~').Select(n => long.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0).ToArray()).Where(m => m.Length == 4 && m[0] > 0).ToList();
        var slow = modules.FirstOrDefault(m => m[2] > 0 && m[2] < m[1] * 0.95);
        if (slow != null)
            advice.Add(new Advice("Sube la velocidad de tu RAM", $"Va a {slow[2]} y admite {slow[1]}. Se activa en la BIOS con la opción XMP o EXPO. En juegos puede dar desde nada hasta casi un 20 % más de fps"));
        // Con la RAM soldada no hay nada que añadir.
        if (modules.Count > 0 && modules.Sum(m => m[0]) <= 8L << 30 && modules.Any(m => m[3] is 8 or 12))
            advice.Add(new Advice("Pon más RAM", $"Tienes {Format.Size(modules.Sum(m => m[0]))}, y es lo que más limita a este PC. En una prueba con Borderlands 4, los peores momentos pasaron de 15 a 59 fps al subir de 8 a 16 GB" + (modules.Count == 1 ? ". Lo mejor es añadir un módulo igual al que tienes" : "")));
        else if (modules.Count == 1 && modules[0][3] is 8 or 12)
            advice.Add(new Advice("Pon un segundo módulo de RAM", "Solo tienes uno, y con dos iguales trabajan a la vez. En algunos juegos los tirones bajan mucho; en otros no cambia nada"));

        if (facts["barra"].FirstOrDefault() == "256" && !facts["bateria"].Any() && cards.Any(c => Regex.IsMatch(c.Name, @"RTX [3-9]0\d0")))
            advice.Add(new Advice("Activa Resizable BAR", "Tu gráfica lo admite y está apagado. Según el juego da desde nada hasta un 10 % más de fps. Se enciende en la BIOS, como «Resizable BAR» o «Above 4G Decoding». Si un juego va peor, vuelve a quitarlo"));

        if (facts["cable"].Any(c => c == "100000000"))
            advice.Add(new Advice("Revisa el cable de red", "Tu conexión por cable va a 100 Mbps cuando casi todas llegan a 1.000. Suele ser un cable viejo o dañado, o la boca del router"));

        if (Number(facts["wifi"].FirstOrDefault() ?? "") is > 0 and <= 100_000_000 and var wifi)
            advice.Add(new Advice("Tu Wi-Fi va lento", $"Ahora mismo conecta a {wifi / 1_000_000} Mbps, lo normal con mala señal o en la red de 2,4 GHz. Prueba la de 5 GHz de tu router, acércate o usa un cable: también bajan los cortes al jugar"));

        if (facts["nvidia"].Any())
            advice.Add(new Advice("Apaga los filtros de NVIDIA App", "En algunos juegos han llegado a quitar entre un 10 y un 15 % de fps. Están en Ajustes > Funciones > Superposición > Filtros de juego y modo Foto"));

        // Hace falta la app de Xbox. Con gráfica integrada no se ha probado.
        if (build >= 26100 && facts["xbox"].Any() && cards.Any(c => c.Strong))
            advice.Add(new Advice("Si juegas, prueba el modo Xbox", "Windows deja de cargar el escritorio mientras juegas. En una prueba liberó unos 600 MB de RAM; los fps mejoran en unos juegos y en otros no cambian. Está en Configuración > Juegos, si ya ha llegado a tu PC"));
        return advice;
    }
}
