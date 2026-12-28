using System.Collections.Generic;

namespace FreedomISO.Core;

/// <summary>
/// Los ajustes que ofrece FreedomISO. Regla para entrar: que haga algo de verdad (documentado o medido) y que se pueda deshacer.
/// Los trucos famosos que se quedaron fuera, y por qué, están en el README.
/// </summary>
public static class TweakCatalog
{
    public const string Ram = "RAM", Speed = "CPU y juegos", Network = "Red", Disk = "Disco";
    public static readonly string[] Groups = { Ram, Speed, Network, Disk };

    const string Policies = @"SOFTWARE\Policies\Microsoft\Windows\";
    const string Current = @"Software\Microsoft\Windows\CurrentVersion\";
    const string Much = "Se nota bastante", Some = "Se nota algo", Little = "Se nota poco", Depends = "Depende del PC";

    /// <summary>El único ajuste que no es registro ni PowerShell: lo hace <c>Screens</c>.</summary>
    public const string Screen = "pantalla";

    static RegistrySetting Pc(string key, string name, object wanted, object? factory = null) => new(false, key, name, wanted, factory);
    static RegistrySetting Me(string key, string name, object wanted, object? factory = null) => new(true, key, name, wanted, factory);

    /// <summary>
    /// Ajuste retirado: con las apps de la Store sin permiso de segundo plano, Recortes puede quedarse en el ratón cargando y no capturar.
    /// Al abrir FreedomISO se deshace en los PC donde se puso. Va en el orden de su copia: R0, R1.
    /// </summary>
    public const string QuietStoreApps = "apps-fondo";
    public static readonly RegistrySetting[] QuietStoreAppsRegistry =
    {
        Pc(Policies + "AppPrivacy", "LetAppsRunInBackground", 2),
        Pc(Policies + "AppPrivacy", "LetAppsRunInBackground_ForceAllowTheseApps", new[] { "Microsoft.ScreenSketch_8wekyb3d8bbwe" }),
    };

