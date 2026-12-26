using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Tempera;

/// <param name="Ms">De quanto em quanto tempo o PC pergunta ao aparelho se há algo novo, conforme o próprio aparelho declara.</param>
public record Periferico(string Tipo, string Nome, double Ms);

/// <summary>Lê, direto do controlador USB, o ritmo de cada mouse e teclado; e conta os avisos que o mouse manda de verdade. Só leitura.</summary>
public static unsafe partial class Entrada
{
    static readonly Guid Hub = new("f18a0e88-c30c-11d0-8815-00a0c906bed8");   // GUID_DEVINTERFACE_USB_HUB
    // CTL_CODE(FILE_DEVICE_USB, 258 / 274 / 260, METHOD_BUFFERED, FILE_ANY_ACCESS)
    const uint InfoDoHub = 0x220408, InfoDaPorta = 0x220448, Descritor = 0x220410;

    /// <summary>Os aparelhos ligados agora que respondem por esta interface do Windows.</summary>
    internal static string[] Caminhos(Guid classe)
    {
        if (CM_Get_Device_Interface_List_SizeW(out var tam, ref classe, null, 0) != 0 || tam < 2) return [];
        var nomes = new char[tam];
        fixed (char* p = nomes) return CM_Get_Device_Interface_ListW(ref classe, null, p, tam, 0) != 0 ? [] : new string(nomes).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    public static Periferico[] Ler()
    {
        var lista = new List<Periferico>();
        foreach (var caminho in Caminhos(Hub))
        {
            var h = CreateFileW(caminho, 0, 3, 0, 3, 0, 0);   // sem pedir leitura nem escrita: só perguntas
            if (h == -1) continue;
            try
            {
                var no = new byte[76];
                if (Perguntar(h, InfoDoHub, no) == 0) continue;
                for (var porta = 1; porta <= no[6]; porta++) if (DaPorta(h, porta) is { } a) lista.Add(a);
            }
            finally { CloseHandle(h); }
        }
        return [.. lista.Distinct().OrderByDescending(a => a.Tipo)];
    }

    static Periferico? DaPorta(nint h, int porta)
    {
        // USB_NODE_CONNECTION_INFORMATION_EX, sem espaço entre os campos: descritor em 4, velocidade em 23, é hub em 24, situação em 31
        var c = new byte[35 + 30 * 11];
        c[0] = (byte)porta;
        if (Perguntar(h, InfoDaPorta, c) == 0 || c[31] != 1 || c[24] != 0) return null;
        if (Achar(Texto(h, porta, 2, 0, 0), c[23]) is not { } achado) return null;   // 2 = configuração
        var nome = c[4 + 15] == 0 ? "" : Encoding.Unicode.GetString(Texto(h, porta, 3, c[4 + 15], 0x0409).Skip(2).ToArray()).Trim('\0', ' ');
        return new(achado.Tipo, nome.Length > 0 ? nome : achado.Tipo == "mouse" ? "Mouse USB" : "Teclado USB", achado.Ms);
    }

    /// <summary>
    /// Percorre a configuração USB. O primeiro conjunto de "teclado" ou "mouse" diz o que o aparelho é:
    /// mouses com botões de atalho também se anunciam como teclado, só que depois.
    /// </summary>
    internal static (string Tipo, double Ms)? Achar(byte[] d, int velocidade)
    {
        string? tipo = null;
        for (var i = 0; i + 2 <= d.Length && d[i] >= 2 && i + d[i] <= d.Length; i += d[i])
        {
            if (d[i + 1] == 4 && d[i] >= 9) tipo = (d[i + 5], d[i + 7]) switch { (3, 1) => "teclado", (3, 2) => "mouse", _ => null };
            else if (d[i + 1] == 5 && d[i] >= 7 && tipo is not null && (d[i + 2] & 0x80) != 0 && d[i + 6] > 0)
                // USB rápido conta em potências de 125 µs; o comum conta em milissegundos.
                return (tipo, velocidade >= 2 ? 0.125 * Math.Pow(2, Math.Min((int)d[i + 6], 16) - 1) : d[i + 6]);
        }
        return null;
    }

    static byte[] Texto(nint h, int porta, int tipo, int indice, int idioma)
    {
        var b = new byte[12 + 1024];   // USB_DESCRIPTOR_REQUEST: porta, pacote de 8 bytes, dados
        b[0] = (byte)porta; b[4] = 0x80; b[5] = 6; b[6] = (byte)indice; b[7] = (byte)tipo; b[8] = (byte)idioma; b[9] = (byte)(idioma >> 8); b[11] = 4;
        var n = Perguntar(h, Descritor, b);
        if (n <= 14) return [];
        var util = tipo == 3 ? b[12] : b[14] | b[15] << 8;
        return b[12..Math.Min(12 + util, n)];
    }

    static int Perguntar(nint h, uint codigo, byte[] b)
    {
        fixed (byte* p = b) return DeviceIoControl(h, codigo, p, (uint)b.Length, p, (uint)b.Length, out var n, 0) ? (int)n : 0;
    }

    [LibraryImport("cfgmgr32", StringMarshalling = StringMarshalling.Utf16)] private static partial int CM_Get_Device_Interface_List_SizeW(out uint tam, ref Guid classe, string? id, uint opcoes);
    [LibraryImport("cfgmgr32", StringMarshalling = StringMarshalling.Utf16)] private static partial int CM_Get_Device_Interface_ListW(ref Guid classe, string? id, char* buf, uint tam, uint opcoes);
    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16)] private static partial nint CreateFileW(string nome, uint acesso, uint partilha, nint seg, uint modo, uint attr, nint modelo);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DeviceIoControl(nint h, uint codigo, byte* ent, uint te, byte* sai, uint ts, out uint n, nint o);
    [LibraryImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseHandle(nint h);
}

