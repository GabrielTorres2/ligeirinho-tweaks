using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Xunit;

namespace Tempera.Testes;

/// <summary>Usa um Windows de mentira (dicionário), uma chave de registro própria e pastas criadas aqui. Nunca as configurações reais.</summary>
public class MotorTestes : IDisposable
{
    readonly string _pasta = Directory.CreateTempSubdirectory("tempera-teste").FullName;
    readonly string _chave = @"Software\TemperaTeste-" + Guid.NewGuid().ToString("N");
    readonly Dictionary<string, string> _pc = new() { ["a"] = "0", ["b"] = "0", ["c"] = Ajuste.Ausente };
    Action<string, string>? _aoEscrever;

    public void Dispose()
    {
        Directory.Delete(_pasta, true);
        Registry.CurrentUser.DeleteSubKeyTree(_chave, throwOnMissingSubKey: false);
    }

    Ajuste? Achar(string id) => !_pc.ContainsKey(id) ? null : new(id, "Teste", "Ajuste " + id, "", () => _pc[id], v => { _aoEscrever?.Invoke(id, v); _pc[id] = v; })
    {
        Opcoes = () => [new("0", "Desligado"), new("1", "Ligado"), new("2", "Máximo")],
        Normal = v => v == Ajuste.Ausente ? "0" : v,
        Impedimento = () => id == "b" && _pc["b"] == "9" ? "Não serve" : null,
    };
    Motor Motor(out Diario d) => new(d = new Diario(_pasta), Achar);

    [Fact] public void AplicaConfereEAnota()
    {
        var r = Motor(out var d).Aplicar("a", "1", false);
        Assert.Equal(("feito", "Desligado", "Ligado", "1"), (r.Estado, r.Antes, r.Depois, _pc["a"]));
        Assert.Equal(("0", "1", Situacao.Aplicado), (d.Ativa("a")!.Antes, d.Ativa("a")!.Depois, d.Ativa("a")!.Situacao));
    }

    [Fact] public void ProgramaAbertoNaoDeixaDesfazerEExplica()
    {
        var m = Motor(out var d); m.Aplicar("a", "1", false);
        _aoEscrever = (_, _) => throw new EmUso("Feche o jogo primeiro.");
        var r = m.Desfazer(d.Ativa("a")!.Id);
        Assert.Equal(("falhou", "Feche o jogo primeiro."), (r.Estado, r.Mensagem));
        Assert.NotNull(d.Ativa("a"));   // continua no histórico para tentar de novo
    }

    [Fact] public void OriginalJaEstaNoDiscoAntesDeMexer()
    {
        Mudanca? noDisco = null;
        _aoEscrever = (_, _) => noDisco ??= new Diario(_pasta).Ativa("a");
        Motor(out _).Aplicar("a", "1", false);
        Assert.Equal((Situacao.Pendente, "0"), (noDisco!.Situacao, noDisco.Antes));
    }

    [Fact] public void TravamentoNoMeioPodeSerDesfeitoAoReabrir()
    {
        // O PC cai logo depois da escrita: nada depois disso roda.
        _aoEscrever = (id, v) => { _pc[id] = v; throw new NotSupportedException("queda"); };
        Assert.Throws<NotSupportedException>(() => Motor(out _).Aplicar("a", "1", false));
        _aoEscrever = null;
        var motor = Motor(out var reaberto);
        Assert.Equal(Situacao.Pendente, Assert.Single(reaberto.Itens).Situacao);
        Assert.Equal("feito", Assert.Single(motor.DesfazerTudo()).Estado);
        Assert.Equal("0", _pc["a"]);
    }

    [Fact] public void DesfazerTudoVoltaAoOriginalMesmoDepoisDeVariasMudancas()
    {
        var original = new Dictionary<string, string>(_pc);
        var m = Motor(out _);
        foreach (var (id, v) in new[] { ("a", "1"), ("b", "2"), ("a", "2"), ("c", "1"), ("b", "1") }) Assert.Equal("feito", m.Aplicar(id, v, false).Estado);
        var volta = Motor(out var d).DesfazerTudo();   // reabrindo o app
        Assert.All(volta, r => Assert.Equal("feito", r.Estado));
        Assert.Equal(original, _pc);                    // "ausente" volta a ser ausente, não vira zero
        Assert.DoesNotContain(d.Itens, i => i.Ativa);
    }

