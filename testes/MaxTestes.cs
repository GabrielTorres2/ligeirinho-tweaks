using System.Diagnostics;
using System.IO;
using Xunit;

namespace Tempera.Testes;

/// <summary>O Modo MAX inteiro com telas, serviços e programas de mentira. Nada aqui mexe no PC de verdade.</summary>
public class MaxTestes : IDisposable
{
    readonly string _pasta = Directory.CreateTempSubdirectory("tempera-max").FullName;
    readonly List<string> _feito = [];
    readonly Dictionary<string, string> _pc = new() { ["transparencia"] = "1", ["gravacao"] = "1" };
    bool _telas = true, _papel = true, _aberto, _telaTeima, _semMesa, _mesa = true;
    readonly HashSet<string> _servicos = ["SysMain", "WSearch"];

    public void Dispose()
    {
        // O Windows leva um instante para soltar o arquivo de um programa que acabou de fechar.
        for (var i = 0; ; i++) try { Directory.Delete(_pasta, true); return; } catch (Exception e) when (i < 30 && e is (UnauthorizedAccessException or IOException)) { Thread.Sleep(100); }
    }

    (Max, Diario) Novo()
    {
        var d = new Diario(_pasta);
        Ajuste? achar(string id) => _pc.ContainsKey(id) ? new(id, "Teste", id, "", () => _pc[id], v => _pc[id] = v) : null;   // o resto do catálogo não existe para este motor
        return (new Max(new Motor(d, achar), d, _pasta, _ => { }, new Efeitos
        {
            Telas = () => _telas ? 2 : 0, ApagarTelas = () => { Assert.True(File.Exists(Path.Combine(_pasta, "max.json"))); _telas = false; return true; }, AcenderTelas = () => !_telaTeima && (_telas = true),
            Papel = () => _papel, AcenderPapel = v => { _papel = v; return true; },
            Servicos = () => [.. _servicos], Parar = _servicos.Remove, Iniciar = s => { _servicos.Add(s); return true; },
            Fechar = c => { _feito.AddRange(c); return (c, [], 100); }, Aberto = _ => _aberto,
            QuerSemMesa = () => _semMesa, FecharMesa = () => { Assert.Contains("\"Mesa\":true", File.ReadAllText(Path.Combine(_pasta, "max.json"))); _mesa = false; return true; }, AbrirMesa = () => _mesa = true,
        }), d);
    }

    [Fact] public void PreparaEsperaJogaEDevolveTudo()
    {
        var (m, d) = Novo(); var t = DateTime.UtcNow;
        m.Ligar("valorant", ["x"], false);
        Assert.Equal((false, false, 0, "0", "0", "espera"), (_telas, _papel, _servicos.Count, _pc["transparencia"], _pc["gravacao"], m.Estado.Fase));
        Assert.Equal((2, 2, 1, 100L), (m.Estado.Telas, m.Estado.Servicos, m.Estado.Fechados, m.Estado.Memoria));
        _aberto = true; m.Olhar(t); Assert.Equal("jogando", m.Estado.Fase);
        _aberto = false; m.Olhar(t.AddSeconds(1)); m.Olhar(t.AddSeconds(20)); Assert.Equal("jogando", m.Estado.Fase);   // o FiveM reabre ao trocar de versão
        _aberto = true; m.Olhar(t.AddSeconds(25)); _aberto = false; m.Olhar(t.AddSeconds(40)); m.Olhar(t.AddSeconds(60)); Assert.True(m.Ativo);
        m.Olhar(t.AddSeconds(71));
        Assert.Equal((true, true, 2, "1", "1", (string?)null), (_telas, _papel, _servicos.Count, _pc["transparencia"], _pc["gravacao"], m.Estado.Fase));
        Assert.False(File.Exists(Path.Combine(_pasta, "max.json"))); Assert.DoesNotContain(d.Itens, i => i.Ativa);
    }

    [Fact] public void AreaDeTrabalhoSoFechaComOJogoNaTelaEVoltaLogo()
    {
        var (m, _) = Novo(); var t = DateTime.UtcNow; _semMesa = true;
        m.Ligar("fivem", [], false); m.Olhar(t); Assert.True(_mesa);        // é ela que abre o jogo
        _aberto = true; m.Olhar(t); Assert.False(_mesa);
        _aberto = false; m.Olhar(t.AddSeconds(3)); Assert.True(_mesa && m.Ativo);   // volta antes da folga de 30 segundos
        m.Olhar(t.AddSeconds(40)); Assert.False(m.Ativo);
        // O app morre no meio do jogo: a próxima abertura devolve.
        m.Ligar("fivem", [], false); _aberto = true; m.Olhar(t); Assert.False(_mesa);
        Assert.Equal([], Novo().Item1.Recuperar()!); Assert.True(_mesa);
    }

