// Jogos, Resposta e Internet: as três telas que medem antes de mexer.
import { useEffect, useRef, useState, type CSSProperties } from 'react'
import { concluir, enviar, irPara, pedir, useApp } from './estado.ts'
import { avaliarRede, compararFps, dnsMelhor, esperaMedia, planejar } from './regras.ts'
import { BotaoFirme, Chave, Controle, Numero, Peca, useSimulacao, Voz } from './Telas.tsx'
import { Testes, TestesLente } from './Testes.tsx'
import { num, plural, quando, tam } from './texto.ts'
import type { Area, Escolha, Ganho, Objetivo, Programa } from './tipos.ts'

const ms = (v: number) => `${num(v, v < 10 ? 1 : 0)} ms`

/** O botão único de uma tela: aplica só o que ainda não está no melhor valor. */
export function useObjetivo(objetivo: Objetivo) {
  const ajustes = useApp(e => e.exame?.ajustes) ?? [], { itens, certos } = planejar(ajustes, [], objetivo, {})
  return { itens, certos, aplicar: () => pedir('otimizar', { perfil: objetivo, restauracao: false, ajustes: itens.map(i => i.id), limpeza: [] }, itens) }
}

// ---------- Jogos ----------
const TAMANHO: Record<Ganho['tamanho'], string> = { grande: 'Pesa muito', medio: 'Pesa', pequeno: 'Pesa pouco' }
const IR: Partial<Record<Area, string>> = { ajustes: 'Ver em Ajustes', internet: 'Ver em Internet', limpeza: 'Abrir Limpeza', resposta: 'Ver em Resposta' }
const LINK: Record<string, string> = { nvidia: 'Página da NVIDIA', amd: 'Página da AMD', intel: 'Página da Intel', realtek: 'Página da Realtek' }

function Aberto({ p }: { p: Programa }) {
  const ocupado = useApp(e => e.ocupado), retorno = useApp(e => e.retorno), simulacao = useSimulacao()
  const resistiu = retorno?.itens.some(i => i.id === 'programa:' + p.id && i.estado === 'falhou')
  const escolher = (escolha: Escolha) => { enviar('jogo.escolher', { id: p.id, escolha }); useApp.setState(s => ({ programas: s.programas?.map(x => (x.id === p.id ? { ...x, escolha } : x)) ?? null })) }
  return (
    <li>
      {p.icone ? <img src={p.icone} alt="" /> : <span className="sem-icone" />}
      <span><b>{p.nome}</b><small>{tam(p.memoria)} de memória{p.cpu >= 0.5 && `, ${num(p.cpu)}% do processador`}</small></span>
      {p.protegido ? <span className="troca">{p.protegido}</span> : <>
        <BotaoFirme classe="secundario" firme={!simulacao} armado={resistiu ? 'Forçar mesmo?' : 'Fechar mesmo?'} travado={ocupado} aoConfirmar={() => pedir('programa.fechar', { id: p.id, forcar: !!resistiu })}>{resistiu ? 'Forçar' : 'Fechar'}</BotaoFirme>
        <select aria-label={`${p.nome} quando um jogo abrir`} value={p.escolha} onChange={e => escolher(e.target.value as Escolha)}><option value="nada">No jogo: deixar</option><option value="frear">No jogo: frear</option><option value="fechar">No jogo: fechar</option></select></>}
    </li>
  )
}

const Abas = () => {
  const aba = useApp(e => e.abaJogo), ocupado = useApp(e => e.ocupado)
  return <div className="abas"><div className="trilho">{([['geral', 'Este PC'], ['fivem', 'FiveM'], ['valorant', 'Valorant'], ['testes', 'Testes']] as const).map(([id, nome]) =>
    <label key={id}><input type="radio" name="abaJogo" checked={aba === id} disabled={ocupado} onChange={() => { concluir(); useApp.setState({ abaJogo: id }) }} /><span>{nome}</span></label>)}</div><button className="principal max" onClick={() => irPara('max')}>Modo MAX</button></div>
}

