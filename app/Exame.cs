using System.IO;

namespace Tempera;

public record AjusteVisto(string Id, string Area, string Nome, string Explica, string Risco, bool Reinicia, string? Impedimento,
    string? Valor, string? Rotulo, Opcao[] Opcoes, Dictionary<string, string?> Perfis);
public record DiscoVisto(string Letra, long Livre, long Total);
/// <param name="Fraco">O que deixa este PC apertado. Vazio = PC com folga.</param>
public record ResultadoExame(AjusteVisto[] Ajustes, DiscoVisto? Disco, string[] Fraco);

/// <summary>Olha o PC sem mexer em nada, e depois executa exatamente o que foi mostrado.</summary>
public static class Exame
{
    /// <summary>Rápido. O tamanho da limpeza vem à parte, porque com muito arquivo demora alguns segundos.</summary>
    public static ResultadoExame Fazer() => new([.. Catalogo.Todos.AsParallel().AsOrdered().Select(Ver)], DiscoDoSistema(), Hardware.Fraco.Value);

    public static DiscoVisto? DiscoDoSistema()
    {
        var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        return d.IsReady ? new(d.Name[..2], d.AvailableFreeSpace, d.TotalSize) : null;
    }

    public static AjusteVisto Ver(Ajuste a)
    {
        AjusteVisto Montar(string? impedimento, string? valor, string? rotulo, Opcao[] opcoes, Dictionary<string, string?> perfis) =>
            new(a.Id, a.Area, a.Nome, a.Explica, a.Risco, a.Reinicia, impedimento, valor, rotulo, opcoes, perfis);
        string? impede = null;
        try
        {
            impede = a.Impedimento();
            var cru = a.Ler();
            return Montar(impede, a.Normal(cru), a.Rotulo(cru), a.Opcoes(), Catalogo.Perfis.ToDictionary(p => p, a.Perfil));
        }
        catch (Exception e) when (Motor.DoSistema(e)) { return Montar(impede ?? (e is UnauthorizedAccessException ? "Para ver esta opção, abra o app como administrador." : "O Windows não deixou ler essa opção."), null, null, [], Catalogo.Perfis.ToDictionary(p => p, _ => (string?)null)); }
    }

    public static Resultado[] Otimizar(Motor motor, Diario diario, Comando pedido, bool simulacao, Action<string, Resultado?> avisar)
    {
        var tudo = new List<Resultado>();
        void Passo(string id, Func<Resultado> fazer) { avisar(id, null); var r = fazer(); tudo.Add(r); avisar(id, r); }

        if (pedido.Ligado) Passo("restauracao", () => Restauracao.Criar(simulacao));
        foreach (var id in pedido.Itens)
            if (Catalogo.Achar(id)!.Perfil(pedido.Id) is { } valor) Passo(id, () => motor.Aplicar(id, valor, simulacao));
        if (pedido.Inicio) Passo("inicio", () => Inicio.Aliviar(motor, Inicio.Ler(), simulacao));
        foreach (var id in pedido.Limpeza) Passo(id, () => Limpar(diario, id, simulacao));
        return [.. tudo];
    }

    public static Resultado Limpar(Diario diario, string id, bool simulacao)
    {
        var f = Limpeza.Todas.First(x => x.Id == id);
        if (simulacao) return new(id, f.Nome, "simulado", null, null, "Simulação: nada foi apagado.");
        var (bytes, foi, pulou) = Limpeza.Executar(id);
        if (foi == 0) return new(id, f.Nome, "igual", null, null, pulou > 0 ? "Tudo que sobrou está em uso." : "Já estava limpo.");
        var t = Limpeza.Tamanho(bytes);
        diario.Anotar(new Mudanca(0, "limpeza:" + id, f.Nome, DateTimeOffset.Now, null, null, "", $"{t} liberados", Situacao.Permanente));
        return new(id, f.Nome, "feito", null, t, pulou > 0 ? $"{t} liberados. {pulou} {(pulou == 1 ? "arquivo em uso ficou" : "arquivos em uso ficaram")}." : $"{t} liberados.") { Bytes = bytes };
    }
}
