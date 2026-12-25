using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Tempera;

/// <summary>
/// Os ajustes do Windows que o app conhece. Só entra o que é documentado e dá para conferir depois.
/// O que ficou de fora, e por quê, está no README.
/// </summary>
public static unsafe partial class Catalogo
{
    /// <summary>Os três primeiros são os da tela inicial. "resposta", "internet", "fivem" e "testes" são botões de outras telas.</summary>
    public static readonly string[] Perfis = ["competitivo", "equilibrado", "economia", "resposta", "internet", "fivem", "testes"];
    static Func<string, string?> Nos(string valor, params string[] perfis) => p => perfis.Contains(p) ? valor : null;

    const string Equilibrado = "381b4222-f694-41f0-9685-ff5bb260df2e", Alto = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c",
        Economia = "a1841308-3541-4fab-bc81-f71556f20b4a", Nosso = "7e3b9a54-0c1d-4f2e-9b6a-5d1c8e4f7a20";
    const string Placa = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
    const string Dx = @"HKEY_CURRENT_USER\Software\Microsoft\DirectX\UserGpuPreferences";

    const string Entrega = @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", Hvci = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity";

    static readonly Lazy<bool> Notebook = new(Hardware.EhNotebook);
    static readonly Lazy<bool> TemModo = new(() => NativeLibrary.TryLoad("powrprof.dll", typeof(Catalogo).Assembly, DllImportSearchPath.System32, out var h) && NativeLibrary.TryGetExport(h, "PowerSetUserConfiguredACPowerMode", out _));
    static readonly Lazy<bool> X3d = new(() => (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string)?.Contains("X3D") == true);
    static readonly Lazy<(bool Suporta, bool Ligado)> Fila = new(FilaDaPlaca);

