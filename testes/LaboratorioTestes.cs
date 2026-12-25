using System.IO;
using Xunit;

namespace Tempera.Testes;

/// <summary>Os ajustes em teste. Aqui nada é gravado no Windows; aplicar e desfazer de verdade fica no AoVivoTestes, na Área Restrita.</summary>
public class LaboratorioTestes
{
    static readonly string[] ComRisco = ["t-spectre", "t-valorant", "t-fivem", "t-explorer"];

    [Fact] public void NenhumBotaoDoAppLigaUmTeste()
    {
        foreach (var a in Laboratorio.Ajustes)
        {
            Assert.StartsWith(Laboratorio.Marca, a.Id);
            Assert.All(Catalogo.Perfis.Where(p => p != "testes"), p => Assert.Null(a.Perfil(p)));
            Assert.Equal(ComRisco.Contains(a.Id), a.Perfil("testes") is null);   // os de risco não vão nem no botão da própria tela
        }
        Assert.All(Max.Jogos, j => Assert.DoesNotContain(Max.Ajustes(j), x => x.Id.StartsWith(Laboratorio.Marca)));
        Assert.All(Catalogo.Todos.Where(a => a.Area != Laboratorio.Area), a => Assert.Null(a.Perfil("testes")));
    }

    [Theory]
    [InlineData("ausente", "20")]
    [InlineData("0", "20")]     // o valor dos tutoriais
    [InlineData("9", "20")]
    [InlineData("10", "10")]
    [InlineData("19", "10")]
    [InlineData("100", "100")]
    [InlineData("4294967295", "20")]
    public void ReservaSegueAContaDaMicrosoft(string cru, string vale) => Assert.Equal(vale, Laboratorio.Reserva(cru));

    [Theory]
    [InlineData("t-fatias", "38", "2")]        // 26 hexadecimal é o padrão com outro nome
    [InlineData("t-fatias", "ausente", "2")]
    [InlineData("t-spectre", "0,3", "ausente")]
    [InlineData("t-spectre", "3,3", "3,3")]
    [InlineData("t-relogio", "0", "ausente")]
    [InlineData("t-fundo", "0", "ausente")]
    public void ReconheceOPadraoEscritoDeOutroJeito(string id, string cru, string vale) => Assert.Equal(vale, Catalogo.Achar(id)!.Normal(cru));

    [Theory]
    [InlineData("t-spectre", "72,3", true)]
    [InlineData("t-spectre", "ausente,3", true)]
    [InlineData("t-spectre", "3", false)]
    [InlineData("t-spectre", "3,3,3", false)]
    [InlineData("t-valorant", "4", false)]     // tempo real trava o PC: não existe aqui, nem para desfazer
    [InlineData("t-valorant", "ausente", true)]
    [InlineData("t-rede", "-1", false)]
    public void SoDevolveValorQueFazSentido(string id, string valor, bool aceita) => Assert.Equal(aceita, Catalogo.Achar(id)!.ValorSeguro(valor));

    [Fact] public void PrioridadeDeVariosExecutaveis() => Assert.Equal(("ausente", "3", "parcial"), (Laboratorio.Unico([]), Laboratorio.Unico(["3", "3"]), Laboratorio.Unico(["3", "ausente"])));

    [Fact] public void MedidaSoContaOQueJaEstaValendo()
    {
        var ligou = DateTimeOffset.Now.AddHours(-1);
        Mudanca M(string alvo, int minutos, Situacao s, bool reinicia = true) => new(1, alvo, alvo, ligou.AddMinutes(minutos), "a", "b", "", "", s, reinicia);
        Assert.Equal([], Laboratorio.Valendo([], ligou)!);
        Assert.Equal(["t-mpo", "t-qos"], Laboratorio.Valendo([M("t-qos", -9, Situacao.Aplicado), M("t-mpo", -9, Situacao.Aplicado), M("energia", 5, Situacao.Aplicado), M("t-rede", -9, Situacao.Desfeito)], ligou)!);
        Assert.Null(Laboratorio.Valendo([M("t-qos", 5, Situacao.Aplicado)], ligou));                       // ligou e ainda não reiniciou
        Assert.Null(Laboratorio.Valendo([M("t-qos", 5, Situacao.Desfeito)], ligou));                       // desligou, mas continua valendo até reiniciar
        Assert.Equal([], Laboratorio.Valendo([M("t-qos", 5, Situacao.Falhou)], ligou)!);
        Assert.Equal(["t-fatias"], Laboratorio.Valendo([M("t-fatias", 5, Situacao.Aplicado, false)], ligou)!);   // vale na hora
    }

    [Fact] public void DesfazerTestesNaoMexeNoResto()
    {
        var pasta = Directory.CreateTempSubdirectory("tempera-lab").FullName;
        try
        {
            var pc = new Dictionary<string, string> { ["t-qos"] = "a", ["t-mpo"] = "a", ["energia"] = "a" };
            var d = new Diario(pasta);
            var m = new Motor(d, id => new(id, "Teste", id, "", () => pc[id], v => pc[id] = v) { Opcoes = () => [new("a", "a"), new("b", "b")] });
            foreach (var id in pc.Keys.ToArray()) m.Aplicar(id, "b", false);
            Assert.Equal(2, m.DesfazerTestes().Count(r => r.Estado == "feito"));
            Assert.Equal(("a", "a", "b"), (pc["t-qos"], pc["t-mpo"], pc["energia"]));
        }
        finally { Directory.Delete(pasta, true); }
    }

    /// <summary>Muda só o relógio deste processo de teste, e o Windows devolve quando ele termina.</summary>
    [Fact] public void RelogioFicaMesmoEmMeioMilissegundo()
    {
        try { Assert.InRange(Laboratorio.Segurar(true), 0.4, 0.51); } finally { Laboratorio.Segurar(false); }
    }

    [Theory]
    [InlineData("""{"id":"ajuste.mudar","p":{"id":"t-qos","valor":"ausente"}}""", Acao.MudarAjuste)]
    [InlineData("""{"id":"ajuste.mudar","p":{"id":"t-spectre","valor":"3,3"}}""", Acao.MudarAjuste)]
    [InlineData("""{"id":"tempo.desfazerTestes"}""", Acao.DesfazerTestes)]
    [InlineData("""{"id":"memoria.esvaziar"}""", Acao.EsvaziarMemoria)]
    [InlineData("""{"id":"servicos.parar"}""", Acao.PararServicos)]
    public void AceitaOsPedidosDaTela(string json, Acao acao) => Assert.Equal(acao, Comandos.Ler(json)!.Acao);

    [Fact] public void RecusaPalavraParecidaComAusente() => Assert.Null(Comandos.Ler("""{"id":"ajuste.mudar","p":{"id":"t-qos","valor":"ausente x"}}"""));
}
