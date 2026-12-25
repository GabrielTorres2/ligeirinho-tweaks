using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Tempera;

/// <summary>Algo grande que segura o PC e que um ajuste do Windows não resolve.</summary>
/// <param name="Tamanho">"grande", "medio" ou "pequeno".</param>
/// <param name="Link">Chave da lista fixa de endereços.</param>
/// <param name="Tela">Tela do app que resolve.</param>
public record Ganho(string Id, string Tamanho, string Titulo, string Texto, string? Link = null, string? Tela = null);

public record Fatos(InfoPc Pc, InfoTela[] Telas, InfoNvidia? Placa, InfoRede? Rede, Periferico[] Aparelhos, Programa[] Programas, double RamGb, double RamUso, DiscoVisto? Disco,
    DateTime? DriverDeVideo, bool SemPaginacao, double PaginacaoGb, bool? MemoriaProtegida, bool Vanguard, DateTime Hoje)
{
    /// <summary>Marca da placa que está sem driver ("nvidia", "amd", "intel" ou vazio), e nulo quando está tudo certo.</summary>
    public string? SemDriver { get; init; }
    /// <summary>O processador tem a peça que deixa a Integridade de Memória leve (MBEC ou GMET). Nulo: o Windows não informou.</summary>
    public bool? ProtecaoLeve { get; init; }
    public double DiasLigado { get; init; }
    public bool NaBateria { get; init; }
}

