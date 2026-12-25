using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace Tempera;

/// <summary>
/// Gráficos do FiveM, no arquivo de configurações que o próprio jogo usa. O jogo aberto grava por cima ao sair, por isso só mexe com ele fechado.
/// </summary>
public static partial class Fivem
{
    static readonly string Arquivo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CitizenFX", "gta5_settings.xml");
    static readonly string[] Niveis = ["Normal", "Alta", "Muito alta", "Ultra"];

    static Opcao[] Ate(int n, string? zero = null) => [.. Enumerable.Range(0, n + 1).Select(i => new Opcao($"{i}", i == 0 ? zero ?? Niveis[0] : zero is null ? Niveis[i] : Niveis[i - 1]))];
    static readonly Opcao[] Partes = [new("0.000000", "Mínima"), new("0.500000", "Metade"), new("1.000000", "Máxima")];

    /// <summary>Do que mais pesa para o que menos pesa, na ordem dos testes publicados da NVIDIA e da GamersNexus.</summary>
    public static readonly Ajuste[] Ajustes =
    [
        new("fivem-imagem", "FiveM", "Tamanho da imagem do jogo", "É o que mais muda o FPS em placa de vídeo simples: menos pontos para desenhar em cada quadro.", LerImagem, GravarImagem)
        {
            Risco = "A imagem fica menos nítida, e o jogo passa a abrir em tela cheia.",
            Impedimento = Livre,
            Opcoes = () =>
            {
                Opcao[] l = [.. Imagens(EstadoWindows.Tamanhos()).Select(t => new Opcao($"{t.L}-{t.A}-0", $"{t.L} por {t.A}"))];
                return LerImagem() is var agora && l.Any(o => o.Valor == agora) ? l : [new(agora, agora.EndsWith("-2") ? "Igual ao monitor" : agora.EndsWith("-1") ? "Em janela" : agora[..^2].Replace("-", " por ")), .. l];
            },
            Aceita = v => Imagem().IsMatch(v),
            Perfil = p => p == "fivem" && Hardware.VideoFraco.Value && Valor(File.ReadAllText(Arquivo), "ScreenHeight") is { } a && int.TryParse(a, out var agora) && agora > 768
                && Imagens(EstadoWindows.Tamanhos()).Where(t => t.A <= 768).OrderByDescending(t => t.A).FirstOrDefault() is { A: > 0 } t ? $"{t.L}-{t.A}-0" : null,
        },
        Um("posfx", "PostFX", "Efeitos de imagem", "Brilho, desfoque e luz do sol na câmera. É um dos que mais pesam.", Ate(3), "A imagem fica mais simples."),
        Um("grama", "GrassQuality", "Grama", "Pesa muito fora da cidade, no mato e na montanha.", Ate(3), "Menos grama no chão."),
        Um("msaa", "MSAA", "Suavização MSAA", "Alisa as bordas dos objetos e custa muitos quadros.", [new("0", "Desligada"), new("2", "2x"), new("4", "4x"), new("8", "8x")], "As bordas ficam mais serrilhadas."),
        Um("sombras", "ShadowQuality", "Sombras", "Desenhar as sombras dá trabalho para o processador e para a placa de vídeo.", Ate(3, "Desligadas"), "O jogo fica sem sombras."),
        Um("shaders", "ShaderQuality", "Detalhe dos materiais", "Relevo de rua, parede e chão.", Ate(2), "Rua e paredes ficam mais lisas."),
        Um("distancia", "LodScale", "Distância dos detalhes", "Até onde o jogo desenha objetos com detalhe. Pesa no processador.", Partes, "Objetos distantes aparecem mais perto de você."),
        Um("gente", "CityDensity", "Carros e pessoas na rua", "Cada carro e pessoa controlada pelo jogo ocupa o processador. Em muitos servidores, quem manda é o servidor.", Partes, "A cidade fica mais vazia."),
        Um("reflexos", "ReflectionQuality", "Reflexos", "Reflexo em carro, vidro e poça.", Ate(3), "Os carros refletem menos."),
        Um("oclusao", "SSAO", "Sombra de contato", "Escurece cantos e encontros de objetos.", Ate(2, "Desligada"), "Os cantos ficam menos escuros."),
        Um("particulas", "ParticleQuality", "Fumaça e explosões", "Ajuda quando há muito tiro, fumaça e batida na tela.", Ate(2), "Fumaça e fogo mais simples."),
        Um("agua", "WaterQuality", "Água", "Só pesa perto de rio, mar e piscina.", Ate(2), "A água fica mais simples."),
        Um("relevo", "Tessellation", "Relevo extra", "Mais detalhe em árvores e pedras.", Ate(3, "Desligado"), "Árvores e pedras mais simples."),
        Um("vsync", "VSync", "Sincronia vertical", "Prende o FPS na frequência da tela e aumenta o atraso.", [new("0", "Desligada"), new("1", "Ligada"), new("2", "Pela metade")], "A imagem pode aparecer cortada em movimentos rápidos."),
    ];

