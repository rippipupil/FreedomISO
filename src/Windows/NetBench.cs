using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using FreedomISO.Core;
using Windows.Networking.Connectivity;

namespace FreedomISO.Windows;

/// <summary>Pruebas de red: hasta el router, hasta internet, velocidad, y cuánto sube el ping con la conexión ocupada.</summary>
static class NetBench
{
    /// <summary>La prueba de velocidad pública de Cloudflare. Solo recibe y manda datos al azar.</summary>
    static string Home = "https://speed.cloudflare.com/";
    const string Far = "1.1.1.1";
    /// <summary>Topes de datos: con una conexión muy rápida se para antes.</summary>
    const long MostDown = 250_000_000, MostUp = 80_000_000;
    public const int MostMegabytes = 330;

    /// <summary>true si el PC sale a internet por Wi-Fi, false por cable, null si no hay red o va por otro sitio (una VPN, el móvil).</summary>
    public static bool? Wireless(out IPAddress? router)
    {
        router = null;
        try
        {
            using var socket = new UdpClient();
            socket.Connect(Far, 53); // no envía nada: solo pregunta a Windows por dónde saldría
            var mine = ((IPEndPoint)socket.Client.LocalEndPoint).Address;
            var card = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(c => c.GetIPProperties().UnicastAddresses.Any(a => a.Address.Equals(mine)));
            router = card?.GetIPProperties().GatewayAddresses.Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            return card?.NetworkInterfaceType switch { NetworkInterfaceType.Wireless80211 => true, NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => false, _ => null };
        }
        catch (Exception e) when (e is SocketException or NetworkInformationException) { return null; }
    }

    /// <summary>Conexiones con los datos contados, como la del móvil: ahí no se gasta sin preguntar.</summary>
    public static bool Metered()
    {
        try { return Counted(); }
        catch (Exception e)
        {
            RunLog.Add($"Datos contados: {e.GetType().Name}");
            return false;
        }
    }

    /// <summary>Aparte, porque si esa parte de Windows no está, falla al entrar y no dentro.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool Counted() => NetworkInformation.GetInternetConnectionProfile()?.GetConnectionCost() is { } cost && (cost.NetworkCostType is NetworkCostType.Fixed or NetworkCostType.Variable || cost.Roaming);

    public static void Local(Measures m, IPAddress? router, IProgress<int> progress, CancellationToken stop)
    {
        if (router == null) throw new IOException("No encuentro tu router: puede que uses una VPN o el móvil");
        var (times, lost) = Knock(router, 25, progress, stop);
        if (times.Count == 0) throw new IOException("Tu router no contesta a esta prueba. No es una avería: muchos vienen así");
        (m[Measure.Router], m[Measure.RouterJitter], m[Measure.RouterLoss]) = (Measures.Middle(times), Measures.Shake(times), lost);
    }

    public static void Internet(Measures m, IProgress<int> progress, CancellationToken stop)
    {
        var (times, lost) = Knock(IPAddress.Parse(Far), 25, new Between(progress, 0, 20), stop);
        if (times.Count > 0) (m[Measure.Ping], m[Measure.Jitter], m[Measure.Loss]) = (Measures.Middle(times), Measures.Shake(times), lost);
        var (down, busyDown) = Fill(false, 8, MostDown, times.Count > 0, new Between(progress, 20, 60), stop);
        (m[Measure.Down], m[Measure.PingDown]) = (down, busyDown);
        var (up, busyUp) = Fill(true, 6, MostUp, times.Count > 0, new Between(progress, 60, 100), stop);
        (m[Measure.Up], m[Measure.PingUp]) = (up, busyUp);
    }

    sealed class Between : IProgress<int>
    {
        readonly IProgress<int> _to; readonly int _from, _until;
        public Between(IProgress<int> to, int from, int until) => (_to, _from, _until) = (to, from, until);
        public void Report(int value) => _to.Report(_from + value * (_until - _from) / 100);
    }

    /// <returns>Los tiempos de ida y vuelta, y el % que no volvió.</returns>
    static (List<double> Times, double Lost) Knock(IPAddress to, int count, IProgress<int> progress, CancellationToken stop)
    {
        var times = new List<double>();
        using var ping = new Ping();
        for (var i = 1; i <= count; i++)
        {
            if (Once(ping, to) is { } time) times.Add(time);
            else if (i == 4 && times.Count == 0) return (times, 100); // no contesta: para qué esperar
            stop.WaitHandle.WaitOne(80);
            stop.ThrowIfCancellationRequested();
            progress.Report(i * 100 / count);
        }
        return (times, 100.0 * (count - times.Count) / count);
    }

