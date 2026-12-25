using System.IO;
using System.Management;
using Microsoft.Win32;

namespace Tempera;

/// <summary>
/// Programas que rodam escondidos como serviço. Entram os de terceiros que ligam com o PC e quatro do Windows, escolhidos a dedo.
/// O que protege o PC, os jogos, o som e o vídeo nunca aparece.
/// </summary>
public static class Servicos
{
    public record Conhecido(string Nome, string Fala, string? Aviso);
    public static readonly Dictionary<string, Conhecido> DoWindows = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DiagTrack"] = new("DiagTrack", "Envio de dados de uso para a Microsoft", "O Windows funciona igual sem ele."),
        ["SysMain"] = new("SysMain", "Adivinhar o próximo programa (SysMain)", "Em SSD quase não faz falta. Programas grandes podem abrir um instante depois."),
        ["WSearch"] = new("WSearch", "Índice da busca do Windows", "A busca do menu Iniciar fica mais lenta para achar arquivos."),
        ["Spooler"] = new("Spooler", "Fila de impressão", "Só desligue se você não usa impressora."),
    };
    // Atualizadores e luzes: param durante o Modo MAX e voltam no fim.
    internal static readonly string[] DuranteOJogo = [.. DoWindows.Keys, "LGHUBUpdaterService", "SignalRgb.Service", "edgeupdate", "AdobeARMservice", "AdobeUpdateService"];

    static readonly string[] Intocaveis = ["vanguard", "vgc", "easyanticheat", "battleye", "beservice", "faceit", "anticheat", "nvidia", @"\amd\", "advanced micro", "intel", "realtek", "defender", "antivir", "security", "kaspersky", "avast", "avg", "bitdefender", "eset", "norton", "mcafee", "malwarebytes", "voicemeeter", "audio", "gameinput", "gamingservices", "xboxservice"];

    const string Raiz = @"SYSTEM\CurrentControlSet\Services\";

    internal static bool Pode(string nome, string? caminho) => DoWindows.ContainsKey(nome) ||
        caminho is not null && !caminho.Contains(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) && !Intocaveis.Any(x => (nome + " " + caminho).Contains(x, StringComparison.OrdinalIgnoreCase));

    /// <param name="mexidos">Os que o app já passou para "só quando precisar": continuam na lista para poder voltar.</param>
    public static IEnumerable<(string Alvo, string Nome, string Comando)> Entradas(ISet<string> mexidos)
    {
        using var raiz = Registry.LocalMachine.OpenSubKey(Raiz);
        foreach (var n in raiz?.GetSubKeyNames() ?? [])
        {
            using var k = Abrir(n);
            // Tipo 0x10 e 0x20 são programas; o resto é driver. Início 2 = liga com o PC.
            if (k?.GetValue("Type") is not int tipo || (tipo & 0x30) == 0 || (tipo & 0xC0) != 0 || k.GetValue("ImagePath") is not string caminho) continue;
            var alvo = "inicio|HKLM|Servico|" + n;
            if (Pode(n, caminho) && (k.GetValue("Start") is 2 || mexidos.Contains(alvo))) yield return (alvo, DoWindows.TryGetValue(n, out var c) ? c.Fala : n, caminho);
        }
    }

    static RegistryKey? Abrir(string nome) => Registry.LocalMachine.OpenSubKey(Raiz + nome);

    /// <summary>"Manual" em vez de "desativado": se algum programa precisar mesmo do serviço, o Windows ainda consegue abrir.</summary>
    internal static Ajuste? Achar(string alvo, string nome)
    {
        using (var k = Abrir(nome)) if (nome.Contains('\\') || !Pode(nome, k?.GetValue("ImagePath") as string)) return null;
        return new Ajuste(alvo, "Início", DoWindows.TryGetValue(nome, out var c) ? c.Fala : nome, "Roda escondido desde que o PC liga.",
            () => { using var k = Abrir(nome); return k?.GetValue("Start") is int i ? $"{i}" : throw new InvalidDataException(nome); },
            v =>
            {
                Chamar(nome, "ChangeStartMode", v == "2" ? "Automatic" : "Manual");
                if (v == "2") Ligar(nome); else Parar(nome);
            })
        {
            Opcoes = () => [new("2", "Liga com o Windows"), new("3", "Só quando precisar")],
            Aceita = v => v is "2" or "3",
        };
    }

    /// <summary>A lista inteira de uma vez, menos a impressão: quem tem impressora só descobriria na hora de imprimir.</summary>
    public static Resultado[] SoQuandoPrecisar(Motor motor, bool simulacao) =>
        [.. Entradas(new HashSet<string>()).Select(e => e.Alvo).Where(a => !a.EndsWith("|Spooler", StringComparison.OrdinalIgnoreCase)).ToArray().Select(a => motor.Aplicar(a, "3", simulacao))];

    /// <summary>Uma pergunta só: perguntar serviço por serviço levava segundos.</summary>
    public static string[] ParaPausar()
    {
        var vivos = Hardware.Wmi("SELECT Name FROM Win32_Service WHERE State='Running'").Select(o => o["Name"] as string).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. DuranteOJogo.Where(vivos.Contains)];
    }
    public static string Fala(string nome) => DoWindows.TryGetValue(nome, out var c) ? c.Fala : nome;
    public static bool Rodando(string nome) { using var o = Um(nome); return o?["State"] as string == "Running"; }
    public static bool Parar(string nome) => Chamar(nome, "StopService") && Esperar(nome, "Stopped");
    public static bool Ligar(string nome) => Chamar(nome, "StartService") && Esperar(nome, "Running");

    static ManagementObject? Um(string nome)
    {
        using var b = new ManagementObjectSearcher($"SELECT * FROM Win32_Service WHERE Name='{nome.Replace(@"\", @"\\").Replace("'", @"\'")}'");
        return b.Get().Cast<ManagementObject>().FirstOrDefault();
    }

    /// <summary>0 deu certo; 5 e 10 são "já estava parado" e "já estava rodando"; 2 é falta de permissão.</summary>
    static bool Chamar(string nome, string metodo, params object[] p)
    {
        using var o = Um(nome);
        if (o is null) return false;
        return Convert.ToUInt32(o.InvokeMethod(metodo, p)) switch { 0 or 5 or 10 => true, 2 => throw new UnauthorizedAccessException(nome), _ => false };
    }

    static bool Esperar(string nome, string estado)
    {
        for (var i = 0; i < 25; i++) { using (var o = Um(nome)) if (o?["State"] as string == estado) return true; Thread.Sleep(200); }
        return false;
    }

    /// <summary>Se a proteção em tempo real do Windows está ligada. O app só olha: quem liga e desliga é a pessoa, na tela do Windows.</summary>
    public static bool? DefenderLigado()
    {
        try
        {
            using var b = new ManagementObjectSearcher(@"root\Microsoft\Windows\Defender", "SELECT RealTimeProtectionEnabled FROM MSFT_MpComputerStatus");
            return b.Get().Cast<ManagementObject>().FirstOrDefault()?["RealTimeProtectionEnabled"] as bool?;
        }
        catch (Exception e) when (Motor.DoSistema(e)) { return null; }
    }
}
