import { useMemo } from 'react'
import * as THREE from 'three'
import { useApp } from '../estado.ts'
import type { Tela } from '../tipos.ts'
import { caixa, cilindro } from './formas.ts'
import { cartaoTeste, M } from './materiais.ts'

const NEUTRA: Tela[] = [{ nome: '', largura: 1920, altura: 1080, hz: 0, hzMax: 0, principal: true }]

/** Um monitor para cada tela detectada, na proporção e orientação reais. */
export function Telas() {
  const telas = useApp(e => e.sistema?.telas)
  const lista = (telas?.length ? telas : NEUTRA).slice(0, 3)
  return (
    <group position={[0, 0.25, 0]}>
      {lista.map((t, i) => {
        const lado = i === 0 ? 0 : i === 1 ? -1 : 1
        return (
          <group key={t.nome + i} position={lado ? [lado * 3.3, 0.1, -1.6] : [0, 0, 0]} rotation-y={-lado * 0.5}>
            <Monitor larg={t.largura} alt={t.altura} escala={i === 0 ? 1 : 0.72} nome={t.nome || 'Monitor'} linha={t.hz ? `${t.largura} × ${t.altura}, ${t.hz} Hz` : 'não detectado'} />
          </group>
        )
      })}
    </group>
  )
}

function Monitor({ larg, alt, escala, nome, linha }: { larg: number; alt: number; escala: number; nome: string; linha: string }) {
  const maior = Math.max(larg, alt), w = (larg / maior) * 4.9 * escala, h = (alt / maior) * 4.9 * escala
  const mat = useMemo(() => {
    const t = cartaoTeste(Math.round((larg / maior) * 1400), Math.round((alt / maior) * 1400), nome, linha)
    // Emissivo sem tone mapping: a cor da prévia é a cor do arquivo.
    return new THREE.MeshBasicMaterial({ map: t, toneMapped: false })
  }, [larg, alt, maior, nome, linha])
  const base = -1.95 + (escala === 1 ? 0 : 0.15)
  return (
    <group>
      <mesh geometry={caixa(w + 0.12, h + 0.14, 0.1, 0.045)} material={M.grafite} castShadow receiveShadow />
      <mesh geometry={caixa(w * 0.62, h * 0.55, 0.16, 0.06)} material={M.fosco} position-z={-0.1} castShadow />
      <mesh material={mat} position-z={0.053}><planeGeometry args={[w, h]} /></mesh>
      <mesh position-z={0.056} material={VIDRO}><planeGeometry args={[w, h]} /></mesh>
      <mesh geometry={caixa(0.34, 2.1, 0.09, 0.04, true)} material={M.aluminio} position={[0, base / 2 - 0.15, -0.25]} castShadow receiveShadow />
      <mesh geometry={caixa(1.7 * escala, 0.07, 1.15 * escala, 0.03)} material={M.aluminio} position={[0, base - 0.25, -0.05]} castShadow receiveShadow />
      <mesh geometry={cilindro(0.13, 0.05)} material={M.aco} position={[0, base - 0.2, -0.25]} />
    </group>
  )
}
const VIDRO = new THREE.MeshPhysicalMaterial({ color: '#000', roughness: 0.22, transparent: true, opacity: 0.06, envMapIntensity: 0.5, depthWrite: false })
