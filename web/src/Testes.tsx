// Aba Testes, em Jogos: liga o que os tutoriais prometem, mede no jogo e compara.
import { Medindo, useObjetivo } from './Desempenho.tsx'
import { enviar, irPara, pedir, useApp } from './estado.ts'
import { placar, REPETIR } from './regras.ts'
import { BotaoFirme, Controle, Numero, useSimulacao, Voz } from './Telas.tsx'
import { num, plural } from './texto.ts'
import type { Ajuste } from './tipos.ts'

const VEREDITO = { melhor: 'Melhorou', pior: 'Piorou', igual: 'Sem ganho', falta: 'Falta medir' }
const nomes = (l: string[]) => (l.length > 2 ? `${plural(l.length, 'teste ligado', 'testes ligados')} juntos` : l.join(' e '))
const sinal = (v: number) => `${v > 0 ? '+' : ''}${num(v)}%`

function Linhas({ l }: { l: Ajuste[] }) {
  const ocupado = useApp(e => e.ocupado)
  return <ul className="linhas">{l.map(a => <li key={a.id}><span><b>{a.nome}</b><small>{a.impedimento ?? a.explica}</small>{!a.impedimento && a.risco !== 'Risco baixo.' && <small className="cuidado">{a.risco}</small>}</span><Controle a={a} travado={ocupado} /></li>)}</ul>
}

export function Testes() {
  const l = (useApp(e => e.exame?.ajustes) ?? []).filter(a => a.area === 'Em teste'), ocupado = useApp(e => e.ocupado), p = placar(useApp(e => e.fps))
  return (
    <>
      <h1>Promessas de tutorial, postas à prova</h1>
      <p>Muita gente jura que isto dá FPS, mas falta prova. Ligue, meça no seu jogo e fique só com o que funcionar no seu PC.</p>
      {p && p.grupos.length > 0 && <section><h2>O que as medidas dizem em {p.jogo}</h2><ul className="linhas">
        <li><span><b>Sem nenhum teste</b><small>{plural(p.base.n, 'medida', 'medidas')}{p.base.n > 0 && `, ${num(p.base.baixo)} FPS nos piores momentos`}</small></span><strong>{p.base.n ? `${num(p.base.fps)} FPS` : '–'}</strong></li>
        {p.grupos.map(g => <li key={g.nomes.join()}><span><b>{nomes(g.nomes)}</b><small>{plural(g.n, 'medida', 'medidas')}, {num(g.baixo)} FPS nos piores momentos{g.veredito !== 'falta' && `. Diferença: ${sinal(g.d)} de FPS e ${sinal(g.b)} nos piores momentos`}{g.nomes.length > 2 && `. ${g.nomes.join(', ')}`}.</small></span>
          <strong>{num(g.fps)} FPS</strong><em className="etiqueta" data-peso={g.veredito === 'pior' ? 'grande' : g.veredito === 'melhor' ? 'bom' : undefined}>{VEREDITO[g.veredito]}</em></li>)}
      </ul></section>}
      <section><h2>Podem ser testados juntos</h2><Linhas l={l.filter(a => a.perfis.testes)} /></section>
      <section><h2>Um por um, porque o risco é de verdade</h2><Linhas l={l.filter(a => !a.perfis.testes)} /></section>
      <section><h2>Só na hora</h2><ul className="linhas">
        <li><span><b>Esvaziar a memória em espera</b><small>É o que os “limpadores de RAM” fazem. O Windows já entrega essa memória quando um programa pede.</small><small className="cuidado">Os programas podem abrir mais devagar logo depois.</small></span>
          <button className="secundario" disabled={ocupado} onClick={() => pedir('memoria.esvaziar')}>Esvaziar</button></li>
        <li><span><b>Parar os serviços escondidos de uma vez</b><small>Veja a lista antes: algum programa que você usa pode depender de um deles.</small></span>
          <button className="secundario" disabled={ocupado} onClick={() => { useApp.setState({ aba: 'escondidos' }); irPara('programas') }}>Ver a lista</button></li>
      </ul></section>
    </>
  )
}

