import { useId, useLayoutEffect, useRef, useState } from 'react'

/**
 * Vidro grosso de verdade: perto da borda, a imagem de trás é deslocada como em uma lente (mapa de deslocamento calculado
 * a partir da forma da placa). O miolo por cima é fosco, para o texto ficar legível.
 */
export function Vidro({ claro = false, borda = 26 }: { claro?: boolean; borda?: number }) {
  const ref = useRef<HTMLElement>(null), id = 'v' + useId().replace(/[^a-z0-9]/gi, '')
  const [mapa, setMapa] = useState<{ w: number; h: number; url: string } | null>(null)
  useLayoutEffect(() => {
    const el = ref.current!
    let espera = 0
    const medir = () => {
      const w = el.offsetWidth, h = el.offsetHeight
      if (w && h) setMapa({ w, h, url: deslocamento(w, h, parseFloat(getComputedStyle(el).borderTopLeftRadius), borda) })
    }
    medir()
    const ro = new ResizeObserver(() => { clearTimeout(espera); espera = window.setTimeout(medir, 90) })
    ro.observe(el)
    return () => { ro.disconnect(); clearTimeout(espera) }
  }, [borda])
  return (
    <>
      {mapa && (
        <svg width="0" height="0" className="filtro" aria-hidden>
          <filter id={id} x="0" y="0" width={mapa.w} height={mapa.h} filterUnits="userSpaceOnUse" primitiveUnits="userSpaceOnUse" colorInterpolationFilters="sRGB">
            <feImage href={mapa.url} x="0" y="0" width={mapa.w} height={mapa.h} preserveAspectRatio="none" result="m" />
            <feDisplacementMap in="SourceGraphic" in2="m" scale="120" xChannelSelector="R" yChannelSelector="G" />
          </filter>
        </svg>
      )}
      <i ref={ref} className="quina" data-claro={claro} aria-hidden style={mapa ? { backdropFilter: `url(#${id}) blur(.6px) var(--brilho-quina)` } : undefined} />
      <i className="miolo" data-claro={claro} aria-hidden />
      <i className="fio" data-claro={claro} aria-hidden />
    </>
  )
}

/** Vermelho = desvio horizontal, verde = vertical, 128 = parado. Cresce em curva até a borda, sempre puxando de dentro. */
function deslocamento(w: number, h: number, raio: number, borda: number): string {
  const e = 0.5, c = document.createElement('canvas'), W = (c.width = Math.ceil(w * e)), H = (c.height = Math.ceil(h * e))
  const g = c.getContext('2d')!, img = g.createImageData(W, H), d = img.data
  const mx = w / 2 - raio, my = h / 2 - raio
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const px = (x + 0.5) / e - w / 2, py = (y + 0.5) / e - h / 2, qx = Math.abs(px) - mx, qy = Math.abs(py) - my
    const fora = Math.hypot(Math.max(qx, 0), Math.max(qy, 0)), fundo = raio - fora - Math.min(Math.max(qx, qy), 0)
    let nx = 0, ny = 0
    if (fundo < borda) {
      const t = 1 - Math.max(fundo, 0) / borda, forca = 1 - Math.sqrt(1 - t * t)
      if (qx > 0 && qy > 0) { nx = (qx / fora) * Math.sign(px); ny = (qy / fora) * Math.sign(py) } else if (qx > qy) nx = Math.sign(px); else ny = Math.sign(py)
      nx *= forca; ny *= forca
    }
    const i = (y * W + x) * 4
    d[i] = 128 - nx * 127; d[i + 1] = 128 - ny * 127; d[i + 2] = 128; d[i + 3] = 255
  }
  g.putImageData(img, 0, 0)
  return c.toDataURL()
}
