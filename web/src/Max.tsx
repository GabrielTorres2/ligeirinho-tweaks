// Modo MAX: um botão que deixa o PC inteiro para um jogo. A lista mostra antes o que vai fechar.
import { enviar, pedir, useApp } from './estado.ts'
import { BotaoFirme, Chave, Numero, Retorno, useSimulacao } from './Telas.tsx'
import { plural, tam } from './texto.ts'
import type { ItemMax, JogoMax } from './tipos.ts'

const JOGO: Record<JogoMax, string> = { valorant: 'Valorant', fivem: 'FiveM', outro: 'Outro jogo' }
const PECA = 'Cuida de uma peça do PC.'
const useJogo = () => { const p = useApp(e => e.plano), j = useApp(e => e.jogoMax); return j ?? p?.jogos[0] ?? 'outro' }
const manter = (id: string, ligado: boolean) => { enviar('max.manter', { id, ligado }); useApp.setState(s => ({ plano: s.plano && { ...s.plano, programas: s.plano.programas.map(p => (p.id === id ? { ...p, manter: ligado } : p)) } })) }
const Icone = ({ p }: { p: ItemMax }) => (p.icone ? <img src={p.icone} alt="" /> : <span className="sem-icone" />)

export function Max() {
  const p = useApp(e => e.plano), ativo = !!useApp(e => e.max)?.fase, ocupado = useApp(e => e.ocupado), jogo = useJogo()
  const fecham = p?.programas.filter(x => !x.protegido) ?? [], ficam = p?.programas.filter(x => x.protegido && x.protegido !== 'Faz parte do Windows.') ?? []
  const linha = (x: ItemMax) => <li key={x.id} data-fora={x.manter}><Icone p={x} /><span><b>{x.nome}</b><small>{x.manter ? 'Vai continuar aberto' : `${tam(x.memoria)} de memória`}</small></span>
    <Chave oculto ligado={!x.manter} travado={ocupado} nome={`Fechar ${x.nome}`} aoMudar={v => manter(x.id, !v)} /></li>
  const pequenos = fecham.filter(x => x.memoria < 10e6), pecas = ficam.filter(x => x.protegido === PECA), abertos = ficam.length > 0 && <section><h2>{ativo ? 'Continuam abertos' : 'Ficam abertos'}</h2><ul className="linhas programas">{ficam.filter(x => x.protegido !== PECA).map(x => <li key={x.id} className="baixa"><Icone p={x} /><span><b>{x.nome}</b><small>{x.protegido}</small></span></li>)}
    {pecas.length > 0 && <li className="baixa"><Icone p={pecas[0]} /><span><b>{plural(pecas.length, 'programa das peças do PC', 'programas das peças do PC')}</b><small>Placa de vídeo, som, mouse e controle.</small></span></li>}</ul></section>
  if (ativo) return <><h1>O PC está só para o jogo</h1><p>Telas, papel de parede, serviços e ajustes voltam sozinhos quando o jogo fechar. Se a energia cair, voltam na próxima vez que você abrir o Ligeirinho Tweaks.</p>{abertos}</>
  return (
    <>
      <h1>O PC inteiro para um jogo só</h1>
      <p>Fecha os programas, apaga as outras telas e o papel de parede, pausa serviços e liga tudo que dá FPS. Quando o jogo fecha, telas, papel de parede, serviços e ajustes voltam sozinhos.</p>
      <div className="trilho">{(['valorant', 'fivem', 'outro'] as JogoMax[]).filter(j => j === 'outro' || p?.jogos.includes(j)).map(j =>
        <label key={j}><input type="radio" name="jogoMax" checked={jogo === j} disabled={ocupado} onChange={() => useApp.setState({ jogoMax: j })} /><span>{JOGO[j]}</span></label>)}</div>
      <section><h2>Vão fechar</h2><ul className="linhas programas">
        {!p && <li className="medindo"><span><b>Olhando o que está aberto</b><small>Leva um segundo.</small></span></li>}
        {p && !fecham.length && <li><span><b>Nada para fechar</b></span></li>}
        {fecham.filter(x => x.memoria >= 10e6).map(linha)}</ul>
        {pequenos.length > 0 && <details><summary>{plural(pequenos.length, 'programa pequeno também fecha', 'programas pequenos também fecham')}</summary><ul className="linhas programas">{pequenos.map(linha)}</ul></details>}</section>
      {abertos}
    </>
  )
}

