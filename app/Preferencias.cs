using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace Tempera;

/// <summary>Aparência e imagem de fundo, guardadas na pasta do usuário.</summary>
public class Preferencias(string pasta)
{
    public static readonly string PastaPadrao =
#if DEBUG
        Environment.GetEnvironmentVariable("TEMPERA_PASTA") ??   // testes não mexem nas escolhas de quem usa o PC
#endif
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tempera");   // nome antigo do app: trocar a pasta perderia o histórico de Desfazer
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    string Arquivo => Path.Combine(pasta, "visual.json");
    public string ArquivoFundo => Path.Combine(pasta, "fundo.jpg");
    /// <summary>Muda a cada troca, para a interface não usar a imagem antiga do cache.</summary>
    public long? VersaoFundo => File.Exists(ArquivoFundo) ? File.GetLastWriteTimeUtc(ArquivoFundo).Ticks : null;

    /// <summary>Só existe no desenvolvimento, para clicar em tudo sem mexer no PC. Na versão final, o que a pessoa clica vale.</summary>
    public bool Simulacao
    {
#if DEBUG
        get => !File.Exists(Path.Combine(pasta, "valendo"));
#else
        get => false;
#endif
        set { if (value) File.Delete(Path.Combine(pasta, "valendo")); else Disco.Gravar(Path.Combine(pasta, "valendo"), _ => { }); }
    }

    public Aparencia Carregar()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Arquivo));
            return Comandos.LerAparencia(doc.RootElement) ?? Aparencia.Padrao;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return Aparencia.Padrao; }
    }

    public void Salvar(Aparencia a) => Disco.Gravar(Arquivo, f => JsonSerializer.Serialize(f, a, Json));

    /// <summary>Decodifica e regrava como JPEG de até 2560 px: o arquivo original nunca chega ao navegador.</summary>
    public void DefinirFundo(string origem)
    {
        BitmapSource img = new BitmapImage(new Uri(origem)) ;
        var escala = 2560.0 / Math.Max(img.PixelWidth, img.PixelHeight);
        if (escala < 1) img = new TransformedBitmap(img, new System.Windows.Media.ScaleTransform(escala, escala));
        var enc = new JpegBitmapEncoder { QualityLevel = 90, Frames = { BitmapFrame.Create(img) } };
        Disco.Gravar(ArquivoFundo, enc.Save);
    }

    public void RemoverFundo() => File.Delete(ArquivoFundo);
}
