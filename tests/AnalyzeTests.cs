using System;
using System.Collections.Generic;
using System.Linq;
using FreedomISO.Core;
using Xunit;

public class AnalyzeTests
{
    static Machine Pc(params string[] facts) => Machine.Read(facts.Select(f => "DATO\t" + f.Replace('|', '\t')));
    static readonly string[] Tower = { "equipo|ASUS~System Product Name~1", "caja|3", "nucleos|AMD Ryzen 7 7800X3D 8-Core Processor~8~16", "ram|17179869184~6000~6000~8", "ram|17179869184~6000~6000~8",
        "grafica|NVIDIA GeForce RTX 4070~2560~oem1.inf", "almacen|Samsung SSD 990 PRO 1TB~NVMe~SSD~1000204886016", "libre|536870912000" };
    static readonly string[] Small = { "equipo|HP~HP Laptop 15~2", "caja|10", "bateria|1", "nucleos|Intel(R) Celeron(R) N4020 CPU @ 1.10GHz~2~2", "ram|4294967296~2400~2400~12", "grafica|Intel(R) UHD Graphics 600~1366~oem1.inf",
        "almacen|TOSHIBA MQ04~SATA~HDD~1000204886016", "libre|21474836480", "carga|41000~20500" };
    static Measures Seen(params (Measure What, double Value)[] values) { var m = new Measures(); foreach (var (what, value) in values) m[what] = value; return m; }
    static Dictionary<string, Pick> Picks(Machine pc, Measures m, Use use = Use.Everything, bool? wireless = null) => Plan.For(pc, m, use, wireless).Picks.ToDictionary(p => p.Id);

    [Fact]
    public void Understands_a_tower_and_a_laptop()
    {
        var tower = Pc(Tower);
        Assert.False(tower.Laptop); Assert.Equal("AMD Ryzen 7 7800X3D", tower.Processor); Assert.Equal((8, 16), (tower.Cores, tower.Threads));
        Assert.Equal(32, tower.RamGb); Assert.True(tower.Nvme && tower.StrongGraphics && !tower.HardDisk && !tower.LittleSpace); Assert.Null(tower.Battery); Assert.Equal("", tower.Model);
        var small = Pc(Small);
        Assert.True(small.Laptop && small.LowRam && small.WeakProcessor && small.HardDisk && small.LittleSpace); Assert.Equal("Intel Celeron N4020", small.Processor); Assert.Equal(50, small.Battery!.Value, 1); Assert.False(small.StrongGraphics);
    }

    [Theory]
    [InlineData("caja|3", true, "1", false)] // un SAI sale como batería
    [InlineData("caja|31", false, "1", true)]
    [InlineData("caja|1", true, "0", true)]
    [InlineData("caja|1", false, "2", true)]
    [InlineData("caja|1", false, "1", false)]
    public void The_case_decides_if_it_is_a_laptop(string shape, bool battery, string kind, bool laptop) =>
        Assert.Equal(laptop, Pc(new[] { shape, "equipo|A~B~" + kind }.Concat(battery ? new[] { "bateria|1" } : new string[0]).ToArray()).Laptop);

    [Fact]
    public void An_unknown_pc_still_gets_the_basics()
    {
        var plan = Plan.For(Pc(), new Measures(), Use.Everything, null);
        Assert.All(TweakCatalog.All.Where(t => t.Recommended), t => Assert.Contains(plan.Picks, p => p.Id == t.Id && p.Marked));
        Assert.Empty(Diagnosis.Cards(new Measures(), Pc(), false, null)); Assert.Empty(Diagnosis.Findings(new Measures(), Pc(), false));
        Assert.Single(Pc().Cards(new (int, int)[0]));
    }

    public static IEnumerable<object[]> Everything()
    {
        var bad = Seen((Measure.Idle, 30), (Measure.RamLoad, 90), (Measure.Drop, 40), (Measure.DiskRead, 90), (Measure.Router, 30), (Measure.RouterJitter, 20), (Measure.RouterLoss, 9), (Measure.Ping, 80), (Measure.Loss, 5), (Measure.Down, 8), (Measure.PingDown, 400));
        var good = Seen((Measure.Idle, 1), (Measure.RamLoad, 20), (Measure.Drop, 2), (Measure.DiskRead, 6000), (Measure.Router, 1), (Measure.RouterJitter, 0.2), (Measure.RouterLoss, 0), (Measure.Ping, 10), (Measure.Loss, 0), (Measure.Down, 900), (Measure.PingDown, 14));
        foreach (var pc in new[] { Tower, Small, new string[0] }) foreach (var m in new[] { bad, good, new Measures() }) foreach (Use use in Enum.GetValues(typeof(Use))) foreach (var net in new bool?[] { true, false, null }) yield return new object[] { pc, m.Encode(), use, net! };
    }

