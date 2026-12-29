using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using FreedomISO.Core;
using Microsoft.Win32.SafeHandles;

namespace FreedomISO.Windows;

/// <summary>Pruebas del procesador, la RAM y el disco. Los puntos solo sirven para comparar este PC consigo mismo.</summary>
static class Bench
{
    // ---- en reposo ----
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user); // kernel ya incluye idle

    public static void Idle(Measures m, IProgress<int> progress, CancellationToken stop)
    {
        var parts = new List<double>();
        GetSystemTimes(out var idle, out var kernel, out var user);
        for (var i = 1; i <= 5; i++)
        {
            Rest(1000, stop);
            GetSystemTimes(out var idle2, out var kernel2, out var user2);
            var total = kernel2 - kernel + user2 - user;
            if (total > 0) parts.Add(100.0 * (total - (idle2 - idle)) / total);
            (idle, kernel, user) = (idle2, kernel2, user2);
            progress.Report(i * 20);
        }
        m[Measure.Idle] = Measures.Middle(parts);
        m[Measure.RamLoad] = Vitals.Load();
    }

    static void Rest(int ms, CancellationToken stop)
    {
        stop.WaitHandle.WaitOne(ms);
        stop.ThrowIfCancellationRequested();
    }

    // ---- procesador ----
    const int Chunk = 20000, Heavy = 30;

    /// <summary>Un trozo de cuentas que cabe en la caché: mide el procesador y no la RAM.</summary>
    static double Work(double seed)
    {
        var hash = 88172645463325252UL;
        for (var i = 0; i < Chunk; i++)
        {
            hash ^= hash << 13; hash ^= hash >> 7; hash ^= hash << 17;
            seed = seed * 0.999999 + (hash & 1023) * 1e-6;
            if (seed > 1000) seed = Math.Sqrt(seed);
        }
        return seed;
    }

    static double _sink; // lo que se calcula se guarda, para que el compilador no se lo salte

    public static void Processor(Measures m, IProgress<int> progress, CancellationToken stop)
    {
        var one = Run(1, 3, p => progress.Report(p / 10), stop);
        m[Measure.OneCore] = one.Max() / 10;
        var all = Run(Environment.ProcessorCount, Heavy, p => progress.Report(10 + p * 9 / 10), stop);
        m[Measure.AllCores] = Measures.Middle(all.Skip(1).Take(3))!.Value / 10;
        m[Measure.Drop] = Measures.Fall(all);
    }

    /// <returns>Trozos hechos en cada segundo.</returns>
    static List<double> Run(int threads, int seconds, Action<int> report, CancellationToken stop)
    {
        var counts = new long[threads * 16]; // separados, para que los hilos no se pisen la caché
        var going = true;
        var workers = Enumerable.Range(0, threads).Select(n => new Thread(() =>
        {
            var x = 1.0 + n;
            while (Volatile.Read(ref going)) { x = Work(x); Interlocked.Increment(ref counts[n * 16]); }
            Volatile.Write(ref _sink, x);
        }) { IsBackground = true, Priority = threads > 1 ? ThreadPriority.BelowNormal : ThreadPriority.Normal }).ToList(); // la ventana tiene que seguir respondiendo
        long Total() => Enumerable.Range(0, threads).Sum(n => Interlocked.Read(ref counts[n * 16]));

        foreach (var worker in workers) worker.Start();
        var perSecond = new List<double>();
        try
        {
            var clock = Stopwatch.StartNew();
            double then = 0;
            long done = 0;
            for (var i = 1; i <= seconds; i++)
            {
                Rest(Math.Max(1, (int)(i * 1000 - clock.Elapsed.TotalMilliseconds)), stop);
                var (now, total) = (clock.Elapsed.TotalSeconds, Total());
                perSecond.Add((total - done) / (now - then));
                (then, done) = (now, total);
                report(i * 100 / seconds);
            }
        }
        finally
        {
            Volatile.Write(ref going, false);
            foreach (var worker in workers) worker.Join();
        }
        return perSecond;
    }

    // ---- RAM ----
    public static void Ram(Measures m, IProgress<int> progress, CancellationToken stop)
    {
        const int Block = 16 << 20;
        if (Vitals.FreeBytes() < 1UL << 30) throw new IOException("Queda muy poca RAM libre para probarla. Cierra programas y repite");
        var threads = Math.Min(4, Environment.ProcessorCount);
        var buffers = Enumerable.Range(0, threads * 2).Select(_ => new byte[Block]).ToArray();
        foreach (var buffer in buffers) for (var i = 0; i < Block; i += 4096) buffer[i] = 1; // que Windows la dé de verdad
        long copied = 0;
        var clock = Stopwatch.StartNew();
        var workers = Enumerable.Range(0, threads).Select(n => new Thread(() =>
        {
            while (clock.ElapsedMilliseconds < 1500) { Buffer.BlockCopy(buffers[n * 2], 0, buffers[n * 2 + 1], 0, Block); Interlocked.Add(ref copied, Block); }
        }) { IsBackground = true }).ToList();
        foreach (var worker in workers) worker.Start();
        foreach (var worker in workers) worker.Join();
        m[Measure.RamCopy] = copied / clock.Elapsed.TotalSeconds / 1e9;
        progress.Report(50);
        stop.ThrowIfCancellationRequested();

        // Saltos al azar por 64 MB: cada uno depende del anterior, así que el procesador no se puede adelantar.
        const int Step = 16, Places = (64 << 20) / 4 / Step;
        var order = Enumerable.Range(0, Places).ToArray();
        var random = new Random(7);
        for (var i = Places - 1; i > 0; i--) { var j = random.Next(i); (order[i], order[j]) = (order[j], order[i]); } // un solo círculo que pasa por todos (Sattolo)
        var next = new int[Places * Step];
        for (var i = 0; i < Places; i++) next[i * Step] = order[i] * Step;
        progress.Report(70);
        var at = 0;
        long jumps = 0;
        clock.Restart();
        while (clock.ElapsedMilliseconds < 1000)
        {
            for (var i = 0; i < 100000; i++) at = next[at];
            jumps += 100000;
        }
        m[Measure.RamDelay] = clock.Elapsed.TotalMilliseconds * 1e6 / jumps;
        Volatile.Write(ref _sink, at);
        progress.Report(100);
    }

    // ---- disco ----
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, int count, out int done, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle file, IntPtr buffer, int count, out int done, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetFilePointerEx(SafeFileHandle file, long distance, IntPtr now, uint from);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint type, uint protect);
    [DllImport("kernel32.dll")] static extern bool VirtualFree(IntPtr address, UIntPtr size, uint type);

    const uint ReadWrite = 0xC0000000, CreateNew = 1;
    /// <summary>Sin la caché de Windows, y el archivo se borra solo al cerrarlo aunque la app se cuelgue.</summary>
    const uint RawAndTemporary = 0x20000000 | 0x80000000 | 0x04000000;

    public static void Disk(Measures m, IProgress<int> progress, CancellationToken stop)
    {
        const int Block = 1 << 20, Small = 4096;
        const long Most = 1L << 30;
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
        if (new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace < 5L << 30) throw new IOException("Quedan menos de 5 GB libres en el disco de Windows: no lo pruebo para no llenarlo");
        var memory = VirtualAlloc(IntPtr.Zero, (UIntPtr)Block, 0x3000, 4); // alineada, como pide leer sin caché
        if (memory == IntPtr.Zero) throw new Win32Exception();
        try
        {
            var noise = new byte[Block];
            new Random().NextBytes(noise); // datos al azar: algunos SSD comprimen y harían trampa
            Marshal.Copy(noise, 0, memory, Block);
            using var file = CreateFileW(Path.Combine(folder, "FreedomISO-" + Guid.NewGuid().ToString("N") + ".tmp"), ReadWrite, 0, IntPtr.Zero, CreateNew, RawAndTemporary, IntPtr.Zero);
            if (file.IsInvalid) throw new Win32Exception();

            long written = 0, read = 0;
            var clock = Stopwatch.StartNew();
            while (written < Most && clock.ElapsedMilliseconds < 4000)
            {
                if (!WriteFile(file, memory, Block, out var done, IntPtr.Zero) || done != Block) throw new Win32Exception();
                written += Block;
                stop.ThrowIfCancellationRequested();
                progress.Report((int)Math.Max(written * 40 / Most, clock.ElapsedMilliseconds / 100));
            }
            m[Measure.DiskWrite] = written / clock.Elapsed.TotalSeconds / 1e6;

            if (!SetFilePointerEx(file, 0, IntPtr.Zero, 0)) throw new Win32Exception();
            clock.Restart();
            while (read < written && clock.ElapsedMilliseconds < 4000)
            {
                if (!ReadFile(file, memory, Block, out var done, IntPtr.Zero) || done != Block) throw new Win32Exception();
                read += Block;
                stop.ThrowIfCancellationRequested();
                progress.Report(40 + (int)Math.Max(read * 40 / written, clock.ElapsedMilliseconds / 100));
            }
            m[Measure.DiskRead] = read / clock.Elapsed.TotalSeconds / 1e6;

            var random = new Random();
            var reads = 0;
            clock.Restart();
            while (clock.ElapsedMilliseconds < 2000)
            {
                if (!SetFilePointerEx(file, random.Next((int)(written / Small)) * (long)Small, IntPtr.Zero, 0) || !ReadFile(file, memory, Small, out _, IntPtr.Zero)) throw new Win32Exception();
                reads++;
                if ((reads & 255) != 0) continue;
                stop.ThrowIfCancellationRequested();
                progress.Report(80 + (int)Math.Min(19, clock.ElapsedMilliseconds / 100));
            }
            m[Measure.DiskDelay] = clock.Elapsed.TotalMilliseconds / reads;
            progress.Report(100);
        }
        finally { VirtualFree(memory, UIntPtr.Zero, 0x8000); }
    }
}
