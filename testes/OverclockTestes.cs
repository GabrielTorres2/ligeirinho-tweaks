using System.IO;
using Tempera;
using Xunit;

namespace Tempera.Testes;

/// <summary>A placa aqui é de mentira: nenhum destes testes toca na placa do PC.</summary>
public class OverclockTestes
{
    class PlacaFalsa
    {
        public int Nucleo, Memoria, Energia = 115000, AguentaNucleo = 1000, MelhorMemoria = 9000, Calor = 60, Uso;
        public bool Derruba, TravouAntes, Recusa, SemGanho;
        public Random? Vizinho;   // outro programa roubando um pedaço da placa, cada hora um tanto
        public List<string> Escritos = [];
        public Action<PlacaFalsa>? AoRodar;
        public Bancada Bancada(bool notebook = false, bool tomada = true) => new()
        {
            Margem = () => new("Placa de teste", 1000, 6000, Energia, 115000, 130000, 90),
            Ler = () => $"{Nucleo},{Memoria},{Energia}",
            Escrever = v => { if (Recusa && v != "0,0,115000") throw new InvalidDataException("Esta placa não deixa mudar o ritmo dela."); var p = v.Split(',').Select(int.Parse).ToArray(); (Nucleo, Memoria, Energia) = (p[0], p[1], p[2]); Escritos.Add(v); },
            Olhar = () => new(Calor, 2700 + Nucleo, 8500 + Memoria / 2, 0, Uso),
            Rodar = (memoria, _, _) =>
            {
                AoRodar?.Invoke(this);
                if (Nucleo > AguentaNucleo) { if (Derruba) throw new DriverCaiu(); return (0, false); }
                if (SemGanho) return (100, true);
                var sobra = Vizinho is null ? 1 : 1 - 0.15 * Math.Pow(Vizinho.NextDouble(), 2);
                return (sobra * (memoria ? 100 + (Memoria <= MelhorMemoria ? Memoria : 2 * MelhorMemoria - Memoria) / 100.0 : 100 + Nucleo / 10.0), true);
            },
            Fechar = () => { }, Travou = _ => TravouAntes, Esperar = _ => { }, Notebook = () => notebook, NaTomada = () => tomada, Admin = () => true,
        };
    }

    static CancellationToken Ct => TestContext.Current.CancellationToken;
    readonly string _pasta = Directory.CreateTempSubdirectory("tempera-oc").FullName;
    string Marca => Path.Combine(_pasta, "overclock-testando");
    (Overclock Oc, Diario Diario, Motor Motor) Monta(PlacaFalsa p, bool notebook = false, bool tomada = true)
    {
        var b = p.Bancada(notebook, tomada); var d = new Diario(_pasta); var m = new Motor(d, id => Overclock.Achar(id, b));
        return (new(m, d, _pasta, b), d, m);
    }

    [Fact] public void AchaOTetoRecuaUmDegrauEDaParaDesfazer()
    {
        var p = new PlacaFalsa { AguentaNucleo = 100, MelhorMemoria = 600 }; var (oc, d, m) = Monta(p);
        var fases = new List<Andamento>();
        var (r, a) = oc.Buscar("forte", fases.Add, Ct);
        Assert.Equal("feito", r.Estado);
        Assert.Equal((60, 400, 130000), (p.Nucleo, p.Memoria, p.Energia));   // passou em 90 e em 600; fica um degrau abaixo
        Assert.Equal((2700, 2760, 8500, 8700), (a!.NucleoDe, a.NucleoPara, a.MemoriaDe, a.MemoriaPara));
        Assert.Equal(6, a.GanhoNucleo); Assert.Equal(4, a.GanhoMemoria);
        Assert.False(File.Exists(Marca));
        Assert.True(fases.Zip(fases.Skip(1)).All(x => x.First.Parte <= x.Second.Parte) && fases[^1].Parte < 1);
        Assert.Equal("feito", m.Desfazer(d.Ativa(Overclock.Id)!.Id).Estado);
        Assert.Equal((0, 0, 115000), (p.Nucleo, p.Memoria, p.Energia));
    }