    [Fact] public void SimulacaoNaoTocaEmNada()
    {
        var (m, _) = Novo();
        Assert.All(m.Ligar("fivem", ["x"], true), r => Assert.Equal("simulado", r.Estado));
        Assert.Equal((true, true, 2, "1", 0, false), (_telas, _papel, _servicos.Count, _pc["transparencia"], _feito.Count, m.Ativo));
        Assert.False(File.Exists(Path.Combine(_pasta, "max.json")));
    }

    [Fact] public void QuedaNoMeioVoltaNaProximaAbertura()
    {
        Novo().Item1.Ligar("outro", [], false);   // o PC "desliga" aqui
        var (m, _) = Novo();
        Assert.Empty(m.Recuperar()!);
        Assert.Equal((true, true, 2, "1"), (_telas, _papel, _servicos.Count, _pc["transparencia"]));
        Assert.Null(m.Recuperar());
    }

    [Fact] public void ArquivoEstragadoTambemDevolve()
    {
        (_telas, _papel) = (false, false); _servicos.Clear();
        File.WriteAllText(Path.Combine(_pasta, "max.json"), "{lixo");
        Novo().Item1.Recuperar();
        Assert.True(_telas && _papel && _servicos.Contains("WSearch"));
    }

    [Fact] public void OQueFalhaContinuaAnotado()
    {
        var (m, _) = Novo();
        m.Ligar("outro", [], false); _telaTeima = true;
        Assert.Equal(["as outras telas"], m.Desligar());
        _telaTeima = false; Assert.Empty(Novo().Item1.Recuperar()!); Assert.True(_telas);
    }

    [Fact] public void AjusteQueAPessoaJaTinhaMudadoFica()
    {
        var (m, d) = Novo();
        new Motor(d, id => new(id, "Teste", id, "", () => _pc[id], v => _pc[id] = v)).Aplicar("transparencia", "0", false);
        m.Ligar("outro", [], false); m.Desligar();
        Assert.Equal(("0", "1"), (_pc["transparencia"], _pc["gravacao"]));
    }

    [Fact] public void SemJogoEmDezMinutosDesisteEDevolve()
    {
        var (m, _) = Novo(); m.Ligar("valorant", [], false);
        m.Olhar(DateTime.UtcNow.AddMinutes(9)); Assert.True(m.Ativo);
        m.Olhar(DateTime.UtcNow.AddMinutes(11)); Assert.False(m.Ativo); Assert.True(_telas);
    }

    [Theory]
    [InlineData(@"C:\Riot Games\Riot Client\RiotClientServices.exe")]
    [InlineData(@"C:\Program Files\Riot Vanguard\vgtray.exe")]
    [InlineData(@"C:\Program Files (x86)\Steam\steam.exe")]
    [InlineData(@"C:\Windows\explorer.exe")]
    [InlineData(@"C:\Program Files\NVIDIA Corporation\NvContainer\nvcontainer.exe")]
    [InlineData(@"D:\banco\bin\mariadbd.exe")]
    [InlineData(@"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18\MpDefenderCoreService.exe")]
    [InlineData(@"C:\u\AppData\Local\FiveM\FiveM.app\data\cache\subprocess\FiveM_b3258_GTAProcess.exe")]
    public void OQueOJogoPrecisaFicaAberto(string caminho) => Assert.NotNull(Max.Motivo(caminho));

    [Theory]
    [InlineData(@"C:\Program Files\Google\Chrome\Application\chrome.exe")]
    [InlineData(@"C:\u\AppData\Roaming\Spotify\Spotify.exe")]
    [InlineData(@"C:\u\AppData\Local\Discord\app-1\Discord.exe")]
    public void OResPodeFechar(string caminho) => Assert.Null(Max.Motivo(caminho));

