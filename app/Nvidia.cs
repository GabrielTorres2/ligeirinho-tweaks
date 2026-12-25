using System.IO;
using System.Runtime.InteropServices;

namespace Tempera;

public record InfoNvidia(int BarraMb, int VramMb, int LinhasPci, int LinhasPciMax, int Geracao, int GeracaoMax);

/// <summary>
/// Painel da NVIDIA pela NVAPI oficial (DRS) e dados da ligação da placa pela NVML.
/// Números de função, IDs e estruturas vêm dos cabeçalhos publicados em github.com/NVIDIA/nvapi (licença MIT).
/// </summary>
public static unsafe partial class Nvidia
{
    public const uint Energia = 0x1057EB71, FilaDeQuadros = 0x007BA09E, Vsync = 0x00A879CF, Texturas = 0x00CE2691, CacheShaders = 0x00AC8497;

    // NVDRS_SETTING_V1 (pack 4): cada texto tem 2048 WCHAR e cada valor é uma união de 4100 bytes.
    internal const int TamAjuste = 12320, PosId = 4100, PosTipo = 4104, PosDeFabrica = 4112, PosTemFabrica = 4116, PosFabrica = 4120, PosAtual = 8220;
    const int NaoAchou = -160;   // NVAPI_SETTING_NOT_FOUND

    static readonly Lazy<bool> _presente = new(() =>
    {
        try { return Chamar(0x0150E828) == 0; }   // NvAPI_Initialize
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or InvalidDataException or BadImageFormatException) { return false; }
    });
    public static bool Presente => _presente.Value;
    static readonly Lazy<bool> _responde = new(() => { try { Ler(Energia); return true; } catch (InvalidDataException) { return false; } });
    /// <summary>A placa existe, mas o painel dela pode não funcionar: driver pela metade ou máquina virtual.</summary>
    public static bool Responde => _responde.Value;

    /// <summary>Valor em vigor no perfil global, ou "ausente" quando é o de fábrica.</summary>
    public static string Ler(uint id) => !Presente ? Ajuste.Ausente : Sessao((s, p) => LerEm(s, p, id));

    public static void Gravar(uint id, string v) => Sessao((s, p) =>
    {
        GravarEm(s, p, id, v);
        Exigir(((delegate* unmanaged[Cdecl]<nint, int>)Funcao(0xFCBC7E14))(s));   // SaveSettings
        return "";
    });

    /// <summary>Muda e relê dentro de uma sessão que nunca é salva: prova que a estrutura está certa sem tocar no driver.</summary>
    internal static string Ensaiar(uint id, string v) => Sessao((s, p) => { GravarEm(s, p, id, v); return LerEm(s, p, id); });

    static string LerEm(nint s, nint p, uint id)
    {
        var a = stackalloc byte[TamAjuste];
        new Span<byte>(a, TamAjuste).Clear();
        *(uint*)a = TamAjuste | 1 << 16;
        var r = ((delegate* unmanaged[Cdecl]<nint, nint, uint, byte*, int>)Funcao(0x73BF8338))(s, p, id, a);   // GetSetting
        if (r == NaoAchou) return Ajuste.Ausente;
        Exigir(r);
        if (*(uint*)(a + PosTipo) != 0) throw new InvalidDataException("não é DWORD");
        return *(uint*)(a + PosDeFabrica) != 0 ? Ajuste.Ausente : (*(uint*)(a + PosAtual)).ToString();
    }

    static void GravarEm(nint s, nint p, uint id, string v)
    {
        if (v == Ajuste.Ausente)
        {
            var r = ((delegate* unmanaged[Cdecl]<nint, nint, uint, int>)Funcao(0xE4A26362))(s, p, id);   // DeleteProfileSetting: apaga ou volta ao de fábrica
            if (r != NaoAchou) Exigir(r);
            return;
        }
        var a = stackalloc byte[TamAjuste];
        new Span<byte>(a, TamAjuste).Clear();
        *(uint*)a = TamAjuste | 1 << 16;
        *(uint*)(a + PosId) = id;
        *(uint*)(a + PosAtual) = uint.Parse(v);
        Exigir(((delegate* unmanaged[Cdecl]<nint, nint, byte*, int>)Funcao(0x577DD202))(s, p, a));   // SetSetting
    }

    static readonly Lock _vez = new();
    static string Sessao(Func<nint, nint, string> usar)
    {
        using var vez = _vez.EnterScope();
        nint s = 0, p = 0;
        Exigir(((delegate* unmanaged[Cdecl]<nint*, int>)Funcao(0x0694D52E))(&s));   // CreateSession
        try
        {
            Exigir(((delegate* unmanaged[Cdecl]<nint, int>)Funcao(0x375DBD6B))(s));   // LoadSettings
            Exigir(((delegate* unmanaged[Cdecl]<nint, nint*, int>)Funcao(0x617BFF9F))(s, &p));   // GetCurrentGlobalProfile
            return usar(s, p);
        }
        finally { ((delegate* unmanaged[Cdecl]<nint, int>)Funcao(0xDAD9CFF8))(s); }   // DestroySession
    }

    static int Chamar(uint f) => ((delegate* unmanaged[Cdecl]<int>)Funcao(f))();
    static nint Funcao(uint id) => nvapi_QueryInterface(id) is var f && f != 0 ? f : throw new InvalidDataException("função ausente na NVAPI");
    static void Exigir(int r) { if (r != 0) throw r == -137 ? new UnauthorizedAccessException() : new InvalidDataException($"NVAPI {r}"); }   // -137 = precisa de administrador

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport("nvapi64")] private static partial nint nvapi_QueryInterface(uint id);

    // ---------- NVML: como a placa está ligada ----------
    public static InfoNvidia? Ligacao()
    {
        try
        {
            if (nvmlInit_v2() != 0) return null;
            try
            {
                if (nvmlDeviceGetHandleByIndex_v2(0, out var d) != 0) return null;
                var bar = stackalloc ulong[3]; var mem = stackalloc ulong[3];
                if (nvmlDeviceGetBAR1MemoryInfo(d, bar) != 0 || nvmlDeviceGetMemoryInfo(d, mem) != 0) return null;
                nvmlDeviceGetCurrPcieLinkWidth(d, out var l); nvmlDeviceGetMaxPcieLinkWidth(d, out var lm);
                nvmlDeviceGetCurrPcieLinkGeneration(d, out var g); nvmlDeviceGetMaxPcieLinkGeneration(d, out var gm);
                return new((int)(bar[0] >> 20), (int)(mem[0] >> 20), (int)l, (int)lm, (int)g, (int)gm);
            }
            finally { nvmlShutdown(); }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return null; }
    }

    const string Nvml = "nvml";
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlInit_v2();
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlShutdown();
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetHandleByIndex_v2(uint i, out nint d);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetBAR1MemoryInfo(nint d, ulong* m);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetMemoryInfo(nint d, ulong* m);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetCurrPcieLinkWidth(nint d, out uint v);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetMaxPcieLinkWidth(nint d, out uint v);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetCurrPcieLinkGeneration(nint d, out uint v);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetMaxPcieLinkGeneration(nint d, out uint v);
}
