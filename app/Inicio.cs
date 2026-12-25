using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace Tempera;

/// <summary>Impacto: alto, medio, baixo ou nulo quando o Windows não informa.</summary>
public record AppInicio(string Id, string Nome, string? Fabricante, bool Ligado, string? Impacto, string? Aviso, bool Travado, string? Icone)
{
    /// <summary>Roda como serviço, sem janela.</summary>
    public bool Escondido { get; init; }
    /// <summary>Loja de jogo, conversa, música ou atualizador: abre quando a pessoa clicar, sem perder nada.</summary>
    public bool Dispensavel { get; init; }
}

/// <summary>
/// Programas que abrem com o Windows. Liga e desliga do mesmo jeito que o Gerenciador de Tarefas (StartupApproved):
/// nada é apagado, e o próprio Gerenciador mostra a mudança.
/// ponytail: apps da Loja com tarefa de início própria não aparecem; entram se alguém sentir falta.
/// </summary>
public static partial class Inicio
{
    const string Ligado = "020000000000000000000000", Desligado = "030000000000000000000000";
    const string Aprovados = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";

    static Dictionary<string, string> _ids = [];   // o que a última leitura mostrou: a interface só mexe nisso

    static readonly Dictionary<string, (string Aviso, bool Travado)> Especiais = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SecurityHealth"] = ("É o ícone da Segurança do Windows. Fica sempre ligado.", true),
        ["Riot Vanguard"] = ("Sem ele, o Valorant pede para reiniciar o PC antes de jogar.", false),
        ["RtkAudUService"] = ("Cuida do som da placa-mãe: detecta fone e microfone.", false),
    };

    public static AppInicio[] Ler() => Ler(new HashSet<string>());
    /// <param name="mexidos">Alvos com mudança ativa no diário.</param>
    public static AppInicio[] Ler(ISet<string> mexidos)
    {
        var impactos = Impactos();
        var ids = new Dictionary<string, string>();
        var lista = new List<AppInicio>();
        foreach (var (alvo, nome, comando) in Entradas().Concat(Servicos.Entradas(mexidos)))
        {
            var id = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(alvo)))[..12];
            ids[id] = alvo;
            var exe = Executavel(comando);
            FileVersionInfo? v = null;
            try { if (exe is not null && !exe.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) v = FileVersionInfo.GetVersionInfo(exe); } catch (IOException) { }
            var especial = Especiais.FirstOrDefault(e => nome.StartsWith(e.Key, StringComparison.OrdinalIgnoreCase)).Value;
            var a = Achar(alvo)!;
            var servico = alvo.Split('|') is [_, _, "Servico", var s] ? s : null;
            if (servico is not null) especial = (Servicos.DoWindows.GetValueOrDefault(servico)?.Aviso, false)!;
            var doWindows = servico is not null && Servicos.DoWindows.ContainsKey(servico);
            lista.Add(new(id, doWindows ? nome : Titulo(v?.FileDescription) ?? Titulo(v?.ProductName) ?? nome, Limpo(v?.CompanyName), servico is null ? a.Normal(a.Ler()) == Ligado : a.Ler() == "2",
                exe is not null && impactos.TryGetValue(Path.GetFileName(exe), out var i) ? i : null, especial.Aviso, especial.Travado, exe is null || doWindows ? null : Icone(exe)) { Escondido = servico is not null, Dispensavel = servico is null && especial.Aviso is null && Dispensa(nome, exe) });
        }
        _ids = ids;
        // Dois serviços com o mesmo nome (os do Google): o nome interno diz qual é qual.
        foreach (var g in lista.Where(a => a.Escondido).GroupBy(a => a.Nome).Where(g => g.Count() > 1).ToArray())
            foreach (var a in g) lista[lista.IndexOf(a)] = a with { Fabricante = $"{a.Fabricante}, {ids[a.Id].Split('|')[3]}" };
        return [.. lista.OrderByDescending(a => a.Ligado).ThenBy(a => a.Impacto switch { "alto" => 0, "medio" => 1, "baixo" => 2, _ => 3 }).ThenBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase)];
    }

    // Lista fechada de propósito: teclado, som, touchpad, nuvem de arquivos e segurança nunca entram sozinhos.
    [GeneratedRegex(@"\b(discord|steam|epicgameslauncher|spotify|riotclient|riot client|ealauncher|eadesktop|eadm|origin|ubisoft|upc|battle\.net|overwolf|gog ?galaxy|galaxyclient|roblox\w*|opera\w*|opera gx|msedge|microsoftedgeautolaunch\w*|chrome|googlechromeautolaunch\w*|brave\w*|firefox|vivaldi|skype\w*|teams\w*|msteams|zoom|telegram|utorrent\w*|bittorrent\w*|qbittorrent|itunes\w*|ccleaner\w*|adobe\w*|acrotray|jusched|sunjavaupdatesched|docker desktop|medal|deezer|tidal|curseforge|cortana)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Conhecidos();
    internal static bool Dispensa(string nome, string? exe) => Conhecidos().IsMatch(nome) || (exe is not null && Conhecidos().IsMatch(Path.GetFileNameWithoutExtension(exe)));

    /// <summary>Desliga de uma vez os dispensáveis que estão ligados. Cada um vira uma linha própria no Desfazer.</summary>
    public static Resultado Aliviar(Motor motor, AppInicio[] lista, bool simulacao)
    {
        var r = lista.Where(a => a is { Ligado: true, Dispensavel: true, Travado: false } && Alvo(a.Id) is not null).Select(a => (a.Nome, R: motor.Aplicar(Alvo(a.Id)!, Desligado, simulacao))).ToArray();
        var certos = r.Where(x => x.R.Estado is "feito" or "simulado").Select(x => x.Nome).ToArray();
        Resultado Um(string estado, string msg) => new("inicio", "Programas que abrem sozinhos", estado, null, null, msg);
        if (r.Length == 0) return Um("igual", "Nenhum para desligar.");
        if (certos.Length == 0) return Um("falhou", r[0].R.Mensagem ?? "O Windows recusou essa mudança.");
        return Um(simulacao ? "simulado" : "feito", $"{string.Join(", ", certos)}. Você continua abrindo quando quiser.");
    }

    public static string? Alvo(string id) => _ids.GetValueOrDefault(id);
    public static string Valor(string alvo, bool ligado) => alvo.Contains("|Servico|") ? ligado ? "2" : "3" : ligado ? Ligado : Desligado;

    /// <summary>"inicio|HKCU|Run|Nome" vira um ajuste como outro qualquer: mesmo diário, mesma conferência, mesmo desfazer.</summary>
    public static Ajuste? Achar(string alvo) => alvo.Split('|', 4) is ["inicio", "HKLM", "Servico", { Length: > 0 } s] ? Servicos.Achar(alvo, s) : Achar(alvo, Aprovados);

    internal static Ajuste? Achar(string alvo, string aprovados)
    {
        if (alvo.Split('|', 4) is not ["inicio", var h, var lista, { Length: > 0 } nome] || h is not ("HKCU" or "HKLM") || lista is not ("Run" or "Run32" or "StartupFolder")) return null;
        var raiz = h == "HKCU" ? Registry.CurrentUser : Registry.LocalMachine;
        return new Ajuste(alvo, "Início", Path.GetFileNameWithoutExtension(nome) is { Length: > 0 } n && lista == "StartupFolder" ? n : nome, "Abre sozinho quando o Windows liga.",
            () =>
            {
                using var k = raiz.OpenSubKey(aprovados + lista);
                return k?.GetValue(nome) switch { null => Ajuste.Ausente, byte[] { Length: 12 } b => Convert.ToHexStringLower(b), _ => throw new InvalidDataException() };
            },
            v =>
            {
                using var k = raiz.CreateSubKey(aprovados + lista);
                if (v == Ajuste.Ausente) k.DeleteValue(nome, false); else k.SetValue(nome, Convert.FromHexString(v), RegistryValueKind.Binary);
            })
        {
            Opcoes = () => [new(Ligado, "Abre com o Windows"), new(Desligado, "Não abre sozinho")],
            // Sem registro, o Windows abre. Com registro, o primeiro byte ímpar significa desligado.
            Normal = v => v == Ajuste.Ausente || Convert.FromHexString(v)[0] % 2 == 0 ? Ligado : Desligado,
            Aceita = v => v == Ajuste.Ausente || v.Length == 24 && v.All(char.IsAsciiHexDigit),
            Impedimento = () => Especiais.Any(e => e.Value.Travado && nome.StartsWith(e.Key, StringComparison.OrdinalIgnoreCase)) ? "Faz parte da segurança do Windows." : null,
        };
    }

    static IEnumerable<(string Alvo, string Nome, string Comando)> Entradas()
    {
        (string, RegistryKey, string, string)[] fontes = [("HKCU", Registry.CurrentUser, Run, "Run"), ("HKLM", Registry.LocalMachine, Run, "Run"),
            ("HKLM", Registry.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32")];
        foreach (var (h, raiz, caminho, lista) in fontes)
        {
            using var k = raiz.OpenSubKey(caminho);
            foreach (var n in k?.GetValueNames() ?? [])
                if (n.Length > 0 && k!.GetValue(n) is string c) yield return ($"inicio|{h}|{lista}|{n}", n, c);
        }
        foreach (var (h, pasta) in new[] { ("HKCU", Environment.SpecialFolder.Startup), ("HKLM", Environment.SpecialFolder.CommonStartup) })
        {
            var p = Environment.GetFolderPath(pasta);
            if (!Directory.Exists(p)) continue;
            foreach (var a in Directory.EnumerateFiles(p))
                if (Path.GetFileName(a) is var n && !n.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) yield return ($"inicio|{h}|StartupFolder|{n}", Path.GetFileNameWithoutExtension(a), a);
        }
    }

    /// <summary>Tira o caminho do programa da linha de comando. Só disco local: nada de abrir caminho de rede.</summary>
    internal static string? Executavel(string comando)
    {
        var c = Environment.ExpandEnvironmentVariables(comando).Trim();
        if (c.StartsWith('"')) c = c[1..].Split('"')[0];
        else if (!File.Exists(c) && c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) is >= 0 and var i) c = c[..(i + 4)];
        if (c.Length < 3 || c[1] != ':' || !File.Exists(c)) return null;
        // Discord e parecidos abrem por um atualizador; o programa de verdade está na pasta app-x.y.z ao lado.
        return AbertoPeloAtualizador().Match(comando) is { Success: true } m
            ? Directory.EnumerateDirectories(Path.GetDirectoryName(c)!, "app-*").Select(d => Path.Combine(d, m.Groups[1].Value)).Where(File.Exists).MaxBy(File.GetLastWriteTimeUtc) ?? c : c;
    }

    [GeneratedRegex(@"Update\.exe""?\s+--processStart\s+""?([\w .-]+\.exe)", RegexOptions.IgnoreCase)] private static partial Regex AbertoPeloAtualizador();

    /// <summary>Medição que o próprio Windows faz a cada início; mesmos limites que o Gerenciador usa. Só administrador lê.</summary>
    static Dictionary<string, string> Impactos()
    {
        try
        {
            using var eu = WindowsIdentity.GetCurrent();
            var arq = new DirectoryInfo(Path.Combine(Environment.SystemDirectory, @"wdi\LogFiles\StartupInfo")).EnumerateFiles($"{eu.User}_StartupInfo*.xml").MaxBy(f => f.LastWriteTimeUtc);
            return arq is null ? [] : LerImpactos(File.ReadAllText(arq.FullName));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or XmlException) { return []; }
    }

    internal static Dictionary<string, string> LerImpactos(string xml)
    {
        var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in XDocument.Parse(xml).Descendants("Process"))
        {
            // Unidade diferente da esperada vira "não informado", nunca um chute.
            if (p.Element("CpuUsage") is not { } cpu || p.Element("DiskUsage") is not { } disco || (string?)cpu.Attribute("Units") != "us" || (string?)disco.Attribute("Units") != "bytes") continue;
            if (!long.TryParse(cpu.Value, out var us) || !long.TryParse(disco.Value, out var b) || Path.GetFileName((string?)p.Attribute("Name")) is not { Length: > 0 } nome) continue;
            r[nome] = us > 1_000_000 || b > 3 << 20 ? "alto" : us >= 300_000 || b >= 300 << 10 ? "medio" : "baixo";
        }
        return r;
    }

    internal static unsafe string? Icone(string arquivo)
    {
        var i = new SHFILEINFOW();
        if (SHGetFileInfoW(arquivo, 0, &i, (uint)sizeof(SHFILEINFOW), 0x100) == 0 || i.hIcon == 0) return null;
        try
        {
            var enc = new PngBitmapEncoder { Frames = { BitmapFrame.Create(Imaging.CreateBitmapSourceFromHIcon(i.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions())) } };
            using var m = new MemoryStream();
            enc.Save(m);
            return "data:image/png;base64," + Convert.ToBase64String(m.ToArray());
        }
        catch (COMException) { return null; }
        finally { DestroyIcon(i.hIcon); }
    }

    // "Update" é o nome de meia dúzia de atualizadores e frase comprida não é nome: nesses casos vale o nome registrado.
    static string? Titulo(string? s) => Limpo(s) is { Length: > 2 and <= 32 } t && !t.Equals("Update", StringComparison.OrdinalIgnoreCase) ? t : null;
    static string? Limpo(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    unsafe struct SHFILEINFOW { public nint hIcon; public int iIcon; public uint dwAttributes; public fixed char szDisplayName[260]; public fixed char szTypeName[80]; }
    [LibraryImport("shell32", StringMarshalling = StringMarshalling.Utf16)] private static unsafe partial nint SHGetFileInfoW(string caminho, uint attr, SHFILEINFOW* i, uint tam, uint opcoes);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DestroyIcon(nint h);
}
