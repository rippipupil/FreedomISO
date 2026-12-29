using System;
using System.Collections.Generic;
using System.Globalization;

namespace FreedomISO.Core;

/// <summary>Las medidas, en palabras: una tarjeta por prueba y lo que solo se arregla fuera de Windows.</summary>
public static class Diagnosis
{
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    /// <summary>Entre dos pruebas iguales siempre baila algo: menos que esto no significa nada.</summary>
    const double Noise = 0.1;

    /// <summary>Desde aquí se nota en juegos y llamadas (nota C o peor en las pruebas de «bufferbloat»).</summary>
    public const double BadRise = 60, FairRise = 30;

    static string N(double value, string format = "0") => value.ToString(format, Spanish);
    static string Speed(double mbps) => mbps < 10 ? N(mbps, "0.0") : N(mbps);

    /// <summary>Lo que sube el ping cuando la conexión está ocupada, en la peor dirección.</summary>
    public static double? Rise(Measures m) => m[Measure.Ping] is not { } ping || m[Measure.PingDown] == null && m[Measure.PingUp] == null ? null
        : Math.Max(0, Math.Max(m[Measure.PingDown] ?? 0, m[Measure.PingUp] ?? 0) - ping);

    /// <summary>El router está a unos metros: si tarda o se pierde algo, el problema está dentro de casa.</summary>
    public static bool ShakyHome(Measures m, bool wireless) => m[Measure.Router] is { } router && (router >= (wireless ? 15 : 4) || m[Measure.RouterJitter] >= (wireless ? 8 : 3) || m[Measure.RouterLoss] >= 5);

    public static bool SlowDisk(Measures m, Machine pc) => !pc.HardDisk && m[Measure.DiskRead] is { } read && read < (pc.Nvme ? 1000 : 250);

