using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using FreedomISO.Core;
using FreedomISO.Windows;

namespace FreedomISO;

/// <summary>Analiza el PC y prepara un plan. No cambia nada: el plan se revisa y se aplica en Optimizar.</summary>
public partial class AnalyzeView
{
    const string Saved = "analisis";
    IExaminer _examiner = null!;
    SwitchView _tuning = null!;
    CancellationTokenSource? _stop;
    Plan? _plan;

    public AnalyzeView() => InitializeComponent();

    MainWindow Main => (MainWindow)Window.GetWindow(this)!;

    internal void Setup(IExaminer examiner, SwitchView tuning)
    {
        (_examiner, _tuning) = (examiner, tuning);
        var metered = examiner.Metered;
        NetCard.IsChecked = !metered;
        NetNote.Text = $"Gasta como mucho {NetBench.MostMegabytes} MB de datos. Usa los servidores de Cloudflare, que verán tu dirección de internet, como cualquier web."
            + (metered ? " Tu conexión tiene los datos contados: por eso está apagado." : "");
        IsVisibleChanged += (_, _) => { if (IsVisible) BatteryNote.Visibility = Seen(_examiner.OnBattery); };
    }

    /// <summary>Si hay tiendas de juegos instaladas, lo normal es que se use para jugar. Se puede cambiar.</summary>
    public void Suggest(bool games)
    {
        if (games && ForAll.IsChecked == true) ForGames.IsChecked = true;
    }

