using System;
using System.Linq;

namespace FreedomISO.Core;

public static class InstallFolder
{
    static readonly string[] Shared = { "windows", "program files", "program files (x86)", "programdata", "users", "common files", "microsoft" };

    /// <summary>
    /// ¿Ese ejecutable es de este programa? Se usa para cerrarlo, así que ante la duda es que no:
    /// algunos programas dicen estar instalados en "C:\\" o en "C:\\Program Files" a secas.
    /// </summary>
    public static bool Owns(string? folder, string executable)
    {
        if (string.IsNullOrWhiteSpace(folder)) return false;
        var root = folder!.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
        var parts = root.Split('\\');
        if (parts.Length < 2 || parts[0].Length != 2 || parts[0][1] != ':' || parts.Any(p => p.Length == 0 || p == "..")) return false;
        if (parts[1].Equals("windows", StringComparison.OrdinalIgnoreCase)) return false;
        if (Shared.Contains(parts[parts.Length - 1].ToLowerInvariant())) return false;
        if (parts[1].Equals("users", StringComparison.OrdinalIgnoreCase) && parts.Length < 5) return false;
        return executable.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);
    }
}
