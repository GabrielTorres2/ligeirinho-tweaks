import { useEffect, useMemo, useState } from 'react'
import * as THREE from 'three'
import { useApp } from '../estado.ts'
import { reboco } from './materiais.ts'
import { uvMundo } from './formas.ts'

/** Parede e piso num só pano curvo, como fundo infinito de estúdio. */
const pano = (() => {
  const perfil: [number, number][] = [[11, -3.35], [2, -3.35], [-1.2, -3.35]]
  for (let a = 0; a <= 10; a++) { const t = (a / 10) * (Math.PI / 2); perfil.push([-1.2 - Math.sin(t) * 2, -1.35 - Math.cos(t) * 2]) }
  perfil.push([-3.2, 11])
  const pos: number[] = [], idx: number[] = [], xs = [-48, 60]
  perfil.forEach(([z, y]) => xs.forEach(x => pos.push(x, y, z)))
  for (let i = 0; i < perfil.length - 1; i++) { const q = i * 2; idx.push(q, q + 1, q + 2, q + 2, q + 1, q + 3) }
  const g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setIndex(idx); g.computeVertexNormals()
  // Mantém as normais suaves da curva ao projetar a textura.
  const n = g.toNonIndexed().attributes.normal.clone(), u = uvMundo(g, 0.11)
  u.setAttribute('normal', n)
  return u
})()
const parede = new THREE.MeshStandardMaterial({ color: '#a89a86', envMapIntensity: 0.55, roughness: 0.93, map: reboco, bumpMap: reboco, bumpScale: 3 })

export function Fundo() {
  const a = useApp(e => e.aparencia)
  return a.fundo ? <ImagemUsuario versao={a.fundo} desfoque={a.desfoque} intensidade={a.intensidade} /> : <mesh geometry={pano} material={parede} receiveShadow />
}

/** A foto do usuário entra na própria cena, assim o vidro do PC refrata a foto de verdade. */
function ImagemUsuario({ versao, desfoque, intensidade }: { versao: string; desfoque: number; intensidade: number }) {
  const [img, setImg] = useState<HTMLImageElement | null>(null)
  useEffect(() => { const i = new Image(); i.onload = () => setImg(i); i.src = `/fundo.jpg?v=${versao}` }, [versao])
  const mat = useMemo(() => new THREE.ShaderMaterial({
    depthTest: false, depthWrite: false, toneMapped: false,
    uniforms: { t: { value: null }, luz: { value: 1 }, prop: { value: 1 } },
    vertexShader: 'varying vec2 u; void main(){ u = uv; gl_Position = vec4(position.xy * 2.0, 1.0, 1.0); }',
    fragmentShader: `uniform sampler2D t; uniform float luz, prop; varying vec2 u;
      void main(){ float tela = float(textureSize(t,0).x) * 0.0 + prop; vec2 p = u - .5; if (tela > 1.0) p.y /= tela; else p.x *= tela;
        gl_FragColor = vec4(texture2D(t, p * .98 + .5).rgb * luz, 1.0); #include <colorspace_fragment>
      }`.replace('#include', '\n#include'),
  }), [])
  useEffect(() => {
    if (!img) return
    const el = document.createElement('canvas'), k = Math.min(1, 1600 / img.width)
    el.width = img.width * k; el.height = img.height * k
    const c = el.getContext('2d')!, b = desfoque * k * 1.6
    c.filter = b ? `blur(${b}px)` : 'none'
    c.drawImage(img, -b * 2, -b * 2, el.width + b * 4, el.height + b * 4)
    const t = new THREE.CanvasTexture(el); t.colorSpace = THREE.SRGBColorSpace
    mat.uniforms.t.value = t
    return () => t.dispose()
  }, [img, desfoque, mat])
  mat.uniforms.luz.value = 0.15 + (intensidade / 100) * 0.85
  return (
    <mesh material={mat} frustumCulled={false} renderOrder={-1000} onBeforeRender={r => { const s = r.getSize(new THREE.Vector2()); mat.uniforms.prop.value = img ? s.x / s.y / (img.width / img.height) : 1 }}>
      <planeGeometry args={[1, 1]} />
    </mesh>
  )
}
