using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Tempera;

public record InfoRede(string Nome, bool SemFio, int Mbps, string? DriverVersao, DateTime? DriverData, string? Roteador);
public record Demora(double? Ms, double? Oscila, int Perdidos, int Enviados);
public record ServidorDns(string Valor, string Nome, double? Ms, bool Atual);
public record MedidaRede(DateTimeOffset Quando, InfoRede? Placa, Demora Roteador, Demora Internet, double? Desce, double? Sobe, Demora Descendo, Demora Subindo, int UsadoMb, ServidorDns[] Dns);

/// <summary>Mede a conexão quando a pessoa pede, e mexe só na placa de rede que está em uso.</summary>
public static partial class Rede
{
    const string Classe = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}", Redes = @"SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}";
    /// <summary>Endereço usado como "a internet": a rede da Cloudflare, que também serve o teste de velocidade.</summary>
    static readonly IPAddress Fora = IPAddress.Parse("1.1.1.1");

    public static readonly (string Valor, string Nome, string V4, string V6)[] Servidores =
    [
        ("1", "Cloudflare", "1.1.1.1,1.0.0.1", "2606:4700:4700::1111,2606:4700:4700::1001"),
        ("2", "Google", "8.8.8.8,8.8.4.4", "2001:4860:4860::8888,2001:4860:4860::8844"),
        ("3", "Quad9", "9.9.9.9,149.112.112.112", "2620:fe::fe,2620:fe::9"),
    ];

    /// <summary>A placa que leva à internet. VPN e placas criadas por programas não contam. SD é o Wi-Fi de notebook barato; VMBUS é a placa de dentro de uma máquina virtual.</summary>
    static NetworkInterface? Ativa() => NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n =>
        n.OperationalStatus == OperationalStatus.Up && Porta(n) is not null
        && (Registry.GetValue($@"HKEY_LOCAL_MACHINE\{Redes}\{n.Id}\Connection", "PnPInstanceId", null) as string)?.Split('\\')[0] is "PCI" or "USB" or "SD" or "VMBUS");

    static IPAddress? Porta(NetworkInterface n) => n.GetIPProperties().GatewayAddresses.Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));

    static string? ChaveDoDriver(string id)
    {
        using var k = Registry.LocalMachine.OpenSubKey(Classe);
        foreach (var n in k?.GetSubKeyNames() ?? [])
        {
            if (n.Length != 4) continue;   // "Properties" e "Configuration" são fechadas para leitura
            using var f = k!.OpenSubKey(n);
            if (f?.GetValue("NetCfgInstanceId") is string g && g.Equals(id, StringComparison.OrdinalIgnoreCase)) return $@"{Classe}\{n}";
        }
        return null;
    }

    public static InfoRede? Ver()
    {
        if (Ativa() is not { } n) return null;
        using var k = ChaveDoDriver(n.Id) is { } c ? Registry.LocalMachine.OpenSubKey(c) : null;
        return new(n.Description, n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211, (int)(n.Speed / 1_000_000), k?.GetValue("DriverVersion") as string,
            k?.GetValue("DriverDateData") is byte[] { Length: 8 } d && BitConverter.ToInt64(d) is > 0 and var t ? DateTime.FromFileTimeUtc(t) : null, Porta(n)?.ToString());
    }

    // ---------- opções da placa (palavras-chave padronizadas pela Microsoft, com "*") ----------
    /// <summary>Nulo quando a placa em uso não oferece essa opção.</summary>
    public static string? LerOpcao(string nome)
    {
        using var k = Ativa() is { } n && ChaveDoDriver(n.Id) is { } c ? Registry.LocalMachine.OpenSubKey(c) : null;
        return k?.GetValue(nome) as string;
    }

    public static void GravarOpcao(string nome, string v)
    {
        using var k = Ativa() is { } n && ChaveDoDriver(n.Id) is { } c ? Registry.LocalMachine.OpenSubKey(c, true) : null;
        if (k?.GetValue(nome) is not string) throw new InvalidDataException("A placa não oferece essa opção");
        k.SetValue(nome, v, RegistryValueKind.String);
    }

    // ---------- tamanho da janela de recebimento do TCP ----------
    static readonly string[] Janelas = ["disabled", "highlyrestricted", "restricted", "normal", "experimental"];
    public static string LerJanela() => Hardware.Wmi("SELECT AutoTuningLevelLocal FROM MSFT_NetTCPSetting WHERE SettingName='Internet'", @"root\StandardCimv2").FirstOrDefault()?["AutoTuningLevelLocal"]?.ToString() ?? throw new InvalidDataException();
    public static void GravarJanela(string v) => Rodar("netsh.exe", "int", "tcp", "set", "global", "autotuninglevel=" + Janelas[int.Parse(v)]);

    /// <summary>Programa do próprio Windows, caminho fixo, sem passar por interpretador de comandos.</summary>
    internal static string Rodar(string exe, params string[] args)
    {
        using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        var t = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return p.ExitCode == 0 ? t : throw (Environment.IsPrivilegedProcess ? new InvalidDataException($"{exe} devolveu {p.ExitCode}") : new UnauthorizedAccessException());
    }

    // ---------- DNS: "0" automático, "1".."3" conhecidos, ou os endereços que a pessoa já usava ----------
    static string Interfaces(string versao, string id) => $@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\{versao}\Parameters\Interfaces\{id}";
    static string Fixo(string versao, string id) => string.Join(',', ((Registry.GetValue(Interfaces(versao, id), "NameServer", null) as string) ?? "").Split([',', ' '], StringSplitOptions.RemoveEmptyEntries));

    public static string? ImpedimentoDns() => Ativa() is not { } n ? NetworkInterface.GetAllNetworkInterfaces().Any(x => x.OperationalStatus == OperationalStatus.Up && Porta(x) is not null)
            ? "Sua internet passa por uma placa virtual, como a de uma VPN." : "O PC está sem internet agora."
        : new[] { "Tcpip", "Tcpip6" }.Any(v => Registry.GetValue(Interfaces(v, n.Id), "ProfileNameServer", null) is string { Length: > 0 }) ? "O DNS desta rede já foi escolhido nas Configurações do Windows." : null;

    public static string LerDns() => Ativa() is { } n ? Codigo(Fixo("Tcpip", n.Id), Fixo("Tcpip6", n.Id)) : "0";
    internal static string Codigo(string v4, string v6) => v4 + v6 == "" ? "0" : Servidores.FirstOrDefault(s => s.V4 == v4 && s.V6 == v6).Valor ?? $"{v4}|{v6}";
    internal static bool DnsValido(string v) => v.Length == 1 ? v[0] is >= '0' and <= '3' : v.Split('|') is { Length: 2 } p && p.All(l => l.Split(',', StringSplitOptions.RemoveEmptyEntries).All(e => IPAddress.TryParse(e, out _)));

    public static unsafe void GravarDns(string v)
    {
        var n = Ativa() ?? throw new InvalidDataException("sem rede");
        var (v4, v6) = v == "0" ? ("", "") : v.Length == 1 ? Servidores.Where(s => s.Valor == v).Select(s => (s.V4, s.V6)).First() : (v.Split('|')[0], v.Split('|')[1]);
        foreach (var (lista, familia) in new[] { (v4, 0ul), (v6, 1ul) })
            fixed (char* p = lista)
            {
                var d = new DNS_INTERFACE_SETTINGS { Version = 1, Flags = 2 | familia, NameServer = p };   // DNS_SETTING_NAMESERVER e, para o segundo, DNS_SETTING_IPV6
                if (SetInterfaceDnsSettings(Guid.Parse(n.Id), &d) is not 0 and var e) throw new System.ComponentModel.Win32Exception((int)e);
            }
        DnsFlushResolverCache();
    }

    [StructLayout(LayoutKind.Sequential)]
    unsafe struct DNS_INTERFACE_SETTINGS { public uint Version; public ulong Flags; public char* Domain, NameServer, SearchList; public uint RegistrationEnabled, RegisterAdapterName, EnableLLMNR, QueryAdapterName; public char* ProfileNameServer; }
    [LibraryImport("iphlpapi")] private static unsafe partial uint SetInterfaceDnsSettings(Guid g, DNS_INTERFACE_SETTINGS* s);
    [LibraryImport("dnsapi")] private static partial int DnsFlushResolverCache();

    // ---------- medição ----------
    public static async Task<MedidaRede> Medir(Action<string> fase, CancellationToken ct)
    {
        var placa = Ver();
        fase("espera");
        var roteador = placa?.Roteador is { } r ? Pingar(IPAddress.Parse(r), 25, 60, ct) : Task.FromResult(new Demora(null, null, 0, 0));
        var internet = await Pingar(Fora, 25, 60, ct);
        fase("dns");
        var dns = await CompararDns(ct);
        // Conexões separadas de propósito: uma só não enche um link rápido.
        using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = 8, UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(5) }) { DefaultRequestVersion = HttpVersion.Version11, Timeout = Timeout.InfiniteTimeSpan };
        fase("desce");
        var (desce, d1, b1) = await Carregar(ct, (soma, fim) => Baixar(http, soma, fim));
        fase("sobe");
        var (sobe, d2, b2) = await Carregar(ct, (soma, fim) => Mandar(http, soma, fim));
        return new(DateTimeOffset.Now, placa, await roteador, internet, desce, sobe, d1, d2, (int)((b1 + b2) >> 20), dns);
    }

    const double Subida = 2, Duracao = 8;   // segundos: os dois primeiros são aceleração do TCP e não entram na conta
    const long Teto = 600L << 20;           // não gasta mais que isso por sentido, por mais rápida que seja a rede

    static async Task<(double?, Demora, long)> Carregar(CancellationToken ct, Func<Action<int>, CancellationToken, Task> trabalho)
    {
        using var fim = CancellationTokenSource.CreateLinkedTokenSource(ct);
        long total = 0, naLargada = 0;
        var tarefas = Enumerable.Range(0, 6).Select(_ => trabalho(n => { if (Interlocked.Add(ref total, n) > Teto) fim.Cancel(); }, fim.Token)).ToArray();
        var pings = Pingar(Fora, 40, 150, fim.Token, espera: (int)(Subida * 1000));
        var t = Stopwatch.StartNew();
        double largada = 0;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(Subida), fim.Token);
            naLargada = Interlocked.Read(ref total); largada = t.Elapsed.TotalSeconds;
            await Task.Delay(TimeSpan.FromSeconds(Duracao - Subida), fim.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }   // bateu no teto antes do tempo
        var (bytes, seg) = (Interlocked.Read(ref total), t.Elapsed.TotalSeconds);
        fim.Cancel();
        await Task.WhenAll(tarefas);
        var demora = await pings;
        ct.ThrowIfCancellationRequested();
        return (bytes < 100_000 ? null : Velocidade(bytes - naLargada, seg - largada), demora, bytes);
    }

    internal static double Velocidade(long bytes, double segundos) => bytes * 8 / segundos / 1e6;

    static async Task Baixar(HttpClient http, Action<int> soma, CancellationToken ct)
    {
        var buf = new byte[1 << 17];
        try
        {
            while (!ct.IsCancellationRequested)
            {
                using var r = await http.GetAsync("https://speed.cloudflare.com/__down?bytes=50000000", HttpCompletionOption.ResponseHeadersRead, ct);
                if (!r.IsSuccessStatusCode) return;
                await using var s = await r.Content.ReadAsStreamAsync(ct);
                for (int n; (n = await s.ReadAsync(buf, ct)) > 0;) soma(n);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or HttpRequestException or IOException) { }   // sem bytes, a tela mostra "não deu para medir"
    }

    static async Task Mandar(HttpClient http, Action<int> soma, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                using var r = await http.PostAsync("https://speed.cloudflare.com/__up", new Contado(soma), ct);
                if (!r.IsSuccessStatusCode) return;
            }
        }
        catch (Exception e) when (e is OperationCanceledException or HttpRequestException or IOException) { }
    }

    /// <summary>25 MB aleatórios, contados conforme saem. Aleatório para nada no caminho conseguir comprimir.</summary>
    class Contado(Action<int> soma) : HttpContent
    {
        static readonly byte[] Bloco = RandomNumberGenerator.GetBytes(1 << 16);
        protected override Task SerializeToStreamAsync(Stream s, TransportContext? c) => SerializeToStreamAsync(s, c, default);
        protected override async Task SerializeToStreamAsync(Stream s, TransportContext? c, CancellationToken ct)
        {
            for (var i = 0; i < 400; i++) { await s.WriteAsync(Bloco, ct); soma(Bloco.Length); }
        }
        protected override bool TryComputeLength(out long t) { t = 400L << 16; return true; }
    }

    static async Task<Demora> Pingar(IPAddress alvo, int vezes, int intervalo, CancellationToken ct, int espera = 0)
    {
        var tempos = new List<double>(); int enviados = 0;
        try
        {
            if (espera > 0) await Task.Delay(espera, ct);
            using var p = new Ping();
            for (; enviados < vezes; enviados++)
            {
                var t = Stopwatch.GetTimestamp();
                // RoundtripTime só tem milissegundos inteiros; o relógio daqui mostra a fração.
                if ((await p.SendPingAsync(alvo, TimeSpan.FromSeconds(1), cancellationToken: ct)).Status == IPStatus.Success) tempos.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);
                await Task.Delay(intervalo, ct);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or PingException) { }
        return Resumir(tempos, Math.Max(enviados, tempos.Count));
    }

    /// <summary>Mediana, e o quanto uma resposta difere da anterior.</summary>
    internal static Demora Resumir(IReadOnlyList<double> t, int enviados) => new(Mediana(t),
        t.Count < 2 ? null : t.Skip(1).Zip(t, (b, a) => Math.Abs(b - a)).Average(), enviados - t.Count, enviados);
    static double? Mediana(IReadOnlyList<double> t) => t.Count == 0 ? null : t.Order().ElementAt(t.Count / 2);

    static readonly string[] Sites = ["www.google.com", "www.youtube.com", "store.steampowered.com", "discord.com", "www.cloudflare.com", "www.microsoft.com"];

    static async Task<ServidorDns[]> CompararDns(CancellationToken ct)
    {
        var agora = Ativa()?.GetIPProperties().DnsAddresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
        var codigo = LerDns();
        var lista = Servidores.Select(s => (s.Valor, s.Nome, Ip: IPAddress.Parse(s.V4.Split(',')[0]))).ToList();
        if (agora is not null && codigo is not ("1" or "2" or "3")) lista.Insert(0, (codigo, codigo == "0" ? "Automático (seu roteador)" : "O que você escolheu", agora));
        return await Task.WhenAll(lista.Select(async s => new ServidorDns(s.Valor, s.Nome, await TempoDns(s.Ip, ct), s.Valor == codigo)));
    }

    static async Task<double?> TempoDns(IPAddress ip, CancellationToken ct)
    {
        var tempos = new List<double>();
        for (var volta = 0; volta < 3; volta++)
            foreach (var site in Sites)
            {
                using var u = new UdpClient(ip.AddressFamily);
                using var lim = CancellationTokenSource.CreateLinkedTokenSource(ct);
                lim.CancelAfter(1000);
                try
                {
                    u.Connect(ip, 53);   // só aceita resposta deste servidor
                    var id = (ushort)Random.Shared.Next(65536);
                    var t = Stopwatch.GetTimestamp();
                    await u.SendAsync(Pergunta(site, id), lim.Token);
                    var r = (await u.ReceiveAsync(lim.Token)).Buffer;
                    if (r.Length >= 12 && r[0] << 8 == (id & 0xFF00) && r[1] == (id & 0xFF)) tempos.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);
                }
                catch (Exception e) when (e is OperationCanceledException or SocketException) { ct.ThrowIfCancellationRequested(); }
            }
        return tempos.Count >= Sites.Length ? Mediana(tempos) : null;
    }

    /// <summary>Pacote de pergunta do DNS (RFC 1035): cabeçalho de 12 bytes, nome em pedaços, tipo A, classe IN.</summary>
    internal static byte[] Pergunta(string site, ushort id) =>
        [(byte)(id >> 8), (byte)id, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, .. site.Split('.').SelectMany(p => (byte[])[(byte)p.Length, .. Encoding.ASCII.GetBytes(p)]), 0, 0, 1, 0, 1];
}
