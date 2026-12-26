using System.IO;
using System.Runtime.InteropServices;

namespace Tempera;

/// <param name="Pct">No manual, a velocidade pedida à ventoinha; no automático, a que ela está usando.</param>
public record Rodando(int Pct, int? Rpm, float? Temp);
/// <summary>Uma ventoinha que dá para comandar e devolver. Separado para o teste trocar por uma de mentira.</summary>
public record Giro(string Id, string Nome, int Min, Func<Rodando> Ler, Action<int> Girar, Action Soltar);
/// <param name="Pedido">O que a pessoa escolheu, ou nulo no automático.</param>
public record VentoVisto(string Id, string Nome, int Min, int Pct, int? Rpm, int? Temp, int? Pedido);

/// <summary>
/// Velocidade das ventoinhas. No manual ninguém mais cuida do calor, então o app cuida: olha a temperatura a cada 2 segundos,
/// acelera sozinho quando esquenta e devolve tudo ao automático se algo falhar ou quando ele fecha.
/// </summary>
public sealed class Ventoinhas(Func<Giro[]> achar, string pasta, Action<string> avisar) : IDisposable
{
    const int Morno = 70, Quente = 88;   // graus: até um vale o que a pessoa pediu, no outro a ventoinha vai a 100%

    readonly Lock _vez = new();
    readonly Dictionary<string, (Giro Giro, int Pedido)> _manuais = [];
    // Escrito ANTES de mexer: se o app for morto à força, a próxima abertura devolve o que ficou preso.
    readonly string _marca = Path.Combine(pasta, "ventoinhas-manual");
    Timer? _guarda;

    /// <summary>Nunca menos do que a pessoa pediu; do morno ao quente, sobe em linha reta até 100%.</summary>
    internal static int Alvo(int pedido, float temp) => temp <= Morno ? pedido : (int)Math.Round(pedido + (100 - pedido) * Math.Min(1, (temp - Morno) / (Quente - Morno)));

    public VentoVisto[] Ver()
    {
        lock (_vez)
        {
            var l = new List<VentoVisto>();
            foreach (var g in achar())
                try { var r = g.Ler(); l.Add(new(g.Id, g.Nome, g.Min, r.Pct, r.Rpm, r.Temp is { } t ? (int)Math.Round(t) : null, _manuais.TryGetValue(g.Id, out var m) ? m.Pedido : null)); }
                catch (Exception e) when (Motor.DoSistema(e)) { }   // parou de responder: some da lista
            return [.. l];
        }
    }

    /// <param name="pct">0 devolve ao automático.</param>
    public Resultado Girar(string id, int pct, bool simulacao)
    {
        lock (_vez)
        {
            if (achar().FirstOrDefault(x => x.Id == id) is not { } g) return new(id, "Ventoinha", "falhou", null, null, "Essa ventoinha parou de responder.");
            Resultado Fim(string estado, string msg) => new(id, g.Nome, estado, null, null, msg);
            if (simulacao) return Fim("simulado", "Simulação: a ventoinha não foi tocada.");
            if (pct == 0) return Soltar(g) ? Fim("feito", "No automático.") : Fim("falhou", Presa(g));
            if (PrecisaDeAdmin && !Environment.IsPrivilegedProcess) return Fim("incompativel", "Para mexer na ventoinha, abra o app como administrador.");
            try
            {
                pct = Math.Clamp(pct, g.Min, 100);
                if (g.Ler().Temp is not { } temp) return Fim("incompativel", "Sem saber a temperatura, o app não mexe na ventoinha.");
                _manuais[id] = (g, pct);
                Disco.Gravar(_marca, f => f.Write(System.Text.Encoding.UTF8.GetBytes(string.Join(',', _manuais.Keys))));
                var alvo = Alvo(pct, temp);
                g.Girar(alvo);
                for (var i = 0; Math.Abs(g.Ler().Pct - alvo) > 3; i++) { if (i == 10) throw new InvalidDataException(); Thread.Sleep(200); }
                _guarda ??= new(_ => Cuidar(), null, 2000, 2000);
                return Fim("feito", "Aplicado e conferido.");
            }
            catch (Exception e) when (Motor.DoSistema(e))
            {
                return Fim("falhou", !Soltar(g) ? Presa(g) : e is UnauthorizedAccessException ? "Para mexer na ventoinha, abra o app como administrador." : "Essa ventoinha não obedeceu. Ela voltou ao automático.");
            }
        }
    }
    internal bool PrecisaDeAdmin { get; init; } = true;   // o teste usa ventoinha de mentira

    /// <summary>O guarda. Também recoloca a velocidade se o PC dormiu e a placa esqueceu.</summary>
    internal void Cuidar()
    {
        if (!_vez.TryEnter()) return;   // a tela está usando agora; daqui a 2 segundos tem outra
        try
        {
            foreach (var (g, pedido) in _manuais.Values.ToArray())
                try
                {
                    var r = g.Ler();
                    var alvo = Alvo(pedido, r.Temp ?? throw new InvalidDataException());
                    if (Math.Abs(r.Pct - alvo) >= 2) g.Girar(alvo);
                }
                // Qualquer falha, e não só as esperadas: ventoinha sem guarda é a única coisa que não pode acontecer aqui.
                catch (Exception) { avisar(Soltar(g) ? $"{g.Nome}: parou de responder, então a ventoinha voltou ao automático." : Presa(g)); }
        }
        finally { _vez.Exit(); }
    }

