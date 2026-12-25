import { useMemo } from 'react'
import * as THREE from 'three'
import { useApp } from '../estado.ts'
import { placaCurta, ventoinhasGpu } from '../regras.ts'
import { caixa, chapa, cilindro, faixa, furo, helice, repetir, retangulo, tubo } from './formas.ts'
import { M, metalQuente } from './materiais.ts'
import { Gira, Peca, useCalor } from './Peca.tsx'

type V3 = [number, number, number]
const quenteCpu = metalQuente(), quenteGpu = metalQuente(), quenteSsd = metalQuente()

const G = {
  helice: helice(9, 0.555, 0.2, false),
  heliceGpu: helice(11, 0.475, 0.15, true),
  moldura: (() => {
    const s = retangulo(1.2, 1.2, 0.07); s.holes.push(furo(0, 0, 0.575))
    return chapa(s, 0.25)
  })(),
  cantos: repetir(cilindro(0.032, 0.02, 20).clone().rotateX(Math.PI / 2), [-0.52, 0.52].flatMap(x => [-0.52, 0.52].map(y => [x, y, 0.127] as V3))),
  topo: (() => {
    const s = retangulo(4.24, 2.12, 0.07)
    for (const x of faixa(13, 0.235)) for (const y of [-0.42, 0.42]) s.holes.push(new THREE.Path(retangulo(0.075, 0.66, 0.037, x, y).getPoints(12).reverse()))
    return chapa(s, 0.09, 0.02).rotateX(-Math.PI / 2)
  })(),
  fundo: chapa(retangulo(4.24, 2.12, 0.07), 0.09, 0.02).rotateX(-Math.PI / 2),
  grade: repetir(caixa(0.13, 4.1, 0.054, 0.02, true), faixa(18, 0.112).map(z => [0, 0, z] as V3)),
  traseira: (() => {
    const s = retangulo(2.02, 4.1, 0.03); s.holes.push(furo(0.12, 1.08, 0.56))
    for (const y of faixa(5, 0.17)) s.holes.push(new THREE.Path(retangulo(1.1, 0.07, 0.03, -0.1, y - 0.62).getPoints(8).reverse()))
    return chapa(s, 0.04, 0.008).rotateY(-Math.PI / 2)
  })(),
  tampaFonte: (() => {
    const s = retangulo(3.95, 0.68, 0.03)
    for (const x of faixa(9, 0.13)) s.holes.push(new THREE.Path(retangulo(0.045, 0.4, 0.022, x + 1.15, 0).getPoints(8).reverse()))
    return chapa(s, 0.04, 0.01)
  })(),
  aletasCpu: (() => {
    const s = new THREE.Shape([[-0.25, -0.6], [-0.2, -0.6], [-0.16, -0.54], [0.16, -0.54], [0.2, -0.6], [0.25, -0.6], [0.25, 0.6], [0.2, 0.6], [0.16, 0.54], [-0.16, 0.54], [-0.2, 0.6], [-0.25, 0.6]].map(([x, y]) => new THREE.Vector2(x, y)))
    return repetir(chapa(s, 0.012, 0.002, true), faixa(30, 0.034).map(z => [0, 0, z + 0.93] as V3))
  })(),
  tampaCpu: chapa(retangulo(0.54, 1.24, 0.05), 0.035, 0.012, true),
  parafusos: repetir(cilindro(0.035, 0.03, 20).clone().rotateX(Math.PI / 2), [-0.95, 0.95].flatMap(x => [-1.95, 1.95].map(y => [x * 2, y, 0] as V3))),
  capacitores: repetir(cilindro(0.045, 0.13, 20).clone().rotateX(Math.PI / 2), [...faixa(6, 0.115).map(y => [-0.66, y + 0.55, 0.08] as V3), ...faixa(5, 0.115).map(x => [x - 0.2, 0.93, 0.08] as V3), ...faixa(4, 0.12).map(x => [x + 0.1, -0.98, 0.08] as V3)]),
  indutores: repetir(caixa(0.13, 0.13, 0.1, 0.02), [...faixa(5, 0.16).map(y => [-0.52, y + 0.55, 0.06] as V3)]),
  smd: (() => {
    let n = 9; const r = () => (n = (n * 16807) % 2147483647) / 2147483647
    return [caixa(0.034, 0.018, 0.016, 0.003), caixa(0.09, 0.09, 0.03, 0.006)].map((g, i) => repetir(g, Array.from({ length: i ? 16 : 150 }, () => [(r() - 0.5) * 2.2, (r() - 0.5) * 2.2, 0.02] as V3)))
  })(),
  dissipador: repetir(caixa(0.3, 0.06, 0.3, 0.012), faixa(11, 0.092).map(y => [0, y, 0.17] as V3)),
  conectores: repetir(caixa(0.16, 0.09, 0.1, 0.012), faixa(7, 0.3).map(x => [x, 0, 0.05] as V3)),
  penteCorpo: (() => {
    const s = new THREE.Shape([[-0.67, 0], [0.67, 0], [0.67, 0.34], [0.52, 0.4], [0.2, 0.4], [0.14, 0.36], [-0.14, 0.36], [-0.2, 0.4], [-0.52, 0.4], [-0.67, 0.34]].map(([x, y]) => new THREE.Vector2(x, y)))
    return chapa(s, 0.075, 0.012)
  })(),
}