    public static readonly IReadOnlyList<Tweak> All = new[]
    {
        // ---- RAM ----
        new Tweak
        {
            Id = "navegadores", Group = Ram, Impact = Some, Recommended = true,
            Name = "Navegadores cerrados de verdad", Detail = "Edge y Chrome dejan de seguir en memoria cuando cierras su ventana.",
            Cost = "Tardan un poco más en abrirse y dirán que los «administra tu organización»",
            Registry = new[]
            {
                Pc(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0), Pc(@"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0),
                Pc(@"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled", 0),
            },
        },
        new Tweak
        {
            Id = "pestanas", Group = Ram, Impact = Some, Recommended = true,
            Name = "Pestañas que se duermen", Detail = "Edge y Chrome sueltan la memoria de las pestañas que llevas un rato sin mirar.",
            Cost = "En Chrome, al volver a una pestaña dormida se recarga. Los navegadores dirán que los «administra tu organización»",
            Registry = new[]
            {
                Pc(@"SOFTWARE\Policies\Microsoft\Edge", "SleepingTabsEnabled", 1), Pc(@"SOFTWARE\Policies\Microsoft\Edge", "SleepingTabsTimeout", 300),
                Pc(@"SOFTWARE\Policies\Google\Chrome", "HighEfficiencyModeEnabled", 1), Pc(@"SOFTWARE\Policies\Google\Chrome", "MemorySaverModeSavings", 1),
            },
        },
        new Tweak
        {
            Id = "widgets", Group = Ram, Impact = Some, Recommended = true, Restart = true,
            Name = "Sin widgets", Detail = "Apaga el panel de noticias y tiempo, que mantiene un navegador abierto por detrás.",
            Cost = "Desaparece el botón del tiempo de la barra de tareas",
            Registry = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0) },
        },
        new Tweak
        {
            Id = "busqueda-web", Group = Ram, Impact = Some, Recommended = true, Restart = true,
            Name = "Inicio sin resultados de internet", Detail = "El menú Inicio busca solo en tu PC, sin preguntar a Bing con cada letra.",
            Cost = "Inicio ya no encuentra páginas web",
            Registry = new[] { Me(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1), Me(Current + "Search", "BingSearchEnabled", 0) },
        },
        new Tweak
        {
            Id = "autoinstalar", Group = Ram, Impact = Little, Recommended = true,
            Name = "Que Windows no instale apps solo", Detail = "Corta las apps de regalo y las sugerencias: así lo que quitas no vuelve.",
            Registry = new[]
            {
                Pc(Policies + "CloudContent", "DisableWindowsConsumerFeatures", 1),
                Me(Current + "ContentDeliveryManager", "SilentInstalledAppsEnabled", 0, 1), Me(Current + "ContentDeliveryManager", "PreInstalledAppsEnabled", 0, 1),
                Me(Current + "ContentDeliveryManager", "OemPreInstalledAppsEnabled", 0, 1), Me(Current + "ContentDeliveryManager", "SubscribedContent-338388Enabled", 0, 1),
            },
        },
        new Tweak
        {
            Id = "telemetria", Group = Ram, Impact = Little, Recommended = true,
            Name = "Telemetría al mínimo", Detail = "Apaga el servicio que envía datos de uso a Microsoft y su análisis periódico del disco.",
            Cost = "Microsoft recibe menos datos para avisarte de incompatibilidades al cambiar de versión",
            Registry = new[] { Pc(Policies + "DataCollection", "AllowTelemetry", 1) },
            Scripts = new[]
            {
                ScriptSetting.Service("DiagTrack"),
                new ScriptSetting(
                    "$t = @(Tareas | Where-Object { $_.State -ne 'Disabled' }); if ($t.Count) { 'no' } else { 'si' }; @($t | ForEach-Object { $_.TaskName }) -join '|'",
                    "Tareas | Disable-ScheduledTask -ErrorAction Stop",
                    "Tareas | Where-Object { !$antes -or $_.TaskName -in $antes.Split('|') } | Enable-ScheduledTask -ErrorAction Stop"),
            },
        },
        new Tweak
        {
            Id = "explorador", Group = Ram, Impact = Little,
            Name = "Explorador sin precarga", Detail = "Windows deja de tener una ventana del Explorador abierta a escondidas. Son unos 35 MB.",
            Cost = "La primera ventana del Explorador puede tardar un pelín más",
            Registry = new[] { Me(Current + @"Explorer\Advanced", "ShouldPrelaunchFileExplorer", 0) },
        },
        new Tweak
        {
            Id = "tienda", Group = Ram, Impact = Depends,
            Name = "Instalador de la Store, a ratos", Detail = "Desde finales de 2025 arranca siempre con el PC. Así vuelve a abrirse solo cuando hace falta.",
            Cost = "La primera app de la Store que abras o actualices puede tardar un poco más",
            Scripts = new[] { new ScriptSetting("A-Ratos AppXSVC", "sc.exe config AppXSVC start= demand | Out-Null; Comprueba 'Windows no deja cambiar este servicio'", "Restaura AppXSVC $antes") },
        },
        new Tweak
        {
            Id = "indice", Group = Ram, Impact = Some, Level = Level.Careful,
            Name = "Sin índice de búsqueda", Detail = "Apaga el servicio que lee tus archivos todo el rato para poder buscarlos.",
            Cost = "Buscar en el Explorador, en Inicio y en Outlook será más lento o incompleto",
            Scripts = new[] { ScriptSetting.Service("WSearch") },
        },
        new Tweak
        {
            Id = "impresora", Group = Ram, Impact = Little, Level = Level.Careful,
            Name = "No uso impresora", Detail = "Apaga la cola de impresión, que siempre está en marcha.",
            Cost = "No podrás imprimir, tampoco a PDF",
            Scripts = new[] { ScriptSetting.Service("Spooler") },
        },
        new Tweak
        {
            Id = "recall", Group = Ram, Impact = Depends, Level = Level.Careful, Restart = true,
            Name = "Sin Recall", Detail = "Impide que la IA de Windows guarde capturas de tu pantalla. Solo se nota en PC «Copilot+».",
            Cost = "Borra las capturas que Recall ya tenga guardadas. Eso no se puede deshacer",
            Registry = new[] { Pc(Policies + "WindowsAI", "AllowRecallEnablement", 0), Pc(Policies + "WindowsAI", "DisableAIDataAnalysis", 1) },
        },
        new Tweak
        {
            Id = "svchost", Group = Ram, Impact = Depends, Level = Level.Extreme, Restart = true,
            Name = "Servicios agrupados", Detail = "Junta los servicios de Windows en muchos menos procesos, como en los PC con poca memoria.",
            Cost = "Si un servicio falla, puede tumbar a los que comparten proceso con él",
            Registry = new[] { Pc(@"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", 0x10000000, 0x380000) },
        },