    [Theory]
    [MemberData(nameof(Everything))]
    public void Never_marks_anything_that_can_break_something(string[] facts, string measures, Use use, bool? wireless)
    {
        var (pc, m) = (Pc(facts), Measures.Decode(measures));
        var plan = Plan.For(pc, m, use, wireless);
        var known = TweakCatalog.All.ToDictionary(t => t.Id);
        Assert.All(plan.Picks, p => { Assert.NotEqual(Level.Extreme, known[p.Id].Level); Assert.True(!p.Marked || known[p.Id].Level == Level.Safe, p.Id); });
        Assert.Equal(plan.Picks.Count, plan.Picks.Select(p => p.Id).Distinct().Count());
        // Lo descartado no puede salir también elegido, y todo cabe en su tarjeta.
        Assert.DoesNotContain(plan.Picks, p => plan.Skipped.Any(s => s.Name == known[p.Id].Name));
        Assert.All(plan.Picks, p => { Assert.True(p.Why.Length <= 130, $"{p.Why.Length}: {p.Why}"); Assert.True(p.Why.Length == 0 || p.Why.EndsWith(".") && !p.Why.EndsWith(".."), p.Why); });
        var texts = Diagnosis.Cards(m, pc, wireless == true, m).Select(c => c.Note).Concat(Diagnosis.Findings(m, pc, wireless == true).Select(f => f.Detail)).Concat(plan.Skipped.Select(s => s.Why));
        Assert.All(texts, t => { Assert.EndsWith(".", t); Assert.DoesNotContain("..", t); Assert.DoesNotContain("  ", t); });
    }

    [Fact]
    public void A_gaming_tower_and_a_small_laptop_get_different_plans()
    {
        var tower = Picks(Pc(Tower), Seen((Measure.Drop, 3), (Measure.DiskRead, 6000), (Measure.Idle, 2), (Measure.RamLoad, 22), (Measure.Router, 0.6), (Measure.RouterJitter, 0.1)), Use.Games, false);
        Assert.All(new[] { "modo-energia", "raton", "vrr", "grabacion", "espera", "cable", "usb", "pantalla" }, id => Assert.True(tower[id].Marked, id));
        Assert.All(new[] { "explorador", "efectos", "indice", "dormido", "carpetas", "cable-verde", "wifi" }, id => Assert.False(tower.ContainsKey(id), id));

        var small = Picks(Pc(Small), Seen((Measure.Drop, 35), (Measure.DiskRead, 95), (Measure.Idle, 18), (Measure.RamLoad, 82)), Use.Everything, true);
        Assert.All(new[] { "explorador", "efectos", "dormido", "indice-bateria", "carpetas", "inventario", "componentes" }, id => Assert.True(small[id].Marked, id));
        Assert.All(new[] { "modo-energia", "espera", "pantalla", "energia", "usb", "cable" }, id => Assert.False(small.ContainsKey(id), id));
        Assert.False(small["indice"].Marked); Assert.Contains("4 GB", small["explorador"].Why);
    }

    [Fact]
    public void Picks_what_fixes_each_pc()
    {
        var laptop = Small.Concat(new[] { "grafica|NVIDIA GeForce RTX 3050 Laptop GPU~0~oem2.inf", "reintento|20261201", "reintento|20261209" }).ToArray();
        var shaky = Seen((Measure.Router, 12), (Measure.RouterJitter, 22), (Measure.RouterLoss, 6));
        var picks = Picks(Pc(laptop), shaky, Use.Games, true);
        Assert.All(new[] { "juegos-grafica", "disco-sata", "banda" }, id => Assert.True(picks[id].Marked, id)); Assert.False(picks["turbo-bateria"].Marked);
        Assert.All(new[] { "juegos-grafica", "disco-sata", "banda" }, id => Assert.False(Picks(Pc(Small), new Measures(), Use.Games, true).ContainsKey(id), id));
        Assert.All(new[] { "juegos-grafica", "disco-sata", "banda", "turbo-bateria" }, id => Assert.False(Picks(Pc(Tower), shaky, Use.Games, false).ContainsKey(id), id));
    }

