import { create } from 'zustand'
import type { Item } from './regras.ts'
import type { Achado, Andamento, AppExtra, AppInicio, Aparencia, Area, Diario, EstadoJogo, EstadoMax, Exame, Fase, Ganho, Hardware, ItemDoJogo, JogoMax, Leitura, Luzes, Medida, MedidaFps, MedidaRede, Perfil, Periferico, Placa, PlanoMax, Programa, Resultado, Sistema, Ventos, Versao } from './tipos.ts'

interface Estado {
  conectado: boolean
  hardware: Hardware | null; sistema: Sistema | null; leitura: Leitura | null; historico: Leitura[]
  exame: Exame | null; limpeza: Medida[] | null; inicio: AppInicio[] | null; apps: AppExtra[] | null; diario: Diario | null
  programas: Programa[] | null; ganhos: Ganho[] | null; jogo: EstadoJogo | null; fps: MedidaFps[]; rede: MedidaRede | null; fase: Fase | null; entrada: Periferico[] | null; mouse: { agora: number; maximo: number } | null; tela: number
  plano: PlanoMax | null; max: EstadoMax | null; valorant: ItemDoJogo[]
  placa: Placa | null; andamento: Andamento | null; achado: Achado | null; nivel: 'forte' | 'insano'
  luzes: Luzes | null; ventos: Ventos | null; versao: Versao | null
  aparencia: Aparencia
  janela: { foco: boolean; minimizada: boolean; maximizada: boolean }
  erro: string | null
  area: Area
  // Escolhas da pessoa antes de apertar o botão
  perfil: Perfil; fora: Record<string, boolean>; limpar: Record<string, boolean>; restaurar: boolean; remover: Record<string, boolean>
  aba: 'abrem' | 'escondidos' | 'vieram'; abaJogo: 'geral' | 'fivem' | 'valorant' | 'testes'; jogoMax: JogoMax | null; foco: string | null
  // Tarefa em andamento: o pedido fica guardado para poder repetir "de verdade" depois da simulação
  pedido: { id: Id; p?: object; itens: Item[] } | null
  ocupado: boolean
  passos: Record<string, Resultado | null>
  retorno: { simulacao: boolean; itens: Resultado[] } | null
}

export const PADRAO: Aparencia = { intensidade: 70, desfoque: 6, transparencia: 80, destaque: '#C6EE3A', barra: 'cima', cena: 'auto', fundo: null }

export const useApp = create<Estado>(() => ({
  conectado: false, hardware: null, sistema: null, leitura: null, historico: [], exame: null, limpeza: null, inicio: null, apps: null, diario: null,
  programas: null, ganhos: null, jogo: null, fps: [], rede: null, fase: null, entrada: null, mouse: null, tela: 0, plano: null, max: null, valorant: [],
  placa: null, andamento: null, achado: null, nivel: 'forte', luzes: null, ventos: null, versao: null,
  aparencia: PADRAO, janela: { foco: true, minimizada: false, maximizada: false }, erro: null, area: 'inicio',
  perfil: 'equilibrado', fora: {}, limpar: {}, restaurar: true, remover: {}, aba: 'abrem', abaJogo: 'geral', jogoMax: null, foco: null, pedido: null, ocupado: false, passos: {}, retorno: null,
}))
const { setState: por, getState: ver } = useApp

export function irPara(area: Area) {
  if (ver().ocupado) return
  por({ area, retorno: null, pedido: null, passos: {} })
  if (area === 'programas' && !ver().apps) enviar('apps.ler')
  if (area === 'jogos') enviar('desempenho.ler')
  if (area === 'luzes') enviar('luzes.ler')
  if (area === 'max' || area === 'programas') enviar('max.ver')
}

// ---- Ponte com o Windows. Só IDs da lista fixa; o outro lado recusa qualquer outra coisa. ----
type Id = 'app.pronto' | 'janela.minimizar' | 'janela.maximizar' | 'janela.fechar' | 'aparencia.salvar' | 'aparencia.escolherFundo' | 'aparencia.removerFundo' | 'link.abrir'
  | 'exame.fazer' | 'otimizar' | 'ajuste.mudar' | 'limpeza.executar' | 'inicio.ler' | 'inicio.mudar' | 'apps.ler' | 'apps.remover' | 'tempo.desfazer' | 'tempo.desfazerTudo' | 'modo.simulacao'
  | 'desempenho.ler' | 'programa.fechar' | 'jogo.escolher' | 'jogo.automatico' | 'fps.medir' | 'rede.medir' | 'medida.parar' | 'mouse.medir' | 'tela.confirmar' | 'max.ver' | 'max.manter' | 'max.ligar' | 'max.desligar' | 'pc.reiniciar' | 'tempo.desfazerTestes' | 'memoria.esvaziar' | 'servicos.parar' | 'placa.buscar' | 'placa.ligar' | 'pc.bios' | 'luzes.ler' | 'luzes.cor' | 'ventos.ler' | 'vento.girar'
