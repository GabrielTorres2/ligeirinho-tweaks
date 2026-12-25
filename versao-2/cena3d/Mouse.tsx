import { useFrame } from '@react-three/fiber'
import { useMemo, useRef } from 'react'
import * as THREE from 'three'
import { useApp } from '../estado.ts'
import { caixa, chapa, cilindro, mola, retangulo, uvMundo } from './formas.ts'
import { M } from './materiais.ts'

// Casca do mouse como superfície: t vai do bico (0) à traseira (1), a é o ângulo da seção.
const lerp = THREE.MathUtils.lerp, passo = THREE.MathUtils.smoothstep
const curva = (pts: number[], t: number) => { const c = new THREE.SplineCurve(pts.map((y, i) => new THREE.Vector2(i / (pts.length - 1), y))); return c.getPoint(Math.min(1, Math.max(0, t))).y }
const LARG = [0.8, 0.97, 0.96, 0.87, 0.9, 1.0, 1.06, 1.06, 1.02], ALT = [0.5, 0.72, 0.92, 1.08, 1.18, 1.2, 1.12, 0.94, 0.7]
const larg = Array.from({ length: 201 }, (_, i) => curva(LARG, i / 200)), alt = Array.from({ length: 201 }, (_, i) => curva(ALT, i / 200))
const em = (v: number[], t: number) => { const f = Math.min(199.999, Math.max(0, t * 200)), i = Math.floor(f); return lerp(v[i], v[i + 1], f - i) }

function ponto(t: number, a: number, enc = 0) {
  // Traseira fecha em arco de elipse, como a palma pede.
  const z = Math.max(0, (t - 0.7) / 0.3), arco = Math.sqrt(Math.max(0, 1 - (z * 0.985) ** 2.6))
  const w = em(larg, t) * arco - enc, h = Math.max(0.1, em(alt, t) * (0.3 + 0.7 * arco) - enc), s = Math.sin(a), c = Math.cos(a)
  const bico = 1 - passo(t, 0, 0.05) // arredonda o bico
  return new THREE.Vector3(Math.sign(s) * Math.abs(s) ** 0.62 * w * (1 - bico * 0.05), Math.abs(c) ** 0.72 * h * (1 - bico * 0.12) , lerp(2.05 - enc, -2.0 + enc, t) - Math.abs(s) ** 3 * bico * 0.14)
}
/** Recorte da casca com as bordas viradas para dentro: cria o vão real entre botões e corpo. */
function recorte(t0: number, t1: number, a0: number, a1: number, enc = 0, nt = 56, na = 44) {
  const pos: number[] = [], idx: number[] = []
  for (let i = 0; i <= nt; i++) for (let j = 0; j <= na; j++) {
    const borda = Math.min(i, nt - i, j, na - j)
    const bi = Math.min(1, Math.max(0, (i - 1) / (nt - 2))), bj = Math.min(1, Math.max(0, (j - 1) / (na - 2)))
    const p = ponto(lerp(t0, t1, bi), lerp(a0, a1, bj), enc + (borda === 0 ? 0.09 : borda === 1 ? 0.014 : 0))
    pos.push(p.x, p.y, p.z)
    if (i < nt && j < na) { const q = i * (na + 1) + j; idx.push(q, q + 1, q + na + 1, q + 1, q + na + 2, q + na + 1) }
  }
  const g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setIndex(idx); g.computeVertexNormals()
  const n = g.toNonIndexed().attributes.normal.clone(), u = uvMundo(g, 0.8); u.setAttribute('normal', n)
  return u
}
const Q = Math.PI / 2
const G = {
  esq: recorte(0.0, 0.47, -1.12, -0.135), dir: recorte(0.0, 0.47, 0.135, 1.12),
  meio: recorte(0.2, 0.47, -0.115, 0.115, 0.012, 30, 10), corpo: recorte(0.482, 1, -Q, Q), ladoE: recorte(0.0, 0.47, -Q, -1.145), ladoD: recorte(0.0, 0.47, 1.145, Q),
  miolo: recorte(0.005, 0.995, -Q, Q, 0.06),
  lateral: [recorte(0.5, 0.605, -1.3, -1.1, -0.03, 20, 10), recorte(0.618, 0.725, -1.3, -1.1, -0.03, 20, 10)],
  roda: (() => { const p = new THREE.LatheGeometry([[0, -0.13], [0.3, -0.13], [0.34, -0.09], [0.34, 0.09], [0.3, 0.13], [0, 0.13]].map(([x, y]) => new THREE.Vector2(x, y)), 56); return uvMundo(p) })(),
  dentes: (() => { const g = caixa(0.035, 0.17, 0.025, 0.008); return Array.from({ length: 30 }, (_, i) => g.clone().translate(0, 0, 0.345).rotateY((i / 30) * Math.PI * 2)) })(),
  base: (() => {
    const s = new THREE.Shape(); const N = 60
    for (let i = 0; i <= N; i++) { const p = ponto(i / N, Q); i ? s.lineTo(p.x, p.z) : s.moveTo(p.x, p.z) }
    for (let i = N; i >= 0; i--) { const p = ponto(i / N, -Q); s.lineTo(p.x, p.z) }
    return chapa(s, 0.12, 0.03).rotateX(Q)
  })(),
  pes: [chapa(retangulo(1.1, 0.24, 0.12, 0, 1.55), 0.03, 0.01).rotateX(Q), chapa(retangulo(1.25, 0.3, 0.15, 0, -1.4), 0.03, 0.01).rotateX(Q)],
}

