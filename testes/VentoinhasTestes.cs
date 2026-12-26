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
    [InlineData("""{"id":"luzes.cor","p":{"cor":"#FF0044","brilho":10}}""", true)] [InlineData("""{"id":"luzes.cor","p":{"cor":"red","brilho":50}}""", false)] [InlineData("""{"id":"luzes.cor","p":{"cor":"#FF0044"}}""", false)] [InlineData("""{"id":"luzes.cor","p":{"cor":"#FF0044","brilho":101}}""", false)] [InlineData("""{"id":"luzes.cor"}""", false)]
    public void ATelaSoPedeOQueExiste(string json, bool passa) => Assert.Equal(passa, Comandos.Ler(json) is not null);

    [Fact] public void PacotesDoNollieIguaisAosDoFabricante()
    {
        var l = Luzes.Montar(0x11, 0x22, 0x33, 45);
        Assert.Equal(2, l.Length); Assert.All(l, p => Assert.Equal((65, 0), (p.Length, p[0])));
        Assert.Equal([0xFE, 2, 0, 0x11, 0x22, 0x33, 100, 45, 0, 1], l[0][1..11]);
        Assert.Equal([0xFE, 1, 0], l[1][1..4]);
    }

    [Theory] [InlineData("#FF4600 40", "#FF4600", 40)] [InlineData("#FF4600 999", "#FF4600", 100)] [InlineData("#FF4600", null, 100)] [InlineData("lixo 40", null, 100)] [InlineData("", null, 100)]
    public void CorGuardadaSoValeInteira(string texto, string? cor, int brilho) => Assert.Equal((cor, brilho), Luzes.Guardada(texto));

    [Theory] [InlineData(100, 100)] [InlineData(50, 25)] [InlineData(10, 1)]
    public void ReguaViraBrilhoDoControlador(int brilho, int forca) => Assert.Equal(forca, Luzes.Alvo(brilho));

    // Um PC de mentira: a voltagem cai em linha reta com a carga, como a medida no Nollie 8 v2 de verdade (5030 apagado, 580 mV no branco total).
    static (bool Limitada, List<int> Mandados, double Menor) Sobe(string pc, int alvo, double peso, double queda, bool responde = true)
    {
        var m = new List<int>(); double Agora(int f) => 5030 - f * peso * queda;
        var l = Luzes.Acender(pc, alvo, peso, m.Add, () => responde ? (int)Agora(m[^1]) : null);
        return (l, m, m.Min(Agora));
    }

    [Fact] public void LuzParaAntesDeDerrubarAVoltagem()
    {
        var branco = Sobe("a", 100, 1, 5.8);
        Assert.True(branco.Limitada); Assert.InRange(branco.Mandados[^1], 40, 48); Assert.True(branco.Menor >= 4750);
        Assert.Equal([branco.Mandados[^1]], Sobe("a", 100, 1, 5.8).Mandados);                    // na segunda vez já sabe o ponto: vai direto
        Assert.Equal((false, 25), (Sobe("a", 25, 1, 5.8) is var meio ? (meio.Limitada, meio.Mandados.Single()) : default));
        var vermelho = Sobe("b", 100, 1 / 3.0, 5.8); Assert.False(vermelho.Limitada); Assert.Equal(100, vermelho.Mandados[^1]);
        var pesado = Sobe("c", 100, 1, 40); Assert.True(pesado.Limitada); Assert.InRange(pesado.Mandados[^1], 1, 7);   // LED demais: desce até abaixo do de fábrica
        Assert.Equal([1], Sobe("d", 1, 1, 5.8).Mandados); Assert.False(Sobe("e", 100, 0, 5.8).Limitada);
    }

    [Fact] public void SemMedirVoltagemFicaNoBrilhoDeFabrica() => Assert.Equal((true, 10), Sobe("f", 100, 1, 5.8, responde: false) is var s ? (s.Limitada, s.Mandados[^1]) : default);
}
