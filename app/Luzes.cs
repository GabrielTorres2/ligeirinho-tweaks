using System.Diagnostics;
using System.IO;
using Windows.Devices.Enumeration;
using Windows.Devices.Lights;

namespace Tempera;

/// <param name="Nollie">Quantos controladores Nollie 8 o app achou: neles ele mesmo troca a cor.</param>
/// <param name="Windows">Aparelhos com Iluminação Dinâmica: quem troca a cor é o próprio Windows.</param>
/// <param name="Limitada">A luz parou antes do pedido, porque mais que isso derrubaria a voltagem.</param>
/// <param name="Dono">Programa aberto que manda nas luzes e gravaria por cima, ou nulo.</param>
public record LuzesVistas(int Nollie, string[] Windows, bool TelaDoWindows, string? Dono, string? Cor, int Brilho, bool Limitada);

/// <summary>
/// Cor dos LEDs. O Nollie 8 é o controlador de fitas e ventoinhas ARGB do gabinete; os pacotes seguem o plugin oficial do fabricante
/// (gitlab.com/nollie/nolliecontroller, "Nollie8 v2"). A cor fica guardada no próprio controlador: não precisa de programa aberto.
/// </summary>
public static class Luzes
{
    static readonly Guid Hid = new("4d1e55b2-f16f-11cf-88cb-001111000030");   // GUID_DEVINTERFACE_HID
    const int DeFabrica = 10;   // o brilho, em %, que o plugin do fabricante usa sempre
    const int Piso = 4750;      // mV. O padrão ATX aceita os 5 V até 4,75 V; abaixo disso, sofre também o que divide o cabo com as luzes
    internal static readonly Dictionary<string, (double Carga, bool Teto)> Provado = [];   // por controlador: quanto já acendeu sem derrubar a voltagem (100 = branco total)
    static readonly Lock Vez = new();
    static int _pedido;
    static bool _limitada;
    static string Arquivo => Path.Combine(Preferencias.PastaPadrao, "luzes-cor");

    internal static FileStream Abrir(string caminho) => new(caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, 0, FileOptions.Asynchronous);
    internal static string[] Controladores => [.. Entrada.Caminhos(Hid).Where(c => c.Contains("vid_16d2&pid_1f01", StringComparison.OrdinalIgnoreCase))];