    [Fact]
    public void Work_keeps_the_browser_as_it_is()
    {
        var picks = Picks(Pc(Small), new Measures(), Use.Work);
        Assert.All(new[] { "navegadores", "pestanas", "ia-navegador", "ia-navegadores", "anticipar" }, id => Assert.False(picks.ContainsKey(id), id));
        Assert.True(picks["reinicios"].Marked);
    }

    [Fact]
    public void Blames_the_wifi_or_the_line_but_not_both()
    {
        string[] Titles(bool wireless, params (Measure, double)[] m) => Diagnosis.Findings(Seen(m), Pc(Tower), wireless).Select(f => f.Title).ToArray();
        Assert.Equal(new[] { "El problema está en tu Wi-Fi" }, Titles(true, (Measure.Router, 12), (Measure.RouterJitter, 22), (Measure.RouterLoss, 6), (Measure.Ping, 40), (Measure.Loss, 7)));
        Assert.Equal(new[] { "Tu conexión pierde datos" }, Titles(false, (Measure.Router, 0.5), (Measure.RouterJitter, 0.1), (Measure.RouterLoss, 0), (Measure.Ping, 40), (Measure.Loss, 7)));
        Assert.Equal(new[] { "Activa la prioridad de tráfico en tu router" }, Titles(false, (Measure.Ping, 20), (Measure.PingDown, 25), (Measure.PingUp, 95)));
        Assert.Empty(Titles(false, (Measure.Ping, 20), (Measure.PingDown, 30), (Measure.PingUp, 28)));
    }

    [Fact]
    public void Tells_a_real_change_from_noise()
    {
        string Note(double now, double before) => Diagnosis.Cards(Seen((Measure.DiskRead, now)), Pc(Tower), false, Seen((Measure.DiskRead, before))).Single().Note;
        Assert.EndsWith("La vez anterior, casi igual.", Note(3000, 3100)); Assert.EndsWith("La vez anterior: 1500 MB/s.", Note(3000, 1500));
        Assert.DoesNotContain("vez anterior", Diagnosis.Cards(Seen((Measure.DiskRead, 3000)), Pc(Tower), false, null).Single().Note);
    }

    [Fact]
    public void Measures_survive_being_saved()
    {
        var m = Seen((Measure.Idle, 1.5), (Measure.Down, 940.12)); m[Measure.Ping] = null; m[Measure.Up] = double.NaN;
        var back = Measures.Decode(m.Encode() + "|Raro=3|999=1|Ping=hola|");
        Assert.Equal((1.5, 940.12), (back[Measure.Idle]!.Value, back[Measure.Down]!.Value)); Assert.Null(back[Measure.Ping]); Assert.Null(back[Measure.Up]); Assert.Equal(m.Encode(), back.Encode());
    }

    [Fact]
    public void Sees_a_processor_that_slows_down()
    {
        Assert.Equal(30, Measures.Fall(new double[] { 60, 100, 100, 100, 90, 80, 70, 70, 70, 70, 70 })!.Value, 3);
        Assert.Equal(0, Measures.Fall(Enumerable.Repeat(5.0, 12).ToList())); Assert.Null(Measures.Fall(new double[] { 1, 2, 3 }));
        Assert.Equal(2, Measures.Middle(new double[] { 1, 900, 2 })); Assert.Null(Measures.Middle(new double[0])); Assert.Equal(10, Measures.Shake(new double[] { 10, 20, 10 }));
    }

    [Theory]
    [InlineData(Level.Safe, "", Risk.Minimal)] [InlineData(Level.Safe, "x", Risk.Low)] [InlineData(Level.Careful, "x", Risk.Medium)] [InlineData(Level.Extreme, "x", Risk.High)]
    public void Names_the_risk(Level level, string cost, string risk) => Assert.StartsWith(risk + ".", Risk.Explain(new SwitchItem { Level = level, Cost = cost }));
}
