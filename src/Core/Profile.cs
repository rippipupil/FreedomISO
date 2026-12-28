using System.Collections.Generic;
using System.Linq;

namespace FreedomISO.Core;

/// <summary>Una selección hecha para un tipo de uso: los recomendados, con cambios. Solo marca; quien aplica es la persona.</summary>
public sealed class Profile
{
    public string Name { get; }
    /// <summary>En qué se diferencia, para el texto de ayuda del botón.</summary>
    public string Detail { get; }
    public IReadOnlyCollection<string> Tweaks { get; }

    Profile(string name, string detail, string[] add, string[] skip)
    {
        (Name, Detail) = (name, detail);
        Tweaks = TweakCatalog.All.Where(t => t.Recommended).Select(t => t.Id).Except(skip).Concat(add).ToList();
    }

    public static readonly IReadOnlyList<Profile> All = new[]
    {
        new Profile("Cualquier PC", "Lo recomendado para todos.", new string[0], new string[0]),
        new Profile("Juegos", "Lo recomendado, sin grabación de partidas y con el cable de red sin ahorro.", new[] { "grabacion", "cable" }, new string[0]),
        // Los avisos del correo o de Teams en el navegador necesitan que siga abierto, y una pestaña recargada puede perder un formulario.
        new Profile("Trabajo", "Lo recomendado, sin tocar el navegador: conservas sus avisos y las pestañas no se recargan.", new string[0], new[] { "navegadores", "pestanas", "ventana" }),
        new Profile("Portátil", "Lo recomendado, sin subir los Hz para no gastar batería, y con menos efectos.", new[] { "efectos", "explorador" }, new[] { TweakCatalog.Screen }),
    };
}
