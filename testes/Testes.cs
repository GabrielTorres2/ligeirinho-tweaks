using System.IO;
using System.Text.Json;
using Xunit;

namespace Tempera.Testes;

public class ComandosTestes
{
    const string Boa = """{"id":"aparencia.salvar","p":{"intensidade":70,"desfoque":6,"transparencia":45,"destaque":"#E6C27A","barra":"cima","cena":"auto"}}""";

    [Fact] public void AceitaIdDaLista() => Assert.Equal(Acao.Minimizar, Comandos.Ler("""{"id":"janela.minimizar"}""")!.Acao);
    [Fact] public void AceitaAparenciaValida() => Assert.Equal("cima", Comandos.Ler(Boa)!.Aparencia!.Barra);
    [Fact] public void AceitaLinkConhecido() => Assert.Equal("pawnio", Comandos.Ler("""{"id":"link.abrir","p":{"link":"pawnio"}}""")!.Id);
    [Fact] public void AceitaPedidoDeOtimizacao()
    {
        var c = Comandos.Ler("""{"id":"otimizar","p":{"perfil":"equilibrado","restauracao":true,"ajustes":["modo-jogo","energia"],"limpeza":["temporarios"]}}""")!;
        Assert.Equal((Acao.Otimizar, "equilibrado", true, 2, "temporarios"), (c.Acao, c.Id, c.Ligado, c.Itens.Length, c.Limpeza[0]));
    }
    [Fact] public void AceitaEscolhaDoModoJogo() => Assert.Equal((Acao.EscolherNoJogo, "0123456789ab", "frear"), Comandos.Ler("""{"id":"jogo.escolher","p":{"id":"0123456789ab","escolha":"frear"}}""") is { } c ? (c.Acao, c.Id, c.Valor) : default);
    [Fact] public void AceitaObjetivoDeTela() => Assert.Equal("resposta", Comandos.Ler("""{"id":"otimizar","p":{"perfil":"resposta","restauracao":true,"ajustes":["energia"],"limpeza":[]}}""")!.Id);
    [Fact] public void AceitaAjusteUnico() => Assert.Equal("0,0,0", Comandos.Ler("""{"id":"ajuste.mudar","p":{"id":"mouse-aceleracao","valor":"0,0,0"}}""")!.Valor);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("[]")]
    [InlineData("\"janela.fechar\"")]
    [InlineData("""{"id":5}""")]
    [InlineData("""{"id":"JANELA.FECHAR"}""")]
    [InlineData("""{"id":"cmd.exe /c calc"}""")]
    [InlineData("""{"id":"link.abrir"}""")]
    [InlineData("""{"id":"link.abrir","p":{"link":"https://site.ruim"}}""")]
    [InlineData("""{"id":"link.abrir","p":{"link":"file:///C:/Windows"}}""")]
    [InlineData("""{"id":"aparencia.salvar","p":{}}""")]
    [InlineData("""{"id":"otimizar","p":{"perfil":"insano","restauracao":true,"ajustes":[],"limpeza":[]}}""")]
    [InlineData("""{"id":"otimizar","p":{"perfil":"equilibrado","restauracao":"sim","ajustes":[],"limpeza":[]}}""")]
    [InlineData("""{"id":"otimizar","p":{"perfil":"equilibrado","restauracao":true,"ajustes":["desligar-defender"],"limpeza":[]}}""")]
    [InlineData("""{"id":"limpeza.executar","p":{"itens":["C:\Users"]}}""")]
    [InlineData("""{"id":"limpeza.executar","p":{"itens":["temporarios","temporarios"]}}""")]
    [InlineData("""{"id":"limpeza.executar","p":{"itens":[]}}""")]
    [InlineData("""{"id":"limpeza.executar","p":{"itens":"temporarios"}}""")]
    [InlineData("""{"id":"ajuste.mudar","p":{"id":"modo-jogo","valor":"1 & calc"}}""")]
    [InlineData("""{"id":"ajuste.mudar","p":{"id":"HKLM\SYSTEM","valor":"1"}}""")]
    [InlineData("""{"id":"inicio.mudar","p":{"id":"inicio|HKLM|Run|x","ligado":false}}""")]
    [InlineData("""{"id":"apps.remover","p":{"itens":["Microsoft.WindowsStore"]}}""")]
    [InlineData("""{"id":"tempo.desfazer","p":{"numero":0}}""")]
    [InlineData("""{"id":"modo.simulacao","p":{"ligado":0}}""")]
    [InlineData("""{"id":"programa.fechar","p":{"id":"C:\\Windows\\explorer.exe","forcar":true}}""")]
    [InlineData("""{"id":"programa.fechar","p":{"id":"0123456789ab"}}""")]
    [InlineData("""{"id":"jogo.escolher","p":{"id":"0123456789ab","escolha":"matar"}}""")]
    [InlineData("""{"id":"jogo.escolher","p":{"id":"chrome","escolha":"fechar"}}""")]
    [InlineData("""{"id":"otimizar","p":{"perfil":"competitivo","restauracao":true,"ajustes":["programa.fechar"],"limpeza":[]}}""")]
    public void RecusaForaDaLista(string? json) => Assert.Null(Comandos.Ler(json));

    [Theory]
    [InlineData("\"intensidade\":70", "\"intensidade\":101")]
    [InlineData("\"intensidade\":70", "\"intensidade\":-1")]
    [InlineData("\"intensidade\":70", "\"intensidade\":\"70\"")]
    [InlineData("\"desfoque\":6", "\"desfoque\":6.5")]
    [InlineData("#E6C27A", "red;background:url(x)")]
    [InlineData("#E6C27A", "#E6C27A\\n")]
    [InlineData("\"cima\"", "\"baixo\"")]
    [InlineData("\"auto\"", "null")]
    public void RecusaParametroInvalido(string de, string para) => Assert.Null(Comandos.Ler(Boa.Replace(de, para)));

    [Fact] public void RecusaMensagemGigante() => Assert.Null(Comandos.Ler(Boa.Replace("auto", new string('a', 3000))));
}