    [Fact] public void DesfazUmSemMexerNosOutros()
    {
        var m = Motor(out var d);
        m.Aplicar("a", "1", false); m.Aplicar("b", "1", false);
        m.Desfazer(d.Ativa("a")!.Id);
        Assert.Equal(("0", "1"), (_pc["a"], _pc["b"]));
    }

    [Fact] public void SimulacaoNaoEscreveNemAnota()
    {
        _aoEscrever = (_, _) => Assert.Fail("escreveu em simulação");
        Assert.Equal("simulado", Motor(out var d).Aplicar("a", "1", true).Estado);
        Assert.Empty(d.Itens);
        Assert.False(File.Exists(Path.Combine(_pasta, "diario.json")));
    }

    [Fact] public void SeOWindowsIgnoraNaoDizQueDeuCerto()
    {
        var teimoso = new Ajuste("t", "", "Teimoso", "", () => "0", _ => { });
        var d = new Diario(_pasta);
        Assert.Equal("falhou", new Motor(d, _ => teimoso).Aplicar("t", "1", false).Estado);
        Assert.Equal(Situacao.Falhou, Assert.Single(d.Itens).Situacao);
    }

    [Fact] public void FalhaNaSegundaMudancaMantemOOriginalGuardado()
    {
        var m = Motor(out var d);
        m.Aplicar("a", "1", false);
        _aoEscrever = (_, v) => { if (v == "2") throw new UnauthorizedAccessException(); };
        Assert.Equal("falhou", m.Aplicar("a", "2", false).Estado);
        Assert.Equal(("1", "0", "1", Situacao.Aplicado), (_pc["a"], d.Ativa("a")!.Antes, d.Ativa("a")!.Depois, d.Ativa("a")!.Situacao));
    }

    [Fact] public void NaoMexeNoIncompativelNemNoQueJaEstaCerto()
    {
        _pc["b"] = "9";
        var m = Motor(out var d);
        Assert.Equal(("incompativel", "igual", "igual", "falhou"), (m.Aplicar("b", "1", false).Estado, m.Aplicar("a", "0", false).Estado, m.Aplicar("c", "0", false).Estado, m.Aplicar("a", "77", false).Estado));
        Assert.Empty(d.Itens);
    }

    [Fact] public void DiarioAdulteradoNaoEscreveValorEstranho()
    {
        var m = Motor(out var d);
        m.Aplicar("a", "1", false);
        d.Anotar(d.Ativa("a")! with { Antes = "comando estranho" });
        Assert.Equal("falhou", Assert.Single(m.DesfazerTudo()).Estado);
        Assert.Equal("1", _pc["a"]);
    }

    [Theory]
    [InlineData("{ quebrado")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("""[{"id":1}]""")]
    public void DiarioIlegivelEGuardadoNuncaApagado(string conteudo)
    {
        File.WriteAllText(Path.Combine(_pasta, "diario.json"), conteudo);
        Assert.True(new Diario(_pasta).Corrompido);
        Assert.Equal(conteudo, File.ReadAllText(Assert.Single(Directory.GetFiles(_pasta, "diario-ilegivel-*.json"))));
    }

