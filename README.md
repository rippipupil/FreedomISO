# FreedomISO

**Descargar:** [FreedomISO.zip](https://raw.githubusercontent.com/rippipupil/FreedomISO/main/descargas/FreedomISO.zip). Saca el `.exe` a una carpeta y ábrelo desde ahí.

Para Windows 11 (Home y Pro). Quita programas, decide qué arranca con el PC, pone ajustes de rendimiento y analiza tu PC para elegir los que le convienen.

- `FreedomISO.exe` abre la app. No se instala ni necesita nada más. Pide permiso de administrador.
- `FreedomISO.exe --demo` usa datos inventados: sirve para probarla sin tocar el PC.

## Programas

- **Apps de Windows:** quita la app a tu usuario y luego, con PowerShell, la copia de fábrica y la de los demás usuarios. Si está bloqueada, la desbloquea y repite. Al final comprueba que ya no está.
- **Programas:** los cierra si están abiertos y los desinstala en silencio. Si eso falla, abre su desinstalador normal.
- Si una app de Windows que quitaste vuelve con una actualización, te lo dice al abrirse.
- **No enseña** lo que rompería Windows 11: Microsoft Store, Seguridad de Windows, WebView2 y componentes del sistema.
- Las etiquetas salen de `src/Core/Catalog.cs`, una lista escrita a mano.

## Arranque

Enciende y apaga lo que se abre con Windows. No borra nada.

- **Programas:** igual que el Administrador de tareas: registro, carpeta Inicio y apps de la Store.
- **Servicios de otras marcas:** la tarjeta dice cuánta RAM ocupa cada uno. Apagarlo es pasarlo a manual, no desactivarlo: su programa aún puede pedirlo. Cómo estaba se guarda en `HKLM\SOFTWARE\FreedomISO\arranque`.
- **Tareas de otras marcas** que se abren al encender el PC o al entrar en la sesión.
- **No enseña** los servicios de Microsoft, los drivers, los antivirus ni los antitrampas de los juegos. Las reglas están en `src/Core/BackgroundRules.cs`.

## Optimizar

Son 119 ajustes en 9 sectores: RAM, segundo plano, CPU y juegos, ratón y teclado, escritorio, arranque y apagado, red, disco y privacidad. Están en `src/Core/TweakCatalog.cs`. Cada tarjeta dice cuánto se nota; los que no dan velocidad (casi todos los de privacidad) también lo dicen. Abajo pone su riesgo: mínimo, bajo, medio o alto.

Antes de cambiar algo, el valor anterior se guarda en `HKLM\SOFTWARE\FreedomISO`; al apagar el interruptor se devuelve tal cual. Si un ajuste falla a medias, se deshace solo. Antes del primer cambio se intenta crear un punto de restauración.

No tienen vuelta atrás: los que ponen «Se hace una vez», las capturas que Recall tuviera guardadas y el diccionario personal de «Que no aprenda de lo que escribes».

**Monitor a su máxima velocidad** es el único ajuste que pregunta después: si nadie contesta en 15 segundos, la pantalla vuelve a como estaba.

**Recuperar** sale abajo cuando algo que cambiaste aquí ya no está como lo dejaste: una actualización de Windows u otro programa lo ha deshecho. Lo marca todo para volver a ponerlo; tú pulsas Aplicar. También funciona con los servicios de Arranque.

**Elegir para** marca de golpe los ajustes de un perfil (Cualquier PC, Juegos, Trabajo o Portátil). Solo marca: no aplica ni apaga nada, y nunca elige los de riesgo medio o alto. Están en `src/Core/Profile.cs`.

**Comparar** enseña el antes y el después: el tiempo de arranque que apunta el propio Windows (suceso 100 de Diagnostics-Performance, el valor central de los últimos 5 de cada lado), la RAM y los procesos. «Empezar de cero» guarda un punto de partida nuevo, para probar un ajuste suelto.

**Consejos** (el botón junto a la RAM): lo que la app ve en tu PC pero no puede cambiar: un disco que falla o está lleno, el cable del monitor en la placa base, la gráfica sin su driver, varios antivirus a la vez, errores del procesador o la RAM, una BIOS de Intel sin su arreglo, Resizable BAR apagado, poca RAM, un driver de gráfica viejo, un Wi-Fi lento, un programa de luces RGB que puede dar tirones, Linux en Windows sin tope de memoria, el modo Xbox sin probar, los programas que siguen abiertos al cerrarlos, los que retrasan el arranque o los que más RAM usan ahora, entre otros. No envía nada. Las reglas están en `src/Core/Advice.cs`.

## Analizar

Mira qué PC es, lo pone a prueba y prepara un plan a medida. **Analizar no cambia nada:** el plan sale en Optimizar, en «Tu plan», y lo aplicas tú.

- **Piezas:** portátil o sobremesa, procesador, gráfica, RAM, disco de Windows, pantallas y desgaste de la batería. No lee números de serie.
- **Pruebas:** procesador y RAM en reposo, un núcleo, todos los núcleos durante 30 segundos para ver si se frena, velocidad y respuesta de la RAM, disco (un archivo de hasta 1 GB que se borra solo), ping hasta el router, ping a internet, velocidad y cuánto sube el ping con la conexión ocupada. La gráfica se identifica, pero no se pone a prueba.
- **Los puntos** solo sirven para comparar tu PC consigo mismo: al repetir el análisis, cada tarjeta dice cómo salió la vez anterior.
- **Internet:** usa la prueba pública de Cloudflare (`speed.cloudflare.com`) y `1.1.1.1`. Gasta como mucho unos 330 MB, y se puede apagar. En conexiones con los datos contados empieza apagada. Solo se mandan datos al azar.
- **El plan** depende de las piezas, de lo medido y de para qué usas el PC. Cada tarjeta dice el motivo. También explica lo que no ha elegido.

Las reglas están en `src/Core/Plan.cs` y `src/Core/Diagnosis.cs`.

| Riesgo | Qué significa | En el plan |
|---|---|---|
| Mínimo | No pierdes nada | Sale marcado |
| Bajo | Pierdes una comodidad, y la tarjeta dice cuál | Sale marcado, salvo si depende de tu gusto |
| Medio | Algo que uses puede dejar de funcionar | Se propone sin marcar |
| Alto | Menos seguridad o estabilidad | No se propone |

### Trucos famosos que NO están, y por qué

| Truco | Motivo |
|---|---|
| `SystemResponsiveness = 0` | Windows trata todo valor por debajo de 10 como 20, que es el de fábrica ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/procthread/multimedia-class-scheduler-service)) |
| `NetworkThrottlingIndex`, Nagle | Probados en dos juegos: sin una mejora de peso ([MakeUseOf](https://www.makeuseof.com/i-tested-the-windows-network-tweaks-gamers-swear-by-and-only-one-lowered-my-ping/)). Microsoft desaconseja tocar `TcpAckFrequency` sin estudiarlo ([Microsoft](https://learn.microsoft.com/en-us/troubleshoot/windows-server/networking/registry-entry-control-tcp-acknowledgment-behavior)) |
| Apagar SysMain | Medido en dos equipos: en el normal casi nada; en el de 4 GB reinicia antes, pero alguna app tarda más del doble en abrir ([Windows Latest](https://www.windowslatest.com/2026/10/26/everyone-says-disabling-sysmain-speeds-up-windows-11-so-i-benchmarked-it-on-two-pcs-k4l9/)) |
| Apps de la Store sin segundo plano | Estuvo hasta la 0.5.1. Puede romper las capturas con Recortes ([caso muy parecido en WinUtil](https://github.com/ChrisTitusTech/winutil/issues/3401)). FreedomISO lo deshace al abrirse |
| Limpiadores de RAM | Vacían una caché que Windows ya cede cuando hace falta |
| Quitar la compresión de memoria | Gasta más RAM, no menos |
| `Win32PrioritySeparation` | El valor recomendado hace lo mismo que el de fábrica |
| `DisableOverlays` contra los tirones | Quien mantiene la herramienta de ese arreglo lo retiró porque cerraba juegos DX12 ([GitHub](https://github.com/RedDot-3ND7355/MPO-GPU-FIX/issues/26)). Aquí se usa `OverlayTestMode` |
| Controlador NVMe nativo por registro | Microsoft bloqueó el truco, y forzarlo ha dado problemas con BitLocker y con programas de copias ([Tom's Hardware](https://www.tomshardware.com/software/windows/microsoft-blocks-the-registry-hack-trick-that-unlocked-native-nvme-performance-on-windows-11)). En Windows 11 aún no tiene soporte |
| Buscar redes Wi-Fi apagado (`netsh wlan set autoconfig enabled=no`) | Quita subidas de ping a algunos, pero hay que repetirlo en cada arranque ([Tom's Hardware](https://forums.tomshardware.com/threads/sudden-ping-latency-spikes-in-windows-11.3851231)) |
| Caché de sombreadores de NVIDIA a 10 GB | Solo hay opiniones de usuarios, y no se ponen de acuerdo |
| `GlobalTimerResolutionRequests` | No hay mediciones que demuestren que mejore los juegos |
| Quitar la moderación de interrupciones | Microsoft la cita para latencia mínima, pero son microsegundos y gasta más procesador |
| Forzar o quitar HAGS | Casi no cambia los fps, y sin él no funciona la generación de fotogramas de DLSS |
| Modo Juego apagado | Según el juego, mejora o empeora |
| BBR2 en la red | Hay casos de conexiones internas del PC que se cuelgan |
| Quitar las protecciones Spectre y Meltdown | Demasiado riesgo para una ganancia que en procesadores modernos no está clara |
| Menú clásico del clic derecho | La actualización de noviembre de 2026 rompió la clave del registro que lo activaba ([Pureinfotech](https://pureinfotech.com/windows-11-classic-context-menu-registry-tweak-broken/)) |
| Quitar WebView2 de la búsqueda | Usa un interruptor interno de Windows, sin soporte, y hay usuarios a los que ya no les funciona |
| `DisablePagingExecutive`, `LargeSystemCache`, quitar el archivo de paginación | Con RAM de sobra no cambia nada; con poca, los programas se cierran |
| Quitar IPv6 | Microsoft lo desaconseja, y hay partes de Windows que lo necesitan |
| Temporizadores con `bcdedit` | Cambian el reloj del PC y pueden dar tirones en vez de quitarlos |
| Prioridades de `Games` en MMCSS | Solo afectan a los programas que lo piden, y no hay mediciones que demuestren una mejora |
| Recuperar el 20 % de la red (QoS) | Es un mito: Windows solo lo reserva cuando algo lo pide |
| Apagar el mantenimiento automático | También apaga el aviso al SSD de lo que está libre (TRIM) |
| Apagar Windows Defender o el actualizador del navegador | Dejan el PC sin protección a cambio de muy poco |
| Apagar servicios que ya vienen en «manual» (`PhoneSvc`, `TapiSrv`, `wisvc`, `wuqisvc`, `RasMan`…) | Solo arrancan si algo los pide: no gastan nada, y apagarlos rompe lo que los necesite |
| Quitar Smart App Control por registro | Puede quedar bloqueado. Hazlo desde Seguridad de Windows > Control de aplicaciones y navegador |
| Teclado táctil y panel de emojis sin precarga (`IsInputAppPreloadEnabled`) | Sin documentar ni medir, y toca la entrada de texto de Windows |
| Políticas contra los «agentes» de IA (`DisableAgentWorkspaces`…) | Microsoft solo las da por válidas en Windows Insider y ediciones de empresa ([Microsoft](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai)) |
| HDR automático apagado | Solo está encendido si lo activas tú, y no hay mediciones fiables de lo que cuesta |
| Comprimir Windows (CompactOS) | Ahorra unos 5 GB de disco, pero el procesador trabaja más para leer cada archivo: lo contrario de lo que se busca aquí ([How-To Geek](https://www.howtogeek.com/windows-11-tools-from-dism-to-compactos-that-free-storage/)) |
| Dejar libre el 20 % del SSD | Con cuatro SSD casi llenos no se midieron diferencias claras en juegos ([Gigazine](https://gigazine.net/gsc_news/en/20261002-test-game-performance-full-ssd/)). El consejo de la app solo avisa por debajo de 15 GB, porque entonces fallan las actualizaciones |
| Excluir los juegos del antivirus | No hay mediciones fiables de que ayude, y deja esa carpeta sin vigilar |
| Apagar los servicios de Bluetooth | Apenas gastan, y un ratón o un teclado Bluetooth deja de funcionar |
| Apagar el servicio de diagnóstico | Rompe los solucionadores de problemas y el botón Comparar |

## Actualizarse solo

Al abrirse, la app lee `descargas/ultima.txt` de este repositorio (`src/Windows/Updater.cs`). Si es más nueva, lo dice arriba; al aceptar descarga el `.exe`, comprueba su SHA-256, ocupa su sitio y se vuelve a abrir. No envía nada del PC, y si algo falla se queda la versión que había. Al pulsar el número de versión se busca a mano.

El SHA-256 detecta descargas dañadas, pero está en el mismo sitio que el `.exe`: quien controle la cuenta de GitHub controla las actualizaciones. Conviene tener activada la verificación en dos pasos.

Para publicar: sube el número en `src/FreedomISO.csproj` y `src/app.manifest`, compila, ejecuta `tools/preparar-version.sh` y sube los cambios de `descargas` a `main`. El `.exe` lleva la versión en el nombre porque GitHub tarda unos minutos en refrescar los archivos: así nadie mezcla el `ultima.txt` de una con el `.exe` de otra. Deja también el de la versión anterior.

## Compilar y probar

Con el SDK de .NET 8 en Windows:

    dotnet build src -c Release
    dotnet test tests

Los guiones de PowerShell se prueban contra un Windows de mentira con `tests/script.ps1` y `tests/tweaks.ps1` (las instrucciones están al principio de cada archivo).

`src/Core` es la lógica (con tests), `src/Windows` es lo que habla con el sistema y el resto de `src` es la interfaz.
