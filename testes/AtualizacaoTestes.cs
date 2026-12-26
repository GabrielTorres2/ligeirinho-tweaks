using System.Net;
using System.Net.Http;
using Tempera;
using Xunit;

namespace Tempera.Testes;

public class AtualizacaoTestes
{
    [Theory]
    [InlineData("v1.3", "1.2.0.0", "1.3")] [InlineData("v1.10", "1.9.0.0", "1.10")] [InlineData("v1.2.1", "1.2.0.0", "1.2.1")] [InlineData("v2.0", "1.9.0.0", "2.0")]
    [InlineData("v1.2", "1.2.0.0", null)] [InlineData("v1.1", "1.2.0.0", null)] [InlineData("v1.2.1", "1.2.1.0", null)]
    public void SoAvisaQuandoSaiuUmaMaisNova(string etiqueta, string esta, string? nova) =>
        Assert.Equal(nova, Atualizacao.Comparar($$"""{"tag_name":"{{etiqueta}}"}""", Version.Parse(esta))!.Nova);

    [Theory] [InlineData("""{"tag_name":"beta"}""")] [InlineData("""{"tag_name":"v1.3<b>"}""")] [InlineData("""{"tag_name":5}""")] [InlineData("""{"message":"Not Found"}""")] [InlineData("[]")]
    public void RespostaEstranhaNaoAvisaNada(string json) => Assert.Null(Atualizacao.Comparar(json, new(1, 2)));

    sealed class Rede(Func<HttpResponseMessage> f) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage p, CancellationToken ct) => Task.FromResult(f());
    }

    [Fact] public async Task SemInternetOuGitHubForaOAppSegueQuieto()
    {
        Assert.Null(await Atualizacao.Procurar(new Rede(() => throw new HttpRequestException("sem rede"))));
        Assert.Null(await Atualizacao.Procurar(new Rede(() => new(HttpStatusCode.Forbidden))));
        Assert.Null(await Atualizacao.Procurar(new Rede(() => new(HttpStatusCode.OK) { Content = new StringContent("<html>") })));
        Assert.NotNull(await Atualizacao.Procurar(new Rede(() => new(HttpStatusCode.OK) { Content = new StringContent("""{"tag_name":"v99.0"}""") })));
    }

    [Fact] public void OBotaoLevaAoNossoGitHub() => Assert.StartsWith("https://github.com/GabrielTorres2/ligeirinho-tweaks/releases/latest", Comandos.Links["baixar"]);
}
