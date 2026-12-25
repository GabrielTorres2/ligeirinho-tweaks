using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace Tempera;

/// <param name="Memoria">O que está na memória agora, a mesma conta do Gerenciador de Tarefas.</param>
/// <param name="Reservada">O que o programa pediu ao Windows; a parte parada vai para o disco ou fica comprimida.</param>
/// <param name="Cpu">Parte do processador inteiro, em %, no intervalo entre as duas leituras.</param>
/// <param name="Protegido">Motivo para o app não mexer nele, ou nulo.</param>
public record Programa(string Id, string Nome, long Memoria, long Reservada, double Cpu, int Processos, string? Protegido, string Escolha, string? Icone);

/// <summary>Os programas abertos por quem usa o PC, somados por executável. O que fechar ou frear, só a pessoa escolhe.</summary>
public static unsafe partial class Programas
{
    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\";
    static Dictionary<string, string> _ids = [];   // o que a última leitura mostrou: a interface só mexe nisso

    // Conversa de voz, gravação e som: mexer neles durante o jogo atrapalha mais do que ajuda. Anti-cheat não se toca.
    static readonly Dictionary<string, string> Especiais = new(StringComparer.OrdinalIgnoreCase)
    {
        ["vgtray"] = "É a proteção de um jogo.", ["vgc"] = "É a proteção de um jogo.", ["EasyAntiCheat"] = "É a proteção de um jogo.", ["EasyAntiCheat_EOS"] = "É a proteção de um jogo.", ["BEService"] = "É a proteção de um jogo.", ["FACEITClient"] = "É a proteção de um jogo.",
        ["obs64"] = "Pode estar gravando ou transmitindo.", ["voicemeeter8x64"] = "Cuida do seu som.", ["voicemeeterpro"] = "Cuida do seu som.",
    };

    internal static string? Protecao(string caminho) =>
        caminho.StartsWith(Windows, StringComparison.OrdinalIgnoreCase) ? "Faz parte do Windows."
        : caminho.Contains(@"\Windows Defender", StringComparison.OrdinalIgnoreCase) ? "É a proteção do Windows."
        : Especiais.GetValueOrDefault(Path.GetFileNameWithoutExtension(caminho)) ?? (Jogos.EhJogo(caminho) ? "É um jogo." : null);

