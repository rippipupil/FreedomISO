using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FreedomISO.Windows;

/// <summary>Pinta de negro la barra de título de Windows 11 para que vaya con la ventana.</summary>
static class TitleBar
{
    const int UseDarkMode = 20, CaptionColor = 35;

    public static void MakeBlack(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        int yes = 1, black = 0;
        // Si Windows no lo admite devuelve un error y la barra se queda como estaba.
        DwmSetWindowAttribute(handle, UseDarkMode, ref yes, sizeof(int));
        DwmSetWindowAttribute(handle, CaptionColor, ref black, sizeof(int));
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
