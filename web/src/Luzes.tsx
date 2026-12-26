// LEDs e ventoinhas. Aqui não há botão de aplicar: o que a pessoa escolhe vale na hora.
import { useEffect, useRef, useState, type CSSProperties } from 'react'
import { enviar, useApp } from './estado.ts'
import { Chave } from './Telas.tsx'
import { num } from './texto.ts'
import type { Vento } from './tipos.ts'

const CORES: [string, string][] = [['#FF0000', 'Vermelho'], ['#FF4600', 'Laranja'], ['#FFB400', 'Amarelo'], ['#00FF1E', 'Verde'], ['#00FFC8', 'Ciano'], ['#0032FF', 'Azul'], ['#8C00FF', 'Roxo'], ['#FF0064', 'Rosa'], ['#FFFFFF', 'Branco']]
const APAGADA = '#000000'

function Leds() {
  const l = useApp(e => e.luzes), t = useRef(0)
  if (!l) return <section><h2>LEDs</h2><p>Procurando as luzes deste PC.</p></section>
  // Vai para a cor nova no clique. Quem arrasta no seletor manda só a última.
  const pintar = (cor: string, brilho = l.brilho) => { useApp.setState({ luzes: { ...l, cor, brilho, limitada: false } }); clearTimeout(t.current); t.current = window.setTimeout(() => enviar('luzes.cor', { cor, brilho }), 200) }
  const cor = l.cor?.toUpperCase() ?? null, acesa = cor !== null && cor !== APAGADA, luz = l.brilho === 100 ? 'Máximo' : l.brilho === 10 ? 'Mínimo' : `${l.brilho}%`, fora = acesa && !CORES.some(c => c[0] === cor)
  return (
    <section>
      <h2>LEDs</h2>
      {l.nollie > 0 && <>
        <fieldset className="cores leds"><legend className="so-leitor">Cor dos LEDs do gabinete</legend><div>
          {CORES.map(([c, n]) => <label key={c} title={n}><input type="radio" name="led" checked={cor === c} aria-label={n} onChange={() => pintar(c)} /><span style={{ background: c }} /></label>)}
          <label className="outra"><input type="color" aria-label="Outra cor" value={cor ?? '#FFFFFF'} onChange={e => pintar(e.target.value)} /><span data-ativa={fora}>Outra</span></label>
          <label className="outra"><input type="radio" name="led" checked={cor === APAGADA} aria-label="Apagar" onChange={() => pintar(APAGADA)} /><span>Apagar</span></label>
        </div></fieldset>
        <ul className="linhas ventos"><li><span><b>Brilho</b><small>{!acesa ? 'Escolha uma cor primeiro.' : l.limitada ? 'Este é o máximo seguro para esta cor. Mais que isso faltaria energia.' : 'Arraste até o fim para a luz mais forte. Ela sobe aos poucos.'}</small></span>
          <label className="regua"><span aria-hidden>{luz}</span><input type="range" min={10} max={100} step={5} value={l.brilho} disabled={!acesa} aria-label="Brilho dos LEDs" aria-valuetext={luz} style={{ '--p': (l.brilho - 10) / 90 } as CSSProperties} onChange={e => pintar(cor!, +e.target.value)} /></label></li></ul>
        <p>{l.dono ? `Feche o ${l.dono} primeiro. Ele está mandando nas luzes e apagaria a cor daqui.` : 'Muda as fitas e ventoinhas ligadas no controlador Nollie 8. A cor fica nele mesmo com o app fechado.'}</p>
      </>}
      <ul className="linhas">
        {l.windows.length > 0 && l.telaDoWindows && <li><span><b>{l.windows.join(', ')}</b><small>O próprio Windows troca a cor. Na página que abre, ligue a Iluminação Dinâmica e escolha a cor.</small></span><button className="secundario" onClick={() => enviar('link.abrir', { link: 'luzes' })}>Escolher no Windows</button></li>}
        <li className="baixa"><span><b>{l.nollie || l.windows.length ? 'Alguma luz não mudou?' : 'O app não achou luz que ele consiga trocar'}</b><small>Teclado, mouse, memória e placa de vídeo costumam obedecer só ao programa da marca, ou à tecla Fn do teclado.</small></span></li>
      </ul>
    </section>
  )
}

function Uma({ v, travado }: { v: Vento; travado: boolean }) {
  const [meu, setMeu] = useState<number | null>(null), t = useRef(0), manual = meu !== null || v.pedido !== null
  const valor = Math.max(v.min, meu ?? v.pedido ?? v.pct)
  // Depois de mandar, volta a valer o que o app leu da ventoinha.
  const mandar = (n: number | null, espera: number) => {
    setMeu(n); clearTimeout(t.current)
    t.current = window.setTimeout(() => { enviar('vento.girar', { id: v.id, velocidade: n ?? 0 }); t.current = window.setTimeout(() => setMeu(null), 2500) }, espera)
  }
  return (
    <li>
      <span><b>{v.nome}</b><small>{[v.rpm ? `${num(v.rpm)} giros por minuto` : v.pct === 0 ? 'parada, sem calor para tirar' : null, v.temp ? `${v.temp}°` : null].filter(Boolean).join(', ')}</small></span>
      <label className="regua"><span aria-hidden>{manual ? `${valor}%` : `${v.pct}% agora`}</span>
        <input type="range" min={v.min} max={100} value={valor} disabled={travado} aria-label={`Velocidade: ${v.nome}`} aria-valuetext={`${valor}%`} style={{ '--p': (valor - v.min) / (100 - v.min) } as CSSProperties} onChange={e => mandar(+e.target.value, 300)} /></label>
      <Chave nome="Automático" ligado={!manual} travado={travado} aoMudar={auto => mandar(auto ? null : valor, 0)} />
    </li>
  )
}

