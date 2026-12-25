import * as THREE from 'three'
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'

/** Projeta a textura pela face dominante, para o escovado ter a mesma escala em toda peça. */
export function uvMundo(g: THREE.BufferGeometry, escala = 1, girar = false) {
  const n = g.index ? g.toNonIndexed() : g
  const p = n.attributes.position, uv = new Float32Array(p.count * 2)
  const a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3()
  for (let i = 0; i < p.count; i += 3) {
    a.fromBufferAttribute(p, i); b.fromBufferAttribute(p, i + 1).sub(a); c.fromBufferAttribute(p, i + 2).sub(a)
    b.cross(c)
    const ax = Math.abs(b.x), ay = Math.abs(b.y), az = Math.abs(b.z)
    for (let k = 0; k < 3; k++) {
      const x = p.getX(i + k), y = p.getY(i + k), z = p.getZ(i + k)
      let [u, v] = az >= ax && az >= ay ? [x, y] : ax >= ay ? [z, y] : [x, z]
      if (girar) [u, v] = [v, u]
      uv[(i + k) * 2] = u * escala; uv[(i + k) * 2 + 1] = v * escala
    }
  }
  n.setAttribute('uv', new THREE.BufferAttribute(uv, 2))
  return n
}

const cache = new Map<string, THREE.BufferGeometry>()
export function caixa(w: number, h: number, d: number, r = 0.015, girar = false) {
  const k = [w, h, d, r, girar].join()
  let g = cache.get(k)
  if (!g) cache.set(k, (g = uvMundo(new RoundedBoxGeometry(w, h, d, 3, Math.min(r, w / 2.01, h / 2.01, d / 2.01)), 1, girar)))
  return g
}
export function cilindro(r: number, h: number, lados = 40, r2 = r) {
  const k = 'c' + [r, h, lados, r2].join()
  let g = cache.get(k)
  if (!g) {
    // Torno com quinas chanfradas: pega um fio de luz que o cilindro puro não pega.
    const b = Math.min(0.02, h / 4, r / 4)
    g = new THREE.LatheGeometry([[0, -h / 2], [r - b, -h / 2], [r, -h / 2 + b], [r2, h / 2 - b], [r2 - b, h / 2], [0, h / 2]].map(([x, y]) => new THREE.Vector2(Math.max(x, 0), y)), lados)
    g = g.toNonIndexed(); g.computeVertexNormals(); g = suavizar(g)
    cache.set(k, g)
  }
  return g
}
/** Suaviza só entre faces quase alinhadas, para manter as quinas vivas. */
export function suavizar(g: THREE.BufferGeometry, limite = 0.8) {
  const p = g.attributes.position, n = g.attributes.normal, mapa = new Map<string, number[]>()
  for (let i = 0; i < p.count; i++) { const k = [p.getX(i), p.getY(i), p.getZ(i)].map(v => Math.round(v * 1e4)).join(); (mapa.get(k) ?? mapa.set(k, []).get(k)!).push(i) }
  const saida = new Float32Array(n.array.length), a = new THREE.Vector3(), b = new THREE.Vector3(), s = new THREE.Vector3()
  for (const ids of mapa.values()) for (const i of ids) {
    a.fromBufferAttribute(n, i); s.set(0, 0, 0)
    for (const j of ids) { b.fromBufferAttribute(n, j); if (a.dot(b) > limite) s.add(b) }
    s.normalize().toArray(saida, i * 3)
  }
  g.setAttribute('normal', new THREE.BufferAttribute(saida, 3))
  return g
}

export function chapa(forma: THREE.Shape, esp: number, chanfro = 0.012, girar = false) {
  const g = new THREE.ExtrudeGeometry(forma, { depth: Math.max(0.001, esp - chanfro * 2), bevelEnabled: chanfro > 0, bevelSize: chanfro, bevelThickness: chanfro, bevelOffset: -chanfro, bevelSegments: 2, curveSegments: 40 })
  g.translate(0, 0, -esp / 2 + chanfro)
  return uvMundo(g, 1, girar)
}
export function retangulo(w: number, h: number, r: number, cx = 0, cy = 0) {
  const s = new THREE.Shape(), x = cx - w / 2, y = cy - h / 2
  s.moveTo(x + r, y).lineTo(x + w - r, y).absarc(x + w - r, y + r, r, -Math.PI / 2, 0).lineTo(x + w, y + h - r).absarc(x + w - r, y + h - r, r, 0, Math.PI / 2)
    .lineTo(x + r, y + h).absarc(x + r, y + h - r, r, Math.PI / 2, Math.PI).lineTo(x, y + r).absarc(x + r, y + r, r, Math.PI, Math.PI * 1.5)
  return s
}
export const furo = (x: number, y: number, r: number) => new THREE.Path().absarc(x, y, r, 0, Math.PI * 2, true)

/** Hélice com pás torcidas e varridas. Gira em torno de Z. */
export function helice(pas: number, raio: number, cubo: number, anel: boolean) {
  const partes: THREE.BufferGeometry[] = [], NR = 10, NS = 7
  for (let k = 0; k < pas; k++) {
    const pos: number[] = [], idx: number[] = [], ang0 = (k / pas) * Math.PI * 2
    for (let i = 0; i <= NR; i++) {
      const f = i / NR, r = cubo * 0.92 + (raio - cubo * 0.92) * f
      const corda = ((Math.PI * 2) / pas) * (0.62 + 0.34 * f), passo = raio * (0.34 - 0.12 * f), varre = -0.55 * f * f
      for (let j = 0; j <= NS; j++) {
        const s = j / NS - 0.5, a = ang0 + varre + s * corda
        pos.push(Math.cos(a) * r, Math.sin(a) * r, s * passo + Math.cos(s * Math.PI) * raio * 0.05)
        if (i < NR && j < NS) { const q = i * (NS + 1) + j; idx.push(q, q + NS + 1, q + 1, q + 1, q + NS + 1, q + NS + 2) }
      }
    }
    const g = new THREE.BufferGeometry()
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setIndex(idx); g.computeVertexNormals()
    partes.push(uvMundo(g))
  }
  const c = cilindro(cubo, raio * 0.42).clone().rotateX(Math.PI / 2); partes.push(uvMundo(c))
  if (anel) partes.push(uvMundo(new THREE.TorusGeometry(raio, raio * 0.028, 10, 72)))
  return mergeGeometries(partes)!
}

/** Várias cópias numa malha só: aletas, teclas, capacitores. */
export function repetir(g: THREE.BufferGeometry, posicoes: [number, number, number][]) {
  return mergeGeometries(posicoes.map(p => g.clone().translate(...p)))!
}
export const faixa = (n: number, passo: number) => Array.from({ length: n }, (_, i) => (i - (n - 1) / 2) * passo)
export const tubo = (pontos: [number, number, number][], r: number, seg = 48) =>
  uvMundo(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pontos.map(p => new THREE.Vector3(...p)), false, 'catmullrom', 0.4), seg, r, 12), 4)

/** Mola amortecida, estável em qualquer taxa de quadros. */
export interface Mola { x: number; v: number }
export function mola(s: Mola, alvo: number, dt: number, freq = 1.1, amort = 1) {
  const w = freq * Math.PI * 2, passos = Math.ceil(dt * 240), h = dt / Math.max(passos, 1)
  for (let i = 0; i < passos; i++) { s.v += (w * w * (alvo - s.x) - 2 * amort * w * s.v) * h; s.x += s.v * h }
  return s.x
}
