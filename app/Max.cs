using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Tempera;

public record ItemMax(string Id, string Nome, long Memoria, int Processos, string? Protegido, bool Manter, string? Icone);
public record PlanoMax(ItemMax[] Programas, int Telas, bool Papel, string[] Servicos, string[] Jogos, bool? Defender);
/// <param name="Fase">espera (o jogo ainda não abriu), jogando, ou nulo quando está desligado.</param>
public record EstadoMax(string? Fase, string? Jogo, int Fechados, long Memoria, int Telas, int Servicos, int Ajustes, string[] Ficaram);

/// <summary>O que o Modo MAX consegue mexer. Separado para o teste trocar tudo por imitações.</summary>
public record Efeitos
{
    public Func<int> Telas { get; init; } = OutrasTelas.Quantas;
    public Func<bool> ApagarTelas { get; init; } = OutrasTelas.Apagar;
    public Func<bool> AcenderTelas { get; init; } = OutrasTelas.Acender;
    public Func<bool> Papel { get; init; } = PapelDeParede.Aceso;
    public Func<bool, bool> AcenderPapel { get; init; } = PapelDeParede.Acender;
    public Func<string[]> Servicos { get; init; } = Tempera.Servicos.ParaPausar;
    public Func<string, bool> Parar { get; init; } = Tempera.Servicos.Parar;
    public Func<string, bool> Iniciar { get; init; } = Tempera.Servicos.Ligar;
    public Func<string[], (string[] Fechados, string[] Ficaram, long Memoria)> Fechar { get; init; } = c => Programas.FecharTodos(c, Max.Separado);
    public Func<string, bool> Aberto { get; init; } = Max.JogoAberto;
    public Func<bool> QuerSemMesa { get; init; } = Laboratorio.QuerSemMesa;
    public Func<bool> FecharMesa { get; init; } = Laboratorio.FecharMesa;
    public Func<bool> AbrirMesa { get; init; } = Laboratorio.AbrirMesa;
}

/// <summary>
/// Prepara o PC inteiro para um jogo: fecha programas, apaga as outras telas e o papel de parede, pausa serviços e liga os ajustes de desempenho.
/// Tudo que tem volta é escrito em max.json antes de mudar; se o app ou o PC cair, a próxima abertura devolve.
/// </summary>
public class Max(Motor motor, Diario diario, string pasta, Action<EstadoMax> avisar, Efeitos? efeitos = null)
{
    public static readonly string[] Jogos = ["valorant", "fivem", "outro"];
    record Volta(bool Telas, bool Papel, List<string> Servicos, List<int> Ajustes, bool Mesa = false);

    readonly Efeitos _e = efeitos ?? new();
    readonly string _arquivo = Path.Combine(pasta, "max.json");
    readonly Lock _vez = new();
    Volta _volta = new(false, false, [], []);
    DateTime _desde; DateTime? _sumiu;

    public EstadoMax Estado { get; private set; } = new(null, null, 0, 0, 0, 0, 0, []);
    public bool Ativo => Estado.Fase is not null;

    void Anotar(Volta v) { _volta = v; Disco.Gravar(_arquivo, f => JsonSerializer.Serialize(f, v)); }

    public Resultado[] Ligar(string jogo, string[] fechar, bool simulacao)
    {
        lock (_vez)
        {
            if (Ativo) return [new("max", "Modo MAX", "igual", null, null, "Já está ligado.")];
            var telas = _e.Telas(); var servicos = _e.Servicos();
            if (simulacao) return [.. Ajustes(jogo).Select(a => motor.Aplicar(a.Id, a.Valor, true)).Where(r => r.Estado == "simulado"),
                new("max-programas", "Programas", "simulado", null, null, $"Fecharia {fechar.Length}."), new("max-telas", "Outras telas", "simulado", null, null, $"Apagaria {telas}."),
                new("max-servicos", "Serviços", "simulado", null, null, $"Pausaria {servicos.Length}.")];

            var r = new List<Resultado>();
            Anotar(new(false, false, [], []));
            foreach (var (id, valor) in Ajustes(jogo))
            {
                var ja = diario.Ativa(id) is not null;   // o que a pessoa já tinha ligado por conta própria continua ligado depois
                var x = motor.Aplicar(id, valor, false);
                if (x.Estado == "feito" && !ja && diario.Ativa(id) is { } m) Anotar(_volta with { Ajustes = [.. _volta.Ajustes, m.Id] });
                if (x.Estado is "feito" or "falhou") r.Add(x);
            }
            foreach (var s in servicos)
            {
                Anotar(_volta with { Servicos = [.. _volta.Servicos, s] });
                r.Add(Fazer("servico:" + s, Servicos.Fala(s), () => _e.Parar(s), "Pausado."));
            }
            if (telas > 0) { Anotar(_volta with { Telas = true }); r.Add(Fazer("max-telas", "Outras telas", _e.ApagarTelas, "Apagadas.")); }
            if (Certo(_e.Papel)) { Anotar(_volta with { Papel = true }); r.Add(Fazer("max-papel", "Papel de parede", () => _e.AcenderPapel(false), "Apagado.")); }
            var (fechados, ficaram, memoria) = _e.Fechar(fechar);
            r.Add(new("max-programas", "Programas", "feito", null, null, $"{fechados.Length} fechados.") { Bytes = memoria });
            _desde = DateTime.UtcNow; _sumiu = null;
            Mudar(new("espera", jogo, fechados.Length, memoria, r.Any(x => x is { Id: "max-telas", Estado: "feito" }) ? telas : 0, r.Count(x => x.Id.StartsWith("servico:") && x.Estado == "feito"), _volta.Ajustes.Count, ficaram));
            return [.. r];
        }
    }