    internal static string Resumo(string caminho) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(caminho.ToLowerInvariant())))[..12];

    record struct Foto(string Caminho, long Memoria, long Reservada, TimeSpan Cpu, DateTime Inicio);

    static Dictionary<int, Foto> Fotografar()
    {
        var sessao = Process.GetCurrentProcess().SessionId;
        var fotos = new Dictionary<int, Foto>();
        foreach (var p in Process.GetProcesses())
            using (p)
                try
                {
                    if (p.SessionId == sessao && p.Id != Environment.ProcessId && Caminho(p.Id) is { } c && !DentroDoApp(p, c)) fotos[p.Id] = new(c, Memoria(p), p.PrivateMemorySize64, p.TotalProcessorTime, p.StartTime);
                }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException) { }   // fechou no meio da leitura, ou o Windows não deixa olhar
        return fotos;
    }

    /// <summary>O navegador embutido do próprio app não é um programa da pessoa.</summary>
    static bool DentroDoApp(Process p, string caminho) => Path.GetFileName(caminho).Equals("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase) && Pai(p.Id) is var pai && (pai == Environment.ProcessId || Pai(pai) == Environment.ProcessId);

    public static Programa[] Ler(EscolhasDeJogo escolhas)
    {
        var antes = Fotografar(); var t = Stopwatch.StartNew();
        Thread.Sleep(1500);
        var agora = Fotografar(); var seg = t.Elapsed.TotalSeconds * Environment.ProcessorCount;
        var lista = agora.GroupBy(p => p.Value.Caminho, StringComparer.OrdinalIgnoreCase).Select(g => (Caminho: g.Key, Memoria: g.Sum(p => p.Value.Memoria), Reservada: g.Sum(p => p.Value.Reservada), N: g.Count(),
            Cpu: g.Sum(p => antes.TryGetValue(p.Key, out var a) && a.Caminho == p.Value.Caminho ? (p.Value.Cpu - a.Cpu).TotalSeconds : 0) / seg * 100))
            .Where(p => p.Memoria > 150 << 20 || p.Reservada > 2L << 30 || p.Cpu > 1).OrderByDescending(p => p.Memoria).Take(14).ToArray();
        _ids = lista.ToDictionary(p => Resumo(p.Caminho), p => p.Caminho);
        return [.. lista.Select(p => new Programa(Resumo(p.Caminho), Nome(p.Caminho), p.Memoria, p.Reservada, p.Cpu, p.N, Protecao(p.Caminho), escolhas.De(p.Caminho), Inicio.Icone(p.Caminho)))];
    }

    public static string? CaminhoDe(string id) => _ids.GetValueOrDefault(id);

    internal static string Nome(string caminho)
    {
        try { return FileVersionInfo.GetVersionInfo(caminho).FileDescription is { } d && d.Trim() is { Length: > 1 and <= 40 } n ? n : Path.GetFileNameWithoutExtension(caminho); }
        catch (FileNotFoundException) { return Path.GetFileNameWithoutExtension(caminho); }
    }

    static List<Process> Abertos(string caminho)
    {
        var sessao = Process.GetCurrentProcess().SessionId;
        return [.. Process.GetProcessesByName(Path.GetFileNameWithoutExtension(caminho)).Where(p => p.SessionId == sessao && string.Equals(Caminho(p.Id), caminho, StringComparison.OrdinalIgnoreCase) && p.Id != Environment.ProcessId && !DentroDoApp(p, caminho))];
    }
    public static bool Aberto(string caminho) => Abertos(caminho).Count > 0;

    /// <summary>Pede para fechar, como o X da janela. Só encerra à força quando a pessoa confirma, porque o que não foi salvo se perde.</summary>
    public static Resultado Fechar(string caminho, bool forcar, bool simulacao)
    {
        var (id, nome) = ("programa:" + Resumo(caminho), Nome(caminho));
        if (Protecao(caminho) is { } motivo) return new(id, nome, "incompativel", null, null, motivo);
        var ps = Abertos(caminho);
        if (ps.Count == 0) return new(id, nome, "igual", null, null, "Já estava fechado.");
        var antes = ps.Sum(Memoria);
        if (simulacao) return new(id, nome, "simulado", null, null, "Simulação: nada foi fechado.") { Bytes = antes };
        try
        {
            if (forcar) foreach (var p in ps) try { p.Kill(); } catch (InvalidOperationException) { }
            else PedirParaFechar([.. ps.Select(p => (uint)p.Id)]);
            for (var i = 0; i < 25 && ps.Any(p => !p.HasExited); i++) Thread.Sleep(200);
        }
        catch (Win32Exception e) { return new(id, nome, "falhou", null, null, Motor.Explicar(e)); }
        var resta = Abertos(caminho).Sum(Memoria);
        return resta == 0 ? new(id, nome, "feito", null, "Fechado", $"{Limpeza.Tamanho(antes)} de memória de volta.") { Bytes = antes }
            : new(id, nome, "falhou", null, null, "Ele não quis fechar. Você pode encerrar à força, mas o que não foi salvo nele se perde.");
    }

    internal record struct Grupo(string Caminho, long Memoria, int[] Ids);

    /// <summary>
    /// Tudo que está aberto, com cada ajudante sem janela junto do programa que o abriu: a voz do Discord é do Discord. Sem isso, manter um e fechar o outro quebraria o programa.
    /// </summary>
    /// <param name="separado">Quem nunca entra no grupo de outro, como um jogo aberto pelo Discord.</param>
    internal static Grupo[] Todos(Func<string, bool> separado)
    {
        var fotos = Fotografar(); var janelas = ComJanela();
        int Dono(int id)
        {
            for (var n = 0; n < 16; n++)
            {
                var f = fotos[id];
                // O Windows reaproveita números de processo: um "pai" que nasceu depois do filho não é o pai.
                if (janelas.Contains((uint)id) || separado(f.Caminho) || !fotos.TryGetValue(Pai(id), out var pai) || pai.Inicio > f.Inicio) return id;
                if (pai.Caminho.StartsWith(Windows, StringComparison.OrdinalIgnoreCase) && !f.Caminho.EndsWith("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase)) return id;
                id = Pai(id);
            }
            return id;
        }
        return [.. fotos.GroupBy(p => fotos[Dono(p.Key)].Caminho, StringComparer.OrdinalIgnoreCase).Select(g => new Grupo(g.Key, g.Sum(p => p.Value.Memoria), [.. g.Select(p => p.Key)])).OrderByDescending(g => g.Memoria)];
    }

    /// <summary>
    /// Primeiro pede, como o X da janela. Depois de alguns segundos, quem ainda mostra uma janela está perguntando algo (salvar um arquivo, por exemplo) e fica aberto.
    /// Quem só foi para perto do relógio ou nem tem janela é encerrado.
    /// </summary>
    public static (string[] Fechados, string[] Ficaram, long Memoria) FecharTodos(string[] caminhos, Func<string, bool> separado)
    {
        var l = Todos(separado).Where(g => Protecao(g.Caminho) is null && caminhos.Contains(g.Caminho, StringComparer.OrdinalIgnoreCase)).Select(g => (g.Caminho, g.Memoria, Ps: g.Ids.Select(Pegar).OfType<Process>().ToList())).ToArray();
        PedirParaFechar([.. l.SelectMany(x => x.Ps).Select(p => (uint)p.Id)]);
        for (var i = 0; i < 30 && l.Any(x => x.Ps.Any(Vivo)); i++) Thread.Sleep(200);
        var comJanela = ComJanela();
        foreach (var (_, _, ps) in l)
            if (!ps.Any(p => comJanela.Contains((uint)p.Id) && Vivo(p)))
                foreach (var p in ps.Where(Vivo)) try { p.Kill(); } catch (Exception e) when (e is Win32Exception or InvalidOperationException) { }
        for (var i = 0; i < 10 && l.Any(x => !x.Ps.Any(p => comJanela.Contains((uint)p.Id)) && x.Ps.Any(Vivo)); i++) Thread.Sleep(200);
        var fechados = l.Where(x => !x.Ps.Any(Vivo)).ToArray();
        foreach (var p in l.SelectMany(x => x.Ps)) p.Dispose();
        return ([.. fechados.Select(x => x.Caminho)], [.. l.Except(fechados).Select(x => Nome(x.Caminho))], fechados.Sum(x => x.Memoria));
    }

    internal static bool TemJanela(int id) => ComJanela().Contains((uint)id);
    static Process? Pegar(int id) { try { return Process.GetProcessById(id); } catch (ArgumentException) { return null; } }
    static bool Vivo(Process p) { try { return !p.HasExited; } catch (Win32Exception) { return true; } }
    static HashSet<uint> ComJanela() { var r = new HashSet<uint>(); EnumWindows((h, _) => { if (IsWindowVisible(h) && !(DwmGetWindowAttribute(h, 14, out var escondida, 4) == 0 && escondida != 0)) { GetWindowThreadProcessId(h, out var dono); r.Add(dono); } return true; }, 0); return r; }

    static void PedirParaFechar(uint[] ids)
    {
        EnumWindows((h, _) => { GetWindowThreadProcessId(h, out var dono); if (ids.Contains(dono) && IsWindowVisible(h)) PostMessageW(h, 0x0010, 0, 0); return true; }, 0);   // WM_CLOSE
    }

    /// <summary>
    /// Modo de eficiência do Windows (EcoQoS) mais prioridade baixa: o programa continua funcionando, mas cede a vez ao jogo.
    /// Nada disso fica gravado; ao fechar o programa ou desfazer, some.
    /// </summary>
    public static int Frear(string caminho, bool frear)
    {
        var n = 0;
        if (Protecao(caminho) is not null) return 0;
        foreach (var p in Abertos(caminho))
            using (p)
            {
                var h = OpenProcess(0x0200 | 0x1000, false, (uint)p.Id);   // SET_INFORMATION | QUERY_LIMITED_INFORMATION
                if (h == 0) continue;
                var e = new PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = frear ? 1u : 0, StateMask = frear ? 1u : 0 };
                if (frear) _prioridades.TryAdd(p.Id, GetPriorityClass(h));
                var prioridade = frear ? 0x4000u : _prioridades.Remove(p.Id, out var original) && original != 0 ? original : 0x20u;   // BELOW_NORMAL, a que ele tinha, ou NORMAL
                if (SetProcessInformation(h, 4, &e, (uint)sizeof(PROCESS_POWER_THROTTLING_STATE)) && SetPriorityClass(h, prioridade)) n++;
                CloseHandle(h);
            }
        return n;
    }

    static readonly Dictionary<int, uint> _prioridades = [];

    internal static string? Caminho(int id)
    {
        var h = OpenProcess(0x1000, false, (uint)id);
        if (h == 0) return null;
        try
        {
            var b = stackalloc char[1024]; uint n = 1024;
            return QueryFullProcessImageNameW(h, 0, b, ref n) ? new string(b, 0, (int)n) : null;
        }
        finally { CloseHandle(h); }
    }

    /// <summary>A mesma conta da coluna "Memória" do Gerenciador de Tarefas; em Windows antigo, a memória reservada pelo programa.</summary>
    static long Memoria(Process p)
    {
        var h = OpenProcess(0x1000, false, (uint)p.Id);
        if (h == 0) return 0;
        try
        {
            var m = stackalloc ulong[12];   // PROCESS_MEMORY_COUNTERS_EX2: cb e falhas (8 bytes), nove contadores, PrivateWorkingSetSize, SharedCommitUsage
            *(uint*)m = 96;
            return K32GetProcessMemoryInfo(h, m, 96) ? (long)m[10] : p.PrivateMemorySize64;
        }
        finally { CloseHandle(h); }
    }

    static int Pai(int id)
    {
        var h = OpenProcess(0x1000, false, (uint)id);
        if (h == 0) return 0;
        var i = stackalloc nint[6];   // PROCESS_BASIC_INFORMATION: o sexto campo é o processo que abriu este
        var ok = NtQueryInformationProcess(h, 0, i, (uint)(6 * sizeof(nint)), 0) == 0;
        CloseHandle(h);
        return ok ? (int)i[5] : 0;
    }

    internal static string? EmFoco() { GetWindowThreadProcessId(GetForegroundWindow(), out var id); return id == 0 ? null : Caminho((int)id); }

    public static (string?, int) JogoEmFoco() { GetWindowThreadProcessId(GetForegroundWindow(), out var id); return id != 0 && Caminho((int)id) is { } c && Jogos.EhJogo(c) ? (c, (int)id) : (null, 0); }

    [StructLayout(LayoutKind.Sequential)] internal struct PROCESS_POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }
    delegate bool Visita(nint h, nint p);
    [DllImport("user32")] static extern bool EnumWindows(Visita v, nint p);
    // 14 = janela que existe mas o Windows não mostra, como a de um app da loja suspenso.
    [LibraryImport("dwmapi")] private static partial int DwmGetWindowAttribute(nint h, int qual, out int valor, int tamanho);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowVisible(nint h);
    [LibraryImport("user32")] private static partial uint GetWindowThreadProcessId(nint h, out uint id);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool PostMessageW(nint h, uint m, nint w, nint l);
    [LibraryImport("user32")] private static partial nint GetForegroundWindow();
    [LibraryImport("kernel32")] private static partial nint OpenProcess(uint acesso, [MarshalAs(UnmanagedType.Bool)] bool herda, uint id);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseHandle(nint h);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool QueryFullProcessImageNameW(nint h, uint o, char* nome, ref uint n);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool K32GetProcessMemoryInfo(nint h, void* m, uint tam);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool SetProcessInformation(nint h, int classe, void* d, uint tam);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetPriorityClass(nint h, uint c);
    [LibraryImport("kernel32")] private static partial uint GetPriorityClass(nint h);
    [LibraryImport("ntdll")] private static partial int NtQueryInformationProcess(nint h, int classe, void* d, uint tam, nint n);
}

