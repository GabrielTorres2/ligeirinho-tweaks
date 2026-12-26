using System.Diagnostics;
using System.IO;
using Windows.Devices.Enumeration;
using Windows.Devices.Lights;

namespace Tempera;

/// <param name="Nollie">Quantos controladores Nollie 8 o app achou: neles ele mesmo troca a cor.</param>
/// <param name="Windows">Aparelhos com Iluminação Dinâmica: quem troca a cor é o próprio Windows.</param>
/// <param name="Dono">Programa aberto que manda nas luzes e gravaria por cima, ou nulo.</param>
public record LuzesVistas(int Nollie, string[] Windows, bool TelaDoWindows, string? Dono, string? Cor);

/// <summary>
/// Cor dos LEDs. O Nollie 8 é o controlador de fitas e ventoinhas ARGB do gabinete; os pacotes seguem o plugin oficial do fabricante
/// (gitlab.com/nollie/nolliecontroller, "Nollie8 v2"). A cor fica guardada no próprio controlador: não precisa de programa aberto.
/// </summary>
public static class Luzes
{
    static readonly Guid Hid = new("4d1e55b2-f16f-11cf-88cb-001111000030");   // GUID_DEVINTERFACE_HID
    const int Canais = 8, PorPacote = 21, Pacotes = 6;
    static string Arquivo => Path.Combine(Preferencias.PastaPadrao, "luzes-cor");

    internal static FileStream Abrir(string caminho) => new(caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, 0);
    internal static string[] Controladores => [.. Entrada.Caminhos(Hid).Where(c => c.Contains("vid_16d2&pid_1f01", StringComparison.OrdinalIgnoreCase))];

    public static LuzesVistas Ver()
    {
        string[] doWindows = [];
        try { doWindows = [.. DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector()).AsTask().GetAwaiter().GetResult().Select(d => d.Name).Distinct()]; }
        catch (Exception e) when (Motor.DoSistema(e) || e is TypeLoadException) { }   // Windows antigo não conhece essas luzes
        string? cor = null;
        try { if (File.Exists(Arquivo) && File.ReadAllText(Arquivo) is var t && Comandos.Cor().IsMatch(t)) cor = t; } catch (Exception e) when (Motor.DoSistema(e)) { }
        return new(Controladores.Length, doWindows, OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621), Dono(), cor);
    }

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

    public static Resultado Pintar(string cor, bool simulacao)
    {
        Resultado Fim(string estado, string msg) => new("luzes", "Cor dos LEDs", estado, null, null, msg);
        if (Controladores is not { Length: > 0 } caminhos) return Fim("incompativel", "O controlador das luzes não está mais conectado.");
        if (Dono() is { } dono) return Fim("incompativel", $"Feche o {dono} primeiro. Ele está mandando nas luzes e apagaria a cor daqui.");
        if (simulacao) return Fim("simulado", "Simulação: as luzes não foram tocadas.");
        try
        {
            var rgb = Convert.FromHexString(cor[1..]);
            foreach (var c in caminhos)
            {
                using var f = Abrir(c);
                foreach (var p in Montar(rgb[0], rgb[1], rgb[2])) f.Write(p);
            }
            Disco.Gravar(Arquivo, f => f.Write(System.Text.Encoding.UTF8.GetBytes(cor)));
            return Fim("feito", "O controlador recebeu a cor.");
        }
        catch (Exception e) when (Motor.DoSistema(e)) { return Fim("falhou", "O controlador das luzes não aceitou. Tire e coloque o cabo USB dele, ou reinicie o PC."); }
    }

    /// <summary>A mesma ordem que o programa do fabricante usa ao fechar: pinta tudo, guarda a cor como efeito fixo e passa o comando ao controlador.</summary>
    internal static List<byte[]> Montar(byte r, byte g, byte b)
    {
        static byte[] Pacote(params byte[] dados) { var p = new byte[65]; dados.CopyTo(p, 1); return p; }   // o primeiro byte é o número do relatório HID, sempre zero
        var l = new List<byte[]>();
        for (var canal = 0; canal < Canais; canal++)
            for (var n = 0; n < Pacotes; n++)
                l.Add(Pacote([(byte)(n + canal * Pacotes), .. Enumerable.Repeat((byte[])[g, r, b], PorPacote).SelectMany(x => x)]));
        l.Add(Pacote(0xFF));                                          // mostra o que recebeu
        l.Add(Pacote(0xFE, 2, 0, r, g, b, 100, 10, 0, 1));            // efeito fixo: cor, brilho 100
        l.Add(Pacote(0xFE, 1, 0));                                    // o controlador assume
        return l;
    }
}
