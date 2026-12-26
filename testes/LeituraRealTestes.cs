using System.IO;
using Tempera;
using Xunit;

namespace Tempera.Testes;

/// <summary>Só lê o PC de verdade, e só quando pedido: TEMPERA_LEITURA=pasta do relatório.</summary>
public class LeituraRealTestes
{
    [Fact] public void VentoinhasELuzesDestePc()
    {
        if (Environment.GetEnvironmentVariable("TEMPERA_LEITURA") is not { } pasta) { Assert.Skip("Só com TEMPERA_LEITURA."); return; }
        using var s = new Sensores(); s.Ler();
        var l = Luzes.Ver();
        var linhas = new List<string> { $"nollie {l.Nollie}; do Windows [{string.Join(", ", l.Windows)}]; tela {l.TelaDoWindows}; dono {l.Dono ?? "nenhum"}; cor {l.Cor ?? "nenhuma"}", $"falta na placa-mãe: {s.FaltaNaPlacaMae() ?? "nada"}" };
        foreach (var c in Luzes.Controladores) { using var f = Luzes.Abrir(c); linhas.Add($"abre o controlador: escreve={f.CanWrite}"); }   // só abre, não manda nada
        foreach (var g in Placa.Ventoinhas().Concat(s.DaPlacaMae())) linhas.Add($"{g.Id} {g.Nome} mínimo {g.Min} {g.Ler()}");
        File.WriteAllLines(Path.Combine(pasta, "leitura.txt"), linhas);
    }

    /// <summary>Mexe de verdade na ventoinha da placa e na cor dos LEDs, e só com a permissão de quem usa o PC: TEMPERA_VENTO=pasta do relatório, TEMPERA_COR=#RRGGBB.</summary>
    [Fact] public void VentoinhaELuzDeVerdade()
    {
        if (Environment.GetEnvironmentVariable("TEMPERA_VENTO") is not { } pasta) { Assert.Skip("Só com TEMPERA_VENTO."); return; }
        var linhas = new List<string>(); void Diz(string t) { linhas.Add($"{DateTime.Now:HH:mm:ss} {t}"); File.WriteAllLines(Path.Combine(pasta, "vento.txt"), linhas); }
        if (Environment.GetEnvironmentVariable("TEMPERA_COR") is { } cor && Comandos.Cor().IsMatch(cor)) Diz($"LEDs {cor}: {Luzes.Pintar(cor, false)}");
        var g = Placa.Ventoinhas().Single(); Diz($"antes {g.Ler()}");
        using (var v = new Ventoinhas(Placa.Ventoinhas, pasta, a => Diz("AVISO " + a)))
        {
            foreach (var pct in (int[])[60, 80, 40]) { Diz($"{pct}%: {v.Girar(g.Id, pct, false).Mensagem}"); Thread.Sleep(7000); Diz($"  {g.Ler()}"); }
            Diz($"soltar: {v.Girar(g.Id, 0, false).Mensagem}"); Thread.Sleep(7000); Diz($"  {g.Ler()}");
            v.Girar(g.Id, 60, false); Diz("fechando no manual");
        }
        Thread.Sleep(7000); Diz($"depois de fechar {g.Ler()}; marca ficou? {File.Exists(Path.Combine(pasta, "ventoinhas-manual"))}");
    }
}
