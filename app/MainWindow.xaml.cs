using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace Tempera;

public partial class MainWindow : Window
{
    const string Origem = "https://tempera.example/";
    const string Csp = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self' data: blob:; object-src 'none'; frame-src 'none'; form-action 'none'; base-uri 'none'";
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.Strict };

    readonly Preferencias _pref = new(Preferencias.PastaPadrao);
    readonly Diario _diario = new(Preferencias.PastaPadrao);
    readonly Motor _motor;
    bool _ocupado;   // uma tarefa que mexe no PC por vez
    readonly CancellationTokenSource _fim = new();
    // Sinal que acorda a leitura; sem ele (minimizado), nada roda em segundo plano.
    readonly ManualResetEventSlim _visivel = new(true);
    bool _lendo;
    readonly EscolhasDeJogo _escolhas = new(Preferencias.PastaPadrao);
    readonly ModoJogo _jogo;
    readonly Max _max;
    CancellationTokenSource? _medida;   // teste de internet ou de FPS em andamento, um por vez
    RitmoDoMouse? _mouse;
    DispatcherTimer? _telaNova;

    public MainWindow()
    {
        InitializeComponent();
#if DEBUG
        ShowActivated = false;   // durante o desenvolvimento, não rouba o foco de quem está usando o PC
        if (Environment.GetEnvironmentVariable("TEMPERA_FORA_DA_TELA") is not null) { WindowStartupLocation = WindowStartupLocation.Manual; Left = -20000; Top = 0; ShowInTaskbar = false; }
#endif
        // Notebook antigo costuma ter tela de 1366 por 768, menor que a janela: sem isto, o topo ficaria para fora.
        if (Caber(SystemParameters.WorkArea.Size) is { } cabe)
        {
            (MinWidth, MinHeight, Width, Height) = (Math.Min(MinWidth, cabe.Width), Math.Min(MinHeight, cabe.Height), cabe.Width, cabe.Height);
            Loaded += (_, _) => WindowState = WindowState.Maximized;
        }
        _motor = new(_diario, id => Catalogo.Achar(id) ?? Inicio.Achar(id));
        _jogo = new(_escolhas, () => _pref.Simulacao, e => Dispatcher.BeginInvoke(() => Enviar("jogo", e)), c => Abrir(c));
        _max = new(_motor, _diario, Preferencias.PastaPadrao, e => Dispatcher.BeginInvoke(() => MaxMudou(e)));
        Loaded += async (_, _) => await Iniciar();
        Activated += (_, _) => AvisarJanela();
        Deactivated += (_, _) => AvisarJanela();
        StateChanged += (_, _) =>
        {
            // Maximizada, a janela do Windows passa alguns pixels da tela; a margem compensa.
            Raiz.Margin = new Thickness(0, WindowState == WindowState.Maximized ? SystemParameters.WindowResizeBorderThickness.Top + 4 : 0, 0, 0);
            if (WindowState == WindowState.Minimized) _visivel.Reset(); else _visivel.Set();
            // Minimizado: o navegador embutido devolve ao Windows a memória que não está usando.
            if (Web.CoreWebView2 is { } w) w.MemoryUsageTargetLevel = WindowState == WindowState.Minimized ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
            AvisarJanela();
        };
        Closed += (_, _) => { _fim.Cancel(); _visivel.Set(); _mouse?.Dispose(); lock (_jogo) _jogo.Terminar(); if (_max.Ativo) _max.Desligar(); };
        _ = VigiarJogo();
    }

    /// <summary>Tamanho que a janela tem que ter nesta tela, ou nulo se o normal já cabe.</summary>
    Size? Caber(Size tela) => tela.Width < Width || tela.Height < Height ? new(Math.Min(tela.Width, Width), Math.Min(tela.Height, Height)) : null;

    async Task VigiarJogo()
    {
        try
        {
            while (true)
            {
                await Task.Delay(3000, _fim.Token);
                await Task.Run(() => { if (_max.Ativo) _max.Olhar(); else lock (_jogo) _jogo.Olhar(); });
            }
        }
        catch (OperationCanceledException) { }
    }

    void MaxMudou(EstadoMax e)
    {
        if (e.Fase == "jogando") WindowState = WindowState.Minimized;
        Enviar("max", e);
        if (e.Fase is null) EnviarDiario();
    }

    async Task AbrirNavegador() => await Web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, Path.Combine(Preferencias.PastaPadrao, "WebView2")));

    bool _tentou;
    /// <summary>Windows 10 antigo pode não ter o componente que desenha a tela. O instalador da Microsoft vem dentro do app e resolve sem perguntar nada.</summary>
    async Task<bool> InstalarNavegador()
    {
        if (_tentou) return false;
        _tentou = true;
        Web.Visibility = Visibility.Collapsed;   // a área do navegador é uma janela própria e cobriria o aviso
        var aviso = new System.Windows.Controls.TextBlock { Text = "Preparando o app.\nÉ só na primeira vez e leva cerca de um minuto.", FontSize = 22, Foreground = System.Windows.Media.Brushes.White, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Raiz.Children.Add(aviso);
        try
        {
            return await Task.Run(() =>
            {
                using var e = new Embutido("webview2");
                using var p = Process.Start(new ProcessStartInfo(e.Exe, ["/silent", "/install"]) { UseShellExecute = false, CreateNoWindow = true })!;
                p.WaitForExit(TimeSpan.FromMinutes(5));
                return true;   // o código de saída não decide: quem diz se deu certo é a segunda tentativa de abrir
            });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidDataException) { return false; }
        finally { Raiz.Children.Remove(aviso); Web.Visibility = Visibility.Visible; }
    }

    async Task Iniciar()
    {
        try { await AbrirNavegador(); }
        catch (WebView2RuntimeNotFoundException)
        {
            if (await InstalarNavegador()) { _ = Iniciar(); return; }
            if (MessageBox.Show("Falta um componente gratuito da Microsoft (WebView2) para mostrar o app.\n\nAbrir a página oficial para instalar?", "Ligeirinho Tweaks", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                Abrir("https://developer.microsoft.com/microsoft-edge/webview2/consumer/");
            Close();
            return;
        }

        var w = Web.CoreWebView2;
        w.Settings.IsNonClientRegionSupportEnabled = true;
        w.Settings.AreHostObjectsAllowed = false;
        w.Settings.AreDefaultContextMenusEnabled = false;
        w.Settings.AreBrowserAcceleratorKeysEnabled = false;
        w.Settings.IsStatusBarEnabled = false;
        w.Settings.IsZoomControlEnabled = false;
        w.Settings.IsPasswordAutosaveEnabled = false;
        w.Settings.IsGeneralAutofillEnabled = false;
#if !DEBUG
        w.Settings.AreDevToolsEnabled = false;
#endif
        w.NavigationStarting += (_, e) => e.Cancel = !e.Uri.StartsWith(Origem, StringComparison.Ordinal);
        w.FrameNavigationStarting += (_, e) => e.Cancel = true;
        w.NewWindowRequested += (_, e) => e.Handled = true;
        w.DownloadStarting += (_, e) => e.Cancel = true;
        w.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        w.ProcessFailed += (_, e) => { if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) w.Reload(); };
        w.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        w.WebResourceRequested += (_, e) => e.Response = Servir(e.Request.Uri);
        w.WebMessageReceived += (_, e) =>
        {
            if (!e.Source.StartsWith(Origem, StringComparison.Ordinal)) return;
            string? texto;
            try { texto = e.TryGetWebMessageAsString(); } catch (ArgumentException) { return; }
            // Fora do evento: abrir diálogo aqui dentro travaria o WebView2.
            if (Comandos.Ler(texto) is { } c) Dispatcher.BeginInvoke(() => Executar(c));
        };
        w.Navigate(Origem + "index.html");
    }

    /// <summary>Tudo que a interface carrega sai de dentro do executável; qualquer outro endereço recebe 403.</summary>
    CoreWebView2WebResourceResponse Servir(string uri)
    {
        var amb = Web.CoreWebView2.Environment;
        CoreWebView2WebResourceResponse Nao(int cod) => amb.CreateWebResourceResponse(null, cod, "Bloqueado", "");
        if (uri.StartsWith("data:") || uri.StartsWith("blob:")) return null!;   // conteúdo local da própria página
        if (!uri.StartsWith(Origem, StringComparison.Ordinal)) return Nao(403);
        var caminho = new Uri(uri).AbsolutePath.TrimStart('/');
        if (caminho == "fundo.jpg")
            return _pref.VersaoFundo is null ? Nao(404) : amb.CreateWebResourceResponse(new MemoryStream(File.ReadAllBytes(_pref.ArquivoFundo)), 200, "OK", "Content-Type: image/jpeg");
        var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("web/" + caminho.Replace('/', '\\'))
             ?? Assembly.GetExecutingAssembly().GetManifestResourceStream("web/" + caminho);
        if (s is null) return Nao(404);
        var tipo = Path.GetExtension(caminho) switch
        {
            ".html" => "text/html; charset=utf-8", ".js" => "text/javascript", ".css" => "text/css", ".woff2" => "font/woff2",
            ".webp" => "image/webp", ".svg" => "image/svg+xml", _ => "application/octet-stream",
        };
        return amb.CreateWebResourceResponse(s, 200, "OK", $"Content-Type: {tipo}\nContent-Security-Policy: {Csp}\nX-Content-Type-Options: nosniff");
    }

    async void Executar(Comando c)
    {
        try
        {
            switch (c.Acao)
            {
                case Acao.Pronto:
                    Enviar("aparencia", Aparencia());
                    AvisarJanela();
                    EnviarDiario();
                    // Em paralelo: a tela já mostra o que chegar primeiro.
                    Enviar("jogo", _jogo.Estado);
                    Enviar("max", _max.Estado);
                    if (await Task.Run(_max.Recuperar) is { } falta) Enviar("erro", falta.Length == 0 ? "O Modo MAX tinha parado no meio. Já devolvi tudo como estava." : $"Do último Modo MAX, faltou voltar: {string.Join(", ", falta)}.");
                    await Task.WhenAll(Mandar("hardware", Hardware.Detectar), Mandar("sistema", EstadoWindows.Ler), Mandar("inicio", LerInicio), Examinar(), Mandar("entrada", Entrada.Ler), LerDesempenho());
                    if (!_lendo) { _lendo = true; new Thread(LerSensores) { IsBackground = true, Name = "Sensores", Priority = ThreadPriority.BelowNormal }.Start(); }
                    break;
                case Acao.Minimizar: WindowState = WindowState.Minimized; break;
                case Acao.Maximizar: WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; break;
                case Acao.Fechar: Close(); break;
                case Acao.SalvarAparencia: _pref.Salvar(c.Aparencia!); break;
                case Acao.EscolherFundo:
                    var d = new Microsoft.Win32.OpenFileDialog { Title = "Escolha a imagem de fundo", Filter = "Imagens|*.jpg;*.jpeg;*.png;*.bmp" };
                    if (d.ShowDialog(this) != true) break;
                    _pref.DefinirFundo(d.FileName);
                    Enviar("aparencia", Aparencia());
                    break;
                case Acao.RemoverFundo: _pref.RemoverFundo(); Enviar("aparencia", Aparencia()); break;
                case Acao.RelerWindows: await Mandar("sistema", EstadoWindows.Ler); break;
                case Acao.AbrirLink: Abrir(Comandos.Links[c.Id]); break;
                case Acao.ReiniciarPc:
                    if (!_ocupado && !_max.Ativo && !_pref.Simulacao) await Task.Run(() => Rede.Rodar("shutdown.exe", "/r", "/t", "0"));   // sem forçar: programa com algo por salvar ainda segura a tela
                    break;
                case Acao.MudarSimulacao: _pref.Simulacao = c.Ligado; EnviarDiario(); break;
                case Acao.Examinar: await Examinar(); break;
                case Acao.LerInicio: await Mandar("inicio", LerInicio); break;
                case Acao.LerApps: await Mandar("apps", Apps.Instalados); break;
                case Acao.Otimizar:
                    await Trabalhar(s => Exame.Otimizar(_motor, _diario, c, s, (id, r) => Dispatcher.BeginInvoke(() => Enviar("passo", new { id, resultado = r }))));
                    if (c.Inicio) await Mandar("inicio", LerInicio);
                    break;
                case Acao.MudarAjuste: await Trabalhar(s => [_motor.Aplicar(c.Id, c.Valor, s)]); break;
                case Acao.Limpar: await Trabalhar(s => [.. c.Limpeza.Select(id => Exame.Limpar(_diario, id, s))]); break;
                case Acao.MudarInicio:
                    if (Inicio.Alvo(c.Id) is { } alvo) await Trabalhar(s => [_motor.Aplicar(alvo, Inicio.Valor(alvo, c.Ligado), s)]);
                    await Mandar("inicio", LerInicio);
                    break;
                case Acao.RemoverApps:
                    await Trabalhar(s => [.. c.Itens.Select(id => RemoverApp(id, s))]);
                    await Mandar("apps", Apps.Instalados);
                    break;
                case Acao.LerDesempenho: await LerDesempenho(); break;
                case Acao.FecharPrograma:
                    if (Programas.CaminhoDe(c.Id) is { } prog) await Trabalhar(s => [Programas.Fechar(prog, c.Ligado, s)]);
                    await LerDesempenho();
                    break;
                case Acao.EscolherNoJogo:
                    if (Programas.CaminhoDe(c.Id) is { } escolhido && Programas.Protecao(escolhido) is null) _escolhas.Escolher(escolhido, c.Valor);
                    break;
                case Acao.LigarModoJogo: _escolhas.Ligar(c.Ligado); Enviar("jogo", _jogo.Estado); break;
                case Acao.VerMax: await Mandar("plano", () => Max.Ver(_escolhas)); break;
                case Acao.ManterNoMax: if (Max.CaminhoDe(c.Id) is { } fica) _escolhas.Manter(fica, c.Ligado); break;
                case Acao.LigarMax:
                    await Trabalhar(s => _max.Ligar(c.Id, Max.ParaFechar(_escolhas), s));
                    if (_max.Estado.Fase == "espera" && Max.Atalho(c.Id) is { } atalho && !Max.JogoAberto(c.Id)) Abrir(atalho);
                    break;
                case Acao.DesligarMax:
                    var sobrou = await Task.Run(_max.Desligar);
                    if (sobrou.Length > 0) Enviar("erro", $"Faltou voltar: {string.Join(", ", sobrou)}.");
                    await Examinar();
                    break;
                case Acao.MedirRede: await Medir("rede", async ct => Enviar("rede", await Rede.Medir(f => Fase("rede", f), ct))); break;
                case Acao.MedirFps: await Medir("fps", MedirFps); break;
                case Acao.PararMedida: _medida?.Cancel(); break;
                case Acao.LerEntrada: await Mandar("entrada", Entrada.Ler); break;
                case Acao.MedirMouse:
                    _mouse?.Dispose(); _mouse = null;
                    if (c.Ligado) _mouse = new(HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)!, (agora, maximo) => Enviar("mouse", new { agora, maximo }));
                    break;
                case Acao.ConfirmarTela: _telaNova?.Stop(); _telaNova = null; Enviar("tela", new { espera = 0 }); break;
                // Desfazer é a saída de emergência: vale também com a simulação ligada.
                case Acao.Desfazer: await Trabalhar(_ => [_motor.Desfazer(c.Numero)]); await Mandar("inicio", LerInicio); break;
                case Acao.DesfazerTudo: await Trabalhar(_ => _motor.DesfazerTudo()); await Mandar("inicio", LerInicio); break;
            }
        }
        catch (Exception e)   // a interface sempre recebe uma resposta, senão ficaria esperando para sempre
        {
            Debug.WriteLine(e);
            Enviar("erro", c.Acao == Acao.EscolherFundo ? "Não consegui abrir essa imagem. Tente outra, em JPG ou PNG." : "O Windows não deixou terminar essa ação. O que já tinha mudado está em Desfazer.");
        }
    }

    async Task Trabalhar(Func<bool, Resultado[]> tarefa)
    {
        if (_ocupado) { Enviar("erro", "Espere a tarefa atual terminar."); return; }
        _ocupado = true;
        try
        {
            var simulacao = _pref.Simulacao;
            var itens = await Task.Run(() => tarefa(simulacao));
            Enviar("resultado", new { simulacao, itens });
            if (itens.Any(r => r is { Id: "tela-hz", Estado: "feito" }) && _diario.Ativa("tela-hz") is not null) EsperarTela();
        }
        finally
        {
            _ocupado = false;
            EnviarDiario();
        }
        await Task.WhenAll(Examinar(), Mandar("sistema", EstadoWindows.Ler));
    }

    /// <summary>Frequência nova: sem um "está boa" em 15 segundos, a tela volta sozinha. Quem ficou no escuro não precisa fazer nada.</summary>
    void EsperarTela()
    {
        _telaNova?.Stop();
        _telaNova = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _telaNova.Tick += async (_, _) =>
        {
            _telaNova?.Stop(); _telaNova = null;
            if (_diario.Ativa("tela-hz") is { } m) await Task.Run(() => _motor.Desfazer(m.Id));
            Enviar("tela", new { espera = 0 });
            EnviarDiario();
            await Examinar();
        };
        _telaNova.Start();
        Enviar("tela", new { espera = 15 });
    }

    async Task LerDesempenho()
    {
        var programas = await Task.Run(() => Programas.Ler(_escolhas));
        var ganhos = await Task.Run(() => Ganhos.Avaliar(Ganhos.Colher(programas)));
        // A leitura leva dois segundos: a escolha que vale é a de agora, não a do começo dela.
        Enviar("desempenho", new { programas = programas.Select(p => Programas.CaminhoDe(p.Id) is { } c ? p with { Escolha = _escolhas.De(c) } : p), ganhos, fps = Fps.Historico(), valorant = await Task.Run(Valorant.Ver) });
    }

    async Task MedirFps(CancellationToken ct)
    {
        var (m, erro) = await Task.Run(() => Fps.Medir((f, jogo) => Fase("fps", f, jogo), ct), ct);
        if (m is not null) Fps.Guardar(m);
        Enviar("fps", new { itens = Fps.Historico(), erro });
    }

    void Fase(string medida, string? fase, string? nome = null) => Dispatcher.BeginInvoke(() => Enviar("fase", new { medida, fase, nome }));

    async Task Medir(string medida, Func<CancellationToken, Task> medir)
    {
        if (_medida is not null) return;
        _medida = CancellationTokenSource.CreateLinkedTokenSource(_fim.Token);
        try { await medir(_medida.Token); }
        catch (OperationCanceledException) { }
        finally { _medida.Dispose(); _medida = null; Fase(medida, null); }
    }

    async Task Mandar<T>(string tipo, Func<T> ler) => Enviar(tipo, (await Task.Run(ler))!);
    AppInicio[] LerInicio() => Inicio.Ler(_diario.Itens.Where(m => m.Ativa).Select(m => m.Alvo).ToHashSet());
    Task Examinar() => Task.WhenAll(Mandar("exame", Exame.Fazer), Mandar("limpeza", Limpeza.Medir));

    Resultado RemoverApp(string id, bool simulacao)
    {
        var r = Apps.Remover(id, simulacao);
        if (r.Estado == "feito") _diario.Anotar(new Mudanca(0, "app:" + id, r.Nome, DateTimeOffset.Now, null, null, "Instalado", "Removido", Situacao.Permanente));
        return r;
    }

    void EnviarDiario() => Enviar("diario", new
    {
        simulacao = _pref.Simulacao,
        ilegivel = _diario.Corrompido,
        itens = _diario.Itens.Reverse().Select(m => new { m.Id, m.Nome, m.Quando, m.AntesRotulo, m.DepoisRotulo, situacao = m.Situacao.ToString().ToLowerInvariant(), m.Ativa, m.Reinicia }),
    });

    object Aparencia()
    {
        var a = _pref.Carregar();
        return new { a.Intensidade, a.Desfoque, a.Transparencia, a.Destaque, a.Barra, a.Cena, fundo = _pref.VersaoFundo?.ToString() };
    }

    void AvisarJanela() => Enviar("janela", new { foco = IsActive, minimizada = WindowState == WindowState.Minimized, maximizada = WindowState == WindowState.Maximized });

    void LerSensores()
    {
        var ct = _fim.Token;
        try
        {
            using var s = new Sensores();
            while (!ct.IsCancellationRequested)
            {
                _visivel.Wait(ct);
                var l = s.Ler();
                var foco = Dispatcher.Invoke(() => { Enviar("leitura", l); return IsActive; });
                ct.WaitHandle.WaitOne(foco ? 1000 : 3000);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            Debug.WriteLine(e);
            Dispatcher.BeginInvoke(() => Enviar("erro", "A leitura dos sensores parou. Feche e abra o app para tentar de novo."));
        }
    }

    void Enviar(string tipo, object dados) =>
        Web.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(new { tipo, dados }, Json));

    // Pelo Explorer, para o navegador do usuário não abrir com permissão de administrador.
    static void Abrir(string url) => Process.Start("explorer.exe", $"\"{url}\"");
}
