// Regras puras: plano de otimização, diagnóstico e contraste. Sem DOM, para testar com `node --test`.
import type { Ajuste, AppInicio, Leitura, Medida, MedidaFps, MedidaRede, Objetivo } from './tipos.ts'

export type Nivel = 'bom' | 'atencao' | 'grave'
export interface Diagnostico { nivel: Nivel; titulo: string; texto: string; peca?: 'cpu' | 'gpu' | 'ram' | 'disco' }

/** Limites conservadores; ficam abaixo do ponto em que fabricantes costumam reduzir o desempenho. */
export const LIMITES = { gpu: [75, 84], cpu: [80, 92], disco: [62, 72] } as const

export function diagnosticar(l: Leitura | null): Diagnostico {
  if (!l) return { nivel: 'bom', titulo: 'Examinando seu PC', texto: 'Lendo os sensores. Leva alguns segundos.' }
  const disco = Math.max(...l.discos.map(d => d.temp ?? -1), -1)
  const g = l.gpu?.temp ?? null, c = l.cpu.temp
  const ram = l.ram.usadaGb && l.ram.totalGb ? l.ram.usadaGb / l.ram.totalGb : 0

  if (g !== null && g >= LIMITES.gpu[1]) return { nivel: 'grave', peca: 'gpu', titulo: 'Placa de vídeo quente demais', texto: 'Limpe a poeira das ventoinhas e deixe espaço para o ar sair do gabinete.' }
  if (c !== null && c >= LIMITES.cpu[1]) return { nivel: 'grave', peca: 'cpu', titulo: 'Processador quente demais', texto: 'Verifique se a ventoinha do cooler está girando e limpe a poeira. Se continuar, a pasta térmica pode ter secado.' }
  if (disco >= LIMITES.disco[1]) return { nivel: 'grave', peca: 'disco', titulo: 'SSD quente demais', texto: 'Um dissipador simples ou mais fluxo de ar resolve.' }
  if (ram > 0.92) return { nivel: 'atencao', peca: 'ram', titulo: 'Memória quase cheia', texto: 'Feche programas e abas que não está usando. Com a memória cheia, os jogos engasgam.' }
  if (g !== null && g >= LIMITES.gpu[0]) return { nivel: 'atencao', peca: 'gpu', titulo: 'Placa de vídeo esquentando', texto: 'Ainda é seguro. Se passar de 84 graus com frequência, limpe a poeira.' }
  if (c !== null && c >= LIMITES.cpu[0]) return { nivel: 'atencao', peca: 'cpu', titulo: 'Processador esquentando', texto: 'Ainda é seguro, mas vale conferir a poeira no cooler.' }
  if (g === null && c === null) return { nivel: 'atencao', titulo: 'Temperatura não disponível', texto: 'Este PC não informou a temperatura das peças principais.' }
  if ((l.gpu?.uso ?? 0) > 60 || (l.cpu.uso ?? 0) > 80) return { nivel: 'bom', titulo: 'Trabalhando forte, sem sufoco', texto: 'As peças estão em uso pesado e com temperatura segura.' }
  return { nivel: 'bom', titulo: 'Seu PC está tranquilo', texto: 'Nenhuma peça passou do limite de temperatura.' }
}

const rgb = (c: [number, number, number]) => '#' + c.map(v => v.toString(16).padStart(2, '0')).join('')

export function luminancia(hex: string): number {
  const [r, g, b] = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255).map(v => (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4))
  return 0.2126 * r + 0.7152 * g + 0.0722 * b
}
export const contraste = (a: number, b: number) => (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05)

/** Menor opacidade do vidro que mantém `texto` em contraste AA sobre o pior ponto do fundo: o mais claro para texto claro, o mais escuro para texto escuro (0 a 1, em sRGB). */
export function opacidadeMinima(vidro: string, texto: string, piorFundo: number, alvo = 4.5): number {
  const lt = luminancia(texto)
  const v = [1, 3, 5].map(i => parseInt(vidro.slice(i, i + 2), 16))
  for (let a = 0; a <= 100; a++) {
    const mistura = v.map(c => Math.round(c * (a / 100) + 255 * piorFundo * (1 - a / 100)))
    if (contraste(lt, luminancia(rgb(mistura as [number, number, number]))) >= alvo) return a / 100
  }
  return 1
}

/** Clareia a cor escolhida só até ela aparecer sobre o vidro. Cor que já aparece volta igual. */
export function destaqueVisivel(cor: string, vidro = '#36383b'): string {
  const c = [1, 3, 5].map(i => parseInt(cor.slice(i, i + 2), 16))
  for (let a = 0; ; a += 5) {
    const m = rgb(c.map(v => Math.round(v + (255 - v) * (a / 100))) as [number, number, number])
    if (a >= 100 || contraste(luminancia(m), luminancia(vidro)) >= 3) return a ? m : cor
  }
}