function Fivem() {
  const l = (useApp(e => e.exame?.ajustes) ?? []).filter(a => a.area === 'FiveM'), ocupado = useApp(e => e.ocupado), motivo = l.find(a => a.impedimento)?.impedimento
  return (
    <>
      <h1>{motivo ? 'FiveM' : 'O que pesa no seu FiveM'}</h1>
      <p>{motivo ?? 'Do que mais pesa para o que menos pesa. São as mesmas opções do menu de gráficos do jogo.'}</p>
      <ul className="linhas">{!motivo && l.map(a => <li key={a.id}><span><b>{a.nome}</b><small>{a.explica}</small></span><Controle a={a} travado={ocupado} /></li>)}</ul>
    </>
  )
}
function FivemLente() {
  const { itens, certos, aplicar } = useObjetivo('fivem'), simulacao = useSimulacao(), motivo = useApp(e => e.exame?.ajustes)?.find(a => a.area === 'FiveM')?.impedimento
  if (motivo) return <Voz><h2>Nada para ajustar agora</h2><p>{motivo}</p></Voz>
  return (
    <Voz>
      {itens.length ? <><Numero valor={`${itens.length}`} /><p>{itens.length === 1 ? 'opção ainda gasta' : 'opções ainda gastam'} FPS no FiveM. {itens.length === 1 ? 'Vai ficar' : 'Vão ficar'} assim:</p>
        <ul className="fatos">{itens.map(i => <li key={i.id}><span>{i.nome}</span><b>{i.para}</b></li>)}</ul></>
        : <><h2>O FiveM já está no máximo de FPS</h2><p>{plural(certos.length, 'opção conferida', 'opções conferidas')}. O que sobra depende do servidor e do processador.</p></>}
      <div className="pe"><button className="principal" disabled={!itens.length} onClick={aplicar}>Mais FPS no FiveM</button>
        <small>O jogo fica mais feio e mais rápido. {simulacao ? 'Primeiro você vê a simulação.' : 'Dá para desfazer.'}</small></div>
    </Voz>
  )
}

function ValorantAba() {
  const l = useApp(e => e.valorant)
  return (
    <>
      <h1>{!l.length ? 'Valorant' : l.every(i => i.certo) ? 'Seu Valorant já está no mais leve' : 'O que ainda pesa no seu Valorant'}</h1>
      <p>{l.length ? 'Lido da conta que jogou por último neste PC. O app só confere: quem troca é você, dentro do jogo.' : 'Não encontrei as opções do Valorant neste PC. Abra o jogo uma vez e volte aqui.'}</p>
      <ul className="linhas">{[...l].sort((a, b) => +a.certo - +b.certo).map(i => <li key={i.nome}><span><b>{i.nome}</b><small>{i.certo ? 'Já está no melhor para FPS.' : `Troque para ${i.ideal.toLowerCase()} em ${i.onde}.`}</small></span><span className="troca" data-certo={i.certo}>{i.agora}</span></li>)}</ul>
    </>
  )
}
function ValorantLente() {
  const l = useApp(e => e.valorant), faltam = l.filter(i => !i.certo).length
  return (
    <Voz>
      {faltam ? <><Numero valor={`${faltam}`} /><p>{faltam === 1 ? 'opção para trocar' : 'opções para trocar'} dentro do jogo.</p></> : <><h2>Aqui quem manda é o processador</h2><p>Com tudo no baixo, o FPS do Valorant depende do processador e do que mais está aberto no PC.</p></>}
      <p>Confira também “Renderização com várias threads”, em Vídeo, Qualidade gráfica. A Riot recomenda ligada em processadores com 8 threads ou mais. Meça antes e depois.</p>
    </Voz>
  )
}

export const Jogos = () => { const aba = useApp(e => e.abaJogo); return <><Abas />{aba === 'fivem' ? <Fivem /> : aba === 'valorant' ? <ValorantAba /> : aba === 'testes' ? <Testes /> : <EstePc />}</> }
export const JogosLente = () => { const aba = useApp(e => e.abaJogo); return aba === 'fivem' ? <FivemLente /> : aba === 'valorant' ? <ValorantLente /> : aba === 'testes' ? <TestesLente /> : <EstePcLente /> }

