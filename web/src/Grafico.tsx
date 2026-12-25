import { useState } from 'react'
import { useApp } from './estado.ts'
import { num } from './texto.ts'
import type { Leitura } from './tipos.ts'

const MIN = 60_000
/** Linha do que já foi lido, de 1 a 5 minutos. Falha de leitura vira buraco na linha, nunca valor inventado. */
export function Grafico({ nome, un, tirar, alto, faixa, casas = 0 }: { nome: string; un: string; alto: number; faixa?: [number, number]; casas?: number; tirar: (l: Leitura) => number | null | undefined }) {
  const h = useApp(e => e.historico), [mira, setMira] = useState<number | null>(null)
  const fim = h.at(-1)?.t ?? 0
  const janela = Math.min(5 * MIN, Math.max(MIN, fim - (h[0]?.t ?? fim)))
  const pts = h.map(l => ({ x: 100 - ((fim - l.t) / janela) * 100, v: tirar(l) ?? null, t: l.t })).filter(p => p.x >= 0)
  const vs = pts.flatMap(p => (p.v === null ? [] : [p.v]))
  if (vs.length < 2) return null
  // Escala com folga mínima, para 1 grau de oscilação não parecer um pico.
  const lo = Math.min(...vs), hi = Math.max(...vs), folga = Math.max((hi - lo) * 0.15, Math.abs(hi) * 0.06, 0.5)
  const [a, b] = faixa ?? [lo - folga, hi + folga], y = (v: number) => 100 - ((v - a) / (b - a)) * 100
  let linha = '', area = '', ini = 0, aberto = false
  pts.forEach((p, i) => {
    if (p.v === null) { if (aberto) area += `L${pts[i - 1].x} 100L${ini} 100Z`; aberto = false; return }
    linha += `${aberto ? 'L' : 'M'}${p.x} ${y(p.v)}`
    if (!aberto) { ini = p.x; area += `M${p.x} 100` } area += `L${p.x} ${y(p.v)}`; aberto = true
    if (i === pts.length - 1) area += `L${p.x} 100Z`
  })
  const alvo = mira === null ? null : pts.reduce((m, p) => (p.v !== null && Math.abs(p.x - mira) < Math.abs(m.x - mira) ? p : m), pts.find(p => p.v !== null)!)
  const fmt = (v: number) => num(v, casas) + un
  return (
    <figure className="grafico" style={{ height: alto }} role="img" aria-label={`${nome} ${janela > MIN ? `nos últimos ${Math.round(janela / MIN)} minutos` : 'no último minuto'}: de ${fmt(lo)} a ${fmt(hi)}`}
      onPointerMove={e => { const r = e.currentTarget.getBoundingClientRect(); setMira(((e.clientX - r.left) / r.width) * 100) }} onPointerLeave={() => setMira(null)}>
      <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden>
        <path d={area} className="area" /><path d={linha} className="traco" vectorEffect="non-scaling-stroke" />
      </svg>
      {alvo && alvo.v !== null && <><i className="mira" style={{ left: alvo.x + '%' }} /><i className="ponto" style={{ left: alvo.x + '%', top: y(alvo.v) + '%' }} />
        <span className="balao" style={{ left: `clamp(56px, ${alvo.x}%, calc(100% - 56px))` }}><strong>{fmt(alvo.v)}</strong> {fim - alvo.t < 1500 ? 'agora' : `há ${Math.round((fim - alvo.t) / 1000)} s`}</span></>}
    </figure>
  )
}
