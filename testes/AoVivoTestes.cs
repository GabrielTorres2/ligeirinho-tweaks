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
        FingeJogos();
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

    /// <summary>O que os ajustes em teste prometem, conferido no Windows e não só no registro.</summary>
    /// <summary>Mexe na placa de vídeo DESTE PC, no histórico de verdade. Só roda quando alguém pede pelo nome do nível, com o dono do PC de acordo e o app fechado.</summary>
    [Fact] public void OverclockDeVerdade()
    {
        var nivel = Environment.GetEnvironmentVariable("TEMPERA_OVERCLOCK");
        Assert.SkipUnless(Overclock.Niveis.Any(n => n.Id == nivel), "Só com TEMPERA_OVERCLOCK=forte ou insano.");
        // Cada linha vai direto para o disco: se o PC travar, dá para ver em que degrau foi.
        using var log = new StreamWriter(new FileStream(Path.Combine(Environment.GetEnvironmentVariable("TEMPERA_RELATORIO")!, "overclock-real.txt"), FileMode.Create, FileAccess.Write, FileShare.Read, 4096, FileOptions.WriteThrough)) { AutoFlush = true };
        void Nota(string t) => log.WriteLine($"{DateTime.Now:HH:mm:ss.f} {t}");
        var de = new Bancada();
        var b = de with
        {
            Escrever = v => { de.Escrever(v); Nota($"escreveu {v}, leu {de.Ler()}"); },
            Rodar = (m, folgado, s) => { var r = de.Rodar(m, folgado, s); var o = de.Olhar(); Nota($"{(m ? "memoria" : folgado ? "folgado" : "nucleo")} {r.Item1:0.00} certo={r.Item2} {o.Nucleo}/{o.Memoria} MHz {o.Temp}C freios=0x{o.Freios:x} uso={o.Uso}"); return r; },
        };
        var d = new Diario(Preferencias.PastaPadrao);
        Nota($"margem {de.Margem()} | agora {de.Ler()} | impedimento {new Overclock(null!, d, Preferencias.PastaPadrao, b).Impedimento() ?? "nenhum"}");
        var texto = "";
        var (r, a) = new Overclock(new Motor(d, id => Overclock.Achar(id, b)), d, Preferencias.PastaPadrao, b).Buscar(nivel!, x => { if (x.Texto != texto) Nota($"== {texto = x.Texto}"); }, TestContext.Current.CancellationToken);
        Nota($"resultado {r}"); Nota($"achado {a?.ToString() ?? "nenhum"} | placa ficou em {de.Ler()}");
        Assert.NotEqual("incompativel", r.Estado);
    }

    [Fact] public void LaboratorioDeVerdade()
    {
        Assert.SkipUnless(Environment.UserName == "WDAGUtilityAccount", "Só na Área Restrita do Windows.");
        var pasta = Directory.CreateTempSubdirectory("tempera-vivo").FullName;
        var diario = new Diario(pasta);
        var motor = new Motor(diario, id => Catalogo.Achar(id) ?? Inicio.Achar(id));
        var texto = new StringBuilder(); var ruins = new List<string>();
        void Conta(string id, string o, bool certo) { texto.AppendLine($"{(certo ? "ok   " : "RUIM ")} {id}: {o}"); if (!certo) ruins.Add(id); }

        // 1. Prioridade: o Windows abre o jogo (aqui, um programa qualquer com o nome dele) já na prioridade pedida?
        var jogo = FingeJogos();
        ProcessPriorityClass Abre() { using var p = Process.Start(new ProcessStartInfo(jogo, "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true })!; try { return p.PriorityClass; } finally { p.Kill(); p.WaitForExit(); } }
        var (antes, ligou) = (Abre(), motor.Aplicar("t-fivem", "3", false)); var durante = Abre();
        var desfez = motor.Desfazer(diario.Ativa("t-fivem")?.Id ?? 0); var depois = Abre();
        using (var sobrou = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + Path.GetFileName(jogo)))
            Conta("prioridade", $"{antes}, ligada {ligou.Estado} {durante}, desfeita {desfez.Estado} {depois}, sobrou chave {sobrou is not null}", (antes, durante, depois, sobrou is null) == (ProcessPriorityClass.Normal, ProcessPriorityClass.High, ProcessPriorityClass.Normal, true));

        // 2. Memória em espera: o número tem que cair de verdade.
        var r = Laboratorio.EsvaziarEspera(false);
        Conta("memória em espera", $"{r.Estado}: {r.Mensagem}", r.Estado == "feito");

        // 3. Área de trabalho: fecha, fica fechada, e volta com a mesma permissão de antes.
        var (mesa, eu) = (Elevado("explorer"), Environment.IsPrivilegedProcess);
        var fechou = Laboratorio.FecharMesa(); Thread.Sleep(4000);
        var fechada = Process.GetProcessesByName("explorer").Length;
        var abriu = Laboratorio.AbrirMesa(); Thread.Sleep(4000);
        Conta("área de trabalho", $"teste elevado {eu}; explorer elevado {mesa}; fechou {fechou}, depois de 4 s havia {fechada}; abriu {abriu}, elevado {Elevado("explorer")}", fechou && fechada == 0 && abriu && Elevado("explorer") == mesa);

        // O Modo MAX inteiro com o jogo de mentira na tela, e o app morrendo no meio.
        var aberto = false; var efeitos = new Efeitos { Aberto = _ => aberto };
        motor.Aplicar("t-explorer", "1", false);
        var max = new Max(motor, diario, pasta, _ => { }, efeitos);
        max.Ligar("outro", [], false); max.Olhar(); var espera = Process.GetProcessesByName("explorer").Length;
        aberto = true; max.Olhar(); Thread.Sleep(2000); var jogando = Process.GetProcessesByName("explorer").Length;
        var falta = new Max(motor, diario, pasta, _ => { }, efeitos).Recuperar(); Thread.Sleep(2000);
        Conta("max sem área de trabalho", $"explorer esperando o jogo {espera}, jogando {jogando}, depois {Process.GetProcessesByName("explorer").Length}; faltou [{string.Join(", ", falta ?? ["tudo"])}]", espera > 0 && jogando == 0 && Process.GetProcessesByName("explorer").Length > 0 && falta is { Length: 0 });
        motor.DesfazerTudo();

        // 4. Serviços de uma vez, e a volta.
        var parados = Servicos.SoQuandoPrecisar(motor, false);
        Conta("serviços", string.Join("; ", parados.Select(x => $"{x.Nome} {x.Estado}")), parados.Length > 0 && parados.All(x => x.Estado == "feito") && !parados.Any(x => x.Id.EndsWith("Spooler")));
        var volta = motor.DesfazerTudo();
        Conta("serviços de volta", $"{volta.Count(x => x.Estado == "feito")} de {volta.Length}", volta.Length == parados.Length && volta.All(x => x.Estado == "feito"));
        Entrega("ao-vivo-3.txt", texto, ruins);
    }

    /// <summary>Um atalho do Valorant e um executável com o nome do FiveM, para os ajustes de prioridade existirem num Windows vazio.</summary>
    static string FingeJogos()
    {
        Escreve(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), @"Riot Games\VALORANT.lnk"), "");
        var jogo = Path.Combine(Local, @"FiveM\FiveM.app\data\cache\subprocess\FiveM_b1_GTAProcess.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(jogo)!);
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), jogo, true);
        return jogo;
    }
    static bool? Elevado(string programa)
    {
        foreach (var p in Process.GetProcessesByName(programa))
            using (p) if (OpenProcessToken(p.Handle, 8, out var t) && GetTokenInformation(t, 20, out var sim, 4, out _)) return sim != 0;   // TokenElevation
        return null;
    }
    [System.Runtime.InteropServices.DllImport("advapi32")] static extern bool OpenProcessToken(nint p, uint acesso, out nint token);
    [System.Runtime.InteropServices.DllImport("advapi32")] static extern bool GetTokenInformation(nint t, int qual, out uint d, uint tam, out uint n);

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
