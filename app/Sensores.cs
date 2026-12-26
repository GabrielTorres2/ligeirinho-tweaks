using System.IO;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;

namespace Tempera;

// Qualquer valor nulo aparece na interface como "não disponível". Nunca trocar nulo por zero.
public record LeituraCpu(float? Temp, float? Uso, float? Clock, float? Watts);
public record LeituraGpu(string Nome, float? Temp, float? Ponto, float? Uso, float? Clock, float? ClockMem, float? Watts,
    float[] Rpm, float? VramUsadaMb, float? VramTotalMb);
public record LeituraRam(float? UsadaGb, float? TotalGb);
public record LeituraDisco(string Nome, float? Temp, float? UsoAtividade, float? Ocupado);
public record Ventoinha(string Nome, float Rpm);
public record Leitura(long T, LeituraCpu Cpu, LeituraGpu? Gpu, LeituraRam Ram, LeituraDisco[] Discos, Ventoinha[] Ventoinhas);

/// <summary>Leitura dos sensores. A única escrita é a velocidade de uma ventoinha, quando a pessoa pede.</summary>
public sealed class Sensores : IDisposable
{
    readonly Computer _pc = new()
    {
        IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsMotherboardEnabled = true, IsStorageEnabled = true,
    };
    readonly Lock _trava = new();
    DateTime _proximoDisco;

    public static string? VersaoPawnIo => PawnIo.IsInstalled ? PawnIo.Version.ToString() : null;

    public Sensores() => _pc.Open();

    public Leitura Ler()
    {
        lock (_trava)
        {
            var lerDisco = DateTime.UtcNow >= _proximoDisco;   // SMART é lento: a cada 10 s basta
            if (lerDisco) _proximoDisco = DateTime.UtcNow.AddSeconds(10);
            foreach (var h in _pc.Hardware)
                if (h.HardwareType != HardwareType.Storage || lerDisco) Atualizar(h);
            return Montar(_pc.Hardware);
        }
    }

    static void Atualizar(IHardware h)
    {
        h.Update();
        foreach (var s in h.SubHardware) Atualizar(s);
    }