public class PreferenciasTestes : IDisposable
{
    readonly string _pasta = Directory.CreateTempSubdirectory("tempera-teste").FullName;
    public void Dispose() => Directory.Delete(_pasta, true);

    [Fact] public void SalvaECarrega()
    {
        var a = Aparencia.Padrao with { Intensidade = 33, Barra = "direita" };
        new Preferencias(_pasta).Salvar(a);
        Assert.Equal(a, new Preferencias(_pasta).Carregar());
    }

    [Theory]
    [InlineData("{ quebrado")]
    [InlineData("""{"intensidade":9999}""")]
    [InlineData("null")]
    public void ArquivoRuimVoltaAoPadrao(string conteudo)
    {
        File.WriteAllText(Path.Combine(_pasta, "visual.json"), conteudo);
        Assert.Equal(Aparencia.Padrao, new Preferencias(_pasta).Carregar());
    }

    [Fact] public void SemArquivoUsaPadrao() => Assert.Equal(Aparencia.Padrao, new Preferencias(_pasta).Carregar());
}

public class SensoresTestes
{
    [Theory]
    [InlineData(0f)]      // sem o driver, a biblioteca devolve zero
    [InlineData(-5f)]
    [InlineData(200f)]
    [InlineData(null)]
    public void TemperaturaImpossivelViraIndisponivel(float? t) => Assert.Null(Sensores.Plausivel(t));

    [Fact] public void TemperaturaRealPassa() => Assert.Equal(61.5f, Sensores.Plausivel(61.5f));

    [Fact] public void IndisponivelChegaNuloNaInterface()
    {
        var j = JsonSerializer.Serialize(new LeituraCpu(null, 10, null, null), MainWindow.Json);
        Assert.Contains("\"temp\":null", j);
    }
}
