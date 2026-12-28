using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FreedomISO.Windows;

/// <summary>La papelera de quien tiene la sesión abierta.</summary>
static class RecycleBin
{
    const int WithoutAsking = 7, AlreadyEmpty = unchecked((int)0x8000FFFF);

    public static void Empty()
    {
        // Windows vacía la de la cuenta que lo pide: con la de otro administrador, sería la suya.
        if (!SessionUser.IsMe) throw new IOException("Vacíala tú: FreedomISO está abierto con otra cuenta");
        var result = SHEmptyRecycleBinW(IntPtr.Zero, null, WithoutAsking);
        if (result != 0 && result != AlreadyEmpty) throw new IOException($"Windows no la ha vaciado (error {result:X8})");
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBinW(IntPtr window, string? drive, int options);
}