    public static readonly Ajuste[] Todos =
    [
        new("energia", "Windows", "Plano de energia", "O plano Ligeirinho deixa o processador sempre pronto e não deixa mouse, teclado e placa de vídeo cochilarem.", PlanoAtual, MudarPlano)
        {
            Risco = "Alto desempenho gasta mais energia e esquenta um pouco mais.",
            Opcoes = Planos,
            Aceita = v => Guid.TryParseExact(v, "D", out _) && Planos().Any(p => p.Valor == v),
            Perfil = p => (p switch
            {
                // Em notebook, o calor manda.
                "competitivo" or "resposta" => Notebook.Value ? Equilibrado : Nosso,
                "economia" => Economia,
                "equilibrado" => Equilibrado,
                _ => null,
            }) is { } g && Planos().Any(o => o.Valor == g) ? g : null,
        },
        new("modo-energia", "Windows", "Força do notebook na tomada", "Diz ao Windows para usar o processador e o vídeo com tudo enquanto o carregador está ligado.", LerModo, GravarModo)
        {
            Risco = "Esquenta mais e a ventoinha faz mais barulho. Na bateria nada muda.",
            Impedimento = () => !Notebook.Value ? "É para notebook. No computador de mesa, quem cuida disso é o plano de energia." : TemModo.Value ? null : "Só existe no Windows 11.",
            Opcoes = () => [new(ModoForte, "Melhor desempenho"), new(ModoMeio, "Equilibrado"), new(ModoFraco, "Economia")],
            Perfil = p => p switch { "competitivo" or "resposta" => ModoForte, "economia" => ModoFraco, _ => null },
        },
        Dword("modo-jogo", "Jogos", "Modo de Jogo", "Durante o jogo, o Windows segura as atualizações e dá preferência a ele.",
            @"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled", padrao: "1") with { Perfil = Nos("1", "competitivo", "equilibrado", "resposta") },
        Dword("gravacao", "Jogos", "Gravação em segundo plano", "Grava a tela o tempo todo para você salvar os últimos segundos. Isso ocupa a placa de vídeo.",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled", padrao: "0") with
            { Risco = "Sem ela, a Barra de Jogo não salva os últimos segundos.", Perfil = Nos("0", "competitivo", "equilibrado", "economia") },
        new("janela", "Jogos", "Otimização para jogos em janela", "Jogos em janela ou tela cheia sem borda passam a responder mais rápido.", LerJanela, GravarJanela)
        {
            Impedimento = () => Environment.OSVersion.Version.Build < 22000 ? "Só existe no Windows 11." : null,
            Normal = v => v == Ajuste.Ausente ? "0" : v,
            Perfil = Nos("1", "competitivo", "equilibrado", "resposta"),
        },
        new("fila-gpu", "Jogos", "Agendamento pela placa de vídeo", "A placa de vídeo organiza a própria fila de trabalho. Alguns recursos novos da NVIDIA exigem. Fora isso, o ganho costuma ser pequeno.",
            () => LerDword(Placa, "HwSchMode"), v => GravarDword(Placa, "HwSchMode", v))
        {
            Risco = "Se algum programa de vídeo ficar instável, é só desfazer.",
            Reinicia = true,
            Impedimento = () => Fila.Value.Suporta ? null : "Sua placa de vídeo ou o driver não oferece essa opção.",
            Opcoes = () => [new("2", "Ligado"), new("1", "Desligado")],
            Normal = v => v == Ajuste.Ausente ? Fila.Value.Ligado ? "2" : "1" : v,
            Perfil = Nos("2", "competitivo", "resposta"),
        },
        new("mouse-aceleracao", "Mouse", "Aceleração do mouse", "Faz o ponteiro andar mais quando a mão vai mais rápido. Desligada, a mira fica previsível.", LerAceleracao, GravarAceleracao)
        {
            Risco = "O ponteiro pode parecer estranho nos primeiros minutos.",
            Opcoes = () => [new("6,10,1", "Ligada"), new("0,0,0", "Desligada")],
            Normal = v => v.EndsWith(",0") ? "0,0,0" : v.EndsWith(",1") ? "6,10,1" : v,
            Aceita = v => Limiares().IsMatch(v),
            Perfil = Nos("0,0,0", "competitivo", "resposta"),
        },
        new("mouse-velocidade", "Mouse", "Velocidade do ponteiro", "No 10, o Windows não multiplica nem descarta o movimento do mouse.",
            () => Spi(0x0070).ToString(), v => Conferir(SystemParametersInfoW(0x0071, 0, (void*)int.Parse(v), Gravar)))
            { Opcoes = () => [.. Enumerable.Range(1, 20).Select(n => new Opcao($"{n}", n == 10 ? "10 (padrão)" : $"{n}"))] },
        new("teclado-atraso", "Teclado", "Atraso da repetição", "Tempo segurando a tecla até ela começar a repetir. Não muda o tempo de resposta nos jogos.",
            () => Spi(0x0016).ToString(), v => Conferir(SystemParametersInfoW(0x0017, uint.Parse(v), null, Gravar)))
            { Opcoes = () => [new("0", "Curto"), new("1", "Médio (padrão)"), new("2", "Longo"), new("3", "Muito longo")] },
        new("teclado-velocidade", "Teclado", "Velocidade da repetição", "Quantas vezes a letra repete por segundo com a tecla presa.",
            () => Spi(0x000A).ToString(), v => Conferir(SystemParametersInfoW(0x000B, uint.Parse(v), null, Gravar)))
            { Opcoes = () => [.. Enumerable.Range(0, 32).Select(n => new Opcao($"{n}", n == 31 ? "31 (máxima)" : $"{n}"))] },
        new("teclas-aderencia", "Teclado", "Atalho das Teclas de Aderência", "Abre uma janela quando você aperta Shift cinco vezes, às vezes no meio do jogo.",
            () => (LerAderencia() & 4) != 0 ? "1" : "0", v => GravarAderencia(v == "1"))
        {
            Impedimento = () => (LerAderencia() & 1) != 0 ? "Você usa as Teclas de Aderência, então deixei como está." : null,
            Perfil = Nos("0", "competitivo", "equilibrado", "resposta"),
        },
        new("teclas-filtro", "Teclado", "Atalho das Teclas de Filtro", "Muda o teclado quando você segura o Shift direito por oito segundos, às vezes no meio do jogo.",
            () => (LerFiltro()[1] & 4) != 0 ? "1" : "0", v => GravarFiltro(v == "1"))
        {
            Impedimento = () => (LerFiltro()[1] & 1) != 0 ? "Você usa as Teclas de Filtro, então deixei como está." : null,
            Perfil = Nos("0", "competitivo", "equilibrado", "resposta"),
        },
        // ---------- placa NVIDIA ----------
        Painel("nv-energia", "Energia da placa de vídeo", "Mantém a placa acelerada enquanto o jogo está aberto. Ajuda em jogos leves, em que a velocidade dela fica oscilando.", Nvidia.Energia, "5",
            [new("1", "Desempenho máximo"), new("5", "Automática")]) with { Risco = "Gasta mais energia e esquenta um pouco mais, também em alguns programas fora do jogo.", Perfil = Nos("1", "competitivo", "resposta") },
        Painel("nv-fila", "Fila de quadros", "O jogo prepara um quadro por vez em vez de vários, e o comando aparece antes na tela. Vale para jogos em DirectX 9 e 11 sem NVIDIA Reflex.", Nvidia.FilaDeQuadros, "0",
            [new("1", "Curta"), new("0", "O jogo decide")]) with { Risco = "Pode tirar um pouco de FPS quando o processador é o limite.", Perfil = Nos("1", "competitivo", "resposta") },
        Painel("nv-vsync", "Sincronia vertical", "Desligada, o quadro vai para a tela assim que fica pronto, sem esperar a vez.", Nvidia.Vsync, "1620202130",
            [new("138504007", "Desligada em tudo"), new("1620202130", "O jogo decide")]) with { Risco = "A imagem pode aparecer cortada em movimentos rápidos.", Perfil = Nos("138504007", "resposta") },
        Painel("nv-texturas", "Filtro de texturas", "Troca um pouco de nitidez em chão e paredes distantes por alguns quadros a mais. O ganho costuma ser pequeno.", Nvidia.Texturas, "0",
            [new("20", "Mais desempenho"), new("0", "Qualidade")]) with { Risco = "Texturas inclinadas ficam um pouco menos nítidas.", Perfil = Nos("20", "competitivo") },
        Painel("nv-cache", "Espaço para preparar gráficos", "Guarda mais trabalho pronto no disco. Diminui as travadinhas de quem joga muitos jogos.", Nvidia.CacheShaders, "16384",
            [new("102400", "Até 100 GB"), new("16384", "Padrão da NVIDIA"), new("10240", "Até 10 GB")]) with { Risco = "Pode ocupar mais espaço no disco com o tempo." },
        // ---------- tela ----------
        new("tela-hz", "Tela", "Frequência da tela no máximo", "Mais imagens por segundo: movimento mais nítido e comando aparecendo antes.", EstadoWindows.LerHz, EstadoWindows.GravarHz)
        {
            Risco = "Se a tela apagar, espere 15 segundos: ela volta sozinha.",
            Opcoes = () => EstadoWindows.HzMaximos() is var max && EstadoWindows.LerHz() is var agora && agora == max ? [new(max, "No máximo")] : [new(max, "No máximo"), new(agora, "Abaixo do máximo")],
            Aceita = EstadoWindows.HzValido,
            Perfil = p => p is "competitivo" or "equilibrado" or "resposta" ? EstadoWindows.HzMaximos() : null,
        },
        new("tela-vrr", "Tela", "Frequência variável em mais jogos", "Em telas com G-SYNC ou FreeSync, jogos antigos de loja também acompanham o ritmo da placa de vídeo.",
            () => LerPar(Registry.GetValue(Dx, "DirectXUserGlobalSettings", null) as string, "VRROptimizeEnable"), v => GravarPar("VRROptimizeEnable", v))
            { Risco = "Só faz diferença se a tela tiver o recurso.", Normal = v => v == Ajuste.Ausente ? "0" : v },
        // ---------- PC mais leve ----------
        Dword("widgets", "PC mais leve", "Painel de widgets", "Notícias e clima que ficam abertos atrás da barra de tarefas, ocupando memória.",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", padrao: "1") with { Risco = "O botão de widgets some da barra de tarefas.", Reinicia = true, Perfil = Nos("0", "competitivo") },
        Dword("edge-pronto", "PC mais leve", "Edge aberto junto com o Windows", "O navegador Edge fica carregado na memória mesmo sem você abrir.",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", padrao: Ajuste.Ausente) with
            { Outro = _ => "O Edge decide", Risco = "O Edge abre um instante mais devagar e avisa que é gerenciado.", Perfil = Nos("0", "competitivo", "equilibrado", "economia") },   // a Microsoft diz que ele vem ligado em uns PCs e desligado em outros
        Fundo("edge-fundo", "Edge", @"Microsoft\Edge"),
        Fundo("chrome-fundo", "Chrome", @"Google\Chrome"),
        Dword("transparencia", "PC mais leve", "Transparência do Windows", "O efeito de vidro da barra de tarefas e do menu Iniciar usa um pouco da placa de vídeo.",
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", padrao: "1") with { Risco = "Só muda a aparência.", Perfil = Nos("0", "competitivo", "economia") },
        new("animacoes", "PC mais leve", "Animações do Windows", "Sem elas, janelas e menus abrem na hora. Não muda o FPS.",
            () => Spi(0x1042) != 0 ? "1" : "0", v => Conferir(SystemParametersInfoW(0x1043, 0, (void*)int.Parse(v), Gravar))) { Risco = "Só muda a aparência.", Perfil = p => p is "competitivo" && Hardware.Fraco.Value.Length > 0 ? "0" : null },   // em PC com folga, ninguém sente diferença
        // ---------- internet ----------
        new("rede-janela", "Internet", "Velocidade máxima de download", "O Windows ajusta sozinho quanto recebe por vez. Alguns programas de otimização travam isso e limitam a internet rápida.", Rede.LerJanela, Rede.GravarJanela)
            { Opcoes = () => [new("3", "Livre (padrão)"), new("4", "Experimental"), new("2", "Restrita"), new("1", "Muito restrita"), new("0", "Travada")], Perfil = Nos("3", "competitivo", "equilibrado", "internet") },
        new("entrega", "Internet", "Mandar atualizações para outros PCs", "O Windows pode usar a sua internet para enviar atualizações a outros computadores.",
            () => LerDword(Entrega, "DODownloadMode"), v => GravarDword(Entrega, "DODownloadMode", v))
        {
            Risco = "As atualizações do Windows continuam normais, direto da Microsoft.",
            Opcoes = () => [new("1", "Só na sua rede (padrão)"), new("3", "Também pela internet"), new("0", "Desligado")],
            Normal = v => v == Ajuste.Ausente ? "1" : v,
            Aceita = v => v is Ajuste.Ausente or "0" or "1" or "2" or "3" or "99" or "100",
            Perfil = Nos("0", "competitivo", "internet"),
        },
        new("rede-economia", "Internet", "Economia de energia do cabo de rede", "A placa de rede cochila entre um pacote e outro, e acordar leva um instante.", () => Rede.LerOpcao("*EEE") ?? Ajuste.Ausente, v => Rede.GravarOpcao("*EEE", v))
            { Reinicia = true, Impedimento = () => Rede.LerOpcao("*EEE") is null ? "Sua placa de rede não tem essa opção." : null, Perfil = Nos("0", "competitivo", "internet") },
        new("rede-moderacao", "Internet", "Avisos da placa de rede em grupo", "A placa junta pacotes antes de avisar o processador. Desligado, cada pacote chega um pouquinho antes. O ganho é de milésimos de milissegundo.",
            () => Rede.LerOpcao("*InterruptModeration") ?? Ajuste.Ausente, v => Rede.GravarOpcao("*InterruptModeration", v))
            { Risco = "O processador trabalha mais durante downloads grandes.", Reinicia = true, Impedimento = () => Rede.LerOpcao("*InterruptModeration") is null ? "Sua placa de rede não tem essa opção." : null },
        new("rede-dns", "Internet", "Servidor que encontra os sites", "Um servidor de DNS mais rápido abre páginas antes. Não aumenta a velocidade nem muda o ping do jogo.", Rede.LerDns, Rede.GravarDns)
        {
            Risco = "A empresa escolhida passa a ver o nome dos sites que você abre, no lugar da operadora.",
            Impedimento = Rede.ImpedimentoDns,
            Opcoes = () => [new("0", "Automático (operadora)"), .. Rede.Servidores.Select(s => new Opcao(s.Valor, s.Nome))],
            Aceita = Rede.DnsValido,
        },
        .. Fivem.Ajustes,
        .. Laboratorio.Ajustes,
        // ---------- consertos: o que tutorial ou programa ruim costuma estragar. Só entram no plano se estiverem errados ----------
        new("paginacao", "Consertos", "Memória de reserva no disco", "Quando a memória acaba, o Windows usa um pedaço do disco. Sem isso, jogos fecham sozinhos.", LerPaginacao, GravarPaginacao)
        {
            Reinicia = true,
            Risco = "Ocupa alguns gigas do disco.",
            Opcoes = () => [new("1", "Ligada")],
            Outro = v => v == "0" ? "Desligada" : "Personalizada",
            Aceita = v => v is "1" or "0" || Paginas().IsMatch(v),
            Perfil = p => p is "competitivo" or "equilibrado" or "economia" && LerPaginacao() == "0" ? "1" : null,
        },
        new("processador-teto", "Consertos", "Força máxima do processador", "Tutoriais mandam baixar para 99% para esquentar menos. Isso desliga o turbo, e o PC perde velocidade em tudo.",
            () => $"{LerEnergia(Equilibrado, Processador, Teto)}", v => { GravarEnergia(Equilibrado, Processador, Teto, uint.Parse(v)); if (PlanoAtual() == Equilibrado) MudarPlano(Equilibrado); })
        {
            Risco = "Volta a esquentar como saiu de fábrica.",
            Impedimento = () => Planos().Any(p => p.Valor == Equilibrado) ? null : "Este Windows não tem o plano Equilibrado.",
            Opcoes = () => [new("100", "100%")],
            Outro = v => v + "%",
            Aceita = v => uint.TryParse(v, out var n) && n <= 100,
            Perfil = p => p is "competitivo" or "equilibrado" && LerEnergia(Equilibrado, Processador, Teto) < 100 ? "100" : null,
        },
        Partida("nucleos", "Limite de processador", "Uma opção de teste do Windows que faz ele usar só uma parte do processador. Muito tutorial manda mexer nela, e o PC fica mais lento.", "numproc"),
        Partida("memoria-cortada", "Limite de memória", "Uma opção de teste do Windows que esconde parte da memória. Muito tutorial manda mexer nela, e o PC fica mais lento.", "removememory"),
        Partida("memoria-teto", "Teto de memória", "Uma opção de teste do Windows que ignora a memória acima de um ponto. Não deveria estar ligada.", "truncatememory"),
        // ---------- avançado: nunca entra em perfil ----------
        new("relogio", "Consertos", "Relógio antigo forçado", "Sobra de tutoriais da internet que obriga o Windows a usar um relógio mais lento. A Microsoft só recomenda para testes.", LerRelogio, GravarRelogio)
            { Reinicia = true, Normal = v => v == Ajuste.Ausente ? "0" : v, Opcoes = () => [new("0", "Escolha do Windows")], Outro = _ => "Forçado", Aceita = v => v is "0" or "1" or Ajuste.Ausente, Perfil = p => p is "competitivo" or "equilibrado" or "resposta" && LerRelogio() == "1" ? "0" : null },
        new("memoria-protegida", "Avançado", "Integridade de Memória", "Proteção do Windows contra programas maliciosos no coração do sistema. Desligar costuma render de 3% a 6% de FPS, e até 10% em alguns jogos.",
            () => LerDword(Hvci, "Enabled"), v => GravarDword(Hvci, "Enabled", v))
        {
            Risco = "Desligar deixa o PC mais exposto. Valorant e outros jogos com anti-cheat podem exigir ligada para abrir.",
            Reinicia = true,
            Normal = v => v == Ajuste.Ausente ? "0" : v,
            Impedimento = () => LerDword(Hvci, "Locked") == "1" ? "Está travada pela placa-mãe ou por quem administra este PC."
                : Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DeviceGuard", "HypervisorEnforcedCodeIntegrity", null) is not null ? "Quem administra este PC definiu essa opção." : null,
        },
    ];

    public static Ajuste? Achar(string id) => Todos.FirstOrDefault(a => a.Id == id);

    // ---------- registro ----------
    /// <summary>Navegador que continua rodando depois de fechado. Vem desligado; só entra no plano de quem ligou.</summary>
    static Ajuste Fundo(string id, string nome, string pasta) => new(id, "PC mais leve", $"{nome} funcionando depois de fechado", $"O navegador {nome} continua rodando depois que você fecha a janela.",
        () => LerDword($@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\{pasta}", "BackgroundModeEnabled"), v => GravarDword($@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\{pasta}", "BackgroundModeEnabled", v))
    {
        Risco = $"Avisos de sites só chegam com ele aberto, e o {nome} avisa que é gerenciado.",
        Normal = v => v != Ajuste.Ausente ? v : LigouFundo(pasta) ? "1" : "0",
        Impedimento = () => Directory.Exists(DadosDe(pasta)) ? null : $"Você não usa o {nome}.",
        Perfil = Nos("0", "competitivo", "equilibrado", "economia"),
    };
    static string DadosDe(string pasta) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), pasta, "User Data");
    static bool LigouFundo(string pasta) { try { return LigouFundoNo(File.ReadAllText(Path.Combine(DadosDe(pasta), "Local State"))); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; } }
    /// <summary>Do arquivo de opções do navegador, só esta escolha interessa.</summary>
    internal static bool LigouFundoNo(string opcoes)
    {
        try { return System.Text.Json.Nodes.JsonNode.Parse(opcoes)?["background_mode"]?["enabled"]?.GetValueKind() == System.Text.Json.JsonValueKind.True; }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException) { return false; }
    }

    internal static Ajuste Dword(string id, string area, string nome, string explica, string chave, string valor, string padrao) =>
        new(id, area, nome, explica, () => LerDword(chave, valor), v => GravarDword(chave, valor, v)) { Normal = v => v == Ajuste.Ausente ? padrao : v };

    internal static string LerDword(string chave, string nome) => Registry.GetValue(chave, nome, null) switch
    {
        null => Ajuste.Ausente,
        int n => ((uint)n).ToString(),
        _ => throw new InvalidDataException($"{nome} não é DWORD"),   // formato estranho: melhor não tocar do que perder o original
    };

    internal static void GravarDword(string chave, string nome, string v)
    {
        if (v == Ajuste.Ausente) ApagarValor(chave, nome);
        else Registry.SetValue(chave, nome, unchecked((int)uint.Parse(v)), RegistryValueKind.DWord);
    }

    /// <summary>Uma opção do painel da NVIDIA. O valor de fábrica fica como "ausente", e desfazer devolve a ele.</summary>
    static Ajuste Painel(string id, string nome, string explica, uint opcao, string fabrica, Opcao[] opcoes) => new(id, "Placa de vídeo", nome, explica, () => Nvidia.Ler(opcao), v => Nvidia.Gravar(opcao, v))
    {
        Impedimento = () => !Nvidia.Presente ? "Só existe em placas NVIDIA." : Nvidia.Responde ? null : "O driver da NVIDIA não respondeu. Instale o mais novo e abra o app de novo.",
        Opcoes = () => opcoes,
        Normal = v => v == Ajuste.Ausente ? fabrica : v,
        Aceita = v => v == Ajuste.Ausente || uint.TryParse(v, out _),
    };

    // ---------- opções de partida do Windows ----------
    /// <summary>O nome da opção não é traduzido; o "Yes/Sim" é.</summary>
    internal static string? DaPartida(string saida, string opcao) =>
        saida.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(opcao + " ", StringComparison.OrdinalIgnoreCase))?[opcao.Length..].Trim();
    static readonly Lock _partida = new();
    internal static string[] Loja = []; internal static string Entrada = "{current}";   // o teste valendo usa um arquivo de partida próprio
    static string? _lida; static long _quando;
    /// <summary>Uma leitura só para todas as opções: chamar o bcdedit a cada uma deixaria o exame lento.</summary>
    static string? DaPartida(string opcao)
    {
        lock (_partida)
        {
            if (_lida is null || Environment.TickCount64 - _quando > 2000) (_lida, _quando) = (Rede.Rodar("bcdedit.exe", [.. Loja, "/enum", Entrada]), Environment.TickCount64);
            return DaPartida(_lida, opcao);
        }
    }
    static void MudarPartida(string opcao, string? valor)
    {
        lock (_partida) { _lida = null; if (valor is null) Rede.Rodar("bcdedit.exe", [.. Loja, "/deletevalue", Entrada, opcao]); else Rede.Rodar("bcdedit.exe", [.. Loja, "/set", Entrada, opcao, valor]); }
    }