    /// <summary>Windows redondea los tiempos a milisegundos, y en casa eso es mucho: se cronometra aquí.</summary>
    static double? Once(Ping ping, IPAddress to)
    {
        try
        {
            var clock = Stopwatch.StartNew();
            return ping.Send(to, 1000)?.Status == IPStatus.Success ? clock.Elapsed.TotalMilliseconds : null;
        }
        catch (Exception e) when (e is PingException or SocketException or InvalidOperationException or NotSupportedException) { return null; }
    }

    /// <summary>Llena la conexión unos segundos con varias descargas o subidas a la vez.</summary>
    static (double? Mbps, double? Ping) Fill(bool up, int seconds, long most, bool canPing, IProgress<int> progress, CancellationToken stop)
    {
        const int Lines = 6, Warm = 1500;
        ServicePointManager.FindServicePoint(new Uri(Home)).ConnectionLimit = Lines * 2;
        long moved = 0;
        var problem = "";
        using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var clock = Stopwatch.StartNew();
        var lines = Enumerable.Range(0, Lines).Select(_ => Task.Factory.StartNew(() =>
        {
            try { while (!end.IsCancellationRequested && Interlocked.Read(ref moved) < most) Move(up, n => Interlocked.Add(ref moved, n), () => end.IsCancellationRequested || Interlocked.Read(ref moved) >= most); }
            catch (Exception e) when (e is WebException or IOException or ObjectDisposedException) { if (!end.IsCancellationRequested) problem = e.Message; }
        }, TaskCreationOptions.LongRunning)).ToArray();

        var busy = new List<double>();
        using var ping = new Ping();
        long warmBytes = -1, last = 0;
        double warmAt = 0, lastAt = 0;
        while (clock.Elapsed.TotalSeconds < seconds && !stop.IsCancellationRequested && !lines.All(l => l.IsCompleted))
        {
            (last, lastAt) = (Interlocked.Read(ref moved), clock.Elapsed.TotalSeconds);
            // El principio no cuenta: las conexiones empiezan despacio a propósito.
            if (warmBytes < 0 && (clock.ElapsedMilliseconds >= Warm || last > most / 5)) (warmBytes, warmAt) = (last, lastAt);
            if (warmBytes >= 0 && canPing) busy.Add(Once(ping, IPAddress.Parse(Far)) ?? 1000);
            stop.WaitHandle.WaitOne(60);
            progress.Report((int)Math.Min(100, Math.Max(clock.Elapsed.TotalSeconds * 100 / seconds, last * 100.0 / most)));
        }
        if (!lines.All(l => l.IsCompleted)) (last, lastAt) = (Interlocked.Read(ref moved), clock.Elapsed.TotalSeconds);
        end.Cancel();
        Task.WaitAll(lines, 3000);
        stop.ThrowIfCancellationRequested();
        if (last == 0)
        {
            RunLog.Add("  Velocidad: " + problem);
            throw new IOException("No se pudo llegar al servidor de la prueba. Mira si tienes internet y repite");
        }
        var (bytes, time) = warmBytes >= 0 && lastAt - warmAt > 0.3 ? (last - warmBytes, lastAt - warmAt) : (last, lastAt);
        return (bytes * 8 / time / 1e6, busy.Count >= 5 ? Measures.Middle(busy) : null);
    }

    static void Move(bool up, Action<int> count, Func<bool> enough)
    {
        const int Down = 25_000_000, Up = 5_000_000;
        var request = (HttpWebRequest)WebRequest.Create(Home + (up ? "__up?bytes=" + Up : "__down?bytes=" + Down));
        (request.UserAgent, request.Timeout, request.ReadWriteTimeout) = ("FreedomISO", 8000, 8000);
        var buffer = new byte[65536];
        try
        {
            if (up)
            {
                (request.Method, request.ContentLength, request.AllowWriteStreamBuffering, request.ContentType) = ("POST", Up, false, "application/octet-stream");
                new Random().NextBytes(buffer);
                using var to = request.GetRequestStream();
                for (var left = Up; left > 0;)
                {
                    if (enough()) { request.Abort(); return; }
                    var n = Math.Min(left, buffer.Length);
                    to.Write(buffer, 0, n);
                    left -= n;
                    count(n);
                }
            }
            using var response = request.GetResponse();
            using var from = response.GetResponseStream()!;
            for (int n; (n = from.Read(buffer, 0, buffer.Length)) > 0;)
            {
                if (enough()) { request.Abort(); return; }
                if (!up) count(n);
            }
        }
        catch (Exception) when (enough()) { } // cortada a propósito
    }
}