function EstePc() {
  const ganhos = useApp(e => e.ganhos), programas = useApp(e => e.programas)
  return (
    <>
      <h1>{!ganhos ? 'Procurando o que segura seus jogos' : ganhos.length ? 'O que está segurando seus jogos' : 'Nada grande está segurando seus jogos'}</h1>
      <p>{ganhos?.length ? 'São coisas que um ajuste do Windows não resolve. Cada número foi medido agora, neste PC.' : ganhos ? 'O app conferiu peças, telas, rede, discos e programas abertos.' : 'Olhando peças, telas, rede, discos e programas abertos.'}</p>
      <ul className="linhas">{ganhos?.map(g => (
        <li key={g.id}><span><b>{g.titulo}</b><small>{g.texto}</small></span>
          {g.tela ? <button className="secundario" onClick={() => irPara(g.tela!)}>{IR[g.tela]}</button> : g.link ? <button className="secundario" onClick={() => enviar('link.abrir', { link: g.link })}>{LINK[g.link]}</button> : null}
          <em className="etiqueta" data-peso={g.tamanho}>{TAMANHO[g.tamanho]}</em></li>
      ))}</ul>
      <section><h2>Abertos agora</h2><ul className="linhas programas">
        {!programas && <li className="medindo"><span><b>Medindo</b><small>Dois segundos para ver quem está trabalhando.</small></span></li>}
        {programas?.map(p => <Aberto key={p.id} p={p} />)}</ul></section>
    </>
  )
}

export function Medindo() {
  const fase = useApp(e => e.fase)
  return <><h2>{fase?.fase === 'espera' ? 'Abra o jogo' : `Medindo ${fase?.nome}`}</h2><p>{fase?.fase === 'espera' ? 'A medição começa sozinha quando ele estiver na frente.' : 'Continue jogando por 30 segundos.'}</p>
    <div className="pe"><button className="principal" onClick={() => enviar('medida.parar')}>Cancelar</button></div></>
}

function EstePcLente() {
  const jogo = useApp(e => e.jogo), fps = useApp(e => e.fps), fase = useApp(e => e.fase), admin = useApp(e => e.hardware?.admin), n = useApp(e => e.programas)?.filter(p => p.escolha !== 'nada').length ?? 0
  const [ultima] = fps, anterior = fps.slice(1).find(f => f.jogo === ultima?.jogo), medindo = fase?.medida === 'fps', compara = ultima && compararFps(ultima, anterior)
  if (medindo) return <Voz><Medindo /></Voz>
  return (
    <Voz>
      <section className="modo dentro">
        <Chave ligado={jogo?.automatico ?? false} nome="Modo Jogo" aoMudar={ligado => enviar('jogo.automatico', { ligado })} />
        <p>{jogo?.jogo ? <><b>{jogo.jogo}</b> aberto. {[jogo.fechados.length && plural(jogo.fechados.length, 'programa fechado', 'programas fechados'), jogo.freados.length && plural(jogo.freados.length, 'freado', 'freados')].filter(Boolean).join(' e ') || 'Nada para mexer'}{jogo.simulacao && ', só na simulação'}.</>
          : n ? `Quando um jogo abrir, cuida de ${plural(n, 'programa', 'programas')} e devolve tudo no fim.` : 'Na lista ao lado, escolha o que frear ou fechar quando um jogo abrir.'}</p>
      </section>
      {ultima ? <><Numero valor={num(ultima.fps)!} un="FPS" /><p>em {ultima.jogo}, {quando(ultima.quando)}.</p>
          <ul className="fatos">
            <li><span>Nos piores momentos</span><b>{num(ultima.baixo)} FPS</b></li>
            <li><span>Do comando à imagem</span><b>{ultima.resposta === null ? 'não disponível' : ms(ultima.resposta)}</b></li>
            <li><span>Quem limita</span><b>{ultima.placa === null ? 'não disponível' : ultima.placa > 0.9 ? 'Placa de vídeo' : 'Processador'}</b></li></ul>
          {compara && <p>{compara}</p>}{ultima.compondo && <p>Este jogo passa pela área de trabalho do Windows. Use tela cheia para responder antes.</p>}
            {ultima.forca !== null && ultima.forca < 90 && <p><b>O processador foi segurado.</b> Ele só pôde usar até {ultima.forca}% da força. Costuma ser calor: limpe a poeira. Em notebook, deixe na tomada e em cima de algo firme.</p>}</>
          : <><h2>Meça antes e depois</h2><p>O app mede o FPS do seu jogo por 30 segundos. Meça, otimize e meça de novo na mesma cena.</p></>}
      <div className="pe"><button className="principal" disabled={!admin} onClick={() => enviar('fps.medir')}>Medir FPS</button>
        {(admin === false || !ultima) && <small>{admin === false ? 'Para medir FPS, abra o app como administrador.' : 'O medidor é da Intel e só escuta o Windows. Não entra no jogo.'}</small>}</div>
    </Voz>
  )
}

