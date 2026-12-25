import assert from 'node:assert/strict'
import { test } from 'node:test'
import { contraste, destaqueVisivel, diagnosticar, luminancia, manchete, opacidadeMinima, placar, planejar, avaliarRede, compararFps, dnsMelhor, esperaMedia } from './regras.ts'
import { tam } from './texto.ts'
import type { Leitura, Demora, MedidaFps, MedidaRede } from './tipos.ts'

const leitura = (o: { gpu?: number | null; cpu?: number | null; ram?: number; disco?: number }): Leitura => ({
  t: 0, cpu: { temp: o.cpu ?? null, uso: 5, clock: null, watts: null },
  gpu: { nome: 'x', temp: o.gpu ?? null, ponto: null, uso: 5, clock: null, clockMem: null, watts: null, rpm: [], vramUsadaMb: null, vramTotalMb: null },
  ram: { usadaGb: o.ram ?? 4, totalGb: 16 }, discos: o.disco ? [{ nome: 'd', temp: o.disco, usoAtividade: null, ocupado: null }] : [], ventoinhas: [],
})

test('diagnóstico aponta a peça certa', () => {
  assert.equal(diagnosticar(leitura({ gpu: 50, cpu: 50 })).nivel, 'bom')
  assert.deepEqual([diagnosticar(leitura({ gpu: 88 })).nivel, diagnosticar(leitura({ gpu: 88 })).peca], ['grave', 'gpu'])
  assert.equal(diagnosticar(leitura({ gpu: 50, cpu: 95 })).peca, 'cpu')
  assert.equal(diagnosticar(leitura({ gpu: 50, ram: 15.5 })).peca, 'ram')
  assert.equal(diagnosticar(leitura({ gpu: 50, disco: 80 })).peca, 'disco')
})
test('sem sensor, não diz que está tudo bem', () => assert.equal(diagnosticar(leitura({})).titulo, 'Temperatura não disponível'))
test('vidro sempre garante contraste AA, até sobre fundo branco', () => {
  for (const claro of [0.1, 0.5, 0.8, 1]) {
    const a = opacidadeMinima('#1a110c', '#cdc0ae', claro)
    const m = '#' + [0x1a, 0x11, 0x0c].map(c => Math.round(c * a + 255 * claro * (1 - a)).toString(16).padStart(2, '0')).join('')
    assert.ok(contraste(luminancia('#cdc0ae'), luminancia(m)) >= 4.5, `fundo ${claro}`)
  }
})
test('texto escuro sobre vidro claro também garante AA, até sobre fundo preto', () => {
  const a = opacidadeMinima('#f7f1e8', '#414c56', 0)
  assert.ok(a < 1 && contraste(luminancia('#414c56'), luminancia('#' + [0xf7, 0xf1, 0xe8].map(c => Math.round(c * a).toString(16).padStart(2, '0')).join(''))) >= 4.5)
})

const ajuste = (id: string, valor: string, quer: string | null, impedimento: string | null = null) => ({
  id, area: '', nome: id, explica: '', risco: '', reinicia: false, impedimento, valor, rotulo: valor, opcoes: [{ valor: '1', rotulo: 'Ligado' }, { valor: '0', rotulo: 'Desligado' }],
  perfis: { competitivo: quer, equilibrado: null, economia: null, resposta: null, internet: null, fivem: null, testes: null },
})
const medida = (id: string, bytes: number, marcada: boolean) => ({ id, nome: id, explica: '', marcada, aviso: null, bytes, arquivos: 1, nota: null })

test('o plano só traz o que serve, o que falta e o que foi escolhido', () => {
  const p = planejar([ajuste('falta', '0', '1'), ajuste('certo', '1', '1'), ajuste('naoServe', '0', '1', 'antigo'), ajuste('outroPerfil', '0', null)],
    [medida('temp', 20e6, true), medida('migalha', 23e3, true), medida('vazio', 0, true), medida('lixeira', 99, false), medida('extra', 5, false)], 'competitivo', { extra: true })
  assert.deepEqual(p.itens.map(i => i.id), ['falta', 'temp', 'extra'])
  assert.deepEqual([p.itens[0].de, p.itens[0].para], ['0', 'Ligado'])
  assert.deepEqual(p.certos.map(c => c.id), ['certo'])
})
test('programas dispensáveis entram num cartão só, e os outros ficam em paz', () => {
  const app = (nome: string, o = {}) => ({ id: nome, nome, fabricante: null, ligado: true, impacto: null, aviso: null, travado: false, icone: null, escondido: false, dispensavel: true, ...o })
  const p = (l: ReturnType<typeof app>[]) => planejar([], [], 'equilibrado', {}, l).itens
  assert.equal(p([app('Som', { dispensavel: false }), app('Steam', { ligado: false })]).length, 0)
  assert.match(p([app('Discord'), app('Steam')])[0].explica, /^Discord e Steam\./)
  assert.match(p(['A', 'B', 'C', 'D', 'E'].map(n => app(n)))[0].explica, /^A, B, C e mais 2\./)
  assert.match(manchete(p([app('Discord')]), false), /melhor/)
})
test('Equilibrado não rebaixa quem já está no ajuste mais forte', () => {
  const a = (valor: string) => { const x = ajuste('energia', valor, 'forte'); return { ...x, perfis: { ...x.perfis, equilibrado: 'medio' } } }
  assert.equal(planejar([a('forte')], [], 'equilibrado', {}).itens.length, 0)
  assert.equal(planejar([a('fraco')], [], 'equilibrado', {}).itens.length, 1)
  assert.equal(planejar([a('medio')], [], 'competitivo', {}).itens.length, 1)
})
test('manchete não promete o que não existe', () => {
  assert.equal(manchete([], false), 'Seu PC está em ordem')
  assert.match(manchete([], true), /Procurando/)
})
test('destaque escuro demais é clareado até aparecer', () => {
  assert.equal(destaqueVisivel('#C6EE3A'), '#C6EE3A')
  for (const cor of ['#000000', '#14204a', '#5a0010']) assert.ok(contraste(luminancia(destaqueVisivel(cor)), luminancia('#36383b')) >= 3, cor)
})
test('tamanho igual ao do Windows', () => assert.deepEqual([tam(0), tam(500), tam(5 * 2 ** 20), tam(3650722201), tam(128320147456)], ['0 MB', '1 KB', '5 MB', '3,4 GB', '120 GB']))

