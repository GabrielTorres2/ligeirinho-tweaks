import { useFrame, useThree, type ThreeEvent } from '@react-three/fiber'
import { useRef, useState, type ReactNode } from 'react'
import * as THREE from 'three'
import { useApp, verPeca } from '../estado.ts'
import { corCalor } from '../regras.ts'
import type { Peca as Id } from '../tipos.ts'
import { mola } from './formas.ts'

export const reduzir = matchMedia('(prefers-reduced-motion: reduce)')
type V3 = [number, number, number]
const ponto = new THREE.Vector3()
const ULTIMA = 0.5 // a peça mais atrasada; no fechamento a ordem inverte

/** Grupo que se afasta na vista explodida e, se tiver `id`, é clicável. */
export function Peca({ id, de = [0, 0, 0], atraso = 0, rotulo, some, children, ...p }: { id?: Id; de?: V3; atraso?: number; rotulo?: V3; some?: boolean; children: ReactNode; position?: V3 }) {
  const ref = useRef<THREE.Group>(null!), s = useRef({ x: 0, v: 0, h: { x: 0, v: 0 }, desde: 0, alvo: false })
  const [sobre, setSobre] = useState(false), { camera, size } = useThree()
  const aberto = useApp(e => e.aberto)
  useFrame(({ clock }, d) => {
    const m = s.current, dt = Math.min(d, 0.05)
    if (aberto !== m.alvo) { m.alvo = aberto; m.desde = clock.elapsedTime }
    const espera = aberto ? atraso : (ULTIMA - atraso) * 0.6, pronto = reduzir.matches || clock.elapsedTime - m.desde > espera
    const x = pronto ? mola(m, aberto ? 1 : 0, dt, aberto ? 0.75 : 1.5, aberto ? 0.82 : 0.95) : mola(m, m.x, dt)
    const h = mola(m.h, sobre ? 1 : 0, dt, 2)
    if (some) ref.current.scale.setScalar(Math.max(0.0001, 1 - Math.min(1, x * 3)))
    else ref.current.position.set(de[0] * x, de[1] * x, de[2] * x + h * 0.07)
    // O rótulo é HTML comum (nítido e acessível); aqui só o levamos até a peça.
    const el = rotulo && document.getElementById('rotulo-' + id)
    if (el) {
      ref.current.localToWorld(ponto.set(...rotulo)).project(camera)
      el.style.translate = `${((ponto.x + 1) / 2) * size.width}px ${((1 - ponto.y) / 2) * size.height}px`
      el.dataset.ver = String((aberto && x > 0.75) || (sobre && !aberto))
    }
  })
  const eventos = id && {
    onClick: (e: ThreeEvent<MouseEvent>) => { if (e.delta < 5) { e.stopPropagation(); setSobre(false); document.body.style.cursor = ''; verPeca(id) } },
    onPointerOver: (e: ThreeEvent<PointerEvent>) => { e.stopPropagation(); setSobre(true); document.body.style.cursor = 'pointer' },
    onPointerOut: () => { setSobre(false); document.body.style.cursor = '' },
  }
  return (
    <group {...p} {...eventos}>
      <group ref={ref}>
        {children}
      </group>
    </group>
  )
}

/** Gira em Z conforme o RPM lido. Sem leitura, fica parada: não inventamos movimento. */
export function Gira({ rpm, children }: { rpm: number | null | undefined; children: ReactNode }) {
  const ref = useRef<THREE.Group>(null!), v = useRef(0)
  useFrame((_, d) => {
    // Escala visual: a rotação real passaria de 30 voltas por segundo e viraria cintilação.
    v.current = THREE.MathUtils.damp(v.current, reduzir.matches ? 0 : ((rpm ?? 0) / 60) * Math.PI * 2 * 0.075, 1.2, d)
    ref.current.rotation.z -= v.current * Math.min(d, 0.05)
  })
  return <group ref={ref}>{children}</group>
}

const cor = new THREE.Color()
/** Leva o metal à cor da temperatura, devagar como metal de verdade. */
export function useCalor(mat: THREE.MeshPhysicalMaterial, temp: number | null | undefined) {
  useFrame((_, d) => {
    mat.color.lerp(cor.set(corCalor(temp)), 1 - Math.exp(-1.6 * d))
    mat.emissiveIntensity = THREE.MathUtils.damp(mat.emissiveIntensity, Math.max(0, ((temp ?? 0) - 74) / 30), 1.6, d)
  })
}
