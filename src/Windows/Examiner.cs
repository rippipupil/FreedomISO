using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Una prueba de Analizar.</summary>
sealed class ExamStep
{
    public string Name { get; }
    public string Doing { get; }
    public Action<IProgress<int>, CancellationToken> Run { get; }
    public ExamStep(string name, string doing, Action<IProgress<int>, CancellationToken> run) => (Name, Doing, Run) = (name, doing, run);
}

sealed class Examination
{
    public Measures Measures { get; } = new();
    public List<string> Facts { get; } = new();
    public List<(int Now, int Best)> Screens { get; } = new();
    public bool? Wireless { get; set; }
}

interface IExaminer
{
    /// <summary>false en la demostración: no se guarda nada.</summary>
    bool Real { get; }
    bool Metered { get; }
    bool OnBattery { get; }
    /// <summary>Empieza un análisis nuevo. Las pruebas van de una en una: a la vez se estorbarían.</summary>
    List<ExamStep> Steps(bool internet);
    Examination Result { get; }
}

sealed class Examiner : IExaminer
{
    public bool Real => true;
    public bool Metered => NetBench.Metered();
    public bool OnBattery => Vitals.OnBattery;
    public Examination Result { get; private set; } = new();

    public List<ExamStep> Steps(bool internet)
    {
        var seen = Result = new Examination();
        var steps = new List<ExamStep>
        {
            new("Piezas del PC", "Mirando qué lleva dentro…", (progress, _) =>
            {
                progress.Report(5);
                seen.Facts.AddRange(PowerShell.RunAsync(TweakScript.Parts).GetAwaiter().GetResult());
                progress.Report(35);
                seen.Facts.AddRange(PowerShell.RunAsync(TweakScript.Facts).GetAwaiter().GetResult());
                try { seen.Screens.AddRange(Screens.Read().Values); }
                catch (Exception e) { RunLog.Add($"Pantallas: {e.Message}"); }
            }),
            new("En reposo", "Mirando cuánto gasta sin hacer nada…", (progress, stop) => Bench.Idle(seen.Measures, progress, stop)),
            new("Procesador", "Un núcleo, y luego todos a tope para ver si se frena…", (progress, stop) => Bench.Processor(seen.Measures, progress, stop)),
            new("RAM", "Copiando datos y midiendo lo que tarda en responder…", (progress, stop) => Bench.Ram(seen.Measures, progress, stop)),
            new("Disco", "Escribiendo y leyendo un archivo de prueba, que se borra solo…", (progress, stop) => Bench.Disk(seen.Measures, progress, stop)),
            new("Hasta tu router", "Midiendo si tu Wi-Fi o tu cable van estables…", (progress, stop) =>
            {
                seen.Wireless = NetBench.Wireless(out var router);
                NetBench.Local(seen.Measures, router, progress, stop);
            }),
        };
        if (internet) steps.Add(new("Internet", "Midiendo el ping y la velocidad de bajada y de subida…", (progress, stop) => NetBench.Internet(seen.Measures, progress, stop)));
        return steps;
    }
}

/// <summary>Analizar en "--demo": un portátil inventado, y pruebas que duran un suspiro.</summary>
sealed class DemoExaminer : IExaminer
{
    public bool Real => false;
    public bool Metered => false;
    public bool OnBattery => true;
    public Examination Result { get; private set; } = new();

    public List<ExamStep> Steps(bool internet)
    {
        var seen = Result = new Examination();
        void Pretend(IProgress<int> progress, CancellationToken stop)
        {
            for (var i = 0; i <= 100; i += 10)
            {
                progress.Report(i);
                stop.WaitHandle.WaitOne(90);
                stop.ThrowIfCancellationRequested();
            }
        }
        return new List<ExamStep>
        {
            new("Piezas del PC", "Mirando qué lleva dentro…", (progress, stop) =>
            {
                Pretend(progress, stop);
                seen.Facts.AddRange(new[] { "equipo\tEjemplo~Nitro 15~2", "caja\t10", "nucleos\tIntel(R) Core(TM) i5-12450H~8~12", "ram\t8589934592~3200~3200~12", "grafica\tNVIDIA GeForce RTX 3050 Laptop GPU~0~oem1.inf", "grafica\tIntel(R) UHD Graphics~1920~oem2.inf",
                    "almacen\tEjemplo SSD 512GB~NVMe~SSD~512110190592", "libre\t48318382080", "carga\t57000~46170", "bateria\t1", "dias\t12", "uso\tchrome~2147483648" }.Select(f => "DATO\t" + f));
                seen.Screens.Add((60, 144));
            }),
            new("En reposo", "Mirando cuánto gasta sin hacer nada…", (progress, stop) => { Pretend(progress, stop); (seen.Measures[Measure.Idle], seen.Measures[Measure.RamLoad]) = (13, 71); }),
            new("Procesador", "Un núcleo, y luego todos a tope para ver si se frena…", (progress, stop) => { Pretend(progress, stop); (seen.Measures[Measure.OneCore], seen.Measures[Measure.AllCores], seen.Measures[Measure.Drop]) = (1310, 9120, 31); }),
            new("RAM", "Copiando datos y midiendo lo que tarda en responder…", (progress, stop) => { Pretend(progress, stop); (seen.Measures[Measure.RamCopy], seen.Measures[Measure.RamDelay]) = (9.4, 104); }),
            new("Disco", "Escribiendo y leyendo un archivo de prueba, que se borra solo…", (progress, stop) => { Pretend(progress, stop); (seen.Measures[Measure.DiskRead], seen.Measures[Measure.DiskWrite], seen.Measures[Measure.DiskDelay]) = (2140, 1480, 0.08); }),
            new("Hasta tu router", "Midiendo si tu Wi-Fi o tu cable van estables…", (progress, stop) => { Pretend(progress, stop); seen.Wireless = true; (seen.Measures[Measure.Router], seen.Measures[Measure.RouterJitter], seen.Measures[Measure.RouterLoss]) = (9.5, 14.2, 4); }),
            new("Internet", "Midiendo el ping y la velocidad de bajada y de subida…", (progress, stop) => { Pretend(progress, stop); (seen.Measures[Measure.Ping], seen.Measures[Measure.Loss], seen.Measures[Measure.Down], seen.Measures[Measure.Up], seen.Measures[Measure.PingDown], seen.Measures[Measure.PingUp]) = (24, 0, 86, 21, 118, 60); }),
        }.Take(internet ? 7 : 6).ToList();
    }
}
