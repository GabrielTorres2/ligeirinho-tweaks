using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tempera;

/// <param name="Nova">A versão que saiu, ou nulo se esta já é a última.</param>
public record Versoes(string Atual, string? Nova);

/// <summary>Pergunta ao GitHub qual é a última versão publicada. Nada do PC vai junto, e o app não baixa nem troca nada sozinho: quem baixa é a pessoa, pelo navegador.</summary>
public static partial class Atualizacao
{
    const string Ultima = "https://api.github.com/repos/GabrielTorres2/ligeirinho-tweaks/releases/latest";
    static readonly Version Esta = Assembly.GetExecutingAssembly().GetName().Version!;

    /// <returns>Nulo quando não deu para saber: sem internet, GitHub fora do ar ou resposta estranha.</returns>
    public static async Task<Versoes?> Procurar(HttpMessageHandler? rede = null)
    {
        try
        {
            using var http = new HttpClient(rede ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1 << 20 };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LigeirinhoTweaks");   // o GitHub recusa pedido sem nome
            return Comparar(await http.GetStringAsync(Ultima), Esta);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException) { return null; }
    }

    internal static Versoes? Comparar(string json, Version esta)
    {
        using var d = JsonDocument.Parse(json);
        if (d.RootElement is not { ValueKind: JsonValueKind.Object } r || !r.TryGetProperty("tag_name", out var t) || t.ValueKind != JsonValueKind.String
            || Etiqueta().Match(t.GetString()!) is not { Success: true } m) return null;
        return new(esta.ToString(esta.Build > 0 ? 3 : 2), Version.Parse(m.Groups[1].Value) > esta ? m.Groups[1].Value : null);
    }

    [GeneratedRegex(@"\Av([0-9]{1,4}(\.[0-9]{1,4}){1,2})\z")]
    private static partial Regex Etiqueta();
}