        // ---- CPU y juegos ----
        new Tweak
        {
            Id = Screen, Group = Speed, Impact = Much, Recommended = true,
            Name = "Monitor a su máxima velocidad", Detail = "Pone cada pantalla a los Hz más altos que admite. Todo se mueve y responde antes.",
            Cost = "En un portátil gasta más batería",
        },
        new Tweak
        {
            Id = "grabacion", Group = Speed, Impact = Some,
            Name = "Sin grabación de partidas", Detail = "Windows deja de grabar los juegos por detrás.",
            Cost = "La Game Bar ya no graba (Win + Alt + R) ni hace capturas (Win + Alt + Impr Pant)",
            Registry = new[]
            {
                Pc(Policies + "GameDVR", "AllowGameDVR", 0), Me(@"System\GameConfigStore", "GameDVR_Enabled", 0, 1), Me(Current + "GameDVR", "AppCaptureEnabled", 0, 1),
            },
        },
        new Tweak
        {
            Id = "ventana", Group = Speed, Impact = Some, Recommended = true,
            Name = "Menos retraso en juegos en ventana", Detail = "Los juegos DirectX 10 y 11 en ventana usan el modo de imagen moderno, más rápido.",
            Cost = "En algún juego la imagen puede verse cortada",
            Scripts = new[]
            {
                new ScriptSetting(
                    "$v = Grafica; if ($v -match 'SwapEffectUpgradeEnable=1') { 'si' } else { 'no' }; if ($v -match 'SwapEffectUpgradeEnable=(\\d)') { $Matches[1] } else { '' }",
                    "Grafica-Pon '1'", "Grafica-Pon $antes"),
            },
        },
        new Tweak
        {
            Id = "capas", Group = Speed, Impact = Depends, Level = Level.Careful, Restart = true,
            Name = "Arreglar tirones con dos monitores", Detail = "Apaga las «capas» (MPO) con las que Windows dibuja. Úsalo solo si notas tirones o parpadeos.",
            Cost = "Si tu PC no tiene ese problema no ganas nada, y los juegos en ventana pueden ir con algo más de retraso",
            Registry = new[] { Pc(@"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5) },
        },
        new Tweak
        {
            Id = "efectos", Group = Speed, Impact = Some, Restart = true,
            Name = "Sin transparencias ni animaciones", Detail = "La gráfica trabaja menos para dibujar el escritorio. Se agradece en PC modestos.",
            Cost = "Windows se ve más plano",
            Registry = new[]
            {
                Me(Current + @"Themes\Personalize", "EnableTransparency", 0, 1), Me(@"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", "1"),
                Me(Current + @"Explorer\Advanced", "TaskbarAnimations", 0, 1),
            },
        },
        new Tweak
        {
            Id = "energia", Group = Speed, Impact = Depends, Level = Level.Careful,
            Name = "Energía al máximo", Detail = "Activa el plan «Máximo rendimiento» que Windows esconde: el procesador no baja el ritmo.",
            Cost = "Más consumo, calor y ruido. En portátil la batería dura menos, y algunos procesadores nuevos van mejor con el plan normal",
            Scripts = new[] { new ScriptSetting("$p = Plan; if ($p -eq $maximo) { 'si' } else { 'no' }; $p", "Plan-Maximo", "Plan-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "integridad", Group = Speed, Impact = Depends, Level = Level.Extreme, Restart = true,
            Name = "Sin integridad de memoria", Detail = "Quita una capa de protección que frena algunos juegos. Es el ajuste que más fps puede dar.",
            Cost = "Tu PC queda menos protegido frente a virus que atacan el sistema, y juegos con antitrampas estricto (FACEIT, Valorant, Battlefield 6) pueden no abrir",
            Scripts = new[] { new ScriptSetting("Integridad", "Integridad-Quita", "Integridad-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "maquinas", Group = Speed, Impact = Depends, Level = Level.Extreme, Restart = true,
            Name = "Sin máquinas virtuales", Detail = "Quita la plataforma de máquinas virtuales, que Microsoft propone apagar para jugar.",
            Cost = "Dejan de funcionar WSL, Docker, muchos emuladores de Android y las máquinas virtuales, y pierdes la protección que se apoya en ella",
            Scripts = new[]
            {
                new ScriptSetting("Maquinas", "Disable-WindowsOptionalFeature -Online -FeatureName VirtualMachinePlatform -NoRestart -ErrorAction Stop -WarningAction SilentlyContinue",
                    "Enable-WindowsOptionalFeature -Online -FeatureName VirtualMachinePlatform -All -NoRestart -ErrorAction Stop -WarningAction SilentlyContinue"),
            },
        },

        // ---- Red ----
        new Tweak
        {
            Id = "subir", Group = Network, Impact = Some, Recommended = true,
            Name = "No repartir actualizaciones", Detail = "Tu PC deja de enviar actualizaciones de Windows a otros ordenadores con tu conexión.",
            Registry = new[] { Pc(Policies + "DeliveryOptimization", "DODownloadMode", 0) },
        },
        new Tweak
        {
            Id = "limite", Group = Network, Impact = Some, Recommended = true,
            Name = "Actualizaciones sin acaparar la red", Detail = "Lo que Windows baja por detrás usa como mucho el 20 % de tu conexión.",
            Cost = "Las actualizaciones tardan más en bajar",
            Registry = new[] { Pc(Policies + "DeliveryOptimization", "DOPercentageMaxBackgroundBandwidth", 20) },
        },
        new Tweak
        {
            Id = "dns", Group = Network, Impact = Depends, Level = Level.Careful,
            Name = "DNS más rápido", Detail = "Lo compara con Cloudflare, Google y Quad9 y solo lo cambia si otro gana claramente.",
            Cost = "Esa empresa verá qué webs visitas, en lugar de tu operador. Puede fallar en redes de trabajo o con control parental. No baja el ping de los juegos",
            Scripts = new[] { new ScriptSetting("Dns", "Dns-Elige", "Dns-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "cable", Group = Network, Impact = Little,
            Name = "Cable de red sin ahorro", Detail = "La tarjeta de red no se adormece entre paquetes. Evita microcortes en algunos equipos.",
            Cost = "La conexión se corta unos segundos al aplicarlo",
            Scripts = new[] { new ScriptSetting("Cable", "Cable-Lista | Set-NetAdapterAdvancedProperty -RegistryValue '0' -ErrorAction Stop", "Cable-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "wifi", Group = Network, Impact = Depends, Level = Level.Careful,
            Name = "Wi-Fi sin ahorro de energía", Detail = "La antena no se adormece entre paquetes. Puede quitar subidas de ping si juegas por Wi-Fi.",
            Cost = "En un portátil la batería dura menos",
            Scripts = new[] { new ScriptSetting("Wifi", "Wifi-Pon (Plan) 0 0", "Wifi-Vuelve $antes") },
        },

        // ---- Disco ----
        new Tweak
        {
            Id = "temporales", Group = Disk, Impact = Depends, Recommended = true, Once = true,
            Name = "Borrar archivos temporales", Detail = "Borra los temporales de más de un día y las descargas de actualizaciones ya usadas.",
        },
        new Tweak
        {
            Id = "componentes", Group = Disk, Impact = Depends, Once = true,
            Name = "Limpiar restos de Windows Update", Detail = "Borra las versiones viejas de los archivos de Windows. Puede tardar varios minutos.",
            Cost = "Ya no podrás desinstalar las actualizaciones que haya sustituido",
        },
        new Tweak
        {
            Id = "hibernacion", Group = Disk, Impact = Much, Level = Level.Careful,
            Name = "Sin hibernación", Detail = "Borra un archivo que ocupa varios GB, en torno al 40 % de tu RAM.",
            Cost = "El PC tarda más en encender y no puede hibernar. En un portátil, si se agota la batería en suspensión pierdes lo que no guardaste",
            Scripts = new[]
            {
                new ScriptSetting(
                    "$v = (Get-ItemProperty HKLM:\\SYSTEM\\CurrentControlSet\\Control\\Power -ErrorAction Stop).HibernateEnabled; if ($v -eq 0) { 'si' } else { 'no' }; [string]$v",
                    "powercfg.exe /hibernate off; Comprueba 'powercfg'", "powercfg.exe /hibernate on; Comprueba 'powercfg'"),
            },
        },
        new Tweak
        {
            Id = "reserva", Group = Disk, Impact = Much, Level = Level.Careful,
            Name = "Recuperar el espacio reservado", Detail = "Windows aparta unos 7 GB para sus actualizaciones. Esto los devuelve.",
            Cost = "Con el disco casi lleno, las actualizaciones pueden fallar",
            Scripts = new[]
            {
                new ScriptSetting(
                    "Reserva",
                    "Set-WindowsReservedStorageState -State Disabled -ErrorAction Stop", "Set-WindowsReservedStorageState -State Enabled -ErrorAction Stop"),
            },
        },
    };
}