/** Um passo por vez: medir sem nada, ligar, reiniciar, medir de novo, decidir. */
export function TestesLente() {
  const valendo = useApp(e => e.diario?.testes), admin = useApp(e => e.hardware?.admin), medindo = useApp(e => e.fase?.medida === 'fps'), p = placar(useApp(e => e.fps)), simulacao = useSimulacao(), { itens, aplicar } = useObjetivo('testes')
  if (medindo) return <Voz><Medindo /></Voz>
  const base = p?.base.n ?? 0, ligados = valendo ?? [], g = p?.grupos.find(x => x.nomes.join() === ligados.join()), feitas = ligados.length ? g?.n ?? 0 : base
  const Medir = ({ quieto }: { quieto?: boolean }) => <button className={quieto ? 'quieto' : 'principal'} disabled={!admin} onClick={() => enviar('fps.medir')}>{quieto ? 'Medir de novo' : 'Medir FPS'}</button>
  const Desligar = ({ quieto }: { quieto?: boolean }) => <button className={quieto ? 'quieto' : 'principal'} onClick={() => pedir('tempo.desfazerTestes')}>Desligar os testes</button>
  const como = admin === false ? 'Para medir FPS, abra o app como administrador.' : 'Sempre no mesmo lugar do jogo, com os mesmos programas abertos.'
  if (valendo === null) return (
    <Voz><h2>Reinicie para valer</h2><p>Algum teste mudou e o Windows só lê isso quando liga. Medir agora daria um número errado.</p>
      <div className="pe"><BotaoFirme firme armado="Salvou tudo? Reiniciar" aoConfirmar={() => enviar('pc.reiniciar')}>Reiniciar agora</BotaoFirme><small>Use Reiniciar. Desligar e ligar de novo pode não bastar.</small></div></Voz>
  )
  if (base < REPETIR && ligados.length > 0) return (
    <Voz><h2>Falta a medida sem os testes</h2><p>Sem ela, não dá para saber se algo mudou. Desligue os testes, reinicie e meça {REPETIR} vezes.</p><div className="pe"><Desligar /><Medir quieto /><small>{como}</small></div></Voz>
  )
  if (feitas < REPETIR) return (
    <Voz><Numero valor={`${feitas} de ${REPETIR}`} /><p>{ligados.length ? `medidas com ${ligados.length === 1 ? 'o teste ligado' : 'os testes ligados'}.` : 'medidas sem nenhum teste ligado.'}</p>
      <p>Uma medida só engana: cada partida é diferente. Com {REPETIR} de cada lado, dá para confiar mais.</p>
      <div className="pe"><Medir />{ligados.length > 0 && <Desligar quieto />}<small>{como}</small></div></Voz>
  )
  if (!ligados.length) return (
    <Voz>{itens.length ? <><Numero valor={`${itens.length}`} /><p>{itens.length === 1 ? 'teste para ligar' : 'testes para ligar'} de uma vez. Se juntos não mudarem nada, nenhum deles vale a pena, e você só reinicia uma vez.</p></> : <><h2>Escolha um teste na lista</h2><p>Os que não têm risco já estão ligados neste PC.</p></>}
      <div className="pe"><button className="principal" disabled={!itens.length} onClick={aplicar}>Ligar os testes</button><Medir quieto /><small>{simulacao ? 'Primeiro você vê a simulação.' : 'Dá para desfazer.'} Os de risco ficam de fora.</small></div></Voz>
  )
  return (
    <Voz><h2>{{ melhor: 'Melhorou neste PC', pior: 'Ficou pior', igual: 'Sem ganho neste PC', falta: '' }[g!.veredito]}</h2>
      <p>{g!.veredito === 'igual' ? `Com ${ligados.length === 1 ? 'o teste' : 'os testes'}, o jogo não ficou claramente melhor. FPS: ${sinal(g!.d)}. Piores momentos: ${sinal(g!.b)}. Isso é a variação normal de uma partida para outra.` : `A diferença apareceu em todas as medidas, e não em uma só. FPS: ${sinal(g!.d)}. Piores momentos: ${sinal(g!.b)}.`}</p>
      {g!.veredito === 'melhor' && <p>{ligados.length > 1 ? 'Desligue metade e meça de novo, até achar qual deles ajuda.' : 'Meça mais algumas vezes em outro dia para confirmar.'}</p>}
      <div className="pe">{g!.veredito === 'melhor' ? <><Medir quieto /><Desligar quieto /></> : <><Desligar /><Medir quieto /></>}<small>{como}</small></div></Voz>
  )
}
