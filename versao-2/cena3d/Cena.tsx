import { Environment, Lightformer } from '@react-three/drei'
import { Canvas, useFrame, useThree } from '@react-three/fiber'
import { useEffect, useMemo, useRef, useState } from 'react'
import * as THREE from 'three'
import { useApp } from '../estado.ts'
import { corCalor } from '../regras.ts'
import { Notebook } from './Notebook.tsx'
import { Mouse } from './Mouse.tsx'
import { Tecla } from './Tecla.tsx'
import { Telas } from './Telas.tsx'
import { Fundo } from './Fundo.tsx'
import { mola, type Mola } from './formas.ts'
import { janela } from './materiais.ts'
import { Pc, TampaVidro } from './Pc.tsx'
import { reduzir } from './Peca.tsx'

export type Nivel = 0 | 1 | 2 // leve, média, alta
type Vista = { alvo: [number, number, number]; dist: number; az: number; el: number }

// Um cenário só: cada área é um ponto da mesma oficina e a câmera viaja entre eles.
export const LUGAR = { pc: 0, mouse: 13, teclado: 26, tela: -14 }
const VISTAS: Record<string, Vista> = {
  inicio: { alvo: [0, -0.1, 0], dist: 12.6, az: 0.52, el: 0.2 },
  aberto: { alvo: [0.05, 0.28, 0.7], dist: 16.8, az: 0.56, el: 0.2 },
  windows: { alvo: [0, 0, 0], dist: 12.6, az: -0.42, el: 0.3 },
  monitor: { alvo: [0.1, 0.1, 0.1], dist: 10.6, az: 0.28, el: 0.05 },
  aparencia: { alvo: [0, 0.2, 0], dist: 17, az: 0.75, el: 0.1 },
  mouse: { alvo: [LUGAR.mouse, -0.1, 0], dist: 11, az: -0.62, el: 0.46 },
  teclado: { alvo: [LUGAR.teclado, 0.1, 0], dist: 11.6, az: 0.32, el: 0.16 },
  tela: { alvo: [LUGAR.tela, 0.1, -0.4], dist: 17.6, az: 0.24, el: 0.07 },
  cpu: { alvo: [-0.75, 1.15, 0.1], dist: 5.4, az: 0.62, el: 0.22 },
  gpu: { alvo: [-0.6, -0.55, 0.45], dist: 5.9, az: 0.42, el: 0.12 },
  ram: { alvo: [-0.2, 1.15, -0.4], dist: 4.6, az: 0.75, el: 0.32 },
  disco: { alvo: [-0.9, 0.55, -0.6], dist: 4.6, az: 0.3, el: 0.05 },
}

/** Arrastar gira em volta do objeto; soltar deixa correr e a troca de área devolve ao enquadramento. */
const arrasto = { yaw: 0, pitch: 0, vyaw: 0, vpitch: 0, ativo: false }

function Camera({ painel }: { painel: number }) {
  const { camera, size, gl } = useThree()
  const m = useRef<Record<string, Mola>>({}), rato = useRef({ x: 0, y: 0 })
  const area = useApp(e => e.area), peca = useApp(e => e.peca), aberto = useApp(e => e.aberto), barra = useApp(e => e.aparencia.barra)
  const chave = peca ?? (aberto ? 'aberto' : area)

  useEffect(() => {
    const el = gl.domElement
    let px = 0, py = 0
    const baixa = (e: PointerEvent) => { arrasto.ativo = true; px = e.clientX; py = e.clientY; el.setPointerCapture(e.pointerId) }
    const move = (e: PointerEvent) => {
      rato.current = { x: e.clientX / innerWidth - 0.5, y: e.clientY / innerHeight - 0.5 }
      if (!arrasto.ativo) return
      arrasto.vyaw = (e.clientX - px) * -0.0065; arrasto.vpitch = (e.clientY - py) * 0.0045
      arrasto.yaw += arrasto.vyaw; arrasto.pitch += arrasto.vpitch; px = e.clientX; py = e.clientY
    }
    const solta = () => { arrasto.ativo = false }
    el.addEventListener('pointerdown', baixa); window.addEventListener('pointermove', move); window.addEventListener('pointerup', solta)
    return () => { el.removeEventListener('pointerdown', baixa); window.removeEventListener('pointermove', move); window.removeEventListener('pointerup', solta) }
  }, [gl])
  const anterior = useRef(chave)

  useFrame((_, d) => {
    const dt = Math.min(d, 0.05), v = VISTAS[chave], primeiro = !m.current.dist
    if (anterior.current !== chave) { anterior.current = chave; arrasto.yaw = ((arrasto.yaw + Math.PI) % (Math.PI * 2)) - Math.PI }
    if (!arrasto.ativo) { arrasto.yaw += arrasto.vyaw; arrasto.pitch += arrasto.vpitch; const k = Math.exp(-3.5 * dt); arrasto.vyaw *= k; arrasto.vpitch *= k; const volta = Math.exp(-0.5 * dt); arrasto.yaw *= volta; arrasto.pitch *= volta }
    arrasto.pitch = THREE.MathUtils.clamp(arrasto.pitch, -0.5, 0.7)
    // Em janela estreita, afasta para o objeto caber no espaço que o painel deixa livre.
    const livre = Math.max(0.55, (size.width - painel - 90) / size.height), dist = v.dist * Math.max(1, 1.12 / livre)
    const alvo: Record<string, number> = { x: v.alvo[0], y: v.alvo[1], z: v.alvo[2], dist, az: v.az, el: v.el }
    for (const k in alvo) {
      const s = (m.current[k] ??= { x: primeiro && k === 'dist' ? dist * 1.25 : primeiro && k === 'az' ? v.az + 0.5 : alvo[k], v: 0 })
      if (reduzir.matches) { s.x = alvo[k]; s.v = 0 } else mola(s, alvo[k], dt, primeiro ? 0.4 : 0.42, 1)
    }
    const g = (k: string) => m.current[k].x, para = reduzir.matches ? 0 : 1
    const az = g('az') + arrasto.yaw + rato.current.x * 0.09 * para, el = THREE.MathUtils.clamp(g('el') + arrasto.pitch + rato.current.y * 0.05 * para, -0.12, 1.2)
    camera.position.set(g('x') + Math.sin(az) * Math.cos(el) * g('dist'), g('y') + Math.sin(el) * g('dist'), g('z') + Math.cos(az) * Math.cos(el) * g('dist'))
    camera.lookAt(g('x'), g('y'), g('z'))
    const lado = barra === 'esquerda' ? 74 : 0
    ;(camera as THREE.PerspectiveCamera).setViewOffset(size.width, size.height, (painel - lado) / 2, 0, size.width, size.height)
  }, -1)
  return null
}

