using System;
using System.IO;

namespace FreedomISO.Core;

/// <summary>Borra lo viejo de una carpeta de temporales. Nunca sigue enlaces: podrían llevar a tus documentos.</summary>
public static class Cleaner
{
    /// <returns>Los bytes liberados. Lo que esté en uso se queda.</returns>
    public static long Clean(string folder, DateTime before)
    {
        var root = new DirectoryInfo(folder);
        return !root.Exists || IsLink(root) ? 0 : CleanInside(root, before);
    }

    static long CleanInside(DirectoryInfo folder, DateTime before)
    {
        long freed = 0;
        FileSystemInfo[] items;
        try { items = folder.GetFileSystemInfos(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; }
        foreach (var item in items)
        {
            if (IsLink(item)) continue;
            try
            {
                var old = item.LastWriteTime < before && item.CreationTime < before;
                if (item is DirectoryInfo inner)
                {
                    freed += CleanInside(inner, before);
                    if (old && inner.GetFileSystemInfos().Length == 0) inner.Delete();
                }
                else if (old)
                {
                    var size = ((FileInfo)item).Length;
                    item.Delete();
                    freed += size;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return freed;
    }

    static bool IsLink(FileSystemInfo item) => (item.Attributes & FileAttributes.ReparsePoint) != 0;
}