    static Ajuste Partida(string id, string nome, string explica, string opcao) => new(id, "Consertos", nome, explica, () => DaPartida(opcao) ?? "0",
        v => MudarPartida(opcao, v == "0" ? null : v))
    {
        Reinicia = true,
        Opcoes = () => [new("0", "Sem limite")],
        Outro = _ => "Limitado",
        Aceita = v => Limite().IsMatch(v),
        Perfil = p => p is "competitivo" or "equilibrado" or "economia" && DaPartida(opcao) is not null ? "0" : null,
    };
    [GeneratedRegex(@"\A(0x[0-9a-fA-F]{1,16}|\d{1,10})\z")] private static partial Regex Limite();

    // ---------- arquivo de paginação: "1" o Windows cuida, "0" desligada, ou o que a pessoa escolheu, um disco por linha ----------
    const string Memoria = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", TodosOsDiscos = @"?:\pagefile.sys";
    static string LerPaginacao() => Paginacao(Registry.GetValue(Memoria, "PagingFiles", null) as string[]);
    internal static string Paginacao(string[]? l) => l?.Where(x => x.Length > 0).ToArray() switch
        { null => throw new InvalidDataException("PagingFiles"), [] => "0", [TodosOsDiscos] => "1", var x => string.Join('|', x) };
    static void GravarPaginacao(string v) => Registry.SetValue(Memoria, "PagingFiles", v switch { "1" => [TodosOsDiscos], "0" => [], _ => v.Split('|') }, RegistryValueKind.MultiString);
    [GeneratedRegex(@"\A[A-Za-z?]:\\pagefile\.sys( \d{1,7} \d{1,7})?(\|[A-Za-z]:\\pagefile\.sys( \d{1,7} \d{1,7})?){0,7}\z")] internal static partial Regex Paginas();

