using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Tempera;

public record InfoTela(string Nome, int Largura, int Altura, int Hz, int HzMax, bool Principal, string Placa);
public record EstadoMouse(bool? Aceleracao, int? Velocidade, int? LinhasRolagem, int CliqueDuploMs, bool BotoesTrocados);
public record EstadoTeclado(int? Atraso, int? Velocidade, bool? Aderencia, bool? AtalhoAderencia, bool? Filtro);
public record EstadoWin(string? PlanoEnergia, bool? ModoJogo, bool? Hags, bool? GravacaoFundo, bool? IntegridadeMemoria);
public record EstadoSistema(EstadoWin Windows, EstadoMouse Mouse, EstadoTeclado Teclado, InfoTela[] Telas);

/// <summary>Lê as configurações atuais do Windows. Nenhuma função daqui altera nada.</summary>
public static unsafe partial class EstadoWindows
{
    public static EstadoSistema Ler() => new(LerWindows(), LerMouse(), LerTeclado(), LerTelas());

    static EstadoWin LerWindows()
    {
        int? Dword(string chave, string nome) => Registry.GetValue(chave, nome, null) as int?;
        var dvr = Dword(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled");
        var servicos = Hardware.Wmi("SELECT SecurityServicesRunning FROM Win32_DeviceGuard", @"root\Microsoft\Windows\DeviceGuard").FirstOrDefault();
        return new EstadoWin(
            PlanoAtivo(),
            // Sem a chave, o Windows usa ligado como padrão.
            (Dword(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled") ?? 1) != 0,
            Dword(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode") is { } m ? m == 2 : null,
            (dvr ?? 0) != 0,
            servicos is null ? null : ((uint[]?)servicos["SecurityServicesRunning"] ?? []).Contains(2u));
    }

    static string? PlanoAtivo()
    {
        if (PowerGetActiveScheme(0, out var p) != 0) return null;
        try
        {
            uint tam = 512;
            var buf = new byte[tam];
            fixed (byte* b = buf)
                return PowerReadFriendlyName(0, p, 0, 0, b, ref tam) == 0 ? Encoding.Unicode.GetString(buf, 0, (int)tam).TrimEnd('\0') : null;
        }
        finally { LocalFree(p); }
    }

    static EstadoMouse LerMouse()
    {
        var m = stackalloc int[3];
        bool? acel = SystemParametersInfoW(0x0003, 0, m, 0) ? m[2] != 0 : null;
        return new EstadoMouse(acel, Spi(0x0070), Spi(0x0068), (int)GetDoubleClickTime(), GetSystemMetrics(23) != 0);
    }

    static EstadoTeclado LerTeclado()
    {
        var sk = stackalloc uint[2] { 8, 0 };
        var fk = stackalloc uint[6] { 24, 0, 0, 0, 0, 0 };
        var temSk = SystemParametersInfoW(0x003A, 8, sk, 0);
        var temFk = SystemParametersInfoW(0x0032, 24, fk, 0);
        return new EstadoTeclado(Spi(0x0016), Spi(0x000A),
            temSk ? (sk[1] & 1) != 0 : null, temSk ? (sk[1] & 4) != 0 : null, temFk ? (fk[1] & 1) != 0 : null);
    }

    static int? Spi(uint acao) { int v = 0; return SystemParametersInfoW(acao, 0, &v, 0) ? v : null; }

    static InfoTela[] LerTelas()
    {
        // O WMI traz o nome comercial; o caminho do dispositivo faz a ponte com a API de tela.
        var nomes = Hardware.Wmi("SELECT InstanceName,UserFriendlyName FROM WmiMonitorID", @"root\wmi").ToDictionary(
            m => m["InstanceName"].ToString()!.Split("_0")[0].ToUpperInvariant(),
            m => string.Concat(((ushort[]?)m["UserFriendlyName"] ?? []).TakeWhile(c => c != 0).Select(c => (char)c)).Trim());
        var telas = new List<InfoTela>();
        for (uint i = 0; ; i++)
        {
            var ad = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
            if (!EnumDisplayDevicesW(null, i, &ad, 0)) break;
            if ((ad.StateFlags & 1) == 0) continue;   // não faz parte da área de trabalho
            var disp = new string(ad.DeviceName);
            var atual = new DEVMODEW { dmSize = (ushort)sizeof(DEVMODEW) };
            if (!EnumDisplaySettingsW(disp, -1, &atual)) continue;
            var max = Modos(disp, atual).Max();

            var mon = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
            string? nome = null;
            if (EnumDisplayDevicesW(disp, 0, &mon, 1))   // 1 = devolve o caminho da interface
            {
                var partes = new string(mon.DeviceID).TrimStart('\\', '?').Split('#');
                if (partes.Length >= 3) nomes.TryGetValue(string.Join('\\', partes[..3]).ToUpperInvariant(), out nome);
            }
            telas.Add(new InfoTela(nome is { Length: > 0 } ? nome : $"Monitor {telas.Count + 1}",
                (int)atual.dmPelsWidth, (int)atual.dmPelsHeight, (int)atual.dmDisplayFrequency, max, (ad.StateFlags & 4) != 0, new string(ad.DeviceString)));
        }
        return [.. telas.OrderByDescending(t => t.Principal)];
    }

    // ---------- frequência de todas as telas de uma vez, no formato "1-320,2-75" (número da tela, Hz) ----------
    static IEnumerable<int> Modos(string disp, DEVMODEW atual)
    {
        var lista = new List<int> { (int)atual.dmDisplayFrequency };
        var m = new DEVMODEW { dmSize = (ushort)sizeof(DEVMODEW) };
        for (var n = 0; EnumDisplaySettingsW(disp, n, &m); n++)   // só vêm os modos que a tela diz aceitar
            if (m.dmPelsWidth == atual.dmPelsWidth && m.dmPelsHeight == atual.dmPelsHeight && m.dmBitsPerPel == atual.dmBitsPerPel && (m.dmDisplayFlags & 2) == 0) lista.Add((int)m.dmDisplayFrequency);
        return lista;
    }

    /// <summary>Tamanhos de imagem que a tela principal aceita. O primeiro é o que está em uso.</summary>
    internal static (int L, int A)[] Tamanhos()
    {
        var m = new DEVMODEW { dmSize = (ushort)sizeof(DEVMODEW) };
        var lista = new List<(int, int)>();
        for (var n = -1; EnumDisplaySettingsW(null, n, &m); n++) lista.Add(((int)m.dmPelsWidth, (int)m.dmPelsHeight));   // -1 = o de agora
        return [.. lista.Distinct()];
    }

    static List<(int Tela, DEVMODEW Atual, int[] Hz)> Ligadas()
    {
        var lista = new List<(int, DEVMODEW, int[])>();
        var ad = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
        for (uint i = 0; EnumDisplayDevicesW(null, i, &ad, 0); i++)
        {
            var disp = new string(ad.DeviceName);
            var m = new DEVMODEW { dmSize = (ushort)sizeof(DEVMODEW) };
            if ((ad.StateFlags & 1) != 0 && int.TryParse(disp.Replace(Disp, ""), out var n) && EnumDisplaySettingsW(disp, -1, &m)) lista.Add((n, m, [.. Modos(disp, m).Distinct()]));
        }
        return lista;
    }

    const string Disp = @"\\.\DISPLAY";
    public static string LerHz() => string.Join(',', Ligadas().Select(t => $"{t.Tela}-{t.Atual.dmDisplayFrequency}"));
    public static string HzMaximos() => string.Join(',', Ligadas().Select(t => $"{t.Tela}-{t.Hz.Max()}"));
    public static bool HzValido(string v)
    {
        var telas = Ligadas();
        return v.Split(',').All(p => p.Split('-') is [var n, var hz] && telas.Any(t => $"{t.Tela}" == n && t.Hz.Any(h => $"{h}" == hz)));
    }

    public static void GravarHz(string v)
    {
        if (!HzValido(v)) throw new InvalidDataException("frequência que a tela não anuncia");
        var pedido = v.Split(',').Select(p => p.Split('-')).ToDictionary(p => int.Parse(p[0]), p => uint.Parse(p[1]));
        foreach (var gravar in new[] { 2u, 1u })   // primeiro CDS_TEST em todas, depois CDS_UPDATEREGISTRY
            foreach (var t in Ligadas())
            {
                if (!pedido.TryGetValue(t.Tela, out var hz) || hz == t.Atual.dmDisplayFrequency) continue;
                var m = t.Atual;
                m.dmDisplayFrequency = hz;
                m.dmFields = 0x400000 | 0x80000 | 0x100000 | 0x40000;   // frequência, largura, altura e cor
                if (ChangeDisplaySettingsExW(Disp + t.Tela, &m, 0, gravar, 0) != 0) throw new InvalidDataException("a tela recusou");
            }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICEW { public uint cb; public fixed char DeviceName[32]; public fixed char DeviceString[128]; public uint StateFlags; public fixed char DeviceID[128]; public fixed char DeviceKey[128]; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODEW
    {
        public fixed char dmDeviceName[32];
        public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public uint dmFields; public int dmPositionX, dmPositionY; public uint dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        public fixed char dmFormName[32];
        public ushort dmLogPixels; public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SystemParametersInfoW(uint acao, uint p, void* v, uint ini);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EnumDisplayDevicesW(string? disp, uint i, DISPLAY_DEVICEW* d, uint flags);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EnumDisplaySettingsW(string? disp, int modo, DEVMODEW* d);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] private static partial int ChangeDisplaySettingsExW(string disp, DEVMODEW* d, nint janela, uint opcoes, nint p);
    [LibraryImport("user32")] private static partial uint GetDoubleClickTime();
    [LibraryImport("user32")] private static partial int GetSystemMetrics(int i);
    [LibraryImport("powrprof")] private static partial uint PowerGetActiveScheme(nint raiz, out nint guid);
    [LibraryImport("powrprof")] private static partial uint PowerReadFriendlyName(nint raiz, nint esquema, nint sub, nint conf, byte* buf, ref uint tam);
    [LibraryImport("kernel32")] private static partial nint LocalFree(nint p);
}