    /// <summary>Programas de verdade, abertos e fechados só por este teste: um sem janela, um que aceita fechar e um que pergunta se quer salvar.</summary>
    [Fact] public void QuemPerguntaAntesDeFecharFicaAberto()
    {
        var ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        string Copia(string nome) { var c = Path.Combine(_pasta, nome, nome + ".exe"); Directory.CreateDirectory(Path.GetDirectoryName(c)!); File.Copy(ps, c); return c; }
        Process Abrir(string exe, string script) => Process.Start(new ProcessStartInfo(exe, ["-NoProfile", "-Command", script]) { CreateNoWindow = true, UseShellExecute = false })!;
        string Janela(string extra) => $"Add-Type -AssemblyName System.Windows.Forms; $f=New-Object Windows.Forms.Form; $f.StartPosition='Manual'; $f.Left=-20000; $f.ShowInTaskbar=$false; {extra} [void]$f.ShowDialog()";
        string mudo = Copia("tempera-mudo"), educado = Copia("tempera-educado"), pergunta = Copia("tempera-pergunta");
        Process[] l = [Abrir(mudo, "Start-Sleep 60"), Abrir(educado, Janela("")), Abrir(pergunta, Janela("$f.add_FormClosing({ $_.Cancel=$true });"))];
        try
        {
            for (var i = 0; i < 100 && !(Programas.TemJanela(l[1].Id) && Programas.TemJanela(l[2].Id)); i++) Thread.Sleep(100);
            var (fechados, ficaram, memoria) = Programas.FecharTodos([mudo, educado, pergunta], Max.Separado);
            Assert.Equal([educado, mudo], fechados.Order()); Assert.Single(ficaram); Assert.True(memoria > 0);
            Assert.Equal((true, true, false), (l[0].HasExited, l[1].HasExited, l[2].HasExited));
        }
        finally { foreach (var p in l) { if (!p.HasExited) { p.Kill(); p.WaitForExit(); } p.Dispose(); } }
    }

    /// <summary>Um ajudante sem janela conta junto com o programa que o abriu, e fecha com ele.</summary>
    [Fact] public void AjudanteFicaComODono()
    {
        var ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        string Copia(string nome) { var c = Path.Combine(_pasta, nome + ".exe"); File.Copy(ps, c); return c; }
        string dono = Copia("tempera-dono"), ajudante = Copia("tempera-ajudante"), sinal = Path.Combine(_pasta, "pid");
        using var p = Process.Start(new ProcessStartInfo(dono, ["-NoProfile", "-Command", $"$f=Start-Process '{ajudante}' '-NoProfile -Command Start-Sleep 60' -NoNewWindow -PassThru; Set-Content '{sinal}' $f.Id; Start-Sleep 60"]) { CreateNoWindow = true, UseShellExecute = false })!;
        var id = 0;
        try
        {
            for (var i = 0; i < 100 && id == 0; i++) { Thread.Sleep(100); try { _ = int.TryParse(File.ReadAllText(sinal), out id); } catch (IOException) { } }
            var l = Programas.Todos(Max.Separado);
            Assert.Contains(id, l.Single(g => g.Caminho == dono).Ids); Assert.DoesNotContain(l, g => g.Caminho == ajudante);
            Assert.Contains(id, Programas.Todos(c => c == ajudante).Single(g => g.Caminho == ajudante).Ids);
            Assert.Equal([dono], Programas.FecharTodos([dono], Max.Separado).Fechados);
            Assert.Throws<ArgumentException>(() => Process.GetProcessById(id));
        }
        finally { if (!p.HasExited) { p.Kill(true); p.WaitForExit(); } }
    }

    // ---------- telas ----------
    [Fact] public void AchaATelaPrincipal()
    {
        byte[] c = new byte[144], m = new byte[128];
        c[12] = 0; c[72 + 12] = 1; c[72] = 7;                                   // dois caminhos, cada um com seu modo
        m[0] = 1; BitConverter.GetBytes(-1920).CopyTo(m, 28); m[64] = 1;       // a primeira tela começa em -1920; a segunda, em 0,0
        Assert.Equal(7, OutrasTelas.Principal(c, m)![0]);
        Assert.Null(OutrasTelas.Principal(c[..72], m));
    }

    [Fact] public void ServicosParaPausarSaoOsQueEstaoRodando() => Assert.Equal(Servicos.DuranteOJogo.Where(Servicos.Rodando), Servicos.ParaPausar());