const fps = (f: number, b: number): MedidaFps => ({ quando: '', jogo: 'x', fps: f, baixo: b, resposta: null, placa: null, compondo: false, quadros: 1000, forca: null })
test('variação pequena de FPS não vira ganho', () => {
  assert.equal(compararFps(fps(100, 50), undefined), null)
  assert.match(compararFps(fps(102, 51), fps(100, 50))!, /^Igual/)
  assert.equal(compararFps(fps(110, 50), fps(100, 50)), '10% a mais de FPS que na medida anterior.')
  assert.equal(compararFps(fps(100, 40), fps(100, 50)), '20% a menos nos momentos mais pesados que na medida anterior.')
})

test('o placar só vê diferença quando as medidas não se misturam', () => {
  const m = (f: number, b: number, testes: string[] | null, jogo = 'x'): MedidaFps => ({ ...fps(f, b), testes, jogo })
  const sem = [m(100, 50, []), m(103, 52, []), m(98, 49, [])]
  assert.equal(placar([]), null); assert.equal(placar([m(1, 1, null)]), null)   // medida antiga, de antes dos testes
  const v = (...com: [number, number][]) => placar([...com.map(([f, b]) => m(f, b, ['B', 'A'])), ...sem, m(500, 500, [], 'outro jogo'), m(500, 500, null)])!
  assert.deepEqual([v([110, 50]).base.n, v([110, 50]).grupos[0].veredito, v([110, 50]).grupos[0].nomes], [3, 'falta', ['A', 'B']])
  assert.equal(v([110, 50], [112, 51], [102, 50]).grupos[0].veredito, 'igual')   // uma delas caiu no meio das outras
  assert.equal(v([110, 50], [112, 51], [109, 50]).grupos[0].veredito, 'melhor'); assert.equal(v([110, 50], [112, 51], [109, 50]).grupos[0].d, 10)
  assert.equal(v([100, 40], [101, 41], [99, 42]).grupos[0].veredito, 'pior')     // o FPS médio é igual, mas engasga mais
  assert.equal(v([110, 40], [112, 41], [109, 42]).grupos[0].veredito, 'igual')   // ganhou de um lado e perdeu do outro
})

const d = (ms: number | null, oscila = 1, perdidos = 0): Demora => ({ ms, oscila, perdidos, enviados: 25 })
const rede = (p: Partial<MedidaRede>): MedidaRede => ({ quando: '', placa: { nome: '', semFio: false, mbps: 1000 }, roteador: d(1), internet: d(10), desce: 300, sobe: 100, descendo: d(15), subindo: d(12), usadoMb: 1, dns: [], ...p })
test('a internet aponta onde está o problema', () => {
  assert.equal(avaliarRede(rede({})).nivel, 'bom')
  assert.match(avaliarRede(rede({ roteador: d(25) })).titulo, /dentro de casa/)
  assert.match(avaliarRede(rede({ internet: d(10, 1, 2) })).titulo, /perdendo/)
  assert.match(avaliarRede(rede({ descendo: d(120) })).titulo, /sobe quando/)
  assert.match(avaliarRede(rede({ internet: d(90), descendo: d(95) })).titulo, /devagar/)
  assert.match(avaliarRede(rede({ internet: d(null), desce: null })).titulo, /Sem resposta/)
})
test('só sugere outro DNS quando a diferença aparece', () => {
  const dns = (a: number | null, b: number | null) => rede({ dns: [{ valor: '0', nome: 'a', ms: a, atual: true }, { valor: '1', nome: 'b', ms: b, atual: false }] })
  assert.equal(dnsMelhor(dns(8, 5)), null); assert.equal(dnsMelhor(dns(5, null)), null)
  assert.equal(dnsMelhor(dns(30, 5))!.valor, '1'); assert.equal(dnsMelhor(dns(null, 5))!.valor, '1')
})
test('espera média é metade do intervalo', () => { assert.equal(esperaMedia(1000), 0.5); assert.equal(esperaMedia(125), 4) })
