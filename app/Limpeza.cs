using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Tempera;

public record Faxina(string Id, string Nome, string Explica, bool Marcada, string? Aviso, TimeSpan Idade, Func<(string[] Pastas, string? Pulou)> Onde);
public record Medida(string Id, string Nome, string Explica, bool Marcada, string? Aviso, long Bytes, int Arquivos, string? Nota);

/// <summary>
/// Limpa só pastas de cache e temporários desta lista fixa. O app roda como administrador, então cada arquivo é apagado
/// pelo identificador aberto e depois de conferir onde ele mora de verdade: atalho de pasta não engana a limpeza.
/// </summary>
public static unsafe partial class Limpeza
{
    // Pasta conhecida do Windows, e não a variável TEMP: variável de ambiente qualquer programa do usuário muda.
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string LocalLow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow");
    static readonly string Comum = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    static readonly TimeSpan UmDia = TimeSpan.FromDays(1);
    const string IdLixeira = "lixeira";

    public static readonly Faxina[] Todas =
    [
        new("temporarios", "Arquivos temporários", "Sobras de programas e instaladores. Só apaga o que tem mais de um dia.", true, null, UmDia,
            () => ([Path.Combine(Local, "Temp"), Path.Combine(Windows, "Temp")], null)),
        new("relatorios", "Relatórios de erro antigos", "Registros de programas que travaram. Servem só para enviar à Microsoft.", true, null, UmDia,
            () => ([Path.Combine(Local, "CrashDumps"), .. Wer(Local), .. Wer(Comum)], null)),
        new("navegador", "Cache dos navegadores", "Cópias de imagens e páginas. Senhas, logins, histórico e abas ficam intactos.", false,
            "Os sites demoram um pouco mais só na primeira visita.", TimeSpan.Zero, Navegadores),
        new("shaders", "Cache de efeitos dos jogos", "Efeitos que a placa de vídeo já preparou.", false,
            "Só vale limpar se um jogo está com defeito na imagem: na próxima vez ele pode engasgar enquanto refaz tudo.", TimeSpan.Zero,
            () => ([Path.Combine(Local, "D3DSCache"), Path.Combine(Local, @"NVIDIA\DXCache"), Path.Combine(Local, @"NVIDIA\GLCache"), Path.Combine(LocalLow, @"NVIDIA\PerDriverVersion\DXCache"),
                Path.Combine(Local, @"AMD\DxCache"), Path.Combine(Local, @"AMD\DxcCache"), Path.Combine(Local, @"AMD\VkCache"), Path.Combine(Local, @"AMD\GLCache"), Path.Combine(LocalLow, @"Intel\ShaderCache")], null)),
        new(IdLixeira, "Lixeira", "O que você já apagou e ainda ocupa espaço.", false, "Depois de esvaziar, não dá para recuperar.", TimeSpan.Zero, () => ([], null)),
    ];