    public static LuzesVistas Ver()
    {
        string[] doWindows = [];
        try { doWindows = [.. DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector()).AsTask().GetAwaiter().GetResult().Select(d => d.Name).Distinct()]; }
        catch (Exception e) when (Motor.DoSistema(e) || e is TypeLoadException) { }   // Windows antigo não conhece essas luzes
        var (cor, brilho) = Guardada(null);
        try { if (File.Exists(Arquivo)) (cor, brilho) = Guardada(File.ReadAllText(Arquivo)); } catch (Exception e) when (Motor.DoSistema(e)) { }
        return new(Controladores.Length, doWindows, OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621), Dono(), cor, brilho, _limitada);
    }

    /// <summary>"#RRGGBB brilho". A versão 1.2 gravava só a cor e mandava luz fraca: sem o brilho, nenhuma cor aparece marcada e a pessoa clica de novo.</summary>
    internal static (string? Cor, int Brilho) Guardada(string? texto) =>
        texto?.Split(' ') is [var c, var n] && Comandos.Cor().IsMatch(c) && int.TryParse(n, out var b) ? (c, Math.Clamp(b, 10, 100)) : (null, 100);

    static string? Dono()
    {
        foreach (var (processo, nome) in ((string, string)[])[("SignalRgb", "SignalRGB"), ("OpenRGB", "OpenRGB")])
        {
            var p = Process.GetProcessesByName(processo);
            foreach (var x in p) x.Dispose();
            if (p.Length > 0) return nome;
        }
        return null;
    }

    public static Resultado Pintar(string cor, int brilho, bool simulacao)
    {
        Resultado Fim(string estado, string msg) => new("luzes", "Cor dos LEDs", estado, null, null, msg);
        if (Controladores is not { Length: > 0 } caminhos) return Fim("incompativel", "O controlador das luzes não está mais conectado.");
        if (Dono() is { } dono) return Fim("incompativel", $"Feche o {dono} primeiro. Ele está mandando nas luzes e apagaria a cor daqui.");
        if (simulacao) return Fim("simulado", "Simulação: as luzes não foram tocadas.");
        var pedido = Interlocked.Increment(ref _pedido);
        try
        {
            Disco.Gravar(Arquivo, f => f.Write(System.Text.Encoding.UTF8.GetBytes($"{cor} {brilho}")));
            var rgb = Convert.FromHexString(cor[1..]);
            lock (Vez)
            {
                var limitada = false;
                foreach (var c in caminhos)
                {
                    using var f = Abrir(c);
                    limitada |= Acender(c, Alvo(brilho), rgb.Sum(x => x) / 765.0, Mandar, () => Voltagem(f));
                    void Mandar(int forca)
                    {
                        if (pedido != _pedido) throw new OperationCanceledException();   // a pessoa já escolheu outra
                        foreach (var p in Montar(rgb[0], rgb[1], rgb[2], forca)) f.Write(p);
                    }
                }
                _limitada = limitada;
            }
            return Fim("feito", "O controlador recebeu a cor.");
        }
        catch (OperationCanceledException) { return Fim("igual", "Outra cor foi escolhida."); }
        catch (Exception e) when (Motor.DoSistema(e))
        {
            try { File.Delete(Arquivo); } catch (Exception x) when (Motor.DoSistema(x)) { }   // sem a cor guardada, a tela não marca uma que não acendeu
            return Fim("falhou", "O controlador das luzes não aceitou. Tire e coloque o cabo USB dele, ou reinicie o PC.");
        }
    }

    /// <summary>A régua vai ao quadrado porque o olho não sente a luz em linha reta: sem isso, o meio dela já pareceria quase cheio.</summary>
    internal static int Alvo(int brilho) => Math.Max(1, brilho * brilho / 100);

    /// <summary>
    /// Sobe até o alvo sem deixar a voltagem passar do piso: mede em dois pontos baixos, calcula onde o piso chegaria e confere lá.
    /// Cada cor puxa uma energia (o branco acende os três LEDs), por isso a conta é em carga = brilho x peso da cor.
    /// </summary>
    /// <returns>Verdadeiro se parou antes do alvo.</returns>
    internal static bool Acender(string caminho, int alvo, double peso, Action<int> mandar, Func<int?> voltagem)
    {
        var (carga, teto) = Provado.GetValueOrDefault(caminho, (DeFabrica, false));
        var a = (int)Math.Min(alvo, peso == 0 ? alvo : carga / peso);
        mandar(a);
        if (a == alvo || teto) return a < alvo;
        if (voltagem() is not { } va) return true;                       // sem medir, fica no de fábrica
        var b = Math.Min(alvo, a + Math.Max(5, a));
        mandar(b);
        if (voltagem() is not { } vb) { mandar(a); return true; }
        var c = Math.Clamp(b + (vb - Piso - 20) * (b - a) / Math.Max(1, va - vb), a, alvo);   // 20 mV de folga para a medida que balança
        while (true)
        {
            mandar(c);
            if (voltagem() is not { } v) { mandar(a); return true; }
            if (v >= Piso) break;
            if (c <= 1) return true;
            c = Math.Max(1, c * 9 / 10);
        }
        Provado[caminho] = (c * peso, c < alvo);
        return c < alvo;
    }

    /// <summary>A menor voltagem dos dois cabos SATA do controlador, em mV, com a luz já assentada. Nulo se ele não responde.</summary>
    internal static int? Voltagem(FileStream f)
    {
        Thread.Sleep(1500);   // o efeito novo leva até um segundo e pouco para valer
        double soma = 0; const int Vezes = 10;
        for (var i = 0; i < Vezes; i++)
        {
            var p = new byte[65]; (p[1], p[2]) = (0xFC, 0x1A); f.Write(p);
            using var fim = new CancellationTokenSource(1000);
            try { f.ReadExactlyAsync(p, fim.Token).AsTask().GetAwaiter().GetResult(); } catch (OperationCanceledException) { return null; }
            int[] cabos = [.. new[] { p[3] | p[4] << 8, p[5] | p[6] << 8 }.Where(v => v is > 3000 and < 6000)];   // cabo solto não conta
            if (cabos.Length == 0) return null;
            soma += cabos.Min();
        }
        return (int)(soma / Vezes);
    }

    /// <summary>
    /// Cor fixa guardada no controlador, e ele no comando. O brilho é o oitavo número; medido num Nollie 8 v2, a energia sobe junto com ele.
    /// Não pinta LED por LED antes, como o plugin faz ao fechar: às vezes o controlador ficava preso nessa pintura, que é o branco total.
    /// </summary>
    internal static byte[][] Montar(byte r, byte g, byte b, int forca)
    {
        static byte[] Pacote(params byte[] dados) { var p = new byte[65]; dados.CopyTo(p, 1); return p; }   // o primeiro byte é o número do relatório HID, sempre zero
        return [Pacote(0xFE, 2, 0, r, g, b, 100, (byte)forca, 0, 1), Pacote(0xFE, 1, 0)];
    }
}