/// <summary>Conta quantas vezes por segundo o mouse avisa o Windows. Não lê teclas nem posição.</summary>
public partial class RitmoDoMouse : IDisposable
{
    const int WmInput = 0x00FF;
    readonly HwndSource _janela;
    readonly DispatcherTimer _relogio = new(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(500) };
    readonly Ritmo _ritmo = new();
    long _antes = Stopwatch.GetTimestamp();
    long _ultimo;
    int _conta, _passos;
    double _pausa;

    public RitmoDoMouse(HwndSource janela, Action<int, int> avisar)
    {
        _janela = janela;
        // Página 1, uso 2 = mouse. INPUTSINK: continua contando com o ponteiro fora do app.
        Registrar(0x100, janela.Handle);
        janela.AddHook(Ouvir);
        _relogio.Tick += (_, _) =>
        {
            var agora = Stopwatch.GetTimestamp();
            _ritmo.Janela(_conta, _passos, Math.Max(_pausa, Stopwatch.GetElapsedTime(_ultimo, agora).TotalMilliseconds), Stopwatch.GetElapsedTime(_antes, agora).TotalSeconds);
            (_conta, _passos, _pausa, _antes) = (0, 0, 0, agora);
            avisar(_ritmo.Agora, _ritmo.Maximo);
        };
        _relogio.Start();
    }

    nint Ouvir(nint h, int msg, nint w, nint l, ref bool tratado)
    {
        if (msg != WmInput) return 0;
        Span<byte> b = stackalloc byte[48];   // RAWINPUT de mouse em 64 bits: cabeçalho de 24 bytes e RAWMOUSE de 24
        var tam = (uint)b.Length;
        if (GetRawInputData(l, 0x10000003, b, ref tam, 24) != 48 || BitConverter.ToInt32(b) != 0 || (b[24] & 1) != 0) return 0;   // só mouse, só movimento relativo
        var passos = Math.Abs(BitConverter.ToInt32(b[36..])) + Math.Abs(BitConverter.ToInt32(b[40..]));
        if (passos == 0) return 0;
        var agora = Stopwatch.GetTimestamp();
        _pausa = Math.Max(_pausa, Stopwatch.GetElapsedTime(Math.Max(_ultimo, _antes), agora).TotalMilliseconds);
        (_ultimo, _conta, _passos) = (agora, _conta + 1, _passos + passos);
        return 0;
    }

    static void Registrar(uint opcoes, nint janela)
    {
        var d = new RAWINPUTDEVICE { Pagina = 1, Uso = 2, Opcoes = opcoes, Janela = janela };
        if (!RegisterRawInputDevices(ref d, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>())) throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
    }

    public void Dispose()
    {
        _relogio.Stop();
        _janela.RemoveHook(Ouvir);
        Registrar(1, 0);   // RIDEV_REMOVE
    }

    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort Pagina, Uso; public uint Opcoes; public nint Janela; }
    [LibraryImport("user32")] private static partial int GetRawInputData(nint entrada, uint comando, Span<byte> dados, ref uint tam, uint cabecalho);
    [LibraryImport("user32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool RegisterRawInputDevices(ref RAWINPUTDEVICE d, uint n, uint tam);
}

/// <summary>
/// Mouse devagar manda menos avisos do que consegue, então janela lenta não prova nada: só vale a que teve movimento rápido (4 passos ou mais por aviso) e sem parar.
/// Acima de 900 vale sempre, porque ninguém manda mais do que consegue. E o máximo só sobe quando duas janelas seguidas confirmam: uma fila atrasada infla uma, não duas.
/// </summary>
internal class Ritmo
{
    int _anterior;
    public int Agora { get; private set; }
    public int Maximo { get; private set; }
    public void Janela(int avisos, int passos, double pausaMs, double segundos)
    {
        Agora = segundos > 0 ? (int)Math.Round(avisos / segundos) : 0;
        var vale = Agora >= 900 || (avisos > 0 && passos >= 4 * avisos && pausaMs <= 40) ? Agora : 0;
        Maximo = Math.Max(Maximo, Math.Min(_anterior, vale));
        _anterior = vale;
    }
}