    // ---------- modo de energia do Windows 11 (powrprof.h) ----------
    const string ModoForte = "ded574b5-45a0-4f42-8737-46345c09c238", ModoMeio = "00000000-0000-0000-0000-000000000000", ModoFraco = "961cc777-2547-4f9d-8174-7d86181b8a7a";
    static string LerModo() { if (!TemModo.Value) return ModoMeio; Guid g; Conferir(PowerGetUserConfiguredACPowerMode(&g)); return g.ToString(); }
    static void GravarModo(string v) { var g = Guid.Parse(v); Conferir(PowerSetUserConfiguredACPowerMode(&g)); }

    static string LerRelogio() => DaPartida("useplatformclock") is not { } v ? Ajuste.Ausente : v is ['N' or 'n', ..] ? "0" : "1";
    static void GravarRelogio(string v)
    {
        MudarPartida("useplatformclock", v == Ajuste.Ausente ? null : v == "1" ? "yes" : "no");
    }

    static void ApagarValor(string chave, string nome)
    {
        var (raiz, resto) = chave.StartsWith("HKEY_CURRENT_USER\\") ? (Registry.CurrentUser, chave[18..]) : (Registry.LocalMachine, chave[19..]);
        using var k = raiz.OpenSubKey(resto, writable: true);
        k?.DeleteValue(nome, throwOnMissingValue: false);
    }

