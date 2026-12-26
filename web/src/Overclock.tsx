// Overclock da placa de vídeo. O app acha o ponto sozinho; a pessoa só escolhe até onde ele pode ir.
import { useRef, useState } from 'react'
import { concluir, enviar, irPara, pedir, useApp } from './estado.ts'
import { BotaoFirme, Numero, Voz, useSimulacao } from './Telas.tsx'
import { nomeCurto, num } from './texto.ts'

const NIVEIS = {
  forte: { nome: 'Forte', minutos: 5, texto: 'Sobe pouco e com mais folga. É o melhor para quase todo mundo.' },
  insano: { nome: 'Insano', minutos: 10, texto: 'Vai até perto do limite da sua placa. Mais calor, mais barulho e mais energia, e a chance de travar durante o teste é bem maior.' },
}
const sinal = (v: number) => `+${num(v, 1)}%`
const Fatos = ({ l }: { l: [string, string | false | null | undefined][] }) => <ul className="fatos">{l.map(([a, b]) => !!b && <li key={a}><span>{a}</span><b>{b}</b></li>)}</ul>

/** Para o que é arriscado de verdade: só começa depois de 3 segundos segurando, com o mouse ou o teclado. */
function Segurar({ children, travado, aoCompletar }: { children: string; travado?: boolean; aoCompletar: () => void }) {
  const [indo, setIndo] = useState(false), t = useRef(0)
  const soltar = () => { clearTimeout(t.current); setIndo(false) }
  const apertar = () => { if (travado || indo) return; setIndo(true); t.current = window.setTimeout(() => { setIndo(false); aoCompletar() }, 3000) }
  const tecla = (k: string) => k === ' ' || k === 'Enter'
  return <button className="principal segura" data-indo={indo} disabled={travado} onPointerDown={e => { if (e.button === 0) apertar() }} onPointerUp={soltar} onPointerLeave={soltar} onBlur={soltar}
    onKeyDown={e => { if (tecla(e.key)) { e.preventDefault(); if (!e.repeat) apertar() } }} onKeyUp={e => { if (tecla(e.key)) soltar() }}><span>{indo ? 'Continue segurando' : children}</span></button>
}

export function Overclock() {
  const h = useApp(e => e.hardware), nivel = useApp(e => e.nivel), ocupado = useApp(e => e.ocupado), pente = h?.ram.pentes[0], cpu = h?.cpu?.nome ?? ''
  const velocidade = pente?.mhz ?? pente?.mhzNominal
  const lento = !!pente?.mhz && !!pente.mhzNominal && pente.mhz < pente.mhzNominal - 100, sigla = /amd|ryzen/i.test(cpu) ? 'EXPO' : 'XMP'
  return (
    <>
      <h1>Sua placa de vídeo no limite dela</h1>
      <p>O app aumenta o ritmo aos poucos, confere cada degrau e para antes do ponto em que a placa erra.</p>
      <fieldset className="trilho" disabled={ocupado}><legend className="so-leitor">Até onde ir</legend>
        {(['forte', 'insano'] as const).map(n => <label key={n}><input type="radio" name="nivel" checked={nivel === n} onChange={() => { concluir(); useApp.setState({ nivel: n }) }} /><span>{NIVEIS[n].nome}</span></label>)}</fieldset>
      <p>{NIVEIS[nivel].texto}</p>
      <section><h2>Como ele cuida da placa</h2><ul className="linhas">
        <li><span><b>Confere conta por conta</b><small>A placa repete o mesmo trabalho e a resposta tem que ser sempre igual. Errou uma vez, ele volta atrás.</small></span></li>
        <li><span><b>Fica longe do calor</b><small>O teste para 5 graus antes do limite de temperatura da placa. Ele não mexe na tensão, na ventoinha nem nas proteções dela.</small></span></li>
        <li><span><b>Travou, voltou ao normal</b><small>O overclock some quando o PC reinicia. Ele só volta ao abrir o app, e se algo travou, não volta.</small></span></li>
      </ul></section>
      <section><h2>Processador e memória do PC: só pela BIOS</h2><ul className="linhas">
        {pente && velocidade && <li><span><b>{lento ? `Memória a ${pente.mhz}, feita para ${pente.mhzNominal}` : `Memória a ${velocidade}`}</b>
          <small>{lento ? `Na BIOS, ligue a opção ${sigla}. É ganho de graça, e o PC já veio pronto para isso.` : `Se a caixa dos pentes mostra um número maior, ligue a opção ${sigla} na BIOS.`}</small></span></li>}
        {cpu && <li><span><b>{nomeCurto(cpu)}</b><small>{/ryzen/i.test(cpu) ? 'A opção se chama Precision Boost Overdrive (PBO). Trocar de Auto para Enabled deixa o processador ir mais longe, com mais calor.'
          : /intel/i.test(cpu) ? 'Nos Intel, só os que têm K no final do nome aceitam overclock, e a placa-mãe precisa ser da linha Z.' : 'Procure o modelo no site do fabricante para saber se ele aceita overclock.'}</small></span></li>}
        <li><span><b>Abrir a BIOS</b><small>O PC reinicia direto nela. Se não quiser mudar nada, escolha sair sem salvar.</small></span>
          <BotaoFirme classe="secundario" firme armado="Salvou tudo? Reiniciar" travado={ocupado} aoConfirmar={() => enviar('pc.bios')}>Reiniciar na BIOS</BotaoFirme></li>
      </ul></section>
    </>
  )
}

