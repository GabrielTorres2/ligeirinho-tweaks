using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tempera;

public enum Acao { Pronto, Minimizar, Maximizar, Fechar, SalvarAparencia, EscolherFundo, RemoverFundo, RelerWindows, AbrirLink,
    Examinar, Otimizar, MudarAjuste, Limpar, LerInicio, MudarInicio, LerApps, RemoverApps, Desfazer, DesfazerTudo, MudarSimulacao,
    LerDesempenho, FecharPrograma, EscolherNoJogo, LigarModoJogo, MedirFps, MedirRede, PararMedida, LerEntrada, MedirMouse, ConfirmarTela, VerMax, LigarMax, DesligarMax, ManterNoMax, ReiniciarPc,
    DesfazerTestes, EsvaziarMemoria, PararServicos, BuscarOverclock, LigarOverclock, ReiniciarNaBios,
    LerLuzes, PintarLuzes, LerVentos, GirarVento }

public record Aparencia(int Intensidade, int Desfoque, int Transparencia, string Destaque, string Barra, string Cena)
{
    public static readonly Aparencia Padrao = new(70, 6, 80, "#C6EE3A", "cima", "auto");
}

public record Comando(Acao Acao)
{
    public Aparencia? Aparencia { get; init; }
    /// <summary>Uma chave conhecida: link, ajuste, perfil ou item de início, conforme a ação.</summary>
    public string Id { get; init; } = "";
    public string Valor { get; init; } = "";
    public string[] Itens { get; init; } = [];
    public string[] Limpeza { get; init; } = [];
    public bool Ligado { get; init; }
    /// <summary>No Otimizar: também desligar os programas dispensáveis que abrem com o Windows.</summary>
    public bool Inicio { get; init; }
    public int Numero { get; init; }
}

/// <summary>
/// Única porta de entrada da interface. Só existe o que está nesta lista: ID fixo, parâmetro validado.
/// Texto livre, caminho de arquivo e endereço nunca vêm da interface.
/// </summary>
public static partial class Comandos
{
    static readonly Dictionary<string, Acao> SemParametro = new()
    {
        ["app.pronto"] = Acao.Pronto,
        ["janela.minimizar"] = Acao.Minimizar,
        ["janela.maximizar"] = Acao.Maximizar,
        ["janela.fechar"] = Acao.Fechar,
        ["aparencia.escolherFundo"] = Acao.EscolherFundo,
        ["aparencia.removerFundo"] = Acao.RemoverFundo,
        ["windows.reler"] = Acao.RelerWindows,
        ["exame.fazer"] = Acao.Examinar,
        ["inicio.ler"] = Acao.LerInicio,
        ["apps.ler"] = Acao.LerApps,
        ["tempo.desfazerTudo"] = Acao.DesfazerTudo,
        ["desempenho.ler"] = Acao.LerDesempenho,
        ["fps.medir"] = Acao.MedirFps,
        ["rede.medir"] = Acao.MedirRede,
        ["medida.parar"] = Acao.PararMedida,
        ["entrada.ler"] = Acao.LerEntrada,
        ["tela.confirmar"] = Acao.ConfirmarTela,
        ["pc.reiniciar"] = Acao.ReiniciarPc,
        ["max.ver"] = Acao.VerMax,
        ["max.desligar"] = Acao.DesligarMax,
        ["tempo.desfazerTestes"] = Acao.DesfazerTestes,
        ["memoria.esvaziar"] = Acao.EsvaziarMemoria,
        ["servicos.parar"] = Acao.PararServicos,
        ["pc.bios"] = Acao.ReiniciarNaBios,
        ["placa.ligar"] = Acao.LigarOverclock,
        ["luzes.ler"] = Acao.LerLuzes,
        ["ventos.ler"] = Acao.LerVentos,
    };

    // A interface manda só a chave; o endereço mora aqui.
    public static readonly IReadOnlyDictionary<string, string> Links = new Dictionary<string, string>
    {
        ["baixar"] = "https://github.com/GabrielTorres2/ligeirinho-tweaks/releases/latest/download/LigeirinhoTweaks.exe",
        ["pawnio"] = "https://pawnio.eu/",
        ["tela"] = "ms-settings:display-advanced",
        ["isolamento"] = "windowsdefender://coreisolation",
        ["defender"] = "windowsdefender://threatsettings",
        ["luzes"] = "ms-settings:personalization-lighting",
        ["loja"] = "ms-windows-store://home",
        ["nvidia"] = "https://www.nvidia.com/pt-br/drivers/",
        ["amd"] = "https://www.amd.com/pt/support/download/drivers.html",
        ["intel"] = "https://www.intel.com.br/content/www/br/pt/support/detect.html",
        ["realtek"] = "https://www.realtek.com/Download/List?cate_id=584",
    };

    static readonly HashSet<string> IdsAjustes = [.. Catalogo.Todos.Select(a => a.Id)], IdsLimpeza = [.. Limpeza.Todas.Select(l => l.Id)], IdsApps = [.. Apps.Lista.Select(a => a.Id)];