/** Luz de dentro do gabinete: sobe com o uso real e puxa para a cor da peça mais quente. */
function LuzInterna() {
  const a = useRef<THREE.PointLight>(null!), b = useRef<THREE.PointLight>(null!), c = useMemo(() => new THREE.Color(), [])
  useFrame((_, d) => {
    const l = useApp.getState().leitura, k = 1 - Math.exp(-1.5 * Math.min(d, 0.05))
    a.current.color.lerp(c.set(corCalor(l?.cpu.temp ?? 45)).lerp(BRANCO, 0.45), k); b.current.color.lerp(c.set(corCalor(l?.gpu?.temp ?? 45)).lerp(BRANCO, 0.3), k)
    a.current.intensity += (6.5 + ((l?.cpu.uso ?? 0) / 100) * 5 - a.current.intensity) * k; b.current.intensity += (5 + ((l?.gpu?.uso ?? 0) / 100) * 6 - b.current.intensity) * k
  })
  return <><pointLight ref={a} position={[0.35, 1.85, 0.75]} distance={6} decay={1.6} intensity={0} /><pointLight ref={b} position={[0.9, -0.9, 0.7]} distance={5} decay={1.6} intensity={0} /></>
}
const BRANCO = new THREE.Color('#fff1e0')

/** O sol: um projetor com a janela da oficina. Fica mais forte quando a GPU trabalha de verdade. */
function Sol({ nivel }: { nivel: Nivel }) {
  const luz = useRef<THREE.SpotLight>(null!), alvo = useMemo(() => new THREE.Object3D(), []), m = useRef<Mola>({ x: 0, v: 0 }), f = useRef({ x: 0.3, v: 0 })
  useFrame((_, d) => {
    const e = useApp.getState(), dt = Math.min(d, 0.05)
    const x = mola(m.current, LUGAR[e.area as keyof typeof LUGAR] ?? 0, dt, reduzir.matches ? 50 : 0.42)
    luz.current.position.set(x + 7.5, 7.6, 12.5); alvo.position.set(x - 0.3, -0.2, -2); alvo.updateMatrixWorld()
    const carga = Math.max(e.leitura?.gpu?.uso ?? 0, e.leitura?.cpu.uso ?? 0) / 100
    luz.current.intensity = 8.6 * (0.45 + (e.aparencia.fundo ? 0.6 : e.aparencia.intensidade / 100) * 0.8) * (0.85 + 0.45 * mola(f.current, carga, dt, 0.25))
  })
  return (
    <>
      <primitive object={alvo} />
      <spotLight ref={luz} target={alvo} color="#ffc98c" map={janela} angle={0.46} penumbra={0.35} decay={0} castShadow={nivel > 0}
        shadow-mapSize={nivel === 2 ? 2048 : 1024} shadow-bias={-0.0006} shadow-normalBias={0.02} shadow-radius={4} shadow-blurSamples={12} shadow-camera-near={6} shadow-camera-far={34} />
    </>
  )
}

