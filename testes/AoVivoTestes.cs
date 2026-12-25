using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Xunit;

namespace Tempera.Testes;

/// <summary>
/// Aplica e desfaz cada ajuste DE VERDADE. Só roda na Área Restrita do Windows (Windows Sandbox), que é jogada fora ao fechar.
/// A conta WDAGUtilityAccount existe em todo Windows, mas só a Área Restrita entra com ela. Fora de lá, o teste se recusa a começar.
/// </summary>
public class AoVivoTestes
{
    [Fact] public void TudoAplicaConfereEVolta()
    {
        Assert.SkipUnless(Environment.UserName == "WDAGUtilityAccount", "Só na Área Restrita do Windows.");
        var pasta = Directory.CreateTempSubdirectory("tempera-vivo").FullName;
        var diario = new Diario(pasta);
        var motor = new Motor(diario, id => Catalogo.Achar(id) ?? Inicio.Achar(id));
        var texto = new StringBuilder($"administrador: {Environment.IsPrivilegedProcess}\n");
        var ruins = new List<string>();
        void Conta(string id, string o, bool certo) { texto.AppendLine($"{(certo ? "ok   " : "RUIM ")} {id}: {o}"); if (!certo) ruins.Add(id); }

        // 0. O que falta num Windows recém-instalado: um arquivo de partida, as opções do FiveM e as do Chrome.
        var bcd = Path.Combine(pasta, "bcd");
        Rede.Rodar("bcdedit.exe", "/createstore", bcd);
        (Catalogo.Loja, Catalogo.Entrada) = (["/store", bcd], Regex.Match(Rede.Rodar("bcdedit.exe", "/store", bcd, "/create", "/d", "Teste", "/application", "osloader"), @"\{[0-9a-f-]{36}\}").Value);
        string[] marcas = ["PostFX", "GrassQuality", "MSAA", "ShadowQuality", "ShaderQuality", "ReflectionQuality", "SSAO", "ParticleQuality", "WaterQuality", "Tessellation", "VSync"];
        Escreve(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CitizenFX", "gta5_settings.xml"),
            "<Settings>\n  <graphics>\n" + string.Concat(marcas.Select(m => $"    <{m} value=\"2\" />\n")) + "    <LodScale value=\"1.000000\" />\n    <CityDensity value=\"1.000000\" />\n  </graphics>\n  <video>\n    <ScreenWidth value=\"1920\" />\n    <ScreenHeight value=\"1080\" />\n    <Windowed value=\"2\" />\n  </video>\n</Settings>");
        Escreve(Path.Combine(Local, @"Google\Chrome\User Data\Local State"), """{"background_mode":{"enabled":true}}""");
        for (var i = 0; i < 40 && Rede.Ver() is null; i++) Thread.Sleep(1000);   // a rede da Área Restrita demora a subir

        // 1. Cada opção de cada ajuste: aplica, confere, desfaz, e o valor cru tem que ser o mesmo de antes.
        foreach (var a in Catalogo.Todos)
        {
            string antes;
            try { if (a.Impedimento() is { } motivo) { texto.AppendLine($"--    {a.Id}: {motivo}"); continue; } antes = a.Ler(); }
            catch (Exception e) when (Motor.DoSistema(e)) { Conta(a.Id, "não leu: " + e.Message, false); continue; }
            foreach (var o in a.Opcoes().Where(o => o.Valor != a.Normal(antes)).ToArray()) Vai(a, antes, o.Valor);
        }
        void Vai(Ajuste a, string antes, string quer)
        {
            var r = motor.Aplicar(a.Id, quer, false);
            var virou = a.Normal(a.Ler());
            var d = diario.Ativa(a.Id) is { } m ? motor.Desfazer(m.Id) : null;
            Conta(a.Id, $"{antes} > {quer}: {r.Estado}, leu {virou}; desfazer: {d?.Estado ?? "sem registro"}, leu {a.Ler()} ({r.Mensagem})", r.Estado == "feito" && virou == quer && d?.Estado == "feito" && a.Ler() == antes);
        }

        // 2. Estraga como os tutoriais mandam, e vê se o perfil da tela inicial conserta.
        foreach (var (id, ruim) in new[] { ("paginacao", "0"), ("processador-teto", "99"), ("nucleos", "2"), ("memoria-cortada", "256"), ("memoria-teto", "0x80000000"), ("relogio", "1") })
        {
            var a = Catalogo.Achar(id)!;
            try
            {
                var original = a.Ler();
                a.Escrever(ruim);
                Conta(id, $"estragado: {a.Ler()} ({a.Rotulo(a.Ler())}), plano pede {a.Perfil("equilibrado") ?? "nada"}", a.Perfil("equilibrado") is not null);
                if (a.Perfil("equilibrado") is { } certo) Vai(a, a.Ler(), certo);
                a.Escrever(original);
            }
            catch (Exception e) when (Motor.DoSistema(e)) { Conta(id, e.Message, false); }
        }

        // 3. Programas que abrem com o Windows.
        const string run = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
        Registry.SetValue(run, "Discord", "notepad.exe"); Registry.SetValue(run, "MeuTeclado", "notepad.exe");
        bool Liga(string nome) => Inicio.Ler().First(x => Inicio.Alvo(x.Id)!.EndsWith("|" + nome)).Ligado;
        var inicio = Inicio.Aliviar(motor, Inicio.Ler(), false);
        Conta("inicio", $"{inicio.Estado}: {inicio.Mensagem}", inicio.Estado == "feito" && !Liga("Discord") && Liga("MeuTeclado"));

        foreach (var s in Servicos.DoWindows.Keys.Where(Servicos.Rodando))
        {
            var a = Inicio.Achar("inicio|HKLM|Servico|" + s)!;
            Vai(a, a.Ler(), "3");
            Conta(s, "rodando de novo depois de desfazer", Servicos.Rodando(s));
        }

        // 4. O botão Otimizar inteiro em cada perfil, e depois Desfazer tudo.
        var foto = Foto();
        foreach (var perfil in Catalogo.Perfis)
        {
            var itens = Catalogo.Todos.Where(a => { try { return a.Impedimento() is null && a.Perfil(perfil) is { } v && a.Normal(a.Ler()) != v; } catch (Exception e) when (Motor.DoSistema(e)) { return false; } }).Select(a => a.Id).ToArray();
            var r = Exame.Otimizar(motor, diario, new(Acao.Otimizar) { Id = perfil, Itens = itens }, false, (_, _) => { });
            Conta("perfil " + perfil, $"{r.Count(x => x.Estado == "feito")} de {r.Length}. {string.Join("; ", r.Where(x => x.Estado == "falhou").Select(x => x.Nome + ": " + x.Mensagem))}", r.All(x => x.Estado is "feito" or "igual"));
        }
        var volta = motor.DesfazerTudo();
        Conta("desfazer tudo", $"{volta.Count(x => x.Estado == "feito")} de {volta.Length}", volta.All(x => x.Estado == "feito") && Liga("Discord"));
        var depois = Foto();
        foreach (var (id, v) in foto) if (depois[id] != v) Conta(id, $"ficou diferente: era {v}, está {depois[id]}", false);

        Entrega("ao-vivo.txt", texto, ruins);
    }