/// <summary>O que fazer com cada programa quando um jogo abre. Fica num arquivo na pasta do usuário.</summary>
public class EscolhasDeJogo(string pasta)
{
    public record Dados(bool Automatico, Dictionary<string, string> Programas)
    {
        /// <summary>O que o Modo MAX deve deixar aberto.</summary>
        public string[] Manter { get; init; } = [];
    }
    string Arquivo => Path.Combine(pasta, "jogo.json");
    Dados? _d;

    public Dados Atual => _d ??= Ler();
    Dados Ler()
    {
        try
        {
            var d = JsonSerializer.Deserialize<Dados>(File.ReadAllText(Arquivo));
            return d?.Programas is null ? new(false, []) : new(d.Automatico, d.Programas.Where(p => p.Value is "frear" or "fechar").ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase)) { Manter = d.Manter ?? [] };
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or ArgumentException) { return new(false, []); }
    }
    void Salvar(Dados d) { Disco.Gravar(Arquivo, f => JsonSerializer.Serialize(f, d)); _d = d; }

    public string De(string caminho) => Atual.Programas.GetValueOrDefault(caminho, "nada");
    public bool Mantem(string caminho) => Atual.Manter.Contains(caminho, StringComparer.OrdinalIgnoreCase);
    public void Manter(string caminho, bool sim) => Salvar(Atual with { Manter = [.. Atual.Manter.Where(c => !c.Equals(caminho, StringComparison.OrdinalIgnoreCase)), .. sim ? new[] { caminho } : []] });
    public void Ligar(bool automatico) => Salvar(Atual with { Automatico = automatico });
    public void Escolher(string caminho, string escolha)
    {
        var p = new Dictionary<string, string>(Atual.Programas, StringComparer.OrdinalIgnoreCase);
        if (escolha == "nada") p.Remove(caminho); else p[caminho] = escolha;
        Salvar(Atual with { Programas = p });
    }
}

