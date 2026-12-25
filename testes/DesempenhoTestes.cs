using System.Diagnostics;
using Xunit;

namespace Tempera.Testes;

/// <summary>Regras puras com dados de mentira, e leituras do PC de verdade. Nada aqui muda configuração.</summary>
public class DesempenhoTestes
{
    static void Dizer(string t) => TestContext.Current.TestOutputHelper!.WriteLine(t);

    // ---------- NVIDIA ----------
    [Fact] public void PainelDaNvidiaMudaDentroDeUmaSessaoQueNuncaESalva()
    {
        if (!Nvidia.Presente || Environment.UserName == "WDAGUtilityAccount") return;   // na Área Restrita a placa é virtual
        foreach (var (id, novo) in new[] { (Nvidia.Energia, "1"), (Nvidia.FilaDeQuadros, "1"), (Nvidia.Vsync, "138504007"), (Nvidia.Texturas, "20"), (Nvidia.CacheShaders, "102400") })
        {
            var antes = Nvidia.Ler(id);
            Dizer($"{id:X8}: agora {antes}");
            Assert.Equal(novo, Nvidia.Ensaiar(id, novo));
            Assert.Equal(Ajuste.Ausente, Nvidia.Ensaiar(id, Ajuste.Ausente));   // volta ao de fábrica
            Assert.Equal(antes, Nvidia.Ler(id));                                 // e nada ficou gravado
        }
    }
    [Fact] public void LigacaoDaPlacaTemNumerosPossiveis()
    {
        if (Nvidia.Ligacao() is not { } l) return;
        Dizer(l.ToString());
        Assert.True(l.VramMb > 0 && l.BarraMb > 0 && l.LinhasPci is > 0 and <= 16 && l.LinhasPci <= l.LinhasPciMax);
    }

    // ---------- mouse e teclado ----------
    static readonly byte[] Config = [9, 2, 59, 0, 2, 1, 0, 0xA0, 50];
    static byte[] Usb(params (byte Protocolo, byte Endereco, byte Intervalo)[] partes) => [.. Config, .. partes.SelectMany((p, i) => (byte[])[9, 4, (byte)i, 0, 1, 3, 1, p.Protocolo, 0, 9, 0x21, 0x11, 1, 0, 1, 0x22, 63, 0, 7, 5, p.Endereco, 3, 8, 0, p.Intervalo])];

    [Fact] public void MouseComBotoesDeAtalhoContinuaSendoMouse() => Assert.Equal(("mouse", 1.0), Entrada.Achar(Usb((2, 0x81, 1), (1, 0x82, 10)), 1));
    [Fact] public void TecladoComumDeEscritorio() => Assert.Equal(("teclado", 10.0), Entrada.Achar(Usb((1, 0x81, 10)), 0));
    [Fact] public void MouseDe8000PorSegundo() => Assert.Equal(("mouse", 0.125), Entrada.Achar(Usb((2, 0x81, 1)), 2));
    [Fact] public void MouseDe1000EmUsbRapido() => Assert.Equal(("mouse", 1.0), Entrada.Achar(Usb((2, 0x81, 4)), 2));
    [Fact] public void OutroAparelhoNaoEntra() => Assert.Null(Entrada.Achar(Usb((0, 0x81, 1)), 1));
    [Theory] [InlineData(new byte[] { })] [InlineData(new byte[] { 0, 4 })] [InlineData(new byte[] { 9, 4, 0, 0, 1 })] [InlineData(new byte[] { 200, 4, 1, 1 })]
    public void DescritorEstragadoNaoDerruba(byte[] d) => Assert.Null(Entrada.Achar(d, 1));
    [Fact] public void AparelhosDestePcTemRitmoPossivel()
    {
        var t = Stopwatch.StartNew(); var l = Entrada.Ler();
        Dizer($"{t.ElapsedMilliseconds} ms: {string.Join("; ", l.AsEnumerable())}");
        Assert.All(l, a => Assert.InRange(a.Ms, 0.125, 255));
    }

