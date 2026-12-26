import { useEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react'
import { concluir, enviar, irPara, mudarAparencia, PADRAO, pedir, useApp, valerDeVerdade } from './estado.ts'
import { Grafico } from './Grafico.tsx'
import { Icone } from './Icone.tsx'
import { diagnosticar, manchete, planejar, type Item } from './regras.ts'
import { com, nomeCurto, num, plural, quando, tam, tamanho, temp } from './texto.ts'
import { Internet, InternetLente, Jogos, JogosLente, Resposta, RespostaLente } from './Desempenho.tsx'
import { Luzes, LuzesLente } from './Luzes.tsx'
import { Max, MaxLente } from './Max.tsx'
import { Overclock, OverclockLente } from './Overclock.tsx'
import type { Ajuste, Area, Mudanca, Perfil, Resultado } from './tipos.ts'

// ---------- peças pequenas ----------
export const Chave = ({ ligado, aoMudar, nome, travado, oculto }: { ligado: boolean; aoMudar: (v: boolean) => void; nome: string; travado?: boolean; oculto?: boolean }) => {
  // Vai para o lado novo no clique, sem esperar o Windows. No fim da tarefa, volta a valer o que o app leu.
  const [indo, setIndo] = useState<boolean | null>(null)
  useEffect(() => { if (!travado) setIndo(null) }, [travado, ligado])
  return <label className="chave" data-travado={travado}><input type="checkbox" role="switch" checked={indo ?? ligado} disabled={travado} aria-label={nome} onChange={e => { setIndo(e.target.checked); aoMudar(e.target.checked) }} /><i aria-hidden />{!oculto && <span aria-hidden>{nome}</span>}</label>
}

export const Numero = ({ valor, un }: { valor: string; un?: string }) => <p className="numero">{valor}{un && <small>{un}</small>}</p>

/** Número que sobe até o valor medido. Quem pediu menos movimento vê o valor direto. */
function useSubida(alvo: number) {
  const [v, setV] = useState(alvo), atual = useRef(alvo)
  useEffect(() => {
    const de = atual.current, t0 = performance.now(); let q = 0
    if (de === alvo || matchMedia('(prefers-reduced-motion: reduce)').matches) { atual.current = alvo; setV(alvo); return }
    const passo = (t: number) => {
      const k = Math.min(1, (t - t0) / 900); atual.current = de + (alvo - de) * (1 - (1 - k) ** 4); setV(atual.current)
      if (k < 1) q = requestAnimationFrame(passo)
    }
    q = requestAnimationFrame(passo)
    return () => cancelAnimationFrame(q)
  }, [alvo])
  return v
}
function Bytes({ valor }: { valor: number }) { const [n, un] = tamanho(useSubida(valor)); return <Numero valor={n} un={un} /> }

/** Para o que não volta: o primeiro clique arma, o segundo executa. */
export function BotaoFirme({ children, armado, aoConfirmar, travado, firme, classe = 'principal' }: { children: ReactNode; armado: string; aoConfirmar: () => void; travado?: boolean; firme: boolean; classe?: string }) {
  const [pronto, setPronto] = useState(false)
  useEffect(() => { if (!pronto) return; const t = setTimeout(() => setPronto(false), 5000); return () => clearTimeout(t) }, [pronto])
  return <button className={classe} data-armado={pronto} disabled={travado} onClick={() => { if (firme && !pronto) return setPronto(true); setPronto(false); aoConfirmar() }}>{pronto ? armado : children}</button>
}

export const useSimulacao = () => useApp(e => e.diario?.simulacao ?? true)
const useLimpar = () => { const l = useApp(e => e.limpeza), m = useApp(e => e.limpar); return (l ?? []).filter(x => (m[x.id] ?? x.marcada) && x.bytes > 0) }
const marcar = (id: string, v: boolean) => useApp.setState(s => ({ limpar: { ...s.limpar, [id]: v } }))

/** O que aconteceu depois de apertar um botão. Só fala em sucesso com o que o app releu e conferiu. */
export function Retorno({ titulo }: { titulo?: string }) {
  const r = useApp(e => e.retorno)!, feitos = r.itens.filter(i => i.estado === 'feito'), ruins = r.itens.filter(i => i.estado === 'falhou' && i.id !== 'restauracao')
  const bytes = feitos.reduce((s, i) => s + i.bytes, 0), reiniciar = feitos.filter(i => i.reinicia), so = r.itens.length === 1 ? r.itens[0] : null
  const simulados = r.itens.filter(i => i.estado === 'simulado'), voltou = useApp(e => !!e.pedido?.id.startsWith('tempo.')), quantos = feitos.filter(i => i.id !== 'restauracao').length
  if (r.simulacao && simulados.length) return (
    <>
      <h2>Era só simulação</h2>
      <p>{so?.depois ? <>{so.nome} mudaria de <b>{so.antes}</b> para <b>{so.depois}</b>.</> : so ? `${so.nome}: ${so.mensagem?.replace('Simulação: ', '')}` : 'O app conferiu cada passo e não alterou nada no seu PC.'}</p>
      <div className="pe"><button className="principal" onClick={valerDeVerdade}>Aplicar de verdade</button><button className="quieto" onClick={concluir}>Agora não</button></div>
    </>
  )
  return (
    <>
      {bytes > 0 ? <><Bytes valor={bytes} /><p>liberados de verdade, somados arquivo por arquivo.</p></> : <h2>{ruins.length && !feitos.length ? 'Não deu certo' : titulo ?? (feitos.length ? voltou ? 'Voltou como era' : 'Pronto, conferido' : 'Já estava tudo certo')}</h2>}
      {so && !bytes ? <p>{so.mensagem}</p> : quantos > 0 && <p>{voltou ? plural(quantos, 'ajuste devolvido e conferido', 'ajustes devolvidos e conferidos') : plural(quantos, 'mudança feita e conferida', 'mudanças feitas e conferidas')}.</p>}
      {reiniciar.length > 0 && <p><b>Reinicie o PC</b> para valer: {reiniciar.map(i => i.nome).join(', ')}.</p>}
      {!so && ruins.map(i => <p key={i.id}><b>{i.nome}:</b> {i.mensagem}</p>)}
      <div className="pe">{reiniciar.length > 0 ? <><BotaoFirme firme armado="Salvou tudo? Reiniciar" aoConfirmar={() => enviar('pc.reiniciar')}>Reiniciar agora</BotaoFirme><button className="quieto" onClick={concluir}>Depois</button></>
        : <button className="principal" onClick={concluir}>Entendi</button>}{feitos.length > 0 && !voltou && <button className="quieto" onClick={() => irPara('tempo')}>Ver em Desfazer</button>}</div>
    </>
  )
}

function Trabalhando() {
  const passos = useApp(e => e.passos), itens = useApp(e => e.pedido?.itens ?? []), id = Object.keys(passos).find(k => passos[k] === null)
  const feitos = Object.values(passos).filter(Boolean).length
  return (
    <>
      <h2>{id === 'restauracao' ? 'Criando o ponto de restauração' : itens.find(i => i.id === id)?.nome ?? 'Trabalhando'}</h2>
      <p>{id === 'restauracao' ? 'O Windows pode levar um minuto aqui.' : 'Aplicando, lendo de volta e conferindo.'}</p>
      {itens.length > 0 && <div className="avanco" role="progressbar" aria-valuemin={0} aria-valuemax={itens.length} aria-valuenow={feitos}><i style={{ scale: `${Math.min(1, (feitos + 0.4) / (itens.length + 1))} 1` }} /></div>}
    </>
  )
}

/** A placa clara conta o que está acontecendo; sem tarefa, mostra o conteúdo da área. */
export const Voz = ({ children }: { children: ReactNode }) => {
  const ocupado = useApp(e => e.ocupado), retorno = useApp(e => e.retorno)
  return ocupado ? <Trabalhando /> : retorno ? <Retorno /> : <>{children}</>
}

// ---------- Início ----------
const PERFIS: Record<Perfil, [string, string]> = {
  competitivo: ['Competitivo', 'Resposta mais rápida nos jogos. Gasta mais energia.'],
  equilibrado: ['Equilibrado', 'Bom para tudo. Risco baixo.'],
  economia: ['Economia', 'Gasta menos e faz menos barulho.'],
}
function usePlano() {
  const exame = useApp(e => e.exame), limpeza = useApp(e => e.limpeza), perfil = useApp(e => e.perfil), limpar = useApp(e => e.limpar), fora = useApp(e => e.fora), inicio = useApp(e => e.inicio)
  const plano = planejar(exame?.ajustes ?? [], limpeza ?? [], perfil, limpar, exame ? inicio ?? [] : [])   // sem o exame pronto, nada entra: quem clicasse cedo faria só metade
  return { ...plano, entram: plano.itens.filter(i => !fora[i.id]), medindo: !limpeza, lendo: !exame }
}

const COR: Record<string, string> = { temporarios: 'var(--ambar)', relatorios: 'var(--ciano)', navegador: 'var(--lima)', shaders: 'var(--rosa)', lixeira: 'var(--cinza)' }

/** Uma barra só, dividida pelo tamanho de cada sobra. A cor de cada tipo é a mesma em todas as telas. */
const Partes = ({ itens }: { itens: { id: string; nome: string; bytes: number }[] }) => (
  <ul className="partes">{itens.filter(i => i.bytes).map(i => <li key={i.id} style={{ '--cor': COR[i.id], flexGrow: i.bytes } as CSSProperties} />)}</ul>
)

function Inicio() {
  const { itens, entram, certos, medindo, lendo } = usePlano(), pedido = useApp(e => e.pedido), passos = useApp(e => e.passos), fora = useApp(e => e.fora), perfil = useApp(e => e.perfil)
  const restaurar = useApp(e => e.restaurar), simulacao = useSimulacao()
  const fraco = useApp(e => e.exame?.fraco) ?? []
  const bytes = entram.reduce((s, i) => s + i.bytes, 0), ajustes = entram.filter(i => i.tipo === 'ajuste'), mudam = entram.length - entram.filter(i => i.tipo === 'limpeza').length, limpeza = entram.filter(i => i.tipo === 'limpeza')
  // Durante e depois da tarefa, a lista fica como estava: a pessoa vê cada item virar resultado.
  const preso = !!pedido, lista: Item[] = preso ? pedido.itens : itens
  const otimizar = () => pedir('otimizar', { perfil, restauracao: restaurar, ajustes: ajustes.map(i => i.id), limpeza: limpeza.map(i => i.id), inicio: entram.some(i => i.tipo === 'inicio') }, entram)
  return (
    <>
      <main className="heroi vidro" aria-live="polite">
        <Voz>
          <h1>{lendo ? 'Olhando seu Windows' : manchete(entram, medindo)}</h1>
          <div className="lado-a-lado">
            {bytes > 0 ? <><Bytes valor={bytes} /><p>de sobras<br />para limpar</p></> : medindo ? <p>Medindo cada pasta antes de sugerir qualquer coisa.</p>
              : mudam > 0 ? <><Numero valor={`${mudam}`} /><p>{mudam === 1 ? <>ajuste<br />para fazer</> : <>ajustes<br />para fazer</>}</p></> : <p>Nada a fazer agora. Volte daqui a algumas semanas.</p>}
          </div>
          {bytes > 0 && <><Partes itens={limpeza} /><ul className="legenda">{limpeza.filter(i => i.bytes).map(i => <li key={i.id} style={{ '--cor': COR[i.id] } as CSSProperties}>{i.nome}</li>)}</ul></>}
          <div className="acao">
            <button className="principal" disabled={!entram.length} onClick={otimizar}>Otimizar</button>
            <button className="principal max" onClick={() => irPara('max')}>Modo MAX</button>
            <p>{simulacao ? 'Primeiro você vê a simulação. Nada muda sem você confirmar.' : limpeza.length ? 'Os ajustes podem ser desfeitos. A limpeza, não.' : 'Tudo pode ser desfeito com um clique.'}</p>
          </div>
        </Voz>
      </main>
      <section className="plano vidro">
        <header>
          <div><h2>{preso ? 'Passo a passo' : 'O que vai ser feito'}</h2><small>{fraco.length && perfil === 'competitivo' ? `Força total para PC com ${fraco.join(', ').replace(/, ([^,]*)$/, ' e $1')}.` : PERFIS[perfil][1]}</small></div>
          <fieldset className="trilho" disabled={preso}><legend className="so-leitor">Perfil</legend>
            {(Object.keys(PERFIS) as Perfil[]).map(p => <label key={p}><input type="radio" name="perfil" checked={perfil === p} onChange={() => useApp.setState({ perfil: p, fora: {} })} /><span>{PERFIS[p][0]}</span></label>)}</fieldset>
        </header>
        <div className="rola">
          <ul className="cartoes">
            {lista.map(i => (
              <li key={i.id} className="dentro" data-fora={!preso && !!fora[i.id]}>
                <label className="marca-item"><span><strong>{i.tipo === 'limpeza' ? tam(i.bytes) : i.para}</strong>{i.tipo !== 'limpeza' && <small>hoje: {i.de?.toLowerCase()}</small>}</span>
                  <input type="checkbox" checked={preso || !fora[i.id]} disabled={preso} aria-label={i.nome} onChange={e => useApp.setState(s => ({ fora: { ...s.fora, [i.id]: !e.target.checked } }))} /><i aria-hidden /></label>
                <b>{i.nome}</b><small>{i.explica}</small>
                {preso && i.id in passos ? <Etiqueta r={passos[i.id]} /> : <span className="etiqueta" data-e="antes">{i.tipo === 'limpeza' ? 'Apaga de vez' : 'Dá para desfazer'}</span>}
              </li>
            ))}
            {medindo && !preso && <li className="dentro medindo"><strong>Medindo</strong><b>Procurando sobras</b><small>Com muitos arquivos, leva alguns segundos.</small></li>}
            {!!lista.length && <li className="dentro" data-fora={!restaurar}>
              <label className="marca-item"><span><strong>Garantia</strong></span><input type="checkbox" checked={restaurar} disabled={preso} aria-label="Ponto de restauração" onChange={e => useApp.setState({ restaurar: e.target.checked })} /><i aria-hidden /></label>
              <b>Ponto de restauração</b><small>Uma segunda segurança do Windows. O app já guarda cada valor antigo.</small>
              {preso && 'restauracao' in passos && <Etiqueta r={passos.restauracao} />}
            </li>}
          </ul>
          {!preso && certos.length > 0 && <details><summary>{plural(certos.length, 'ajuste já estava certo', 'ajustes já estavam certos')} neste perfil</summary><p>{certos.map(c => `${c.nome}: ${c.rotulo?.toLowerCase()}`).join('. ')}.</p></details>}
        </div>
      </section>
      <Agora />
    </>
  )
}

function Etiqueta({ r }: { r: Resultado | null }) {
  if (!r) return <span className="etiqueta" data-e="fazendo">Fazendo</span>
  return <span className="etiqueta" data-e={r.estado}>{{ feito: r.bytes ? tam(r.bytes) + ' liberados' : 'Conferido', igual: 'Já estava certo', simulado: 'Simulado', incompativel: 'Não se aplica', falhou: 'Não deu' }[r.estado]}</span>
}

/** Uso de cada peça neste segundo, medido. Sem leitura, a barra fica vazada e a legenda diz o motivo. */
function Barras() {
  const l = useApp(e => e.leitura), d = useApp(e => e.exame?.disco)
  const itens: [string, number | null][] = [['Vídeo', l?.gpu?.uso ?? null], ['Processador', l?.cpu.uso ?? null], ['Memória', l?.ram.usadaGb && l.ram.totalGb ? (l.ram.usadaGb / l.ram.totalGb) * 100 : null], ['Disco', d ? (1 - d.livre / d.total) * 100 : null]]
  const maior = Math.max(...itens.map(i => i[1] ?? -1))
  return <ul className="barras">{itens.map(([nome, v]) => <li key={nome} data-maior={v !== null && v === maior} data-falta={v === null}>
    <div><i style={{ '--v': Math.min(1, (v ?? 0) / 100) } as CSSProperties} /></div><strong>{v === null ? 'sem leitura' : `${Math.round(v)}%`}</strong><small>{nome}</small></li>)}</ul>
}

function Agora() {
  const ganhos = useApp(e => e.ganhos)?.filter(g => g.tamanho !== 'pequeno') ?? []
  const l = useApp(e => e.leitura), d = diagnosticar(l), ligados = useApp(e => e.inicio)?.filter(p => p.ligado && !p.escondido) ?? []
  return (
    <aside className="lente vidro">
      <h2>{d.titulo}</h2>
      <div className="lado-a-lado">{temp(l?.gpu?.temp) ? <><Numero valor={temp(l?.gpu?.temp)!} /><p>na placa<br />de vídeo</p></> : <p>{d.texto}</p>}</div>
      <Barras />
      {ganhos.length > 0 && <button className="dentro abrem" onClick={() => irPara('jogos')}>
        <span><b>{plural(ganhos.length, 'coisa segura', 'coisas seguram')} seus jogos</b><small>{ganhos[0].titulo}</small></span><Icone nome="seguir" /></button>}
      {ligados.length > 0 && <button className="dentro abrem" onClick={() => irPara('programas')}>
        <span className="rostos">{ligados.slice(0, 5).map(p => p.icone ? <img key={p.id} src={p.icone} alt="" /> : <i key={p.id} />)}</span>
        <span><b>{plural(ligados.length, 'programa abre sozinho', 'programas abrem sozinhos')}</b><small>Veja quais dá para desligar</small></span><Icone nome="seguir" /></button>}
    </aside>
  )
}

/** Molde das outras áreas: conteúdo à esquerda, conversa à direita. */
export const Duas = ({ conteudo, children }: { conteudo: ReactNode; children: ReactNode }) => <><main className="laje vidro"><div className="rola">{conteudo}</div></main><aside className="lente vidro" aria-live="polite">{children}</aside></>

// ---------- Limpeza ----------
function Limpeza() {
  const l = useApp(e => e.limpeza), m = useApp(e => e.limpar), maior = Math.max(1, ...(l ?? []).map(x => x.bytes))
  return (
    <>
      <h1>O que está ocupando espaço à toa</h1>
      <p>Downloads, documentos, senhas e abas do navegador nunca entram aqui.</p>
      <ul className="linhas largas">
        {!l && <li className="medindo"><span><b>Medindo</b><small>Com muitos arquivos, leva alguns segundos.</small></span></li>}
        {l?.map(x => {
          const vai = (m[x.id] ?? x.marcada) && x.bytes > 0
          return (
            <li key={x.id} data-fora={!vai} style={{ '--parte': x.bytes / maior, '--cor': COR[x.id] } as CSSProperties}>
              <label className="marca-item"><input type="checkbox" checked={vai} disabled={!x.bytes} onChange={e => marcar(x.id, e.target.checked)} /><i aria-hidden />
                <span><b>{x.nome}</b><small>{x.explica}</small>{(x.nota ?? x.aviso) && <small className="cuidado">{x.nota ?? x.aviso}</small>}</span></label>
              <strong>{x.bytes ? tam(x.bytes) : 'Limpo'}</strong><i className="peso" aria-hidden />
            </li>
          )
        })}
      </ul>
    </>
  )
}
function LimpezaLente() {
  const sel = useLimpar(), bytes = sel.reduce((s, x) => s + x.bytes, 0), d = useApp(e => e.exame?.disco), simulacao = useSimulacao(), lixo = sel.some(x => x.id === 'lixeira')
  const limpar = () => pedir('limpeza.executar', { itens: sel.map(x => x.id) }, sel.map(x => ({ id: x.id, tipo: 'limpeza', nome: x.nome, explica: x.explica, bytes: x.bytes })))
  return (
    <Voz>
      <Bytes valor={bytes} /><p>{bytes ? 'escolhidos para limpar.' : 'Escolha o que limpar.'}</p>{bytes > 0 && <Partes itens={sel} />}
      {d && <div className="disco dentro">
        <div className="tubo" role="img" aria-label={`Disco ${d.letra} com ${tam(d.livre)} livres de ${tam(d.total)}`}><i style={{ flex: d.total - d.livre - bytes }} /><i data-sai style={{ flex: bytes }} /><i data-livre style={{ flex: d.livre }} /></div>
        <p>Disco {d.letra} <b>{tam(d.livre)}</b> livres{bytes > 0 && <>, vai para <b>{tam(d.livre + bytes)}</b></>}</p>
      </div>}
      <div className="pe">
        <BotaoFirme firme={!simulacao && lixo} armado="Esvaziar mesmo?" travado={!bytes} aoConfirmar={limpar}>{bytes ? `Limpar ${tam(bytes)}` : 'Limpar'}</BotaoFirme>
        <small>{simulacao ? 'A simulação está ligada: nada é apagado.' : 'O que é limpo não volta.'}</small>
      </div>
    </Voz>
  )
}

// ---------- Programas ----------
function Programas() {
  const aba = useApp(e => e.aba), lista = useApp(e => e.inicio)?.filter(p => p.escondido === (aba === 'escondidos')), apps = useApp(e => e.apps), sel = useApp(e => e.remover), ocupado = useApp(e => e.ocupado), defender = useApp(e => e.plano)?.defender
  return (
    <>
      <h1>{{ abrem: 'O que abre junto com o Windows', escondidos: 'O que fica rodando escondido', vieram: 'O que veio junto com o Windows' }[aba]}</h1>
      <div className="trilho">
        <label><input type="radio" name="aba" checked={aba === 'abrem'} disabled={ocupado} onChange={() => { concluir(); useApp.setState({ aba: 'abrem' }) }} /><span>Abrem sozinhos</span></label>
        <label><input type="radio" name="aba" checked={aba === 'escondidos'} disabled={ocupado} onChange={() => { concluir(); useApp.setState({ aba: 'escondidos' }) }} /><span>Rodam escondidos</span></label>
        <label><input type="radio" name="aba" checked={aba === 'vieram'} disabled={ocupado} onChange={() => { concluir(); useApp.setState({ aba: 'vieram' }) }} /><span>Dá para remover</span></label>
      </div>
      {aba !== 'vieram' ? <ul className="linhas programas">
        {aba === 'escondidos' && <li><span className="sem-icone" /><span><b>Windows Defender</b><small>{defender === undefined ? 'Conferindo.' : defender === null ? 'O Windows não informou se ele está ligado.' : defender ? 'Está vigiando o PC. Para mudar, use a tela do Windows.' : 'A vigia em tempo real já está desligada. Não sobra FPS para ganhar aqui.'}</small></span>
          <button className="secundario" onClick={() => enviar('link.abrir', { link: 'defender' })}>Abrir no Windows</button></li>}
        {lista?.length === 0 && <li>{aba === 'abrem' ? 'Nenhum programa abre sozinho.' : 'Nenhum outro programa roda escondido.'}</li>}
        {lista?.map(p => (
          <li key={p.id} data-fora={!p.ligado}>
            {p.icone ? <img src={p.icone} alt="" /> : <span className="sem-icone" />}
            <span><b>{p.nome}</b><small>{p.aviso ?? p.fabricante ?? 'Fabricante não informado'}</small></span>
            {p.impacto && <em data-alto={p.impacto === 'alto'}>{{ alto: 'Pesa bastante', medio: 'Pesa um pouco', baixo: 'Leve' }[p.impacto]}</em>}
            <Chave oculto ligado={p.ligado} travado={p.travado || ocupado} nome={`${p.nome} ${p.escondido ? 'roda escondido' : 'abre com o Windows'}`} aoMudar={ligado => pedir('inicio.mudar', { id: p.id, ligado })} />
          </li>
        ))}
      </ul> : <ul className="linhas">
        {!apps && <li className="medindo"><span><b>Procurando</b><small>Lendo a lista de apps do Windows.</small></span></li>}
        {apps?.length === 0 && <li><span><b>Nada para remover</b><small>Nenhum app da lista está instalado.</small></span></li>}
        {apps?.map(a => <li key={a.id} data-fora={!sel[a.id]}><label className="marca-item"><input type="checkbox" checked={!!sel[a.id]} onChange={e => useApp.setState(s => ({ remover: { ...s.remover, [a.id]: e.target.checked } }))} /><i aria-hidden /><span><b>{a.nome}</b><small>{a.explica}</small></span></label></li>)}
      </ul>}
    </>
  )
}
function ProgramasLente() {
  const aba = useApp(e => e.aba), lista = useApp(e => e.inicio), apps = useApp(e => e.apps), sel = useApp(e => e.remover), simulacao = useSimulacao()
  const ligados = lista?.filter(p => p.ligado && p.escondido === (aba === 'escondidos')).length ?? 0, escolhidos = (apps ?? []).filter(a => sel[a.id]), semImpacto = !!lista && lista.every(p => !p.impacto)
  if (aba === 'escondidos') return (
    <Voz><Numero valor={`${ligados}`} /><p>{ligados === 1 ? 'roda escondido' : 'rodam escondidos'} desde que o PC liga.</p>
      <p>Desligar para o programa agora e não deixa mais ele abrir com o Windows. Se algo precisar dele, o Windows ainda consegue abrir.</p>
      <div className="pe"><BotaoFirme firme={!simulacao} armado="Parar todos mesmo?" travado={!ligados} aoConfirmar={() => pedir('servicos.parar')}>Parar todos</BotaoFirme>
        <small>A fila de impressão fica de fora. Vídeo, som, anti-cheat e antivírus nem aparecem: sem eles o PC ou o jogo para de funcionar.</small></div></Voz>
  )
  if (aba === 'abrem') return (
    <Voz><Numero valor={`${ligados}`} /><p>{ligados === 1 ? 'programa abre sozinho' : 'programas abrem sozinhos'}.</p>
      <p>Desligar aqui não desinstala: você continua abrindo o programa quando quiser.</p>
      {semImpacto && <div className="pe"><small>O Windows não informou o peso de cada um neste PC.</small></div>}</Voz>
  )
  return (
    <Voz><Numero valor={`${escolhidos.length}`} /><p>{escolhidos.length === 1 ? 'app escolhido' : 'apps escolhidos'}.</p><p>Nada vem marcado. Os apps do Xbox ficam de fora porque alguns jogos precisam deles.</p>
      <div className="pe"><BotaoFirme firme={!simulacao} armado="Remover mesmo?" travado={!escolhidos.length} aoConfirmar={() => pedir('apps.remover', { itens: escolhidos.map(a => a.id) })}>Remover escolhidos</BotaoFirme>
        <small>O app não consegue desfazer isso. Para ter de volta, instale pela Microsoft Store.</small></div></Voz>
  )
}

// ---------- Ajustes ----------
/** Proteções do Windows: o valor ligado e o desligado. */
const DEFESAS: Record<string, [string, string] | undefined> = { 'memoria-protegida': ['1', '0'], 't-spectre': ['ausente', '3,3'] }
export function Controle({ a, travado }: { a: Ajuste; travado: boolean }) {
  const [v, setV] = useState(a.valor ?? ''), i = a.opcoes.findIndex(o => o.valor === v)
  useEffect(() => setV(a.valor ?? ''), [a.valor, travado])
  const mudar = (valor: string) => { if (valor !== a.valor) pedir('ajuste.mudar', { id: a.id, valor }) }
  if (a.impedimento) return <span className="troca">Não se aplica</span>
  // Mexe na segurança do Windows: sempre dois cliques, mesmo em simulação.
  const defesa = DEFESAS[a.id]
  if (defesa) return a.valor === defesa[0] ? <BotaoFirme classe="secundario" firme armado="Desligar mesmo?" travado={travado} aoConfirmar={() => mudar(defesa[1])}>Desligar</BotaoFirme> : <button className="secundario" disabled={travado} onClick={() => mudar(defesa[0])}>Ligar de novo</button>
  if (a.opcoes.length === 1) return i === 0 ? <span className="troca">{a.rotulo}</span> : <button className="secundario" disabled={travado} onClick={() => mudar(a.opcoes[0].valor)}>Consertar</button>
  if (a.opcoes.length === 2 && i >= 0) return <Chave oculto ligado={i === 0} travado={travado} nome={a.nome} aoMudar={l => mudar(a.opcoes[l ? 0 : 1].valor)} />
  if (a.opcoes.length > 6 && a.id !== 'fivem-imagem') return <span className="regua"><output>{a.opcoes[i]?.rotulo ?? a.rotulo}</output>
    <input type="range" aria-label={a.nome} min={0} max={a.opcoes.length - 1} value={Math.max(0, i)} disabled={travado} style={{ '--p': Math.max(0, i) / (a.opcoes.length - 1) } as CSSProperties}
      onChange={e => setV(a.opcoes[+e.target.value].valor)} onPointerUp={() => mudar(v)} onKeyUp={() => mudar(v)} /></span>
  return <select aria-label={a.nome} value={v} disabled={travado} onChange={e => { setV(e.target.value); mudar(e.target.value) }}>{i < 0 && <option value={v}>{a.rotulo}</option>}{a.opcoes.map(o => <option key={o.valor} value={o.valor}>{o.rotulo}</option>)}</select>
}
function Ajustes() {
  const ajustes = (useApp(e => e.exame?.ajustes) ?? []).filter(a => a.area !== 'FiveM' && a.area !== 'Em teste'), ocupado = useApp(e => e.ocupado)   // esses ficam em Jogos
  const foco = (a: Ajuste | null) => () => useApp.setState({ foco: a?.id ?? null })
  return (
    <>
      <h1>Cada ajuste, um por um</h1>
      {[...new Set(ajustes.map(a => a.area))].map(area => (
        <section key={area}><h2>{area}</h2><ul className="linhas">{ajustes.filter(a => a.area === area).map(a => (
          <li key={a.id} onPointerEnter={foco(a)} onFocus={foco(a)}><span><b>{a.nome}</b><small>{a.impedimento ?? a.explica}</small>{a.area === 'Avançado' && !a.impedimento && <small className="cuidado">{a.risco}</small>}</span><Controle a={a} travado={ocupado} /></li>
        ))}</ul></section>
      ))}
    </>
  )
}
function AjustesLente() {
  const id = useApp(e => e.foco), a = useApp(e => e.exame?.ajustes)?.find(x => x.id === id)
  return (
    <Voz>{a ? <><h2>{a.nome}</h2><p>{a.explica}</p><p>{a.risco} {a.reinicia ? 'Precisa reiniciar o PC.' : 'Vale na hora.'}</p>
      <div className="pe"><small>Agora: <b>{a.rotulo ?? 'não disponível'}</b></small></div></> : <><h2>O app confere cada mudança</h2><p>Ele guarda o valor antigo, aplica, lê de volta e só então diz que deu certo.</p><div className="pe"><small>Passe o mouse em um ajuste para ver o risco e se precisa reiniciar.</small></div></>}</Voz>
  )
}

// ---------- Monitor ----------
export function Peca({ nome, modelo, valor, vazio = 'não disponível', extra, children }: { nome: string; modelo?: string; valor?: string; vazio?: string; extra?: (string | undefined)[]; children?: ReactNode }) {
  const e = extra?.filter(Boolean) ?? []
  return <section className="peca dentro"><div><h2>{nome}</h2><small>{modelo ?? 'Modelo não informado'}</small></div><p className="medida" data-falta={!valor}>{valor ?? vazio}</p><small className="extra">{e.join(', ')}</small>{children}</section>
}
function Monitor() {
  const l = useApp(e => e.leitura), h = useApp(e => e.hardware), g = l?.gpu, ram = l?.ram, d = l?.discos[0]
  return (
    <>
      <h1>{diagnosticar(l).titulo}</h1><p>{diagnosticar(l).texto}</p>
      <div className="pecas">
        <Peca nome="Placa de vídeo" modelo={nomeCurto(g?.nome ?? h?.gpus[0]?.nome)} valor={temp(g?.temp)} extra={[com(g?.uso, '% de uso'), com(g?.clock, ' MHz'), g?.rpm[0] ? `ventoinha a ${num(g.rpm[0])} RPM` : undefined, com(g?.watts, ' W')]}><Grafico nome="Temperatura da placa de vídeo" un="°" alto={64} tirar={x => x.gpu?.temp} /></Peca>
        <Peca nome="Processador" modelo={nomeCurto(h?.cpu?.nome)} valor={temp(l?.cpu.temp)} extra={[com(l?.cpu.uso, '% de uso'), com(l?.cpu.clock, ' MHz'), com(l?.cpu.watts, ' W')]}><Grafico nome="Uso do processador" un="%" alto={64} faixa={[0, 100]} tirar={x => x.cpu.uso} /></Peca>
        <Peca nome="Memória" modelo={h ? `${h.ram.pentes.reduce((s, p) => s + p.gb, 0)} GB ${h.ram.tipo ?? ''}` : undefined} valor={ram?.usadaGb && ram.totalGb ? `${Math.round((ram.usadaGb / ram.totalGb) * 100)}%` : undefined} extra={[com(ram?.usadaGb, ' GB em uso', 1)]}><Grafico nome="Memória em uso" un=" GB" alto={64} casas={1} faixa={[0, ram?.totalGb ?? 16]} tirar={x => x.ram.usadaGb} /></Peca>
        <Peca nome="SSD" modelo={d?.nome ?? h?.discos[0]?.nome} valor={temp(d?.temp)} extra={[com(d?.ocupado, '% ocupado')]}><Grafico nome="Temperatura do SSD" un="°" alto={64} tirar={x => x.discos[0]?.temp} /></Peca>
      </div>
    </>
  )
}
function MonitorLente() {
  const h = useApp(e => e.hardware), l = useApp(e => e.leitura), falta = !!l && l.cpu.temp === null
  if (falta && !h?.pawnIo) return <><h2>Falta uma peça para ler o processador</h2><p>O PawnIO é um driver gratuito que lê a temperatura e o consumo do processador.</p><p><b>Joga na FACEIT?</b> Não instale: o anti-cheat de lá bloqueia esse driver.</p><div className="pe"><button className="principal" onClick={() => enviar('link.abrir', { link: 'pawnio' })}>Abrir a página oficial</button></div></>
  if (falta && !h?.admin) return <><h2>Abra como administrador</h2><p>O Windows só deixa ler a temperatura do processador e do SSD com essa permissão.</p></>
  return <><Numero valor={temp(l?.gpu?.ponto ?? l?.gpu?.temp) ?? '–'} /><p>{l?.gpu?.ponto ? 'no ponto mais quente da placa de vídeo.' : 'na placa de vídeo.'}</p><p>Até 84 graus na temperatura principal é normal durante o jogo.</p></>
}

// ---------- Máquina do Tempo ----------
const SITUACAO: Record<Mudanca['situacao'], string> = { pendente: 'O PC parou no meio, vale desfazer', aplicado: '', falhou: 'O Windows recusou, nada mudou', desfeito: 'Desfeito', permanente: 'Não volta' }
function Tempo() {
  const d = useApp(e => e.diario), ocupado = useApp(e => e.ocupado), hoje = useApp(e => e.exame?.ajustes) ?? []
  return (
    <>
      <h1>{d?.itens.length ? 'Tudo que o app já mexeu' : 'O app ainda não mexeu em nada'}</h1>
      <p>{d?.itens.length ? 'O valor antigo de cada ajuste fica guardado aqui.' : 'Seu Windows está assim agora. É para cá que o “Desfazer” volta.'}</p>
      {d?.ilegivel && <p className="cuidado">O histórico anterior estava danificado e foi guardado em uma cópia, sem apagar nada.</p>}
      <ul className="linhas">{d?.itens.map(m => (
        <li key={m.id} data-fora={!m.ativa}>
          <span><b>{m.nome}</b><small className={m.situacao === 'pendente' ? 'cuidado' : undefined}>{quando(m.quando)}{SITUACAO[m.situacao] && `. ${SITUACAO[m.situacao]}.`}</small></span>
          <span className="troca">{m.situacao === 'desfeito' ? <><s>{m.depoisRotulo}</s> {m.antesRotulo}</> : <>{m.antesRotulo && <s>{m.antesRotulo}</s>} {m.depoisRotulo}</>}</span>
          {m.ativa && <button className="secundario" disabled={ocupado} aria-label={`Desfazer ${m.nome}`} onClick={() => pedir('tempo.desfazer', { numero: m.id })}>Desfazer</button>}
        </li>
      ))}
        {!d?.itens.length && hoje.filter(a => a.rotulo).map(a => <li key={a.id} className="baixa"><span><b>{a.nome}</b></span><span className="troca">{a.rotulo}</span></li>)}
      </ul>
    </>
  )
}
function TempoLente() {
  const n = useApp(e => e.diario?.itens.filter(m => m.ativa).length ?? 0)
  return (
    <Voz><Numero valor={`${n}`} /><p>{n === 1 ? 'mudança ativa.' : 'mudanças ativas.'}</p><p>Desfazer devolve cada ajuste ao que era antes do app, mesmo que você tenha mudado mais de uma vez.</p>
      <div className="pe"><button className="principal" disabled={!n} onClick={() => pedir('tempo.desfazerTudo')}>Desfazer tudo</button><small>Limpeza e apps removidos não voltam.</small></div></Voz>
  )
}

// ---------- Aparência ----------
const CORES: [string, string][] = [['#C6EE3A', 'Lima'], ['#2FD9D0', 'Ciano'], ['#FFC23D', 'Âmbar'], ['#F2788F', 'Rosa'], ['#E6E6E6', 'Branco']]
function Aparencia() {
  const a = useApp(e => e.aparencia)
  const regua = (campo: 'intensidade' | 'desfoque' | 'transparencia', nome: string, max: number) => (
    <label className="campo"><span>{nome}</span><input type="range" min={0} max={max} value={a[campo]} style={{ '--p': a[campo] / max } as CSSProperties} onChange={e => mudarAparencia({ [campo]: +e.target.value })} /></label>
  )
  const escolha = <K extends 'barra' | 'cena'>(campo: K, nome: string, ops: [typeof a[K], string][]) => (
    <fieldset className="campo"><legend>{nome}</legend><div className="trilho">{ops.map(([v, t]) => <label key={v}><input type="radio" name={campo} checked={a[campo] === v} onChange={() => mudarAparencia({ [campo]: v })} /><span>{t}</span></label>)}</div></fieldset>
  )
  return (
    <>
      <h1>Deixe do seu jeito</h1>
      <div className="campos">
        {regua('intensidade', 'Luz do fundo', 100)}{a.fundo && regua('desfoque', 'Desfoque da imagem', 40)}{regua('transparencia', 'Transparência do vidro', 100)}
        <fieldset className="campo cores"><legend>Cor de destaque</legend><div>{CORES.map(([c, n]) => <label key={c}><input type="radio" name="cor" checked={a.destaque.toUpperCase() === c} aria-label={n} onChange={() => mudarAparencia({ destaque: c })} /><span style={{ background: c }} /></label>)}
          <label className="outra" title="Escolher outra cor"><input type="color" aria-label="Outra cor" value={a.destaque} onChange={e => mudarAparencia({ destaque: e.target.value })} /><span data-ativa={!CORES.some(c => c[0] === a.destaque.toUpperCase())}>Outra</span></label></div></fieldset>
        {escolha('barra', 'Posição do menu', [['cima', 'Em cima'], ['esquerda', 'Esquerda'], ['direita', 'Direita']])}
        {escolha('cena', 'Efeitos', [['auto', 'Automáticos'], ['leve', 'Leves']])}
      </div>
    </>
  )
}
function AparenciaLente() {
  const fundo = useApp(e => e.aparencia.fundo)
  return <><h2>Sua imagem atrás do vidro</h2><p>Se ela for clara, o vidro escurece sozinho para o texto continuar fácil de ler.</p><p>Sem imagem, as luzes mostram o PC: quanto mais quente, mais alaranjadas.</p>
    <div className="pe"><button className="principal" onClick={() => enviar('aparencia.escolherFundo')}>Escolher imagem</button>
      {fundo && <button className="quieto" onClick={() => enviar('aparencia.removerFundo')}>Voltar às luzes</button>}<button className="quieto" onClick={() => mudarAparencia({ ...PADRAO, fundo })}>Restaurar aparência padrão</button></div></>
}

const duas = (Laje: () => ReactNode, Lente: () => ReactNode) => () => <Duas conteudo={<Laje />}><Lente /></Duas>
export const TELAS: Record<Area, () => ReactNode> = {
  inicio: Inicio, max: duas(Max, MaxLente), jogos: duas(Jogos, JogosLente), overclock: duas(Overclock, OverclockLente), luzes: duas(Luzes, LuzesLente), resposta: duas(Resposta, RespostaLente), internet: duas(Internet, InternetLente), limpeza: duas(Limpeza, LimpezaLente), programas: duas(Programas, ProgramasLente), ajustes: duas(Ajustes, AjustesLente),
  monitor: duas(Monitor, MonitorLente), tempo: duas(Tempo, TempoLente), aparencia: duas(Aparencia, AparenciaLente),
}
