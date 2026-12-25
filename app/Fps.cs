using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Tempera;

/// <param name="Baixo">Média do 1% de quadros mais lentos: é o que se sente como travadinha.</param>
/// <param name="Resposta">Do clique ou tecla até aparecer na tela, em ms, sem contar o tempo do mouse e do monitor.</param>
/// <param name="Placa">Parte do tempo em que a placa de vídeo esteve ocupada (0 a 1).</param>
public record MedidaFps(DateTimeOffset Quando, string Jogo, double Fps, double Baixo, double? Resposta, double? Placa, bool Compondo, int Quadros)
{
    /// <summary>Quanto da força o Windows deixou o processador usar durante a medida (o melhor momento, em %). Abaixo de 90 é calor, energia ou ajuste segurando. Nulo: não informado.</summary>
    public int? Forca { get; init; }
    /// <summary>Os testes que valiam na hora. Nulo: não dava para saber, então a medida não entra na comparação.</summary>
    public string[]? Testes { get; init; }
}

/// <summary>Mede com o PresentMon, da Intel: ele escuta os eventos do próprio Windows e não entra no jogo.</summary>
public static class Fps
{
    public const int Segundos = 30;

    /// <param name="fase">"espera" até um jogo ir para a frente, depois "mede".</param>
    public static async Task<(MedidaFps? Medida, string? Erro)> Medir(Action<string, string?> fase, CancellationToken ct)
    {
        fase("espera", null);
        var limite = Stopwatch.StartNew();
        string? jogo; int id;
        while (true)
        {
            (jogo, id) = Programas.JogoEmFoco();
            if (jogo is not null) break;
            if (limite.Elapsed > TimeSpan.FromMinutes(5)) return (null, "Nenhum jogo ficou na frente em cinco minutos.");
            await Task.Delay(1000, ct);
        }
        fase("mede", Programas.Nome(jogo));
        if (!Environment.IsPrivilegedProcess) return (null, "Precisa abrir o app como administrador.");
        try
        {
            using var medidor = new Embutido("presentmon");
            using var p = Process.Start(new ProcessStartInfo(medidor.Exe, ["--process_id", $"{id}", "--timed", $"{Segundos}", "--terminate_after_timed", "--output_stdout", "--no_console_stats", "--session_name", "TemperaFps", "--stop_existing_session"])
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, WorkingDirectory = Path.GetDirectoryName(medidor.Exe) })!;
            try
            {
                using var fim = CancellationTokenSource.CreateLinkedTokenSource(ct);
                fim.CancelAfter(TimeSpan.FromSeconds(Segundos + 20));
                var forca = Task.Run(() => Forca(fim.Token), CancellationToken.None);
                var csv = await p.StandardOutput.ReadToEndAsync(fim.Token);
                await p.WaitForExitAsync(fim.Token);
                return Resumir(csv, Programas.Nome(jogo), DateTimeOffset.Now) is { } m ? (m with { Forca = await forca }, null) : (null, "O jogo não mostrou quadros suficientes para medir. Deixe-o na frente até terminar.");
            }
            finally { if (!p.HasExited) { p.Kill(); p.WaitForExit(2000); } }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return (null, "O medidor demorou demais."); }
        catch (InvalidDataException) { return (null, "O medidor veio diferente do original, então não abri."); }
    }

    /// <summary>O maior dos limites lidos: só acusa quando o processador ficou segurado a medida inteira.</summary>
    static async Task<int?> Forca(CancellationToken ct)
    {
        int? maior = null;
        for (var i = 0; i < 3; i++)
        {
            try { await Task.Delay(TimeSpan.FromSeconds(Segundos / 5), ct); } catch (OperationCanceledException) { break; }
            if (Hardware.Wmi("SELECT PercentPerformanceLimit FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'").FirstOrDefault()?["PercentPerformanceLimit"] is { } v)
                maior = Math.Max(maior ?? 0, Convert.ToInt32(v));
        }
        return maior;
    }

    /// <summary>Lê o CSV pelo nome das colunas, porque a ordem muda entre versões. "NA" é ausência de medida.</summary>
    internal static MedidaFps? Resumir(string csv, string jogo, DateTimeOffset quando)
    {
        var linhas = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var i = Array.FindIndex(linhas, l => l.StartsWith("Application,"));
        if (i < 0) return null;
        var col = linhas[i].Split(',').Select((n, k) => (n, k)).ToDictionary(c => c.n, c => c.k, StringComparer.OrdinalIgnoreCase);
        int C(params string[] nomes) => nomes.Select(n => col.GetValueOrDefault(n, -1)).FirstOrDefault(k => k >= 0, -1);
        int tempo = C("MsBetweenPresents", "FrameTime"), placa = C("MsGPUBusy", "GPUBusy"), resposta = C("MsAllInputToPhotonLatency", "AllInputToPhotonLatency", "MsClickToPhotonLatency", "ClickToPhotonLatency"), modo = C("PresentMode"), cadeia = C("SwapChainAddress");
        if (tempo < 0) return null;
        static double? V(string[] l, int k) => k >= 0 && k < l.Length && double.TryParse(l[k], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : null;
        // Um jogo pode ter mais de uma janela desenhando; vale a que desenhou mais.
        var quadros = linhas[(i + 1)..].Select(l => l.Split(',')).Where(l => V(l, tempo) > 0).GroupBy(l => cadeia < 0 ? "" : l[cadeia]).MaxBy(g => g.Count())?.ToArray();
        if (quadros is not { Length: >= 100 }) return null;
        var t = quadros.Select(l => V(l, tempo)!.Value).ToArray();
        var piores = t.OrderDescending().Take(Math.Max(1, t.Length / 100)).Average();
        double? Media(int k) => quadros.Select(l => V(l, k)).OfType<double>().ToArray() is { Length: > 9 } v ? v.Average() : null;
        return new(quando, jogo, 1000 / t.Average(), 1000 / piores, Media(resposta), Media(placa) is { } g ? Math.Min(1, g / t.Average()) : null,
            modo >= 0 && quadros.Count(l => l[modo].StartsWith("Composed")) > quadros.Length / 2, t.Length);
    }

    // ---------- histórico, para comparar antes e depois ----------
    static string Arquivo => Path.Combine(Preferencias.PastaPadrao, "fps.json");
    public static MedidaFps[] Historico()
    {
        try { return JsonSerializer.Deserialize<MedidaFps[]>(File.ReadAllText(Arquivo)) ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }
    public static void Guardar(MedidaFps m) => Disco.Gravar(Arquivo, f => JsonSerializer.Serialize(f, (MedidaFps[])[m, .. Historico().Take(59)]));
}