    [Fact] public void UmaFilaAtrasadaNaoInflaORitmoDoMouse()
    {
        var r = new Ritmo();
        r.Janela(500, 9000, 2, 0.5); r.Janela(1900, 30000, 2, 0.5); r.Janela(490, 9000, 2, 0.5);
        Assert.Equal((980, 1000), (r.Agora, r.Maximo));
    }

    [Fact] public void MouseDevagarNaoViraMouseLento()
    {
        var r = new Ritmo();
        r.Janela(200, 260, 5, 0.5); r.Janela(200, 260, 5, 0.5);        // devagar: quase um passo por aviso
        r.Janela(100, 5000, 200, 0.5); r.Janela(100, 5000, 200, 0.5);  // rápido, mas parou no meio
        Assert.Equal((200, 0), (r.Agora, r.Maximo));
        r.Janela(62, 5000, 9, 0.5); r.Janela(63, 5000, 9, 0.5);        // rápido e sem parar: este mouse é mesmo de 125
        Assert.Equal(124, r.Maximo);
    }

    // ---------- rede ----------
    [Fact] public void ResumoDaDemora()
    {
        var d = Rede.Resumir([10, 12, 11, 30, 10], 6);
        Assert.Equal((11.0, 10.5, 1, 6), (d.Ms, d.Oscila, d.Perdidos, d.Enviados));
        Assert.Equal((null, null, 4, 4), (Rede.Resumir([], 4).Ms, Rede.Resumir([], 4).Oscila, Rede.Resumir([], 4).Perdidos, 4));
    }
    [Fact] public void VelocidadeEmMegabitsPorSegundo() => Assert.Equal(800, Rede.Velocidade(600_000_000, 6));
    [Fact] public void PerguntaDeDnsSegueANorma() => Assert.Equal("1234010000010000000000000364657602627200" + "00010001", Convert.ToHexString(Rede.Pergunta("dev.br", 0x1234)));
    [Fact] public void DnsVoltaAoQueAPessoaUsava()
    {
        Assert.Equal("0", Rede.Codigo("", ""));
        Assert.Equal("2", Rede.Codigo(Rede.Servidores[1].V4, Rede.Servidores[1].V6));
        var dela = Rede.Codigo("192.168.0.10", "");
        Assert.Equal("192.168.0.10|", dela);
        Assert.True(Rede.DnsValido(dela) && Rede.DnsValido("0") && Rede.DnsValido("3") && Rede.DnsValido("|fd00::1"));
        Assert.All(new[] { "4", "a", "1.1.1.1", "x|y", "1.1.1.1|2|3" }, v => Assert.False(Rede.DnsValido(v)));
    }
    [Fact] public void VeAPlacaDeRede() => Dizer($"{Rede.Ver()} moderação={Rede.LerOpcao("*InterruptModeration")} economia={Rede.LerOpcao("*EEE") ?? "não tem"} dns={Rede.LerDns()} janela={Rede.LerJanela()}");

    // ---------- ganhos grandes: cada regra dispara com o problema e some sem ele ----------
    static readonly Fatos PcBom = new(new(new("CPU", 6, 12), [new("NVIDIA GeForce RTX 4060", "1"), new("AMD Radeon(TM) Graphics", "1")], new([new("A", 8, 5600, 5600), new("B", 8, 5600, 5600)], 2, "DDR5"), new("X", "Y"), [new("SSD", 1000, "SSD NVMe")], false, null, true),
        [new("Tela", 1920, 1080, 144, 144, true, "NVIDIA GeForce RTX 4060")], new(8192, 8188, 8, 8, 4, 4), new("Realtek", false, 1000, "1", new(2026, 1, 1), "192.168.0.1"), [new("mouse", "Mouse", 1)], [], 15.3, 0.5, new("C:", 500, 1000),
        new(2026, 11, 1), false, 4, false, false, new(2026, 12, 25));
    static Programa Prog(double gb, double reserva, double cpu) => new("aaaaaaaaaaaa", "Pesado", (long)(gb * (1 << 30)), (long)(reserva * (1 << 30)), cpu, 1, null, "nada", null);
    static string Achados(Fatos f) => string.Join(' ', Ganhos.Avaliar(f).Select(g => $"{g.Id}:{g.Tamanho}"));