// ---------- Resposta ----------
/** Faixas que andam um número inteiro de pontos por quadro. Assim, o rastro que aparece é da tela, não do teste. */
function Rastro() {
  const [rodando, setRodando] = useState(false), [hz, setHz] = useState<number | null>(null), pista = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (!rodando) return
    let q = 0, x = 0, quadros = 0, t0 = 0, passo = 4
    const andar = (t: number) => {
      if (!t0) t0 = t
      quadros++
      if (t - t0 > 500) { const v = (quadros - 1) * 1000 / (t - t0); setHz(Math.round(v)); passo = Math.max(1, Math.round(960 / v)); quadros = 1; t0 = t }
      const p = pista.current!; x = (x + passo) % (p.clientWidth + 160)
      p.style.setProperty('--x', `${x - 160}px`)
      q = requestAnimationFrame(andar)
    }
    q = requestAnimationFrame(andar)
    return () => cancelAnimationFrame(q)
  }, [rodando])
  return (
    <section><h2>Teste de rastro (ghosting)</h2>
      <div className="pista" ref={pista} data-rodando={rodando}>{['#0c0c0d', '#4a4c50', '#c9cacc'].map((c, i) => <div key={c} style={{ background: c }}><i data-claro={i < 2}><u /><u /><u /></i></div>)}</div>
      <div className="passos"><p>{rodando ? <>Siga um bloco com os olhos. {!!hz && <b>Esta janela está em {hz} Hz.</b>}</> : 'Arraste o app para o monitor que você usa para jogar e comece.'}</p>
        <button className="secundario" onClick={() => setRodando(r => !r)}>{rodando ? 'Parar' : 'Começar'}</button></div>
      <ul className="linhas">
        <li><span><b>Sombra borrada atrás do bloco</b><small>A tela está lenta. No menu do monitor, suba um nível em Overdrive, Response Time ou Tempo de resposta.</small></span></li>
        <li><span><b>Contorno claro ou colorido atrás do bloco</b><small>A tela passou do ponto. Desça um nível. O melhor é o mais alto em que esse contorno não aparece.</small></span></li>
      </ul>
    </section>
  )
}