    /// <summary>Devolve nulo para qualquer coisa fora da lista.</summary>
    public static Comando? Ler(string? json)
    {
        if (json is null or { Length: 0 or > 2000 }) return null;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 4 });
            var raiz = doc.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object || Texto(raiz, "id") is not { } id) return null;
            if (SemParametro.TryGetValue(id, out var acao)) return new Comando(acao);
            if (!raiz.TryGetProperty("p", out var p) || p.ValueKind != JsonValueKind.Object) return null;
            return id switch
            {
                "aparencia.salvar" when LerAparencia(p) is { } a => new(Acao.SalvarAparencia) { Aparencia = a },
                "link.abrir" when Texto(p, "link") is { } l && Links.ContainsKey(l) => new(Acao.AbrirLink) { Id = l },
                "otimizar" when Texto(p, "perfil") is { } f && Catalogo.Perfis.Contains(f) && Booleano(p, "restauracao") is { } r
                    && Lista(p, "ajustes", IdsAjustes) is { } i && Lista(p, "limpeza", IdsLimpeza) is { } l => new(Acao.Otimizar) { Id = f, Ligado = r, Itens = i, Limpeza = l, Inicio = Booleano(p, "inicio") == true },
                "ajuste.mudar" when Texto(p, "id") is { } i && IdsAjustes.Contains(i) && Texto(p, "valor") is { } v && Valor().IsMatch(v) => new(Acao.MudarAjuste) { Id = i, Valor = v },
                "limpeza.executar" when Lista(p, "itens", IdsLimpeza) is { Length: > 0 } l => new(Acao.Limpar) { Limpeza = l },
                "inicio.mudar" when Texto(p, "id") is { } i && Resumo().IsMatch(i) && Booleano(p, "ligado") is { } b => new(Acao.MudarInicio) { Id = i, Ligado = b },
                "apps.remover" when Lista(p, "itens", IdsApps) is { Length: > 0 } l => new(Acao.RemoverApps) { Itens = l },
                "tempo.desfazer" when Inteiro(p, "numero", 1, int.MaxValue) is { } n => new(Acao.Desfazer) { Numero = n },
                "programa.fechar" when Texto(p, "id") is { } i && Resumo().IsMatch(i) && Booleano(p, "forcar") is { } b => new(Acao.FecharPrograma) { Id = i, Ligado = b },
                "jogo.escolher" when Texto(p, "id") is { } i && Resumo().IsMatch(i) && Texto(p, "escolha") is "nada" or "frear" or "fechar" => new(Acao.EscolherNoJogo) { Id = Texto(p, "id")!, Valor = Texto(p, "escolha")! },
                "jogo.automatico" when Booleano(p, "ligado") is { } b => new(Acao.LigarModoJogo) { Ligado = b },
                "max.ligar" when Texto(p, "jogo") is { } j && Max.Jogos.Contains(j) => new(Acao.LigarMax) { Id = j },
                "max.manter" when Texto(p, "id") is { } i && Resumo().IsMatch(i) && Booleano(p, "ligado") is { } b => new(Acao.ManterNoMax) { Id = i, Ligado = b },
                "placa.buscar" when Texto(p, "nivel") is { } n && Overclock.Niveis.Any(x => x.Id == n) => new(Acao.BuscarOverclock) { Id = n },
                "luzes.cor" when Texto(p, "cor") is { } c && Cor().IsMatch(c) && Inteiro(p, "brilho", 10, 100) is { } b => new(Acao.PintarLuzes) { Valor = c, Numero = b },
                // Zero é o automático. Quem confere o mínimo de cada ventoinha é o outro lado.
                "vento.girar" when Texto(p, "id") is { } i && Vento().IsMatch(i) && Inteiro(p, "velocidade", 0, 100) is { } v => new(Acao.GirarVento) { Id = i, Numero = v },
                "mouse.medir" when Booleano(p, "ligado") is { } b => new(Acao.MedirMouse) { Ligado = b },
                "modo.simulacao" when Booleano(p, "ligado") is { } b => new(Acao.MudarSimulacao) { Ligado = b },
                _ => null,
            };
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Também usada para ler o arquivo salvo: arquivo adulterado cai no padrão.</summary>
    public static Aparencia? LerAparencia(JsonElement p) =>
        p.ValueKind == JsonValueKind.Object
        && Inteiro(p, "intensidade", 0, 100) is { } i && Inteiro(p, "desfoque", 0, 40) is { } d && Inteiro(p, "transparencia", 0, 100) is { } t
        && Texto(p, "destaque") is { } cor && Cor().IsMatch(cor)
        && Texto(p, "barra") is "esquerda" or "direita" or "cima" && Texto(p, "cena") is "auto" or "leve"
            ? new Aparencia(i, d, t, cor, Texto(p, "barra")!, Texto(p, "cena")!) : null;

    static string? Texto(JsonElement o, string nome) =>
        o.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static int? Inteiro(JsonElement o, string nome, int min, int max) =>
        o.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) && n >= min && n <= max ? n : null;

    static bool? Booleano(JsonElement o, string nome) =>
        o.TryGetProperty(nome, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;

    /// <summary>Um único item desconhecido ou repetido derruba o pedido inteiro.</summary>
    static string[]? Lista(JsonElement o, string nome, HashSet<string> conhecidos)
    {
        if (!o.TryGetProperty(nome, out var v) || v.ValueKind != JsonValueKind.Array || v.GetArrayLength() > conhecidos.Count) return null;
        var itens = v.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String ? e.GetString()! : "").ToArray();
        return itens.All(conhecidos.Contains) && itens.Distinct().Count() == itens.Length ? itens : null;
    }

    [GeneratedRegex(@"\A([0-9a-f,-]{1,40}|ausente)\z")]
    private static partial Regex Valor();

    [GeneratedRegex(@"\A[0-9a-f]{12}\z")]
    private static partial Regex Resumo();

    [GeneratedRegex(@"\A#[0-9a-fA-F]{6}\z")]
    internal static partial Regex Cor();

    [GeneratedRegex(@"\A(placa-de-video|mae-[0-9]{1,2})\z")]
    private static partial Regex Vento();
}
