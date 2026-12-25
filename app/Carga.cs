using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Tempera;

/// <summary>O driver de vídeo caiu e voltou no meio da conta. É o sinal mais claro de overclock alto demais.</summary>
public class DriverCaiu() : IOException("O driver de vídeo reiniciou.");

/// <summary>
/// Faz a placa de vídeo trabalhar de verdade e confere o resultado: a mesma conta tem que dar sempre a mesma resposta.
/// Direct3D 11 puro, que já vem no Windows. A ordem das funções vem do cabeçalho d3d11.h.
/// </summary>
public sealed unsafe partial class Carga : IDisposable
{
    // Núcleo: muita conta e pouca memória. Memória: escreve um padrão em 256 MB, lê de volta e conta cada diferença.
    const string Programa = """
        cbuffer C : register(b0) { uint semente, voltas, r0, r1; };
        RWByteAddressBuffer Soma : register(u0);
        RWByteAddressBuffer Mem : register(u1);
        [numthreads(256, 1, 1)] void Nucleo(uint3 id : SV_DispatchThreadID) {
          uint h = id.x * 2654435761u ^ semente;
          float4 a = float4(h & 1023, (h >> 10) & 1023, (h >> 20) & 1023, 512) / 1024.0, b = a.wzyx + 0.5;
          uint4 k = uint4(h, h * 3, h * 5, h * 7);
          [loop] for (uint i = 0; i < voltas; i++) {
            a = frac(mad(a, b, 0.37)); b = frac(mad(b, a.yzwx, 0.21)) + 0.25;
            k = k * 1664525u + 1013904223u; k ^= k.yzwx >> 5;
          }
          uint4 r = asuint(a) ^ asuint(b) ^ k; uint x;
          Soma.InterlockedAdd(0, r.x ^ r.y, x); Soma.InterlockedAdd(4, r.z ^ r.w, x);
        }
        uint4 Padrao(uint e) { uint h = (e ^ semente) * 2654435761u; return uint4(h, ~h, h ^ 0xA5A5A5A5u, h * 7); }
        [numthreads(256, 1, 1)] void Escreve(uint3 id : SV_DispatchThreadID) { [unroll] for (uint i = 0; i < 4; i++) { uint e = id.x * 64 + i * 16; Mem.Store4(e, Padrao(e)); } }
        [numthreads(256, 1, 1)] void Confere(uint3 id : SV_DispatchThreadID) {
          uint ruins = 0; [unroll] for (uint i = 0; i < 4; i++) { uint e = id.x * 64 + i * 16; ruins += any(Mem.Load4(e) != Padrao(e)) ? 1 : 0; }
          if (ruins) { uint x; Soma.InterlockedAdd(0, ruins, x); }
        }
        """;
    const uint Nvidia = 0x10DE;
    const int Fila = 3, Repete = 8;

    nint _dev, _ctx, _nucleo, _escreve, _confere, _soma, _mem, _somaV, _memV, _cb;
    readonly nint[] _volta = new nint[Fila];
    uint _blocosMem;
    /// <summary>Tamanho do trabalho e a resposta certa, tirados com a placa na velocidade de fábrica.</summary>
    public (uint Voltas, (uint, uint) Certo)? Regua { get; set; }
    uint _voltas;

    /// <param name="imaginaria">Usa o processador no lugar da placa (WARP). É assim que o teste automático roda sem placa.</param>
    public Carga(bool imaginaria = false, uint memoriaMb = 256)
    {
        try
        {
            var placa = imaginaria ? 0 : PlacaNvidia();
            uint nivel = 0xb000; nint d, c;
            Ver(D3D11CreateDevice(placa, imaginaria ? 5 : 0, 0, 0, &nivel, 1, 7, &d, null, &c));
            (_dev, _ctx) = (d, c);
            if (placa != 0) Soltar(ref placa);
            _nucleo = Compilar("Nucleo"); _escreve = Compilar("Escreve"); _confere = Compilar("Confere");
            _soma = Buffer(16, 0, 0x80, 0, 0x20); _somaV = Vista(_soma, 4);
            _mem = Buffer(memoriaMb << 20, 0, 0x80, 0, 0x20); _memV = Vista(_mem, memoriaMb << 18);
            _blocosMem = (memoriaMb << 20) / (64 * 256);
            _cb = Buffer(16, 0, 4, 0, 0);
            for (var i = 0; i < Fila; i++) _volta[i] = Buffer(16, 3, 0, 0x20000, 0);
        }
        catch { Dispose(); throw; }
    }

