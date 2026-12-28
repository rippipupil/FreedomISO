using System.Globalization;

namespace FreedomISO.Core;

public static class Format
{
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");

    public static string Size(long? bytes)
    {
        if (bytes is not > 0) return "";
        var megabytes = bytes.Value / 1048576.0;
        if (megabytes >= 1024) return (megabytes / 1024).ToString("0.0", Spanish) + " GB";
        return megabytes < 1 ? "< 1 MB" : megabytes.ToString("0", Spanish) + " MB";
    }

    public static string Programs(int count) => count == 1 ? "1 programa" : count + " programas";
}