    static string? Livre() => !File.Exists(Arquivo) ? "O FiveM não está instalado, ou ainda não foi aberto nenhuma vez." : Aberto() ? FecheAntes : null;

    // ---------- tamanho da imagem: "largura-altura-modo" (0 tela cheia, 1 janela, 2 sem borda; sem borda sempre usa o tamanho da área de trabalho) ----------
    [GeneratedRegex(@"\A(\d{3,4})-(\d{3,4})-([0-2])\z")] internal static partial Regex Imagem();
    [GeneratedRegex(@"<(ScreenWidth|ScreenHeight|Windowed)\s+value=""(\d{1,4})""")] private static partial Regex Partes3();
    static string LerImagem() => LerImagem(File.ReadAllText(Arquivo));
    internal static string LerImagem(string xml)
    {
        var p = Partes3().Matches(xml).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        var v = $"{p.GetValueOrDefault("ScreenWidth")}-{p.GetValueOrDefault("ScreenHeight")}-{p.GetValueOrDefault("Windowed")}";
        return Imagem().IsMatch(v) ? v : throw new InvalidDataException("tamanho da imagem");
    }
    internal static string TrocarImagem(string xml, string v)
    {
        var m = Imagem().Match(v);
        if (!m.Success) throw new InvalidDataException(v);
        return Partes3().Replace(xml, x => $"<{x.Groups[1].Value} value=\"{m.Groups[x.Groups[1].Value switch { "ScreenWidth" => 1, "ScreenHeight" => 2, _ => 3 }].Value}\"");
    }
    static void GravarImagem(string v) => Salvar(xml => TrocarImagem(xml, v));

    /// <summary>Só tamanhos com o mesmo formato da tela, para a imagem não esticar.</summary>
    internal static (int L, int A)[] Imagens((int L, int A)[] tela)
    {
        if (tela.Length == 0) return [];
        var (l, a) = tela.MaxBy(t => t.L * t.A);
        return [.. tela.Where(t => t.A >= 600 && Math.Abs(t.L / (double)t.A - l / (double)a) < 0.02).OrderByDescending(t => t.A)];
    }

    static Ajuste Um(string id, string marca, string nome, string explica, Opcao[] opcoes, string risco) => new("fivem-" + id, "FiveM", nome, explica, () => Valor(File.ReadAllText(Arquivo), marca) ?? throw new InvalidDataException(marca), v => Gravar(marca, v))
    {
        Risco = risco,
        Impedimento = Livre,
        Opcoes = () => opcoes,
        Normal = v => opcoes.FirstOrDefault(o => Numero(o.Valor) == Numero(v))?.Valor ?? v,
        Aceita = v => Valido().IsMatch(v),
        Perfil = p => p == "fivem" ? opcoes[0].Valor : null,
    };

    const string FecheAntes = "Feche o FiveM primeiro: ele grava por cima quando fecha.";
    public static bool Instalado => File.Exists(Arquivo);
    /// <summary>O jogo roda como FiveM_b3258_GTAProcess; o número muda conforme o servidor.</summary>
    public static bool Aberto() { var l = Process.GetProcesses(); try { return l.Any(p => p.ProcessName.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase)); } finally { foreach (var p in l) p.Dispose(); } }

    /// <summary>O jogo de verdade, um para cada versão que os servidores já pediram.</summary>
    public static string[] Executaveis()
    {
        var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"FiveM\FiveM.app\data\cache\subprocess");
        return Directory.Exists(pasta) ? [.. Directory.EnumerateFiles(pasta, "FiveM_*GTAProcess.exe").Select(f => Path.GetFileName(f)).Order()] : [];
    }

    static double Numero(string v) => double.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : double.NaN;
    static Regex Marca(string marca) => new($@"(<{Regex.Escape(marca)} value="")([^""]*)("" ?/>)");
    internal static string? Valor(string xml, string marca) => Marca(marca).Match(xml) is { Success: true } m && Valido().IsMatch(m.Groups[2].Value) ? m.Groups[2].Value : null;
    /// <summary>Troca só aquele número: o resto do arquivo fica igual, letra por letra.</summary>
    internal static string Trocar(string xml, string marca, string v) => Marca(marca).Replace(xml, m => m.Groups[1].Value + v + m.Groups[3].Value, 1);

    static void Gravar(string marca, string v)
    {
        if (!Valido().IsMatch(v)) throw new InvalidDataException(v);
        Salvar(xml => Trocar(xml, marca, v));
    }
    static void Salvar(Func<string, string> mudar)
    {
        if (Aberto()) throw new EmUso(FecheAntes);   // vale também para desfazer: pareceria certo e se perderia quando o jogo fechasse
        var novo = mudar(File.ReadAllText(Arquivo));
        Disco.Gravar(Arquivo, f => { using var w = new StreamWriter(f, leaveOpen: true); w.Write(novo); });
    }

    [GeneratedRegex(@"\A\d{1,2}(\.\d{1,6})?\z")] private static partial Regex Valido();
}