    [Fact] public void OutroProgramaUsandoAPlacaNaoEscondeOGanho()
    {
        for (var semente = 0; semente < 40; semente++)
        {
            var p = new PlacaFalsa { Vizinho = new(semente) }; var (_, a) = Monta(p).Oc.Buscar("forte", _ => { }, Ct);
            Assert.Equal((150, 1000), (p.Nucleo, p.Memoria)); Assert.InRange(a!.GanhoNucleo!.Value, 13, 17); Assert.InRange(a.GanhoMemoria!.Value, 8, 12);
            foreach (var f in Directory.GetFiles(_pasta)) File.Delete(f);
        }
    }

    [Fact] public void UmaLeituraRuimDaMemoriaNaoEncerraABusca()
    {
        var ruins = 0; var p = new PlacaFalsa(); var b = p.Bancada();
        // Uma única passada lenta em +600, como apareceu na RTX 4060.
        var com = b with { Rodar = (m, f, s) => { var r = b.Rodar(m, f, s); return m && p.Memoria == 600 && ruins++ < 16 ? (r.Item1 * 0.9, r.Item2) : r; } };
        var d = new Diario(_pasta); new Overclock(new Motor(d, id => Overclock.Achar(id, com)), d, _pasta, com).Buscar("forte", _ => { }, Ct);
        Assert.Equal(1000, p.Memoria);
    }

    [Fact] public void ForteRespeitaOLimiteDele()
    {
        var p = new PlacaFalsa(); Monta(p).Oc.Buscar("forte", _ => { }, Ct);
        Assert.Equal((150, 1000), (p.Nucleo, p.Memoria));
        Assert.All(p.Escritos, v => Assert.True(Overclock.Partes(v) is ( <= 150, <= 1000, <= 130000)));
    }

    [Fact] public void NotebookVaiSoAteAMetadeENuncaNaBateria()
    {
        var p = new PlacaFalsa(); Monta(p, notebook: true).Oc.Buscar("forte", _ => { }, Ct);
        Assert.Equal((60, 400), (p.Nucleo, p.Memoria));
        var q = new PlacaFalsa();
        Assert.Equal("incompativel", Monta(q, notebook: true, tomada: false).Oc.Buscar("forte", _ => { }, Ct).Resultado.Estado);
        Assert.Empty(q.Escritos);
    }

    [Theory]
    [InlineData("driver")] [InlineData("sem folga")] [InlineData("sem ganho")] [InlineData("quente")] [InlineData("recusa")] [InlineData("windows")]
    public void SemSucessoAPlacaVoltaExatamenteAoQueEra(string caso)
    {
        // Já havia um valor de outro programa: é para ele que volta, não para o de fábrica.
        var p = new PlacaFalsa { Nucleo = 5, Memoria = 10, AguentaNucleo = caso is "driver" or "sem folga" ? 20 : 1000, Derruba = caso == "driver", MelhorMemoria = caso is "driver" or "sem folga" ? 0 : 9000,
            SemGanho = caso == "sem ganho", Calor = caso == "quente" ? 86 : 60, Recusa = caso == "recusa", TravouAntes = caso == "windows" };
        if (caso == "recusa") p.Recusa = false;
        var (oc, d, _) = Monta(p);
        if (caso == "recusa") { (p.Nucleo, p.Memoria) = (0, 0); p.Recusa = true; }
        var antes = (p.Nucleo, p.Memoria, p.Energia);
        var (r, a) = oc.Buscar("insano", _ => { }, Ct);
        Assert.Contains(r.Estado, (string[])["igual", "falhou"]); Assert.Null(a);
        Assert.Equal(antes, (p.Nucleo, p.Memoria, p.Energia));
        Assert.Null(d.Ativa(Overclock.Id)); Assert.False(File.Exists(Marca));
    }