function Ventoinha({ rpm, position, rotation }: { rpm?: number | null; position?: V3; rotation?: V3 }) {
  return (
    <group position={position} rotation={rotation}>
      <mesh geometry={G.moldura} material={M.fosco} castShadow receiveShadow />
      <mesh geometry={G.cantos} material={M.aco} />
      <Gira rpm={rpm}><mesh geometry={G.helice} material={M.helice} castShadow /><mesh geometry={cilindro(0.13, 0.012)} material={M.aluminio} rotation-x={Math.PI / 2} position-z={0.122} /></Gira>
      {[0.4, 1.97, 3.54, 5.11].map(a => <mesh key={a} geometry={caixa(0.05, 0.42, 0.02, 0.008)} material={M.fosco} position={[Math.sin(a) * 0.38, Math.cos(a) * 0.38, -0.11]} rotation-z={-a} />)}
    </group>
  )
}

function PlacaMae({ curta, slots }: { curta: boolean; slots: number }) {
  const h = curta ? 2.44 : 3.05, y0 = curta ? 0 : -0.3
  return (
    <>
      <mesh geometry={caixa(2.44, h, 0.03, 0.01)} material={M.pcb} position={[0, y0, 0]} receiveShadow castShadow />
      <mesh geometry={G.smd[0]} material={M.resistor} />
      <mesh geometry={G.smd[1]} material={M.chip} />
      <mesh geometry={caixa(0.3, 1.35, 0.44, 0.03, true)} material={M.aluminioEscuro} position={[-1.05, 0.5, 0.23]} castShadow receiveShadow />
      <mesh geometry={G.dissipador} material={M.aluminio} position={[-0.76, 0.55, 0]} castShadow receiveShadow />
      <mesh geometry={G.dissipador} material={M.aluminio} position={[-0.22, 1.07, -0.04]} rotation-z={Math.PI / 2} scale={[0.7, 0.8, 0.85]} castShadow receiveShadow />
      <mesh geometry={G.capacitores} material={M.aco} castShadow />
      <mesh geometry={G.indutores} material={M.chip} castShadow />
      {/* soquete e processador, visíveis quando o cooler se afasta */}
      <group position={[-0.2, 0.52, 0]}>
        <mesh geometry={caixa(0.62, 0.66, 0.05, 0.02)} material={M.fosco} position-z={0.035} receiveShadow />
        <mesh geometry={caixa(0.52, 0.55, 0.03, 0.012)} material={M.aco} position-z={0.065} />
        <mesh geometry={caixa(0.38, 0.38, 0.04, 0.03)} material={M.aluminio} position-z={0.095} receiveShadow />
      </group>
      {Array.from({ length: slots }, (_, i) => <mesh key={i} geometry={caixa(0.06, 1.42, 0.09, 0.012)} material={i % 2 ? M.fosco : M.chip} position={[0.44 + i * 0.125, 0.48, 0.05]} receiveShadow />)}
      <mesh geometry={caixa(0.9, 0.07, 0.11, 0.012)} material={M.aco} position={[-0.42, -0.34, 0.06]} castShadow />
      {!curta && <mesh geometry={caixa(0.9, 0.07, 0.11, 0.012)} material={M.aco} position={[-0.42, -1.2, 0.06]} castShadow />}
      <mesh geometry={caixa(0.6, 0.6, 0.1, 0.03, true)} material={M.aluminio} position={[0.72, -0.72, 0.06]} castShadow receiveShadow />
      <mesh geometry={caixa(0.44, 0.03, 0.02, 0.008)} material={M.grafite} position={[0.72, -0.62, 0.112]} />
      <mesh geometry={caixa(0.12, 0.56, 0.14, 0.015)} material={M.fosco} position={[1.13, 0.42, 0.08]} castShadow />
      <mesh geometry={G.conectores} material={M.fosco} position={[0, y0 - h / 2 + 0.08, 0]} />
      <mesh geometry={cilindro(0.1, 0.03)} material={M.aco} rotation-x={Math.PI / 2} position={[0.2, -0.75, 0.03]} />
    </>
  )
}

