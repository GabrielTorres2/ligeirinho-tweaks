using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Runtime.InteropServices;

namespace Tempera;

/// <summary>O que a placa aceita. Ritmos em MHz, energia em miliwatts, do jeito que a NVIDIA informa.</summary>
public record Margem(string Nome, int NucleoMax, int MemoriaMax, int Energia, int EnergiaPadrao, int EnergiaMax, int TempMax);
public record Olhada(int Temp, int Nucleo, int Memoria, ulong Freios, int Uso);
/// <param name="Falha">Por que não passou, em palavras, ou nulo se passou.</param>
public record Prova(double Pontos, int Nucleo, int Memoria, int Temp, string? Falha);
public record Nivel(string Id, int NucleoMax, int MemoriaMax, int SegundosFinais);
/// <summary>O que foi medido antes e depois. Ganhos em porcentagem; nulo quando a diferença cabe na variação normal.</summary>
public record Achado(string Valor, int NucleoDe, int NucleoPara, int MemoriaDe, int MemoriaPara, int Temp, double? GanhoNucleo, double? GanhoMemoria);
public record Andamento(string Texto, double Parte, int Temp, int Nucleo, int Memoria);

/// <summary>Tudo que encosta na placa. Separado para o teste trocar por uma placa de mentira.</summary>
public record Bancada
{
    public Func<Margem> Margem { get; init; } = Placa.Margem;
    public Func<string> Ler { get; init; } = Placa.Ler;
    public Action<string> Escrever { get; init; } = Placa.Escrever;
    public Func<Olhada> Olhar { get; init; } = Placa.Olhar;
    /// <summary>memória?, folgado?, segundos → voltas por segundo e se toda conta bateu.</summary>
    public Func<bool, bool, double, (double, bool)> Rodar { get; init; } = Placa.Rodar;
    public Action Fechar { get; init; } = Placa.FecharCarga;
    public Func<DateTimeOffset, bool> Travou { get; init; } = Placa.Travou;
    public Action<int> Esperar { get; init; } = Thread.Sleep;
    public Func<bool> Notebook { get; init; } = Hardware.EhNotebook;
    public Func<bool> NaTomada { get; init; } = Placa.NaTomada;
    public Func<bool> Admin { get; init; } = () => Environment.IsPrivilegedProcess;
}

/// <summary>
/// Overclock da placa de vídeo pela interface oficial da NVIDIA (NVML). Sobe aos poucos, confere cada degrau sob carga,
/// recua uma margem e termina com uma prova longa. Nunca mexe em tensão, ventoinha ou proteção de temperatura.
/// </summary>
public class Overclock(Motor motor, Diario diario, string pasta, Bancada? bancada = null)
{
    public const string Id = "placa-oc";
    public static readonly Nivel[] Niveis = [new("forte", 150, 1000, 120), new("insano", 300, 3000, 300)];
    const int PassoNucleo = 30, PassoMemoria = 200;

    readonly Bancada _b = bancada ?? new();
    readonly Lock _vez = new();
    // Escrito ANTES de mexer: se o PC travar no meio, a próxima abertura sabe e volta ao de fábrica.
    readonly string _marca = Path.Combine(pasta, "overclock-testando"), _ligado = Path.Combine(pasta, "overclock-ligado"), _guardado = Path.Combine(pasta, "overclock-aprovado");
    string? _original;   // para onde voltar enquanto a busca está rodando
    static string? _aprovado;   // o único valor que o motor aceita aplicar, além do de fábrica

    // ---------- O ajuste, igual a qualquer outro: diário, conferência e Desfazer ----------
    public static Ajuste? Achar(string alvo) => Achar(alvo, new());
    internal static Ajuste? Achar(string alvo, Bancada b) => alvo != Id ? null : new Ajuste(Id, "Overclock", "Overclock da placa de vídeo", "A placa trabalha acima do ritmo de fábrica.", b.Ler, b.Escrever)
    {
        Risco = "Gasta mais energia e esquenta mais. Se travar, o app volta ao normal.",
        Opcoes = () => _aprovado is { } v ? [new(v, Rotulo(v))] : [],
        Outro = Rotulo,
        Aceita = v => Partes(v) is not null,
    };

