# Ligeirinho Tweaks: direção visual

Referência escolhida pelo dono do projeto em 25/12/2026: painel de vidro grafite com luzes coloridas
difusas atrás (artigo "glassmorphism dashboard design", liquidglassdesign.com). Aproveitamos o material
e a organização; textos, dados, ícones e composição são nossos.

## A ideia
Painéis de vidro grosso sobre um fundo quase preto. A cor vem de trás: uma faixa de luz lima, azul,
vinho e laranja. **Ela tem função**: quanto mais quente a peça mais quente do PC (sensor real), mais as
luzes puxam para o laranja.

## Paleta
| Nome | Hex | Uso |
|---|---|---|
| Preto | `#0A0A0B` | fundo |
| Grafite | `#1B1C1E` | vidro |
| Claro | `#F3F3F1` | texto e números |
| Apagado | `#B6B9BD` | explicações |
| Branco sólido | `#FFFFFF` a `#DCDCDC` | o único botão principal da tela e a maior barra |
| Lima | `#C6EE3A` | destaque padrão (a pessoa troca) e "conferido" |
| Ciano, âmbar, rosa | `#2FD9D0` `#FFC23D` `#F2788F` | identificar cada tipo de sobra, sempre a mesma cor |

## Regras
- **Outfit** em tudo, peso 400 e 500. Números de largura fixa. Texto nunca menor que 15 px.
- Um botão branco por tela, sempre no mesmo lugar: "Otimizar" vira "Aplicar de verdade" ali mesmo.
- Dois níveis de vidro, no máximo: placa e painel interno.
- Barra vazia quer dizer zero ou sem leitura. Nenhum tamanho mínimo que faça 0% parecer 20%.
- Contraste mínimo de 4,5 medido nos pixels, inclusive com foto toda branca atrás. O vidro escurece sozinho.
- Movimento só responde a uma ação ou a um dado. "Reduzir movimento" e "mais contraste" do Windows são respeitados.

## Descartado
Refração nas bordas, luz de janela e tons de cobre (primeira versão, em `versao-2/vidro-com-luz-da-janela`)
e a cena 3D (`versao-2/cena3d`).
