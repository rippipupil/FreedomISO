using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace FreedomISO.Core;

/// <summary>Qué PC es: lo que cuentan <see cref="TweakScript.Facts"/> y <see cref="TweakScript.Parts"/>, ya entendido.</summary>
public sealed class Machine
{
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    const double Giga = 1073741824;

    /// <summary>Formas de caja que son de un portátil o una tableta (SMBIOS, tabla 17).</summary>
    static readonly HashSet<string> Portable = new() { "8", "9", "10", "11", "12", "14", "30", "31", "32" };
    static readonly HashSet<string> Fixed = new() { "3", "4", "5", "6", "7", "13", "15", "16", "23", "24", "34", "35", "36" };

    public bool Laptop { get; private set; }
    public string Model { get; private set; } = "";
    public string Processor { get; private set; } = "";
    public int Cores { get; private set; }
    public int Threads { get; private set; }
    public double RamGb { get; private set; }
    public int RamModules { get; private set; }
    public long RamSpeed { get; private set; }
    public List<string> Graphics { get; } = new();
    public bool StrongGraphics { get; private set; }
    /// <summary>Una gráfica potente y otra integrada: algún juego puede acabar en la que no es.</summary>
    public bool TwoGraphics { get; private set; }
    public string Disk { get; private set; } = "";
    public bool HardDisk { get; private set; }
    public bool Nvme { get; private set; }
    public bool Sata { get; private set; }
    /// <summary>En cuántos días distintos del último mes se quedó un disco sin contestar.</summary>
    public int StuckDays { get; private set; }
    public double DiskGb { get; private set; }
    public double FreeGb { get; private set; }
    /// <summary>% de la carga de fábrica que le queda a la batería, o null.</summary>
    public double? Battery { get; private set; }
    public bool LowRam => RamGb is > 0 and <= 8.5;
    /// <summary>Hoy, un procesador de 4 hilos o menos se llena con cualquier cosa de fondo.</summary>
    public bool WeakProcessor => Threads is > 0 and <= 4;
    public bool LittleSpace => FreeGb > 0 && (FreeGb < 30 || DiskGb > 0 && FreeGb < DiskGb * 0.12);

    const string Strong = @"NVIDIA|GeForce|Radeon.* RX|Arc.* [AB]\d{3}";
    static double Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0;
    static string Tidy(string text) => Regex.Replace(Regex.Replace(text, @"\((R|TM|C)\)|\bCPU\b|\b\d+-Core Processor\b|\bProcessor\b", " ", RegexOptions.IgnoreCase), @"\s+", " ").Trim();

    public static Machine Read(IEnumerable<string> output)
    {
        var facts = output.Select(l => l.Split('\t')).Where(p => p.Length == 3 && p[0] == "DATO").ToLookup(p => p[1], p => p[2]);
        List<string[]> Parts(string key, int count) => facts[key].Select(f => f.Split('~')).Where(p => p.Length == count).ToList();
        var pc = new Machine();

        var shape = facts["caja"].SelectMany(c => c.Split(' ')).ToList();
        var kind = Parts("equipo", 3).FirstOrDefault();
        // Un SAI también sale como batería: si la caja dice que es de sobremesa, manda la caja.
        pc.Laptop = shape.Any(Portable.Contains) || !shape.Any(Fixed.Contains) && (kind?[2] == "2" || facts["bateria"].Any());
        if (kind != null)
        {
            var model = Tidy(kind[0] + " " + kind[1]);
            pc.Model = Regex.IsMatch(model, "System manufacturer|O\\.E\\.M|Default string|System Product Name", RegexOptions.IgnoreCase) ? "" : model;
        }

        if (Parts("nucleos", 3).FirstOrDefault() is { } cpu) (pc.Processor, pc.Cores, pc.Threads) = (Regex.Replace(Tidy(cpu[0]), @"\s*@.*$", ""), (int)Number(cpu[1]), (int)Number(cpu[2]));

        var modules = facts["ram"].Select(r => r.Split('~')).Where(p => p.Length == 4 && Number(p[0]) > 0).ToList();
        (pc.RamGb, pc.RamModules) = (modules.Sum(m => Number(m[0])) / Giga, modules.Count);
        if (modules.Count > 0) pc.RamSpeed = (long)modules.Min(m => Number(m[2]));
        if (pc.RamGb == 0) pc.RamGb = Number(facts["ramtotal"].FirstOrDefault() ?? "") / Giga;

        foreach (var card in Parts("grafica", 3).Where(c => c[0].Length > 0 && !c[0].StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)))
        {
            pc.Graphics.Add(Tidy(card[0]));
            pc.StrongGraphics |= Regex.IsMatch(card[0], Strong, RegexOptions.IgnoreCase);
        }

