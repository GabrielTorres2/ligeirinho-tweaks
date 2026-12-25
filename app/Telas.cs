using System.Runtime.InteropServices;

namespace Tempera;

/// <summary>Deixa só a tela principal acesa. A mudança não é gravada no Windows: reiniciar o PC também traz as outras de volta.</summary>
public static unsafe partial class OutrasTelas
{
    const uint Aplicar = 0x80, Conferir = 0x40, Fornecida = 0x20, PodeAjustar = 0x400, UltimaGravada = 0x0F;

    /// <summary>Quantas telas acesas existem além da principal.</summary>
    public static int Quantas() => Ler() is { } a ? Math.Max(0, a.Caminhos.Length / 72 - 1) : 0;

    /// <summary>Pergunta ao Windows se ele aceita, sem mudar nada.</summary>
    public static bool Pode() => SoPrincipal(Conferir);
    public static bool Apagar() => SoPrincipal(Aplicar) && Quantas() == 0;
    public static bool Acender() => SetDisplayConfig(0, null, 0, null, Aplicar | UltimaGravada) == 0;

    static bool SoPrincipal(uint acao)
    {
        if (Ler() is not { } a || Principal(a.Caminhos, a.Modos) is not { } c) return false;
        fixed (byte* pc = c, pm = a.Modos) return SetDisplayConfig(1, pc, (uint)(a.Modos.Length / 64), pm, acao | Fornecida | PodeAjustar) == 0;
    }

    static (byte[] Caminhos, byte[] Modos)? Ler()
    {
        if (GetDisplayConfigBufferSizes(2, out var nc, out var nm) != 0 || nc == 0) return null;   // 2 = só as telas acesas
        byte[] c = new byte[nc * 72], m = new byte[nm * 64];
        fixed (byte* pc = c, pm = m) if (QueryDisplayConfig(2, ref nc, pc, ref nm, pm, 0) != 0) return null;
        return (c[..(int)(nc * 72)], m[..(int)(nm * 64)]);
    }

    /// <summary>DISPLAYCONFIG_PATH_INFO tem 72 bytes e DISPLAYCONFIG_MODE_INFO tem 64. A tela principal é a que começa no ponto 0,0.</summary>
    internal static byte[]? Principal(byte[] caminhos, byte[] modos)
    {
        for (var i = 0; i + 72 <= caminhos.Length; i += 72)
        {
            var modo = BitConverter.ToUInt32(caminhos, i + 12) * 64L;
            if (modo + 64 <= modos.Length && BitConverter.ToInt32(modos, (int)modo) == 1 && BitConverter.ToInt32(modos, (int)modo + 28) == 0 && BitConverter.ToInt32(modos, (int)modo + 32) == 0) return caminhos[i..(i + 72)];
        }
        return null;
    }

    [LibraryImport("user32")] private static partial int GetDisplayConfigBufferSizes(uint quais, out uint caminhos, out uint modos);
    [LibraryImport("user32")] private static partial int QueryDisplayConfig(uint quais, ref uint nc, byte* caminhos, ref uint nm, byte* modos, nint nada);
    [LibraryImport("user32")] private static partial int SetDisplayConfig(uint nc, byte* caminhos, uint nm, byte* modos, uint opcoes);
}

/// <summary>Apaga e acende o papel de parede pela função que o Windows oferece para isso; a imagem escolhida continua guardada por ele.</summary>
public static class PapelDeParede
{
    public static bool Aceso() => Com(d => (d.GetStatus() & 1) != 0);
    public static bool Acender(bool sim) => Com(d => { d.Enable(sim); return (d.GetStatus() & 1) != 0 == sim; });

    static T Com<T>(Func<IDesktopWallpaper, T> f) { var d = (IDesktopWallpaper)new DesktopWallpaper(); try { return f(d); } finally { Marshal.ReleaseComObject(d); } }

    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class DesktopWallpaper;
    // A ordem é a do shobjidl_core.h; o que o app não usa está só guardando lugar.
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper(); void GetWallpaper(); void GetMonitorDevicePathAt(); void GetMonitorDevicePathCount(); void GetMonitorRECT(); void SetBackgroundColor(); void GetBackgroundColor(); void SetPosition(); void GetPosition();
        void SetSlideshow(); void GetSlideshow(); void SetSlideshowOptions(); void GetSlideshowOptions(); void AdvanceSlideshow();
        uint GetStatus();
        void Enable([MarshalAs(UnmanagedType.Bool)] bool sim);
    }
}