interface WebView { postMessage(m: string): void; addEventListener(t: 'message', f: (e: MessageEvent) => void): void }
const webview = (window as unknown as { chrome?: { webview?: WebView } }).chrome?.webview

export const enviar = (id: Id, p?: object) => webview?.postMessage(JSON.stringify({ id, p }))

/** Pede algo que mexe no PC. Uma tarefa por vez; a resposta chega em `retorno`. */
export function pedir(id: Id, p?: object, itens: Item[] = []) {
  if (ver().ocupado) return
  por({ pedido: { id, p, itens }, ocupado: true, passos: {}, retorno: null })
  enviar(id, p)
}
export function valerDeVerdade() {
  const { pedido } = ver()
  enviar('modo.simulacao', { ligado: false })
  if (pedido) pedir(pedido.id, pedido.p, pedido.itens)
}
export const concluir = () => por({ pedido: null, passos: {}, retorno: null })

const MAX_HISTORICO = 300 // 5 minutos com uma leitura por segundo
let sumir = 0
function receber({ tipo, dados }: { tipo: string; dados: any }) {
  if (tipo === 'leitura') por(s => ({ leitura: dados, historico: [...s.historico.slice(1 - MAX_HISTORICO), dados] }))
  else if (tipo === 'passo') por(s => ({ passos: { ...s.passos, [dados.id]: dados.resultado } }))
  else if (tipo === 'resultado') por({ retorno: dados, ocupado: false })
  else if (tipo === 'erro') { por({ erro: dados, ocupado: false }); clearTimeout(sumir); sumir = window.setTimeout(() => por({ erro: null }), 8000) }
  // A ordem fica a da primeira leitura: a linha não pode fugir de baixo do ponteiro quando muda de lado.
  else if (tipo === 'inicio') por(s => { const pos = new Map(s.inicio?.map((p, i) => [p.id, i])); return { inicio: [...dados as AppInicio[]].sort((a, b) => (pos.get(a.id) ?? 1e3) - (pos.get(b.id) ?? 1e3)) } })
  else if (tipo === 'desempenho') por(dados)
  else if (tipo === 'fps') { por({ fps: dados.itens }); if (dados.erro) receber({ tipo: 'erro', dados: dados.erro }) }
  else if (tipo === 'max') por(s => ({
    max: dados,
    ...(s.max === null && dados.fase && { area: 'max' as const }),                                       // a página recarregou no meio do jogo
    ...(!dados.fase && s.max?.fase && { retorno: null, pedido: null, ocupado: s.pedido?.id === 'max.desligar' ? false : s.ocupado }),
  }))
  else if (tipo === 'exame') por(s => ({ exame: dados, ...(!s.exame && dados.fraco.length && s.perfil === 'equilibrado' && { perfil: 'competitivo' as const }) }))   // PC apertado já começa no perfil mais forte
  else if (tipo === 'fase') por({ fase: dados.fase ? dados : null })
  else if (tipo === 'tela') por({ tela: dados.espera })
  else if (['jogo', 'plano', 'rede', 'entrada', 'mouse', 'hardware', 'sistema', 'aparencia', 'janela', 'limpeza', 'apps', 'diario', 'placa', 'andamento', 'achado', 'luzes', 'ventos', 'versao'].includes(tipo)) por({ [tipo]: dados })
}

let salvar = 0
export function mudarAparencia(a: Partial<Aparencia>) {
  por(s => ({ aparencia: { ...s.aparencia, ...a } }))
  clearTimeout(salvar)
  salvar = window.setTimeout(() => { const { fundo: _, ...p } = ver().aparencia; enviar('aparencia.salvar', p) }, 350)
}

export async function conectar() {
  if (webview) {
    por({ conectado: true })
    webview.addEventListener('message', e => receber(e.data))
    enviar('app.pronto')
  } else if (import.meta.env.DEV) {
    // Só no servidor de desenvolvimento: uma captura real do `--diagnostico`. Não entra no aplicativo.
    const c = (await import('../dev/captura.json')).default as any
    por({ conectado: true, hardware: c.hardware, sistema: c.sistema, exame: c.exame, limpeza: c.limpeza, inicio: c.inicio, apps: c.apps, diario: { simulacao: true, ilegivel: false, testes: [], itens: [] }, ...c.desempenho, plano: c.plano, placa: { impedimento: null, ativo: null, numero: null, aprovado: null }, luzes: { nollie: 1, windows: [], telaDoWindows: true, dono: null, cor: '#8C00FF', brilho: 100, limitada: false }, ventos: { itens: [{ id: 'placa-de-video', nome: 'Placa de vídeo', min: 30, pct: 60, rpm: 1890, temp: 52, pedido: 60 }], falta: 'pawnio' }, entrada: c.entrada, rede: c.rede, jogo: { automatico: false, jogo: null, freados: [], fechados: [], memoria: 0, simulacao: true } })
    receber({ tipo: 'leitura', dados: c.leitura })
    ;(window as any).app = useApp
  }
}