export function Luzes() {
  const v = useApp(e => e.ventos), h = useApp(e => e.hardware), ocupado = useApp(e => e.ocupado)
  useEffect(() => { const ler = () => { if (!document.hidden) enviar('ventos.ler') }; ler(); const t = setInterval(ler, 2000); return () => clearInterval(t) }, [])
  const amd = h?.gpus.some(g => /amd|radeon/i.test(g.nome)) && !h.gpus.some(g => /nvidia|geforce/i.test(g.nome)), doGabinete = v?.itens.some(i => i.id.startsWith('mae-'))
  return (
    <>
      <h1>LEDs e ventoinhas</h1>
      <p>O que você mexe aqui vale na hora.</p>
      <Leds />
      <section>
        <h2>Ventoinhas</h2>
        <ul className="linhas ventos">
          {v?.itens.map(i => <Uma key={i.id} v={i} travado={ocupado} />)}
          {!v && <li className="baixa"><span><b>Ouvindo as ventoinhas</b></span></li>}
          {amd && <li className="baixa"><span><b>Placa de vídeo AMD</b><small>A velocidade muda no AMD Software: abra Desempenho, depois Ajuste.</small></span></li>}
          {v && !doGabinete && (h?.notebook ? <li className="baixa"><span><b>Ventoinha do notebook</b><small>Quem manda nela é o fabricante. Procure o programa da marca, como Vantage, Armoury Crate ou NitroSense.</small></span></li>
            : v.falta === 'lendo' ? <li className="baixa"><span><b>Processador e gabinete</b><small>Procurando as ventoinhas da placa-mãe.</small></span></li>
            : v.falta === 'pawnio' ? <li><span><b>Processador e gabinete</b><small>Falta o PawnIO, um driver gratuito que conversa com a placa-mãe. Instale, feche o app e abra de novo. Joga na FACEIT? Não instale: o anti-cheat de lá bloqueia esse driver.</small></span><button className="secundario" onClick={() => enviar('link.abrir', { link: 'pawnio' })}>Abrir página</button></li>
            : v.falta === 'chip' ? <li className="baixa"><span><b>Processador e gabinete</b><small>Nesta placa-mãe a ventoinha não volta ao automático depois que um programa mexe, então o app não mexe. Dá para mudar na BIOS.</small></span></li>
            : <li className="baixa"><span><b>Processador e gabinete</b><small>Nenhuma ventoinha respondeu pela placa-mãe. As que são ligadas direto na fonte giram sempre igual.</small></span></li>)}
        </ul>
      </section>
    </>
  )
}

const PA = 'M120 96c15-17 18-39 5-59-17 1-29 9-33 20 9 14 13 27 14 43z'
/** A ventoinha do desenho usa a cor escolhida e gira no ritmo da de verdade. */
function Desenho({ cor, brilho, pct }: { cor: string | null; brilho: number; pct: number }) {
  const g = useRef<SVGGElement>(null), acesa = !!cor && cor !== APAGADA
  useEffect(() => { g.current?.getAnimations().forEach(a => a.updatePlaybackRate(pct / 50)) }, [pct])
  return (
    <svg className="helice" viewBox="0 0 240 240" aria-hidden style={{ '--led': acesa ? cor : 'rgb(255 255 255 / .16)' } as CSSProperties}>
      <circle className="aro" data-acesa={acesa} cx="120" cy="120" r="103" opacity={acesa ? .25 + brilho / 133 : 1} /><circle className="fundo-aro" cx="120" cy="120" r="96" />
      <g ref={g} data-parada={pct === 0}>{Array.from({ length: 7 }, (_, i) => <path key={i} d={PA} transform={`rotate(${(i * 360) / 7} 120 120)`} />)}</g>
      <circle className="miolo" cx="120" cy="120" r="29" />
    </svg>
  )
}

export function LuzesLente() {
  const l = useApp(e => e.luzes), v = useApp(e => e.ventos), manuais = v?.itens.filter(i => i.pedido !== null) ?? []
  return (
    <>
      <Desenho cor={l?.cor ?? null} brilho={l?.brilho ?? 100} pct={v?.itens[0]?.pct ?? 40} />
      <h2>{v && !v.itens.length ? 'Nenhuma ventoinha para comandar' : manuais.length === 0 ? 'Ventoinhas no automático' : manuais.length === 1 ? `${manuais[0].nome} em ${manuais[0].pct}%` : `${manuais.length} ventoinhas no manual`}</h2>
      <p>{v && !v.itens.length ? 'As ventoinhas deste PC seguem no automático delas. O app não mexe em nada.' : manuais.some(i => i.pct > i.pedido!) ? 'Esquentou, então o app acelerou. Ela volta à sua escolha quando esfriar.' : 'Se passar de 70°, o app acelera sozinho até esfriar. Ao fechar o app, tudo volta ao automático.'}</p>
      {manuais.length > 0 && <div className="pe"><button className="principal" onClick={() => manuais.forEach(i => enviar('vento.girar', { id: i.id, velocidade: 0 }))}>Voltar ao automático</button></div>}
    </>
  )
}