    internal static (int Nucleo, int Memoria, int Energia)? Partes(string v) =>
        v.Split(',') is [var a, var b, var c] && int.TryParse(a, out var n) && int.TryParse(b, out var m) && int.TryParse(c, out var e) && n is >= -1000 and <= 1000 && m is >= -2000 and <= 6000 && e is >= 0 and <= 1_000_000 ? (n, m, e) : null;
    static string Rotulo(string v) => Partes(v) is not var (n, m, _) ? "Personalizado" : n == 0 && m == 0 ? "De fábrica" : $"Núcleo {n:+0;-0;0} MHz, memória {m:+0;-0;0}";
    static string Valor(int n, int m, int e) => $"{n},{m},{e}";

    /// <summary>Motivo para não mexer, ou nulo se dá.</summary>
    public string? Impedimento()
    {
        try
        {
            _b.Margem();
            return !_b.Admin() ? "Para mexer na placa, abra o app como administrador." : _b.Notebook() && !_b.NaTomada() ? "Ligue o notebook na tomada primeiro." : null;
        }
        catch (InvalidDataException e) { return e.Message; }
        catch (Exception e) when (Motor.DoSistema(e)) { return "A placa não respondeu. Reinicie o PC e tente de novo."; }
    }

    /// <summary>O ponto que já passou em todas as provas nesta placa: é ele que o botão Ativar liga, sem testar de novo. Nulo se falta testar.</summary>
    // ponytail: compara só o modelo da placa. Trocar por outra igual passaria; se isso virar problema, guardar o número de série (nvmlDeviceGetUUID).
    public string? Aprovado()
    {
        try
        {
            if (!File.Exists(_guardado) || File.ReadAllText(_guardado).Split('|') is not [var nome, var v] || Partes(v) is not var (n, m, e)) return null;
            var margem = _b.Margem();   // o arquivo fica na pasta do usuário: nada acima do que o próprio teste poderia achar
            return nome == margem.Nome && n >= 0 && m >= 0 && n + m > 0 && n <= Niveis.Max(x => x.NucleoMax) && m <= Niveis.Max(x => x.MemoriaMax) && e == margem.EnergiaMax ? v : null;
        }
        catch (Exception e) when (Motor.DoSistema(e)) { return null; }
    }
    public string? RotuloAprovado() => Aprovado() is { } v ? Rotulo(v) : null;
    void Guardar(string valor) => Disco.Gravar(_guardado, f => f.Write(System.Text.Encoding.UTF8.GetBytes($"{_b.Margem().Nome}|{valor}")));

    /// <summary>Liga na hora o ponto já aprovado. Desligar é o Desfazer de sempre.</summary>
    public Resultado Ligar(bool simulacao)
    {
        const string nome = "Overclock da placa de vídeo";
        if (Impedimento() is { } motivo) return new(Id, nome, "incompativel", null, null, motivo);
        if (Aprovado() is not { } valor) return new(Id, nome, "falhou", null, null, "Falta testar a placa primeiro.");
        _aprovado = valor;
        var r = motor.Aplicar(Id, valor, simulacao);
        if (r.Estado == "feito") Disco.Gravar(_ligado, _ => { });
        return r;
    }