    /// <summary>A limpeza apaga só o que promete, e o Modo MAX devolve tudo, inclusive quando o app morre no meio.</summary>
    [Fact] public void LimpezaEModoMax()
    {
        Assert.SkipUnless(Environment.UserName == "WDAGUtilityAccount", "Só na Área Restrita do Windows.");
        var pasta = Directory.CreateTempSubdirectory("tempera-vivo").FullName;
        var diario = new Diario(pasta);
        var motor = new Motor(diario, id => Catalogo.Achar(id) ?? Inicio.Achar(id));
        var texto = new StringBuilder();
        var ruins = new List<string>();
        void Conta(string id, string o, bool certo) { texto.AppendLine($"{(certo ? "ok   " : "RUIM ")} {id}: {o}"); if (!certo) ruins.Add(id); }

        // 1. Limpeza: o que sai, e o que nunca pode sair.
        var casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var chrome = Path.Combine(Local, @"Google\Chrome\User Data\Default");
        string[] sai = [Path.Combine(Local, @"Temp\sobra\velho.tmp"), Path.Combine(Local, @"CrashDumps\jogo.dmp"), Path.Combine(chrome, @"Cache\Cache_Data\f_000001"), Path.Combine(chrome, @"Code Cache\js\a_0"), Path.Combine(Local, @"D3DSCache\teste\efeito.bin")];
        string[] fica = [Path.Combine(casa, @"Downloads\instalador.exe"), Path.Combine(casa, @"Documents\trabalho.docx"), Path.Combine(casa, @"Desktop\foto.png"), Path.Combine(chrome, "Login Data"), Path.Combine(chrome, @"Network\Cookies"),
            Path.Combine(chrome, "History"), Path.Combine(chrome, @"Sessions\Session_1"), Path.Combine(chrome, "Bookmarks")];
        var novo = Path.Combine(Local, @"Temp\sobra\de-agora.tmp");
        foreach (var f in sai.Concat(fica)) { Escreve(f, new string('x', 50_000)); File.SetCreationTimeUtc(f, DateTime.UtcNow.AddDays(-3)); File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-3)); }
        Escreve(novo, "x");
        var lixo = Path.Combine(casa, @"Documents\lixo.txt"); Escreve(lixo, new string('x', 50_000));
        ParaLixeira(lixo);
        foreach (var f in Limpeza.Todas)
        {
            var antes = Limpeza.Medir().First(m => m.Id == f.Id);
            var r = Exame.Limpar(diario, f.Id, false);
            Conta("limpeza " + f.Id, $"mediu {antes.Bytes} bytes; {r.Estado}: {r.Mensagem}", r.Estado == "feito" && r.Bytes >= 50_000);
        }
        foreach (var f in sai) Conta("sai", f, !File.Exists(f));
        foreach (var f in fica.Append(novo)) Conta("fica", f, File.Exists(f));

        // 2. Modo MAX com um programa aberto de verdade: liga, confere, devolve. Depois, a mesma coisa com o app morrendo no meio.
        var edge = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";
        foreach (var caiu in new[] { false, true })
        {
            Process.Start(edge, "--no-first-run about:blank")?.Dispose();
            for (var i = 0; i < 50 && !Programas.Todos(Max.Separado).Any(p => p.Caminho.Equals(edge, StringComparison.OrdinalIgnoreCase)); i++) Thread.Sleep(200);
            Thread.Sleep(3000);
            var (foto, papel, servicos) = (Foto(), PapelDeParede.Aceso(), Servicos.ParaPausar());
            var max = new Max(motor, diario, pasta, _ => { });
            string[] fechar = [.. Max.ParaFechar(new(pasta)).Where(c => c.Equals(edge, StringComparison.OrdinalIgnoreCase))];
            var r = max.Ligar("outro", fechar, false);
            for (var i = 0; i < 25 && Programas.Aberto(edge); i++) Thread.Sleep(200);   // o Edge ainda se despede por um instante depois de fechado
            Conta("max liga", $"edge aberto {Programas.Aberto(edge)}, papel aceso {PapelDeParede.Aceso()}, serviços rodando [{string.Join(", ", servicos.Where(Servicos.Rodando))}]. " + string.Join("; ", r.Select(x => $"{x.Nome}: {x.Estado}, {x.Mensagem}")), r.All(x => x.Estado == "feito") && fechar.Length == 1 && !Programas.Aberto(edge) && !PapelDeParede.Aceso() && servicos.Length > 0 && !servicos.Any(Servicos.Rodando));
            var falta = caiu ? new Max(motor, diario, pasta, _ => { }).Recuperar() : max.Desligar();
            var mudou = Foto().Where(x => foto[x.Key] != x.Value).Select(x => x.Key).ToArray();
            Conta(caiu ? "max volta depois de o app morrer" : "max volta", $"faltou [{string.Join(", ", falta ?? ["tudo"])}], diferente [{string.Join(", ", mudou)}], papel {PapelDeParede.Aceso()}, serviços {servicos.Count(Servicos.Rodando)} de {servicos.Length}",
                falta is { Length: 0 } && mudou.Length == 0 && PapelDeParede.Aceso() == papel && servicos.All(Servicos.Rodando));
        }

        // 3. Apps que vêm com o Windows: remove um de verdade.
        var apps = Apps.Instalados();
        texto.AppendLine($"--    apps da lista instalados aqui: {string.Join(", ", apps.Select(a => a.Nome))}");
        if (apps is [var app, ..]) { var r = Apps.Remover(app.Id, false); Conta("remover " + app.Nome, $"{r.Estado}: {r.Mensagem}", r.Estado == "feito"); }

        Entrega("ao-vivo-2.txt", texto, ruins);
    }

    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    // Separado para a biblioteca só carregar quando o teste roda mesmo.
    static void ParaLixeira(string arquivo) => Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(arquivo, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
    static void Escreve(string arquivo, string texto) { Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!); File.WriteAllText(arquivo, texto); }
    static void Entrega(string nome, StringBuilder texto, List<string> ruins)
    {
        if (Environment.GetEnvironmentVariable("TEMPERA_RELATORIO") is { Length: > 0 } p) File.WriteAllText(Path.Combine(p, nome), texto.ToString());
        Assert.True(ruins.Count == 0, texto.ToString());
    }

    static Dictionary<string, string> Foto() => Catalogo.Todos.ToDictionary(a => a.Id, a => { try { return a.Ler(); } catch (Exception e) when (Motor.DoSistema(e)) { return "sem leitura"; } });
}