    [Fact] public void PcEmOrdemNaoRecebeConselhoInventado() => Assert.Equal("", Achados(PcBom));
    [Fact] public void ConselhosParaPcFraco()
    {
        var fraco = PcBom with { Pc = PcBom.Pc with { Gpus = [new("AMD Radeon(TM) RX Vega 11 Graphics", "1")], Ram = new([new("A", 8, 3200, 3200)], 2, "DDR4") }, Placa = null, Telas = [], RamGb = 5.9, RamUso = 0.7 };
        Assert.Equal("ram-um-pente:grande ram-escondida:medio", Achados(fraco));
        Assert.Equal("ram-pouca:medio ram-um-pente:medio", Achados(PcBom with { Pc = PcBom.Pc with { Ram = new([new("A", 8, 3200, 3200)], 2, "DDR4") }, RamGb = 7.9, RamUso = 0.7 }));
        Assert.Equal("", Achados(PcBom with { Pc = PcBom.Pc with { Ram = new([new("A", 16, 3200, 3200)], 1, "LPDDR5") } }));   // memória soldada: não há segundo encaixe para indicar
        Assert.Equal("video-sem-driver:grande", Achados(PcBom with { SemDriver = "nvidia" }));
        Assert.Equal("bateria:grande", Achados(PcBom with { NaBateria = true }));
        Assert.Equal("reiniciar:medio", Achados(PcBom with { DiasLigado = 9 }));
        Assert.Equal("vbs:grande", Achados(PcBom with { MemoriaProtegida = true, ProtecaoLeve = false }));
        Assert.Equal("vbs:medio", Achados(PcBom with { MemoriaProtegida = true, ProtecaoLeve = null }));
    }
    [Fact] public void ProgramasPesados()
    {
        Assert.Equal("memoria-aaaaaaaaaaaa:grande", Achados(PcBom with { Programas = [Prog(5, 5, 0)] }));
        Assert.Equal("memoria-aaaaaaaaaaaa:medio", Achados(PcBom with { Programas = [Prog(2.5, 3, 0)] }));
        Assert.Equal("reserva-aaaaaaaaaaaa:medio", Achados(PcBom with { Programas = [Prog(0.2, 7.9, 0)] }));   // reservar não é usar
        Assert.Equal("cpu-aaaaaaaaaaaa:grande", Achados(PcBom with { Programas = [Prog(0.2, 0.3, 20)] }));
        Assert.Equal("ram-cheia:grande", Achados(PcBom with { RamUso = 0.9 }));
    }
    [Fact] public void TelaNaPlacaMae()
    {
        InfoTela Na(bool principal) => PcBom.Telas[0] with { Principal = principal, Placa = "AMD Radeon(TM) Graphics" };
        Assert.Equal("tela-placa-mae:grande", Achados(PcBom with { Telas = [Na(true)] }));
        Assert.Equal("tela-placa-mae-Tela:pequeno", Achados(PcBom with { Telas = [PcBom.Telas[0], Na(false)] }));
        Assert.Equal("", Achados(PcBom with { Telas = [Na(true)], Pc = PcBom.Pc with { Gpus = [new("AMD Radeon(TM) Graphics", "1")] } }));   // só existe a integrada: não há o que trocar
    }
    [Fact] public void PecasMalAproveitadas()
    {
        Assert.Equal("barra:medio", Achados(PcBom with { Placa = PcBom.Placa! with { BarraMb = 256 } }));
        Assert.Equal("", Achados(PcBom with { Placa = PcBom.Placa! with { BarraMb = 256 }, Pc = PcBom.Pc with { Gpus = [new("NVIDIA GeForce GTX 1660", "1")] } }));   // essa não aceita
        Assert.Equal("pci:medio", Achados(PcBom with { Placa = PcBom.Placa! with { LinhasPci = 4 } }));
        Assert.Equal("ram-lenta:medio", Achados(PcBom with { Pc = PcBom.Pc with { Ram = new([new("A", 8, 4800, 6000), new("B", 8, 4800, 6000)], 2, "DDR5") } }));
        Assert.Equal("ram-um-pente:medio", Achados(PcBom with { Pc = PcBom.Pc with { Ram = new([new("A", 16, 5600, 5600)], 2, "DDR5") } }));
        Assert.Equal("cabo-lento:grande", Achados(PcBom with { Rede = PcBom.Rede! with { Mbps = 100 } }));
        Assert.Equal("mouse-lento:medio", Achados(PcBom with { Aparelhos = [new("mouse", "Mouse", 8)] }));
        Assert.Equal("disco-cheio:pequeno", Achados(PcBom with { Disco = new("C:", 130, 1000) }));
        Assert.Equal("driver-video:medio", Achados(PcBom with { DriverDeVideo = new(2025, 1, 1) }));
    }
    [Fact] public void AvisaQueOVanguardPodeExigirAProtecao()
    {
        Assert.Contains("Valorant", Ganhos.Avaliar(PcBom with { MemoriaProtegida = true, Vanguard = true }).Single().Texto);
        Assert.Contains("mais exposto", Ganhos.Avaliar(PcBom with { MemoriaProtegida = true }).Single().Texto);
    }
    [Fact] public void TodoLinkDeGanhoExiste() => Assert.All(new[] { "nvidia", "amd", "intel", "realtek" }, l => Assert.StartsWith("https://", Comandos.Links[l]));
    [Theory]
    [InlineData("AMD Radeon(TM) Graphics", true)] [InlineData("Intel(R) UHD Graphics 770", true)] [InlineData("AMD Radeon(TM) Vega 8 Graphics", true)] [InlineData("AMD Radeon 780M Graphics", true)]
    [InlineData("NVIDIA GeForce RTX 4060", false)] [InlineData("AMD Radeon RX 7600", false)] [InlineData("Intel(R) Arc(TM) A750 Graphics", false)]
    public void SabeQualPlacaVemNoProcessador(string nome, bool sim) => Assert.Equal(sim, Ganhos.Integrada(nome));