    /// <summary>Procura o melhor ponto que passa em todas as provas e deixa ligado. Qualquer saída sem sucesso devolve a placa como estava.</summary>
    public (Resultado Resultado, Achado? Achado) Buscar(string nivel, Action<Andamento> avisar, CancellationToken ct)
    {
        const string nome = "Overclock da placa de vídeo";
        (Resultado, Achado?) Fim(string estado, string msg) => (new(Id, nome, estado, null, null, msg), null);
        if (Impedimento() is { } motivo) return Fim("incompativel", motivo);
        var margem = _b.Margem();
        var n = Niveis.First(x => x.Id == nivel);
        var divide = _b.Notebook() ? 2 : 1;   // notebook tem menos folga de calor e de energia
        int nucleoMax = Math.Min(n.NucleoMax / divide, margem.NucleoMax), memoriaMax = Math.Min(n.MemoriaMax / divide, margem.MemoriaMax);
        if (_b.Olhar().Uso > 35) { _b.Esperar(2000); if (_b.Olhar().Uso > 35) return Fim("falhou", "A placa está ocupada agora. Feche o jogo e os programas pesados e tente de novo."); }

        var total = 45.0 + nucleoMax / PassoNucleo * 8 + memoriaMax / PassoMemoria * 8 + n.SegundosFinais + 30; var gasto = 0.0;
        var texto = "Medindo a placa como veio de fábrica"; Achado? achado = null; string? desistiu = null;
        Prova Provar(bool memoria, bool folgado, int segundos)
        {
            var inicio = DateTimeOffset.Now; var pontos = new List<double>(); var o = _b.Olhar(); var quente = 0; string? falha = null; List<int> nucleos = [];
            try
            {
                while (falha is null && pontos.Count < segundos * 2)
                {
                    ct.ThrowIfCancellationRequested();
                    var (p, certo) = _b.Rodar(memoria, folgado, 0.5);
                    pontos.Add(p); o = _b.Olhar(); nucleos.Add(o.Nucleo); quente = Math.Max(quente, o.Temp); gasto += 0.5;
                    avisar(new(texto, Math.Min(0.98, gasto / total), o.Temp, o.Nucleo, o.Memoria));
                    if (!certo) falha = "A placa errou uma conta.";
                    else if (o.Temp >= margem.TempMax - 5 || (o.Freios & 0x60) != 0) falha = Quente;   // freio de temperatura do driver ou da própria placa
                }
                if (falha is null && _b.Travou(inicio)) falha = "O Windows registrou um erro da placa.";
            }
            catch (DriverCaiu e) { falha = e.Message; _b.Fechar(); _b.Esperar(5000); }   // o Windows leva alguns segundos para levantar o driver
            return new(Folego(pontos), (int)Meio([.. nucleos.Select(x => (double)x)]), o.Memoria, quente, falha);
        }

        lock (_vez)
        {
            _original = _b.Ler();
            Disco.Gravar(_marca, _ => { });
        }
        try
        {
            var energia = margem.EnergiaMax;
            // Um degrauzinho de ida e volta: se a placa não deixa mexer, a pessoa sabe agora e não depois de um minuto.
            Escrever(15, 0, margem.EnergiaPadrao); Escrever(0, 0, margem.EnergiaPadrao);
            Provar(false, false, 12);   // aquece: placa fria corre mais e enganaria a comparação
            Prova[] bn = [Provar(false, false, 5), Provar(false, false, 5), Provar(false, false, 5)], bm = [Provar(true, false, 5), Provar(true, false, 5), Provar(true, false, 5)];
            if (bn.Concat(bm).FirstOrDefault(p => p.Falha is not null) is { } ruim)
                return Fim("falhou", ruim.Falha == Quente ? "A placa já esquenta demais sem overclock. Limpe a poeira e melhore a ventilação antes." : "A placa já falha na velocidade de fábrica. Overclock só pioraria.");

            int nuc = 0, mem = 0;
            for (var alvo = PassoNucleo; alvo <= nucleoMax; alvo += PassoNucleo)
            {
                texto = $"Núcleo: testando +{alvo} MHz";
                Escrever(alvo, 0, energia);
                if (Provar(false, alvo / PassoNucleo % 2 == 0, 8).Falha is not null) { nuc = Math.Max(0, nuc - PassoNucleo); break; }   // não fica na beirada
                nuc = alvo;
            }
            var melhor = Meio([.. bm.Select(p => p.Pontos)]);
            for (var alvo = PassoMemoria; alvo <= memoriaMax; alvo += PassoMemoria)
            {
                texto = $"Memória: testando +{alvo}";
                Escrever(nuc, alvo, energia);
                var p = Provar(true, false, 8);
                if (p.Falha is null && p.Pontos < melhor * 0.985) p = Provar(true, false, 8);   // só vale como lentidão se repetir
                // A memória corrige os próprios erros gastando tempo: antes de travar, ela fica mais lenta.
                if (p.Falha is not null || p.Pontos < melhor * 0.985) { mem = Math.Max(0, mem - PassoMemoria); break; }
                (mem, melhor) = (alvo, Math.Max(melhor, p.Pontos));
            }

            for (var tentativa = 0; ; tentativa++)
            {
                if (nuc == 0 && mem == 0) { desistiu = "Esta placa não aguentou nenhum degrau com folga. Ela já sai de fábrica no limite."; break; }
                texto = "Prova final, com tudo junto";
                gasto = Math.Max(gasto, total - n.SegundosFinais - 30);
                Escrever(nuc, mem, energia);
                string? falha = null;
                for (var s = 0; s < n.SegundosFinais && falha is null; s += 20) falha = Provar(false, false, 8).Falha ?? Provar(true, false, 7).Falha ?? Provar(false, true, 5).Falha;
                if (falha is null) break;
                if (tentativa == 3) { desistiu = "Nenhum ponto passou na prova final."; break; }
                (nuc, mem) = (Math.Max(0, nuc - PassoNucleo), Math.Max(0, mem - PassoMemoria));
            }
            if (desistiu is null)
            {
                texto = "Medindo o resultado";
                Prova[] fn = [Provar(false, false, 5), Provar(false, false, 5), Provar(false, false, 5)], fm = [Provar(true, false, 5), Provar(true, false, 5), Provar(true, false, 5)];
                if (fn.Concat(fm).Any(p => p.Falha is not null)) desistiu = "A placa falhou na última medida.";
                else
                {
                    achado = new(Valor(nuc, mem, energia), Ritmo(bn, p => p.Nucleo), Ritmo(fn, p => p.Nucleo), Ritmo(bm, p => p.Memoria), Ritmo(fm, p => p.Memoria), fn.Concat(fm).Max(p => p.Temp), Ganho(bn, fn), Ganho(bm, fm));
                    if (achado is { GanhoNucleo: null, GanhoMemoria: null }) desistiu = "Passou nas provas, mas sem ganho real. Não vale o calor a mais.";
                }
            }
        }
        catch (OperationCanceledException) { return Fim("igual", "Teste cancelado. A placa voltou ao que era."); }
        catch (Exception e) when (Motor.DoSistema(e)) { return Fim("falhou", e is InvalidDataException or DriverCaiu ? $"{e.Message} Ela voltou ao que era." : Motor.Explicar(e)); }
        finally { Abortar(); _b.Fechar(); }

        if (desistiu is not null || achado is null) return Fim("igual", desistiu ?? "Nada mudou.");
        _aprovado = achado.Valor;
        var r = motor.Aplicar(Id, achado.Valor, false);
        if (r.Estado == "feito") Disco.Gravar(_ligado, _ => { });
        if (r.Estado is "feito" or "igual") Guardar(achado.Valor);
        return (r, r.Estado is "feito" or "igual" ? achado : null);
    }
    const string Quente = "A placa esquentou demais.";