public record ItemDoJogo(string Nome, string Agora, string Ideal, bool Certo, string Onde);

/// <summary>
/// Valorant: só leitura. As opções ficam na conta da Riot, e mexer em arquivo de jogo com anti-cheat não é trabalho deste app.
/// Aqui ele confere o que está escolhido e diz onde trocar dentro do jogo.
/// </summary>
public static class Valorant
{
    const string Grafico = "Vídeo, Qualidade gráfica", Geral = "Vídeo, Geral";
    static readonly (string Chave, string Nome, string Ideal, string Onde)[] Lista =
    [
        ("MultithreadedRenderingEnabled", "Renderização com várias threads", "True", Grafico), ("NvidiaReflexLowLatencySetting", "NVIDIA Reflex", "2", Geral), ("MaterialQuality", "Materiais", "0", Grafico),
        ("DetailQuality", "Detalhes", "0", Grafico), ("TextureQuality", "Texturas", "0", Grafico), ("UIQuality", "Interface", "0", Grafico), ("bUseVSync", "Sincronia vertical", "False", Grafico),
        ("AntiAliasing", "Suavização de bordas", "0", Grafico), ("BloomQuality", "Brilho", "0", Grafico), ("VignetteEnabled", "Vinheta", "False", Grafico), ("ShadowsEnabled", "Sombras em primeira pessoa", "False", Grafico),
    ];

    public static ItemDoJogo[] Ver()
    {
        try
        {
            var raiz = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"VALORANT\Saved\Config"));
            // Cada conta tem a sua pasta: vale a usada por último.
            if (!raiz.Exists || raiz.EnumerateFiles("RiotUserSettings.ini", SearchOption.AllDirectories).MaxBy(f => f.LastWriteTimeUtc) is not { } conta) return [];
            var jogo = Path.Combine(conta.DirectoryName!, "GameUserSettings.ini");
            return Conferir(File.ReadAllText(conta.FullName) + "\n" + (File.Exists(jogo) ? File.ReadAllText(jogo) : ""));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>O jogo só grava o que foi mudado. O que não está no arquivo não é adivinhado: fica de fora da lista.</summary>
    internal static ItemDoJogo[] Conferir(string texto) => [.. Lista.Select(i => (i, m: Regex.Match(texto, $@"(?m)(?:::|^){i.Chave}=(\w+)\s*$"))).Where(x => x.m.Success)
        .Select(x => new ItemDoJogo(x.i.Nome, Rotulo(x.i.Chave, x.m.Groups[1].Value), Rotulo(x.i.Chave, x.i.Ideal), x.m.Groups[1].Value.Equals(x.i.Ideal, StringComparison.OrdinalIgnoreCase), x.i.Onde))];

    static string Rotulo(string chave, string v) => (chave, v) switch
    {
        ("NvidiaReflexLowLatencySetting", "0") => "Desligado", ("NvidiaReflexLowLatencySetting", "1") => "Ligado", ("NvidiaReflexLowLatencySetting", "2") => "Ligado + Boost",
        ("AntiAliasing" or "BloomQuality", "0") => "Desligado", ("AntiAliasing" or "BloomQuality", _) => "Ligado",
        (_, "True") => "Ligado", (_, "False") => "Desligado", (_, "0") => "Baixo", (_, "1") => "Médio", (_, "2") => "Alto", _ => "Personalizado",
    };
}