const tubosCpu = [-0.42, -0.21, 0, 0.21, 0.42].flatMap(y => [-1, 1].map(l => tubo([[0.02 * l, y * 0.42, 0.14], [0.1 * l, y * 0.55, 0.14], [0.145 * l, y * 0.85, 0.24], [0.145 * l, y, 0.42], [0.145 * l, y, 0.9], [0.145 * l, y, 1.47]], 0.032, 40)))

function Cooler({ rpm }: { rpm?: number | null }) {
  return (
    <>
      <mesh geometry={caixa(0.46, 0.5, 0.12, 0.02)} material={M.aluminio} position-z={0.14} castShadow />
      {tubosCpu.map((g, i) => <mesh key={i} geometry={g} material={M.cobre} castShadow />)}
      <mesh geometry={G.aletasCpu} material={quenteCpu} castShadow receiveShadow />
      <mesh geometry={G.tampaCpu} material={M.aluminio} position-z={1.45} castShadow receiveShadow />
      {[-0.42, -0.21, 0, 0.21, 0.42].flatMap(y => [-1, 1].map(l => <mesh key={y + '' + l} geometry={cilindro(0.036, 0.05, 24)} material={M.cobre} rotation-x={Math.PI / 2} position={[0.145 * l, y, 1.485]} />))}
      <Ventoinha rpm={rpm} position={[0.4, 0, 0.93]} rotation={[0, Math.PI / 2, 0]} />
    </>
  )
}

function PlacaVideo({ n, rpm }: { n: number; rpm: number[] }) {
  const L = n * 1.06 + 0.24, g = useMemo(() => {
    const xs = faixa(n, 1.06)
    const canto = (w: number, h: number, c: number) => new THREE.Shape([[-w / 2 + c, -h / 2], [w / 2 - c * 2.2, -h / 2], [w / 2, -h / 2 + c * 1.6], [w / 2, h / 2 - c], [w / 2 - c, h / 2], [-w / 2 + c * 2.2, h / 2], [-w / 2, h / 2 - c * 1.6], [-w / 2, -h / 2 + c]].map(([x, y]) => new THREE.Vector2(x, y)))
    const escura = canto(L, 1.2, 0.08); xs.forEach(x => escura.holes.push(furo(x, 0, 0.492)))
    // Placas de alumínio entre as ventoinhas: retângulo menos os dois círculos vizinhos.
    const clara = canto(L - 0.1, 1.1, 0.07); xs.forEach(x => clara.holes.push(furo(x, 0, 0.508)))
    return {
      xs, escura: chapa(escura, 0.13, 0.02), clara: chapa(clara, 0.03, 0.01),
      aletas: repetir(caixa(0.011, 1.06, 0.2, 0.002, true), faixa(Math.floor((L - 0.16) / 0.036), 0.036).map(x => [x, 0, 0] as V3)),
      cobre: [-0.3, -0.1, 0.1, 0.3].map(y => tubo([[-L / 2 + 0.1, y, 0], [0, y, 0], [L / 2 - 0.06, y, 0], [L / 2 + 0.02, y * 0.7, -0.03], [L / 2 - 0.08, y * 0.5, -0.07]], 0.03, 50)),
    }
  }, [n, L])
  return (
    <>
      <mesh geometry={g.escura} material={M.aluminioEscuro} position-z={0.17} castShadow receiveShadow />
      <mesh geometry={g.clara} material={M.aluminio} position-z={0.242} castShadow receiveShadow />
      <mesh geometry={g.aletas} material={quenteGpu} position-z={-0.01} castShadow receiveShadow />
      {g.cobre.map((c, i) => <mesh key={i} geometry={c} material={M.cobre} position-z={0.03} castShadow />)}
      <mesh geometry={caixa(L - 0.08, 1.12, 0.025, 0.01)} material={M.pcb} position-z={-0.15} />
      <mesh geometry={caixa(L, 1.18, 0.035, 0.015)} material={M.aluminio} position-z={-0.2} castShadow receiveShadow />
      {/* Fio de luz lateral: cor pela temperatura */}
      <mesh geometry={caixa(L * 0.52, 0.03, 0.035, 0.012)} material={quenteGpu} position={[0.1, 0.605, 0.12]} />
      {g.xs.map((x, i) => (
        <group key={i} position={[x, 0, 0.17]}>
          <Gira rpm={rpm[i] ?? rpm[0]}><mesh geometry={G.heliceGpu} material={M.helice} castShadow /><mesh geometry={cilindro(0.1, 0.014)} material={M.aluminio} rotation-x={Math.PI / 2} position-z={0.105} /></Gira>
        </group>
      ))}
      <mesh geometry={caixa(0.025, 1.22, 0.44, 0.006)} material={M.aco} position={[-L / 2 - 0.02, 0, 0]} castShadow />
      <mesh geometry={caixa(0.18, 0.1, 0.11, 0.012)} material={M.fosco} position={[L * 0.24, 0.6, -0.06]} />
    </>
  )
}