function Estudio() {
  return (
    <Environment resolution={512} frames={1} environmentIntensity={1}>
      <mesh scale={60}><sphereGeometry args={[1, 32, 16]} /><meshBasicMaterial color="#252a30" side={THREE.BackSide} /></mesh>
      <Lightformer form="rect" intensity={5} color="#ffc892" position={[9, 8, 8]} scale={[7, 5, 1]} target={[0, 0, 0]} />
      <Lightformer form="rect" intensity={2.1} color="#cfe0ec" position={[-9, 3, 7]} scale={[4, 10, 1]} target={[0, 0, 0]} />
      <Lightformer form="rect" intensity={3} color="#fff2df" position={[2, 11, -1]} scale={[12, 1.2, 1]} target={[0, 0, 0]} />
      <Lightformer form="rect" intensity={2.6} color="#ff9f5e" position={[-8, 2, -8]} scale={[2, 9, 1]} target={[0, 0, 0]} />
      <Lightformer form="rect" intensity={0.55} color="#a9b7c2" position={[0, -8, 3]} scale={[14, 6, 1]} target={[0, 0, 0]} />
      <Lightformer form="rect" intensity={2.2} color="#e9e4dc" position={[0.5, 1, 14]} scale={[0.7, 9, 1]} target={[0, 0, 0]} />
    </Environment>
  )
}

/** 60 quadros por segundo no máximo, zero quando ninguém está olhando, e desce a qualidade se a GPU não acompanhar. */
function Ritmo({ ativo, nivel, baixar }: { ativo: boolean; nivel: Nivel; baixar: () => void }) {
  const { invalidate } = useThree(), media = useRef({ t: 0, n: 0, inicio: 0 })
  useEffect(() => {
    invalidate()
    if (!ativo) return
    let id = 0, ultimo = 0
    const passo = (t: number) => { id = requestAnimationFrame(passo); if (t - ultimo >= 1000 / 60 - 1.5) { ultimo = t; invalidate() } }
    id = requestAnimationFrame(passo)
    return () => cancelAnimationFrame(id)
  }, [ativo, invalidate])
  useEffect(() => { media.current = { t: 0, n: 0, inicio: performance.now() } }, [ativo, nivel])
  useFrame((_, d) => {
    const m = media.current
    if (!ativo || performance.now() - m.inicio < 2500 || d > 0.5) return // ignora a compilação dos materiais
    m.t += d; m.n++
    if (m.n === 90) { if (m.t / m.n > 1 / 45 && nivel > 0) baixar(); m.t = m.n = 0 }
  })
  return null
}

export default function Cena({ painel }: { painel: number }) {
  const janelaApp = useApp(e => e.janela), modo = useApp(e => e.aparencia.cena)
  const [auto, setAuto] = useState<Nivel>(2), [visivel, setVisivel] = useState(!document.hidden)
  useEffect(() => { const f = () => setVisivel(!document.hidden); document.addEventListener('visibilitychange', f); return () => document.removeEventListener('visibilitychange', f) }, [])
  const nivel: Nivel = modo === 'leve' ? 0 : auto
  const hw = useApp(e => e.hardware)
  return (
    <Canvas className="cena" frameloop="demand" shadows={nivel > 0 ? 'variance' : false} dpr={[Math.min(1, devicePixelRatio), Math.max(1, Math.min(1.25, devicePixelRatio)), Math.max(1.5, Math.min(1.75, devicePixelRatio))][nivel]}
      camera={{ fov: 26, near: 0.5, far: 80 }} gl={{ antialias: true, powerPreference: 'high-performance' }} aria-hidden
      onCreated={({ gl }) => { gl.toneMapping = THREE.AgXToneMapping; gl.toneMappingExposure = 1.15 }}>
      <Ritmo ativo={visivel && janelaApp.foco && !janelaApp.minimizada} nivel={nivel} baixar={() => setAuto(n => Math.max(0, n - 1) as Nivel)} />
      <Camera painel={painel} />
      <Estudio />
      <Sol nivel={nivel} />
      <Fundo />
      <Flutua x={LUGAR.pc}>{hw?.notebook ? <Notebook /> : <><Pc /><TampaVidro leve={nivel < 2} /><LuzInterna /></>}</Flutua>
      <Flutua x={LUGAR.mouse}><Mouse /></Flutua>
      <Flutua x={LUGAR.teclado}><Tecla /></Flutua>
      <Flutua x={LUGAR.tela}><Telas /></Flutua>
    </Canvas>
  )
}

/** Objeto flutuando no seu lugar da oficina. Longe da câmera, nem entra no desenho. */
function Flutua({ x, children }: { x: number; children: React.ReactNode }) {
  const g = useRef<THREE.Group>(null!)
  useFrame(({ clock, camera }) => {
    const t = reduzir.matches ? 0 : clock.elapsedTime + x
    g.current.visible = Math.abs(camera.position.x - x) < 15
    g.current.position.y = Math.sin(t * 0.7) * 0.045; g.current.rotation.z = Math.sin(t * 0.43) * 0.006; g.current.rotation.x = Math.sin(t * 0.55) * 0.006
  })
  return <group ref={g} position-x={x}>{children}</group>
}
