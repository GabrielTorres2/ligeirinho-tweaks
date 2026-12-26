<p align="center"><img src="web/src/ligeirinho.svg" width="104" alt="Logo do Ligeirinho Tweaks"></p>
<h1 align="center">Ligeirinho Tweaks</h1>
<p align="center">Seu PC mais leve para jogar. Um arquivo, um clique, e dá para voltar atrás.</p>

> **Beta fechada.** O Ligeirinho está em fase de testes com um grupo pequeno de convidados, e por enquanto é de graça.
> Quando ficar pronto, será vendido.

**[Baixar o LigeirinhoTweaks.exe](https://github.com/GabrielTorres2/ligeirinho-tweaks/releases/latest/download/LigeirinhoTweaks.exe)**

![Tela inicial do Ligeirinho Tweaks](tela-inicio.png)

O Windows vem cheio de coisa que pesa na hora do jogo: programa que abre sozinho, serviço que ninguém usa, ajuste no lugar errado.
O Ligeirinho olha o seu PC, mostra em português claro o que dá para melhorar e faz por você. Para Windows 10 e 11.

## Como usar
1. Abra `LigeirinhoTweaks.exe`. Se aparecer a tela azul "O Windows protegeu o computador", clique em **Mais informações** e
   **Executar assim mesmo**. Depois, **Sim**. O aviso aparece porque o app não tem assinatura digital.
2. Clique em **Otimizar**. A lista do que vai mudar está na mesma tela, e tudo que é ajuste dá para desfazer.
3. Se algo precisar, aparece o botão **Reiniciar agora**.

Falta algum componente no Windows? O app instala sozinho (é o WebView2, da Microsoft, e precisa de internet na primeira vez).

Para voltar atrás: **Desfazer**, depois **Desfazer tudo**. Vale para todos os ajustes e para os
programas que abrem com o Windows. Arquivo limpo e aplicativo removido não voltam (o aplicativo dá para
baixar de novo na loja da Microsoft).

Saiu versão nova? O app avisa e tem o botão de baixar. Quem está na 1.2 ou antes precisa baixar uma vez por aqui.

## O que ele faz

### Otimizar
Um botão. A lista do que vai mudar está na mesma tela, com o motivo de cada item, e você desmarca o que não quiser.
Em PC fraco ele já começa no perfil mais forte e deixa o próprio app mais leve.

### Modo MAX
O PC inteiro para um jogo só. Fecha os programas, apaga as outras telas, pausa serviços e abre o jogo.
Quando você sai, telas, papel de parede, serviços e ajustes voltam sozinhos.

![Modo MAX](tela-modo-max.png)

### Overclock
Para placas NVIDIA. O app sobe o ritmo da placa aos poucos, confere cada degrau e para antes do ponto em que ela erra.
Na RTX 4060 em que foi testado, o núcleo rendeu 4,7% a mais e a memória 2,9%, medidos pelo próprio app.

![Overclock](tela-overclock.png)

### LEDs e ventoinhas
Cor e brilho dos LEDs do gabinete e velocidade da ventoinha da placa de vídeo, numa aba só. Se a placa esquentar, a ventoinha acelera sozinha.
Funciona com as peças que o app reconhece, e ele avisa quando não dá.

![LEDs e ventoinhas](tela-leds.png)

### E mais
| | |
|---|---|
| **FiveM** | Troca as opções de gráfico do jogo para dar mais FPS e sabe desfazer. |
| **Valorant** | Confere se está tudo no mais leve e mostra onde trocar. |
| **Resposta** | Deixa mouse, teclado, vídeo e tela no menor atraso que o Windows permite. |
| **Internet** | Mede a conexão e diz se o problema está na sua casa ou na operadora. |
| **Programas** | Mostra o que abre junto com o Windows e o que roda escondido, e desliga o que você escolher. |
| **Limpeza** | Apaga sobras de programas e do Windows. Não encosta em Downloads, documentos, senhas nem abas do navegador. |
| **FPS** | Mede o jogo por 30 segundos e compara com a medida anterior. |

## Por que confiar
- **Dá para voltar.** O app guarda o valor antigo antes de mexer. **Desfazer tudo** devolve os ajustes.
- **Ele confere.** Depois de cada mudança, lê de volta e só então diz que deu certo.
- **Sem número inventado.** O ganho depende do seu PC, então o app mede e mostra. Se algo não funciona na sua máquina, ele diz.
- **Nada seu é enviado.** Sem conta, sem anúncio, sem coleta de dados. Ao abrir, o app só pergunta ao GitHub se saiu versão nova. Ele também não entra no processo de nenhum jogo.

## Sobre a beta
Os ajustes já foram aplicados e desfeitos de verdade em um Windows 11 limpo. Ainda falta testar em mais PCs: placas AMD e Intel,
notebooks, Windows 10, Modo MAX com mais de um monitor e a medida de FPS dentro de um jogo. A lista completa do que foi provado e do que falta está em [DETALHES.md](DETALHES.md).

Está testando e algo deu errado? Mande uma foto da tela para quem te passou o app e conte o que você clicou.
