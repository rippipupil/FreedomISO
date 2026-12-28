# FreedomISO

**Descargar:** [FreedomISO.zip](https://raw.githubusercontent.com/rippipupil/FreedomISO/main/descargas/FreedomISO.zip). Saca el `.exe` a una carpeta y ábrelo desde ahí.

Para Windows 11 (Home y Pro). Quita programas, decide qué arranca con el PC y pone ajustes de rendimiento, todo con interruptores.

- `FreedomISO.exe` abre la app. No se instala ni necesita nada más. Pide permiso de administrador.
- `FreedomISO.exe --demo` usa datos inventados: sirve para probarla sin tocar el PC.

## Programas

- **Apps de Windows:** quita la app a tu usuario y luego, con PowerShell, la copia de fábrica y la de los demás usuarios. Si está bloqueada, la desbloquea y repite. Al final comprueba que ya no está.
- **Programas:** los cierra si están abiertos y los desinstala en silencio. Si eso falla, abre su desinstalador normal.
- **No enseña** lo que rompería Windows 11: Microsoft Store, Seguridad de Windows, WebView2 y componentes del sistema.
- Las etiquetas salen de `src/Core/Catalog.cs`, una lista escrita a mano.

## Arranque

Enciende y apaga lo que se abre con Windows, igual que el Administrador de tareas: registro, carpeta Inicio y apps de la Store. No borra nada.

## Optimizar

Los ajustes están en `src/Core/TweakCatalog.cs`. Antes de cambiar algo, el valor anterior se guarda en `HKLM\SOFTWARE\FreedomISO`; al apagar el interruptor se devuelve tal cual. Si un ajuste falla a medias, se deshace solo. Antes del primer cambio se intenta crear un punto de restauración.

No tienen vuelta atrás: las dos limpiezas de disco y las capturas que Recall tuviera guardadas.

**Monitor a su máxima velocidad** es el único ajuste que pregunta después: si nadie contesta en 15 segundos, la pantalla vuelve a como estaba.

**Elegir para** marca de golpe los ajustes de un perfil (Cualquier PC, Juegos, Trabajo o Portátil). Solo marca: no aplica ni apaga nada, y nunca elige los de «Cuidado» o «Extremo». Están en `src/Core/Profile.cs`.

**Comparar** enseña el antes y el después: el tiempo de arranque que apunta el propio Windows (suceso 100 de Diagnostics-Performance, el valor central de los últimos 5 de cada lado), la RAM y los procesos. «Empezar de cero» guarda un punto de partida nuevo, para probar un ajuste suelto.

**Consejos** (el botón junto a la RAM): lo que la app ve en tu PC pero no puede cambiar, como una versión anterior de Windows, la RAM por debajo de su velocidad o un disco mecánico. Las reglas están en `src/Core/Advice.cs`.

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
| Controlador NVMe nativo por registro | En compilaciones nuevas ya no funciona, y Microsoft aún no lo da por bueno en Windows 11 |
| `GlobalTimerResolutionRequests` | No hay mediciones que demuestren que mejore los juegos |
| Quitar la moderación de interrupciones | Microsoft la cita para latencia mínima, pero son microsegundos y gasta más procesador |
| Forzar o quitar HAGS | Casi no cambia los fps, y sin él no funciona la generación de fotogramas de DLSS |
| Modo Juego apagado | Según el juego, mejora o empeora |
| BBR2 en la red | Hay casos de conexiones internas del PC que se cuelgan |
| Quitar las protecciones Spectre y Meltdown | Demasiado riesgo para una ganancia que en procesadores modernos no está clara |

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
