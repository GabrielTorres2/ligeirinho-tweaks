import { useEffect, useRef, useState, type CSSProperties } from 'react'
import { enviar, irPara, useApp } from './estado.ts'
import { Icone } from './Icone.tsx'
import logo from './ligeirinho.svg'
import { LIMITES, contraste, destaqueVisivel, luminancia, opacidadeMinima } from './regras.ts'
import { TELAS } from './Telas.tsx'
import type { Area } from './tipos.ts'

const AREAS: [Area, string][] = [['inicio', 'Início'], ['jogos', 'Jogos'], ['overclock', 'Overclock'], ['luzes', 'LEDs e ventoinhas'], ['resposta', 'Resposta'], ['internet', 'Internet'], ['limpeza', 'Limpeza'], ['programas', 'Programas'], ['ajustes', 'Ajustes'], ['monitor', 'Monitor'], ['tempo', 'Desfazer']]
const VIDRO = '#1b1c1e', TEXTO = '#b6b9bd', LUZES = 0.5   // LUZES: ponto mais claro das luzes padrão

/** Ponto mais claro da imagem de fundo, para o vidro escurecer só o necessário. */
function usePontoClaro(url: string | null) {
  const [claro, setClaro] = useState(1)
  useEffect(() => {
    if (!url) return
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
  return url ? claro : LUZES
}

/** As luzes de trás seguem o ponteiro devagar, e a aresta do vidro acende perto dele. Só roda quando o mouse mexe. */
function useLuz(leve: boolean) {
  const ref = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (leve || matchMedia('(prefers-reduced-motion: reduce)').matches) return
    let quadro = 0
    const mover = (e: PointerEvent) => {
      cancelAnimationFrame(quadro)
      quadro = requestAnimationFrame(() => {
        ref.current!.style.setProperty('--px', (e.clientX / innerWidth - 0.5).toFixed(3)); ref.current!.style.setProperty('--py', (e.clientY / innerHeight - 0.5).toFixed(3))
        ref.current!.querySelectorAll<HTMLElement>('.vidro').forEach(f => { const r = f.getBoundingClientRect(); f.style.setProperty('--mx', e.clientX - r.left + 'px'); f.style.setProperty('--my', e.clientY - r.top + 'px') })
      })
    }
    addEventListener('pointermove', mover)
    return () => { removeEventListener('pointermove', mover); cancelAnimationFrame(quadro) }
  }, [leve])
  return ref
}

/** 0 = frio, 1 = no limite. As luzes de trás esquentam junto com a peça mais quente. */
function useCalor() {
  return useApp(({ leitura: l }) => {
    const parte = (t: number | null | undefined, [, max]: readonly [number, number]) => (t == null ? 0 : Math.min(1, Math.max(0, (t - 50) / (max - 50))))
    return Math.round(Math.max(parte(l?.gpu?.temp, LIMITES.gpu), parte(l?.cpu.temp, LIMITES.cpu)) * 5) / 5
  })
}

/** Frequência nova: quem não responder em 15 segundos (tela apagada, por exemplo) volta ao que era. O relógio que vale é o do app, não este. */
function TelaNova() {
  const espera = useApp(e => e.tela), [resta, setResta] = useState(0)
  useEffect(() => { if (!espera) return; setResta(espera); const t = setInterval(() => setResta(r => Math.max(0, r - 1)), 1000); return () => clearInterval(t) }, [espera])
  if (!espera) return null
  return <div className="telanova vidro" role="alertdialog" aria-labelledby="tn"><h2 id="tn">A imagem está boa?</h2><p>Sem resposta, a tela volta ao que era em {resta} segundos.</p><button className="principal" autoFocus onClick={() => enviar('tela.confirmar')}>Está boa</button></div>
}