    [Fact] public void PlacaOcupadaNemComeca()
    {
        var p = new PlacaFalsa { Uso = 80 };
        Assert.Equal("falhou", Monta(p).Oc.Buscar("forte", _ => { }, Ct).Resultado.Estado); Assert.Empty(p.Escritos);
    }

    [Fact] public void CancelarOuFecharOAppNoMeioDevolveAPlaca()
    {
        using var fim = new CancellationTokenSource();
        var p = new PlacaFalsa { AoRodar = x => { if (x.Nucleo == 60) fim.Cancel(); } };
        Assert.Contains("cancelado", Monta(p).Oc.Buscar("forte", _ => { }, fim.Token).Resultado.Mensagem);
        Assert.Equal((0, 0, 115000), (p.Nucleo, p.Memoria, p.Energia));

        Overclock oc = null!; var q = new PlacaFalsa { AoRodar = x => { if (x.Nucleo == 60) oc.Abortar(); } };   // a janela fechou enquanto a placa trabalhava
        oc = Monta(q).Oc; oc.Buscar("forte", _ => { }, Ct);
        Assert.Equal((0, 0, 115000), (q.Nucleo, q.Memoria, q.Energia)); Assert.False(File.Exists(Marca));
    }

    [Fact] public void AMarcaExisteAntesDoPrimeiroToqueNaPlaca()
    {
        var p = new PlacaFalsa(); var b = p.Bancada(); var viu = new List<bool>();
        var com = b with { Escrever = v => { viu.Add(File.Exists(Marca)); b.Escrever(v); } };
        var d = new Diario(_pasta); new Overclock(new Motor(d, id => Overclock.Achar(id, b)), d, _pasta, com).Buscar("forte", _ => { }, Ct);
        Assert.NotEmpty(viu); Assert.All(viu, Assert.True);
    }

    [Fact] public void PcTravouNoMeioDoTeste()
    {
        File.WriteAllText(Marca, ""); var p = new PlacaFalsa { Nucleo = 200, Memoria = 900, Energia = 130000 };
        var oc = Monta(p).Oc;
        Assert.Contains("fábrica", oc.Retomar()); Assert.Equal((0, 0, 115000), (p.Nucleo, p.Memoria, p.Energia)); Assert.False(File.Exists(Marca));
        Assert.Null(oc.Retomar());
    }

    [Theory] [InlineData(false)] [InlineData(true)]
    public void DepoisDeReiniciarSoVoltaSeNadaTravou(bool travou)
    {
        var p = new PlacaFalsa(); Monta(p).Oc.Buscar("forte", _ => { }, Ct);
        (p.Nucleo, p.Memoria, p.Energia, p.TravouAntes) = (0, 0, 115000, travou);   // o driver esquece tudo quando o PC desliga
        var (oc, d, _) = Monta(p);
        Assert.Equal(travou, oc.Retomar() is not null);
        Assert.Equal(travou ? (0, 0, 115000) : (150, 1000, 130000), (p.Nucleo, p.Memoria, p.Energia));
        Assert.Equal(travou, d.Ativa(Overclock.Id) is null);
    }

    [Theory] [InlineData("0,0,0", true)] [InlineData("1001,0,1", false)] [InlineData("0,6001,1", false)] [InlineData("a,b,c", false)] [InlineData("0,0", false)] [InlineData("0,0,-5", false)]
    public void ValorAdulteradoNoDiarioNaoEntra(string v, bool serve) => Assert.Equal(serve, Overclock.Achar(Overclock.Id)!.ValorSeguro(v));

    [Theory] [InlineData("""{"id":"placa.buscar","p":{"nivel":"forte"}}""", true)] [InlineData("""{"id":"placa.buscar","p":{"nivel":"999"}}""", false)] [InlineData("""{"id":"placa.buscar"}""", false)] [InlineData("""{"id":"placa.escrever","p":{"nivel":"forte"}}""", false)]
    public void ATelaSoEscolheONivel(string json, bool passa) => Assert.Equal(passa, Comandos.Ler(json) is not null);