export type Item = { id: string; tipo: 'ajuste' | 'inicio' | 'limpeza'; nome: string; explica: string; de?: string; para?: string; bytes: number }

/** O que o botão Otimizar vai fazer: só ajustes que servem neste PC e ainda não estão no valor do perfil, e só limpeza com algo para tirar. */
export function planejar(ajustes: Ajuste[], limpeza: Medida[], perfil: Objetivo, limpar: Record<string, boolean>, inicio: AppInicio[] = []): { itens: Item[]; certos: Ajuste[] } {
  const doPerfil = ajustes.filter(a => a.perfis[perfil] && !a.impedimento)
  // Quem já ligou o ajuste mais forte não recebe do Equilibrado a sugestão de voltar atrás.
  const certo = (a: Ajuste) => a.valor === a.perfis[perfil] || (perfil === 'equilibrado' && a.valor !== null && a.valor === a.perfis.competitivo)
  const abrem = inicio.filter(a => a.ligado && a.dispensavel && !a.travado).map(a => a.nome), falta = doPerfil.filter(a => !certo(a))
  const cartao = (a: Ajuste): Item => ({ id: a.id, tipo: 'ajuste', nome: a.nome, explica: a.explica, de: a.rotulo ?? '', para: a.opcoes.find(o => o.valor === a.perfis[perfil])?.rotulo ?? '', bytes: 0 })
  const programas: Item[] = abrem.length ? [{ id: 'inicio', tipo: 'inicio', nome: abrem.length === 1 ? 'Programa que abre sozinho' : 'Programas que abrem sozinhos', bytes: 0, de: abrem.length === 1 ? 'ligado' : 'ligados',
    para: `${abrem.length} a menos`, explica: `${lista(abrem)}. Sobra memória, e o PC liga mais rápido. Abra quando quiser.` }] : []
  // Primeiro o que estava estragado, depois o que mais alivia, depois o resto.
  return {
    certos: doPerfil.filter(certo),
    itens: [
      ...falta.filter(a => a.area === 'Consertos').map(cartao), ...programas, ...falta.filter(a => a.area !== 'Consertos').map(cartao),
      ...limpeza.filter(l => (limpar[l.id] ?? (l.marcada && l.bytes > 10e6)) && l.bytes > 0)   // sozinho, menos de 10 MB não vale sugerir
        .map(l => ({ id: l.id, tipo: 'limpeza' as const, nome: l.nome, explica: l.explica, bytes: l.bytes })),
    ],
  }
}

/** Até três nomes; o resto vira número. */
function lista(nomes: string[]) {
  const l = nomes.length > 4 ? [...nomes.slice(0, 3), `mais ${nomes.length - 3}`] : nomes
  return l.length > 1 ? `${l.slice(0, -1).join(', ')} e ${l[l.length - 1]}` : l[0]
}

export function manchete(itens: Item[], medindo: boolean): string {
  const n = itens.filter(i => i.tipo !== 'limpeza').length, sobra = itens.some(i => i.tipo === 'limpeza')
  const melhorar = n === 1 ? 'Um ajuste pode melhorar seu PC' : `${n} ajustes podem melhorar seu PC`
  if (n) return sobra ? `${melhorar}, e há sobras para limpar` : 'Dá para deixar seu PC melhor'
  if (medindo) return 'Seu Windows está bem ajustado. Procurando sobras'
  return sobra ? 'Seu Windows está bem ajustado. Falta tirar as sobras' : 'Seu PC está em ordem'
}

// ---------- medições ----------
/** Diferença menor que 3% entre duas medidas do mesmo jogo é variação normal da partida: o app não chama de ganho. */
export function compararFps(agora: MedidaFps, antes: MedidaFps | undefined): string | null {
  if (!antes) return null
  const d = Math.round((agora.fps / antes.fps - 1) * 100), b = Math.round((agora.baixo / antes.baixo - 1) * 100)
  if (Math.abs(d) < 3 && Math.abs(b) < 3) return 'Igual à medida anterior. Diferença menor que 3% é variação normal da partida.'
  const parte = (v: number, nome: string) => (Math.abs(v) < 3 ? null : `${Math.abs(v)}% ${v > 0 ? 'a mais' : 'a menos'} ${nome}`)
  return `${[parte(d, 'de FPS'), parte(b, 'nos momentos mais pesados')].filter(Boolean).join(' e ')} que na medida anterior.`
}

/** Quantas medidas de cada lado antes de dar um veredito. */
export const REPETIR = 3
export interface Grupo { nomes: string[]; n: number; fps: number; baixo: number; d: number; b: number; veredito: 'melhor' | 'pior' | 'igual' | 'falta' }
const meio = (l: number[]) => { const o = [...l].sort((a, b) => a - b), m = o.length >> 1; return !o.length ? 0 : o.length % 2 ? o[m] : (o[m - 1] + o[m]) / 2 }