/** Faixa embaixo do menu quando saiu versão nova. Quem fecha só volta a ver na próxima vez que abrir o app. */
function VersaoNova({ nova, atual, aoFechar }: { nova: string; atual: string; aoFechar: () => void }) {
  const [baixou, setBaixou] = useState(false)
  return (
    <aside className="nova vidro" role="status">
      <p><b>{baixou ? 'O navegador está baixando.' : `Saiu a versão ${nova}.`}</b> {baixou ? 'Se ele reclamar, escolha “Manter”. Depois feche este app e abra o arquivo novo. Seus ajustes continuam.' : `A sua é a ${atual} e está desatualizada.`}</p>
      <button className="secundario" onClick={() => { enviar('link.abrir', { link: 'baixar' }); setBaixou(true) }}>{baixou ? 'Baixar de novo' : 'Baixar a nova'}</button>
      <button className="quieto" onClick={aoFechar}>{baixou ? 'Fechar aviso' : 'Agora não'}</button>
    </aside>
  )
}

export default function App() {
  const a = useApp(e => e.aparencia), area = useApp(e => e.area), erro = useApp(e => e.erro), conectado = useApp(e => e.conectado), ocupado = useApp(e => e.ocupado)
  const foco = useApp(e => e.janela.foco), calor = useCalor(), apertado = useApp(e => !!e.exame?.fraco.length)
  const leve = a.cena === 'leve' || apertado   // em PC apertado, o app não gasta a placa de vídeo com enfeite
  const url = a.fundo ? `/fundo.jpg?v=${a.fundo}` : null, brilho = 0.3 + a.intensidade / 100
  const claro = Math.min(1, usePontoClaro(url) * brilho), ref = useLuz(leve)
  // Alvo acima de 4,5 porque os painéis de dentro clareiam um pouco o vidro.
  const minima = Math.max(0.18, opacidadeMinima(VIDRO, TEXTO, claro, 7.3))
  const destaque = destaqueVisivel(a.destaque)
  const estilo = {
    '--vidro': (0.96 - (0.96 - minima) * (a.transparencia / 100)).toFixed(3), '--calor': calor,
    '--destaque': destaque, '--sobre-destaque': contraste(luminancia(destaque), luminancia('#111214')) > 4.5 ? '#111214' : '#fff',
  } as CSSProperties
  const Tela = TELAS[area], versao = useApp(e => e.versao), [dispensou, setDispensou] = useState(false), nova = !dispensou && versao?.nova
  return (
    <div ref={ref} className="app" data-barra={a.barra} data-area={area} data-parado={!foco} data-leve={leve} data-nova={!!nova} style={estilo}>
      <div className="fundo" data-luzes={!url} style={{ backgroundImage: url ? `url(${url})` : undefined, filter: url ? `blur(${a.desfoque}px) brightness(${brilho})` : `brightness(${brilho})` }}>{!url && <><i /><i /><i /><i /></>}</div>
      <header className="topo vidro">
        <span className="marca"><img src={logo} alt="" /><span>Ligeirinho <small>Tweaks</small></span></span>
        <div className="janela">
          <button aria-label="Aparência" title="Aparência" aria-current={area === 'aparencia' ? 'page' : undefined} disabled={ocupado} onClick={() => irPara('aparencia')}><Icone nome="aparencia" /></button>
          <button aria-label="Minimizar" onClick={() => enviar('janela.minimizar')}><Icone nome="minimizar" /></button>
          <button aria-label="Maximizar ou restaurar" onClick={() => enviar('janela.maximizar')}><Icone nome="maximizar" /></button>
          <button aria-label="Fechar" className="fechar" onClick={() => enviar('janela.fechar')}><Icone nome="fechar" /></button>
        </div>
      </header>
      <nav className="barra vidro" aria-label="Áreas do app">
        {AREAS.map(([id, nome]) => <button key={id} aria-current={area === id || (area === 'max' && id === 'jogos') ? 'page' : undefined} disabled={ocupado && area !== id} onClick={() => irPara(id)} aria-label={nome}>{id === 'luzes' ? <>LEDs<span> e ventoinhas</span></> : nome}</button>)}
      </nav>
      {nova && <VersaoNova nova={nova} atual={versao!.atual} aoFechar={() => setDispensou(true)} />}
      <div className="telas" key={area}>{conectado ? <Tela /> : <main className="laje vidro"><h1>Abra pelo aplicativo</h1><p>Esta tela só funciona dentro do Ligeirinho Tweaks.</p></main>}</div>
      <TelaNova />
      <div role="status" className="erro" data-ver={!!erro}>{erro}</div>
    </div>
  )
}
