using System.IO;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace Tempera;

/// <summary>
/// Um programa oficial que vem dentro do app. Sai para uma pasta em que só administradores escrevem, é conferido pelo resumo SHA-256 e some no fim:
/// ninguém troca o arquivo entre conferir e abrir.
/// </summary>
public sealed class Embutido : IDisposable
{
    internal static readonly Dictionary<string, string> Resumos = new()
    {
        ["presentmon"] = "364E5D98D4D134BD54DD25C22ED2CA2F4883F8BC3ED6502BEE0C151E3436D30C",   // PresentMon 2.3.1, Intel
        ["webview2"] = "63E5BF691A7EF836950A28AB98DCA63A0572BDADABE15A69588E61CF7F1812A1",     // instalador do WebView2, Microsoft
    };

    readonly string _pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Tempera-" + Guid.NewGuid().ToString("N"));
    public string Exe { get; }

    public Embutido(string recurso)
    {
        if (!Environment.IsPrivilegedProcess) throw new UnauthorizedAccessException();
        var regra = new DirectorySecurity();
        regra.SetAccessRuleProtection(true, false);
        foreach (var quem in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
            regra.AddAccessRule(new(new SecurityIdentifier(quem, null), FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(_pasta).Create(regra);
        Exe = Path.Combine(_pasta, recurso + ".exe");
        try
        {
            using (var o = Abrir(recurso)) using (var d = File.Create(Exe)) o.CopyTo(d);
            using var f = File.OpenRead(Exe);
            if (Convert.ToHexString(SHA256.HashData(f)) != Resumos[recurso]) throw new InvalidDataException(recurso);
        }
        catch { Dispose(); throw; }
    }

    internal static Stream Abrir(string recurso) => Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso)!;
    public void Dispose() { try { Directory.Delete(_pasta, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
}