/// <summary>Sabe o que é jogo pela lista do próprio Windows (a mesma do Modo de Jogo) e pelas pastas das lojas.</summary>
public static class Jogos
{
    static HashSet<string> _lista = []; static DateTime _lida;
    static HashSet<string> Conhecidos()
    {
        if (DateTime.UtcNow - _lida < TimeSpan.FromMinutes(1)) return _lista;
        using var k = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
        _lista = new((k?.GetSubKeyNames() ?? []).Select(n => { using var s = k!.OpenSubKey(n); return s?.GetValue("MatchedExeFullPath") as string; }).OfType<string>(), StringComparer.OrdinalIgnoreCase);
        _lida = DateTime.UtcNow;
        return _lista;
    }
    public static bool EhJogo(string caminho) => Conhecidos().Contains(caminho) || PastaDeLoja(caminho) || EhFivem(caminho);
    /// <summary>O Windows conhece o FiveM.exe, que só abre o jogo; o jogo mesmo roda como FiveM_b3258_GTAProcess.exe.</summary>
    internal static bool EhFivem(string c) => Path.GetFileName(c) is var n && n.StartsWith("FiveM_", StringComparison.OrdinalIgnoreCase) && n.EndsWith("GTAProcess.exe", StringComparison.OrdinalIgnoreCase);
    /// <summary>Wallpaper Engine e afins moram na pasta da Steam, mas não são jogos.</summary>
    internal static bool PastaDeLoja(string c) => c.Contains(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase)
        && !new[] { "wallpaper_engine", "Steamworks Shared", "SteamVR", "Soundpad", "Lossless Scaling" }.Any(x => c.Contains($@"\common\{x}\", StringComparison.OrdinalIgnoreCase));
}

public record EstadoDoJogo(bool Automatico, string? Jogo, string[] Freados, string[] Fechados, long Memoria, bool Simulacao);

/// <summary>Quando um jogo vai para a frente, faz o que a pessoa escolheu; quando ele fecha, devolve tudo. O jogo nunca é tocado.</summary>
public class ModoJogo(EscolhasDeJogo escolhas, Func<bool> simulacao, Action<EstadoDoJogo> avisar, Action<string> reabrir, Func<string, bool>? aberto = null, Func<string?>? emFoco = null)
{
    readonly Func<string, bool> _aberto = aberto ?? Programas.Aberto;
    readonly Func<string?> _emFoco = emFoco ?? Programas.EmFoco;
    string? _jogo; List<string> _freados = [], _fechados = []; long _memoria; bool _simulou;

    public EstadoDoJogo Estado => new(escolhas.Atual.Automatico, _jogo is null ? null : Programas.Nome(_jogo), [.. _freados.Select(Programas.Nome)], [.. _fechados.Select(Programas.Nome)], _memoria, _simulou);

    /// <summary>Chamado a cada poucos segundos.</summary>
    public void Olhar()
    {
        if (_jogo is not null) { if (!escolhas.Atual.Automatico || !_aberto(_jogo)) Terminar(); return; }
        if (escolhas.Atual.Automatico && _emFoco() is { } c && Jogos.EhJogo(c)) Comecar(c);
    }

    void Comecar(string jogo)
    {
        (_jogo, _simulou, _memoria, _freados, _fechados) = (jogo, simulacao(), 0, [], []);
        foreach (var (caminho, escolha) in escolhas.Atual.Programas)
        {
            if (Programas.Protecao(caminho) is not null || !_aberto(caminho)) continue;
            if (escolha == "fechar" && Programas.Fechar(caminho, false, _simulou) is { Estado: "feito" or "simulado" } r) { _fechados.Add(caminho); _memoria += r.Bytes; }
            else if (_simulou || Programas.Frear(caminho, true) > 0) _freados.Add(caminho);   // quem não quis fechar pelo menos cede a vez
        }
        avisar(Estado);
    }

    public void Terminar()
    {
        if (_jogo is null) return;
        if (!_simulou)
        {
            foreach (var c in _freados) Programas.Frear(c, false);
            foreach (var c in _fechados) if (File.Exists(c) && !Programas.Aberto(c)) reabrir(c);
        }
        (_jogo, _freados, _fechados, _memoria) = (null, [], [], 0);
        avisar(Estado);
    }
}
