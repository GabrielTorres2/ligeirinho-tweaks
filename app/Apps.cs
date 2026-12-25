using System.Management;
using System.Runtime.InteropServices;
using Windows.Management.Deployment;

namespace Tempera;

public record AppExtra(string Id, string Nome, string Explica);

/// <summary>
/// Apps que costumam vir junto com o Windows. Só aparece o que está instalado, nada vem marcado, e quem escolhe é a pessoa.
/// Os apps do Xbox ficam de fora: jogos do Game Pass dependem deles.
/// </summary>
public static class Apps
{
    public static readonly AppExtra[] Lista =
    [
        new("Clipchamp.Clipchamp", "Clipchamp", "Editor de vídeo"),
        new("Microsoft.BingNews", "Notícias", "Manchetes e anúncios"),
        new("Microsoft.BingWeather", "Clima", "Previsão do tempo"),
        new("Microsoft.Copilot", "Copilot", "Assistente de IA da Microsoft"),
        new("Microsoft.Getstarted", "Dicas", "Tutorial do Windows"),
        new("Microsoft.MicrosoftOfficeHub", "Microsoft 365", "Atalho para o Office na internet. Não remove o Word nem o Excel"),
        new("Microsoft.MicrosoftSolitaireCollection", "Paciência", "Jogo de cartas com anúncios"),
        new("Microsoft.OutlookForWindows", "Outlook novo", "E-mail. Deixe se você usa"),
        new("Microsoft.People", "Pessoas", "Agenda de contatos"),
        new("Microsoft.PowerAutomateDesktop", "Power Automate", "Automação de tarefas de escritório"),
        new("Microsoft.Todos", "Microsoft To Do", "Lista de tarefas. Deixe se você usa"),
        new("Microsoft.WindowsFeedbackHub", "Hub de Feedback", "Envio de opinião para a Microsoft"),
        new("Microsoft.WindowsMaps", "Mapas", "Mapas da Microsoft"),
        new("Microsoft.YourPhone", "Vincular ao Celular", "Liga o celular ao PC. Deixe se você usa"),
        new("Microsoft.ZuneVideo", "Filmes e TV", "Loja de vídeos antiga"),
        new("Microsoft.MixedReality.Portal", "Portal de Realidade Misturada", "Óculos de realidade virtual antigos"),
        new("Microsoft.Microsoft3DViewer", "Visualizador 3D", "Abre modelos 3D"),
        new("Microsoft.SkypeApp", "Skype", "Serviço já encerrado"),
        new("MSTeams", "Teams", "Reuniões. Deixe se você usa"),
        new("MicrosoftCorporationII.MicrosoftFamily", "Family", "Controle dos pais. Deixe se você usa"),
        new("7EE7776C.LinkedInforWindows", "LinkedIn", "Rede social de trabalho"),
        new("king.com.CandyCrushSaga", "Candy Crush Saga", "Jogo com compras"),
        new("king.com.CandyCrushSodaSaga", "Candy Crush Soda", "Jogo com compras"),
    ];

    public static AppExtra[] Instalados()
    {
        var nomes = new PackageManager().FindPackagesForUser("").Select(p => p.Id.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. Lista.Where(a => nomes.Contains(a.Id))];
    }

    /// <summary>Remove só para esta conta e confere na lista do Windows se saiu.</summary>
    public static Resultado Remover(string id, bool simulacao)
    {
        var app = Lista.First(a => a.Id == id);
        try
        {
            var pm = new PackageManager();
            var pacotes = pm.FindPackagesForUser("").Where(p => p.Id.Name.Equals(id, StringComparison.OrdinalIgnoreCase)).Select(p => p.Id.FullName).ToArray();
            if (pacotes.Length == 0) return new(id, app.Nome, "igual", null, null, "Não está mais instalado.");
            if (simulacao) return new(id, app.Nome, "simulado", "Instalado", "Removido", "Simulação: nada foi removido.");
            foreach (var p in pacotes) pm.RemovePackageAsync(p).AsTask().GetAwaiter().GetResult();
            return Instalados().Any(a => a.Id == id)
                ? new(id, app.Nome, "falhou", "Instalado", null, "O Windows não deixou remover.")
                : new(id, app.Nome, "feito", "Instalado", "Removido", "Removido. Para ter de volta, instale pela Microsoft Store.");
        }
        catch (Exception e) when (Motor.DoSistema(e)) { return new(id, app.Nome, "falhou", "Instalado", null, "O Windows não deixou remover."); }
    }
}

/// <summary>Ponto de restauração do Windows. É um reforço: o desfazer do app não depende dele.</summary>
public static class Restauracao
{
    const string Nome = "Antes do Ligeirinho Tweaks";

    public static Resultado Criar(bool simulacao)
    {
        Resultado R(string estado, string msg) => new("restauracao", "Ponto de restauração", estado, null, null, msg);
        if (!Environment.IsPrivilegedProcess) return R(simulacao ? "simulado" : "falhou", "Precisa abrir o app como administrador.");
        if (simulacao) return R("simulado", "Simulação: nenhum ponto foi criado.");
        try
        {
            var antes = Ultimo();
            using var c = new ManagementClass(@"\\.\root\default", "SystemRestore", null);
            using var p = c.GetMethodParameters("CreateRestorePoint");
            p["Description"] = Nome; p["RestorePointType"] = 12u; p["EventType"] = 100u;   // MODIFY_SETTINGS, BEGIN_SYSTEM_CHANGE
            c.InvokeMethod("CreateRestorePoint", p, null);
            // O Windows responde "ok" mesmo quando pula a criação; só vale se apareceu um ponto novo na lista.
            return Ultimo() > antes ? R("feito", "Criado e conferido na lista do Windows.")
                : R("falhou", "O Windows só cria um a cada 24 horas, ou a Proteção do Sistema está desligada. O desfazer do app funciona sem ele.");
        }
        catch (Exception e) when (e is ManagementException or COMException or UnauthorizedAccessException) { return R("falhou", "A Proteção do Sistema está desligada. O desfazer do app funciona sem ela."); }
    }

    static uint Ultimo() => Hardware.Wmi("SELECT SequenceNumber FROM SystemRestore", @"root\default").Select(o => Convert.ToUInt32(o["SequenceNumber"])).DefaultIfEmpty(0u).Max();
}
