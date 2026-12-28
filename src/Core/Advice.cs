using System.Collections.Generic;
using System.Globalization;
using System.Linq;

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

    /// <param name="output">Líneas "DATO, clave, valor" de <see cref="TweakScript.Facts"/>.</param>
    public static List<Advice> From(IEnumerable<string> output)
    {
        var facts = output.Select(l => l.Split('\t')).Where(p => p.Length == 3 && p[0] == "DATO").ToLookup(p => p[1], p => p[2]);
        var advice = new List<Advice>();

        if (int.TryParse(facts["version"].FirstOrDefault(), out var build) && build is >= 22000 and < Build26H2)
            advice.Add(new Advice("Pásate a Windows 11 26H2", "Tienes una versión anterior. La 26H2 gestiona mejor la memoria: en varias pruebas usa entre 1 y 2 GB menos recién encendido, aunque no en todos los PC. Es gratis", true));

        if (facts["disco"].Contains("HDD"))
            advice.Add(new Advice("Pasa Windows a un SSD", "Lo tienes en un disco duro mecánico. Es el cambio que más se nota en todo el PC, por encima de cualquier ajuste"));
        // En un disco mecánico el cifrado no se nota, y los procesadores más nuevos lo hacen por hardware.
        else if (facts["cifrado"].Any(c => c.StartsWith("FullyEncrypted~") && c.IndexOf("Hardware", System.StringComparison.OrdinalIgnoreCase) < 0))
            advice.Add(new Advice("Tu disco está cifrado", "Protege tus archivos si te roban el PC, pero puede frenar un SSD rápido: en una prueba, hasta un 45 %. Si tu PC no sale de casa, puedes quitarlo en Configuración > Privacidad y seguridad > Cifrado de dispositivo"));

        // capacidad ~ velocidad que admite ~ velocidad a la que va ~ formato (8: PC de sobremesa, 12: portátil; el resto va soldada)
        var modules = facts["ram"].Select(r => r.Split('~').Select(n => long.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0).ToArray()).Where(m => m.Length == 4 && m[0] > 0).ToList();
        var slow = modules.FirstOrDefault(m => m[2] > 0 && m[2] < m[1] * 0.95);
        if (slow != null)
            advice.Add(new Advice("Sube la velocidad de tu RAM", $"Va a {slow[2]} y admite {slow[1]}. Se activa en la BIOS con la opción XMP o EXPO. En juegos puede dar desde nada hasta casi un 20 % más de fps"));
        if (modules.Count == 1 && modules[0][3] is 8 or 12)
            advice.Add(new Advice("Pon un segundo módulo de RAM", "Solo tienes uno, y con dos iguales trabajan a la vez. En algunos juegos los tirones bajan mucho; en otros no cambia nada"));

        if (facts["cable"].Any(c => c == "100000000"))
            advice.Add(new Advice("Revisa el cable de red", "Tu conexión por cable va a 100 Mbps cuando casi todas llegan a 1.000. Suele ser un cable viejo o dañado, o la boca del router"));

        if (facts["nvidia"].Any())
            advice.Add(new Advice("Apaga los filtros de NVIDIA App", "En algunos juegos han llegado a quitar entre un 10 y un 15 % de fps. Están en Ajustes > Funciones > Superposición > Filtros de juego y modo Foto"));
        return advice;
    }
}
