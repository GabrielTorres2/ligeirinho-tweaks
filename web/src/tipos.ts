export interface Leitura {
  t: number
  cpu: { temp: number | null; uso: number | null; clock: number | null; watts: number | null }
  gpu: null | { nome: string; temp: number | null; ponto: number | null; uso: number | null; clock: number | null; clockMem: number | null; watts: number | null; rpm: number[]; vramUsadaMb: number | null; vramTotalMb: number | null }
  ram: { usadaGb: number | null; totalGb: number | null }
  discos: { nome: string; temp: number | null; usoAtividade: number | null; ocupado: number | null }[]
  ventoinhas: { nome: string; rpm: number }[]
}
export interface Hardware {
  cpu: null | { nome: string; nucleos: number | null; threads: number | null }
  gpus: { nome: string; driver: string | null }[]
  ram: { pentes: { slot: string; gb: number; mhz: number | null; mhzNominal: number | null }[]; slots: number | null; tipo: string | null }
  placa: { fabricante: string | null; modelo: string | null }
  discos: { nome: string; gb: number; tipo: string | null }[]
  notebook: boolean
  pawnIo: string | null
  admin: boolean
}
export interface Sistema {
  windows: { integridadeMemoria: boolean | null }
  telas: { nome: string; largura: number; altura: number; hz: number; hzMax: number; principal: boolean; placa: string }[]
}
export type Perfil = 'competitivo' | 'equilibrado' | 'economia'
/** Além dos perfis da tela inicial, os botões das telas Resposta e Internet. */
export type Objetivo = Perfil | 'resposta' | 'internet' | 'fivem' | 'testes'
export interface Ajuste {
  id: string; area: string; nome: string; explica: string; risco: string; reinicia: boolean; impedimento: string | null
  valor: string | null; rotulo: string | null; opcoes: { valor: string; rotulo: string }[]; perfis: Record<Objetivo, string | null>
}
export interface Exame { ajustes: Ajuste[]; disco: { letra: string; livre: number; total: number } | null; fraco: string[] }
export interface Medida { id: string; nome: string; explica: string; marcada: boolean; aviso: string | null; bytes: number; arquivos: number; nota: string | null }
export interface AppInicio { id: string; nome: string; fabricante: string | null; ligado: boolean; impacto: 'alto' | 'medio' | 'baixo' | null; aviso: string | null; travado: boolean; icone: string | null; escondido: boolean; dispensavel: boolean }
export interface AppExtra { id: string; nome: string; explica: string }
export interface Mudanca {
  id: number; nome: string; quando: string; antesRotulo: string; depoisRotulo: string
  situacao: 'pendente' | 'aplicado' | 'falhou' | 'desfeito' | 'permanente'; ativa: boolean; reinicia: boolean
}
/** `testes`: os que estão valendo agora, ou nulo se falta reiniciar. */
export interface Diario { simulacao: boolean; ilegivel: boolean; testes: string[] | null; itens: Mudanca[] }
export interface Resultado { id: string; nome: string; estado: 'feito' | 'igual' | 'simulado' | 'incompativel' | 'falhou'; antes: string | null; depois: string | null; mensagem: string | null; reinicia: boolean; bytes: number }
export interface Aparencia {
  intensidade: number; desfoque: number; transparencia: number; destaque: string
  barra: 'esquerda' | 'direita' | 'cima'; cena: 'auto' | 'leve'; fundo: string | null
}
export type Escolha = 'nada' | 'frear' | 'fechar'
export interface Programa { id: string; nome: string; memoria: number; reservada: number; cpu: number; processos: number; protegido: string | null; escolha: Escolha; icone: string | null }
export interface Ganho { id: string; tamanho: 'grande' | 'medio' | 'pequeno'; titulo: string; texto: string; link: string | null; tela: Area | null }
export interface EstadoJogo { automatico: boolean; jogo: string | null; freados: string[]; fechados: string[]; memoria: number; simulacao: boolean }
export interface MedidaFps { quando: string; jogo: string; fps: number; baixo: number; resposta: number | null; placa: number | null; compondo: boolean; quadros: number; forca: number | null; testes?: string[] | null }
export interface Demora { ms: number | null; oscila: number | null; perdidos: number; enviados: number }
export interface MedidaRede {
  quando: string; placa: { nome: string; semFio: boolean; mbps: number } | null; roteador: Demora; internet: Demora
  desce: number | null; sobe: number | null; descendo: Demora; subindo: Demora; usadoMb: number; dns: { valor: string; nome: string; ms: number | null; atual: boolean }[]
}
export interface Periferico { tipo: 'mouse' | 'teclado'; nome: string; ms: number }
export interface Fase { medida: 'rede' | 'fps'; fase: string | null; nome: string | null }
export interface ItemMax { id: string; nome: string; memoria: number; processos: number; protegido: string | null; manter: boolean; icone: string | null }
export type JogoMax = 'valorant' | 'fivem' | 'outro'
export interface PlanoMax { programas: ItemMax[]; telas: number; papel: boolean; servicos: string[]; jogos: JogoMax[]; defender: boolean | null }
export interface EstadoMax { fase: 'espera' | 'jogando' | null; jogo: JogoMax | null; fechados: number; memoria: number; telas: number; servicos: number; ajustes: number; ficaram: string[] }
export interface ItemDoJogo { nome: string; agora: string; ideal: string; certo: boolean; onde: string }
/** `ativo`: o overclock que está ligado, em palavras; `numero`: a linha dele em Desfazer; `aprovado`: o que já passou nas provas e liga na hora. */
export interface Placa { impedimento: string | null; ativo: string | null; numero: number | null; aprovado: string | null }
export interface Andamento { texto: string; parte: number; temp: number; nucleo: number; memoria: number }
export interface Achado { nucleoDe: number; nucleoPara: number; memoriaDe: number; memoriaPara: number; temp: number; ganhoNucleo: number | null; ganhoMemoria: number | null }
/** `nollie`: controladores em que o app troca a cor; `windows`: aparelhos em que o Windows troca; `dono`: programa aberto que manda nas luzes. */
export interface Luzes { nollie: number; windows: string[]; telaDoWindows: boolean; dono: string | null; cor: string | null; brilho: number; limitada: boolean }
/** `pct`: a velocidade agora; `pedido`: a que a pessoa escolheu, ou nulo no automático. */
export interface Vento { id: string; nome: string; min: number; pct: number; rpm: number | null; temp: number | null; pedido: number | null }
export interface Ventos { itens: Vento[]; falta: 'lendo' | 'pawnio' | 'chip' | null }
/** `nova`: a versão que saiu, ou nulo se esta já é a última. */
export interface Versao { atual: string; nova: string | null }
export type Area = 'inicio' | 'max' | 'jogos' | 'overclock' | 'luzes' | 'resposta' | 'internet' | 'limpeza' | 'programas' | 'ajustes' | 'monitor' | 'tempo' | 'aparencia'
