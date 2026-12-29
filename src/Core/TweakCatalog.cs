using System.Collections.Generic;

namespace FreedomISO.Core;

/// <summary>
/// Los ajustes que ofrece FreedomISO. Regla para entrar: que haga algo de verdad (documentado o medido) y que se pueda deshacer.
/// Los trucos famosos que se quedaron fuera, y por qué, están en el README.
/// </summary>
public static class TweakCatalog
{
    public const string Ram = "RAM", Background = "Segundo plano", Speed = "CPU y juegos", Input = "Ratón y teclado", Desktop = "Escritorio", Boot = "Arranque y apagado", Network = "Red", Disk = "Disco", Privacy = "Privacidad";
    /// <summary>En el orden en que salen los sectores.</summary>
    public static readonly string[] Groups = { Ram, Background, Speed, Input, Desktop, Boot, Network, Disk, Privacy };

    const string Policies = @"SOFTWARE\Policies\Microsoft\Windows\";
    const string Current = @"Software\Microsoft\Windows\CurrentVersion\";
    const string Much = "Se nota bastante", Some = "Se nota algo", Little = "Se nota poco", Depends = "Depende del PC", Unseen = "No cambia la velocidad";
    const string Edge = @"SOFTWARE\Policies\Microsoft\Edge", Firefox = @"SOFTWARE\Policies\Mozilla\Firefox", Paint = @"SOFTWARE\Policies\Microsoft\Paint";
    const string Chrome = @"SOFTWARE\Policies\Google\Chrome", Brave = @"SOFTWARE\Policies\BraveSoftware\Brave";
    const string Storage = Current + @"StorageSense\Parameters\StoragePolicy";

    /// <summary>El único ajuste que no es registro ni PowerShell: lo hace <c>Screens</c>.</summary>
    public const string Screen = "pantalla";

    /// <summary>Limpiezas que hace el programa y no PowerShell, porque van en las carpetas de quien tiene la sesión abierta.</summary>
    public const string TempFiles = "temporales", ShaderCache = "cache-juegos", RecycleBin = "papelera";

    static RegistrySetting Pc(string key, string name, object wanted, object? factory = null) => new(false, key, name, wanted, factory);
    static RegistrySetting Me(string key, string name, object wanted, object? factory = null) => new(true, key, name, wanted, factory);