    static string Presa(Giro g) => $"{g.Nome}: a ventoinha não voltou ao automático e ficou no máximo. Reinicie o PC para ela voltar.";

    bool Soltar(Giro g)
    {
        _manuais.Remove(g.Id);
        for (var i = 0; i < 3; i++)
            try { g.Soltar(); if (_manuais.Count == 0) File.Delete(_marca); return true; }
            catch (Exception) { Thread.Sleep(100); }
        try { g.Girar(100); } catch (Exception) { }   // barulho é melhor que calor
        return false;
    }

    /// <summary>Ao fechar ou cair: tudo volta ao automático.</summary>
    public void SoltarTudo() { lock (_vez) foreach (var (g, _) in _manuais.Values.ToArray()) Soltar(g); }

    /// <summary>Ao abrir: o app foi morto com a ventoinha no manual?</summary>
    /// <returns>Aviso para a pessoa, ou nulo.</returns>
    public string? Retomar()
    {
        lock (_vez)
            try
            {
                if (!File.Exists(_marca)) return null;
                var (presas, quando) = (File.ReadAllText(_marca).Split(','), File.GetLastWriteTimeUtc(_marca));
                foreach (var g in achar().Where(g => presas.Contains(g.Id))) Soltar(g);
                File.Delete(_marca);
                // A placa-mãe só lembra do automático dela enquanto o app está aberto. Depois disso, quem devolve é ela mesma, ao ligar.
                return presas.Any(p => p.StartsWith("mae-")) && quando > DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64)
                    ? "O app fechou de repente com uma ventoinha no manual. Reinicie o PC para ela voltar ao automático." : null;
            }
            catch (Exception e) when (Motor.DoSistema(e)) { return null; }
    }

    public void Dispose() { _guarda?.Dispose(); SoltarTudo(); }
}

/// <summary>A ventoinha da placa NVIDIA, pelas funções oficiais do nvml.h. Todas as da placa andam juntas.</summary>
public static unsafe partial class Placa
{
    public static Giro[] Ventoinhas()
    {
        if (DentroDeOutro) return [];
        try
        {
            return Com<Giro[]>(d => nvmlDeviceGetCount_v2(out var quantas) != 0 || quantas != 1 || nvmlDeviceGetNumFans(d, out var n) != 0 || n == 0 || nvmlDeviceGetMinMaxFanSpeed(d, out var min, out _) != 0
                ? [] : [new("placa-de-video", "Placa de vídeo", Math.Clamp((int)min, 30, 60), LerVento, GirarVento, SoltarVento)]);
        }
        catch (InvalidDataException) { return []; }
    }

    static Rodando LerVento() => Com(d =>
    {
        Ver(nvmlDeviceGetTemperature(d, 0, out var t)); Ver(nvmlDeviceGetFanControlPolicy_v2(d, 0, out var manual));
        Ver(manual == 1 ? nvmlDeviceGetTargetFanSpeed(d, 0, out var pct) : nvmlDeviceGetFanSpeed_v2(d, 0, out pct));
        var r = stackalloc uint[3] { 12 | 1 << 24, 0, 0 };   // nvmlFanSpeedInfo_v1_t: versão, qual ventoinha, giros por minuto
        int? rpm = null;
        try { if (nvmlDeviceGetFanSpeedRPM(d, r) == 0) rpm = (int)r[2]; } catch (EntryPointNotFoundException) { }   // driver um pouco mais antigo
        return new Rodando((int)pct, rpm, t);
    });

    static void GirarVento(int pct) => Com(d => { Ver(nvmlDeviceGetNumFans(d, out var n)); for (var i = 0u; i < n; i++) Ver(nvmlDeviceSetFanSpeed_v2(d, i, (uint)pct)); return 0; });

    static void SoltarVento() => Com(d =>
    {
        Ver(nvmlDeviceGetNumFans(d, out var n));
        for (var i = 0u; i < n; i++)
        {
            Ver(nvmlDeviceSetDefaultFanSpeed_v2(d, i));
            Ver(nvmlDeviceGetFanControlPolicy_v2(d, i, out var manual));
            if (manual != 0) throw new InvalidDataException("A ventoinha não voltou ao automático.");
        }
        return 0;
    });

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetNumFans(nint d, out uint n);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetMinMaxFanSpeed(nint d, out uint min, out uint max);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetFanControlPolicy_v2(nint d, uint qual, out uint manual);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetFanSpeed_v2(nint d, uint qual, out uint pct);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetTargetFanSpeed(nint d, uint qual, out uint pct);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceGetFanSpeedRPM(nint d, uint* info);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceSetFanSpeed_v2(nint d, uint qual, uint pct);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport(Nvml)] private static partial int nvmlDeviceSetDefaultFanSpeed_v2(nint d, uint qual);
}