    /// <summary>Chamado a cada poucos segundos. O FiveM fecha e abre de novo ao trocar de versão, por isso a folga antes de devolver.</summary>
    public void Olhar(DateTime? hora = null)
    {
        lock (_vez)
        {
            if (!Ativo) return;
            var agora = hora ?? DateTime.UtcNow;
            if (_e.Aberto(Estado.Jogo!)) { _sumiu = null; if (Estado.Fase == "espera") Jogando(); return; }
            if (Estado.Fase == "espera") { if (agora - _desde > TimeSpan.FromMinutes(10)) Desligar(); return; }
            if (_sumiu is null) { _sumiu = agora; DevolverMesa(); }   // sem esperar a folga: ninguém fica olhando para uma tela vazia
            if (agora - _sumiu > TimeSpan.FromSeconds(30)) Desligar();
        }
    }

    /// <summary>A área de trabalho só fecha com o jogo já na tela: é ela que abre o jogo.</summary>
    void Jogando()
    {
        if (Certo(_e.QuerSemMesa)) { Anotar(_volta with { Mesa = true }); if (!Certo(_e.FecharMesa)) DevolverMesa(); }
        Mudar(Estado with { Fase = "jogando" });
    }
    bool DevolverMesa() { if (_volta.Mesa && Certo(_e.AbrirMesa)) Anotar(_volta with { Mesa = false }); return !_volta.Mesa; }

    /// <summary>Devolve tudo. Uma falha não impede as outras; o que falhar continua anotado para a próxima tentativa.</summary>
    public string[] Desligar()
    {
        lock (_vez)
        {
            var falta = new List<string>();
            if (!DevolverMesa()) falta.Add("a área de trabalho");
            if (_volta.Telas) { if (Certo(_e.AcenderTelas)) _volta = _volta with { Telas = false }; else falta.Add("as outras telas"); }
            if (_volta.Papel) { if (Certo(() => _e.AcenderPapel(true))) _volta = _volta with { Papel = false }; else falta.Add("o papel de parede"); }
            var servicos = _volta.Servicos.Where(s => !Certo(() => _e.Iniciar(s))).ToList();
            var ajustes = _volta.Ajustes.Where(id => diario.Itens.Any(m => m.Id == id && m.Ativa) && motor.Desfazer(id).Estado != "feito").ToList();
            falta.AddRange(servicos.Select(Servicos.Fala)); if (ajustes.Count > 0) falta.Add("alguns ajustes, que estão em Desfazer");
            if (falta.Count == 0) { _volta = new(false, false, [], []); File.Delete(_arquivo); } else Anotar(_volta with { Servicos = servicos, Ajustes = ajustes });
            Mudar(new(null, null, 0, 0, 0, 0, 0, []));
            return [.. falta];
        }
    }

    /// <summary>Sobrou anotação de uma vez que não terminou (queda de energia, app encerrado): devolve agora.</summary>
    public string[]? Recuperar()
    {
        lock (_vez)
        {
            if (Ativo || !File.Exists(_arquivo)) return null;
            try { if (JsonSerializer.Deserialize<Volta>(File.ReadAllText(_arquivo)) is { Servicos: not null, Ajustes: not null } v) _volta = v with { Servicos = [.. v.Servicos.Where(Servicos.DuranteOJogo.Contains)] }; }
            catch (JsonException) { _volta = new(true, true, [.. Servicos.DuranteOJogo], [], true); }   // arquivo estragado: acende tudo que poderia estar apagado
            return Desligar();
        }
    }