    /// <summary>Un ahorro del plan de energía que se apaga, enchufado y con batería.</summary>
    /// <param name="factory">Lo que trae Windows en cada caso, por si no hay copia.</param>
    static ScriptSetting Saving(string name, string factory) => new($"Ahorro '{name}'", $"Ahorro-Pon '{name}' (Plan) 0 0", $"Ahorro-Vuelve '{name}' $antes {factory}");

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
                Pc(Edge, "StartupBoostEnabled", 0), Pc(Edge, "BackgroundModeEnabled", 0),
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
                Pc(Edge, "SleepingTabsEnabled", 1), Pc(Edge, "SleepingTabsTimeout", 300),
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
            Id = "explorador", Group = Ram, Impact = Little,
            Name = "Explorador sin precarga", Detail = "Windows deja de tener una ventana del Explorador abierta a escondidas. Son unos 35 MB.",
            Cost = "La primera ventana del Explorador puede tardar un pelín más",
            Registry = new[] { Me(Current + @"Explorer\Advanced", "ShouldPrelaunchFileExplorer", 0) },
        },
        new Tweak
        {
            Id = "edge-ligero", Group = Ram, Impact = Some,
            Name = "Edge sin extras", Detail = "Quita la barra lateral, el asistente de compras y la pestaña nueva que carga por adelantado.",
            Cost = "Pierdes la barra lateral de Edge, y dirá que lo «administra tu organización»",
            Registry = new[]
            {
                Pc(Edge, "HubsSidebarEnabled", 0), Pc(Edge, "EdgeShoppingAssistantEnabled", 0), Pc(Edge, "NewTabPagePrerenderEnabled", 0),
                Pc(Edge, "ShowRecommendationsEnabled", 0), Pc(Edge, "SpotlightExperiencesAndRecommendationsEnabled", 0),
            },
        },
        new Tweak
        {
            Id = "office", Group = Ram, Impact = Some,
            Name = "Word sin precarga", Detail = "Office deja de cargar Word a escondidas al encender el PC.",
            Cost = "Word tarda más en abrirse. Una actualización de Office puede volver a activarlo",
            Scripts = new[] { new ScriptSetting("Tareas-Lee 'office'", "Tareas-Quita 'office'", "Tareas-Vuelve 'office' $antes") },
        },
        new Tweak
        {
            Id = "precarga", Group = Ram, Impact = Little,
            Name = "Apps de la Store sin precarga", Detail = "Windows deja de cargar en memoria, antes de que las abras, las apps que más usas.",
            Cost = "Esas apps tardan un poco más en abrirse",
            Scripts = new[]
            {
                new ScriptSetting("$m = Get-MMAgent -ErrorAction Stop; if ($m.ApplicationPreLaunch) { 'no' } else { 'si' }; [string]$m.ApplicationPreLaunch",
                    "Disable-MMAgent -ApplicationPreLaunch -ErrorAction Stop", "Enable-MMAgent -ApplicationPreLaunch -ErrorAction Stop"),
            },
        },
        new Tweak
        {
            Id = "reabrir", Group = Ram, Impact = Depends,
            Name = "Programas que no se reabren solos", Detail = "Al reiniciar, Windows no vuelve a abrir lo que tenías abierto antes.",
            Cost = "Tras una actualización tendrás que abrir tú tus programas",
            Registry = new[] { Me(@"Software\Microsoft\Windows NT\CurrentVersion\Winlogon", "RestartApps", 0), Me(Current + @"Explorer\Advanced", "PersistBrowsers", 0) },
        },
        new Tweak
        {
            Id = "ia-navegadores", Group = Ram, Impact = Little,
            Name = "Navegadores sin asistentes de IA", Detail = "Quita Gemini de Chrome, el historial con IA de Edge y los chats y resúmenes con IA de Firefox.",
            Cost = "Pierdes esas funciones, y los navegadores dirán que los «administra tu organización»",
            Registry = new[]
            {
                Pc(Chrome, "GeminiSettings", 1), Pc(Chrome, "AIModeSettings", 1), Pc(Chrome, "SearchContentSharingSettings", 1), Pc(Chrome, "HelpMeWriteSettings", 2),
                Pc(Edge, "CopilotPageContext", 0), Pc(Edge, "EdgeHistoryAISearchEnabled", 0), Pc(Edge, "BuiltInAIAPIsEnabled", 0), Pc(Firefox + @"\GenerativeAI", "Enabled", 0),
            },
        },
        new Tweak
        {
            Id = "anticipar", Group = Ram, Impact = Depends,
            Name = "Navegadores que no se adelantan", Detail = "Chrome y Edge dejan de cargar a escondidas páginas que creen que vas a visitar.",
            Cost = "Algunas webs tardarán un poco más en abrirse, y los navegadores dirán que los «administra tu organización»",
            Registry = new[] { Pc(Chrome, "NetworkPredictionOptions", 2), Pc(Edge, "NetworkPredictionOptions", 2) },
        },
        new Tweak
        {
            Id = "discord", Group = Ram, Impact = Much,
            Name = "Discord que se cierra de verdad", Detail = "Al pulsar la X, Discord se cierra en vez de esconderse junto al reloj con toda su memoria.",
            Cost = "Con la ventana cerrada no te llegan mensajes ni llamadas",
            Scripts = new[] { new ScriptSetting("Discord", "Discord-Pon false", "Discord-Pon $(if ($antes) { $antes } else { 'true' })") },
        },
        new Tweak
        {
            Id = "brave", Group = Ram, Impact = Depends, Level = Level.Careful,
            Name = "Brave ligero", Detail = "Si usas Brave: sin cartera, VPN, noticias, premios ni IA. Se cierra del todo y duerme pestañas.",
            Cost = "Pierdes esas funciones. Si tienes dinero en la cartera de Brave, sácalo o no lo pongas",
            Registry = new[]
            {
                Pc(Brave, "BraveWalletDisabled", 1), Pc(Brave, "BraveVPNDisabled", 1), Pc(Brave, "BraveNewsDisabled", 1), Pc(Brave, "BraveRewardsDisabled", 1), Pc(Brave, "BraveTalkDisabled", 1),
                Pc(Brave, "BraveAIChatEnabled", 0), Pc(Brave, "BackgroundModeEnabled", 0), Pc(Brave, "HighEfficiencyModeEnabled", 1),
            },
        },
        new Tweak
        {
            Id = "ia", Group = Ram, Impact = Depends, Level = Level.Careful, Restart = true,
            Name = "Sin el servicio de IA de Windows", Detail = "Apaga el servicio que prepara la IA. En algunos PC llega a ocupar varios GB de memoria.",
            Cost = "Dejan de funcionar las funciones de IA de Windows, como Recall, y las de algunas apps, como Fotos o Paint",
            Scripts = new[] { ScriptSetting.Service("WSAIFabricSvc") },
        },
        new Tweak
        {
            Id = "contador-red", Group = Ram, Impact = Depends, Level = Level.Careful, Restart = true,
            Name = "Sin contador de datos de red", Detail = "Apaga el driver Ndu, que en algunos PC se va quedando con memoria hasta que reinicias.",
            Cost = "El Administrador de tareas y Configuración dejan de decir cuánta red usa cada programa",
            Scripts = new[] { ScriptSetting.Service("Ndu") },
        },
        new Tweak
        {
            Id = "svchost", Group = Ram, Impact = Depends, Level = Level.Extreme, Restart = true,
            Name = "Servicios agrupados", Detail = "Junta los servicios de Windows en muchos menos procesos, como en los PC con poca memoria.",
            Cost = "Si un servicio falla, puede tumbar a los que comparten proceso con él",
            Registry = new[] { Pc(@"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", 0x10000000, 0x380000) },
        },

        // ---- Segundo plano ----
        new Tweak
        {
            Id = "autoinstalar", Group = Background, Impact = Little, Recommended = true,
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
            Id = "telemetria", Group = Background, Impact = Little, Recommended = true,
            Name = "Telemetría al mínimo", Detail = "Apaga el servicio que envía datos de uso a Microsoft y su análisis periódico del disco.",
            Cost = "Microsoft recibe menos datos para avisarte de incompatibilidades al cambiar de versión",
            Registry = new[] { Pc(Policies + "DataCollection", "AllowTelemetry", 1) },
            Scripts = new[]
            {
                ScriptSetting.Service("DiagTrack"),
                new ScriptSetting("Tareas-Lee 'telemetria'", "Tareas-Quita 'telemetria'", "Tareas-Vuelve 'telemetria' $antes"),
            },
        },
        new Tweak
        {
            Id = "recogida", Group = Background, Impact = Little, Recommended = true,
            Name = "Sin tareas que recogen datos", Detail = "Apaga tareas programadas que reúnen datos de uso, del disco y de los USB para Microsoft.",
            Scripts = new[] { new ScriptSetting("Tareas-Lee 'recogida'", "Tareas-Quita 'recogida'", "Tareas-Vuelve 'recogida' $antes") },
        },
        new Tweak
        {
            Id = "antivirus-cede", Group = Background, Impact = Little, Recommended = true,
            Name = "Antivirus que cede el paso", Detail = "Los análisis programados de Windows van en baja prioridad: primero, lo que estés haciendo.",
            Cost = "El análisis puede tardar más",
            Scripts = new[] { new ScriptSetting("Antivirus-Cede", "Set-MpPreference -EnableLowCpuPriority $true -ErrorAction Stop", "Set-MpPreference -EnableLowCpuPriority $false -ErrorAction Stop") },
        },
        new Tweak
        {
            Id = "tienda", Group = Background, Impact = Depends,
            Name = "Instalador de la Store, a ratos", Detail = "Desde finales de 2025 arranca siempre con el PC. Así vuelve a abrirse solo cuando hace falta.",
            Cost = "La primera app de la Store que abras o actualices puede tardar un poco más",
            Scripts = new[] { new ScriptSetting("A-Ratos AppXSVC", "sc.exe config AppXSVC start= demand | Out-Null; Comprueba 'Windows no deja cambiar este servicio'", "Restaura AppXSVC $antes") },
        },
        new Tweak
        {
            Id = "inventario", Group = Background, Impact = Little,
            Name = "Sin inventario de programas", Detail = "Windows deja de repasar tus programas y archivos para hacer una lista de lo que tienes.",
            Cost = "Windows avisa peor de programas incompatibles antes de una actualización grande",
            Registry = new[] { Pc(Policies + "AppCompat", "DisableInventory", 1), Pc(Policies + "AppCompat", "DisableUAR", 1) },
            Scripts = new[] { ScriptSetting.Service("InventorySvc") },
        },
        new Tweak
        {
            Id = "repasos", Group = Background, Impact = Little,
            Name = "Sin repasos de programas y energía", Detail = "Apaga dos tareas de Windows: una apunta tus programas para su copia y otra analiza el consumo.",
            Cost = "Al cambiar de PC, la copia de Windows puede no recordar qué programas tenías",
            Scripts = new[] { new ScriptSetting("Tareas-Lee 'repasos'", "Tareas-Quita 'repasos'", "Tareas-Vuelve 'repasos' $antes") },
        },
        new Tweak
        {
            Id = "marcas", Group = Background, Impact = Little,
            Name = "Sin telemetría de HP, Intel y NVIDIA", Detail = "Apaga los servicios con los que esas marcas recogen datos de cómo usas el PC.",
            Cost = "La marca puede no avisarte de algunos fallos. Una actualización suya puede volver a activarlos",
            Scripts = new[] { ScriptSetting.Service("HpTouchpointAnalyticsService"), ScriptSetting.Service("SystemUsageReportSvc_QUEENCREEK"), ScriptSetting.Service("ESRV_SVC_QUEENCREEK"), ScriptSetting.Service("NvTelemetryContainer") },
        },
        new Tweak
        {
            Id = "sobrantes", Group = Background, Impact = Little,
            Name = "Servicios que casi nadie usa", Detail = "Mapas sin conexión, compartir música, modo de tienda, Cartera y rastreo de accesos directos.",
            Cost = "Si mueves un archivo, su acceso directo ya no lo encuentra solo. Los mapas sin conexión no se actualizan",
            Scripts = new[] { ScriptSetting.Service("MapsBroker"), ScriptSetting.Service("TrkWks"), ScriptSetting.Service("WMPNetworkSvc"), ScriptSetting.Service("RetailDemo"), ScriptSetting.Service("WalletService") },
        },
        new Tweak
        {
            Id = "antivirus", Group = Background, Impact = Little,
            Name = "Antivirus que no acapara el PC", Detail = "El análisis automático de Windows usa de media un 20 % del procesador en vez de un 50 %.",
            Cost = "El análisis tarda más en terminar. Microsoft aconseja dejarlo como viene",
            Scripts = new[] { new ScriptSetting("Antivirus", "Set-MpPreference -ScanAvgCPULoadFactor 20 -ErrorAction Stop", "Antivirus-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "salud", Group = Background, Impact = Little,
            Name = "Sin vigilante de rendimiento", Detail = "Apaga un servicio nuevo que mira cada poco la carga, la batería y el brillo del PC.",
            Cost = "Microsoft tendrá menos datos para explicar por qué un PC va lento",
            Scripts = new[] { ScriptSetting.Service("whesvc") },
        },
        new Tweak
        {
            Id = "aparatos-red", Group = Background, Impact = Little,
            Name = "Que no instale aparatos de la red", Detail = "Windows deja de buscar e instalar por su cuenta teles e impresoras de tu casa.",
            Cost = "Si compras una impresora de red, tendrás que añadirla tú",
            Registry = new[] { Pc(@"SOFTWARE\Microsoft\Windows\CurrentVersion\NcdAutoSetup\Private", "AutoSetup", 0) },
        },
        new Tweak
        {
            Id = "sincronizar", Group = Background, Impact = Little,
            Name = "Sin copiar ajustes a la nube", Detail = "Windows no sube ni baja tus ajustes entre los PC que usan tu cuenta de Microsoft.",
            Cost = "Si estrenas PC, tus ajustes, tu lista de apps y tus claves del Wi-Fi no estarán en él",
            Registry = new[] { Pc(Policies + "SettingSync", "DisableSettingSync", 2), Pc(Policies + "SettingSync", "DisableSettingSyncUserOverride", 1) },
        },
        new Tweak
        {
            Id = "indice-bateria", Group = Background, Impact = Depends,
            Name = "Índice de búsqueda solo enchufado", Detail = "En un portátil, Windows espera a que lo enchufes para leer tus archivos.",
            Cost = "Con la batería, lo más nuevo puede tardar en salir al buscar",
            Registry = new[] { Pc(Policies + "Windows Search", "PreventIndexOnBattery", 1) },
        },
        new Tweak
        {
            Id = "indice", Group = Background, Impact = Some, Level = Level.Careful,
            Name = "Sin índice de búsqueda", Detail = "Apaga el servicio que lee tus archivos todo el rato para poder buscarlos.",
            Cost = "Buscar en el Explorador, en Inicio y en Outlook será más lento o incompleto",
            Scripts = new[] { ScriptSetting.Service("WSearch") },
        },
        new Tweak
        {
            Id = "impresora", Group = Background, Impact = Little, Level = Level.Careful,
            Name = "No uso impresora", Detail = "Apaga la cola de impresión, que siempre está en marcha.",
            Cost = "No podrás imprimir, tampoco a PDF",
            Scripts = new[] { ScriptSetting.Service("Spooler") },
        },
        new Tweak
        {
            Id = "recall", Group = Background, Impact = Depends, Level = Level.Careful, Restart = true,
            Name = "Sin Recall", Detail = "Impide que la IA de Windows guarde capturas de tu pantalla. Solo se nota en PC «Copilot+».",
            Cost = "Borra las capturas que Recall ya tenga guardadas. Eso no se puede deshacer",
            Registry = new[] { Pc(Policies + "WindowsAI", "AllowRecallEnablement", 0), Pc(Policies + "WindowsAI", "DisableAIDataAnalysis", 1) },
        },
        new Tweak
        {
            Id = "movil", Group = Background, Impact = Little, Level = Level.Careful, Restart = true,
            Name = "Sin conexión con el móvil", Detail = "Apaga el enlace con tu teléfono y con otros PC, que siempre está escuchando.",
            Cost = "Dejan de funcionar Enlace Móvil, compartir con dispositivos cercanos y seguir en el PC lo que hacías en el móvil",
            Registry = new[] { Pc(Policies + "System", "EnableMmx", 0), Pc(Policies + "System", "EnableCdp", 0), Me(Current + @"CrossDeviceResume\Configuration", "IsResumeAllowed", 0) },
        },
        new Tweak
        {
            Id = "voz", Group = Background, Impact = Little, Level = Level.Careful,
            Name = "Sin apps esperando tu voz", Detail = "Ninguna app de la Store se queda escuchando para abrirse cuando la llamas.",
            Cost = "Los asistentes no se abren al llamarlos. Si manejas el PC con la voz, no lo pongas",
            Registry = new[] { Pc(Policies + "AppPrivacy", "LetAppsActivateWithVoice", 2), Pc(Policies + "AppPrivacy", "LetAppsActivateWithVoiceAboveLock", 2) },
        },
        new Tweak
        {
            Id = "compartir", Group = Background, Impact = Little, Level = Level.Careful,
            Name = "No comparto carpetas", Detail = "Apaga el servicio que ofrece tus carpetas e impresoras a otros PC, siempre en marcha.",
            Cost = "Ningún otro PC podrá entrar en tus carpetas ni usar tu impresora. Tú sí puedes entrar en las suyas",
            Scripts = new[] { ScriptSetting.Service("LanmanServer") },
        },
        new Tweak
        {
            Id = "descubrir", Group = Background, Impact = Little, Level = Level.Careful,
            Name = "No busco aparatos en mi red", Detail = "Apaga los servicios que anuncian tu PC y buscan teles, consolas y otros PC en casa.",
            Cost = "Puede fallar enviar vídeo a la tele, ver otros PC en «Red» y que un programa abra puertos en el router",
            Scripts = new[] { ScriptSetting.Service("SSDPSRV"), ScriptSetting.Service("upnphost"), ScriptSetting.Service("fdPHost"), ScriptSetting.Service("FDResPub") },
        },
        new Tweak
        {
            Id = "xbox", Group = Background, Impact = Little, Level = Level.Careful,
            Name = "No uso Xbox ni Game Pass", Detail = "Apaga los servicios que inician sesión en Xbox y guardan partidas en su nube.",
            Cost = "Game Pass, la app Xbox, Minecraft y los juegos de la Store no podrán iniciar sesión. Steam y Epic siguen igual",
            Scripts = new[] { ScriptSetting.Service("XblAuthManager"), ScriptSetting.Service("XblGameSave"), ScriptSetting.Service("XboxNetApiSvc") },
        },
        new Tweak
        {
            Id = "tienda-sola", Group = Background, Impact = Depends, Level = Level.Careful,
            Name = "Que la Store no actualice sola", Detail = "Las apps de la Store no se descargan ni se instalan mientras usas el PC.",
            Cost = "Tendrás que actualizarlas tú en la Store de vez en cuando: esas actualizaciones también tapan fallos de seguridad",
            Registry = new[] { Pc(@"SOFTWARE\Policies\Microsoft\WindowsStore", "AutoDownload", 2) },
        },
        new Tweak
        {
            Id = "drivers", Group = Background, Impact = Depends, Level = Level.Careful,
            Name = "Que Windows no cambie los drivers", Detail = "Windows Update deja de sustituir el driver de tu gráfica o tu sonido por otro.",
            Cost = "Tendrás que actualizar los drivers tú. Un aparato nuevo puede no funcionar hasta que instales el suyo",
            Registry = new[] { Pc(Policies + "WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1) },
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
            Id = "ventana", Group = Speed, Impact = Some, Recommended = true,
            Name = "Menos retraso en juegos en ventana", Detail = "Los juegos DirectX 10 y 11 en ventana usan el modo de imagen moderno, más rápido.",
            Cost = "En algún juego la imagen puede verse cortada",
            Scripts = new[] { new ScriptSetting("Grafica-Lee 'SwapEffectUpgradeEnable'", "Grafica-Pon 'SwapEffectUpgradeEnable' '1'", "Grafica-Pon 'SwapEffectUpgradeEnable' $antes") },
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
            Id = "vrr", Group = Speed, Impact = Depends,
            Name = "G-Sync y FreeSync en más juegos", Detail = "Activa la frecuencia variable en juegos DirectX 11 que no la traen. Necesita un monitor así.",
            Scripts = new[] { new ScriptSetting("Grafica-Lee 'VRROptimizeEnable'", "Grafica-Pon 'VRROptimizeEnable' '1'", "Grafica-Pon 'VRROptimizeEnable' $antes") },
        },
        new Tweak
        {
            Id = "gamebar", Group = Speed, Impact = Little,
            Name = "Game Bar que no salta sola", Detail = "El botón Xbox del mando deja de abrir la Game Bar en mitad de la partida.",
            Cost = "La Game Bar solo se abre con Win + G",
            Registry = new[] { Me(@"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0), Me(@"Software\Microsoft\GameBar", "ShowStartupPanel", 0) },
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
            Id = "modo-energia", Group = Speed, Impact = Depends,
            Name = "Modo de energía: mejor rendimiento", Detail = "Enchufado, el procesador acelera antes. Es el ajuste oficial de Windows; con batería no cambia.",
            Cost = "Algo más de consumo, calor y ruido. En un portátil que se calienta mucho puede ir peor",
            Scripts = new[] { new ScriptSetting("Modo", "Modo-Pon $rapido", "Modo-Pon $antes") },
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
            Id = "frenos", Group = Speed, Impact = Depends, Level = Level.Careful, Restart = true,
            Name = "Sin freno a lo que va por detrás", Detail = "Windows deja de bajar el ritmo a los programas de fondo, como los que graban o retransmiten.",
            Cost = "Más consumo y calor. Si no grabas ni retransmites, el juego que tienes delante puede ir peor",
            Registry = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1) },
        },
        new Tweak
        {
            Id = "pcie", Group = Speed, Impact = Depends, Level = Level.Careful,
            Name = "Gráfica y SSD sin adormecerse", Detail = "La conexión PCI Express queda siempre despierta. Úsalo si notas microcortes.",
            Cost = "Más consumo y calor en reposo. En un portátil la batería dura menos",
            Scripts = new[] { Saving("pcie", "1 2") },
        },
        new Tweak
        {
            Id = "juegos-grafica", Group = Speed, Impact = Depends,
            Name = "Juegos en la gráfica potente", Detail = "Con dos gráficas, tus juegos usan siempre la buena. Solo los que Windows ya ha reconocido.",
            Cost = "Los juegos sencillos también la usarán: con batería, dura menos",
            Scripts = new[] { new ScriptSetting("Juegos", "Juegos-Pon", "Juegos-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "turbo-bateria", Group = Speed, Impact = Depends,
            Name = "Sin turbo con batería", Detail = "Sin enchufar, el procesador no se acelera: menos calor, menos ruido y más batería.",
            Cost = "Con batería, lo pesado va bastante más lento. Enchufado no cambia nada",
            Scripts = new[] { new ScriptSetting("Turbo", "Turbo-Pon", "Ahorro-Vuelve 'turbo' $antes 2 2") },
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

        // ---- Ratón y teclado ----
        new Tweak
        {
            Id = "raton", Group = Input, Impact = Much, Restart = true,
            Name = "Ratón sin aceleración", Detail = "El puntero se mueve siempre lo mismo que tu mano. Ayuda a apuntar en los juegos.",
            Cost = "Los primeros días el puntero se siente raro, y con un panel táctil puede ser incómodo",
            Registry = new[] { Me(@"Control Panel\Mouse", "MouseSpeed", "0", "1"), Me(@"Control Panel\Mouse", "MouseThreshold1", "0", "6"), Me(@"Control Panel\Mouse", "MouseThreshold2", "0", "10") },
        },
        new Tweak
        {
            Id = "teclado", Group = Input, Impact = Some, Restart = true,
            Name = "Teclado que repite antes", Detail = "Al dejar pulsada una tecla, empieza a repetirse en la mitad de tiempo.",
            Registry = new[] { Me(@"Control Panel\Keyboard", "KeyboardDelay", "0", "1") },
        },
        new Tweak
        {
            Id = "teclas", Group = Input, Impact = Some, Restart = true,
            Name = "Sin avisos de teclas especiales", Detail = "Pulsar Mayús cinco veces ya no abre un aviso que te saca del juego.",
            Cost = "Los atajos de teclas especiales, de filtro y de alternancia dejan de funcionar",
            Registry = new[]
            {
                Me(@"Control Panel\Accessibility\StickyKeys", "Flags", "506", "510"), Me(@"Control Panel\Accessibility\Keyboard Response", "Flags", "122", "126"),
                Me(@"Control Panel\Accessibility\ToggleKeys", "Flags", "58", "62"),
            },
        },
        new Tweak
        {
            Id = "usb", Group = Input, Impact = Depends,
            Name = "USB que no se duerme", Detail = "Evita que el ratón, el teclado o los cascos USB se corten un instante al despertar.",
            Cost = "En un portátil gasta algo más de batería",
            Scripts = new[] { Saving("usb", "1 1") },
        },
        new Tweak
        {
            Id = "luces", Group = Input, Impact = Depends,
            Name = "Luces RGB sin Windows", Detail = "Windows deja de manejar las luces y no se pelea con el programa de la marca.",
            Cost = "Si las controlabas desde Configuración, necesitarás el programa de la marca",
            Registry = new[] { Me(@"Software\Microsoft\Lighting", "AmbientLightingEnabled", 0, 1) },
        },

        // ---- Escritorio ----
        new Tweak
        {
            Id = "anuncios", Group = Desktop, Impact = Some, Recommended = true, Restart = true,
            Name = "Windows sin anuncios ni consejos", Detail = "Fuera las sugerencias de Inicio, Configuración, el Explorador y tras cada actualización.",
            Registry = new[]
            {
                Me(Current + "ContentDeliveryManager", "SoftLandingEnabled", 0, 1), Me(Current + "ContentDeliveryManager", "SubscribedContent-338389Enabled", 0, 1),
                Me(Current + "ContentDeliveryManager", "SubscribedContent-310093Enabled", 0), Me(Current + "ContentDeliveryManager", "SubscribedContent-338393Enabled", 0),
                Me(Current + "ContentDeliveryManager", "SubscribedContent-353694Enabled", 0), Me(Current + "ContentDeliveryManager", "SubscribedContent-353696Enabled", 0),
                Me(Current + "UserProfileEngagement", "ScoobeSystemSettingEnabled", 0), Me(Current + @"Explorer\Advanced", "Start_IrisRecommendations", 0),
                Me(Current + @"Explorer\Advanced", "Start_AccountNotifications", 0), Me(Current + @"Explorer\Advanced", "ShowSyncProviderNotifications", 0),
            },
        },
        new Tweak
        {
            Id = "efectos", Group = Desktop, Impact = Some, Restart = true,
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
            Id = "detalles", Group = Desktop, Impact = Little, Restart = true,
            Name = "Sin sombras ni adornos", Detail = "Quita sombras de iconos, el contenido al arrastrar ventanas y la vista previa del escritorio.",
            Cost = "Al mover una ventana solo se ve su borde. En un PC potente no lo notarás",
            Registry = new[]
            {
                Me(@"Control Panel\Desktop", "DragFullWindows", "0", "1"), Me(Current + @"Explorer\Advanced", "ListviewShadow", 0, 1),
                Me(Current + @"Explorer\Advanced", "ListviewAlphaSelect", 0, 1), Me(@"Software\Microsoft\Windows\DWM", "EnableAeroPeek", 0, 1),
            },
        },
        new Tweak
        {
            Id = "menus", Group = Desktop, Impact = Some, Restart = true,
            Name = "Menús sin espera", Detail = "Los submenús y las vistas previas salen casi al instante, sin esperar casi medio segundo.",
            Cost = "Pueden abrirse al pasar el ratón por encima sin querer",
            Registry = new[] { Me(@"Control Panel\Desktop", "MenuShowDelay", "50", "400"), Me(@"Control Panel\Mouse", "MouseHoverTime", "100", "400") },
        },
        new Tweak
        {
            Id = "bloqueo", Group = Desktop, Impact = Little,
            Name = "Pantalla de bloqueo sin internet", Detail = "Deja de bajar una foto nueva cada día y de poner curiosidades encima.",
            Cost = "Verás siempre la misma imagen al bloquear",
            Registry = new[]
            {
                Me(Current + "ContentDeliveryManager", "RotatingLockScreenEnabled", 0, 1), Me(Current + "ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0, 1),
                Me(Current + "ContentDeliveryManager", "SubscribedContent-338387Enabled", 0),
            },
        },
        new Tweak
        {
            Id = "buscador", Group = Desktop, Impact = Little, Restart = true,
            Name = "Buscador sin nube ni dibujos", Detail = "La búsqueda no consulta tu correo ni OneDrive, ni descarga el dibujo del día.",
            Cost = "Al buscar en Inicio ya no salen correos ni archivos que solo estén en la nube",
            Registry = new[]
            {
                Pc(Policies + "Windows Search", "EnableDynamicContentInWSB", 0), Me(Current + "SearchSettings", "IsDynamicSearchBoxEnabled", 0),
                Me(Current + "SearchSettings", "IsMSACloudSearchEnabled", 0), Me(Current + "SearchSettings", "IsAADCloudSearchEnabled", 0),
            },
        },
        new Tweak
        {
            Id = "carpetas", Group = Desktop, Impact = Depends, Restart = true,
            Name = "Carpetas que abren antes", Detail = "El Explorador no repasa cada archivo para adivinar si la carpeta es de fotos, música o vídeos.",
            Cost = "Las carpetas nuevas se ven todas igual, sin columnas especiales para fotos o música",
            Registry = new[] { Me(@"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType", "NotSpecified") },
        },
        new Tweak
        {
            Id = "este-equipo", Group = Desktop, Impact = Depends,
            Name = "Explorador directo a tus discos", Detail = "Se abre en «Este equipo» y no espera a los archivos recientes de la nube.",
            Cost = "Ya no se abre en Inicio, con tus archivos recientes",
            Registry = new[] { Me(Current + @"Explorer\Advanced", "LaunchTo", 1), Me(Current + "Explorer", "ShowCloudFilesInQuickAccess", 0), Pc(Policies + "Explorer", "DisableGraphRecentItems", 1) },
        },
        new Tweak
        {
            Id = "info-carpetas", Group = Desktop, Impact = Little,
            Name = "Carpetas que no se miden al pasar", Detail = "El Explorador no calcula el tamaño de una carpeta cada vez que pasas el ratón por encima.",
            Cost = "Para ver cuánto ocupa una carpeta tendrás que abrir sus Propiedades",
            Registry = new[] { Me(Current + @"Explorer\Advanced", "FolderContentsInfoTip", 0) },
        },
        new Tweak
        {
            Id = "miniaturas-red", Group = Desktop, Impact = Depends, Restart = true,
            Name = "Carpetas de red sin miniaturas", Detail = "Al abrir una carpeta de otro PC o de un disco de red, no se lee cada foto y cada vídeo.",
            Cost = "En esas carpetas verás iconos en vez de miniaturas",
            Registry = new[] { Me(Current + @"Policies\Explorer", "DisableThumbnailsOnNetworkFolders", 1) },
        },
        new Tweak
        {
            Id = "miniaturas", Group = Desktop, Impact = Depends, Restart = true,
            Name = "Carpetas sin miniaturas", Detail = "El Explorador no abre cada foto y cada vídeo para dibujarlos. Ayuda en carpetas enormes.",
            Cost = "Fotos y vídeos salen con un icono: no verás qué son hasta abrirlos",
            Registry = new[] { Me(Current + @"Explorer\Advanced", "IconsOnly", 1, 0) },
        },
        new Tweak
        {
            Id = "inicio-limpio", Group = Desktop, Impact = Little, Restart = true,
            Name = "Inicio sin recientes ni móvil", Detail = "Inicio no apunta lo que abres para recomendártelo, ni carga el panel de tu teléfono.",
            Cost = "Desaparecen los archivos recientes de Inicio, del Explorador y de los iconos de la barra",
            Registry = new[]
            {
                Me(Current + @"Explorer\Advanced", "Start_TrackDocs", 0), Me(Current + "Start", "ShowSuggestedFiles", 0),
                Me(Current + "Start", "ShowRecentList", 0), Me(Current + @"Start\Companions\Microsoft.YourPhone_8wekyb3d8bbwe", "IsEnabled", 0),
            },
        },
        new Tweak
        {
            Id = "paneles", Group = Desktop, Impact = Little, Restart = true,
            Name = "Sin paneles al mover ventanas", Detail = "No sale el menú de diseños al pasar por el botón de maximizar ni al arrastrar arriba.",
            Cost = "Para colocar ventanas usa Win + flechas, que sigue funcionando",
            Registry = new[] { Me(Current + @"Explorer\Advanced", "EnableSnapAssistFlyout", 0), Me(Current + @"Explorer\Advanced", "EnableSnapBar", 0) },
        },
        new Tweak
        {
            Id = "alt-tab", Group = Desktop, Impact = Little,
            Name = "Alt + Tab solo con ventanas", Detail = "Cambiar de ventana no carga también las últimas pestañas del navegador.",
            Cost = "Para ir a una pestaña tendrás que abrir antes el navegador",
            Registry = new[] { Me(Current + @"Explorer\Advanced", "MultiTaskingAltTabFilter", 3) },
        },
        new Tweak
        {
            Id = "bloqueo-widgets", Group = Desktop, Impact = Little,
            Name = "Pantalla de bloqueo sin widgets", Detail = "Fuera el tiempo, la bolsa, el tráfico y los deportes, que se actualizan por internet.",
            Registry = new[] { Me(Current + "Lock Screen", "LockScreenWidgetsEnabled", 0), Pc(@"SOFTWARE\Policies\Microsoft\Dsh", "DisableWidgetsOnLockScreen", 1) },
        },
        new Tweak
        {
            Id = "foto-escritorio", Group = Desktop, Impact = Little, Restart = true,
            Name = "Escritorio sin fotos de internet", Detail = "Windows deja de bajar fondos nuevos y de poner su icono de información en el escritorio.",
            Cost = "Si usas «Contenido destacado» como fondo, tendrás que elegir otro",
            Registry = new[] { Me(@"Software\Policies\Microsoft\Windows\CloudContent", "DisableSpotlightCollectionOnDesktop", 1) },
        },
        new Tweak
        {
            Id = "finalizar", Group = Desktop, Impact = Little,
            Name = "Cerrar programas colgados con un clic", Detail = "Añade «Finalizar tarea» al clic derecho en la barra de tareas.",
            Registry = new[] { Me(Current + @"Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", 1) },
        },
        new Tweak
        {
            Id = "botones-ia", Group = Desktop, Impact = Little, Restart = true,
            Name = "Sin botones de IA", Detail = "Los quita de Paint, el Bloc de notas y Configuración, y apaga «Hacer clic para».",
            Cost = "Pierdes las funciones de IA de esas apps, también borrar objetos y quitar el fondo en Paint",
            Registry = new[]
            {
                Pc(Policies + "WindowsAI", "DisableClickToDo", 1), Pc(Policies + "WindowsAI", "DisableSettingsAgent", 1), Pc(@"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1),
                Pc(Paint, "DisableCocreator", 1), Pc(Paint, "DisableGenerativeFill", 1), Pc(Paint, "DisableGenerativeErase", 1), Pc(Paint, "DisableImageCreator", 1), Pc(Paint, "DisableRemoveBackground", 1),
            },
        },
        new Tweak
        {
            Id = "llamadas", Group = Desktop, Impact = Some,
            Name = "El volumen no baja en las llamadas", Detail = "Windows deja de bajar el juego o la música un 80 % cuando hablas.",
            Registry = new[] { Me(@"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference", 3) },
        },

        // ---- Arranque y apagado ----
        new Tweak
        {
            Id = "espera", Group = Boot, Impact = Depends, Restart = true,
            Name = "Programas sin cola al encender", Detail = "Windows retrasa a propósito los programas que arrancan solos. Así salen en cuanto entras.",
            Cost = "Si tu PC es lento o arranca muchas cosas, el escritorio puede ir a tirones el primer minuto. Si te pasa, apágalo",
            Registry = new[] { Me(Current + @"Explorer\Serialize", "StartupDelayInMSec", 0), Me(Current + @"Explorer\Serialize", "WaitForIdleState", 0) },
        },
        new Tweak
        {
            Id = "apagado", Group = Boot, Impact = Depends,
            Name = "Apagado completo de verdad", Detail = "Cada encendido empieza de cero. Arregla fallos que solo se van al reiniciar.",
            Cost = "El PC tarda más en encender, sobre todo con un disco duro",
            Registry = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0, 1) },
        },
        new Tweak
        {
            Id = "despertar", Group = Boot, Impact = Depends,
            Name = "Que no se encienda solo", Detail = "Windows no despierta un PC en suspensión para hacer mantenimiento o actualizarse.",
            Cost = "Tampoco lo despertarán las tareas que hayas programado tú",
            Registry = new[] { Pc(Policies + @"Task Scheduler\Maintenance", "WakeUp", 0) },
            Scripts = new[] { Saving("despertar", "1 0") },
        },
        new Tweak
        {
            Id = "reinicios", Group = Boot, Impact = Some,
            Name = "Sin reinicios mientras lo usas", Detail = "Las actualizaciones esperan a la madrugada, de 1 a 7, para reiniciar el PC, y te avisan antes.",
            Cost = "Si dejas el PC encendido de madrugada, puede reiniciarse a esas horas",
            Registry = new[]
            {
                Pc(@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "SmartActiveHoursState", 0, 1), Pc(@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "ActiveHoursStart", 7, 8),
                Pc(@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "ActiveHoursEnd", 1, 17), Pc(@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "RestartNotificationsAllowed2", 1),
            },
        },
        new Tweak
        {
            Id = "dormido", Group = Boot, Impact = Depends,
            Name = "Portátil que no gasta dormido", Detail = "En suspensión se desconecta de internet. Así no amanece sin batería ni caliente en la mochila.",
            Cost = "Dormido no recibe correo ni avisos, y al abrirlo tarda un momento en conectarse",
            Scripts = new[] { Saving("dormido", "1 2") },
        },
        new Tweak
        {
            Id = "placa", Group = Boot, Impact = Depends, Restart = true,
            Name = "Que la placa base no instale nada", Detail = "Algunas marcas meten sus programas en Windows desde la BIOS, aunque los borres.",
            Cost = "Si tu portátil de empresa lleva antirrobo en la BIOS, puede dejar de funcionar",
            Registry = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", 1) },
        },
        new Tweak
        {
            Id = "aparatos", Group = Boot, Impact = Little,
            Name = "Aparatos sin programas de regalo", Detail = "Al enchufar un ratón o un teclado, su marca no te instala su programa sin preguntar.",
            Cost = "Si quieres el programa de la marca, tendrás que bajarlo tú",
            Registry = new[] { Pc(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer", "DisableCoInstallers", 1), Pc(Policies + "Device Metadata", "PreventDeviceMetadataFromNetwork", 1) },
        },
        new Tweak
        {
            Id = "cierre", Group = Boot, Impact = Some, Level = Level.Careful,
            Name = "Apagar sin esperar a nadie", Detail = "Al apagar, Windows cierra los programas que no responden sin preguntarte.",
            Cost = "Si dejas algo sin guardar y apagas, lo pierdes sin aviso",
            Registry = new[] { Me(@"Control Panel\Desktop", "AutoEndTasks", "1", "0") },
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
            Id = "cable", Group = Network, Impact = Little,
            Name = "Cable de red sin ahorro", Detail = "La tarjeta de red no se adormece entre paquetes. Evita microcortes en algunos equipos.",
            Cost = "La conexión se corta unos segundos al aplicarlo",
            Scripts = new[] { new ScriptSetting("Cable", "Cable-Lista | Set-NetAdapterAdvancedProperty -RegistryValue '0' -ErrorAction Stop", "Cable-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "cable-verde", Group = Network, Impact = Depends,
            Name = "Cable de red sin modos ecológicos", Detail = "Apaga ahorros de la marca, como «Green Ethernet». Evita microcortes en algunos PC.",
            Cost = "La conexión se corta unos segundos al aplicarlo",
            Scripts = new[] { new ScriptSetting("Verde", "Verde-Lista | Set-NetAdapterAdvancedProperty -RegistryValue '0' -ErrorAction Stop", "Verde-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "red-despierta", Group = Network, Impact = Depends,
            Name = "Red que Windows no apaga", Detail = "Windows deja de poder apagar la tarjeta de red para ahorrar. Evita desconexiones sueltas.",
            Cost = "En un portátil gasta algo más de batería",
            Scripts = new[] { new ScriptSetting("Red", "Red-Lista | Set-CimInstance -Property @{ Enable = $false } -ErrorAction Stop", "Red-Vuelve $antes") },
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
            Id = "wifi", Group = Network, Impact = Depends, Level = Level.Careful,
            Name = "Wi-Fi sin ahorro de energía", Detail = "La antena no se adormece entre paquetes. Puede quitar subidas de ping si juegas por Wi-Fi.",
            Cost = "En un portátil la batería dura menos",
            Scripts = new[] { Saving("wifi", "0 2") },
        },
        new Tweak
        {
            Id = "banda", Group = Network, Impact = Depends,
            Name = "Wi-Fi: mejor la red de 5 GHz", Detail = "Si tu router da 2,4 y 5 GHz con el mismo nombre, el PC elige la de 5: más rápida y limpia.",
            Cost = "La conexión se corta unos segundos al aplicarlo. Lejos del router, la de 5 GHz llega peor",
            Scripts = new[] { new ScriptSetting("Banda", "Banda-Pon", "Banda-Vuelve $antes") },
        },
        new Tweak
        {
            Id = "proxy", Group = Network, Impact = Depends, Level = Level.Careful,
            Name = "No buscar un proxy en la red", Detail = "Windows no pregunta si hay un servidor intermedio antes de conectar. En casa no lo hay.",
            Cost = "En redes de empresa o de estudios que lo usen, algunos programas se quedarán sin internet",
            Registry = new[] { Pc(Current + @"Internet Settings\WinHttp", "DisableWpad", 1) },
        },
        new Tweak
        {
            Id = "nombres", Group = Network, Impact = Little, Level = Level.Careful,
            Name = "No preguntar nombres a toda la red", Detail = "Si algo no existe, Windows no pregunta a cada aparato de tu casa. También es más seguro.",
            Cost = "Algún disco de red o impresora antiguos pueden no encontrarse por su nombre",
            Registry = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", 0) },
        },

        // ---- Disco ----
        new Tweak
        {
            Id = TempFiles, Group = Disk, Impact = Depends, Recommended = true, Once = true,
            Name = "Borrar archivos temporales", Detail = "Borra los temporales de más de un día y las descargas de actualizaciones ya usadas.",
        },
        new Tweak
        {
            Id = "ia-navegador", Group = Disk, Impact = Much, Recommended = true,
            Name = "Navegadores sin IA de 4 GB", Detail = "Chrome y Edge no descargan por su cuenta un modelo de IA que ocupa unos 4 GB.",
            Cost = "Pierdes las funciones de IA que trabajan dentro del navegador, y dirá que lo «administra tu organización»",
            Registry = new[] { Pc(@"SOFTWARE\Policies\Google\Chrome", "GenAILocalFoundationalModelSettings", 1), Pc(Edge, "GenAILocalFoundationalModelSettings", 1) },
        },
        new Tweak
        {
            Id = "componentes", Group = Disk, Impact = Depends, Once = true,
            Name = "Limpiar restos de Windows Update", Detail = "Borra las versiones viejas de los archivos de Windows. Puede tardar varios minutos.",
            Clean = "Dism.exe /Online /Cleanup-Image /StartComponentCleanup | Out-Null; if ($LASTEXITCODE -notin 0, 3010) { throw ('Windows no pudo limpiarlos (error ' + $LASTEXITCODE + ')') }",
            Cost = "Ya no podrás desinstalar las actualizaciones que haya sustituido",
        },
        new Tweak
        {
            Id = "sensor", Group = Disk, Impact = Some,
            Name = "Limpieza automática cada mes", Detail = "Enciende el limpiador de Windows para temporales y papelera. No toca Descargas.",
            Cost = "Borra de la papelera lo que lleve más de 30 días",
            Registry = new[] { Me(Storage, "01", 1), Me(Storage, "04", 1), Me(Storage, "2048", 30), Me(Storage, "08", 1), Me(Storage, "256", 30), Me(Storage, "32", 0) },
        },
        new Tweak
        {
            Id = "volcado", Group = Disk, Impact = Little, Restart = true,
            Name = "Informes de pantallazo pequeños", Detail = "Tras un pantallazo azul guarda unos KB en vez de un archivo que puede ocupar varios GB.",
            Cost = "Un técnico tendrá menos datos para averiguar qué falló",
            Registry = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", 3, 7) },
        },
        new Tweak
        {
            Id = "discos", Group = Disk, Impact = Depends,
            Name = "Discos duros siempre girando", Detail = "Un disco duro mecánico no se para, y no tarda segundos en responder. En un SSD no cambia nada.",
            Cost = "Algo más de consumo y ruido",
            Scripts = new[] { Saving("discos", "1200 600") },
        },
        new Tweak
        {
            Id = "disco-sata", Group = Disk, Impact = Depends,
            Name = "Disco SATA sin adormecerse", Detail = "La conexión del disco no se duerme. Úsalo si el PC se congela segundos con el disco al 100 %.",
            Cost = "En un portátil gasta algo más de batería",
            Scripts = new[] { new ScriptSetting("Sata", "Ahorro-Pon 'sata' (Plan) 0 0", "Ahorro-Vuelve 'sata' $antes (Fabrica 'sata' 'Ac' 1) (Fabrica 'sata' 'Dc' 2)") },
        },
        new Tweak
        {
            Id = "optimizar", Group = Disk, Impact = Depends, Once = true,
            Name = "Poner a punto el disco de Windows", Detail = "Avisa al SSD de lo que está libre, o desfragmenta un disco duro. Lo decide Windows.",
            Cost = "Con un disco duro puede tardar horas",
            Clean = "defrag.exe $env:SystemDrive /O | Out-Null; Comprueba 'Windows no pudo optimizar el disco'; $global:nota = 'Disco a punto'",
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
            Id = "cifrado", Group = Disk, Impact = Depends, Level = Level.Careful,
            Name = "Que no se cifre el disco solo", Detail = "Windows 11 puede cifrarlo sin preguntar, y eso frena algunos SSD. Si ya lo está, no cambia.",
            Cost = "Si te roban el PC, quien lo tenga podrá leer tus archivos. En un portátil es mejor no ponerlo",
            Registry = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption", 1) },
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
        new Tweak
        {
            Id = "hibernacion-media", Group = Disk, Impact = Some, Level = Level.Careful,
            Name = "Hibernación a la mitad", Detail = "El archivo de hibernación ocupa la mitad y el PC sigue encendiendo igual de rápido.",
            Cost = "Ya no podrás hibernar. En un portátil, si se agota la batería en suspensión pierdes lo que no guardaste",
            Scripts = new[] { new ScriptSetting("Media", "Media-Pon", "Media-Vuelve $antes") },
        },
        new Tweak
        {
            Id = ShaderCache, Group = Disk, Impact = Depends, Level = Level.Careful, Once = true,
            Name = "Vaciar la caché de los juegos", Detail = "Borra lo que la gráfica guarda de cada juego. Úsalo si van a tirones tras cambiar de driver.",
            Cost = "La próxima vez que abras cada juego irá a tirones hasta que la rehaga",
        },
        new Tweak
        {
            Id = RecycleBin, Group = Disk, Impact = Depends, Level = Level.Careful, Once = true,
            Name = "Vaciar la papelera", Detail = "Borra del todo lo que hay en tu papelera, en todos los discos.",
            Cost = "Esos archivos no se pueden recuperar",
        },
        new Tweak
        {
            Id = "windows-viejo", Group = Disk, Impact = Much, Level = Level.Careful, Once = true,
            Name = "Borrar el Windows anterior", Detail = "Quita la copia que queda tras una actualización grande, y drivers e informes viejos.",
            Cost = "Ya no podrás volver a la versión anterior de Windows ni a un driver anterior",
            Clean = "Limpia-Windows",
        },

        // ---- Privacidad ----
        new Tweak
        {
            Id = "publicidad", Group = Privacy, Impact = Unseen, Recommended = true,
            Name = "Sin perfil de publicidad", Detail = "Las apps y las webs dejan de recibir tu identificador de anuncios y tu lista de idiomas.",
            Cost = "Verás los mismos anuncios, pero menos a tu medida",
            Registry = new[]
            {
                Pc(Policies + "AdvertisingInfo", "DisabledByGroupPolicy", 1), Me(Current + "AdvertisingInfo", "Enabled", 0),
                Me(@"Software\Policies\Microsoft\Windows\CloudContent", "DisableTailoredExperiencesWithDiagnosticData", 1), Me(@"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1),
            },
        },
        new Tweak
        {
            Id = "actividad", Group = Privacy, Impact = Unseen, Recommended = true,
            Name = "Sin historial de actividad", Detail = "Windows no apunta ni envía qué programas y documentos vas abriendo.",
            Registry = new[] { Pc(Policies + "System", "PublishUserActivities", 0), Pc(Policies + "System", "UploadUserActivities", 0) },
        },
        new Tweak
        {
            Id = "opiniones", Group = Privacy, Impact = Unseen, Recommended = true,
            Name = "Que no te pida opinión", Detail = "Windows deja de sacar encuestas y avisos de comentarios.",
            Registry = new[] { Me(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0), Pc(Policies + "DataCollection", "DoNotShowFeedbackNotifications", 1) },
        },
        new Tweak
        {
            Id = "errores", Group = Privacy, Impact = Little,
            Name = "Sin informes de errores", Detail = "Cuando un programa falla, se cierra sin preparar ni enviar un informe a Microsoft.",
            Cost = "Será más difícil saber por qué falla un programa",
            Registry = new[] { Pc(Policies + "Windows Error Reporting", "Disabled", 1) },
        },
        new Tweak
        {
            Id = "office-datos", Group = Privacy, Impact = Unseen,
            Name = "Office sin telemetría", Detail = "Word, Excel y los demás dejan de enviar datos de cómo los usas.",
            Registry = new[]
            {
                Me(@"Software\Policies\Microsoft\office\common\clienttelemetry", "SendTelemetry", 3), Me(@"Software\Policies\Microsoft\office\16.0\osm", "enablelogging", 0),
                Me(@"Software\Policies\Microsoft\office\16.0\osm", "enableupload", 0),
            },
        },
        new Tweak
        {
            Id = "navegador-datos", Group = Privacy, Impact = Unseen,
            Name = "Edge y Firefox sin telemetría", Detail = "Dejan de enviar datos de uso, y Edge no aprovecha tu historial para anuncios.",
            Cost = "Dirán que los «administra tu organización»",
            Registry = new[]
            {
                Pc(Edge, "DiagnosticData", 0), Pc(Edge, "PersonalizationReportingEnabled", 0), Pc(Firefox, "DisableTelemetry", 1), Pc(Firefox, "DisableFirefoxStudies", 1), Pc(Firefox, "DisableDefaultBrowserAgent", 1),
            },
        },
        new Tweak
        {
            Id = "escritura", Group = Privacy, Impact = Unseen, Level = Level.Careful,
            Name = "Que no aprenda de lo que escribes", Detail = "Windows no guarda lo que tecleas ni manda tu voz a internet para reconocerla.",
            Cost = "Se borra tu diccionario personal, sin vuelta atrás, y el dictado por voz (Win + H) puede dejar de funcionar",
            Registry = new[]
            {
                Me(@"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0), Me(@"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1, 0),
                Me(@"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1, 0), Me(@"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0, 1),
            },
        },
        new Tweak
        {
            Id = "ubicacion", Group = Privacy, Impact = Unseen, Level = Level.Careful,
            Name = "Sin ubicación", Detail = "Ni Windows ni las apps pueden saber dónde está tu PC.",
            Cost = "Fallan «Encontrar mi dispositivo», la hora automática al viajar y el tiempo de tu ciudad",
            Registry = new[] { Pc(Policies + "LocationAndSensors", "DisableLocation", 1) },
        },
    };
}
