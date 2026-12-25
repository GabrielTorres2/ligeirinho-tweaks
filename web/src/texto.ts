// Formatação em português. Valor ausente devolve undefined, e a tela escreve "não disponível".
export const temp = (t: number | null | undefined) => (t == null ? undefined : `${Math.round(t)}°`)
export const num = (v: number | null | undefined, casas = 0) => (v == null ? undefined : v.toLocaleString('pt-BR', { maximumFractionDigits: casas, minimumFractionDigits: casas }))
export const com = (v: number | null | undefined, un: string, casas = 0) => (v == null ? undefined : `${num(v, casas)}${un}`)
export const nomeCurto = (n: string | null | undefined) =>
  n?.replace(/\((R|TM|C)\)/gi, '').replace(/^(NVIDIA|AMD|Intel)\s+/i, '').replace(/\s*\d+-Core Processor|\s+CPU\b.*|\s+Processor$/gi, '').replace(/\s+/g, ' ').trim() || undefined
/** Mesma conta do Windows (1 GB = 1024 MB), para bater com o Explorador de Arquivos. */
export function tamanho(b: number): [string, string] {
  if (b >= 2 ** 30) { const g = b / 2 ** 30; return [num(g, g >= 100 ? 0 : 1)!, 'GB'] }
  if (b >= 2 ** 20) return [num(Math.floor(b / 2 ** 20))!, 'MB']
  return b > 0 ? [num(Math.max(1, Math.floor(b / 1024)))!, 'KB'] : ['0', 'MB']
}
export const tam = (b: number) => tamanho(b).join(' ')
export const plural = (n: number, um: string, varios: string) => `${n} ${n === 1 ? um : varios}`
export const quando = (iso: string) => new Date(iso).toLocaleString('pt-BR', { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' })
