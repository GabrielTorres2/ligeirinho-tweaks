using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tempera;

/// <summary>Pendente = gravado antes de mexer e ainda não conferido. Se o PC travar no meio, é isso que sobra e dá para desfazer.</summary>
public enum Situacao { Pendente, Aplicado, Falhou, Desfeito, Permanente }

public record Mudanca(int Id, string Alvo, string Nome, DateTimeOffset Quando, string? Antes, string? Depois,
    string AntesRotulo, string DepoisRotulo, Situacao Situacao, bool Reinicia = false)
{
    [JsonIgnore] public bool Ativa => Situacao is Situacao.Pendente or Situacao.Aplicado;
}

/// <summary>
/// A Máquina do Tempo em disco. Cada alvo tem no máximo uma mudança ativa, que guarda sempre o valor ORIGINAL:
/// mudar três vezes e desfazer uma volta ao que era antes do app.
/// </summary>
public class Diario
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() }, WriteIndented = true };
    readonly string _arquivo;
    readonly List<Mudanca> _itens = [];

    /// <summary>Verdadeiro se o arquivo não pôde ser lido; o original é guardado ao lado, nunca apagado.</summary>
    public bool Corrompido { get; }

    public Diario(string pasta)
    {
        _arquivo = Path.Combine(pasta, "diario.json");
        if (!File.Exists(_arquivo)) return;
        try
        {
            var lidos = JsonSerializer.Deserialize<List<Mudanca>>(File.ReadAllText(_arquivo), Json) ?? throw new JsonException();
            if (lidos.Any(m => m is null || m.Alvo is null || m.Nome is null)) throw new JsonException();
            _itens = lidos;
        }
        catch (JsonException)
        {
            Corrompido = true;
            File.Move(_arquivo, Path.Combine(pasta, $"diario-ilegivel-{DateTime.Now:yyyyMMdd-HHmmss}.json"), overwrite: true);
        }
    }

    public IReadOnlyList<Mudanca> Itens { get { lock (_itens) return [.. _itens]; } }
    public Mudanca? Ativa(string alvo) => Itens.LastOrDefault(m => m.Ativa && m.Alvo == alvo);

    public Mudanca Anotar(Mudanca m)
    {
        lock (_itens)
        {
            var i = _itens.FindIndex(x => x.Id == m.Id && m.Id != 0);
            if (i < 0) { m = m with { Id = _itens.Select(x => x.Id).DefaultIfEmpty(0).Max() + 1 }; _itens.Add(m); }
            else _itens[i] = m;
            // O histórico não cresce para sempre, mas o que ainda pode ser desfeito nunca sai.
            while (_itens.Count > 500 && _itens.FindIndex(x => !x.Ativa) is >= 0 and var velho) _itens.RemoveAt(velho);
            Disco.Gravar(_arquivo, f => JsonSerializer.Serialize(f, _itens, Json));
            return m;
        }
    }
}

public static class Disco
{
    /// <summary>Escreve ao lado, força para o disco e troca de uma vez: queda de energia no meio não corrompe o arquivo bom.</summary>
    public static void Gravar(string destino, Action<Stream> escrever)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        using (var f = File.Create(destino + ".tmp")) { escrever(f); f.Flush(flushToDisk: true); }
        File.Move(destino + ".tmp", destino, overwrite: true);
    }
}