export function OverclockLente() {
  const placa = useApp(e => e.placa), a = useApp(e => e.andamento), achado = useApp(e => e.achado), nivel = useApp(e => e.nivel), ocupado = useApp(e => e.ocupado), retorno = useApp(e => e.retorno), pedido = useApp(e => e.pedido?.id), meu = pedido === 'placa.buscar', gpus = useApp(e => e.hardware?.gpus), simulacao = useSimulacao()
  const [parando, setParando] = useState(false), n = NIVEIS[nivel]
  const comecar = () => { setParando(false); useApp.setState({ andamento: null, achado: null }); pedir('placa.buscar', { nivel }) }
  const cuidado = 'Feche os jogos e salve seu trabalho. A tela pode piscar ou travar. Se travar de vez, reinicie: a placa volta ao normal.'
  if (ocupado && meu && !simulacao) return (
    <>
      <h2 aria-live="polite">{parando ? 'Devolvendo a placa ao normal' : a?.texto ?? 'Preparando a placa'}</h2>
      <Numero valor={`${Math.round((a?.parte ?? 0) * 100)}`} un="%" />
      <div className="avanco" role="progressbar" aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.round((a?.parte ?? 0) * 100)}><i style={{ scale: `${a?.parte ?? 0} 1` }} /></div>
      {a && <Fatos l={[['Núcleo', `${num(a.nucleo)} MHz`], ['Memória', `${num(a.memoria)} MHz`], ['Temperatura', `${a.temp}°`]]} />}
      <div className="pe"><button className="quieto" disabled={parando} onClick={() => { setParando(true); enviar('medida.parar') }}>Cancelar</button><small>Não abra jogo agora. A tela pode piscar.</small></div>
    </>
  )
  if (!ocupado && meu && retorno && achado) return (
    <>
      <h2>Passou em todas as provas</h2>
      <Fatos l={[['Núcleo', `${num(achado.nucleoDe)} para ${num(achado.nucleoPara)} MHz`], ['Memória', `${num(achado.memoriaDe)} para ${num(achado.memoriaPara)} MHz`], ['Ganho no núcleo', achado.ganhoNucleo ? sinal(achado.ganhoNucleo) : 'sem diferença real'], ['Ganho na memória', achado.ganhoMemoria ? sinal(achado.ganhoMemoria) : 'sem diferença real'], ['Mais quente que ficou', `${achado.temp}°`]]} />
      <p>Medido no teste do app. No jogo o ganho costuma ser menor.</p>
      <div className="pe"><button className="principal" onClick={concluir}>Entendi</button><button className="quieto" onClick={() => irPara('jogos')}>Medir o FPS</button><small>Se algum jogo fechar sozinho ou a tela piscar, clique em Desativar aqui.</small></div>
    </>
  )
  // Ligar e desligar o que já passou nas provas é um clique: a tela vira na hora e só para se algo deu errado.
  const rapido = pedido === 'placa.ligar' || pedido === 'tempo.desfazer', virando = ocupado && rapido && !!placa
  if (!virando && (ocupado || (retorno && !(rapido && retorno.itens.every(i => i.estado === 'feito' || i.estado === 'igual'))))) return <Voz>{null}</Voz>
  if (!placa) return <h2>Olhando sua placa</h2>
  const denovo = <BotaoFirme classe="quieto" firme travado={virando} armado={nivel === 'insano' ? 'Arriscado. Salvou tudo?' : 'Salvou seu trabalho?'} aoConfirmar={comecar}>{`Testar de novo no ${n.nome}`}</BotaoFirme>
  const amd = gpus?.some(g => /amd|radeon/i.test(g.nome)), nvidia = gpus?.some(g => /nvidia|geforce/i.test(g.nome))
  if (placa.impedimento && !placa.ativo) return (
    <><h2>{nvidia ? 'Agora não dá' : 'Só placas NVIDIA por enquanto'}</h2><p>{nvidia ? placa.impedimento : amd ? 'A AMD tem um overclock automático próprio. Abra o AMD Software e procure Desempenho, depois Ajuste.' : 'O app não achou neste PC uma placa em que ele saiba mexer com segurança.'}</p></>
  )
  if (placa.ativo) return (
    <><h2>Overclock ligado</h2><p>{placa.ativo}.</p><p>Depois de reiniciar o PC, abra o app para ele voltar a valer.</p>
      <div className="pe"><button className="principal" disabled={virando} onClick={() => pedir('tempo.desfazer', { numero: placa.numero })}>{pedido === 'tempo.desfazer' && virando ? 'Desativando' : 'Desativar'}</button>{denovo}</div></>
  )
  if (placa.aprovado) return (
    <><h2>Overclock desligado</h2><p>Sua placa já passou nas provas com <b>{placa.aprovado}</b>.</p><p>Liga e desliga na hora, sem testar de novo.</p>
      <div className="pe"><button className="principal" disabled={virando} onClick={() => pedir('placa.ligar')}>{pedido === 'placa.ligar' && virando ? 'Ativando' : 'Ativar'}</button>{denovo}</div></>
  )
  return (
    <><Numero valor={`${n.minutos}`} un="minutos" /><p>na primeira vez, para achar o ponto certo da sua placa. Depois, liga e desliga na hora.</p><p>{cuidado}</p>
      <div className="pe">{nivel === 'insano' ? <Segurar aoCompletar={comecar}>Segure para ativar</Segurar> : <BotaoFirme firme armado="Salvou seu trabalho?" aoConfirmar={comecar}>Ativar overclock</BotaoFirme>}
        <small>{nivel === 'insano' ? 'Desgasta mais a placa e pode afetar a garantia.' : 'Dá para desfazer. Pode afetar a garantia de algumas marcas.'}</small></div></>
  )
}