const fosco = M.fosco.clone(); fosco.color.set('#1b1c1f'); fosco.roughness = 0.52
const claro = M.fosco.clone(); claro.color.set('#cfcac0'); claro.roughness = 0.45
const lente = new THREE.MeshPhysicalMaterial({ color: '#120d0a', roughness: 0.05, clearcoat: 1, emissive: '#e6c27a', emissiveIntensity: 0 })
const aro = M.borracha.clone(); aro.color.set('#26282b'); aro.emissive = new THREE.Color('#e6c27a'); aro.emissiveIntensity = 0

export function Mouse() {
  const g = useRef<THREE.Group>(null!), m = useRef({ rx: { x: 0, v: 0 }, ry: { x: 0, v: 0 }, clique: { x: 0, v: 0 }, luz: { x: 0, v: 0 }, roda: { x: 0, v: 0 } })
  const esq = useRef<THREE.Group>(null!), dir = useRef<THREE.Group>(null!), roda = useRef<THREE.Group>(null!)
  const destaque = useMemo(() => new THREE.Color(), [])
  useFrame((_, d) => {
    const { parteMouse: p, aparencia } = useApp.getState(), dt = Math.min(d, 0.05), s = m.current
    // Sensor fica embaixo: o mouse tomba para mostrar.
    g.current.rotation.x = mola(s.rx, p === 'sensor' ? -1.95 : p === 'scroll' ? 0.32 : 0.12, dt, 0.7, 0.85)
    g.current.rotation.y = mola(s.ry, p === 'sensor' ? 0.35 : p === 'botao' ? 0.35 : 0, dt, 0.7, 0.85)
    const c = mola(s.clique, p === 'botao' ? 1 : 0, dt, 2.2, 0.5); esq.current.rotation.x = c * 0.035; esq.current.position.y = -c * 0.02
    roda.current.rotation.x += mola(s.roda, p === 'scroll' ? 2.2 : 0, dt, 0.8) * dt
    destaque.set(aparencia.destaque); lente.emissive.copy(destaque); aro.emissive.copy(destaque)
    lente.emissiveIntensity = mola(s.luz, p === 'sensor' ? 1 : 0, dt, 1.5) * 2.4; aro.emissiveIntensity = p === 'scroll' || p === 'sensor' ? 0.55 : 0
  })
  return (
    <group rotation={[0.1, 0.5, 0]} position={[0, 0.1, 0]} scale={1.15}>
      <group ref={g}><group position-y={-0.45}>
        <mesh geometry={G.miolo} material={M.borracha} castShadow />
        <mesh geometry={G.corpo} material={claro} castShadow receiveShadow />
        <group ref={esq}><mesh geometry={G.esq} material={claro} castShadow receiveShadow /></group>
        <group ref={dir}><mesh geometry={G.dir} material={claro} castShadow receiveShadow /></group>
        <mesh geometry={G.meio} material={fosco} receiveShadow />
        {[G.ladoE, G.ladoD].map((x, i) => <mesh key={i} geometry={x} material={fosco} castShadow receiveShadow />)}
        {G.lateral.map((x, i) => <mesh key={i} geometry={x} material={M.aluminioEscuro} castShadow />)}
        <group position={[0, 0.66, 1.28]} rotation-z={Q}>
          <group ref={roda} rotation-order="YXZ"><group>
            <mesh geometry={G.roda} material={M.borracha} castShadow />
            {G.dentes.map((x, i) => <mesh key={i} geometry={x} material={aro} />)}
            <mesh geometry={cilindro(0.2, 0.275)} material={M.aluminio} />
          </group></group>
        </group>
        <mesh geometry={G.base} material={fosco} position-y={-0.02} castShadow receiveShadow />
        {G.pes.map((x, i) => <mesh key={i} geometry={x} material={claro} position-y={-0.09} />)}
        <group position={[0, -0.09, 0.1]}>
          <mesh geometry={cilindro(0.34, 0.03)} material={aro} />
          <mesh geometry={cilindro(0.25, 0.04)} material={M.borracha} position-y={-0.006} />
          <mesh position-y={-0.02} material={lente} scale={[1, 0.35, 1]}><sphereGeometry args={[0.13, 32, 20]} /></mesh>
        </group>
      </group></group>
    </group>
  )
}