    /// <summary>Trabalha pelo tempo pedido. Devolve quantas voltas por segundo deu e se toda conta bateu.</summary>
    /// <param name="folgado">Carga em soquinhos: com pouco esforço a placa sobe ao ritmo mais alto, e é ali que muito overclock cai.</param>
    public (double PorSegundo, bool Certo) Rodar(bool memoria, bool folgado, double segundos)
    {
        if (!memoria && Regua is null) Calibrar();
        _voltas = Regua?.Voltas ?? 64;
        var t = System.Diagnostics.Stopwatch.StartNew();
        int enviados = 0, lidos = 0; var certo = true;
        while (certo && (t.Elapsed.TotalSeconds < segundos || lidos < enviados))
        {
            var acabou = t.Elapsed.TotalSeconds >= segundos;
            if (!acabou && enviados - lidos < Fila) { Enviar(memoria, _volta[enviados++ % Fila]); if (folgado) Thread.Sleep(3); continue; }
            certo = Ler(_volta[lidos++ % Fila]) == (memoria ? (0u, 0u) : Regua!.Value.Certo);
        }
        return (lidos / t.Elapsed.TotalSeconds, certo);
    }

    /// <summary>Acha um tamanho de trabalho que a placa termina rápido, para a tela não travar, e guarda a resposta certa.</summary>
    void Calibrar()
    {
        for (_voltas = 64; ; _voltas *= 2)
        {
            var t = System.Diagnostics.Stopwatch.StartNew();
            Enviar(false, _volta[0]); Ler(_volta[0]);
            if (t.ElapsedMilliseconds >= 25 || _voltas >= 1 << 16) break;
        }
        Enviar(false, _volta[0]);
        var certo = Ler(_volta[0]);
        // Se nem na velocidade de fábrica a conta repete, a placa já está instável.
        for (var i = 0; i < 5; i++) { Enviar(false, _volta[0]); if (Ler(_volta[0]) != certo) throw new InvalidDataException("A placa já erra conta na velocidade de fábrica."); }
        Regua = (_voltas, certo);
    }

    void Enviar(bool memoria, nint volta)
    {
        var zero = stackalloc uint[4]; new Span<uint>(zero, 4).Clear();
        ((delegate* unmanaged<nint, nint, uint*, void>)Fn(_ctx, 51))(_ctx, _somaV, zero);   // ClearUnorderedAccessViewUint
        var vistas = stackalloc nint[2] { _somaV, _memV }; var cb = _cb;
        ((delegate* unmanaged<nint, uint, uint, nint*, uint*, void>)Fn(_ctx, 68))(_ctx, 0, 2, vistas, null);   // CSSetUnorderedAccessViews
        ((delegate* unmanaged<nint, uint, uint, nint*, void>)Fn(_ctx, 71))(_ctx, 0, 1, &cb);                   // CSSetConstantBuffers
        var dados = stackalloc uint[4] { 0, _voltas, 0, 0 };
        for (uint i = 1; i <= Repete; i++)
        {
            dados[0] = i * 7919;
            ((delegate* unmanaged<nint, nint, uint, nint, void*, uint, uint, void>)Fn(_ctx, 48))(_ctx, _cb, 0, 0, dados, 0, 0);   // UpdateSubresource
            if (memoria) { Despachar(_escreve, _blocosMem); Despachar(_confere, _blocosMem); } else Despachar(_nucleo, 256);
        }
        ((delegate* unmanaged<nint, nint, nint, void>)Fn(_ctx, 47))(_ctx, volta, _soma);   // CopyResource
        ((delegate* unmanaged<nint, void>)Fn(_ctx, 111))(_ctx);                            // Flush
    }

    void Despachar(nint programa, uint blocos)
    {
        ((delegate* unmanaged<nint, nint, nint, uint, void>)Fn(_ctx, 69))(_ctx, programa, 0, 0);   // CSSetShader
        ((delegate* unmanaged<nint, uint, uint, uint, void>)Fn(_ctx, 41))(_ctx, blocos, 1, 1);     // Dispatch
    }

    (uint, uint) Ler(nint volta)
    {
        var m = stackalloc nint[2];   // D3D11_MAPPED_SUBRESOURCE: ponteiro e dois tamanhos
        Ver(((delegate* unmanaged<nint, nint, uint, uint, uint, nint*, int>)Fn(_ctx, 14))(_ctx, volta, 0, 1, 0, m));   // Map espera a placa terminar
        var r = (((uint*)m[0])[0], ((uint*)m[0])[1]);
        ((delegate* unmanaged<nint, nint, uint, void>)Fn(_ctx, 15))(_ctx, volta, 0);   // Unmap
        // Com o driver caído, o Map pode "dar certo" e devolver zeros: quem sabe a verdade é o dispositivo.
        Ver(((delegate* unmanaged<nint, int>)Fn(_dev, 39))(_dev));   // GetDeviceRemovedReason
        return r;
    }