    /// <param name="before">La prueba anterior, o null si es la primera.</param>
    public static List<(string Title, string Value, string Note)> Cards(Measures m, Machine pc, bool wireless, Measures? before)
    {
        var cards = new List<(string, string, string)>();

        // Compara con la vez anterior y solo lo cuenta si el cambio es de verdad.
        string Then(Measure what, Func<double, string> show, double least = 0)
        {
            if (before?[what] is not { } old || m[what] is not { } now) return "";
            return Math.Abs(now - old) <= Math.Max(least, Math.Abs(old) * Noise) ? " La vez anterior, casi igual." : $" La vez anterior: {show(old)}.";
        }

        if (m[Measure.Idle] is { } idle)
            cards.Add(("Procesador en reposo", N(idle) + " % ocupado", (idle >= 10 ? "Es mucho para no estar haciendo nada: hay programas trabajando por detrás." : "Bien: casi todo queda libre para lo que abras.") + Then(Measure.Idle, v => N(v) + " %", 3)));
        if (m[Measure.RamLoad] is { } load)
            cards.Add(("RAM en uso", N(load) + " %", (load >= 80 ? "Va muy justa. Windows ya está usando el disco como RAM." : load >= 60 ? "Queda poco margen para juegos o muchas pestañas." : "Hay sitio de sobra.") + Then(Measure.RamLoad, v => N(v) + " %", 3)));
        if (m[Measure.OneCore] is { } one)
            cards.Add(("Un núcleo", N(one) + " puntos", "Lo que más cuenta en muchos juegos y al abrir programas." + Then(Measure.OneCore, v => N(v))));
        if (m[Measure.AllCores] is { } all)
        {
            var drop = m[Measure.Drop];
            cards.Add(("Todos los núcleos", N(all) + " puntos", (drop is not { } d ? "" : d < 10 ? "Aguanta a tope sin frenarse." : $"Tras medio minuto a tope pierde un {N(d)} %: se frena por calor o por límite de energía.") + Then(Measure.AllCores, v => N(v))));
        }
        if (m[Measure.RamCopy] is { } copy)
            cards.Add(("Velocidad de la RAM", N(copy, "0.0") + " GB/s", (m[Measure.RamDelay] is { } delay ? $"Copiando datos. Tarda {N(delay)} ns en responder." : "Copiando datos.") + Then(Measure.RamCopy, v => N(v, "0.0") + " GB/s")));
        if (m[Measure.DiskRead] is { } read)
            cards.Add(("Disco", N(read) + " MB/s", (m[Measure.DiskWrite] is { } write ? $"Leyendo. Escribe a {N(write)} MB/s" : "Leyendo") + (m[Measure.DiskWrite] != null && m[Measure.DiskDelay] is { } wait ? $" y responde en {N(wait, "0.##")} ms. " : ". ") + (pc.HardDisk ? "Es un disco mecánico: es lo que más frena a este PC." : SlowDisk(m, pc) ? "Es poco para un SSD como el tuyo." : "Bien.") + Then(Measure.DiskRead, v => N(v) + " MB/s")));

        if (m[Measure.Router] is { } router)
            cards.Add((wireless ? "Tu Wi-Fi hasta el router" : "Tu cable hasta el router", N(router, router < 10 ? "0.#" : "0") + " ms", (ShakyHome(m, wireless) ? $"Va a tirones: baila {N(m[Measure.RouterJitter] ?? 0, "0.#")} ms" + (m[Measure.RouterLoss] > 0 ? $" y pierde un {N(m[Measure.RouterLoss]!.Value)} % de lo que envía." : ".") : "Estable.") + Then(Measure.Router, v => N(v, "0.#") + " ms", 2)));
        if (m[Measure.Ping] is { } ping)
            cards.Add(("Ping a internet", N(ping) + " ms", (m[Measure.Loss] >= 2 ? $"Se pierde un {N(m[Measure.Loss]!.Value)} % por el camino." : ping >= 60 ? "Alto: suele depender de tu operador o de dónde vives." : "Bien.") + Then(Measure.Ping, v => N(v) + " ms", 5)));
        if (m[Measure.Down] is { } down)
            cards.Add(("Internet", Speed(down) + " Mbps", (m[Measure.Up] is { } up ? $"De bajada. De subida, {Speed(up)} Mbps." : "De bajada.") + Then(Measure.Down, v => Speed(v) + " Mbps")));
        if (Rise(m) is { } rise)
            cards.Add(("Ping con la red ocupada", N(m[Measure.Ping]!.Value + rise) + " ms", (rise >= BadRise ? "Se dispara cuando algo descarga o sube: eso son tirones al jugar." : rise >= FairRise ? "Sube algo cuando la red está ocupada." : "Apenas sube aunque la red esté ocupada.")));
        return cards;
    }

    /// <summary>Lo que se ve en las pruebas y se arregla con las manos, no con un ajuste.</summary>
    public static List<(string Title, string Detail)> Findings(Measures m, Machine pc, bool wireless)
    {
        var found = new List<(string, string)>();
        if (m[Measure.Drop] is { } drop && drop >= (pc.Laptop ? 25 : 15))
            found.Add(("Tu procesador se frena", $"A tope pierde un {N(drop)} % en medio minuto. " + (pc.Laptop ? "En un portátil fino es normal hasta cierto punto, pero ayuda levantarlo por detrás, limpiar las rejillas y jugar enchufado." : "Limpia el polvo, mira que giren los ventiladores y, si el PC tiene años, cambia la pasta térmica.")));
        if (wireless && ShakyHome(m, true))
            found.Add(("El problema está en tu Wi-Fi", "La señal ya va a tirones antes de salir de casa. Acércate al router, usa la red de 5 GHz o, mucho mejor, un cable. Ningún ajuste de Windows compensa una mala señal."));
        if (!wireless && ShakyHome(m, false))
            found.Add(("Revisa el cable o el router", "Por cable, el router debería contestar al momento y no lo hace. Prueba otro cable, otra boca del router y a reiniciarlo."));
        if (Rise(m) is { } rise && rise >= BadRise)
            found.Add(("Activa la prioridad de tráfico en tu router", $"Cuando algo descarga o sube, tu ping sube {N(rise)} ms. Se arregla en el router, con una opción que suele llamarse SQM o QoS. Si no la tiene, no descargues mientras juegas."));
        if (m[Measure.Loss] >= 2 && !ShakyHome(m, wireless))
            found.Add(("Tu conexión pierde datos", "Entre tu PC y el router va bien: se pierden después. Reinicia el router y, si sigue, llama a tu operador."));
        if (SlowDisk(m, pc))
            found.Add(("Tu SSD va por debajo de lo normal", "Puede ser que esté casi lleno, muy caliente o ocupado con otra cosa. Haz sitio, repite la prueba y, si sigue igual, mira su estado con el programa de su marca."));
        return found;
    }
}
