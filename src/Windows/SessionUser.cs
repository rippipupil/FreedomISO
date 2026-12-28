using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace FreedomISO.Windows;

/// <summary>
/// La persona que tiene la sesión abierta. Si su cuenta no es de administrador, FreedomISO se ejecuta con la de otro,
/// y hay que quitarle las apps a ella, no a la cuenta que puso la contraseña.
/// </summary>
static class SessionUser
{
    static readonly string Current = WindowsIdentity.GetCurrent().User!.Value;
    public static readonly string Sid = Find() ?? Current;
    public static bool IsMe => Sid == Current;

    static string? Find()
    {
        try
        {
            var session = Process.GetCurrentProcess().SessionId;
            var name = Query(session, 5);
            return string.IsNullOrEmpty(name) ? null : new NTAccount(Query(session, 7) ?? "", name!).Translate(typeof(SecurityIdentifier)).Value;
        }
        catch (Exception) { return null; }
    }

    static string? Query(int session, int info)
    {
        if (!WTSQuerySessionInformationW(IntPtr.Zero, session, info, out var buffer, out _)) return null;
        try { return Marshal.PtrToStringUni(buffer); }
        finally { WTSFreeMemory(buffer); }
    }

    [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int info, out IntPtr buffer, out int bytes);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr buffer);
}
