using System.ComponentModel;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Security;

namespace Tempera;

public record Opcao(string Valor, string Rotulo);

/// <summary>Um ajuste do Windows: como ler, como escrever e o que ele faz, em uma frase.</summary>
public record Ajuste(string Id, string Area, string Nome, string Explica, Func<string> Ler, Action<string> Escrever)
{
    public const string Ausente = "ausente";   // o valor não existe no registro: desfazer é apagar, não escrever zero

    public string Risco { get; init; } = "Risco baixo.";
    public bool Reinicia { get; init; }
    /// <summary>Motivo para não mexer neste PC, ou nulo se é compatível.</summary>
    public Func<string?> Impedimento { get; init; } = () => null;
    public Func<Opcao[]> Opcoes { get; init; } = () => [new("1", "Ligado"), new("0", "Desligado")];
    /// <summary>Traduz o estado cru no valor equivalente da lista (ex.: ausente vale o padrão do Windows).</summary>
    public Func<string, string> Normal { get; init; } = v => v;
    /// <summary>Valor que cada perfil pede; nulo = o perfil não mexe neste ajuste.</summary>
    public Func<string, string?> Perfil { get; init; } = _ => null;
    /// <summary>O diário fica na pasta do usuário: ao desfazer, só entra valor que este ajuste reconhece.</summary>
    public Func<string, bool>? Aceita { get; init; }

    public string Rotulo(string valor) => Opcoes().FirstOrDefault(o => o.Valor == Normal(valor))?.Rotulo ?? Outro(Normal(valor));
    /// <summary>Nome do valor que não está na lista. Nos consertos, a lista só tem o estado certo: o app conta o que está errado, mas não oferece estragar.</summary>
    public Func<string, string> Outro { get; init; } = _ => "Personalizado";
    public bool ValorSeguro(string valor) => Aceita?.Invoke(valor) ?? valor == Ausente || Opcoes().Any(o => o.Valor == valor);
}

/// <summary>Estados: feito, igual, simulado, incompativel, falhou.</summary>
public record Resultado(string Id, string Nome, string Estado, string? Antes, string? Depois, string? Mensagem, bool Reinicia = false)
{
    public long Bytes { get; init; }
}

/// <summary>A regra de ouro num lugar só: lê, guarda, aplica, relê, confere, e sabe voltar.</summary>
public class Motor(Diario diario, Func<string, Ajuste?> achar)
{
    readonly Lock _vez = new();

    public Resultado Aplicar(string alvo, string valor, bool simulacao)
    {
        lock (_vez)
        {
            if (achar(alvo) is not { } a) return new(alvo, alvo, "falhou", null, null, "Esse item não existe mais.");
            try
            {
                if (a.Impedimento() is { } motivo) return new(alvo, a.Nome, "incompativel", null, null, motivo);
                if (a.Opcoes().All(o => o.Valor != valor)) return new(alvo, a.Nome, "falhou", null, null, "Valor fora da lista.");
                var antes = a.Ler();
                string de = a.Rotulo(antes), para = a.Rotulo(valor);
                if (a.Normal(antes) == valor) return new(alvo, a.Nome, "igual", de, para, "Já estava assim.");
                if (simulacao) return new(alvo, a.Nome, "simulado", de, para, "Simulação: nada foi alterado.", a.Reinicia);

                var anterior = diario.Ativa(alvo);
                var m = diario.Anotar(anterior is null
                    ? new Mudanca(0, alvo, a.Nome, DateTimeOffset.Now, antes, valor, de, para, Situacao.Pendente, a.Reinicia)
                    : anterior with { Quando = DateTimeOffset.Now, Depois = valor, DepoisRotulo = para, Situacao = Situacao.Pendente });
                var erro = Tentar(a, valor);
                if (erro is null)
                {
                    diario.Anotar(m with { Situacao = valor == m.Antes ? Situacao.Desfeito : Situacao.Aplicado });
                    return new(alvo, a.Nome, "feito", de, para, a.Reinicia ? "Conferido. Vale depois de reiniciar o PC." : "Aplicado e conferido.", a.Reinicia);
                }
                // Não pegou: volta ao que estava. Se nem isso der, fica pendente na Máquina do Tempo.
                if (Tentar(a, antes) is null) diario.Anotar(anterior ?? m with { Situacao = Situacao.Falhou });
                return new(alvo, a.Nome, "falhou", de, para, erro);
            }
            catch (Exception e) when (DoSistema(e)) { return new(alvo, a.Nome, "falhou", null, null, Explicar(e)); }
        }
    }

    public Resultado Desfazer(int id)
    {
        lock (_vez)
        {
            if (diario.Itens.FirstOrDefault(m => m.Id == id && m.Ativa) is not { Antes: { } antes } m) return new($"{id}", "Mudança", "falhou", null, null, "Essa mudança já foi desfeita.");
            if (achar(m.Alvo) is not { } a || !a.ValorSeguro(antes)) return new(m.Alvo, m.Nome, "falhou", null, null, "O valor guardado não serve mais neste Windows.");
            if (Tentar(a, antes) is { } erro) return new(m.Alvo, m.Nome, "falhou", m.DepoisRotulo, m.AntesRotulo, erro);
            diario.Anotar(m with { Quando = DateTimeOffset.Now, Situacao = Situacao.Desfeito });
            return new(m.Alvo, m.Nome, "feito", m.DepoisRotulo, m.AntesRotulo, "Voltou ao valor original.", m.Reinicia);
        }
    }

    /// <summary>Da mais nova para a mais velha. Uma falha não impede as outras.</summary>
    public Resultado[] DesfazerTudo() => [.. diario.Itens.Where(m => m.Ativa).Reverse().Select(m => Desfazer(m.Id))];

    public Resultado[] DesfazerTestes() => [.. diario.Itens.Where(m => m.Ativa && m.Alvo.StartsWith(Laboratorio.Marca)).Reverse().Select(m => Desfazer(m.Id))];

    static string? Tentar(Ajuste a, string valor)
    {
        try
        {
            if (a.Ler() == valor) return null;
            a.Escrever(valor);
            return a.Ler() == valor ? null : "O Windows não aceitou essa mudança.";
        }
        catch (Exception e) when (DoSistema(e)) { return Explicar(e); }
    }

    internal static bool DoSistema(Exception e) =>
        e is IOException or UnauthorizedAccessException or SecurityException or Win32Exception or COMException or InvalidDataException or ManagementException;

    internal static string Explicar(Exception e) => e is EmUso ? e.Message : e is UnauthorizedAccessException or SecurityException or Win32Exception { NativeErrorCode: 5 }
        ? "Precisa abrir o app como administrador." : "O Windows recusou essa mudança.";
}

/// <summary>O programa dono da configuração está aberto e gravaria por cima. A mensagem vai para a pessoa.</summary>
public class EmUso(string mensagem) : IOException(mensagem);
