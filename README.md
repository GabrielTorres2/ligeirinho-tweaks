# Ligeirinho Tweaks

Otimiza e limpa o Windows 10 e 11. Um arquivo só, sem instalador.

**[Baixar o LigeirinhoTweaks.exe](https://github.com/GabrielTorres2/ligeirinho-tweaks/releases/latest/download/LigeirinhoTweaks.exe)**

![Tela inicial](tela-inicio.png)

## Como usar
1. Abra `LigeirinhoTweaks.exe`. Se aparecer a tela azul "O Windows protegeu o computador", clique em **Mais informações** e
   **Executar assim mesmo**. Depois, **Sim**. O aviso aparece porque o app não tem assinatura digital.
2. Clique em **Otimizar**. A lista do que vai mudar está na mesma tela, e tudo que é ajuste dá para desfazer.
3. Se algo precisar, aparece o botão **Reiniciar agora**.

Falta algum componente no Windows? O app instala sozinho (é o WebView2, da Microsoft, e precisa de internet na primeira vez).

Para mandar aos amigos, use o texto pronto em `pronto/mensagem-para-os-amigos.txt`.

Para voltar atrás: **Desfazer**, depois **Desfazer tudo**. Vale para todos os ajustes e para os
programas que abrem com o Windows. Arquivo limpo e aplicativo removido não voltam (o aplicativo dá para
baixar de novo na loja da Microsoft).

## Para jogar melhor
| Tela | O que faz |
|---|---|
| **Jogos** | Mostra o que está segurando seus jogos, o que está aberto gastando memória e processador, mede o FPS por 30 segundos e compara com a medida anterior. O **Modo Jogo** freia ou fecha só os programas que você escolher e devolve tudo quando o jogo fecha. |
| **Resposta** | Um botão deixa mouse, teclado, placa de vídeo e tela no menor atraso que o Windows permite. Mede quantos avisos por segundo o mouse manda e tem um teste de rastro para acertar o menu do monitor. |
| **Internet** | Mede download, upload, ping, oscilação, perda e o ping com a rede cheia. Diz se o problema está em casa ou na operadora e solta o que o Windows estiver limitando. |

Atraso zero não existe, e nenhum programa aumenta a internet contratada. O app chega no limite do seu
equipamento e mostra o número.

## PC fraco
Com até 8 GB de memória, processador de até 4 threads, vídeo simples ou só disco mecânico, o app começa no perfil **Competitivo**,
desliga as animações do Windows e deixa os próprios efeitos leves.

- **Programas que abrem sozinhos**: o Otimizar desliga os dispensáveis (Discord, Steam, navegadores e parecidos). Som, teclado, touchpad, nuvem e segurança ficam.
- **Consertos**: desfaz o que tutorial ruim costuma estragar: arquivo de paginação desligado, processador limitado a 99%, limite de núcleos ou de memória na partida, relógio antigo forçado. Só entram no plano se estiverem errados.
- **Notebook**: liga o modo "Melhor desempenho" do Windows 11 na tomada e avisa quando está na bateria.
- **FiveM**: diminui o tamanho da imagem quando a placa de vídeo é simples.
- **O que segura os jogos** também aponta placa sem driver, um pente de memória só, memória que o Windows não enxerga, Windows há dias sem reiniciar e, na medição de FPS, processador segurado por calor.

## Modo MAX
O botão verde do Início e da área Jogos. Você escolhe Valorant, FiveM ou outro jogo, vê a lista do que vai fechar
e pode desmarcar o que quiser manter. Ele fecha os programas, apaga as outras telas e o papel de parede, pausa
serviços e atualizadores, liga os ajustes que valem na hora e abre o jogo.

- Programa que perguntar se quer salvar fica aberto, e o app avisa.
- Ficam abertos: o Windows, o anti-cheat, os lançadores (Riot, Steam, Epic, Rockstar), as peças da placa de vídeo e do som, gravação e bancos de dados.
- 30 segundos depois que o jogo fecha, telas, papel de parede, serviços e ajustes voltam. Os programas fechados, você abre.
- Faltou energia no meio? Ele devolve tudo na próxima vez que você abrir o app.

**FiveM** e **Valorant** têm abas próprias em Jogos. No FiveM o app troca as opções de gráfico do jogo e sabe desfazer.
No Valorant ele só confere e diz onde trocar. Em **Programas**, a aba **Rodam escondidos** mostra os serviços, um por um.

## O que tem prova e o que ficou de fora
Entrou só o que tem documentação do fabricante ou teste publicado. O tamanho do ganho aparece no app.

Ficam de fora as **exceções no Defender**. Um programa sem assinatura que mexe sozinho no antivírus é o que um vírus faz,
e o próprio Windows passaria a bloquear o app. Quem quiser mudar algo ali usa a tela do Windows, e o app tem o botão que abre.

A **Integridade de Memória** pode ser desligada em Ajustes, com aviso e dois cliques. Nenhum botão automático mexe nela.

## Overclock
Só placas de vídeo NVIDIA, pela interface oficial dela (NVML, a mesma que o driver instala). O app sobe núcleo e memória em degraus pequenos,
faz a placa repetir uma conta sob carga e confere a resposta a cada degrau. Errou, esquentou demais, o driver caiu ou a memória ficou mais lenta: ele recua.
No fim há uma prova longa, e o overclock só fica se o ganho medido for maior que a variação normal.
O botão é **Ativar overclock**: na primeira vez ele testa, depois liga e desliga na hora.

![Overclock](tela-overclock.png)

- **Forte**: até +150 MHz no núcleo e +1000 na memória, uns 5 minutos. **Insano**: até +300 e +3000, uns 10 minutos, e só começa segurando o botão por 3 segundos.
- Provado até agora só numa RTX 4060, no Forte: +4,7% no núcleo e +2,9% na memória, no teste do app. O Insano, as outras placas e o botão de ligar e desligar na hora ainda não foram provados numa placa real.
- Notebook vai só até a metade disso, e nunca na bateria.
- Não mexe em tensão, ventoinha nem proteção de temperatura.
- O driver esquece o overclock quando o PC desliga. O app liga de novo ao ser aberto, menos se o PC ou o vídeo travou desde a última vez.
- Processador e memória do PC só pela BIOS: o app explica qual opção procurar e reinicia direto nela.

## LEDs e ventoinhas
O que se mexe nesta aba vale na hora.

![LEDs e ventoinhas](tela-leds.png)

- **LEDs**: troca a cor das fitas e ventoinhas ligadas num controlador Nollie 8, com os mesmos comandos do programa do fabricante. Teclados, mouses e outros aparelhos com Iluminação Dinâmica trocam de cor na página do próprio Windows 11, e o app leva até ela. O resto obedece só ao programa da marca, e o app diz isso.
- **Placa de vídeo NVIDIA**: velocidade da ventoinha pelas funções oficiais da NVIDIA, nunca abaixo de 30%.
- **Processador e gabinete**: precisa do driver gratuito PawnIO. Bomba de água fica de fora, e placas-mãe com chip NCT668x também, porque nelas a ventoinha não volta ao automático.
- Enquanto a ventoinha está no manual, o app olha a temperatura a cada 2 segundos. Acima de 70 graus ele acelera sozinho e chega a 100% nos 88. Fechou o app, tudo volta ao automático.
- Provado numa RTX 4060: a ventoinha foi a 60%, 80% e 40% (de 1.000 a 2.700 giros por minuto) e voltou sozinha ao automático ao soltar e ao fechar.
- Provado num Nollie 8: a cor mudou e continuou depois de o programa fechar.
- Ainda não provado: a cor continuar depois de reiniciar o PC, a aceleração automática com a placa quente de verdade (só em simulação), ventoinhas da placa-mãe e aparelhos com Iluminação Dinâmica.

## Testes
O que os tutoriais prometem sem prova fica na aba **Testes**, em Jogos. Otimizar e Modo MAX nunca ligam nada dali.

- **Juntos, com um botão**: `Win32PrioritySeparation`, `SystemResponsiveness`, `NetworkThrottlingIndex`, `MouseDataQueueSize`, "liberar 20% da banda" do QoS,
  relógio do Windows em 0,5 ms, desligar MPO e parar no fundo os apps da Microsoft Store.
- **Um por um, porque têm risco de verdade**: desligar as proteções Spectre e Meltdown, prioridade do Valorant e do FiveM (o anti-cheat pode estranhar)
  e fechar a área de trabalho durante o Modo MAX.
- **Só na hora**: esvaziar a memória em espera e parar todos os serviços da lista de uma vez, menos o da impressora.

Para saber se algo funcionou: 3 medidas de FPS sem os testes, ligar, reiniciar, mais 3 medidas. O app só fala em ganho
quando todas as medidas de um lado ficam acima de todas do outro. Se um teste ainda depende de reiniciar, ele avisa e a medida não entra na conta.

## O que ele nunca faz
Limpar registro, desligar Defender, firewall ou Windows Update, apagar o arquivo de paginação,
mexer em serviços ou esvaziar a memória sem você pedir, tocar em Downloads, documentos, senhas ou abas do navegador, enviar dados, entrar no processo de um jogo.
A interface só pode pedir ações de uma lista fixa, e nada de fora do app é carregado.
O app só usa a internet quando você clica em **Medir agora**: aí ele fala com o teste de velocidade da Cloudflare
(até 1,2 GB) e compara servidores de DNS.

## Cada ajuste
Guarda o valor antigo no disco antes de mexer, aplica, lê de volta e só então diz que deu certo. Se o PC
desligar no meio, a mudança aparece como pendente em Desfazer e pode ser desfeita.

## O que já rodou de verdade
Em 25/12/2026, na Área Restrita do Windows (Windows Sandbox, Windows 11), que é jogada fora ao fechar:
- cada opção de cada ajuste disponível lá: aplicar, conferir e desfazer;
- os consertos: o Windows foi estragado como os tutoriais mandam, e o perfil arrumou. As opções de partida usaram um arquivo de teste;
- os seis perfis, Desfazer tudo, programas que abrem sozinhos e serviços;
- as opções do FiveM, em um arquivo de configurações igual ao dele, sem o jogo;
- a limpeza: saiu só o prometido; Downloads, documentos, senhas, cookies, histórico e abas ficaram;
- o Modo MAX ligando e devolvendo tudo, inclusive com o app encerrado no meio;
- o `LigeirinhoTweaks.exe` aberto num Windows limpo: Otimizar e Desfazer tudo pelos botões.

O teste é o `testes/AoVivoTestes.cs`. Ele se recusa a rodar fora da Área Restrita. As exceções são o overclock, a ventoinha e os LEDs, que precisam das peças de verdade e só rodam quando alguém pede por `TEMPERA_OVERCLOCK` e `TEMPERA_VENTO`.

## Ainda não testado
Placas AMD e Intel, notebooks, Wi-Fi, Windows 10, disco mecânico, Modo MAX apagando outros monitores, remoção de apps do Windows, troca de frequência
da tela com volta automática e medição de FPS em um jogo real. A instalação automática do WebView2 baixa e começa, mas a Área
Restrita não deixa a Microsoft terminar; falta ver num PC comum.

## Ficou para depois
Overclock e ventoinha em placas AMD e Intel, ajuste manual do overclock, LEDs de outras marcas, SSD (TRIM e saúde), ajustes próprios das placas AMD e Intel, assinatura digital e a cena 3D (`versao-2/`).

## Para desenvolver
Precisa do SDK do .NET 10 e do Node.

```powershell
cd web; npm install; node node_modules/vite/bin/vite.js build
```
```powershell
dotnet test testes/Tempera.Testes.csproj
```
```powershell
dotnet publish app/Tempera.csproj -c Release -o pronto
```

Para lançar uma versão nova, suba uma etiqueta (`git tag v1.1; git push origin v1.1`): o GitHub monta o executável e troca o do link de baixar.

A versão de desenvolvimento (Debug) abre sem administrador e aceita `TEMPERA_PASTA` para não misturar dados de teste.
