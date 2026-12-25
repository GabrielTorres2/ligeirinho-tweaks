using System.IO;
using System.Text.Json;
using System.Windows;

namespace Tempera;

public partial class App : Application
{
    Mutex? _unica;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if !DEBUG
        // O app é elevado: não deixar variáveis de ambiente do usuário injetarem opções no navegador embutido.
        foreach (var v in (string[])["ADDITIONAL_BROWSER_ARGUMENTS", "BROWSER_EXECUTABLE_FOLDER", "USER_DATA_FOLDER", "RELEASE_CHANNEL_PREFERENCE", "CHANNEL_SEARCH_KIND", "RELEASE_CHANNELS", "PIPE_FOR_SCRIPT_DEBUGGER", "WAIT_FOR_SCRIPT_DEBUGGER"])
            Environment.SetEnvironmentVariable("WEBVIEW2_" + v, null);
#endif
        if (e.Args is ["--diagnostico"]) { Diagnosticar(); Shutdown(); return; }

        // Conta comum que digitou a senha de outra pessoa: o app mexeria nas configurações da conta errada.
        if (Environment.IsPrivilegedProcess && UsuarioDaSessao() is { Length: > 0 } dono && !dono.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show($"O app abriu com a conta \"{Environment.UserName}\", mas quem está usando o PC é \"{dono}\".\n\nEntre no Windows com uma conta de administrador e abra de novo.", "Ligeirinho Tweaks");
            Shutdown();
            return;
        }

#if DEBUG
        const string nome = "Tempera.InstanciaUnica.Dev";   // não disputa com o app de quem está usando o PC
#else
        const string nome = "Tempera.InstanciaUnica";
#endif
        _unica = new Mutex(true, nome, out var primeira);
        if (!primeira) { MessageBox.Show("O Ligeirinho Tweaks já está aberto.", "Ligeirinho Tweaks"); Shutdown(); return; }
        new MainWindow().Show();
    }

    static unsafe string? UsuarioDaSessao()
    {
        if (!WTSQuerySessionInformationW(0, -1, 5, out var p, out _)) return null;   // esta sessão, WTSUserName
        try { return new string((char*)p); } finally { WTSFreeMemory(p); }
    }
    [System.Runtime.InteropServices.LibraryImport("wtsapi32")] [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool WTSQuerySessionInformationW(nint servidor, int sessao, int classe, out nint buf, out uint tam);
    [System.Runtime.InteropServices.LibraryImport("wtsapi32")] private static partial void WTSFreeMemory(nint p);

    /// <summary>Grava o que o app enxerga neste PC em %LOCALAPPDATA%\Tempera. Só leitura do sistema.</summary>
    static void Diagnosticar()
    {
        Directory.CreateDirectory(Preferencias.PastaPadrao);
        using var s = new Sensores();
        s.Ler();
        Thread.Sleep(1500);   // uso e fan precisam de duas amostras
        object LerPlaca() { try { return new { margem = Placa.Margem(), agora = Placa.Ler(), olhada = Placa.Olhar() }; } catch (Exception e) when (Motor.DoSistema(e)) { return e.Message; } }
        var tempos = new Dictionary<string, long>();
        T Medir<T>(string nome, Func<T> f) { var r = System.Diagnostics.Stopwatch.StartNew(); var v = f(); tempos[nome] = r.ElapsedMilliseconds; return v; }
        var tudo = new { hardware = Medir("hardware", Hardware.Detectar), sistema = Medir("sistema", EstadoWindows.Ler), leitura = s.Ler(),
            exame = Medir("exame", Exame.Fazer), limpeza = Medir("limpeza", Limpeza.Medir), inicio = Medir("inicio", Inicio.Ler), apps = Medir("apps", Apps.Instalados),
            entrada = Medir("entrada", Entrada.Ler), desempenho = Medir("desempenho", () => { var p = Programas.Ler(new(Preferencias.PastaPadrao)); return new { programas = p, ganhos = Ganhos.Avaliar(Ganhos.Colher(p)), fps = Fps.Historico(), valorant = Valorant.Ver() }; }),
            placa = Medir("placa", LerPlaca), plano = Medir("plano", () => Max.Ver(new(Preferencias.PastaPadrao))), tempos };
        File.WriteAllText(Path.Combine(Preferencias.PastaPadrao, "diagnostico.json"), JsonSerializer.Serialize(tudo, Tempera.MainWindow.Json));
        File.WriteAllText(Path.Combine(Preferencias.PastaPadrao, "sensores.txt"), s.Despejar());
    }
}