    // ---------- modo jogo ----------
    [Fact] public void ModoJogoSimuladoNaoTocaEmNadaETerminaSozinho()
    {
        var pasta = System.IO.Directory.CreateTempSubdirectory("tempera-jogo").FullName;
        try
        {
            const string jogo = @"D:\steamapps\common\Jogo\jogo.exe", app = @"D:\Apps\pesado.exe";
            var esc = new EscolhasDeJogo(pasta);
            esc.Escolher(app, "frear"); esc.Escolher(@"C:\Windows\explorer.exe", "fechar");
            var rodando = true; string? foco = app;
            var avisos = new List<EstadoDoJogo>(); var reabertos = 0;
            var m = new ModoJogo(esc, () => true, avisos.Add, _ => reabertos++, _ => rodando, () => foco);
            foco = jogo; m.Olhar(); Assert.Empty(avisos);              // desligado, não faz nada
            esc.Ligar(true); foco = app; m.Olhar(); Assert.Empty(avisos);   // programa comum na frente não é jogo
            foco = jogo; m.Olhar();
            Assert.Equal(("jogo", "pesado", 0), (avisos[0].Jogo, avisos[0].Freados.Single(), avisos[0].Fechados.Length));   // o Explorer é do Windows: fica
            foco = app; m.Olhar(); Assert.Single(avisos);              // Alt+Tab não desliga
            rodando = false; m.Olhar();
            Assert.Null(avisos[1].Jogo); Assert.Equal(0, reabertos);
            Assert.True(new EscolhasDeJogo(pasta).Atual.Automatico && new EscolhasDeJogo(pasta).De(app) == "frear");
        }
        finally { System.IO.Directory.Delete(pasta, true); }
    }
    [Theory]
    [InlineData(@"C:\Windows\System32\dwm.exe", true)] [InlineData(@"C:\Program Files\Riot Vanguard\vgtray.exe", true)] [InlineData(@"D:\SteamLibrary\steamapps\common\Jogoin\jogo.exe", true)] [InlineData(@"C:\Program Files\Apppp.exe", false)]
    public void WindowsAntiCheatEJogosSaoIntocaveis(string caminho, bool sim)
    {
        Assert.Equal(sim, Programas.Protecao(caminho) is not null);
        if (sim) Assert.Equal((0, "incompativel"), (Programas.Frear(caminho, true), Programas.Fechar(caminho, true, false).Estado));
    }
    [Fact] public void FreiaEFechaUmProgramaDeVerdadeAbertoPeloTeste()
    {
        var exe = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"tempera-cobaia-{Environment.ProcessId}.exe");
        System.IO.File.Copy(System.IO.Path.Combine(Environment.SystemDirectory, "PING.EXE"), exe, true);
        using var p = Process.Start(new ProcessStartInfo(exe, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            Assert.Equal(1, Programas.Frear(exe, true)); p.Refresh(); Assert.Equal(ProcessPriorityClass.BelowNormal, p.PriorityClass);
            Assert.Equal(1, Programas.Frear(exe, false)); p.Refresh(); Assert.Equal(ProcessPriorityClass.Normal, p.PriorityClass);
            Assert.Equal("simulado", Programas.Fechar(exe, true, true).Estado); Assert.False(p.HasExited);
            Assert.Equal("feito", Programas.Fechar(exe, true, false).Estado); Assert.True(p.HasExited);
        }
        finally { if (!p.HasExited) p.Kill(); p.WaitForExit(); System.IO.File.Delete(exe); }
    }

