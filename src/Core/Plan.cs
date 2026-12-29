using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FreedomISO.Core;

public enum Use { Everything, Games, Work }

/// <summary>Un ajuste elegido para este PC, y por qué.</summary>
public sealed class Pick
{
    public string Id { get; }
    public string Why { get; }
    /// <summary>true: sale marcado. false: solo se propone, porque puede romper algo o depende de ti.</summary>
    public bool Marked { get; }
    public Pick(string id, string why, bool marked) => (Id, Why, Marked) = (id, why, marked);
}

/// <summary>
/// Elige los ajustes para un PC concreto. Solo marca los de riesgo mínimo o bajo; los de riesgo medio los propone sin marcar;
/// los de riesgo alto no los propone nunca.
/// </summary>
public sealed class Plan
{
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    readonly Dictionary<string, Pick> _picks = new();
    public List<Pick> Picks => TweakCatalog.All.Where(t => _picks.ContainsKey(t.Id)).Select(t => _picks[t.Id]).ToList();
    /// <summary>Lo que se ha dejado fuera a propósito en este PC, y el motivo.</summary>
    public List<(string Name, string Why)> Skipped { get; } = new();

    static readonly Dictionary<string, Tweak> Known = TweakCatalog.All.ToDictionary(t => t.Id);

    /// <param name="why">Vacío: vale la explicación normal del ajuste.</param>
    void Add(string why, params string[] ids)
    {
        foreach (var id in ids) _picks[id] = new Pick(id, why, Known[id].Level == Level.Safe);
    }

    void Offer(string why, params string[] ids)
    {
        foreach (var id in ids) if (!_picks.ContainsKey(id)) _picks[id] = new Pick(id, why, false);
    }

    void Skip(string why, params string[] ids)
    {
        foreach (var id in ids) _picks.Remove(id);
        Skipped.Add((Known[ids[0]].Name, why));
    }

    static string N(double value) => value.ToString("0", Spanish);