    [Fact] public void RegistroDeVerdadeIdaEVolta()
    {
        var a = Catalogo.Dword("x", "", "X", "", @"HKEY_CURRENT_USER\" + _chave, "Valor", padrao: "0");
        var d = new Diario(_pasta);
        var m = new Motor(d, _ => a);
        Assert.Equal("feito", m.Aplicar("x", "1", false).Estado);
        using (var k = Registry.CurrentUser.OpenSubKey(_chave)) Assert.Equal(1, k!.GetValue("Valor"));
        Assert.Equal("feito", Assert.Single(m.DesfazerTudo()).Estado);
        using (var k = Registry.CurrentUser.OpenSubKey(_chave)) Assert.Empty(k!.GetValueNames());
    }

    [Fact] public void ProgramaDeInicioDesligaEVoltaIgual()
    {
        using var k = Registry.CurrentUser.CreateSubKey(_chave + @"\Run");
        byte[] original = [2, 0, 0, 0, 9, 9, 9, 9, 9, 9, 9, 9];
        k.SetValue("App | estranho", original, RegistryValueKind.Binary);
        var m = new Motor(new Diario(_pasta), alvo => Inicio.Achar(alvo, _chave + @"\"));
        Assert.Equal("feito", m.Aplicar("inicio|HKCU|Run|App | estranho", Inicio.Valor("", false), false).Estado);
        Assert.Equal(3, ((byte[])k.GetValue("App | estranho")!)[0]);
        m.DesfazerTudo();
        Assert.Equal(original, (byte[])k.GetValue("App | estranho")!);
    }

    [Theory]
    [InlineData("inicio|HKCU|Run")]
    [InlineData("inicio|HKCR|Run|x")]
    [InlineData(@"inicio|HKCU|Run\..\Outra|x")]
    [InlineData("outra|HKCU|Run|x")]
    public void AlvoDeInicioForaDoFormatoERecusado(string alvo) => Assert.Null(Inicio.Achar(alvo));

    [Fact] public void SegurancaDoWindowsNaoPodeSerDesligada() => Assert.NotNull(Inicio.Achar("inicio|HKLM|Run|SecurityHealth")!.Impedimento());

    [Fact] public void ImpactoSegueOsLimitesDoWindows()
    {
        static string P(string n, long us, long b, string u = "us") => $"""<Process Name="C:\x\{n}.exe"><DiskUsage Units="bytes">{b}</DiskUsage><CpuUsage Units="{u}">{us}</CpuUsage></Process>""";
        var r = Inicio.LerImpactos($"<StartupData>{P("cpu", 1_000_001, 0)}{P("disco", 0, 4 << 20)}{P("medio", 300_000, 0)}{P("leve", 10, 10)}{P("estranho", 9_999_999, 0, "ms")}</StartupData>");
        Assert.Equal(("alto", "alto", "medio", "baixo", false), (r["cpu.exe"], r["disco.exe"], r["medio.exe"], r["leve.exe"], r.ContainsKey("estranho.exe")));
    }

    [Fact] public void ParDeJogosEmJanelaPreservaOsVizinhos()
    {
        const string lista = "VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;AutoHDREnable=1;";
        Assert.Equal("0", Catalogo.LerPar(lista, "SwapEffectUpgradeEnable"));
        Assert.Equal("VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;AutoHDREnable=1;", Catalogo.TrocarPar(lista, "SwapEffectUpgradeEnable", "1"));
        Assert.Equal("VRROptimizeEnable=0;AutoHDREnable=1;", Catalogo.TrocarPar(lista, "SwapEffectUpgradeEnable", Ajuste.Ausente));
        Assert.Equal("", Catalogo.TrocarPar("SwapEffectUpgradeEnable=1;", "SwapEffectUpgradeEnable", Ajuste.Ausente));
    }

    [Fact] public void TodosOsAjustesReaisSaoLegiveis()   // só leitura
    {
        Assert.Equal(Catalogo.Todos.Length, Catalogo.Todos.Select(a => a.Id).Distinct().Count());
        foreach (var a in Catalogo.Todos.Select(Exame.Ver))
        {
            TestContext.Current.TestOutputHelper!.WriteLine($"{a.Id}: {a.Rotulo} ({a.Valor}) impedimento={a.Impedimento} perfis={string.Join(",", a.Perfis.Values)}");
            Assert.All(a.Perfis.Values, v => Assert.True(v is null || a.Opcoes.Any(o => o.Valor == v)));
        }
    }
}

public class LimpezaTestes : IDisposable
{
    readonly string _base = Directory.CreateTempSubdirectory("tempera-limpeza").FullName;
    readonly string _temp, _fora;
    static readonly TimeSpan Dia = TimeSpan.FromDays(1);

    public LimpezaTestes() { _temp = Directory.CreateDirectory(Path.Combine(_base, "temp")).FullName; _fora = Directory.CreateDirectory(Path.Combine(_base, "documentos")).FullName; }
    readonly List<string> _atalhos = [];
    public void Dispose() { _atalhos.ForEach(Directory.Delete); Directory.Delete(_base, true); }

    static string Criar(string caminho, int criadoHa = 3, int mudadoHa = 3)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllBytes(caminho, new byte[1000]);
        File.SetCreationTimeUtc(caminho, DateTime.UtcNow.AddDays(-criadoHa));
        File.SetLastWriteTimeUtc(caminho, DateTime.UtcNow.AddDays(-mudadoHa));
        return caminho;
    }
    void Atalho(string de, string para)
    {
        _atalhos.Add(de);
        using var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{de}\" \"{para}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!;
        p.WaitForExit();
        Assert.Equal(0, p.ExitCode);
    }

    [Fact] public void ApagaSoOAntigoEContaOsBytesCertos()
    {
        string velho = Criar(Path.Combine(_temp, "a", "velho.tmp")), novo = Criar(Path.Combine(_temp, "novo.tmp"), 0, 0),
            extraido = Criar(Path.Combine(_temp, "extraido-hoje.dll"), criadoHa: 0, mudadoHa: 900), peca = Criar(Path.Combine(_temp, ".net", "App", "nativa.dll")),
            leitura = Criar(Path.Combine(_temp, "protegido.tmp"));
        File.SetAttributes(leitura, FileAttributes.ReadOnly);
        Assert.Equal((2000L, 2, 0), Limpeza.Limpar(_temp, Dia));
        Assert.Equal((false, true, true, true, false), (File.Exists(velho), File.Exists(novo), File.Exists(extraido), File.Exists(peca), File.Exists(leitura)));
    }

    [Fact] public void ArquivoEmUsoFica()
    {
        var a = Criar(Path.Combine(_temp, "aberto.log"));
        using (new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) Assert.Equal((0L, 0, 1), Limpeza.Limpar(_temp, Dia));
        Assert.True(File.Exists(a));
    }

    [Fact] public void NaoSegueAtalhoParaForaDaPasta()
    {
        var documento = Criar(Path.Combine(_fora, "tcc.docx"));
        Atalho(Path.Combine(_temp, "armadilha"), _fora);
        Assert.Equal((0L, 0, 0), Limpeza.Limpar(_temp, Dia));
        Assert.True(File.Exists(documento));
    }

    [Fact] public void NaoLimpaSeAPropriaPastaForAtalho()
    {
        var documento = Criar(Path.Combine(_fora, "tcc.docx"));
        var falsa = Path.Combine(_base, "falsa");
        Atalho(falsa, _fora);
        Assert.Equal((0L, 0, 0), Limpeza.Limpar(falsa, Dia));
        // E também se o atalho estiver um nível acima.
        Criar(Path.Combine(_fora, "sub", "nota.txt"));
        Assert.Equal((0L, 0, 0), Limpeza.Limpar(Path.Combine(falsa, "sub"), Dia));
        Assert.True(File.Exists(documento));
    }

    [Fact] public void SoTemPastasDeCacheETemporarios()
    {
        string[] permitidas = ["Temp", "CrashDumps", "ReportArchive", "ReportQueue", "Cache_Data", "Code Cache", "GPUCache", "cache2", "D3DSCache", "DXCache", "DxCache", "DxcCache", "VkCache", "GLCache", "ShaderCache"];
        foreach (var p in Limpeza.Todas.SelectMany(f => f.Onde().Pastas))
            Assert.Contains(Path.GetFileName(p), permitidas);
    }

    [Theory]
    [InlineData(0, "0 MB")]
    [InlineData(500, "1 KB")]
    [InlineData(5 << 20, "5 MB")]
    [InlineData(3_650_722_201, "3,4 GB")]
    public void TamanhoLegivel(long b, string texto) => Assert.Equal(texto, Limpeza.Tamanho(b));
}
