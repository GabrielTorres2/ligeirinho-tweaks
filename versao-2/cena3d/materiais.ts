import * as THREE from 'three'

// Texturas geradas por código: nada para baixar, nenhuma marca, e a mesma densidade em todas as peças.
function aleatorio(semente: number) {
  return () => { semente = (semente * 1664525 + 1013904223) >>> 0; return semente / 4294967296 }
}
function tela(n: number, pintar: (c: CanvasRenderingContext2D, n: number) => void, cor = false, m = n) {
  const el = document.createElement('canvas')
  el.width = n; el.height = m
  pintar(el.getContext('2d')!, n)
  const t = new THREE.CanvasTexture(el)
  t.wrapS = t.wrapT = THREE.RepeatWrapping
  t.anisotropy = 8
  if (cor) t.colorSpace = THREE.SRGBColorSpace
  return t
}

/** Riscos longos na horizontal, como lixa em chapa de alumínio. */
const escovado = tela(512, (c, n) => {
  const r = aleatorio(7), img = c.createImageData(n, n)
  for (let y = 0; y < n; y++) {
    const base = 165 + (r() - 0.5) * 46
    let v = 0
    for (let x = 0; x < n; x++) {
      v = v * 0.975 + (r() - 0.5) * 10
      const g = base + v, i = (y * n + x) * 4
      img.data[i] = img.data[i + 1] = img.data[i + 2] = g; img.data[i + 3] = 255
    }
  }
  c.putImageData(img, 0, 0)
})

escovado.repeat.set(1.6, 1.6)

/** Grão fino para pintura fosca e plástico texturizado. */
const grao = tela(256, (c, n) => {
  const r = aleatorio(3), img = c.createImageData(n, n)
  for (let i = 0; i < n * n * 4; i += 4) { const g = 128 + (r() - 0.5) * 120; img.data[i] = img.data[i + 1] = img.data[i + 2] = g; img.data[i + 3] = 255 }
  c.putImageData(img, 0, 0)
})

function trilhas(c: CanvasRenderingContext2D, n: number, cores: { fundo: string; trilha: string; ilha: string; furo: string; serigrafia: string }) {
  const r = aleatorio(42)
  c.fillStyle = cores.fundo; c.fillRect(0, 0, n, n)
  c.lineCap = 'round'; c.lineJoin = 'round'
  for (let g = 0; g < 46; g++) {
    // Feixe de trilhas paralelas com dobras de 45 graus, como num barramento real.
    const qtd = 2 + Math.floor(r() * 9), passo = 6, horizontal = r() > 0.5
    let x = r() * n, y = r() * n
    const pontos: [number, number][] = [[x, y]]
    let d = horizontal ? 0 : 1
    for (let s = 0; s < 4; s++) {
      const comp = 60 + r() * 200, dir = r() > 0.35 ? 1 : -1
      if (d === 0) x += comp * dir; else y += comp * dir
      pontos.push([x, y])
      const q = 14 + r() * 40, sx = r() > 0.5 ? 1 : -1, sy = r() > 0.5 ? 1 : -1
      x += q * sx; y += q * sy; pontos.push([x, y])
      if (r() > 0.6) d = 1 - d
    }
    c.strokeStyle = cores.trilha; c.lineWidth = 2.2
    for (let k = 0; k < qtd; k++) {
      c.beginPath()
      pontos.forEach(([px, py], i) => { const ox = horizontal ? 0 : k * passo, oy = horizontal ? k * passo : 0; i ? c.lineTo(px + ox, py + oy) : c.moveTo(px + ox, py + oy) })
      c.stroke()
    }
    for (const [px, py] of [pontos[0], pontos[pontos.length - 1]]) for (let k = 0; k < qtd; k++) {
      const cx = px + (horizontal ? 0 : k * passo), cy = py + (horizontal ? k * passo : 0)
      c.fillStyle = cores.ilha; c.beginPath(); c.arc(cx, cy, 3.4, 0, 7); c.fill()
      c.fillStyle = cores.furo; c.beginPath(); c.arc(cx, cy, 1.4, 0, 7); c.fill()
    }
  }
  for (let g = 0; g < 70; g++) {
    const w = 10 + r() * 26, h = 6 + r() * 12, x = r() * n, y = r() * n
    c.strokeStyle = cores.serigrafia; c.lineWidth = 1.2; c.strokeRect(x, y, w, h)
    c.fillStyle = cores.ilha; c.fillRect(x + 2, y + 2, 4, h - 4); c.fillRect(x + w - 6, y + 2, 4, h - 4)
  }
}
const pcbCor = tela(1024, (c, n) => trilhas(c, n, { fundo: '#0d1614', trilha: '#1b2e29', ilha: '#b8964f', furo: '#050807', serigrafia: '#7d8582' }), true)
const pcbRelevo = tela(1024, (c, n) => trilhas(c, n, { fundo: '#606060', trilha: '#a8a8a8', ilha: '#d8d8d8', furo: '#000', serigrafia: '#808080' }))
for (const t of [pcbCor, pcbRelevo]) t.repeat.set(0.42, 0.42)