const cabo = (de: V3, meio: V3[], ate: V3, n: number, passo: V3) => faixa(n, 1).map(k => tubo([de, ...meio, ate].map((p, i, a) => [p[0] + passo[0] * k * (i === a.length - 1 ? 0.6 : 1), p[1] + passo[1] * k, p[2] + passo[2] * k] as V3), 0.021, 40))
const cabosPlaca = cabo([0.56, 0.98, -0.6], [[0.72, 0.98, -0.5], [0.98, 0.97, -0.55]], [1.24, 0.96, -0.98], 11, [0, 0.047, 0])

export function Pc() {
  const hw = useApp(e => e.hardware), l = useApp(e => e.leitura)
  const nGpu = ventoinhasGpu(hw?.gpus[0]?.nome, l?.gpu?.rpm.length ?? 0), curta = placaCurta(hw)
  const slots = Math.max(2, Math.min(8, hw?.ram.slots ?? 4)), pentes = Math.min(slots, hw?.ram.pentes.length || 2)
  const ondePentes = slots === 4 && pentes === 2 ? [1, 3] : Array.from({ length: pentes }, (_, i) => i)
  const fanCpu = l?.ventoinhas.find(v => /cpu/i.test(v.nome)) ?? null, fansGab = l?.ventoinhas.filter(v => v !== fanCpu) ?? []
  const ssd = l?.discos[0]?.temp
  useCalor(quenteCpu, l?.cpu.temp); useCalor(quenteGpu, l?.gpu?.temp); useCalor(quenteSsd, ssd)
  const L = nGpu * 1.06 + 0.24, xGpu = -0.72 + (L - 2.36) / 2
  const cabosGpu = useMemo(() => cabo([xGpu + L * 0.24, 0.02, 0.36], [[xGpu + L * 0.24, 0.16, 0.34], [xGpu + L * 0.24 + 0.3, 0.2, 0.0]], [1.24, 0.1, -0.98], 6, [0.03, 0, 0.018]), [L, xGpu])

  return (
    <group>
      {/* gabinete */}
      <Peca de={[0, 0, -0.75]} atraso={0.1}>
        <mesh geometry={caixa(4.0, 4.1, 0.05, 0.01)} material={M.grafite} position={[0, 0, -1]} receiveShadow castShadow />
        <mesh geometry={caixa(0.09, 0.9, 0.02, 0.04)} material={M.borracha} position={[1.24, 0.95, -0.97]} />
        <mesh geometry={caixa(0.09, 0.6, 0.02, 0.04)} material={M.borracha} position={[1.24, 0.02, -0.97]} />
      </Peca>
      <Peca de={[0, -0.55, 0]} atraso={0.15}>
        <mesh geometry={G.fundo} material={M.aluminio} position-y={-2.12} castShadow receiveShadow />
        <mesh geometry={caixa(3.95, 0.04, 1.9, 0.01)} material={M.grafite} position={[0, -1.36, 0]} castShadow receiveShadow />
        <mesh geometry={G.tampaFonte} material={M.aluminioEscuro} position={[0, -1.72, 0.95]} castShadow receiveShadow />
        {[-1.5, 1.5].map(x => <mesh key={x} geometry={caixa(0.5, 0.14, 1.8, 0.05)} material={M.borracha} position={[x, -2.22, 0]} castShadow />)}
      </Peca>
      <Peca de={[0, 0.95, 0]} atraso={0}>
        <mesh geometry={G.topo} material={M.aluminio} position-y={2.12} castShadow receiveShadow />
      </Peca>
      <Peca de={[-1.1, 0, 0]} atraso={0.1}>
        <mesh geometry={G.traseira} material={M.grafite} position-x={-2.05} castShadow receiveShadow />
        <Ventoinha rpm={fansGab[3]?.rpm ?? fansGab[0]?.rpm} position={[-1.88, 1.08, 0.12]} rotation={[0, -Math.PI / 2, 0]} />
      </Peca>
      <Peca de={[1.75, 0, 0]} atraso={0}>
        <mesh geometry={G.grade} material={M.aleta} position-x={2.08} castShadow />
        {[-1.0, 1.0].map(z => <mesh key={z} geometry={caixa(0.16, 4.16, 0.09, 0.03, true)} material={M.aluminio} position={[2.06, 0, z]} castShadow />)}
      </Peca>
      <Peca de={[0.8, 0, 0]} atraso={0.08}>
        {[1.36, 0.12, -1.12].map((y, i) => <Ventoinha key={y} rpm={fansGab[i]?.rpm} position={[1.8, y, 0]} rotation={[0, Math.PI / 2, 0]} />)}
      </Peca>

      {/* componentes */}
      <group position={[-0.72, curta ? 0.72 : 0.62, -0.93]}>
        <PlacaMae curta={curta} slots={slots} />
        <Peca id="ram" de={[0.25, 0.35, 0.95]} atraso={0.3} rotulo={[0.5, 1.15, 0.5]}>
          {ondePentes.map(i => (
            <group key={i} position={[0.44 + i * 0.125, 0.48, 0.1]} rotation={[Math.PI / 2, Math.PI / 2, 0]}>
              <mesh geometry={G.penteCorpo} material={M.aluminio} castShadow receiveShadow />
              <mesh geometry={caixa(1.3, 0.1, 0.02, 0.004)} material={M.ouro} position-y={-0.03} />
              <mesh geometry={caixa(0.9, 0.05, 0.085, 0.01)} material={M.grafite} position-y={0.22} />
            </group>
          ))}
        </Peca>
        <Peca id="disco" de={[0.1, -0.1, 0.8]} atraso={0.36} rotulo={[-0.62, -0.16, 0.1]}>
          <mesh geometry={caixa(0.86, 0.22, 0.05, 0.02)} material={quenteSsd} position={[-0.38, -0.05, 0.06]} castShadow receiveShadow />
          {faixa(4, 0.045).map(y => <mesh key={y} geometry={caixa(0.7, 0.012, 0.012, 0.004)} material={M.grafite} position={[-0.38, -0.05 + y, 0.086]} />)}
        </Peca>
        <Peca id="cpu" de={[-0.1, 0.4, 1.35]} atraso={0.22} rotulo={[0, 0.62, 1.4]} position={[-0.2, 0.52, 0.03]}>
          <Cooler rpm={fanCpu?.rpm} />
        </Peca>
      </group>
      <Peca some><group>{[...cabosPlaca, ...cabosGpu].map((g, i) => <mesh key={i} geometry={g} material={M.cabo} castShadow receiveShadow />)}</group></Peca>
      <Peca id="gpu" de={[-0.1, -0.2, 1.7]} atraso={0.16} position={[xGpu, -0.62, 0.42]} rotulo={[-L / 2 + 0.3, -0.6, 0.2]}>
        <PlacaVideo n={nGpu} rpm={l?.gpu?.rpm ?? []} />
      </Peca>
    </group>
  )
}

/** Fora do grupo principal: a tampa de vidro não pode roubar o clique das peças atrás dela. */
export function TampaVidro({ leve }: { leve: boolean }) {
  return (
    <Peca de={[-9, 0, 1.4]} atraso={0}>
      <mesh geometry={caixa(4.02, 4.1, 0.05, 0.02)} material={leve ? M.vidroLeve : M.vidro} position-z={1.05} raycast={() => null} />
      <mesh geometry={G.parafusos} material={M.aco} position-z={1.085} raycast={() => null} />
    </Peca>
  )
}