export function MaxLente() {
  const p = useApp(e => e.plano), m = useApp(e => e.max), ocupado = useApp(e => e.ocupado), passo = useApp(e => e.pedido?.id === 'max.ligar'), retorno = useApp(e => e.retorno), simulacao = useSimulacao(), jogo = useJogo(), principal = useApp(e => e.sistema?.telas.find(t => t.principal)?.nome ?? '')
  const fecham = p?.programas.filter(x => !x.protegido && !x.manter) ?? [], livre = fecham.reduce((s, x) => s + x.memoria, 0), ajustes = useApp(e => e.exame?.ajustes)?.filter(a => !a.impedimento && !a.reinicia && (alvo => alvo !== null && alvo !== undefined && alvo !== a.valor)(a.perfis.competitivo ?? a.perfis.resposta ?? (jogo === 'fivem' ? a.perfis.fivem : null))).length ?? 0
  const fatos = (l: [string, string | false | 0][]) => <ul className="fatos">{l.map(([a, b]) => !!b && <li key={a}><span>{a}</span><b>{b}</b></li>)}</ul>
  if (ocupado && passo) return <><h2>{simulacao ? 'Conferindo cada passo' : 'Preparando o PC'}</h2><p>{simulacao ? 'Nada está sendo mudado.' : 'Fechando programas e apagando as outras telas. A tela pode piscar.'}</p><div className="avanco vaivem" role="progressbar"><i /></div></>
  if (m?.fase) return (
    <>
      <h2>{m.fase === 'jogando' ? `Modo MAX ligado para ${m.jogo === 'outro' ? 'o jogo' : JOGO[m.jogo!]}` : m.jogo === 'outro' ? 'Tudo pronto. Abra o jogo' : `Tudo pronto. Abrindo ${JOGO[m.jogo!]}`}</h2>
      {fatos([['Memória livre a mais', tam(m.memoria)], ['Programas fechados', `${m.fechados}`], ['Telas apagadas', m.telas && `${m.telas}`], ['Serviços pausados', m.servicos && `${m.servicos}`], ['Ajustes ligados', m.ajustes && `${m.ajustes}`]])}
      {m.ficaram.length > 0 && <p className="cuidado">{m.ficaram.join(', ')} {m.ficaram.length === 1 ? 'pediu' : 'pediram'} uma resposta sua e {m.ficaram.length === 1 ? 'ficou aberto' : 'ficaram abertos'}. Pode ter algo sem salvar.</p>}
      <div className="pe"><button className="principal" disabled={ocupado} onClick={() => pedir('max.desligar')}>{ocupado ? 'Devolvendo tudo' : 'Sair do Modo MAX'}</button><small>Ao fechar o jogo, ele desliga sozinho em 30 segundos.</small></div>
    </>
  )
  if (retorno) return <Retorno titulo="Modo MAX" />
  return (
    <>
      {p ? <><Numero valor={tam(livre).split(' ')[0]} un={tam(livre).split(' ')[1]} /><p>de memória a mais para o jogo.</p>
        {fatos([['Programas que fecham', `${fecham.length}`], ['Telas que apagam', p.telas ? `${p.telas}` : false], ['Tela que fica', p.telas > 0 && principal], ['Papel de parede', p.papel && 'apaga'], ['Serviços que pausam', p.servicos.length && `${p.servicos.length}`], ['Ajustes que ligam', ajustes && `${ajustes}`]])}</> : <h2>Olhando seu PC</h2>}
      <div className="pe">
        <BotaoFirme classe="principal max" firme={!simulacao} armado="Fechar tudo mesmo?" travado={!p || ocupado} aoConfirmar={() => pedir('max.ligar', { jogo })}>Ligar Modo MAX</BotaoFirme>
        <small>{simulacao ? 'Primeiro você vê a simulação.' : 'Salve seu trabalho antes.'} Quem perguntar se quer salvar fica aberto. Os programas fechados você abre depois.</small></div>
    </>
  )
}