    // ---------- jogos em janela: um par dentro de uma lista "chave=valor;" que outros ajustes também usam ----------
    const string Par = "SwapEffectUpgradeEnable";
    static string LerJanela() => LerPar(Registry.GetValue(Dx, "DirectXUserGlobalSettings", null) as string, Par);
    static void GravarJanela(string v) => GravarPar(Par, v);
    static void GravarPar(string nome, string v)
    {
        var novo = TrocarPar(Registry.GetValue(Dx, "DirectXUserGlobalSettings", null) as string, nome, v);
        if (novo.Length == 0) ApagarValor(Dx, "DirectXUserGlobalSettings"); else Registry.SetValue(Dx, "DirectXUserGlobalSettings", novo);
    }

    internal static string LerPar(string? lista, string nome) =>
        lista?.Split(';').Select(p => p.Split('=', 2)).FirstOrDefault(p => p.Length == 2 && p[0].Trim() == nome)?[1].Trim() ?? Ajuste.Ausente;

    internal static string TrocarPar(string? lista, string nome, string valor)
    {
        var pares = (lista ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        var i = pares.FindIndex(p => p.Split('=')[0].Trim() == nome);
        if (valor == Ajuste.Ausente) { if (i >= 0) pares.RemoveAt(i); }
        else if (i >= 0) pares[i] = $"{nome}={valor}";
        else pares.Add($"{nome}={valor}");
        return string.Concat(pares.Select(p => p + ";"));
    }

    // ---------- plano de energia ----------
    static string PlanoAtual()
    {
        Conferir(PowerGetActiveScheme(0, out var p));
        try { return ((Guid*)p)->ToString(); } finally { LocalFree(p); }
    }

    static void MudarPlano(string v)
    {
        var g = Guid.Parse(v); var nosso = Guid.Parse(Nosso);
        var existe = Existentes().Any(p => p.Valor == Nosso);
        if (v == Nosso && !existe) CriarNosso(nosso);
        Conferir(PowerSetActiveScheme(0, &g));
        if (v != Nosso && existe) Conferir(PowerDeleteScheme(0, &nosso));   // desfeito é desfeito: não sobra plano extra
    }

    /// <summary>
    /// Cópia do Alto desempenho sem as duas economias que atrasam a resposta: suspensão das portas USB e do barramento da placa de vídeo.
    /// Nos X3D parte do Equilibrado, porque é ele que escolhe os núcleos certos.
    /// </summary>
    static void CriarNosso(Guid nosso)
    {
        var origem = Guid.Parse(X3d.Value || Existentes().All(p => p.Valor != Alto) ? Equilibrado : Alto);
        var destino = &nosso;
        Conferir(PowerDuplicateScheme(0, &origem, &destino));
        try
        {
            fixed (char* n = NomeNosso) Conferir(PowerWriteFriendlyName(0, &nosso, null, null, (byte*)n, (uint)(NomeNosso.Length + 1) * 2));
            // USB e barramento sem cochilo; e processador liberado até 100%, que muito tutorial corta para 99%.
            GravarEnergia(Nosso, "2a737441-1930-4402-8d77-b2bebba308a3", "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", 0);
            GravarEnergia(Nosso, "501a4d13-42af-4429-9fd1-a8218c268e20", "ee12f906-d277-404b-b6da-e5fa1a576df5", 0);
            GravarEnergia(Nosso, Processador, Teto, 100);
        }
        catch { PowerDeleteScheme(0, &nosso); throw; }
    }

    const string Processador = "54533251-82be-4824-96c1-47b60b740d00", Teto = "bc5038f7-23e0-4960-96da-33abaf5935ec";
    static uint LerEnergia(string plano, string sub, string conf)
    {
        Guid p = Guid.Parse(plano), s = Guid.Parse(sub), c = Guid.Parse(conf); uint v;
        Conferir(PowerReadACValueIndex(0, &p, &s, &c, &v));
        return v;
    }
    static void GravarEnergia(string plano, string sub, string conf, uint v)
    {
        Guid p = Guid.Parse(plano), s = Guid.Parse(sub), c = Guid.Parse(conf);
        Conferir(PowerWriteACValueIndex(0, &p, &s, &c, v));
        if (LerEnergia(plano, sub, conf) != v) throw new InvalidDataException("o Windows não guardou a opção de energia");
    }

    const string NomeNosso = "Ligeirinho";
    static Opcao[] Planos() => Existentes() is var l && l.Any(p => p.Valor == Nosso) ? l : [.. l, new(Nosso, NomeNosso)];

    static Opcao[] Existentes()
    {
        var lista = new List<Opcao>();
        for (uint i = 0; ; i++)
        {
            Guid g; uint tam = 16;
            if (PowerEnumerate(0, null, null, 16, i, &g, ref tam) != 0) break;   // 16 = ACCESS_SCHEME
            var buf = new byte[1024]; tam = 1024;
            fixed (byte* b = buf)
                lista.Add(new(g.ToString(), g.ToString() == Nosso ? NomeNosso : PowerReadFriendlyName(0, &g, null, null, b, ref tam) == 0 ? Encoding.Unicode.GetString(buf, 0, (int)tam).TrimEnd('\0') : "Plano sem nome"));
        }
        return [.. lista];
    }

    // ---------- mouse e teclado ----------
    const uint Gravar = 3;   // SPIF_UPDATEINIFILE | SPIF_SENDCHANGE: vale agora e depois de reiniciar

    static int Spi(uint acao) { int v = 0; Conferir(SystemParametersInfoW(acao, 0, &v, 0)); return v; }

    static string LerAceleracao() { var m = stackalloc int[3]; Conferir(SystemParametersInfoW(0x0003, 0, m, 0)); return $"{m[0]},{m[1]},{m[2]}"; }
    static void GravarAceleracao(string v) { var n = v.Split(',').Select(int.Parse).ToArray(); fixed (int* p = n) Conferir(SystemParametersInfoW(0x0004, 0, p, Gravar)); }

    static uint LerAderencia() { var s = stackalloc uint[2] { 8, 0 }; Conferir(SystemParametersInfoW(0x003A, 8, s, 0)); return s[1]; }
    static void GravarAderencia(bool atalho) { var s = stackalloc uint[2] { 8, atalho ? LerAderencia() | 4 : LerAderencia() & ~4u }; Conferir(SystemParametersInfoW(0x003B, 8, s, Gravar)); }

    static uint[] LerFiltro() { uint[] f = [24, 0, 0, 0, 0, 0]; fixed (uint* p = f) Conferir(SystemParametersInfoW(0x0032, 24, p, 0)); return f; }
    static void GravarFiltro(bool atalho) { var f = LerFiltro(); f[1] = atalho ? f[1] | 4 : f[1] & ~4u; fixed (uint* p = f) Conferir(SystemParametersInfoW(0x0033, 24, p, Gravar)); }

    [GeneratedRegex(@"\A\d{1,3},\d{1,3},[0-2]\z")] private static partial Regex Limiares();

    // ---------- placa de vídeo: pergunta ao driver, não ao registro ----------
    static (bool, bool) FilaDaPlaca()
    {
        var ad = new DISPLAY_DEVICEW { cb = (uint)sizeof(DISPLAY_DEVICEW) };
        for (uint i = 0; EnumDisplayDevicesW(null, i, &ad, 0); i++)
        {
            if ((ad.StateFlags & 4) == 0) continue;   // só a placa do monitor principal
            var abrir = new ABRIR();
            for (var c = 0; c < 32; c++) abrir.Nome[c] = ad.DeviceName[c];
            if (D3DKMTOpenAdapterFromGdiDisplayName(&abrir) != 0) return default;
            uint caps = 0;
            var q = new CONSULTA { Adaptador = abrir.Adaptador, Tipo = 70, Dados = &caps, Tamanho = 4 };   // KMTQAITYPE_WDDM_2_7_CAPS
            var ok = D3DKMTQueryAdapterInfo(&q) == 0;
            var h = abrir.Adaptador;
            D3DKMTCloseAdapter(&h);
            return ok ? ((caps & 1) != 0, (caps & 2) != 0) : default;   // bit 0 HwSchSupported, bit 1 HwSchEnabled
        }
        return default;
    }

    [StructLayout(LayoutKind.Sequential)] struct ABRIR { public fixed char Nome[32]; public uint Adaptador, LuidBaixo; public int LuidAlto; public uint Fonte; }
    [StructLayout(LayoutKind.Sequential)] struct CONSULTA { public uint Adaptador; public int Tipo; public void* Dados; public uint Tamanho; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICEW { public uint cb; public fixed char DeviceName[32]; public fixed char DeviceString[128]; public uint StateFlags; public fixed char DeviceID[128]; public fixed char DeviceKey[128]; }

    static void Conferir(bool ok) { if (!ok) throw new Win32Exception(Marshal.GetLastPInvokeError()); }
    static void Conferir(uint erro) { if (erro != 0) throw new Win32Exception((int)erro); }

    [LibraryImport("user32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SystemParametersInfoW(uint acao, uint p, void* v, uint ini);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EnumDisplayDevicesW(string? disp, uint i, DISPLAY_DEVICEW* d, uint flags);
    [LibraryImport("powrprof")] private static partial uint PowerGetActiveScheme(nint raiz, out nint guid);
    [LibraryImport("powrprof")] private static partial uint PowerGetUserConfiguredACPowerMode(Guid* g);
    [LibraryImport("powrprof")] private static partial uint PowerSetUserConfiguredACPowerMode(Guid* g);
    [LibraryImport("powrprof")] private static partial uint PowerSetActiveScheme(nint raiz, Guid* g);
    [LibraryImport("powrprof")] private static partial uint PowerDuplicateScheme(nint raiz, Guid* origem, Guid** destino);
    [LibraryImport("powrprof")] private static partial uint PowerDeleteScheme(nint raiz, Guid* g);
    [LibraryImport("powrprof")] private static partial uint PowerWriteFriendlyName(nint raiz, Guid* esquema, Guid* sub, Guid* conf, byte* nome, uint tam);
    [LibraryImport("powrprof")] private static partial uint PowerWriteACValueIndex(nint raiz, Guid* esquema, Guid* sub, Guid* conf, uint v);
    [LibraryImport("powrprof")] private static partial uint PowerReadACValueIndex(nint raiz, Guid* esquema, Guid* sub, Guid* conf, uint* v);
    [LibraryImport("powrprof")] private static partial uint PowerEnumerate(nint raiz, Guid* esquema, Guid* sub, uint acesso, uint i, Guid* g, ref uint tam);
    [LibraryImport("powrprof")] private static partial uint PowerReadFriendlyName(nint raiz, Guid* esquema, Guid* sub, Guid* conf, byte* buf, ref uint tam);
    [LibraryImport("kernel32")] private static partial nint LocalFree(nint p);
    [LibraryImport("gdi32")] private static partial int D3DKMTOpenAdapterFromGdiDisplayName(ABRIR* a);
    [LibraryImport("gdi32")] private static partial int D3DKMTQueryAdapterInfo(CONSULTA* q);
    [LibraryImport("gdi32")] private static partial int D3DKMTCloseAdapter(uint* h);
}
