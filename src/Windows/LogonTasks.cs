using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Las tareas programadas de otras marcas que se abren al encender el PC. Se apagan igual que en el Programador de tareas.</summary>
static class LogonTasks
{
    static readonly string Folder = Path.Combine(Environment.SystemDirectory, "Tasks");

    public static IEnumerable<(string Path, string File, bool On)> Read()
    {
        if (!Directory.Exists(Folder)) yield break;
        foreach (var file in Files(Folder))
        {
            var path = file.Substring(Folder.Length);
            if (Find(path) is not { } task) continue;
            var command = Environment.ExpandEnvironmentVariables(task.Command);
            if (File.Exists(command)) yield return (path, command, task.On);
        }
    }

    static IEnumerable<string> Files(string folder)
    {
        string[] files, folders;
        try { (files, folders) = (Directory.GetFiles(folder), Directory.GetDirectories(folder)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new string[0]; }
        return files.Concat(folders.Where(f => f != Path.Combine(Folder, "Microsoft")).SelectMany(Files));
    }

    static (bool On, string Command)? Find(string path)
    {
        try { return BackgroundRules.Task(File.ReadAllText(Folder + path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public static bool? IsOn(string path) => Find(path)?.On;

    public static void Set(string path, bool on)
    {
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), $"/change /tn \"{path}\" {(on ? "/enable" : "/disable")}")
            { UseShellExecute = false, CreateNoWindow = true })!;
        if (!process.WaitForExit(30000))
        {
            process.Kill();
            throw new IOException("el Programador de tareas no contesta");
        }
        if (process.ExitCode != 0) throw new IOException("el Programador de tareas ha dado el error " + process.ExitCode);
    }
}
