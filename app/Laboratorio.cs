using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Tempera;

/// <summary>
/// O que os tutoriais prometem e ninguém prova. Fica separado do resto: os botões Otimizar e Modo MAX nunca ligam nada daqui.
/// A pessoa liga, mede no próprio jogo e fica só com o que funcionar.
/// </summary>
public static unsafe partial class Laboratorio
{
    public const string Area = "Em teste", Marca = "t-";
    const string Maquina = @"HKEY_LOCAL_MACHINE\", Controle = Maquina + @"SYSTEM\CurrentControlSet\Control\", Multimidia = Maquina + @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", Memoria = Controle + @"Session Manager\Memory Management";
    static readonly Opcao Padrao = new(Ajuste.Ausente, "Padrão do Windows");
    static readonly Func<string, string?> Nenhum = _ => null;
    static Func<string, string?> Junto(string valor) => p => p == "testes" ? valor : null;

    /// <summary>Com perfil "testes", entra no botão que liga todos juntos. Sem perfil, tem risco de verdade e só vai um por um.</summary>
    public static readonly Ajuste[] Ajustes =
    [
        // O padrão 2 e o 26 (hexadecimal) dos tutoriais dão as mesmas fatias curtas com o programa da frente ganhando três vezes mais.
        Um("fatias", "Fatias de tempo do processador", "Quanto tempo cada programa usa o processador antes de passar a vez. O valor 26 dos tutoriais é igual ao padrão, por isso não está na lista.",
            Controle + "PriorityControl", "Win32PrioritySeparation", [new("2", "Padrão do Windows"), new("22", "Longas, jogo na frente"), new("42", "Curtas e iguais"), new("24", "Longas e iguais")], "22") with
            { Reinicia = false, Normal = v => v is Ajuste.Ausente or "38" ? "2" : v, Risco = "Com fatias longas, o resto do Windows pode responder um pouco pior." },
        Um("multimidia", "Processador reservado para o fundo", "Com som ou vídeo tocando, o Windows guarda 20% do processador para outras tarefas. Aqui cai para 10%. Abaixo disso ele ignora, então o 0 dos tutoriais não faz nada.",
            Multimidia, "SystemResponsiveness", [new("10", "10%"), new("20", "20% (padrão)")], "10") with { Normal = Reserva },
        Um("rede", "Freio de rede durante o som", "Com som tocando, o Windows segura um pouco a chegada de pacotes para o áudio não falhar.",
            Multimidia, "NetworkThrottlingIndex", [new("4294967295", "Sem freio"), new("10", "Com freio (padrão)")], "4294967295") with { Normal = v => v == Ajuste.Ausente ? "10" : v, Risco = "O som pode estalar durante downloads grandes." },
        Um("mouse", "Fila do mouse", "Quantos movimentos o Windows guarda quando o processador não dá conta. Com o PC em dia, a fila fica vazia e o tamanho não muda nada.",
            Maquina + @"SYSTEM\CurrentControlSet\Services\mouclass\Parameters", "MouseDataQueueSize", [new("100", "100 (padrão)"), new("50", "50"), new("20", "20")], "50") with { Normal = v => v == Ajuste.Ausente ? "100" : v, Risco = "Pequena demais, o Windows joga movimento fora e a mira pula." },
        Um("qos", "“Liberar 20% da internet”", "A reserva só existe para programas que pedem, e quase nenhum pede. A própria Microsoft diz que mudar isso não acelera a internet.",
            Maquina + @"SOFTWARE\Policies\Microsoft\Windows\Psched", "NonBestEffortLimit", [new("0", "Sem reserva"), Padrao], "0"),
        Um("relogio", "Relógio do Windows em 0,5 ms", "O Windows acorda os programas com mais precisão. Só vale com este app aberto, mesmo minimizado.",
            Controle + @"Session Manager\kernel", "GlobalTimerResolutionRequests", [new("1", "0,5 ms"), Padrao], "1") with
            { Normal = v => v == "0" ? Ajuste.Ausente : v, Risco = "O processador descansa menos e gasta mais energia.", Impedimento = () => Environment.OSVersion.Version.Build < 22000 ? "Só funciona no Windows 11." : null },
        Um("mpo", "Camadas de imagem (MPO)", "A placa de vídeo junta as janelas sem passar pelo Windows. Desligar resolve tela piscando em alguns PCs.",
            Maquina + @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", [new("5", "Desligadas"), Padrao], "5") with { Risco = "Jogo em janela pode responder mais devagar. Em Windows 11 recente, pode não fazer efeito." },
        Um("fundo", "Apps da loja parados no fundo", "Os apps da Microsoft Store só trabalham enquanto estão abertos na tela.",
            Maquina + @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", [new("2", "Parados"), Padrao], "2") with { Normal = v => v == "0" ? Ajuste.Ausente : v, Risco = "E-mail, mensagens e alarmes da loja podem deixar de avisar." },

        // ---------- com risco de verdade: nunca vão juntos ----------
        new(Marca + "spectre", Area, "Proteções Spectre e Meltdown", "Defesas contra uma falha que os processadores têm de fábrica. Em processador antigo elas custam desempenho; nos novos, quase nada.", LerSpectre, GravarSpectre)
        {
            Risco = "Sem elas, um site ou programa malicioso pode conseguir ler senhas na memória do PC.",
            Reinicia = true,
            Opcoes = () => [new(Ajuste.Ausente, "Ligadas"), new(SemSpectre, "Desligadas")],
            Normal = v => v is "0,3" or "0,ausente" ? Ajuste.Ausente : v,   // 0 e 3 é como a Microsoft escreve "ligadas"
            Aceita = v => v == Ajuste.Ausente || Par().IsMatch(v),
        },
        Prioridade("valorant", "Prioridade do Valorant", () => Max.Atalho("valorant") is null ? [] : ["VALORANT-Win64-Shipping.exe"], "O Valorant não está instalado."),
        Prioridade("fivem", "Prioridade do FiveM", Fivem.Executaveis, "O FiveM não está instalado, ou ainda não foi aberto nenhuma vez."),
        Um("explorer", "Fechar a área de trabalho no Modo MAX", "Com o jogo aberto, a barra de tarefas e a área de trabalho saem da memória. Voltam quando ele fecha.",
            @"HKEY_CURRENT_USER\Software\Ligeirinho Tweaks", "FecharExplorer", [new("1", "Fecha"), new("0", "Fica aberta")], null) with
            { Reinicia = false, Normal = v => v == Ajuste.Ausente ? "0" : v, Risco = "As pastas abertas fecham e a tecla Windows não responde durante o jogo. Se a tela ficar vazia depois, reinicie o PC." },
    ];

    static Ajuste Um(string id, string nome, string explica, string chave, string valor, Opcao[] opcoes, string? junto) =>
        Catalogo.Dword(Marca + id, Area, nome, explica, chave, valor, Ajuste.Ausente) with { Reinicia = true, Opcoes = () => opcoes, Aceita = v => v == Ajuste.Ausente || uint.TryParse(v, out _), Perfil = junto is null ? Nenhum : Junto(junto) };

    /// <summary>A conta que o próprio Windows faz: arredonda para a dezena de baixo, e fora de 10 a 100 vale 20.</summary>
    internal static string Reserva(string v) => uint.TryParse(v, out var n) && n is >= 10 and <= 100 ? $"{n / 10 * 10}" : "20";

    // ---------- Spectre e Meltdown: dois valores que só fazem sentido juntos (KB4073119) ----------
    const string SemSpectre = "3,3";
    [System.Text.RegularExpressions.GeneratedRegex(@"\A(\d{1,10}|ausente),(\d{1,10}|ausente)\z")] private static partial System.Text.RegularExpressions.Regex Par();
    static string LerSpectre() => (Catalogo.LerDword(Memoria, "FeatureSettingsOverride"), Catalogo.LerDword(Memoria, "FeatureSettingsOverrideMask")) is var (a, b) && a == Ajuste.Ausente && b == a ? a : $"{a},{b}";
    static void GravarSpectre(string v)
    {
        var p = v == Ajuste.Ausente ? [v, v] : v.Split(',');
        Catalogo.GravarDword(Memoria, "FeatureSettingsOverride", p[0]); Catalogo.GravarDword(Memoria, "FeatureSettingsOverrideMask", p[1]);
    }

    // ---------- prioridade: o próprio Windows aplica quando o jogo abre. O app não encosta no processo ----------
    const string PorPrograma = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\";
    static Ajuste Prioridade(string id, string nome, Func<string[]> exes, string falta) => new(Marca + id, Area, nome, "O Windows atende o jogo antes dos outros programas. Vale na próxima vez que ele abrir.",
        () => Unico(exes().Select(e => Catalogo.LerDword(Maquina + PorPrograma + e + @"\PerfOptions", "CpuPriorityClass"))), v => { foreach (var e in exes()) GravarPrioridade(e, v); })
    {
        Risco = "O app não toca no jogo, mas a empresa dele não diz se aceita isso. Se o anti-cheat reclamar, a conta em risco é a sua.",
        Impedimento = () => exes().Length == 0 ? falta : null,
        Opcoes = () => [new(Ajuste.Ausente, "O jogo decide"), new("6", "Acima do normal"), new("3", "Alta")],
        Outro = v => v == Parcial ? "Só em parte" : "Personalizada",
        Aceita = v => v is Ajuste.Ausente or "1" or "2" or "3" or "5" or "6",
    };
    const string Parcial = "parcial";   // o FiveM ganha um executável novo a cada versão: o que apareceu depois ainda não tem a prioridade
    internal static string Unico(IEnumerable<string> l) => l.Distinct().ToArray() switch { [] => Ajuste.Ausente, [var um] => um, _ => Parcial };
    static void GravarPrioridade(string exe, string v)
    {
        Catalogo.GravarDword(Maquina + PorPrograma + exe + @"\PerfOptions", "CpuPriorityClass", v);
        if (v != Ajuste.Ausente) return;
        // Desfeito é desfeito: a chave que ficou vazia sai também.
        foreach (var (pai, filha) in new[] { (PorPrograma + exe, "PerfOptions"), (PorPrograma.TrimEnd('\\'), exe) })
        {
            using var k = Registry.LocalMachine.OpenSubKey(pai, writable: true);
            bool vazia; using (var f = k?.OpenSubKey(filha)) vazia = f is { ValueCount: 0, SubKeyCount: 0 };
            if (vazia) k!.DeleteSubKey(filha, false);
        }
    }

    // ---------- o que vale agora ----------
    /// <summary>Os testes que estão valendo, ou nulo se algum mudou depois que o PC ligou e ainda pede para reiniciar. Sem isso, a medida iria para a conta errada.</summary>
    public static string[]? Valendo(IEnumerable<Mudanca> diario, DateTimeOffset? ligou = null)
    {
        var desde = ligou ?? DateTimeOffset.Now - TimeSpan.FromMilliseconds(Environment.TickCount64);
        var meus = diario.Where(m => m.Alvo.StartsWith(Marca) && m.Situacao != Situacao.Falhou).ToArray();
        return meus.Any(m => m.Reinicia && m.Quando > desde) ? null : [.. meus.Where(m => m.Ativa).Select(m => m.Nome).Order()];
    }

    // ---------- relógio ----------
    /// <summary>Segura o relógio só enquanto o teste estiver ligado. Fechou o app, o Windows volta sozinho.</summary>
    public static void AcertarRelogio() { try { Segurar(Catalogo.Achar(Marca + "relogio")!.Ler() == "1"); } catch (Exception e) when (Motor.DoSistema(e)) { } }

    /// <returns>O intervalo que ficou valendo, em milissegundos.</returns>
    internal static double Segurar(bool sim)
    {
        // Sem isto, o Windows 11 ignora o pedido assim que a janela é minimizada.
        var e = new Programas.PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = sim ? 4u : 0 };
        Programas.SetProcessInformation(-1, 4, &e, (uint)sizeof(Programas.PROCESS_POWER_THROTTLING_STATE));
        NtSetTimerResolution(5000, sim, out var agora);
        return agora / 10_000.0;
    }

    // ---------- memória em espera ----------
    /// <summary>Cópias de arquivos que o Windows guarda por precaução. Ele já entrega esse espaço na hora em que um programa pede.</summary>
    public static Resultado EsvaziarEspera(bool simulacao)
    {
        const string id = "memoria-espera", nome = "Memória em espera";
        if (simulacao) return new(id, nome, "simulado", null, null, "Simulação: nada foi esvaziado.");
        try
        {
            RtlAdjustPrivilege(13, true, false, out _);   // SeProfileSingleProcessPrivilege
            var antes = Espera(); var ordem = 4;          // MemoryPurgeStandbyList
            Conferir(NtSetSystemInformation(80, &ordem, 4));
            var depois = Espera();
            return new(id, nome, "feito", Limpeza.Tamanho(antes), Limpeza.Tamanho(depois), $"A memória em espera foi de {Limpeza.Tamanho(antes)} para {Limpeza.Tamanho(depois)}. Ela enche de novo com o uso, e os programas podem abrir mais devagar até lá.");
        }
        catch (Exception e) when (Motor.DoSistema(e)) { return new(id, nome, "falhou", null, null, Motor.Explicar(e)); }
    }
    static long Espera()
    {
        var m = stackalloc nuint[22];   // SYSTEM_MEMORY_LIST_INFORMATION: da posição 5 à 12, as páginas em espera por prioridade
        Conferir(NtQuerySystemInformation(80, m, (uint)(22 * sizeof(nuint)), 0));
        long n = 0;
        for (var i = 5; i < 13; i++) n += (long)m[i];
        return n * Environment.SystemPageSize;
    }
    static void Conferir(int status) { if (status == unchecked((int)0xC0000061)) throw new UnauthorizedAccessException(); if (status < 0) throw new Win32Exception(); }

    // ---------- área de trabalho ----------
    public static bool QuerSemMesa() => Catalogo.Achar(Marca + "explorer")!.Ler() == "1" && GetShellWindow() != 0;
    /// <summary>Sai pela porta da frente, como o "Sair do Explorer" do próprio Windows. Encerrado à força, o Windows abriria outro na hora.</summary>
    public static bool FecharMesa() { GuardarPermissao(); PostMessageW(FindWindowW("Shell_TrayWnd", null), 0x05B4, 0, 0); return Ate(() => GetShellWindow() == 0); }
    public static bool AbrirMesa()
    {
        if (GetShellWindow() != 0) return true;
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        if (!AbrirComo(_dona, explorer)) Process.Start(new ProcessStartInfo(explorer) { UseShellExecute = false })?.Dispose();
        return Ate(() => GetShellWindow() != 0);
    }

    // O app é administrador, e a área de trabalho não pode voltar assim: tudo que a pessoa abrisse depois também seria.
    static nint _dona;
    static void GuardarPermissao()
    {
        if (_dona != 0) return;
        GetWindowThreadProcessId(GetShellWindow(), out var id);
        try { using var p = Process.GetProcessById((int)id); if (OpenProcessToken(p.Handle, 0x000A, out var t)) { DuplicateTokenEx(t, 0x02000000, 0, 2, 1, out _dona); CloseHandle(t); } }   // DUPLICATE | QUERY; cópia primária
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { }
    }
    static bool AbrirComo(nint permissao, string programa)
    {
        if (permissao == 0) return false;
        var inicio = stackalloc uint[26]; new Span<uint>(inicio, 26).Clear(); inicio[0] = 104;   // STARTUPINFOW
        var p = stackalloc nint[3];                                                             // PROCESS_INFORMATION
        if (!CreateProcessWithTokenW(permissao, 0, programa, 0, 0, 0, 0, inicio, p)) return false;
        CloseHandle(p[0]); CloseHandle(p[1]);
        return true;
    }
    static bool Ate(Func<bool> f) { for (var i = 0; i < 75; i++) { if (f()) return true; Thread.Sleep(200); } return false; }

    [LibraryImport("ntdll")] private static partial int NtSetTimerResolution(uint pedido, [MarshalAs(UnmanagedType.U1)] bool ligar, out uint agora);
    [LibraryImport("ntdll")] private static partial int NtSetSystemInformation(int classe, void* d, uint tam);
    [LibraryImport("ntdll")] private static partial int NtQuerySystemInformation(int classe, void* d, uint tam, nint n);
    [LibraryImport("ntdll")] private static partial int RtlAdjustPrivilege(int qual, [MarshalAs(UnmanagedType.U1)] bool ligar, [MarshalAs(UnmanagedType.U1)] bool soEstaThread, [MarshalAs(UnmanagedType.U1)] out bool antes);
    [LibraryImport("advapi32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenProcessToken(nint p, uint acesso, out nint token);
    [LibraryImport("advapi32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DuplicateTokenEx(nint t, uint acesso, nint seguranca, int nivel, int tipo, out nint novo);
    [LibraryImport("advapi32", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CreateProcessWithTokenW(nint t, uint logon, string programa, nint comando, uint opcoes, nint ambiente, nint pasta, void* inicio, nint* processo);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseHandle(nint h);
    [LibraryImport("user32")] private static partial uint GetWindowThreadProcessId(nint h, out uint id);
    [LibraryImport("user32")] private static partial nint GetShellWindow();
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] private static partial nint FindWindowW(string classe, string? titulo);
    [LibraryImport("user32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool PostMessageW(nint h, uint m, nint w, nint l);
}
