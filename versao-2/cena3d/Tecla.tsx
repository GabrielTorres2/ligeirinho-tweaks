import { useFrame } from '@react-three/fiber'
import { useRef } from 'react'
import * as THREE from 'three'
import { useApp } from '../estado.ts'
import { caixa, chapa, cilindro, mola, uvMundo } from './formas.ts'
import { M } from './materiais.ts'

// Switch em corte: metade de trás de cada peça, com a face cortada voltada para quem olha.
type P = [number, number][]
const meia = (pontos: P, prof: number, chanfro = 0.012) => {
  const g = chapa(new THREE.Shape(pontos.map(([x, y]) => new THREE.Vector2(x, y))), prof, chanfro)
  return g.translate(0, 0, -prof / 2)
}
const espelho = (p: P): P => p.map(([x, y]) => [-x, y] as [number, number]).reverse()
const E = 0.17 // espessura das paredes

const caixaBaixo: P = [[-1.5, 0.3], [-1.5, -0.55], [-1.38, -1.0], [-0.42, -1.0], [-0.42, -1.42], [0.42, -1.42], [0.42, -1.0], [1.38, -1.0], [1.5, -0.55], [1.5, 0.3], [1.5 - E, 0.3], [1.5 - E, -0.5], [1.28, -1.0 + E], [0.34, -1.0 + E], [0.34, -0.42], [0.22, -0.42], [0.22, -1.0], [-0.22, -1.0], [-0.22, -0.42], [-0.34, -0.42], [-0.34, -1.0 + E], [-1.28, -1.0 + E], [-1.5 + E, -0.5], [-1.5 + E, 0.3]]
const caixaCima: P = [[0.62, 1.06], [1.02, 1.06], [1.46, 0.34], [1.72, 0.34], [1.72, 0.2], [1.3, 0.2], [0.92, 0.9], [0.62, 0.9]]
const haste: P = [[-0.56, 0.95], [-0.56, 0.0], [-0.44, -0.12], [-0.16, -0.12], [-0.16, -0.82], [0.16, -0.82], [0.16, -0.12], [0.44, -0.12], [0.56, 0.0], [0.56, 0.95], [0.3, 0.95], [0.3, 1.5], [-0.3, 1.5], [-0.3, 0.95]]
const capa: P = [[-1.95, 0.55], [-1.52, 2.0], [-1.36, 2.12], [0, 2.06], [1.36, 2.12], [1.52, 2.0], [1.95, 0.55], [1.78, 0.55], [1.4, 1.84], [0.5, 1.8], [0.5, 1.08], [0.32, 1.08], [0.32, 1.52], [-0.32, 1.52], [-0.32, 1.08], [-0.5, 1.08], [-0.5, 1.8], [-1.4, 1.84], [-1.78, 0.55]]

const espiral = (() => {
  class C extends (THREE.Curve as unknown as new () => THREE.Curve<THREE.Vector3>) { getPoint(t: number, o = new THREE.Vector3()) { const a = t * Math.PI * 2 * 8.5; const f = t < 0.09 ? t * 0.25 : t > 0.91 ? 0.9776 + (t - 0.91) * 0.25 : 0.0225 + (t - 0.09) * 1.1648; return o.set(Math.cos(a) * 0.37, f, Math.sin(a) * 0.37) } }
  return uvMundo(new THREE.TubeGeometry(new C(), 420, 0.034, 10))
})()
const G = {
  baixo: meia(caixaBaixo, 1.45), cimaD: meia(caixaCima, 1.35), cimaE: meia(espelho(caixaCima), 1.35), haste: meia(haste, 0.42), capa: meia(capa, 1.8, 0.04),
  capaFundo: chapa(new THREE.Shape(([[-1.95, 0.55], [-1.52, 2.0], [-1.36, 2.12], [0, 2.06], [1.36, 2.12], [1.52, 2.0], [1.95, 0.55]] as P).map(([x, y]) => new THREE.Vector2(x, y))), 0.16, 0.04),
  lamina: chapa(new THREE.Shape(([[0, 0], [0.05, 0], [0.05, 0.62], [-0.12, 0.86], [-0.15, 0.84], [0.0, 0.6]] as P).map(([x, y]) => new THREE.Vector2(x, y))), 0.5, 0.006),
}
const marfim = M.fosco.clone(); marfim.color.set('#e4d8c4'); marfim.roughness = 0.5
const escuro = M.fosco.clone(); escuro.color.set('#2c2e32'); escuro.roughness = 0.45
const tinta = new THREE.MeshPhysicalMaterial({ color: '#e6c27a', roughness: 0.42, clearcoat: 0.4 })
const fumaca = new THREE.MeshPhysicalMaterial({ color: '#8d8f92', roughness: 0.14, transparent: true, opacity: 0.72, clearcoat: 1, side: THREE.DoubleSide })
const CURSO = 0.52 // 4 mm na escala da cena

