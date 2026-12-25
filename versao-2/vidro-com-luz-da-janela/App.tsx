import { useEffect, useRef, useState, type CSSProperties } from 'react'
import { enviar, irPara, useApp } from './estado.ts'
import { Icone } from './Icone.tsx'
import { contraste, luminancia, opacidadeMinima } from './regras.ts'
import { Chave, Lentes, Lajes } from './Telas.tsx'
import type { Area } from './tipos.ts'
import { Vidro } from './Vidro.tsx'

const AREAS: [Area, string][] = [['inicio', 'Início'], ['limpeza', 'Limpeza'], ['programas', 'Programas'], ['ajustes', 'Ajustes'], ['monitor', 'Monitor ao vivo'], ['tempo', 'Máquina do Tempo'], ['aparencia', 'Aparência']]

/** Ponto mais claro da imagem de fundo, para o vidro escurecer só o necessário. */
function usePontoClaro(url: string) {
  const [claro, setClaro] = useState(1)
  useEffect(() => {
    const i = new Image()
    i.onload = () => {
      const c = document.createElement('canvas').getContext('2d', { willReadFrequently: true })!
      c.canvas.width = c.canvas.height = 16; c.drawImage(i, 0, 0, 16, 16)
      const d = c.getImageData(0, 0, 16, 16).data; let m = 0
      for (let k = 0; k < d.length; k += 4) m = Math.max(m, (d[k] * 2 + d[k + 1] * 7 + d[k + 2]) / 10)
      setClaro(m / 255)
    }
    i.src = url
  }, [url])
  return claro
}

/** A luz acompanha o ponteiro e as placas se deslocam conforme a profundidade. Só roda quando o mouse mexe. */
function useLuz(leve: boolean) {
  const ref = useRef<HTMLDivElement>(null)
  useEffect(() => {
    const el = ref.current!
    if (leve || matchMedia('(prefers-reduced-motion: reduce)').matches) { el.style.cssText += ';--px:0;--py:0'; return }
    let quadro = 0
    const mover = (e: PointerEvent) => {
      cancelAnimationFrame(quadro)
      quadro = requestAnimationFrame(() => {
        el.style.setProperty('--px', (e.clientX / innerWidth - 0.5).toFixed(3)); el.style.setProperty('--py', (e.clientY / innerHeight - 0.5).toFixed(3))
        el.querySelectorAll<HTMLElement>('.fio').forEach(f => { const r = f.getBoundingClientRect(); f.style.setProperty('--mx', e.clientX - r.left + 'px'); f.style.setProperty('--my', e.clientY - r.top + 'px') })
      })
    }
    addEventListener('pointermove', mover)
    return () => { removeEventListener('pointermove', mover); cancelAnimationFrame(quadro) }
  }, [leve])
  return ref
}

export const TINTA = { vidro: '#1c181e', texto: '#cdd5da', leite: '#f7f1e8', tinta: '#414c56' }

export default function App() {
  const a = useApp(e => e.aparencia), area = useApp(e => e.area), erro = useApp(e => e.erro), conectado = useApp(e => e.conectado), ocupado = useApp(e => e.ocupado)
  const simulacao = useApp(e => e.diario?.simulacao ?? true), foco = useApp(e => e.janela.foco)
  const url = a.fundo ? `/fundo.jpg?v=${a.fundo}` : '/luz.webp', brilho = 0.3 + a.intensidade / 100
  const claro = Math.min(1, usePontoClaro(url) * brilho), ref = useLuz(a.cena === 'leve')
  const entre = (min: number, max: number) => (max - (max - min) * (a.transparencia / 100)).toFixed(3)
  const estilo = {
    // O vidro escuro reduz o fundo a 55%; o claro levanta o preto até 34% (contraste .5 e brilho 1.4). Ver .miolo.
    '--vidro': entre(opacidadeMinima(TINTA.vidro, TINTA.texto, claro * 0.55), 0.97), '--leite': entre(opacidadeMinima(TINTA.leite, TINTA.tinta, 0.34), 0.98),
    // O giro de cor acerta o ouro da luz padrão; na foto da pessoa, as cores ficam como são.
    '--tom': a.fundo ? 'hue-rotate(0deg)' : 'hue-rotate(-15deg)', '--destaque': a.destaque, '--sobre-destaque': contraste(luminancia(a.destaque), luminancia('#111a22')) > 4.5 ? '#111a22' : '#fff',
  } as CSSProperties
  const Laje = Lajes[area], Lente = Lentes[area]
  return (
    <div ref={ref} className="app" data-barra={a.barra} data-area={area} data-leve={a.cena === 'leve'} data-parado={!foco} style={estilo}>
      <div className="fundo" style={{ backgroundImage: `url(${url})`, filter: `blur(${a.desfoque}px) brightness(${brilho})` }} />
      <header className="topo">
        <div className="modo"><Chave ligado={simulacao} aoMudar={v => enviar('modo.simulacao', { ligado: v })} travado={ocupado} nome={simulacao ? 'Simulação ligada: nada é alterado' : 'Simulação desligada: valendo'} /></div>
        <div className="janela">
          <button aria-label="Minimizar" onClick={() => enviar('janela.minimizar')}><Icone nome="minimizar" /></button>
          <button aria-label="Maximizar ou restaurar" onClick={() => enviar('janela.maximizar')}><Icone nome="maximizar" /></button>
          <button aria-label="Fechar" className="fechar" onClick={() => enviar('janela.fechar')}><Icone nome="fechar" /></button>
        </div>
      </header>
      <nav className="barra" aria-label="Áreas do app">
        <Vidro borda={18} />
        <span className="marca">Têmpera</span>
        <div className="itens" style={{ '--i': AREAS.findIndex(x => x[0] === area) } as CSSProperties}>
          <span className="marcador" />
          {AREAS.map(([id, nome]) => (
            <button key={id} aria-current={area === id ? 'page' : undefined} disabled={ocupado && area !== id} onClick={() => irPara(id)}><Icone nome={id} />{nome}</button>
          ))}
        </div>
      </nav>
      <main className="laje">
        <Vidro />
        <div className="conteudo" key={area}>{conectado ? <Laje /> : <><h1>Abra pelo aplicativo</h1><p>Esta tela só funciona dentro do Têmpera.</p></>}</div>
      </main>
      {conectado && <aside className="lente" aria-live="polite"><Vidro claro borda={34} /><div className="dentro" key={area}><Lente /></div></aside>}
      <div role="status" className="erro" data-ver={!!erro}>{erro}</div>
    </div>
  )
}