    static Visibility Seen(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;

    void Fill(HeaderedContentControl head, ItemsControl list, IEnumerable<InfoCard> cards)
    {
        var all = cards.ToList();
        list.ItemsSource = all;
        head.Visibility = Seen(all.Count > 0);
    }

    void OnAgain(object sender, RoutedEventArgs e) => Start();

    /// <summary>Vuelve al principio: se puede cambiar para qué se usa el PC.</summary>
    void Start(string status = "")
    {
        foreach (var head in new[] { TestsHead, PlanHead, PartsHead, ResultsHead, AdviceHead, SkippedHead }) head.Visibility = Visibility.Collapsed;
        PlanButton.Visibility = AgainButton.Visibility = CopyButton.Visibility = StopButton.Visibility = Visibility.Collapsed;
        Intro.Visibility = StartButton.Visibility = Visibility.Visible;
        BatteryNote.Visibility = Seen(_examiner.OnBattery);
        Status.Text = status;
        Scroll.ScrollToTop();
    }

    void OnStop(object sender, RoutedEventArgs e)
    {
        _stop?.Cancel();
        StopButton.IsEnabled = false;
    }

    void OnCopyReport(object sender, RoutedEventArgs e) => Main.CopyReport(Status);

    async void OnStart(object sender, RoutedEventArgs e)
    {
        using var stop = new CancellationTokenSource();
        _stop = stop;
        Main.SetWorking(true);
        Intro.Visibility = StartButton.Visibility = Visibility.Collapsed;
        StopButton.Visibility = Visibility.Visible;
        StopButton.IsEnabled = true;
        Scroll.ScrollToTop();

        var use = ForGames.IsChecked == true ? Use.Games : ForWork.IsChecked == true ? Use.Work : Use.Everything;
        var steps = _examiner.Steps(NetCard.IsChecked == true);
        var cards = steps.Select(s => new InfoCard(s.Name, "", "En espera")).ToList();
        Fill(TestsHead, Tests, cards);
        try
        {
            Status.Text = "Preparando…";
            await _tuning.Ready; // el plan se marca en sus tarjetas
            for (var i = 0; i < steps.Count; i++)
            {
                var (step, card) = (steps[i], cards[i]);
                Status.Text = $"{step.Name} ({i + 1} de {steps.Count})…";
                card.Report(step.Doing, 0);
                var running = true;
                var progress = new Progress<int>(p => { if (running) card.Report(step.Doing, p); });
                try
                {
                    await Task.Run(() => step.Run(progress, stop.Token));
                    running = false;
                    card.Finish("Hecho", true);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    running = false;
                    RunLog.Add($"{step.Name}: {error.GetType().Name} {error.Message}");
                    card.Finish(error.Message.TrimEnd('.') + ".", false); // una prueba que falla no para las demás
                }
                stop.Token.ThrowIfCancellationRequested();
            }
            await Task.Delay(500);
            Show(_examiner.Result, use);
        }
        catch (OperationCanceledException) { Start("Análisis parado. No se ha cambiado nada."); }
        catch (Exception error)
        {
            RunLog.Add($"Analizar: {error}");
            Start("No se pudo analizar: " + error.Message);
            CopyButton.Visibility = Visibility.Visible;
        }
        finally
        {
            _stop = null;
            Main.SetWorking(false);
        }
    }

    void Show(Examination seen, Use use)
    {
        var (m, wireless) = (seen.Measures, seen.Wireless);
        var pc = Machine.Read(seen.Facts);
        Measures? before = null;
        if (_examiner.Real)
        {
            try
            {
                if (Values.Before(Saved, "ultimo") is { Length: > 0 } text) before = Measures.Decode(text);
                Values.Remember(Saved, "ultimo", m.Encode());
            }
            catch (Exception e) { RunLog.Add($"Guardar el análisis: {e.Message}"); }
        }
        RunLog.Add($"Análisis: {(pc.Laptop ? "portátil" : "sobremesa")}, {pc.Processor}, {string.Join(" + ", pc.Graphics)}, {pc.RamGb:0} GB, {pc.Disk}, {use}, {(wireless == true ? "Wi-Fi" : wireless == false ? "cable" : "red sin identificar")}");
        RunLog.Add("  " + m.Encode());

        _plan = Plan.For(pc, m, use, wireless);
        var (ready, chosen) = _tuning.ShowPlan(_plan.Picks);
        int Count(string risk, bool marked) => chosen.Count(c => c.Marked == marked && Risk.Of(c.Item.Level, c.Item.Cost) == risk);
        var (minimal, low, open) = (Count(Risk.Minimal, true), Count(Risk.Low, true), chosen.Count(c => !c.Marked));

        TestsHead.Visibility = Visibility.Collapsed;
        Fill(PlanHead, Choices, new[]
        {
            new InfoCard(Risk.Minimal, Changes(minimal), "No pierdes nada. Salen marcados."),
            new InfoCard(Risk.Low, Changes(low), "Pierdes alguna comodidad pequeña, y la tarjeta dice cuál. Salen marcados."),
            new InfoCard("Decides tú", Changes(open), "Pueden quitarte algo que uses, o tardar mucho. Salen sin marcar."),
            new InfoCard("Ya los tenías", ready == 1 ? "1 ajuste" : ready + " ajustes", "De los que te convienen, estos ya están puestos."),
        });
        Fill(PartsHead, Parts, pc.Cards(seen.Screens).Select(c => new InfoCard(c.Title, c.Value, c.Note.Length > 0 ? c.Note + "." : "")));
        Fill(ResultsHead, Results, Diagnosis.Cards(m, pc, wireless == true, before).Select(c => new InfoCard(c.Title, c.Value, c.Note))
            .Concat(((IEnumerable<InfoCard>)Tests.ItemsSource).Where(t => t.Note != "Hecho").Select(t => new InfoCard(t.Title, "Sin probar", t.Note))));
        // Primero lo medido, que es más de fiar que lo que cuenta Windows.
        Fill(AdviceHead, Advices, Diagnosis.Findings(m, pc, wireless == true).Concat(Advice.From(seen.Facts).Where(a => !(wireless == true && Diagnosis.ShakyHome(m, true) && a.Title.Contains("Wi-Fi"))).Select(a => (a.Title, a.Detail + ".")))
            .Select(a => new InfoCard(a.Item1, "", a.Item2)));
        Fill(SkippedHead, Skipped, _plan.Skipped.Select(s => new InfoCard(s.Name, "", s.Why)));

        StopButton.Visibility = Visibility.Collapsed;
        PlanButton.Visibility = AgainButton.Visibility = CopyButton.Visibility = Visibility.Visible;
        PlanButton.IsEnabled = chosen.Count > 0;
        Status.Text = chosen.Count == 0 ? "Tu PC ya tiene todo lo que le conviene." : $"Listo. {Changes(minimal + low)} para tu PC. Todavía no se ha tocado nada.";
        Scroll.ScrollToTop();
    }

    static string Changes(int count) => count == 1 ? "1 cambio" : count + " cambios";

    void OnPlan(object sender, RoutedEventArgs e) => Main.ShowTuning();
}