export function Resposta() {
  const aparelhos = useApp(e => e.entrada), mouse = useApp(e => e.mouse), telas = useApp(e => e.sistema?.telas) ?? [], tela = telas.find(t => t.principal) ?? telas[0]
  const m = aparelhos?.find(a => a.tipo === 'mouse'), t = aparelhos?.find(a => a.tipo === 'teclado'), medido = mouse?.maximo ?? 0
  useEffect(() => { enviar('mouse.medir', { ligado: true }); return () => { enviar('mouse.medir', { ligado: false }); useApp.setState({ mouse: null }) } }, [])
  const vezes = (v: number) => num(1000 / v)
  return (
    <>
      <h1>Do seu clique até a tela</h1>
      <p>Atraso zero não existe em nenhum PC. O que dá é chegar no mínimo que o seu hardware permite, e medir.</p>
      <div className="pecas trio">
        <Peca nome="Mouse" modelo={m?.nome} valor={medido > 0 ? `${num(medido)}` : undefined} vazio={mouse?.agora ? 'Mais rápido' : 'Mexa o mouse'} extra={[medido > 0 ? `avisos por segundo${m ? `, de até ${vezes(m.ms)}` : ''}. Espera média: ${num(esperaMedia(medido), 2)} ms` : m && `Em círculos grandes, sem parar. O aparelho aceita até ${vezes(m.ms)} avisos por segundo`]}>
          <div className="medidor" aria-hidden><i style={{ scale: `${Math.min(1, (mouse?.agora ?? 0) / (m ? 1000 / m.ms : 1000))} 1` }} /></div></Peca>
        <Peca nome="Teclado" modelo={t?.nome} valor={t && vezes(t.ms)} extra={[t ? `avisos por segundo, pelo que ele declara. Espera média: ${num(t.ms / 2, 2)} ms` : 'Não encontrei um teclado USB']} />
        <Peca nome="Tela" modelo={tela?.nome} valor={tela && `${tela.hz} Hz`} extra={[tela && `Espera média pela próxima imagem: ${num(esperaMedia(tela.hz), 1)} ms`]} />
      </div>
      {medido > 0 && m && medido < 700 && 1000 / m.ms >= 1000 && <p className="cuidado solto">O mouse está abaixo do que aceita. No programa dele, procure Polling Rate e escolha 1.000 ou mais.</p>}
      {telas.length > 1 && <section><h2>Outras telas</h2><ul className="linhas">{telas.filter(x => x !== tela).map((x, i) => <li key={i} className="baixa"><span><b>{x.nome}</b></span><span className="troca">{x.hz} Hz{x.hz < x.hzMax - 1 && `, aceita ${x.hzMax}`}</span></li>)}</ul></section>}
      <Rastro />
    </>
  )
}

export function RespostaLente() {
  const { itens, certos, aplicar } = useObjetivo('resposta'), simulacao = useSimulacao()
  return (
    <Voz>
      {itens.length ? <><Numero valor={`${itens.length}`} /><p>{itens.length === 1 ? 'ajuste ainda atrasa' : 'ajustes ainda atrasam'} sua resposta.</p>
        <ul className="fatos">{itens.map(i => <li key={i.id}><span>{i.nome}</span><b>{i.para}</b></li>)}</ul></>
        : <><h2>O Windows já está no menor atraso</h2><p>{plural(certos.length, 'ajuste conferido', 'ajustes conferidos')}. O que sobra depende do mouse, do teclado, da tela e do FPS.</p></>}
      <div className="pe"><button className="principal" disabled={!itens.length} onClick={aplicar}>Menor atraso</button>
        <small>{simulacao ? 'Primeiro você vê a simulação.' : 'Dá para desfazer tudo.'} No jogo, ligue o NVIDIA Reflex: é o que mais reduz o atraso.</small></div>
    </Voz>
  )
}

// ---------- Internet ----------
const FASES: Record<string, string> = { espera: 'Medindo a resposta', dns: 'Comparando servidores de nomes', desce: 'Medindo o download', sobe: 'Medindo o upload' }

