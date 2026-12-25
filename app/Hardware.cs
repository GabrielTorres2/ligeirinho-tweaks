using System.Management;

namespace Tempera;

public record InfoCpu(string Nome, int? Nucleos, int? Threads);
public record InfoGpu(string Nome, string? Driver);
public record InfoPente(string Slot, int Gb, int? Mhz, int? MhzNominal);
public record InfoRam(InfoPente[] Pentes, int? Slots, string? Tipo);
public record InfoPlaca(string? Fabricante, string? Modelo);
public record InfoDisco(string Nome, int Gb, string? Tipo);
public record InfoPc(InfoCpu? Cpu, InfoGpu[] Gpus, InfoRam Ram, InfoPlaca Placa, InfoDisco[] Discos, bool Notebook, string? PawnIo, bool Admin);

/// <summary>Identificação do hardware via WMI. Só leitura; o que falhar vira nulo e a cena usa o modelo neutro.</summary>
public static class Hardware
{
    public static InfoPc Detectar()
    {
        var cpu = Wmi("SELECT Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor").FirstOrDefault();
        var placa = Wmi("SELECT Manufacturer,Product FROM Win32_BaseBoard").FirstOrDefault();
        var pentes = Wmi("SELECT DeviceLocator,BankLabel,Capacity,Speed,ConfiguredClockSpeed,SMBIOSMemoryType FROM Win32_PhysicalMemory");
        return new InfoPc(
            cpu is null ? null : new InfoCpu(Limpo(cpu["Name"]) ?? "Processador", Num(cpu["NumberOfCores"]), Num(cpu["NumberOfLogicalProcessors"])),
            // Adaptadores virtuais (acesso remoto, máquina virtual) não ficam no barramento PCI.
            [.. Wmi("SELECT Name,DriverVersion,PNPDeviceID FROM Win32_VideoController")
                .Where(g => Limpo(g["PNPDeviceID"])?.StartsWith("PCI") == true)
                .Select(g => new InfoGpu(Limpo(g["Name"]) ?? "Placa de vídeo", Limpo(g["DriverVersion"])))],
            new InfoRam(
                [.. pentes.Select(p => new InfoPente(
                    $"{Limpo(p["BankLabel"])} {Limpo(p["DeviceLocator"])}".Trim(),
                    (int)(Convert.ToUInt64(p["Capacity"] ?? 0UL) >> 30), Num(p["ConfiguredClockSpeed"]), Num(p["Speed"])))],
                Num(Wmi("SELECT MemoryDevices FROM Win32_PhysicalMemoryArray").FirstOrDefault()?["MemoryDevices"]),
                Num(pentes.FirstOrDefault()?["SMBIOSMemoryType"]) switch { 24 => "DDR3", 26 => "DDR4", 34 => "DDR5", 35 => "LPDDR5", 30 => "LPDDR4", _ => null }),
            new InfoPlaca(Limpo(placa?["Manufacturer"]), Limpo(placa?["Product"])),
            [.. Wmi("SELECT FriendlyName,Size,MediaType,BusType FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage")
                .Where(d => Num(d["BusType"]) != 7)   // 7 = USB: não faz parte do PC
                .Select(d => new InfoDisco(Limpo(d["FriendlyName"]) ?? "Disco", (int)(Convert.ToUInt64(d["Size"] ?? 0UL) / 1_000_000_000),
                    (Num(d["MediaType"]), Num(d["BusType"])) switch { (_, 17) => "SSD NVMe", (4, _) => "SSD", (3, _) => "HD", _ => null }))],
            EhNotebook(),
            Sensores.VersaoPawnIo,
            Environment.IsPrivilegedProcess);
    }

    /// <summary>Só vídeo integrado, ou placa com até 2 GB. O Windows informa a memória até 4 GB, o bastante para esta pergunta.</summary>
    public static readonly Lazy<bool> VideoFraco = new(() => Wmi("SELECT Name,AdapterRAM,PNPDeviceID FROM Win32_VideoController").Where(g => (g["PNPDeviceID"] as string)?.StartsWith("PCI") == true).ToArray() is { Length: > 0 } l
        && l.All(g => Ganhos.Integrada(g["Name"] as string ?? "") || Convert.ToUInt32(g["AdapterRAM"] ?? 0u) is > 0 and <= 2147483648));

    /// <summary>O que deixa este PC apertado, em palavras. Vazio = PC com folga.</summary>
    public static readonly Lazy<string[]> Fraco = new(() => PontosFracos(Convert.ToDouble(Wmi("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem").FirstOrDefault()?["TotalPhysicalMemory"] ?? 0) / (1 << 30),
        Environment.ProcessorCount, VideoFraco.Value, [.. Wmi("SELECT MediaType,BusType FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage").Where(d => Num(d["BusType"]) != 7).Select(d => Num(d["MediaType"]) == 3)]));

    internal static string[] PontosFracos(double gb, int threads, bool video, bool[] hds) =>
        [.. gb is > 0 and < 8.5 ? [$"{Math.Ceiling(gb):0} GB de memória"] : Array.Empty<string>(), .. threads <= 4 ? ["processador simples"] : Array.Empty<string>(),
         .. video ? ["placa de vídeo simples"] : Array.Empty<string>(), .. hds.Length > 0 && hds.All(h => h) ? ["disco mecânico"] : Array.Empty<string>()];

    internal static bool EhNotebook()
    {
        var chassi = Wmi("SELECT ChassisTypes FROM Win32_SystemEnclosure").FirstOrDefault()?["ChassisTypes"] as ushort[] ?? [];
        return chassi.Any(c => c is 8 or 9 or 10 or 14 or 30 or 31 or 32);
    }

    internal static List<ManagementBaseObject> Wmi(string consulta, string escopo = @"root\cimv2")
    {
        try
        {
            using var b = new ManagementObjectSearcher(escopo, consulta) { Options = { Timeout = TimeSpan.FromSeconds(8) } };
            using var r = b.Get();
            return [.. r.Cast<ManagementBaseObject>()];
        }
        catch (Exception e) when (e is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { return []; }
    }

    static string? Limpo(object? v) => v?.ToString()?.Trim() is { Length: > 0 } s ? s : null;
    static int? Num(object? v) => v is null ? null : Convert.ToInt32(v) is > 0 and var n ? n : null;
}