export function Tecla() {
  const movel = useRef<THREE.Group>(null!), mola3d = useRef<THREE.Mesh>(null!), lam = useRef<THREE.Mesh>(null!), s = useRef({ x: 0, v: 0 })
  useFrame((_, d) => {
    const { tecla, aparencia } = useApp.getState()
    // Desce rápido e volta com um repique curto, como mola de aço.
    const x = Math.max(-0.04, mola(s.current, tecla.baixa ? 1 : 0, Math.min(d, 0.05), tecla.baixa ? 7 : 4.5, tecla.baixa ? 0.9 : 0.42))
    movel.current.position.y = -x * CURSO
    mola3d.current.scale.y = 0.98 - 0.12 - x * CURSO + 0.0
    lam.current.rotation.z = -0.1 + Math.min(1, Math.max(0, x)) * 0.13
    tinta.color.set(aparencia.destaque)
  })
  return (
    <group rotation={[0, -0.12, 0]} position={[0, -0.25, 0.4]} scale={0.98}>
      {/* placa de aço e circuito, também em corte */}
      <mesh geometry={caixa(1.7, 0.14, 1.8, 0.012, false)} material={M.aluminio} position={[-2.4, 0.12, -0.9]} castShadow receiveShadow />
      <mesh geometry={caixa(1.7, 0.14, 1.8, 0.012, false)} material={M.aluminio} position={[2.4, 0.12, -0.9]} castShadow receiveShadow />
      <mesh geometry={caixa(6.5, 0.15, 1.8, 0.012)} material={M.pcb} position={[0, -1.24, -0.9]} castShadow receiveShadow />
      <mesh geometry={G.baixo} material={escuro} castShadow receiveShadow />
      <mesh geometry={G.cimaD} material={fumaca} castShadow /><mesh geometry={G.cimaE} material={fumaca} castShadow />
      <mesh ref={mola3d} geometry={espiral} material={M.aco} position={[0, -0.98 + E, 0]} castShadow />
      <mesh ref={lam} geometry={G.lamina} material={M.cobre} position={[0.86, -0.8, -0.35]} castShadow />
      <mesh geometry={caixa(0.07, 0.6, 0.18, 0.01)} material={M.cobre} position={[0.88, -1.3, -0.35]} castShadow />
      <mesh geometry={caixa(0.07, 0.6, 0.18, 0.01)} material={M.cobre} position={[-0.72, -1.3, -0.6]} castShadow />
      <group ref={movel}>
        <mesh geometry={G.haste} material={tinta} castShadow receiveShadow />
        <mesh geometry={cilindro(0.15, 0.7)} material={tinta} position={[0, -0.45, -0.02]} />
        <mesh geometry={G.capa} material={marfim} castShadow receiveShadow />
        <mesh geometry={G.capaFundo} material={marfim} position-z={-1.72} castShadow receiveShadow />
      </group>
    </group>
  )
}