    void Mudar(EstadoMax e) { Estado = e; avisar(e); }
    static bool Certo(Func<bool> f) { try { return f(); } catch (Exception e) when (Motor.DoSistema(e)) { return false; } }
    static Resultado Fazer(string id, string nome, Func<bool> f, string ok)
    {
        try { return f() ? new(id, nome, "feito", null, null, ok) : new(id, nome, "falhou", null, null, "O Windows recusou essa mudança."); }
        catch (Exception e) when (Motor.DoSistema(e)) { return new(id, nome, "falhou", null, null, Motor.Explicar(e)); }
    }

    /// <summary>Os ajustes de desempenho que valem na hora. O que pede reinício não serve para um modo que liga e desliga.</summary>
    internal static IEnumerable<(string Id, string Valor)> Ajustes(string jogo) =>
        from a in Catalogo.Todos where !a.Reinicia && a.Id != "tela-hz"
        let v = a.Perfil("competitivo") ?? a.Perfil("resposta") ?? (jogo == "fivem" ? a.Perfil("fivem") : null)
        where v is not null && a.Impedimento() is null select (a.Id, v);

    static string? _outro;   // no "outro jogo", o primeiro jogo que for para a frente
    internal static bool JogoAberto(string jogo) => jogo switch
    {
        "valorant" => Aberto("VALORANT-Win64-Shipping"),
        "fivem" => Fivem.Aberto(),
        _ => (_outro is not null && Programas.Aberto(_outro)) || (_outro = Programas.JogoEmFoco().Item1) is not null,
    };
    static bool Aberto(string nome) { var l = Process.GetProcessesByName(nome); foreach (var p in l) p.Dispose(); return l.Length > 0; }

    /// <summary>O atalho do menu Iniciar abre o jogo do jeito oficial de cada um.</summary>
    public static string? Atalho(string jogo)
    {
        string P(Environment.SpecialFolder f, string resto) => Path.Combine(Environment.GetFolderPath(f), resto);
        string[] c = jogo switch
        {
            "valorant" => [P(Environment.SpecialFolder.CommonPrograms, @"Riot Games\VALORANT.lnk"), P(Environment.SpecialFolder.Programs, @"Riot Games\VALORANT.lnk")],
            "fivem" => [P(Environment.SpecialFolder.Programs, "FiveM.lnk"), P(Environment.SpecialFolder.LocalApplicationData, @"FiveM\FiveM.exe")],
            _ => [],
        };
        return c.FirstOrDefault(File.Exists);
    }

    static Dictionary<string, string> _ids = [];
    public static string? CaminhoDe(string id) => _ids.GetValueOrDefault(id);

    public static PlanoMax Ver(EscolhasDeJogo escolhas)
    {
        var l = Programas.Todos(Separado);
        _ids = l.ToDictionary(p => Programas.Resumo(p.Caminho), p => p.Caminho);
        return new([.. l.Select(p => new ItemMax(Programas.Resumo(p.Caminho), Programas.Nome(p.Caminho), p.Memoria, p.Ids.Length, Motivo(p.Caminho), escolhas.Mantem(p.Caminho), Inicio.Icone(p.Caminho)))],
            OutrasTelas.Quantas(), Certo(PapelDeParede.Aceso), [.. Servicos.ParaPausar().Select(Servicos.Fala)], [.. Jogos.Where(j => Atalho(j) is not null)], Servicos.DefenderLigado());
    }

    internal static bool Separado(string caminho) => Motivo(caminho) is not null;

    /// <summary>Por que este programa fica aberto. Nulo quer dizer que ele pode fechar.</summary>
    internal static string? Motivo(string caminho)
    {
        bool Tem(params string[] partes) => partes.Any(x => caminho.Contains(x, StringComparison.OrdinalIgnoreCase));
        var nome = Path.GetFileNameWithoutExtension(caminho);
        return Programas.Protecao(caminho)
            ?? (Tem(@"\NVIDIA Corporation\", @"\AMD\", @"\Realtek\", @"\Intel\", "GameInput", "XboxService", "Audio") ? "Cuida de uma peça do PC."
            : Tem(@"\Riot Games\") ? "O Valorant precisa dele."
            : Tem(@"\Steam\", @"\Epic Games\", @"\Rockstar Games\") ? "O jogo pode precisar dele para abrir."
            : Bancos.Contains(nome) ? "Guarda dados. Feche por conta própria." : null);
    }
    static readonly HashSet<string> Bancos = new(StringComparer.OrdinalIgnoreCase) { "mariadbd", "mysqld", "postgres", "sqlservr", "mongod", "redis-server", "vmware-vmx", "VirtualBoxVM" };

    /// <summary>Tudo que está aberto, menos o que tem motivo para ficar e o que a pessoa mandou manter.</summary>
    public static string[] ParaFechar(EscolhasDeJogo escolhas) => [.. Programas.Todos(Separado).Select(p => p.Caminho).Where(c => Motivo(c) is null && !escolhas.Mantem(c))];
}