    /// <summary>Só pergunta ao Windows (SDC_VALIDATE); nenhuma tela muda.</summary>
    [Fact] public void WindowsAceitaFicarSoComAPrincipal()
    {
        var n = OutrasTelas.Quantas(); TestContext.Current.TestOutputHelper!.WriteLine($"outras telas: {n}, papel de parede aceso: {PapelDeParede.Aceso()}, defender: {Servicos.DefenderLigado()}");
        if (n > 0) Assert.True(OutrasTelas.Pode());   // com uma tela só, o Modo MAX nem tenta
        Assert.Equal(n, OutrasTelas.Quantas());
    }

    // ---------- FiveM e Valorant ----------
    [Fact] public void FivemTrocaSoOValorPedido()
    {
        const string x = "<g>\r\n    <MSAA value=\"4\" />\r\n    <MSAAQuality value=\"2\" />\r\n    <LodScale value=\"1.000000\" />\r\n</g>";
        Assert.Equal(x.Replace("<MSAA value=\"4\"", "<MSAA value=\"0\""), Fivem.Trocar(x, "MSAA", "0"));
        Assert.Equal(("4", "1.000000", null), (Fivem.Valor(x, "MSAA"), Fivem.Valor(x, "LodScale"), Fivem.Valor(x, "GrassQuality")));
        Assert.Null(Fivem.Valor("<MSAA value=\"&lt;x\" />", "MSAA"));
        var lod = Fivem.Ajustes.First(a => a.Id == "fivem-distancia"); Assert.Equal("0.500000", lod.Normal("0.5")); Assert.False(lod.ValorSeguro("9\" /><x"));
    }

    [Fact] public void ValorantSoFalaDoQueEstaNoArquivo()
    {
        var r = Valorant.Conferir("EAresIntSettingName::MaterialQuality=2\r\nEAresBoolSettingName::MultithreadedRenderingEnabled=False\r\nbUseVSync=False\r\nXMaterialQuality=0");
        Assert.Equal([("Renderização com várias threads", "Desligado", false), ("Materiais", "Alto", false), ("Sincronia vertical", "Desligado", true)], r.Select(i => (i.Nome, i.Agora, i.Certo)));
    }

    // ---------- serviços ----------
    [Theory]
    [InlineData("vgc", @"""C:\Program Files\Riot Vanguard\vgc.exe""", false)]
    [InlineData("WinDefend", @"""C:\ProgramData\Microsoft\Windows Defender\Platform\MsMpEng.exe""", false)]
    [InlineData("NvContainerLocalSystem", @"C:\Program Files\NVIDIA Corporation\NvContainer\nvcontainer.exe", false)]
    [InlineData("Dhcp", @"C:\Windows\System32\svchost.exe -k x", false)]
    [InlineData("SysMain", @"C:\Windows\System32\svchost.exe -k x", true)]
    [InlineData("SignalRgb.Service", @"C:\u\VortxEngine\SignalRgbService.exe", true)]
    public void SoMexeEmServicoSemPerigo(string nome, string caminho, bool pode) => Assert.Equal(pode, Servicos.Pode(nome, caminho));

    [Fact] public void ListaDeServicosDestePc()
    {
        var l = Servicos.Entradas(new HashSet<string>()).ToArray();
        foreach (var (alvo, nome, _) in l) TestContext.Current.TestOutputHelper!.WriteLine($"{alvo.Split('|')[3]} = {nome}");
        Assert.All(l, s => Assert.Equal("2", Inicio.Achar(s.Alvo)!.Ler()));
        Assert.Null(Inicio.Achar("inicio|HKLM|Servico|Dhcp")); Assert.Null(Inicio.Achar(@"inicio|HKLM|Servico|SysMain\..\Dhcp"));
    }

    [Theory]
    [InlineData("""{"id":"max.ligar","p":{"jogo":"calc"}}""")]
    [InlineData("""{"id":"max.ligar"}""")]
    [InlineData("""{"id":"max.manter","p":{"id":"..\\x","ligado":true}}""")]
    public void RecusaPedidoEstranho(string json) => Assert.Null(Comandos.Ler(json));
    [Fact] public void AceitaOsTresJogos() => Assert.All(Max.Jogos, j => Assert.Equal(j, Comandos.Ler($$$"""{"id":"max.ligar","p":{"jogo":"{{{j}}}"}}""")!.Id));
}