    /// <summary>Solta a placa e devolve o que estava. Chamado no fim da busca e também se o app fechar ou cair no meio dela.</summary>
    public void Abortar()
    {
        lock (_vez)
        {
            if (_original is not { } volta) return;
            _original = null;
            try { _b.Escrever(volta); File.Delete(_marca); }
            catch (Exception e) when (Motor.DoSistema(e)) { }   // a marca fica: a próxima abertura tenta de novo
        }
    }

    void Escrever(int n, int m, int e)
    {
        lock (_vez)
        {
            if (_original is null) throw new OperationCanceledException();   // o app está fechando
            var v = Valor(n, m, e);
            _b.Escrever(v);
            if (_b.Ler() != v) throw new InvalidDataException("A placa não aceitou a mudança.");
        }
    }

    /// <summary>Ao abrir o app. O driver esquece o overclock quando o PC desliga; aqui ele volta, se nada deu errado desde a última vez.</summary>
    /// <returns>Aviso para a pessoa, ou nulo.</returns>
    public string? Retomar()
    {
        try
        {
            if (File.Exists(_marca))
            {
                var m = _b.Margem();
                _b.Escrever(Valor(0, 0, m.EnergiaPadrao));
                File.Delete(_marca); File.Delete(_guardado);
                if (diario.Ativa(Id) is { } antiga) motor.Desfazer(antiga.Id);
                return "O último teste de overclock parou no meio. A placa voltou ao padrão de fábrica.";
            }
            if (diario.Ativa(Id) is not { Depois: { } valor } ativa) return null;
            var desde = File.Exists(_ligado) ? File.GetLastWriteTimeUtc(_ligado) : ativa.Quando.UtcDateTime;
            if (ativa.Situacao == Situacao.Pendente || Partes(valor) is null || _b.Travou(desde))
            {
                motor.Desfazer(ativa.Id); File.Delete(_guardado);   // deu problema: para ligar de novo, só passando nas provas outra vez
                return "O PC desligou de repente ou o vídeo travou desde a última vez. Por segurança, tirei o overclock.";
            }
            _aprovado = valor;
            if (!File.Exists(_guardado)) Guardar(valor);   // quem ligou na versão 1.1, antes de o botão Ativar existir
            if (_b.Notebook() && !_b.NaTomada() || _b.Ler() == valor) return null;
            _b.Escrever(valor);
            if (_b.Ler() != valor) return "A placa não aceitou o overclock guardado. Ela está no padrão de fábrica.";
            Disco.Gravar(_ligado, _ => { });
            return null;
        }
        catch (Exception e) when (Motor.DoSistema(e)) { return null; }   // sem a placa ou sem permissão, não há o que retomar
    }

