import { useMemo } from 'react'
import * as THREE from 'three'
import { useApp } from '../estado.ts'
import { caixa, chapa, faixa, furo, helice, repetir, retangulo, tubo } from './formas.ts'
import { cartaoTeste, M, metalQuente } from './materiais.ts'
import { Gira, Peca, useCalor } from './Peca.tsx'

type V3 = [number, number, number]
const quenteCpu = metalQuente(), quenteGpu = metalQuente()
const G = {
  base: (() => { const s = retangulo(5, 3.4, 0.16); return chapa(s, 0.1, 0.03).rotateX(-Math.PI / 2) })(),
  tampo: (() => { const s = retangulo(5, 3.4, 0.16); s.holes.push(new THREE.Path(retangulo(4.45, 1.5, 0.06, 0, 0.42).getPoints(12).reverse())); return chapa(s, 0.07, 0.02).rotateX(-Math.PI / 2) })(),
  teclas: repetir(caixa(0.265, 0.05, 0.255, 0.02), faixa(5, 0.29).flatMap(z => faixa(15, 0.292).map(x => [x, 0, z] as V3))),
  carcaca: (() => { const s = retangulo(1.05, 1.05, 0.2); s.holes.push(furo(0, 0, 0.44)); return chapa(s, 0.09, 0.02).rotateX(-Math.PI / 2) })(),
  helice: helice(23, 0.42, 0.15, false),
  heatpipe: [-0.05, 0.12].map(z => tubo([[-1.7, 0.1, -1.05 + z], [-0.8, 0.1, -0.75 + z], [0, 0.1, -0.35 + z], [0.8, 0.1, -0.75 + z], [1.7, 0.1, -1.05 + z]], 0.05)),
}

/** Modelo neutro de notebook gamer. Usa as mesmas peças clicáveis e a mesma vista explodida do desktop. */
export function Notebook() {
  const l = useApp(e => e.leitura), rpm = l?.gpu?.rpm ?? []
  useCalor(quenteCpu, l?.cpu.temp); useCalor(quenteGpu, l?.gpu?.temp)
  const tela = useMemo(() => new THREE.MeshBasicMaterial({ map: cartaoTeste(1024, 640, 'Notebook', ''), toneMapped: false }), [])
  return (
    <group rotation-y={-0.1} position={[0, -0.9, 0]}>
      <Peca de={[0, -0.5, 0]}><mesh geometry={G.base} material={M.aluminioEscuro} castShadow receiveShadow /></Peca>
      <mesh geometry={caixa(4.4, 0.03, 1.7, 0.01)} material={M.pcb} position={[0, 0.07, -0.55]} receiveShadow castShadow />
      <Peca de={[0, 1.5, 0]} atraso={0.1}>
        <mesh geometry={G.tampo} material={M.aluminio} position-y={0.2} castShadow receiveShadow />
        <mesh geometry={caixa(4.44, 0.03, 1.49, 0.01)} material={M.fosco} position={[0, 0.17, -0.42]} receiveShadow />
        <mesh geometry={G.teclas} material={M.helice} position={[0, 0.215, -0.42]} castShadow receiveShadow />
        <mesh geometry={caixa(1.6, 0.012, 0.95, 0.03)} material={M.aluminioEscuro} position={[0, 0.236, 1.02]} receiveShadow />
        <group position={[0, 0.22, -1.68]} rotation-x={-0.32}>
          <mesh geometry={caixa(5, 3.2, 0.07, 0.04, true)} material={M.aluminio} position-y={1.62} castShadow receiveShadow />
          <mesh position={[0, 1.66, 0.038]} material={tela}><planeGeometry args={[4.7, 2.9]} /></mesh>
        </group>
      </Peca>
      <Peca id="cpu" de={[-0.2, 0.7, 0]} atraso={0.2} rotulo={[-0.6, 0.2, 0]}>
        <mesh geometry={caixa(0.62, 0.07, 0.62, 0.02)} material={quenteCpu} position={[-0.55, 0.13, -0.35]} castShadow />
        <group position={[-1.75, 0.13, -1.05]}><mesh geometry={G.carcaca} material={M.fosco} castShadow /><group rotation-x={-Math.PI / 2}><Gira rpm={rpm[1] ?? rpm[0]}><mesh geometry={G.helice} material={M.helice} scale={[1, 1, 0.3]} /></Gira></group></group>
      </Peca>
      <Peca id="gpu" de={[0.2, 0.7, 0]} atraso={0.2} rotulo={[0.7, 0.2, 0]}>
        <mesh geometry={caixa(0.72, 0.07, 0.72, 0.02)} material={quenteGpu} position={[0.55, 0.13, -0.35]} castShadow />
        <group position={[1.75, 0.13, -1.05]}><mesh geometry={G.carcaca} material={M.fosco} castShadow /><group rotation-x={-Math.PI / 2}><Gira rpm={rpm[0]}><mesh geometry={G.helice} material={M.helice} scale={[1, 1, 0.3]} /></Gira></group></group>
      </Peca>
      <Peca de={[0, 0.9, 0]} atraso={0.2}>{G.heatpipe.map((g, i) => <mesh key={i} geometry={g} material={M.cobre} position-y={0.08} castShadow />)}</Peca>
      <Peca id="ram" de={[0, 0.45, 0.3]} atraso={0.3} rotulo={[-1.4, 0.2, 0.3]}>
        {[0, 0.36].map(z => <mesh key={z} geometry={caixa(0.95, 0.04, 0.3, 0.01)} material={M.pcb} position={[-1.4, 0.12, -0.1 + z]} castShadow />)}
      </Peca>
      <Peca id="disco" de={[0, 0.45, 0.3]} atraso={0.34} rotulo={[1.4, 0.2, 0.2]}><mesh geometry={caixa(0.9, 0.05, 0.26, 0.01)} material={M.chip} position={[1.4, 0.12, 0.05]} castShadow /></Peca>
      <Peca de={[0, 0.1, 0.5]} atraso={0.1}><mesh geometry={caixa(3.9, 0.08, 0.95, 0.04)} material={M.grafite} position={[0, 0.1, 1.05]} castShadow /></Peca>
    </group>
  )
}
