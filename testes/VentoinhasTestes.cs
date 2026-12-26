using System.IO;
using Tempera;
using Xunit;

namespace Tempera.Testes;

/// <summary>As ventoinhas aqui são de mentira: nenhum destes testes mexe nas do PC.</summary>
public class VentoinhasTestes
{
    class Falsa
    {
        public int Pct = 35, NaoSolta; public float? Temp = 50; public bool Manual, Surda, Quebrada;
        public Giro Giro(string id = "placa-de-video") => new(id, "Placa de vídeo", 30,
            () => Quebrada ? throw new InvalidDataException("sumiu") : new(Pct, 1200, Temp),
            v => { Manual = true; if (!Surda) Pct = v; },
            () => { if (NaoSolta-- > 0) throw new IOException(); (Manual, Pct) = (false, 35); });
    }
    readonly string _pasta = Directory.CreateTempSubdirectory("tempera-vento").FullName;
    readonly List<string> _avisos = [];
    string Marca => Path.Combine(_pasta, "ventoinhas-manual");
    Ventoinhas Monta(params Giro[] g) => new(() => g, _pasta, _avisos.Add) { PrecisaDeAdmin = false };

    [Theory] [InlineData(40, 50, 40)] [InlineData(40, 70, 40)] [InlineData(40, 79, 70)] [InlineData(40, 88, 100)] [InlineData(40, 99, 100)] [InlineData(100, 30, 100)]
    public void QuantoMaisQuenteMaisRapido(int pedido, float temp, int esperado) => Assert.Equal(esperado, Ventoinhas.Alvo(pedido, temp));

    [Fact] public void GiraConfereEDevolve()
    {
        var f = new Falsa(); using var v = Monta(f.Giro());
        Assert.Equal("feito", v.Girar("placa-de-video", 60, false).Estado);
        Assert.Equal((60, true, true), (f.Pct, f.Manual, File.Exists(Marca)));
        Assert.Equal(60, v.Ver()[0].Pedido);
        Assert.Equal("feito", v.Girar("placa-de-video", 0, false).Estado);
        Assert.Equal((false, false), (f.Manual, File.Exists(Marca)));
        Assert.Null(v.Ver()[0].Pedido);
    }

    [Fact] public void NuncaAbaixoDoMinimoDaPlaca() { var f = new Falsa(); using var v = Monta(f.Giro()); v.Girar("placa-de-video", 5, false); Assert.Equal(30, f.Pct); }

    [Fact] public void OGuardaAceleraNoCalorEVoltaDepois()
    {
        var f = new Falsa(); using var v = Monta(f.Giro()); v.Girar("placa-de-video", 40, false);
        f.Temp = 88; v.Cuidar(); Assert.Equal(100, f.Pct);
        f.Temp = 60; v.Cuidar(); Assert.Equal(40, f.Pct);
        f.Pct = 0; v.Cuidar(); Assert.Equal(40, f.Pct);   // o PC dormiu e a placa esqueceu
    }

    [Theory] [InlineData(true)] [InlineData(false)]
    public void SemLeituraDevolveAoAutomaticoEAvisa(bool quebrada)
    {
        var f = new Falsa(); using var v = Monta(f.Giro()); v.Girar("placa-de-video", 40, false);
        if (quebrada) f.Quebrada = true; else f.Temp = null;
        v.Cuidar();
        Assert.False(f.Manual); Assert.Single(_avisos); Assert.False(File.Exists(Marca));
    }

    [Fact] public void SemTemperaturaNemComeca() { var f = new Falsa { Temp = null }; using var v = Monta(f.Giro()); Assert.Equal("incompativel", v.Girar("placa-de-video", 60, false).Estado); Assert.False(f.Manual); }

    [Fact] public void QuemNaoObedeceVoltaAoAutomatico() { var f = new Falsa { Surda = true }; using var v = Monta(f.Giro()); Assert.Equal("falhou", v.Girar("placa-de-video", 80, false).Estado); Assert.False(f.Manual); Assert.False(File.Exists(Marca)); }

    [Fact] public void SeNaoSoltaFicaNoMaximoEAvisa()
    {
        var f = new Falsa(); using var v = Monta(f.Giro()); v.Girar("placa-de-video", 40, false); f.NaoSolta = 3;
        var r = v.Girar("placa-de-video", 0, false);
        Assert.Equal(("falhou", 100, true), (r.Estado, f.Pct, File.Exists(Marca)));   // a marca fica: a próxima abertura tenta de novo
    }

    [Fact] public void FecharOAppDevolveTodas()
    {
        Falsa a = new(), b = new(); var v = Monta(a.Giro(), b.Giro("mae-1"));
        v.Girar("placa-de-video", 60, false); v.Girar("mae-1", 70, false); v.Dispose();
        Assert.False(a.Manual || b.Manual || File.Exists(Marca));
    }

    [Fact] public void AppMortoAForcaDevolveNaProximaAbertura()
    {
        var f = new Falsa { Manual = true }; File.WriteAllText(Marca, "placa-de-video"); using var v = Monta(f.Giro());
        Assert.Null(v.Retomar()); Assert.False(f.Manual || File.Exists(Marca));
        File.WriteAllText(Marca, "mae-1");
        Assert.Contains("Reinicie", v.Retomar());
    }

    [Fact] public void SimulacaoNaoToca() { var f = new Falsa(); using var v = Monta(f.Giro()); Assert.Equal("simulado", v.Girar("placa-de-video", 60, true).Estado); Assert.False(f.Manual || File.Exists(Marca)); }

    [Theory] [InlineData("Nuvoton NCT6798D", true)] [InlineData("ITE IT8688E", true)] [InlineData("Nuvoton NCT6687D", false)] [InlineData("Nuvoton NCT6686D", false)] [InlineData("Asus ATK0110", false)]
    public void SoChipQueDevolveOControle(string chip, bool serve) => Assert.Equal(serve, Sensores.Devolve(chip));

    [Theory]
    [InlineData("""{"id":"vento.girar","p":{"id":"placa-de-video","velocidade":60}}""", true)] [InlineData("""{"id":"vento.girar","p":{"id":"mae-12","velocidade":0}}""", true)]
    [InlineData("""{"id":"vento.girar","p":{"id":"placa-de-video","velocidade":101}}""", false)] [InlineData("""{"id":"vento.girar","p":{"id":"outra","velocidade":60}}""", false)]
    [InlineData("""{"id":"luzes.cor","p":{"cor":"#FF0044"}}""", true)] [InlineData("""{"id":"luzes.cor","p":{"cor":"red"}}""", false)] [InlineData("""{"id":"luzes.cor"}""", false)]
    public void ATelaSoPedeOQueExiste(string json, bool passa) => Assert.Equal(passa, Comandos.Ler(json) is not null);

    [Fact] public void PacotesDoNollieIguaisAosDoFabricante()
    {
        var l = Luzes.Montar(0x11, 0x22, 0x33);
        Assert.Equal(8 * 6 + 3, l.Count); Assert.All(l, p => Assert.Equal((65, 0), (p.Length, p[0])));
        Assert.Equal(Enumerable.Range(0, 48), l.Take(48).Select(p => (int)p[1]));
        Assert.Equal([0x22, 0x11, 0x33, 0x22], l[0][2..6]);   // o controlador quer verde, vermelho, azul
        Assert.Equal([0xFF, 0], l[48][1..3]);
        Assert.Equal([0xFE, 2, 0, 0x11, 0x22, 0x33, 100, 10, 0, 1], l[49][1..11]);
        Assert.Equal([0xFE, 1, 0], l[50][1..4]);
    }
}