    /// <param name="wireless">true por Wi-Fi, false por cable, null si no hay red o no se sabe.</param>
    public static Plan For(Machine pc, Measures m, Use use, bool? wireless)
    {
        var plan = new Plan();
        var games = use == Use.Games;
        plan.Add("", TweakCatalog.All.Where(t => t.Recommended).Select(t => t.Id).ToArray());

        // Para qué se usa.
        if (games)
        {
            plan.Add("Has dicho que juegas: nada que interrumpa la partida.", "gamebar", "teclas", "llamadas", "reabrir");
            plan.Add("Has dicho que juegas: grabar por detrás gasta gráfica aunque no lo uses.", "grabacion");
            if (pc.StrongGraphics) plan.Add("Tienes una gráfica dedicada: si tu monitor es G-Sync o FreeSync, lo aprovechan más juegos.", "vrr");
            if (pc.TwoGraphics && pc.Laptop) plan.Add("Tienes dos gráficas: así ningún juego acaba en la lenta.", "juegos-grafica");
            if (pc.Laptop) plan.Offer("Mejora la puntería con ratón. Con el panel táctil es incómodo: tú decides.", "raton");
            else plan.Add("Has dicho que juegas: el puntero se mueve siempre igual. Los primeros días se hace raro.", "raton");
        }
        if (use == Use.Work)
        {
            plan.Add("Has dicho que trabajas con él: sin reinicios a media jornada y con cierre rápido de lo que se cuelgue.", "reinicios", "finalizar");
            plan.Skip("Los avisos del correo o de Teams en el navegador lo necesitan abierto, y una pestaña recargada puede perder un formulario.", "navegadores", "pestanas", "ia-navegador");
            plan._picks.Remove("ventana");
        }

        // Portátil o sobremesa.
        var hot = m[Measure.Drop] is { } drop && drop >= (pc.Laptop ? 25 : 15);
        if (pc.Laptop)
        {
            plan.Add("Es un portátil: el buscador deja de gastar batería.", "indice-bateria");
            plan.Add("Es un portátil: no se calienta ni gasta dentro de la mochila.", "dormido");
            plan.Offer("Es un portátil: menos calor y ruido sin enchufar, a cambio de ir más lento. Tú decides.", "turbo-bateria");
            if (!games) plan.Skip("En un portátil, más Hz gastan más batería. Si lo usas casi siempre enchufado, ponlo tú.", TweakCatalog.Screen);
            plan.Skipped.Add((Known["energia"].Name, "En un portátil da más calor y menos batería a cambio de muy poco."));
        }
        else
        {
            plan.Add("Es un PC de sobremesa, siempre enchufado: no gana nada con que los USB se duerman.", "usb");
            plan.Skipped.Add((Known["energia"].Name, "Gasta y calienta más, y algunos procesadores nuevos van mejor con el plan normal."));
        }
        if (hot) plan.Skip($"Tu procesador ya se frena un {N(m[Measure.Drop]!.Value)} % a tope. Pedirle más solo daría más calor.", "modo-energia");
        else if (!pc.Laptop || games) plan.Add(m[Measure.Drop] is { } fall ? $"A tope solo pierde un {N(fall)} %: tu refrigeración da margen para que acelere antes." : "Enchufado, el procesador acelera antes.", "modo-energia");

        // RAM.
        var load = m[Measure.RamLoad];
        if (pc.LowRam || load >= 75)
        {
            var why = pc.LowRam ? $"Tienes {N(pc.RamGb)} GB de RAM: cada proceso de menos cuenta." : $"Tu RAM está al {N(load!.Value)} % sin hacer nada: cada proceso de menos cuenta.";
            plan.Add(why, "explorador", "precarga", "edge-ligero", "office", "reabrir");
            if (use != Use.Work) plan.Add(why, "ia-navegadores", "anticipar");
            plan.Offer(why + " Apágalo solo si no buscas archivos a menudo.", "indice");
            plan.Offer(why + " Cerrado no te llegan mensajes.", "discord");
        }

        // Procesador.
        var busy = m[Measure.Idle] >= 10;
        if (pc.WeakProcessor || busy)
        {
            var why = busy ? $"Tu procesador está al {N(m[Measure.Idle]!.Value)} % sin hacer nada: menos tareas por detrás." : $"Tu procesador tiene {pc.Threads} hilos: menos tareas por detrás.";
            plan.Add(why, "inventario", "repasos", "marcas", "salud", "sobrantes");
            plan.Offer(why + " Los análisis tardan más en acabar.", "antivirus");
        }
        if (pc.LowRam || pc.WeakProcessor || pc.Graphics.Count > 0 && !pc.StrongGraphics && games)
            plan.Add("Tu PC va justo: la gráfica trabaja menos para dibujar el escritorio.", "efectos", "detalles");

        // Disco.
        if (pc.HardDisk)
        {
            plan.Add("Windows está en un disco mecánico: se ahorra leer cada archivo al abrir una carpeta.", "carpetas");
            plan.Offer("Windows está en un disco mecánico: el buscador lo tiene ocupado a ratos. Buscar será más lento.", "indice");
            plan.Offer("Windows está en un disco mecánico: desfragmentarlo ayuda, pero puede tardar horas.", "optimizar");
            plan.Skipped.Add((Known["espera"].Name, "Con un disco mecánico, abrirlo todo a la vez al encender lo atasca."));
        }
        else
        {
            if (pc.Threads >= 8 && !pc.LowRam && m[Measure.DiskRead] is { } read && read >= 250) plan.Add($"Tu disco lee a {N(read)} MB/s: puede abrir los programas de inicio sin hacer cola.", "espera");
            if (Diagnosis.SlowDisk(m, pc)) plan.Add($"Tu SSD solo lee a {N(m[Measure.DiskRead]!.Value)} MB/s. Avisarle de lo que está libre puede ayudar.", "optimizar");
        }
        if (pc.Sata && pc.StuckDays > 1) plan.Add($"Un disco se ha quedado sin contestar {pc.StuckDays} días este mes. Este ahorro es una causa conocida.", "disco-sata");
        if (pc.LittleSpace)
        {
            var why = $"Solo quedan {N(pc.FreeGb)} GB libres en el disco de Windows.";
            plan.Add(why + " Borra restos de actualizaciones; tarda unos minutos.", "componentes");
            plan.Add(why + " Así se va limpiando solo.", "sensor");
            plan.Offer(why + " Suele ser lo que más ocupa, si existe.", "windows-viejo");
            plan.Offer(why + " Mira antes que no haya nada que quieras.", TweakCatalog.RecycleBin);
            if (!pc.Laptop) plan.Offer(why + " Un PC de sobremesa casi nunca hiberna.", "hibernacion-media");
        }

        // Red.
        var rise = Diagnosis.Rise(m);
        if (rise >= Diagnosis.FairRise) plan.Add($"Tu ping sube {N(rise!.Value)} ms cuando algo usa la red: Windows no debe acapararla.", "limite", "subir");
        else if (m[Measure.Down] is { } down && down < 50) plan.Add($"Tu internet baja a {N(down)} Mbps: Windows no debe acapararlo.", "limite", "subir");
        if (wireless == true)
        {
            if (Diagnosis.ShakyHome(m, true)) plan.Add("Tu Wi-Fi no va estable: la red de 5 GHz suele tener menos interferencias.", "banda");
            if (Diagnosis.ShakyHome(m, true)) plan.Offer($"Tu Wi-Fi baila {(m[Measure.RouterJitter] ?? 0).ToString("0.#", Spanish)} ms hasta el router. Puede ayudar si la antena se duerme" + (pc.Laptop ? ", a cambio de batería." : "."), "wifi");
            else if (m[Measure.Router] != null) plan.Skipped.Add((Known["wifi"].Name, "Tu Wi-Fi ya contesta estable: no ganarías nada."));
        }
        else if (wireless == false && (games || Diagnosis.ShakyHome(m, false)))
        {
            plan.Add("Vas por cable: la tarjeta de red no se duerme entre paquetes.", "cable");
            if (Diagnosis.ShakyHome(m, false)) plan.Add("Tu cable va a tirones hasta el router: se quitan los ahorros que pueden causarlo.", "cable-verde", "red-despierta");
        }
        if (m[Measure.Ping] != null) plan.Offer("Mide varios y solo cambia si otro gana claramente. Abre antes las webs; no baja el ping de los juegos.", "dns");

        plan.Skipped.Add((Known["integridad"].Name + " y los demás de riesgo alto", "Dan algo de velocidad a cambio de seguridad. Están en Optimizar si los quieres, pero no los elijo por ti."));
        return plan;
    }
}