const F = THREE.MeshPhysicalMaterial
const metal = (cor: string, rug: number, extra: THREE.MeshPhysicalMaterialParameters = {}) => new F({
  color: cor, metalness: 1, roughness: rug, roughnessMap: escovado, bumpMap: escovado, bumpScale: 0.16, anisotropy: 0.75, ...extra,
})

/** Anodizado: metal escuro com grão finíssimo, sem riscos. */
const acetinado = (cor: string, rug: number) => new F({ color: cor, metalness: 0.9, roughness: rug, bumpMap: grao, bumpScale: 0.06 })

export const M = {
  aluminio: metal('#c9c4ba', 0.5),
  aluminioEscuro: acetinado('#5b6066', 0.36),
  grafite: acetinado('#34383d', 0.42),
  cobre: metal('#c8794a', 0.42),
  aco: new F({ color: '#d5d2ca', metalness: 1, roughness: 0.22 }),
  ouro: new F({ color: '#d8ae5e', metalness: 1, roughness: 0.28 }),
  aleta: new F({ color: '#cfc9be', metalness: 1, roughness: 0.34 }),
  fosco: new F({ color: '#131416', roughness: 0.6, bumpMap: grao, bumpScale: 0.25 }),
  borracha: new F({ color: '#0c0c0d', roughness: 0.9, bumpMap: grao, bumpScale: 0.5 }),
  helice: new F({ color: '#1d1f22', roughness: 0.34, clearcoat: 0.35, clearcoatRoughness: 0.3, side: THREE.DoubleSide }),
  pcb: new F({ map: pcbCor, bumpMap: pcbRelevo, bumpScale: 1.6, roughness: 0.42, metalness: 0.25, clearcoat: 0.5, clearcoatRoughness: 0.35 }),
  chip: new F({ color: '#0f0d0c', roughness: 0.35, clearcoat: 0.3 }),
  cabo: new F({ color: '#17181a', roughness: 0.85, bumpMap: grao, bumpScale: 1, sheen: 0.6, sheenRoughness: 0.5, sheenColor: new THREE.Color('#77777a') }),
  vidro: new F({ color: '#ffffff', roughness: 0.02, transmission: 1, thickness: 0.12, ior: 1.5, attenuationColor: new THREE.Color('#b59a80'), attenuationDistance: 1.6, specularIntensity: 1, envMapIntensity: 1.2 }),
  /** Mesma aparência aproximada, sem o segundo desenho da cena que a refração exige. */
  vidroLeve: new F({ color: '#2a1d14', roughness: 0.03, transparent: true, opacity: 0.16, envMapIntensity: 1.6, depthWrite: false }),
  resistor: new F({ color: '#4a3d2e', roughness: 0.5, metalness: 0.3 }),
  policarbonato: new F({ color: '#d9c9b4', roughness: 0.12, transmission: 0.85, thickness: 0.2, ior: 1.58, attenuationColor: new THREE.Color('#7a5a3e'), attenuationDistance: 0.7 }),
}
/** Metal que muda de cor com a temperatura real da peça. */
export const metalQuente = () => metal('#b9b6ae', 0.42, { emissive: new THREE.Color('#e4572e'), emissiveIntensity: 0 })

/** Reboco da parede: manchas largas e grão fino. */
export const reboco = tela(1024, (c, n) => {
  const r = aleatorio(11)
  c.fillStyle = '#8a8a8a'; c.fillRect(0, 0, n, n)
  for (let i = 0; i < 520; i++) {
    const x = r() * n, y = r() * n, raio = 20 + r() * 150, g = r() > 0.5 ? 255 : 0
    for (const [ox, oy] of [[0, 0], [n, 0], [-n, 0], [0, n], [0, -n]]) {
      const gr = c.createRadialGradient(x + ox, y + oy, 0, x + ox, y + oy, raio)
      gr.addColorStop(0, `rgba(${g},${g},${g},.05)`); gr.addColorStop(1, `rgba(${g},${g},${g},0)`)
      c.fillStyle = gr; c.fillRect(x + ox - raio, y + oy - raio, raio * 2, raio * 2)
    }
  }
  for (let i = 0; i < 900; i++) { // passadas de desempenadeira
    const x = r() * n, y = r() * n, a = r() * Math.PI, l = 30 + r() * 90
    c.strokeStyle = `rgba(${r() > 0.5 ? '255,255,255' : '0,0,0'},.012)`; c.lineWidth = 6 + r() * 16
    c.beginPath(); c.moveTo(x, y); c.quadraticCurveTo(x + Math.cos(a) * l, y + Math.sin(a) * l, x + Math.cos(a + 0.5) * l * 1.6, y + Math.sin(a + 0.5) * l * 1.6); c.stroke()
  }
})

