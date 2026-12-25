using System.IO;
using Tempera;
using Xunit;

namespace Tempera.Testes;

/// <summary>O que foi feito para PC apertado e para Windows estragado por tutorial.</summary>
public class FracoTestes
{
    [Fact] public void ReconhecePcFraco()
    {
        Assert.Empty(Hardware.PontosFracos(15.1, 12, false, [false]));
        Assert.Equal(["8 GB de memória"], Hardware.PontosFracos(7.9, 8, false, [false, true]));   // com um SSD, o HD de arquivos não conta
        Assert.Equal(["4 GB de memória", "processador simples", "placa de vídeo simples", "disco mecânico"], Hardware.PontosFracos(3.4, 4, true, [true]));
        Assert.Empty(Hardware.PontosFracos(0, 8, false, []));   // leitura que falhou não vira diagnóstico
    }

    [Theory]
    [InlineData("AMD Radeon(TM) RX Vega 11 Graphics", true)] [InlineData("AMD Radeon(TM) Vega 8 Graphics", true)] [InlineData("AMD Radeon(TM) Graphics", true)] [InlineData("AMD Radeon R7 Graphics", true)]
    [InlineData("Intel(R) UHD Graphics 620", true)] [InlineData("Intel(R) HD Graphics 4000", true)] [InlineData("Intel(R) Iris(R) Xe Graphics", true)] [InlineData("Intel(R) Arc(TM) Graphics", true)] [InlineData("Intel(R) Graphics", true)]
    [InlineData("Intel(R) Arc(TM) A750 Graphics", false)] [InlineData("AMD Radeon RX Vega 56", false)] [InlineData("AMD Radeon RX 580 Series", false)] [InlineData("NVIDIA GeForce GTX 1050", false)]
    public void SeparaVideoIntegrado(string nome, bool integrada) => Assert.Equal(integrada, Ganhos.Integrada(nome));

    [Theory]
    [InlineData("""{"background_mode":{"enabled":true},"x":1}""", true)] [InlineData("""{"background_mode":{"enabled":false}}""", false)] [InlineData("{}", false)] [InlineData("""{"background_mode":7}""", false)] [InlineData("quebrado", false)]
    public void SoDizQueONavegadorFicaLigadoSeAPessoaLigou(string opcoes, bool ligado) => Assert.Equal(ligado, Catalogo.LigouFundoNo(opcoes));

    [Fact] public void LePaginacao()
    {
        Assert.Equal("1", Catalogo.Paginacao([@"?:\pagefile.sys"]));
        Assert.Equal("0", Catalogo.Paginacao([]));
        Assert.Equal("0", Catalogo.Paginacao([""]));
        Assert.Equal(@"C:\pagefile.sys 1024 4096|D:\pagefile.sys 0 0", Catalogo.Paginacao([@"C:\pagefile.sys 1024 4096", @"D:\pagefile.sys 0 0"]));
        Assert.Throws<InvalidDataException>(() => Catalogo.Paginacao(null));
        Assert.Matches(Catalogo.Paginas(), @"C:\pagefile.sys 1024 4096|D:\pagefile.sys 0 0");
        foreach (var ruim in new[] { @"C:\Windows\System32\x.sys", @"C:\pagefile.sys 1 2;calc", "", @"\\?\C:\pagefile.sys" }) Assert.DoesNotMatch(Catalogo.Paginas(), ruim);
    }

    [Fact] public void LePartidaDoWindows()
    {
        const string s = "Carregador de Inicialização do Windows\r\n----\r\nidentificador           {current}\r\nnumproc                 2\r\ntruncatememory          0x80000000\r\nnx                      OptIn\r\n";
        Assert.Equal("2", Catalogo.DaPartida(s, "numproc"));
        Assert.Equal("0x80000000", Catalogo.DaPartida(s, "truncatememory"));
        Assert.Null(Catalogo.DaPartida(s, "removememory"));
    }

    const string Xml = "<Settings>\n  <video>\n    <ScreenWidth value=\"1920\" />\n    <ScreenHeight value=\"1080\" />\n    <RefreshRate value=\"144\" />\n    <Windowed value=\"2\" />\n  </video>\n</Settings>";
    [Fact] public void TrocaSoOTamanhoDaImagemEVoltaIgual()
    {
        Assert.Equal("1920-1080-2", Fivem.LerImagem(Xml));
        var novo = Fivem.TrocarImagem(Xml, "1280-720-0");
        Assert.Equal("1280-720-0", Fivem.LerImagem(novo));
        Assert.Contains("<RefreshRate value=\"144\" />", novo);
        Assert.Equal(Xml, Fivem.TrocarImagem(novo, "1920-1080-2"));
        Assert.Throws<InvalidDataException>(() => Fivem.TrocarImagem(Xml, "1280-720-0\" />"));
        Assert.Throws<InvalidDataException>(() => Fivem.LerImagem("<Settings/>"));
    }
    [Fact] public void SoOfereceTamanhoQueNaoEstica() =>
        Assert.Equal([(1920, 1080), (1366, 768), (1280, 720)], Fivem.Imagens([(1920, 1080), (1280, 1024), (1024, 768), (1366, 768), (1280, 720), (640, 360)]));

    [Theory]
    [InlineData("Discord", true)] [InlineData("Steam", true)] [InlineData("EpicGamesLauncher", true)] [InlineData("MicrosoftEdgeAutoLaunch_5EFC", true)] [InlineData("GoogleChromeAutoLaunch_1A", true)] [InlineData("Riot Client", true)]
    [InlineData("SecurityHealth", false)] [InlineData("RtkAudUService", false)] [InlineData("SynTPEnh", false)] [InlineData("OneDrive", false)] [InlineData("Riot Vanguard", false)] [InlineData("LGHUB", false)] [InlineData("Logitech Download Assistant", false)]
    public void SoDispensaOQueConhece(string nome, bool sai) => Assert.Equal(sai, Inicio.Dispensa(nome, null));

    [Fact] public void ProgramasQueVaoDentroSaoOsOriginais() => Assert.All(Embutido.Resumos, r =>
    {
        using var f = Embutido.Abrir(r.Key);
        Assert.Equal(r.Value, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f)));
    });

    [Fact] public void ConsertosNaoAparecemEmWindowsSadio()
    {
        // Neste PC de teste nada foi estragado: nenhum conserto pode entrar no plano sem motivo.
        foreach (var a in Catalogo.Todos.Where(a => a.Area == "Consertos"))
        {
            string? agora = null;
            try { agora = a.Normal(a.Ler()); } catch (Exception e) when (Motor.DoSistema(e)) { continue; }   // sem administrador, o bcdedit não responde
            Assert.All(Catalogo.Perfis, p => Assert.True(a.Perfil(p) is not { } quer || quer != agora, a.Id));
        }
    }
}