export function Internet() {
  const r = useApp(e => e.rede), ajustes = (useApp(e => e.exame?.ajustes) ?? []).filter(a => a.area === 'Internet'), ocupado = useApp(e => e.ocupado), maior = Math.max(1, ...(r?.dns ?? []).map(d => d.ms ?? 0))
  const melhor = r && dnsMelhor(r), cheia = r && Math.max(r.descendo.ms ?? 0, r.subindo.ms ?? 0)
  return (
    <>
      <h1>{r ? avaliarRede(r).titulo : 'Primeiro medir, depois mexer'}</h1>
      <p>{r ? avaliarRede(r).texto : 'Nenhum programa aumenta a velocidade que você contratou. O que dá é achar o que está atrapalhando e tirar da frente.'}</p>
      {r && <div className="pecas quarteto">
        <Peca nome="Download" modelo="Baixar jogos e vídeos" valor={r.desce === null ? undefined : num(r.desce)} extra={['megabits por segundo']} />
        <Peca nome="Upload" modelo="Enviar e transmitir" valor={r.sobe === null ? undefined : num(r.sobe)} extra={['megabits por segundo']} />
        <Peca nome="Resposta" modelo="Até o servidor" valor={r.internet.ms === null ? undefined : ms(r.internet.ms)} extra={[r.internet.oscila === null ? undefined : `oscila ${ms(r.internet.oscila)}`, `${plural(r.internet.perdidos, 'perdido', 'perdidos')} de ${r.internet.enviados}`]} />
        <Peca nome="Com a rede cheia" modelo="Alguém baixando algo" valor={cheia ? ms(cheia) : undefined} extra={[r.roteador.ms === null ? undefined : `até o roteador: ${ms(r.roteador.ms)}`]} />
      </div>}
      {r && r.dns.length > 0 && <section><h2>Quem encontra os sites mais rápido (DNS)</h2><ul className="linhas largas sem-marca">{r.dns.map(d => (
        <li key={d.nome} data-fora={!d.atual} style={{ '--parte': (d.ms ?? 0) / maior, '--cor': d.atual ? 'var(--destaque)' : 'var(--cinza)' } as CSSProperties}>
          <span><b>{d.nome}</b><small>{d.atual ? 'Em uso' : melhor?.valor === d.valor ? 'Bem mais rápido que o seu' : ' '}</small></span>
          {melhor?.valor === d.valor && <button className="secundario" disabled={ocupado} onClick={() => pedir('ajuste.mudar', { id: 'rede-dns', valor: d.valor })}>Usar este</button>}
          <strong>{d.ms === null ? 'Sem resposta' : ms(d.ms)}</strong><i className="peso" aria-hidden /></li>
      ))}</ul></section>}
      <section><h2>Ajustes da internet</h2><ul className="linhas">{ajustes.map(a => <li key={a.id}><span><b>{a.nome}</b><small>{a.impedimento ?? a.explica}</small></span><Controle a={a} travado={ocupado} /></li>)}</ul></section>
    </>
  )
}

export function InternetLente() {
  const r = useApp(e => e.rede), fase = useApp(e => e.fase), { itens, aplicar } = useObjetivo('internet'), medindo = fase?.medida === 'rede', ordem = Object.keys(FASES).indexOf(fase?.fase ?? '')
  return (
    <Voz>
      {medindo ? <><h2>{FASES[fase.fase!]}</h2><p>Uns 20 segundos no total.</p><div className="avanco" role="progressbar" aria-valuemin={0} aria-valuemax={4} aria-valuenow={ordem}><i style={{ scale: `${(ordem + 0.6) / 4} 1` }} /></div></>
        : itens.length ? <><Numero valor={`${itens.length}`} /><p>{itens.length === 1 ? 'ajuste ajuda' : 'ajustes ajudam'} sua internet.</p><ul className="fatos">{itens.map(i => <li key={i.id}><span>{i.nome}</span><b>{i.para}</b></li>)}</ul></>
          : <><h2>O Windows não está limitando sua internet</h2><p>{r ? 'A partir daqui, o que muda é o cabo, o roteador ou a operadora.' : 'Meça para ver se o problema está em casa ou na operadora.'}</p></>}
      <div className="pe">
        {medindo ? <button className="principal" onClick={() => enviar('medida.parar')}>Cancelar</button> : <>
          {itens.length > 0 && <button className="principal" onClick={aplicar}>Ajustar internet</button>}
          <button className={itens.length ? 'quieto' : 'principal'} onClick={() => enviar('rede.medir')}>{r ? 'Medir de novo' : 'Medir agora'}</button></>}
        <small>{r ? `Última medida: ${quando(r.quando)}, com ${num(r.usadoMb)} MB. ` : 'O teste fala com a Cloudflare e pode usar até 1,2 GB. '}Evite medir na internet do celular.</small></div>
    </Voz>
  )
}