/**
 * Compara cada combinação de testes com as medidas sem nenhum, no jogo medido por último.
 * Só chama de diferença quando TODAS as medidas de um lado ficam acima de TODAS do outro: com 3 e 3, o acaso faz isso para um dos lados uma vez em dez.
 */
export function placar(fps: MedidaFps[]): { jogo: string; base: { n: number; fps: number; baixo: number }; grupos: Grupo[] } | null {
  const l = fps.filter(f => f.testes), jogo = l[0]?.jogo
  if (!jogo) return null
  const porTeste = new Map<string, MedidaFps[]>()
  for (const f of l) if (f.jogo === jogo) { const k = JSON.stringify([...f.testes!].sort()); porTeste.set(k, [...(porTeste.get(k) ?? []), f]) }
  const sem = porTeste.get('[]') ?? [], de = (x: MedidaFps[]) => ({ n: x.length, fps: meio(x.map(f => f.fps)), baixo: meio(x.map(f => f.baixo)) }), base = de(sem)
  const lado = (com: number[], semEle: number[]) => (Math.min(...com) > Math.max(...semEle) ? 1 : Math.max(...com) < Math.min(...semEle) ? -1 : 0)
  return {
    jogo, base,
    grupos: [...porTeste].filter(([k]) => k !== '[]').map(([k, x]) => {
      const g = de(x), soma = lado(x.map(f => f.fps), sem.map(f => f.fps)) + lado(x.map(f => f.baixo), sem.map(f => f.baixo)), pct = (a: number, b: number) => Math.round((a / b - 1) * 100) || 0
      return { nomes: JSON.parse(k), ...g, d: base.n ? pct(g.fps, base.fps) : 0, b: base.n ? pct(g.baixo, base.baixo) : 0, veredito: g.n < REPETIR || base.n < REPETIR ? 'falta' : soma > 0 ? 'melhor' : soma < 0 ? 'pior' : 'igual' }
    }),
  }
}

export function avaliarRede(m: MedidaRede): Diagnostico {
  const casa = m.roteador.ms ?? 0, perda = m.internet.enviados ? m.internet.perdidos / m.internet.enviados : 0
  const cheia = Math.max(m.descendo.ms ?? 0, m.subindo.ms ?? 0) - (m.internet.ms ?? 0), fio = m.placa?.semFio ? 'Chegue mais perto do roteador ou use um cabo.' : 'Troque o cabo ou a porta do roteador.'
  if (m.internet.ms === null && m.desce === null) return { nivel: 'grave', titulo: 'Sem resposta da internet', texto: 'O PC não conseguiu falar com o servidor de teste. Confira a conexão e tente de novo.' }
  if (casa > 10 || (m.roteador.oscila ?? 0) > 8) return { nivel: 'grave', titulo: 'O problema está dentro de casa', texto: `Só para chegar no roteador já leva ${Math.round(casa)} ms. ${fio}` }
  if (perda >= 0.04) return { nivel: 'grave', titulo: 'Pacotes estão se perdendo', texto: 'É isso que causa o “teleporte” no jogo. Reinicie o roteador e, se continuar, fale com a operadora.' }
  if (cheia > 40) return { nivel: 'atencao', titulo: 'O ping sobe quando alguém baixa algo', texto: 'O roteador forma fila. Procure nele a opção QoS ou SQM, ou pause downloads na hora do jogo.' }
  if ((m.internet.oscila ?? 0) > 10) return { nivel: 'atencao', titulo: 'O ping está oscilando', texto: m.placa?.semFio ? 'No Wi-Fi isso é comum. Um cabo resolve.' : 'Teste em outro horário. Se continuar, é a operadora.' }
  if ((m.internet.ms ?? 0) > 60) return { nivel: 'atencao', titulo: 'A internet responde devagar', texto: 'Isso depende da operadora e da distância até o servidor. Nenhum ajuste no Windows muda.' }
  return { nivel: 'bom', titulo: 'Sua internet está ótima para jogar', texto: 'Resposta rápida, estável e sem fila quando a rede enche.' }
}

/** Troca de DNS só vale o aviso se for bem mais rápida: menos de 5 ms ninguém percebe. */
export function dnsMelhor(m: MedidaRede) {
  const atual = m.dns.find(d => d.atual), rapido = m.dns.filter(d => d.ms !== null).sort((a, b) => a.ms! - b.ms!)[0]
  return rapido && !rapido.atual && (atual?.ms ?? Infinity) - rapido.ms! >= 5 ? rapido : null
}

/** Espera média, em ms: quem chega num horário qualquer espera metade do intervalo. */
export const esperaMedia = (porSegundo: number) => 500 / porSegundo