        pc.TwoGraphics = pc.StrongGraphics && Parts("grafica", 3).Any(c => !Regex.IsMatch(c[0], Strong, RegexOptions.IgnoreCase) && Regex.IsMatch(c[0], "Intel|AMD|Radeon", RegexOptions.IgnoreCase));

        if (Parts("almacen", 4).FirstOrDefault() is { } disk) (pc.Disk, pc.Nvme, pc.Sata, pc.HardDisk, pc.DiskGb) = (Tidy(disk[0]), disk[1] == "NVMe", disk[1] == "SATA", disk[2] == "HDD", Number(disk[3]) / Giga);
        pc.StuckDays = facts["reintento"].Distinct().Count();
        pc.HardDisk |= facts["disco"].Contains("HDD");
        pc.FreeGb = Number(facts["libre"].FirstOrDefault() ?? "") / Giga;

        if (Parts("carga", 2).FirstOrDefault() is { } charge && Number(charge[0]) > 0 && Number(charge[1]) > 0 && pc.Laptop) pc.Battery = Math.Min(100, Number(charge[1]) / Number(charge[0]) * 100);
        return pc;
    }

    /// <summary>Tarjetas de «Tu PC»: qué es, cuál es y un detalle.</summary>
    public List<(string Title, string Value, string Note)> Cards(IEnumerable<(int Now, int Best)> screens)
    {
        static string Gigabytes(double gb) => (gb >= 1000 ? (gb / 1024).ToString("0.#", Spanish) + " TB" : gb.ToString("0", Spanish) + " GB");
        var cards = new List<(string, string, string)> { ("Tipo de equipo", Laptop ? "Portátil" : "PC de sobremesa", Model) };
        if (Processor.Length > 0) cards.Add(("Procesador", Processor, Cores > 0 ? $"{Cores} núcleos y {Threads} hilos" : ""));
        if (Graphics.Count > 0) cards.Add(("Gráfica", Graphics.OrderByDescending(g => Regex.IsMatch(g, "NVIDIA|GeForce|RX|Arc")).First(), StrongGraphics ? "Dedicada: sirve para jugar" : "Integrada: comparte la RAM del PC"));
        if (RamGb > 0) cards.Add(("RAM", Gigabytes(RamGb), RamModules == 0 ? "" : (RamModules == 1 ? "1 módulo" : RamModules + " módulos") + (RamSpeed > 0 ? $" a {RamSpeed} MT/s" : "")));
        if (Disk.Length > 0 || HardDisk) cards.Add(("Disco de Windows", HardDisk ? "Disco duro mecánico" : Nvme ? "SSD NVMe" : "SSD", string.Join(". ", new[] { Disk, FreeGb > 0 ? $"{Gigabytes(FreeGb)} libres" + (DiskGb > 0 ? $" de {Gigabytes(DiskGb)}" : "") : "" }.Where(t => t.Length > 0))));
        var hz = screens.Where(s => s.Now > 1).ToList();
        if (hz.Count > 0) cards.Add((hz.Count == 1 ? "Pantalla" : "Pantallas", string.Join(" y ", hz.Select(s => s.Now + " Hz")), hz.All(s => s.Now == s.Best) ? "Al máximo que admite" : "Admite hasta " + hz.Max(s => s.Best) + " Hz"));
        if (Battery is { } left) cards.Add(("Batería", left.ToString("0", Spanish) + " %", "Lo que aguanta comparada con cuando era nueva"));
        return cards;
    }
}
