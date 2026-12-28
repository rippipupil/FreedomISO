using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using FreedomISO.Core;

namespace FreedomISO.Windows;

/// <summary>Mira si hay una versión nueva, la descarga y se cambia por ella.</summary>
static class Updater
{
    /// <summary>La carpeta "descargas" del repositorio. No se envía nada del PC.</summary>
    const string Home = "https://raw.githubusercontent.com/rippipupil/FreedomISO/main/descargas/";
    const int MaxBytes = 60_000_000;

    static readonly string Exe = Assembly.GetExecutingAssembly().Location;
    static string Old => Exe + ".viejo";
    static string New => Exe + ".nuevo";

    public static Version Mine => Assembly.GetExecutingAssembly().GetName().Version;

    /// <returns>La versión nueva, o null si ya se tiene la última.</returns>
    public static Task<Release?> CheckAsync() => Task.Run(() =>
    {
        var release = Release.Read(Encoding.UTF8.GetString(Download("ultima.txt", 100_000, null))) ?? throw new IOException("la página de descargas ha contestado algo raro");
        return release.IsNewerThan(Mine) ? release : null;
    });

    /// <summary>Deja la versión nueva en el sitio de esta. Si algo falla, la de ahora sigue intacta.</summary>
    public static Task InstallAsync(Release release, IProgress<int> progress) => Task.Run(() =>
    {
        if (Release.IsTemporary(Exe)) throw new IOException("FreedomISO está abierto desde dentro del ZIP. Sácalo a una carpeta, ábrelo desde ahí y prueba otra vez");
        var bytes = Download($"FreedomISO-{release.Version}.exe", MaxBytes, progress);
        using (var sha = SHA256.Create())
            if (string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2"))) != release.Sha256) throw new IOException("la descarga ha llegado dañada. Prueba otra vez");
        File.WriteAllBytes(New, bytes);
        File.Delete(Old);
        File.Move(Exe, Old); // Windows no deja borrar un programa abierto, pero sí cambiarle el nombre
        try { File.Move(New, Exe); }
        catch (Exception)
        {
            File.Move(Old, Exe);
            throw;
        }
        RunLog.Add($"Actualizado de {Mine} a {release.Version}");
    });

    public static void Reopen() => Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = false })?.Dispose();

    /// <summary>Borra la versión anterior, que puede tardar un momento en cerrarse.</summary>
    public static async Task CleanAsync()
    {
        for (var i = 0; i < 20 && (File.Exists(Old) || File.Exists(New)); i++)
        {
            try { File.Delete(Old); File.Delete(New); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Task.Delay(500).ConfigureAwait(false); }
        }
    }

    static byte[] Download(string file, int limit, IProgress<int>? progress)
    {
        var request = (HttpWebRequest)WebRequest.Create(Home + file);
        (request.UserAgent, request.Timeout, request.ReadWriteTimeout) = ("FreedomISO", 15000, 15000);
        request.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using var response = request.GetResponse();
        if (response.ResponseUri.Scheme != Uri.UriSchemeHttps) throw new IOException("la descarga no es segura");
        using var from = response.GetResponseStream()!;
        using var to = new MemoryStream();
        var buffer = new byte[16384];
        for (int read; (read = from.Read(buffer, 0, buffer.Length)) > 0;)
        {
            to.Write(buffer, 0, read);
            if (to.Length > limit) throw new IOException("la descarga es demasiado grande");
            if (response.ContentLength > 0) progress?.Report((int)(to.Length * 100 / response.ContentLength));
        }
        return to.ToArray();
    }
}