    /// <summary>A consulta de verdade ao registro do Windows. Só lê.</summary>
    [Fact] public void AtivarLigaNaHoraOQueJaPassou()
    {
        var p = new PlacaFalsa { AguentaNucleo = 100, MelhorMemoria = 600 }; var (oc, d, m) = Monta(p);
        Assert.Null(oc.Aprovado()); Assert.Equal("falhou", oc.Ligar(false).Estado);   // nunca testou
        oc.Buscar("forte", _ => { }, Ct); m.Desfazer(d.Ativa(Overclock.Id)!.Id);
        var rodou = false; p.AoRodar = _ => rodou = true;
        Assert.Equal("simulado", oc.Ligar(true).Estado); Assert.Equal(0, p.Nucleo);
        Assert.Equal("feito", oc.Ligar(false).Estado);
        Assert.Equal((60, 400, 130000, false), (p.Nucleo, p.Memoria, p.Energia, rodou));
        m.Desfazer(d.Ativa(Overclock.Id)!.Id); Assert.Equal((0, 0, 115000), (p.Nucleo, p.Memoria, p.Energia));
        Assert.Equal("Núcleo +60 MHz, memória +400", oc.RotuloAprovado());
    }

    [Theory] [InlineData("Outra placa|60,400,130000")] [InlineData("Placa de teste|900,400,130000")] [InlineData("Placa de teste|60,400,999999")] [InlineData("Placa de teste|0,0,130000")] [InlineData("lixo")] [InlineData("Placa de teste|-60,400,130000")]
    public void AprovacaoDeOutraPlacaOuAdulteradaNaoVale(string texto)
    {
        File.WriteAllText(Path.Combine(_pasta, "overclock-aprovado"), texto);
        Assert.Null(Monta(new PlacaFalsa()).Oc.Aprovado());
    }

    [Fact] public void TravouPerdeAAprovacao()
    {
        var p = new PlacaFalsa { AguentaNucleo = 100, MelhorMemoria = 600 }; Monta(p).Oc.Buscar("forte", _ => { }, Ct);
        p.TravouAntes = true; var (oc, d, _) = Monta(p);
        Assert.NotNull(oc.Retomar()); Assert.Null(oc.Aprovado()); Assert.Null(d.Ativa(Overclock.Id));
    }

    [Fact] public void QuemLigouNaVersaoAnteriorGanhaOBotao()
    {
        var p = new PlacaFalsa { AguentaNucleo = 100, MelhorMemoria = 600 }; Monta(p).Oc.Buscar("forte", _ => { }, Ct);
        File.Delete(Path.Combine(_pasta, "overclock-aprovado"));
        var (oc, _, _) = Monta(p); oc.Retomar(); Assert.NotNull(oc.Aprovado());
    }

    [Fact] public void PerguntarAoWindowsSeTravouFunciona()
    {
        Assert.False(Placa.Travou(DateTimeOffset.Now.AddMinutes(5)));
        Placa.Travou(DateTimeOffset.Now.AddYears(-1));   // aqui a resposta depende do PC; o que importa é responder
    }

    /// <summary>A carga de verdade, no processador: compila, repete a mesma resposta e percebe quando a resposta muda.</summary>
    [Fact] public void ACargaConfereAConta()
    {
        using var c = new Carga(imaginaria: true, memoriaMb: 16);
        var (n, certoN) = c.Rodar(false, false, 0.4); var (m, certoM) = c.Rodar(true, false, 0.4);
        Assert.True(n > 0 && certoN); Assert.True(m > 0 && certoM);
        var r = c.Regua!.Value; Assert.NotEqual((0u, 0u), r.Certo);
        c.Regua = (r.Voltas, (r.Certo.Item1 ^ 1, r.Certo.Item2));   // um único bit diferente
        Assert.False(c.Rodar(false, true, 0.2).Certo);
    }
}