    nint Compilar(string entrada)
    {
        var texto = System.Text.Encoding.ASCII.GetBytes(Programa); nint blob, erro = 0;
        fixed (byte* p = texto)
        {
            var r = D3DCompile(p, (nuint)texto.Length, null, 0, 0, entrada, "cs_5_0", 1 << 15, 0, &blob, &erro);   // otimização 3
            if (erro != 0) { if (r < 0) System.Diagnostics.Debug.WriteLine(Marshal.PtrToStringAnsi(((delegate* unmanaged<nint, nint>)Fn(erro, 3))(erro))); Soltar(ref erro); }
            Ver(r);
        }
        try
        {
            nint cs; Ver(((delegate* unmanaged<nint, nint, nuint, nint, nint*, int>)Fn(_dev, 18))(_dev, ((delegate* unmanaged<nint, nint>)Fn(blob, 3))(blob), ((delegate* unmanaged<nint, nuint>)Fn(blob, 4))(blob), 0, &cs));
            return cs;
        }
        finally { Soltar(ref blob); }
    }

    nint Buffer(uint bytes, uint uso, uint ligacao, uint cpu, uint outros)
    {
        var d = stackalloc uint[6] { bytes, uso, ligacao, cpu, outros, 0 }; nint b;
        Ver(((delegate* unmanaged<nint, uint*, void*, nint*, int>)Fn(_dev, 3))(_dev, d, null, &b));   // CreateBuffer
        return b;
    }

    nint Vista(nint recurso, uint quantos)
    {
        var d = stackalloc uint[5] { 39, 1, 0, quantos, 1 }; nint v;   // R32_TYPELESS, buffer, do começo, tudo, "raw"
        Ver(((delegate* unmanaged<nint, nint, uint*, nint*, int>)Fn(_dev, 8))(_dev, recurso, d, &v));   // CreateUnorderedAccessView
        return v;
    }

    static nint PlacaNvidia()
    {
        var iid = new Guid(0x770aae78, 0xf26f, 0x4dba, 0xa8, 0x29, 0x25, 0x3c, 0x83, 0xd1, 0xb3, 0x87); nint fabrica;
        Ver(CreateDXGIFactory1(&iid, &fabrica));
        try
        {
            var desc = stackalloc byte[312];   // DXGI_ADAPTER_DESC1: 256 de nome, depois o fabricante
            for (uint i = 0; ; i++)
            {
                nint a; if (((delegate* unmanaged<nint, uint, nint*, int>)Fn(fabrica, 12))(fabrica, i, &a) != 0) throw new InvalidDataException("O Windows não achou a placa NVIDIA.");   // EnumAdapters1
                if (((delegate* unmanaged<nint, byte*, int>)Fn(a, 10))(a, desc) == 0 && *(uint*)(desc + 256) == Nvidia) return a;   // GetDesc1
                Soltar(ref a);
            }
        }
        finally { Soltar(ref fabrica); }
    }

    static void Ver(int r)
    {
        if (r is unchecked((int)0x887A0005) or unchecked((int)0x887A0006) or unchecked((int)0x887A0007) or unchecked((int)0x887A0020)) throw new DriverCaiu();   // removido, travado, reiniciado, erro interno
        if (r < 0) throw new Win32Exception(r);
    }
    static nint Fn(nint o, int i) => ((nint*)*(nint*)o)[i];
    static void Soltar(ref nint o) { if (o != 0) ((delegate* unmanaged<nint, uint>)Fn(o, 2))(o); o = 0; }

    public void Dispose()
    {
        foreach (ref var v in _volta.AsSpan()) Soltar(ref v);
        Soltar(ref _cb); Soltar(ref _somaV); Soltar(ref _memV); Soltar(ref _soma); Soltar(ref _mem);
        Soltar(ref _nucleo); Soltar(ref _escreve); Soltar(ref _confere); Soltar(ref _ctx); Soltar(ref _dev);
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport("d3d11")] private static partial int D3D11CreateDevice(nint placa, int tipo, nint modulo, uint opcoes, uint* niveis, uint quantos, uint sdk, nint* dev, uint* nivel, nint* ctx);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport("dxgi")] private static partial int CreateDXGIFactory1(Guid* iid, nint* fabrica);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] [LibraryImport("d3dcompiler_47", StringMarshalling = StringMarshalling.Utf8)] private static partial int D3DCompile(byte* texto, nuint tam, string? nome, nint macros, nint inclui, string entrada, string alvo, uint op1, uint op2, nint* codigo, nint* erros);
}