    static string[] Wer(string b) => [Path.Combine(b, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(b, @"Microsoft\Windows\WER\ReportQueue")];

    static (string[], string?) Navegadores()
    {
        (string Nome, string Processo, string Pasta)[] todos =
        [
            ("Chrome", "chrome", @"Google\Chrome\User Data"), ("Edge", "msedge", @"Microsoft\Edge\User Data"), ("Brave", "brave", @"BraveSoftware\Brave-Browser\User Data"),
            ("Vivaldi", "vivaldi", @"Vivaldi\User Data"), ("Opera", "opera", @"Opera Software\Opera Stable"), ("Opera GX", "opera", @"Opera Software\Opera GX Stable"),
            ("Firefox", "firefox", @"Mozilla\Firefox\Profiles"),
        ];
        var pastas = new List<string>();
        var abertos = new List<string>();
        foreach (var (nome, processo, pasta) in todos)
        {
            var raiz = Path.Combine(Local, pasta);
            if (!Directory.Exists(raiz)) continue;
            // Só as pastas de cache pelo nome exato. Cookies, senhas e sessões moram em outras e nunca entram aqui.
            string[] achadas = [.. Directory.EnumerateDirectories(raiz).Append(raiz)
                .SelectMany(p => (string[])[Path.Combine(p, @"Cache\Cache_Data"), Path.Combine(p, "Code Cache"), Path.Combine(p, "GPUCache"), Path.Combine(p, "cache2")])
                .Where(Directory.Exists)];
            if (achadas.Length == 0) continue;
            if (Process.GetProcessesByName(processo).Length > 0) abertos.Add(nome); else pastas.AddRange(achadas);
        }
        return ([.. pastas], abertos.Count == 0 ? null : $"{Juntar(abertos)} {(abertos.Count == 1 ? "está aberto" : "estão abertos")} e fica de fora. Feche para incluir.");
    }

    public static Medida[] Medir() => [.. Todas.AsParallel().AsOrdered().Select(Medir)];

    static Medida Medir(Faxina f)
    {
        if (f.Id == IdLixeira)
        {
            var info = new LIXEIRA { cbSize = (uint)sizeof(LIXEIRA) };
            var ok = SHQueryRecycleBinW(null, &info) == 0;
            return new(f.Id, f.Nome, f.Explica, f.Marcada, f.Aviso, ok ? info.i64Size : 0, ok ? (int)info.i64NumItems : 0, null);
        }
        var (pastas, pulou) = f.Onde();
        var (bytes, n) = pastas.SelectMany(p => Listar(p, f.Idade)).Aggregate((0L, 0), (t, a) => (t.Item1 + a.Length, t.Item2 + 1));
        return new(f.Id, f.Nome, f.Explica, f.Marcada, f.Aviso, bytes, n, pulou);
    }

    /// <summary>Devolve só o que foi liberado de verdade, somado arquivo por arquivo.</summary>
    public static (long Bytes, int Apagados, int Pulados) Executar(string id)
    {
        var f = Todas.First(x => x.Id == id);
        if (id == IdLixeira)
        {
            var antes = Medir(f);
            if (antes.Arquivos == 0 || SHEmptyRecycleBinW(0, null, 7) != 0) return default;   // 7 = sem perguntar, sem janela, sem som
            var sobrou = Medir(f);
            return (antes.Bytes - sobrou.Bytes, antes.Arquivos - sobrou.Arquivos, sobrou.Arquivos);
        }
        return f.Onde().Pastas.Select(p => Limpar(p, f.Idade)).Aggregate((0L, 0, 0), (a, b) => (a.Item1 + b.Item1, a.Item2 + b.Item2, a.Item3 + b.Item3));
    }

    static IEnumerable<FileInfo> Listar(string pasta, TimeSpan idade)
    {
        var raiz = new DirectoryInfo(pasta);
        if (!raiz.Exists || raiz.Attributes.HasFlag(FileAttributes.ReparsePoint)) return [];
        var limite = DateTime.UtcNow - idade;
        var programas = Path.Combine(pasta, ".net") + "\\";   // aqui ficam peças de programas de um arquivo só, como este
        return raiz.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .Where(a => Velho(a.CreationTimeUtc, a.LastWriteTimeUtc, limite) && !a.FullName.StartsWith(programas, StringComparison.OrdinalIgnoreCase));
    }

    // Instalador extrai arquivo novo com data de modificação antiga: vale a mais recente das duas.
    static bool Velho(DateTime criado, DateTime mudado, DateTime limite) => criado <= limite && mudado <= limite;

    /// <summary>Apaga os arquivos antigos da pasta. ponytail: as subpastas vazias ficam; não ocupam espaço e algum programa pode contar com elas.</summary>
    internal static (long, int, int) Limpar(string pasta, TimeSpan idade)
    {
        // A pasta tem de ser ela mesma: se o caminho passa por um atalho para outro lugar, não mexe.
        if (!Directory.Exists(pasta) || CaminhoReal(pasta) is not { } real || !real.Equals(Path.GetFullPath(pasta), StringComparison.OrdinalIgnoreCase)) return default;
        long bytes = 0; int foi = 0, pulou = 0;
        foreach (var a in Listar(pasta, idade))
            if (Apagar(a.FullName, real, idade) is { } b) { bytes += b; foi++; } else pulou++;
        return (bytes, foi, pulou);
    }

    /// <summary>Nulo se não apagou. Abrir sem compartilhar faz o Windows recusar arquivo em uso.</summary>
    static long? Apagar(string arquivo, string raiz, TimeSpan idade)
    {
        using var h = CreateFileW(@"\\?\" + arquivo, 0x10080, 0, 0, 3, 0x02200000, 0);   // DELETE | ler atributos; não segue atalho
        if (h.IsInvalid || !GetFileInformationByHandle(h, out var i)) return null;
        var atributos = (FileAttributes)i.Atributos;
        if (atributos.HasFlag(FileAttributes.ReparsePoint) || atributos.HasFlag(FileAttributes.Directory)) return null;
        if (!Velho(DateTime.FromFileTimeUtc(i.Criado), DateTime.FromFileTimeUtc(i.Mudado), DateTime.UtcNow - idade)) return null;
        if (Caminho(h) is not { } real || !real.StartsWith(raiz + "\\", StringComparison.OrdinalIgnoreCase)) return null;
        uint apagar = 0x1 | 0x2 | 0x10;   // apagar, já, mesmo se for somente leitura
        if (!SetFileInformationByHandle(h, 21, &apagar, 4)) return null;
        return i.Links > 1 ? 0 : (long)i.TamanhoAlto << 32 | i.TamanhoBaixo;   // com outro nome apontando, o espaço não volta
    }

    static string? CaminhoReal(string pasta)
    {
        using var h = CreateFileW(@"\\?\" + pasta, 0x80, 7, 0, 3, 0x02200000, 0);
        return h.IsInvalid ? null : Caminho(h);
    }

    static string? Caminho(SafeFileHandle h)
    {
        var buf = new char[32768];
        fixed (char* b = buf)
        {
            var n = GetFinalPathNameByHandleW(h, b, (uint)buf.Length, 0);
            return n is 0 || n >= buf.Length ? null : new string(b, 0, (int)n).Replace(@"\\?\", "");
        }
    }

    public static string Tamanho(long b)
    {
        var br = CultureInfo.GetCultureInfo("pt-BR");
        return b switch { >= 1L << 30 => (b / (double)(1L << 30)).ToString("0.0", br) + " GB", >= 1 << 20 => (b >> 20).ToString(br) + " MB", > 0 => Math.Max(1, b >> 10).ToString(br) + " KB", _ => "0 MB" };
    }

    internal static string Juntar(IReadOnlyList<string> n) => n.Count < 2 ? string.Concat(n) : string.Join(", ", n.Take(n.Count - 1)) + " e " + n[^1];

    [StructLayout(LayoutKind.Sequential)] struct LIXEIRA { public uint cbSize; public long i64Size, i64NumItems; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct INFO { public uint Atributos; public long Criado, Acessado, Mudado; public uint Volume, TamanhoAlto, TamanhoBaixo, Links, IndiceAlto, IndiceBaixo; }

    [LibraryImport("shell32", StringMarshalling = StringMarshalling.Utf16)] private static partial int SHQueryRecycleBinW(string? raiz, LIXEIRA* i);
    [LibraryImport("shell32", StringMarshalling = StringMarshalling.Utf16)] private static partial int SHEmptyRecycleBinW(nint janela, string? raiz, uint opcoes);
    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)] private static partial SafeFileHandle CreateFileW(string nome, uint acesso, uint divide, nint seg, uint modo, uint opcoes, nint modelo);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetFileInformationByHandle(SafeFileHandle h, out INFO i);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetFileInformationByHandle(SafeFileHandle h, int classe, void* dados, uint tam);
    [LibraryImport("kernel32")] private static partial uint GetFinalPathNameByHandleW(SafeFileHandle h, char* buf, uint tam, uint opcoes);
}