    // ---------- FPS ----------
    [Fact] public void ResumoDoMedidorDeFps()
    {
        var q = Enumerable.Range(0, 1000).Select(i => $"jogo.exe,1,0xA,Hardware: Independent Flip,{(i % 100 == 0 ? "20.0" : "5.0")},4.5,{(i % 10 == 0 ? "12.5" : "NA")}");
        var m = Fps.Resumir("Application,ProcessID,SwapChainAddress,PresentMode,MsBetweenPresents,MsGPUBusy,MsAllInputToPhotonLatency\r\n" + string.Join("\r\n", q) + "\r\njogo.exe,1,0xB,Composed: Flip,500.0,1.0,NA\r\n", "Jogo", default)!;
        Assert.Equal((194.2, 50.0, 12.5, 0.87, false, 1000), (Math.Round(m.Fps, 1), Math.Round(m.Baixo, 1), m.Resposta, Math.Round(m.Placa!.Value, 2), m.Compondo, m.Quadros));
        Assert.Null(Fps.Resumir("", "Jogo", default));
        Assert.Null(Fps.Resumir("Application,MsBetweenPresents\njogo.exe,5\n", "Jogo", default));   // um quadro não é medida
    }

    // ---------- tela ----------
    [Fact] public void FrequenciaDasTelas()
    {
        Dizer($"agora {EstadoWindows.LerHz()}, máximo {EstadoWindows.HzMaximos()}");
        Assert.True(EstadoWindows.HzValido(EstadoWindows.LerHz()) && EstadoWindows.HzValido(EstadoWindows.HzMaximos()));
        Assert.All(new[] { "", "1", "1-99999", "99-60", "1-60;calc" }, v => Assert.False(EstadoWindows.HzValido(v)));
    }
}

/// <summary>Usa a internet de verdade; só roda quando pedido, com TEMPERA_REDE=1.</summary>
public class RedeDeVerdade
{
    [Fact] public async Task Mede()
    {
        if (Environment.GetEnvironmentVariable("TEMPERA_REDE") is null) return;
        var t = Stopwatch.StartNew();
        var m = await Rede.Medir(f => TestContext.Current.TestOutputHelper!.WriteLine($"{t.Elapsed.TotalSeconds:0.0}s {f}"), TestContext.Current.CancellationToken);
        TestContext.Current.TestOutputHelper!.WriteLine($"{t.Elapsed.TotalSeconds:0.0}s {System.Text.Json.JsonSerializer.Serialize(m)}");
        Assert.NotNull(m.Desce);
    }
}