/// <summary>Procura o que mais pesa no desempenho, do hardware aos programas abertos. Só leitura; cada item traz o número medido.</summary>
public static partial class Ganhos
{
    public static Fatos Colher(Programa[] programas)
    {
        var pc = Hardware.Detectar();
        var so = Hardware.Wmi("SELECT TotalVisibleMemorySize,FreePhysicalMemory,LastBootUpTime FROM Win32_OperatingSystem").FirstOrDefault();
        double total = Convert.ToDouble(so?["TotalVisibleMemorySize"] ?? 0) / (1 << 20), livre = Convert.ToDouble(so?["FreePhysicalMemory"] ?? 0) / (1 << 20);
        var datas = Hardware.Wmi("SELECT Name,DriverDate FROM Win32_VideoController").Where(g => g["Name"] is string n && !Integrada(n) && g["DriverDate"] is string)
            .Select(g => System.Management.ManagementDateTimeConverter.ToDateTime((string)g["DriverDate"])).ToArray();
        var pag = Hardware.Wmi("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem").FirstOrDefault()?["AutomaticManagedPagefile"];
        var arquivos = Hardware.Wmi("SELECT AllocatedBaseSize FROM Win32_PageFileUsage");
        var sistema = EstadoWindows.Ler();
        return new(pc, sistema.Telas, Nvidia.Ligacao(), Tempera.Rede.Ver(), Entrada.Ler(), programas, total, total > 0 ? 1 - livre / total : 0, Exame.DiscoDoSistema(),
            datas.Length > 0 ? datas.Max() : null, pag is false && arquivos.Count == 0, arquivos.Sum(a => Convert.ToDouble(a["AllocatedBaseSize"] ?? 0)) / 1024, sistema.Windows.IntegridadeMemoria,
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\vgk", "Type", null) is not null, DateTime.Today)
        {
            SemDriver = SemDriver(),
            ProtecaoLeve = Hardware.Wmi("SELECT AvailableSecurityProperties FROM Win32_DeviceGuard", @"root\Microsoft\Windows\DeviceGuard").FirstOrDefault()?["AvailableSecurityProperties"] is uint[] tem ? tem.Contains(7u) : null,
            DiasLigado = so?["LastBootUpTime"] is string b ? (DateTime.Now - System.Management.ManagementDateTimeConverter.ToDateTime(b)).TotalDays : 0,
            NaBateria = System.Windows.SystemParameters.PowerLineStatus == System.Windows.PowerLineStatus.Offline,
        };
    }

    /// <summary>display.inf é o driver genérico do Windows: a imagem aparece, mas a placa não acelera nada.</summary>
    static string? SemDriver() => Hardware.Wmi("SELECT InfFilename,PNPDeviceID FROM Win32_VideoController").Where(g => "display.inf".Equals(g["InfFilename"] as string, StringComparison.OrdinalIgnoreCase))
        .Select(g => g["PNPDeviceID"] as string ?? "").FirstOrDefault() is not { } id ? null : id.Contains("VEN_10DE") ? "nvidia" : id.Contains("VEN_1002") ? "amd" : id.Contains("VEN_8086") ? "intel" : "";

    internal static bool Integrada(string nome) => PlacaIntegrada().IsMatch(nome);
    [GeneratedRegex(@"Radeon(\(TM\))? ((RX )?Vega \d+ |R\d )?Graphics$|Intel\(R\) (Arc\(TM\) )?Graphics$|Arc\(TM\) \d{3}[TV]\b|Radeon(\(TM\))? \d{3}M\b|\b(U?HD|Iris)\b.*Graphics", RegexOptions.IgnoreCase)] private static partial Regex PlacaIntegrada();
    [GeneratedRegex(@"RTX [3-9]0\d0")] private static partial Regex AceitaBarra();

    static string Gb(double g) => g.ToString(g >= 10 ? "0" : "0.0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " GB";

    public static Ganho[] Avaliar(Fatos f)
    {
        var l = new List<Ganho>();
        var forte = f.Pc.Gpus.FirstOrDefault(g => !Integrada(g.Nome));
        var video = forte?.Nome.Split(' ')[0].ToUpperInvariant() switch { "NVIDIA" => "nvidia", "AMD" => "amd", "INTEL(R)" or "INTEL" => "intel", _ => null };

        if (f.SemDriver is { } marca) l.Add(new("video-sem-driver", "grande", "A placa de vídeo está sem driver",
            "O Windows está usando um driver genérico, que só mostra a imagem. Nenhum jogo roda direito assim. Instale o driver oficial e reinicie.", marca.Length > 0 ? marca : null));
        if (f.NaBateria) l.Add(new("bateria", "grande", "O notebook está na bateria", "Fora da tomada, ele corta a força do processador e do vídeo para durar mais. Para jogar, ligue o carregador."));

        foreach (var p in f.Programas.Where(p => f.RamGb > 0 && p.Memoria / (double)(1 << 30) is var g && g >= Math.Max(2, f.RamGb * 0.12)))
        {
            var g = p.Memoria / (double)(1 << 30);
            l.Add(new("memoria-" + p.Id, g / f.RamGb >= 0.25 ? "grande" : "medio", $"{p.Nome} está usando {Gb(g)} de memória",
                $"São {g / f.RamGb:P0} dos {Gb(f.RamGb)} que dá para usar. Feche antes de jogar; se precisar dele, fechar e abrir de novo costuma devolver boa parte."));
        }
        // Pedir muito mais do que usa é sinal de vazamento: não rouba a memória toda, mas faz o arquivo de paginação crescer.
        foreach (var p in f.Programas.Where(p => p.Reservada >= 4L << 30 && p.Reservada > 4 * p.Memoria))
            l.Add(new("reserva-" + p.Id, "medio", $"{p.Nome} reservou {Gb(p.Reservada / (double)(1 << 30))} e usa só {Gb(p.Memoria / (double)(1 << 30))}",
                (f.PaginacaoGb >= 8 ? $"O Windows guarda essa sobra no disco, num arquivo que já tem {Gb(f.PaginacaoGb)}. " : "O Windows guarda essa sobra comprimida ou no disco. ") + "Feche esse programa e abra de novo para devolver."));
        foreach (var p in f.Programas.Where(p => p.Cpu >= 5 && p.Protegido is null))
            l.Add(new("cpu-" + p.Id, p.Cpu >= 15 ? "grande" : "medio", $"{p.Nome} ocupa {p.Cpu:0}% do processador", "Esse trabalho disputa com o jogo. Veja na lista abaixo se dá para fechar ou frear."));
        if (f.RamUso > 0.85) l.Add(new("ram-cheia", "grande", $"A memória está {f.RamUso:P0} cheia", "Quando ela acaba, o Windows usa o disco no lugar e o jogo engasga. Feche o que não for usar."));

        var instalada = f.Pc.Ram.Pentes.Sum(p => (double)p.Gb);
        if (instalada > 0 && f.RamGb > 0 && instalada - f.RamGb > Math.Max(1.5, instalada * 0.2))
            l.Add(new("ram-escondida", "medio", $"O Windows só usa {Gb(f.RamGb)} dos {Gb(instalada)} de memória", forte is null
                ? "O vídeo integrado separa uma parte para ele, e a BIOS da placa-mãe deixa escolher quanto. Se você nunca mexeu nisso, pode ser um pente mal encaixado."
                : "Pode ser um pente mal encaixado. Com o PC desligado da tomada, tire e encaixe de novo até ouvir o clique."));
        else if (instalada is > 0 and <= 8 && f.RamUso > 0.6)
            l.Add(new("ram-pouca", instalada <= 4 ? "grande" : "medio", $"O PC tem {Gb(instalada)} de memória, e {f.RamUso:P0} já está em uso", "Sobra pouco para o jogo. Feche o navegador antes de jogar. Se um dia for gastar com o PC, mais memória é das trocas mais baratas."));

        foreach (var t in forte is null ? [] : f.Telas.Where(t => Integrada(t.Placa)))
            l.Add(t.Principal
                ? new("tela-placa-mae", "grande", $"{t.Nome} está ligada na placa-mãe", "A tela principal não está usando a placa de vídeo forte direto. Passe o cabo para uma das saídas dela, que ficam mais embaixo atrás do PC.")
                : new("tela-placa-mae-" + t.Nome, "pequeno", $"{t.Nome} está ligada na placa-mãe", "Para tela de apoio, tudo bem. Se for jogar nela, passe o cabo para a placa de vídeo."));

        if (f.Pc.Ram.Pentes.FirstOrDefault(p => p.Mhz > 0 && p.Mhz < p.MhzNominal - 100) is { } lento)
            l.Add(new("ram-lenta", "medio", "A memória está abaixo da velocidade dela", $"Roda a {lento.Mhz} e foi feita para {lento.MhzNominal}. Quem liga isso é a BIOS da placa-mãe, na opção chamada EXPO ou XMP."));
        if (f.Pc.Ram.Pentes.Length == 1 && f.Pc.Ram.Slots != 1) l.Add(forte is null && f.Pc.Gpus.Length > 0
            ? new("ram-um-pente", "grande", "O PC tem um pente de memória só", "Seu vídeo é integrado e usa essa mesma memória. Num teste do site Tom's Hardware com um Ryzen 5 2400G, o segundo pente levou a média de 34 para 58 FPS. É a troca que mais rende neste PC.")
            : new("ram-um-pente", "medio", "O PC tem um pente de memória só", "Com dois pentes iguais, a memória trabalha em dupla. Em alguns jogos isso ajuda, em outros quase não muda."));
        if (f.Placa is { } n)
        {
            if (forte is not null && AceitaBarra().IsMatch(forte.Nome) && n.BarraMb < n.VramMb / 2)
                l.Add(new("barra", "medio", "O Resizable BAR está desligado", "Com ele, o processador alcança a memória inteira da placa de vídeo. A NVIDIA mediu até 12% a mais em alguns jogos. A opção fica na BIOS da placa-mãe."));
            if (n.LinhasPci < n.LinhasPciMax) l.Add(new("pci", "medio", "A placa de vídeo está com a ligação pela metade", $"Usa {n.LinhasPci} de {n.LinhasPciMax} vias. Veja se ela está no encaixe mais perto do processador e bem firme."));
        }
        if (f.MemoriaProtegida == true) l.Add(new("vbs", f.ProtecaoLeve == false ? "grande" : "medio", "A Integridade de Memória está ligada",
            (f.ProtecaoLeve == false ? "Seu processador é de antes da peça que deixa essa proteção leve, então aqui ela pesa mais que o normal. " : "") + (f.Vanguard ? "Desligar rende de 3% a 6% de FPS em média, mas você tem o Valorant ou o LoL, e a proteção deles pode exigir ligada para abrir." : "É uma proteção do Windows. Desligar rende de 3% a 6% de FPS em média, em troca de deixar o PC mais exposto.") + " A escolha é sua, em Ajustes.", Tela: "ajustes"));
        if (f.DriverDeVideo is { } dv && f.Hoje - dv > TimeSpan.FromDays(240)) l.Add(new("driver-video", "medio", "O driver da placa de vídeo é antigo", $"É de {dv:MM/yyyy}. Os novos trazem correções e ganhos para jogos recentes.", video));

        if (f.Rede is { } r)
        {
            if (r.SemFio) l.Add(new("sem-fio", "medio", "O PC está no Wi-Fi", "Para jogo online, um cabo de rede dá um ping mais baixo e bem mais constante.", Tela: "internet"));
            else if (r.Mbps is > 0 and <= 100) l.Add(new("cabo-lento", "grande", $"O cabo de rede está limitado a {r.Mbps} megabits", "Costuma ser cabo antigo ou mal encaixado. Um cabo marcado Cat5e ou Cat6 libera dez vezes mais.", Tela: "internet"));
            if (r.DriverData is { } d && f.Hoje - d > TimeSpan.FromDays(5 * 365)) l.Add(new("driver-rede", "pequeno", "O driver da rede é bem antigo",
                $"É de {d:MM/yyyy}. Só vale trocar se a internet cair ou engasgar.", r.Nome.Contains("Realtek") ? "realtek" : r.Nome.Contains("Intel") ? "intel" : null));
        }
        if (f.Aparelhos.Where(a => a.Tipo == "mouse").Select(a => a.Ms).DefaultIfEmpty(0).Min() is >= 4 and var ms)
            l.Add(new("mouse-lento", "medio", $"O mouse avisa o PC só {1000 / ms:0} vezes por segundo", "Mouses para jogo avisam 1.000 vezes. Se o seu tiver programa próprio, procure a opção Polling Rate.", Tela: "resposta"));

        if (f.Pc.Discos is { Length: > 0 } ds && ds.All(d => d.Tipo == "HD")) l.Add(new("hd", "grande", "O PC usa disco mecânico", "Trocar por um SSD é a melhoria mais sentida em um PC antigo: tudo abre várias vezes mais rápido."));
        if (f.Disco is { Total: > 0 } c && c.Livre / (double)c.Total is < 0.15 and var livre) l.Add(new("disco-cheio", livre < 0.05 ? "grande" : "pequeno", $"O disco {c.Letra} só tem {livre:P0} livre", "SSD quase cheio grava mais devagar, e jogos e atualizações precisam de folga.", Tela: "limpeza"));
        if (f.SemPaginacao) l.Add(new("paginacao", f.RamGb < 8.5 ? "grande" : "medio", "A memória de reserva no disco está desligada", "Sem ela, jogos fecham sozinhos, mesmo com memória sobrando. O botão Otimizar conserta.", Tela: "inicio"));
        if (f.DiasLigado >= 7) l.Add(new("reiniciar", "medio", $"Faz {f.DiasLigado:0} dias que o Windows não reinicia", "Desligar pelo menu não conta: o Windows guarda o estado e volta com ele. Use Reiniciar, que limpa a memória e termina as atualizações."));

        return [.. l.OrderBy(g => g.Tamanho switch { "grande" => 0, "medio" => 1, _ => 2 })];
    }
}