    static Leitura Montar(IEnumerable<IHardware> tudo)
    {
        var hw = tudo.ToArray();
        var cpu = hw.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        // Placa dedicada na frente da integrada: a que tem mais memória própria.
        var gpu = hw.Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                    .OrderByDescending(h => Val(h, SensorType.SmallData, "GPU Memory Total") ?? 0).FirstOrDefault();
        var ram = hw.FirstOrDefault(h => h.HardwareType == HardwareType.Memory && !h.Name.Contains("Virtual") && Val(h, SensorType.Data, "Memory Used") != null);
        var usada = ram is null ? null : Val(ram, SensorType.Data, "Memory Used");
        var livre = ram is null ? null : Val(ram, SensorType.Data, "Memory Available");

        return new Leitura(
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            new LeituraCpu(
                Temp(cpu, "Core (Tctl/Tdie)", "CPU Package", "Core Max", "Core Average"),
                Val(cpu, SensorType.Load, "CPU Total"),
                Positivo(cpu?.Sensors.Where(s => s.SensorType == SensorType.Clock && s.Name.Contains("Core") && !s.Name.Contains("Effective")).Max(s => s.Value)),
                Positivo(Val(cpu, SensorType.Power, "Package", "CPU Package"))),
            gpu is null ? null : new LeituraGpu(
                gpu.Name,
                Temp(gpu, "GPU Core"), Temp(gpu, "GPU Hot Spot"),
                Val(gpu, SensorType.Load, "GPU Core"),
                Positivo(Val(gpu, SensorType.Clock, "GPU Core")), Positivo(Val(gpu, SensorType.Clock, "GPU Memory")),
                Positivo(Val(gpu, SensorType.Power, "GPU Package", "GPU Core")),
                [.. gpu.Sensors.Where(s => s.SensorType == SensorType.Fan && s.Value != null).Select(s => s.Value!.Value)],
                Val(gpu, SensorType.SmallData, "GPU Memory Used"), Positivo(Val(gpu, SensorType.SmallData, "GPU Memory Total"))),
            new LeituraRam(usada, usada + livre),
            [.. hw.Where(h => h.HardwareType == HardwareType.Storage).Select(h => new LeituraDisco(h.Name,
                Temp(h, "Temperature", "Composite Temperature") ?? Plausivel(h.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Temperature)?.Value),
                Val(h, SensorType.Load, "Total Activity"), Val(h, SensorType.Load, "Used Space")))],
            // Conector vazio também lê 0 RPM; só listamos o que está girando de fato.
            [.. hw.Where(h => h.HardwareType == HardwareType.Motherboard).SelectMany(h => h.SubHardware).SelectMany(h => h.Sensors)
                .Where(s => s.SensorType == SensorType.Fan && s.Value > 0).Select(s => new Ventoinha(s.Name, s.Value!.Value))]);
    }

    // ---------- Ventoinhas ligadas na placa-mãe ----------
    IHardware[] Chips => [.. _pc.Hardware.Where(h => h.HardwareType == HardwareType.Motherboard).SelectMany(h => h.SubHardware)];

    /// <summary>Só os chips em que a biblioteca devolve mesmo o controle à placa-mãe. Nos NCT668x, a versão 0.9.6 deixa a ventoinha presa na última velocidade até reiniciar.</summary>
    internal static bool Devolve(string chip) => !chip.Contains("NCT668") && (chip.StartsWith("Nuvoton") || chip.StartsWith("ITE") || chip.StartsWith("Fintek"));

    /// <summary>Por que não há ventoinha da placa-mãe para comandar: "pawnio", "chip", ou nulo se não é nenhum dos dois.</summary>
    public string? FaltaNaPlacaMae() { lock (_trava) return VersaoPawnIo is null ? "pawnio" : Chips is { Length: > 0 } c && !c.Any(h => Devolve(h.Name)) ? "chip" : null; }

    /// <summary>As que estão girando agora, com a temperatura do processador para cuidar delas. Bomba de água fica de fora: parar ou frear uma pode queimar o processador.</summary>
    public Giro[] DaPlacaMae()
    {
        lock (_trava)
        {
            var cpu = _pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
            var l = new List<Giro>();
            foreach (var (chip, n) in Chips.Select((h, n) => (h, n)).Where(x => Devolve(x.h.Name)))
                foreach (var c in chip.Sensors.Where(s => s is { SensorType: SensorType.Control, Control: not null }))
                {
                    if (chip.Sensors.FirstOrDefault(s => s.SensorType == SensorType.Fan && s.Index == c.Index) is not { Value: > 0 } giro) continue;
                    if ((giro.Name + c.Name).Contains("Pump", StringComparison.OrdinalIgnoreCase)) continue;
                    var doCpu = giro.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase);
                    l.Add(new($"mae-{n * 20 + c.Index}", doCpu ? "Processador" : $"Gabinete {l.Count(g => g.Nome.StartsWith("Gabinete")) + 1}", 40,
                        () => { lock (_trava) { chip.Update(); if (cpu is not null) Atualizar(cpu); return new((int)Math.Round(c.Value ?? throw new InvalidDataException()), (int?)giro.Value, Temp(cpu, "Core (Tctl/Tdie)", "CPU Package", "Core Max", "Core Average")); } },
                        pct => { lock (_trava) c.Control!.SetSoftware(pct); },
                        () => { lock (_trava) c.Control!.SetDefault(); }));
                }
            return [.. l];
        }
    }

    static float? Val(IHardware? h, SensorType tipo, params string[] nomes) =>
        nomes.Select(n => h?.Sensors.FirstOrDefault(s => s.SensorType == tipo && s.Name == n)?.Value).FirstOrDefault(v => v is { } x && float.IsFinite(x));

    static float? Temp(IHardware? h, params string[] nomes) => Plausivel(Val(h, SensorType.Temperature, nomes));

    // Sem o driver, alguns sensores devolvem 0. Isso não é medida.
    internal static float? Plausivel(float? t) => t is > 0 and < 130 ? t : null;
    internal static float? Positivo(float? v) => v is > 0 ? v : null;

    /// <summary>Despejo de tudo que a biblioteca enxerga, para diagnóstico.</summary>
    public string Despejar()
    {
        lock (_trava)
        {
            var sb = new System.Text.StringBuilder();
            void Um(IHardware h, string pad)
            {
                Atualizar(h);
                sb.AppendLine($"{pad}[{h.HardwareType}] {h.Name}");
                foreach (var s in h.Sensors) sb.AppendLine($"{pad}  {s.SensorType,-12} {s.Name,-34} {s.Value?.ToString("0.##") ?? "nulo"}");
                foreach (var f in h.SubHardware) Um(f, pad + "    ");
            }
            foreach (var h in _pc.Hardware) Um(h, "");
            return sb.ToString();
        }
    }

    public void Dispose() { lock (_trava) _pc.Close(); }
}