/** Máscara da luz do sol: janela de oficina com caixilho e a sombra de uma planta. */
export const janela = tela(1024, (c, n) => {
  const r = aleatorio(23)
  c.fillStyle = '#000'; c.fillRect(0, 0, n, n)
  c.filter = 'blur(5px)'
  const col = 4, lin = 3, x0 = n * 0.1, y0 = n * 0.14, w = n * 0.8, h = n * 0.68, g = 20
  for (let i = 0; i < col; i++) for (let j = 0; j < lin; j++) {
    c.fillStyle = `rgba(255,${238 - r() * 16},${214 - r() * 26},${0.86 + r() * 0.14})`
    c.fillRect(x0 + (w / col) * i + g / 2, y0 + (h / lin) * j + g / 2, w / col - g, h / lin - g)
  }
  c.filter = 'blur(8px)'
  c.strokeStyle = c.fillStyle = 'rgba(0,0,0,.86)'
  for (let k = 0; k < 7; k++) { // hastes com folhas compridas
    let x = n * (0.03 + k * 0.03), y = n * 1.0, a = -Math.PI / 2 + (r() - 0.2) * 0.75
    c.lineWidth = 6
    for (let s = 0; s < 15; s++) {
      const nx = x + Math.cos(a) * 38, ny = y + Math.sin(a) * 38
      c.beginPath(); c.moveTo(x, y); c.lineTo(nx, ny); c.stroke()
      for (const lado of [-1, 1]) {
        const b = a + lado * (0.75 + r() * 0.3), L = 74 * (1 - s / 22)
        c.beginPath(); c.moveTo(nx, ny)
        c.quadraticCurveTo(nx + Math.cos(b - 0.35) * L * 0.6, ny + Math.sin(b - 0.35) * L * 0.6, nx + Math.cos(b) * L, ny + Math.sin(b) * L)
        c.quadraticCurveTo(nx + Math.cos(b + 0.35) * L * 0.6, ny + Math.sin(b + 0.35) * L * 0.6, nx, ny); c.fill()
      }
      x = nx; y = ny; a += 0.055 + (r() - 0.5) * 0.1
    }
  }
}, true)

/** Cartão de teste da área Tela: círculo para geometria, cinzas, tons de pele, cores puras e linhas finas. */
export const cartaoTeste = (w: number, h: number, nome: string, linha: string) => {
  const t = tela(w, c => {
    const s = Math.min(w, h), m = s * 0.07, cx = w / 2, cy = h / 2
    c.fillStyle = '#26282b'; c.fillRect(0, 0, w, h)
    c.strokeStyle = '#45484d'; c.lineWidth = 1.5
    const q = s / 10; for (let x = cx % q; x < w; x += q) { c.beginPath(); c.moveTo(x, 0); c.lineTo(x, h); c.stroke() }
    for (let y = cy % q; y < h; y += q) { c.beginPath(); c.moveTo(0, y); c.lineTo(w, y); c.stroke() }
    c.save(); c.beginPath(); c.arc(cx, cy, s * 0.4, 0, 7); c.clip()
    const R = s * 0.4, faixaH = R * 0.36
    const rampa = c.createLinearGradient(cx - R, 0, cx + R, 0); rampa.addColorStop(0, '#000'); rampa.addColorStop(1, '#fff')
    c.fillStyle = '#e9e2d4'; c.fillRect(cx - R, cy - R, R * 2, R * 2)
    c.fillStyle = rampa; c.fillRect(cx - R, cy - R, R * 2, faixaH * 1.35)
    ;['#e0322b', '#e9c62f', '#2f9e53', '#2a9fb5', '#2c58b8', '#b23a8c'].forEach((k, i) => { c.fillStyle = k; c.fillRect(cx - R + (i * R) / 3, cy - R + faixaH * 1.35, R / 3 + 1, faixaH) })
    ;['#f3d3b8', '#d9a47c', '#a86d48', '#6f4229', '#3d2417'].forEach((k, i) => { c.fillStyle = k; c.fillRect(cx - R + i * R * 0.4, cy + R - faixaH * 1.5, R * 0.4 + 1, faixaH * 1.5) })
    c.fillStyle = '#1a1410'; c.textAlign = 'center'; c.textBaseline = 'middle'
    c.font = `600 ${s * 0.082}px 'National Park Variable'`; c.fillText(nome, cx, cy + s * 0.032, R * 1.8)
    c.font = `500 ${s * 0.046}px 'National Park Variable'`; c.fillText(linha, cx, cy + s * 0.105, R * 1.8)
    c.restore()
    c.strokeStyle = '#f3ebdd'; c.lineWidth = s * 0.006; c.beginPath(); c.arc(cx, cy, R, 0, 7); c.stroke()
    // Cunhas de linha fina: se virarem cinza chapado, a tela não está na resolução nativa.
    for (const [x, y] of [[m, m], [w - m - q, m], [m, h - m - q], [w - m - q, h - m - q]]) for (let i = 0; i < q; i += 4) { c.fillStyle = '#f3ebdd'; c.fillRect(x + i, y, 2, q) }
  }, true, h)
  t.wrapS = t.wrapT = THREE.ClampToEdgeWrapping
  return t
}