    /// <summary>Uma das melhores leituras, e não a do meio: outro programa usando a placa só tira velocidade, nunca dá. Na RTX 4060 a leitura do meio balançou 4%, esta 1%.</summary>
    static double Folego(List<double> l) => l.Count == 0 ? 0 : l.Order().ElementAt((l.Count - 1) * 9 / 10);
    static double Meio(List<double> l) => l.Count == 0 ? 0 : l.Order().ElementAt(l.Count / 2);
    static int Ritmo(Prova[] p, Func<Prova, int> qual) => (int)Meio([.. p.Select(x => (double)qual(x))]);
    /// <summary>Só vale quando a pior medida de depois ganha da melhor de antes, e por mais de 1%.</summary>
    static double? Ganho(Prova[] antes, Prova[] depois)
    {
        double a = antes.Max(p => p.Pontos), d = depois.Max(p => p.Pontos);
        return depois.Min(p => p.Pontos) > antes.Max(p => p.Pontos) && d / a > 1.01 ? Math.Round((d / a - 1) * 100, 1) : null;
    }
}

/// <summary>A placa de verdade, pela NVML. Funções e estruturas do cabeçalho oficial nvml.h.</summary>
public static unsafe partial class Placa
{
    static Carga? _carga; static (uint, (uint, uint))? _regua;   // a régua é tirada na velocidade de fábrica e vale também depois de o driver cair
    public static (double, bool) Rodar(bool memoria, bool folgado, double segundos)
    {
        var r = (_carga ??= new() { Regua = _regua }).Rodar(memoria, folgado, segundos);
        _regua = _carga.Regua;
        return r;
    }
    public static void FecharCarga() { _carga?.Dispose(); _carga = null; }

    public static Margem Margem() => Com(d =>
    {
        if (DentroDeOutro) throw new InvalidDataException("Este Windows roda dentro de outro. O app só mexe na placa pelo Windows principal.");
        Ver(nvmlDeviceGetCount_v2(out var quantas));
        if (quantas != 1) throw new InvalidDataException("Este PC tem mais de uma placa NVIDIA. O app não mexe nesse caso.");
        var nome = stackalloc byte[96]; Ver(nvmlDeviceGetName(d, nome, 96));
        Ver(nvmlDeviceGetPowerManagementLimitConstraints(d, out _, out var max)); Ver(nvmlDeviceGetPowerManagementDefaultLimit(d, out var padrao)); Ver(nvmlDeviceGetPowerManagementLimit(d, out var agora));
        if (nvmlDeviceGetTemperatureThreshold(d, 3, out var quente) != 0) quente = 88;   // sem resposta da placa: limite prudente
        return new Margem(Marshal.PtrToStringUTF8((nint)nome) ?? "NVIDIA", Desvio(d, 0).Max, Desvio(d, 2).Max, (int)agora, (int)padrao, (int)max, (int)Math.Min(quente, 90));
    });

    /// <summary>A Área Restrita e o Hyper-V enxergam a placa do PC de fora, e a marca de "teste em andamento" some junto com eles.</summary>
    static bool DentroDeOutro => Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName", null) is string pc && pc.Contains("Virtual", StringComparison.OrdinalIgnoreCase);

    public static string Ler() => Com(d => { Ver(nvmlDeviceGetPowerManagementLimit(d, out var e)); return $"{Desvio(d, 0).Agora},{Desvio(d, 2).Agora},{e}"; });

    public static void Escrever(string valor) => Com(d =>
    {
        var (n, m, e) = Overclock.Partes(valor) ?? throw new InvalidDataException(valor);
        Ver(nvmlDeviceGetPowerManagementLimit(d, out var agora));
        if (e != agora) Ver(nvmlDeviceSetPowerManagementLimit(d, (uint)e));   // muita placa de notebook não deixa: só tenta quando precisa
        var o = stackalloc int[6] { VersaoDesvio, 0, 0, 0, 0, 0 };
        foreach (var (tipo, v) in ((int, int)[])[(0, n), (2, m)])
        {
            if (Desvio(d, tipo).Agora == v) continue;
            (o[1], o[3]) = (tipo, v);
            Ver(nvmlDeviceSetClockOffsets(d, o));
        }
        return 0;
    });

    public static Olhada Olhar() => Com(d =>
    {
        nvmlDeviceGetTemperature(d, 0, out var t); nvmlDeviceGetClockInfo(d, 0, out var n); nvmlDeviceGetClockInfo(d, 2, out var m); nvmlDeviceGetCurrentClocksThrottleReasons(d, out var f);
        var uso = stackalloc uint[2]; nvmlDeviceGetUtilizationRates(d, uso);
        return new Olhada((int)t, (int)n, (int)m, f, (int)uso[0]);
    });

    /// <summary>Queda do driver, erro de hardware ou PC que desligou sem avisar, no registro do próprio Windows.</summary>
    public static bool Travou(DateTimeOffset desde)
    {
        const string graves = "(Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41) or (Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting']) or (Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='nvlddmkm'] and Level>0 and Level<3) or (Provider[@Name='Microsoft-Windows-WHEA-Logger'] and Level>0 and Level<3)";
        try
        {
            using var l = new EventLogReader(new EventLogQuery("System", PathType.LogName, $"*[System[({graves}) and TimeCreated[@SystemTime>='{desde.UtcDateTime:yyyy-MM-ddTHH:mm:ss.fffZ}']]]"));
            using var e = l.ReadEvent();
            return e is not null;
        }
        catch (EventLogException) { return false; }
    }

    const int VersaoDesvio = 24 | 1 << 24;   // sizeof(nvmlClockOffset_v1_t) | versão 1
    static (int Agora, int Max) Desvio(nint d, int tipo)
    {
        var o = stackalloc int[6] { VersaoDesvio, tipo, 0, 0, 0, 0 };   // versão, tipo, estado P0, agora, mínimo, máximo
        Ver(nvmlDeviceGetClockOffsets(d, o));
        return (o[3], o[5]);
    }

    static T Com<T>(Func<nint, T> fazer)
    {
        try
        {
            if (nvmlInit_v2() != 0) throw new InvalidDataException("Este PC não tem placa NVIDIA respondendo.");
            try { Ver(nvmlDeviceGetHandleByIndex_v2(0, out var d)); return fazer(d); } finally { nvmlShutdown(); }
        }
        catch (DllNotFoundException) { throw new InvalidDataException("Este PC não tem placa NVIDIA."); }
        catch (EntryPointNotFoundException) { throw new InvalidDataException("O driver da NVIDIA é antigo demais para isso. Atualize e abra o app de novo."); }
    }

    static void Ver(int r)
    {
        if (r == 0) return;
        throw r switch { 4 => new UnauthorizedAccessException(), 3 => new InvalidDataException("Esta placa não deixa o app mudar isso."), 15 or 16 => new DriverCaiu(), _ => new InvalidDataException($"A NVIDIA devolveu o erro {r}.") };
    }

    const string Nvml = "nvml";
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlInit_v2();
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlShutdown();
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetCount_v2(out uint n);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetHandleByIndex_v2(uint i, out nint d);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetName(nint d, byte* nome, uint tam);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetClockOffsets(nint d, int* o);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceSetClockOffsets(nint d, int* o);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetPowerManagementLimit(nint d, out uint mw);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceSetPowerManagementLimit(nint d, uint mw);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetPowerManagementDefaultLimit(nint d, out uint mw);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetPowerManagementLimitConstraints(nint d, out uint min, out uint max);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetTemperature(nint d, int sensor, out uint t);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetTemperatureThreshold(nint d, int qual, out uint t);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetClockInfo(nint d, int tipo, out uint mhz);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetCurrentClocksThrottleReasons(nint d, out ulong motivos);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetUtilizationRates(nint d, uint* uso);

    /// <summary>Notebook na bateria: sem overclock.</summary>
    public static bool NaTomada() { var s = stackalloc byte[12]; return GetSystemPowerStatus(s) == 0 || s[0] != 0; }
    [LibraryImport("kernel32")] private static partial int GetSystemPowerStatus(byte* s);
}
