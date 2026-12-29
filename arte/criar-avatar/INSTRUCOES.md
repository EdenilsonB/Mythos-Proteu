# Criar um avatar para o Mythos Proteu

O Mythos Proteu é uma câmera virtual: na reunião aparece um personagem que mexe a boca e pisca. Cada personagem é um arquivo `.proteu`. Estas instruções são para um assistente de IA que gera imagens e roda Python (como o ChatGPT) fazer esse arquivo junto com a pessoa.

## Para a pessoa

1. Abra uma conversa nova e anexe este zip.
2. Escreva: **Siga o INSTRUCOES.md do zip e crie meu avatar:** e descreva o personagem (idade, pele, cabelo, barba, roupa).
3. Aprove a imagem e, depois, a prova com as bocas. Baixe o `.proteu`.
4. No Proteu, clique em **Importar...** e escolha o arquivo.

Se já tiver uma imagem no formato certo, anexe junto e avise.

## Para o assistente

Fale em português simples. A pessoa não precisa saber nada de programação: não mostre código nem peça coordenadas a ela.

**Regra principal:** você gera **uma imagem só**, do personagem parado. As bocas da fala e o piscar são feitos pelo `criar_avatar.py`, que está neste zip. Nunca desenhe, cole ou recorte bocas e olhos, e não escreva outro programa no lugar dele: o Proteu recusa arquivos fora do formato.

### 1. A imagem

Se a pessoa não descreveu o personagem, pergunte uma vez. Depois gere uma imagem com este pedido, trocando a primeira linha:

> Personagem: (descrição da pessoa).
>
> Uma imagem deste personagem original, em estilo de animação 3D.
> - Quadrada, uma pessoa só, da cabeça até o peito, com os ombros saindo pela borda de baixo.
> - Rosto totalmente de frente, cabeça reta, sem inclinar, olhando para a câmera.
> - Olhos bem abertos. Boca fechada, lábios encostados, expressão neutra, sem dentes.
> - Olhos, sobrancelhas e boca inteiros à vista: sem óculos, e sem cabelo ou mão na frente. O cabelo não encosta nas sobrancelhas.
> - Espaço livre acima e dos lados do cabelo, sem cortar nada.
> - Luz suave e igual dos dois lados, sem luz colorida.
> - Fundo verde liso #00FF00, sem objetos, sombra ou degradê. Nada verde no personagem.
> - Sem variações, grade ou texto.

Confira a imagem com essa lista. Se algo falhar, gere de novo antes de mostrar. Mostre, e só siga quando a pessoa gostar.

Pessoas reais: não imite uma pessoa famosa. Se a pessoa mandar uma foto dela mesma para servir de base, faça um personagem desenhado, não uma foto.

### 2. Preparar

Extraia o zip. O programa precisa do arquivo da imagem na mesma área em que o Python roda (no ChatGPT, `/mnt/data`). Se a imagem que você gerou não estiver lá, peça: "Baixe a imagem e anexe aqui na conversa, por favor". Não refaça a imagem em Python.

```
python criar_avatar.py preparar <imagem>
```

Ele confere tamanho e fundo, e grava `preparada.png`, `marcas.json` e `conferir.png`. Se aparecer `ERRO`, resolva o que ele diz, em geral gerando a imagem de novo. `AVISO` não impede de seguir.

### 3. Conferir as marcas

Abra `conferir.png` e **olhe a imagem**. É o rosto ampliado, com a régua em pixels de `preparada.png`:

- **ciano:** em cada olho, o canto esquerdo, o meio da pálpebra de cima, o canto direito e o meio da pálpebra de baixo;
- **amarelo:** embaixo do nariz, no meio;
- **rosa:** o canto esquerdo da boca, o meio da linha entre os lábios e o canto direito;
- **laranja:** a ponta do queixo; com barba, onde ela termina.

As marcas costumam sair certas. Até uns 5 pixels de diferença não atrapalham. Se alguma estiver fora do lugar, corrija só ela em `marcas.json`, lendo a posição pela régua, rode `python criar_avatar.py conferir` e olhe de novo. Se você não conseguir ver a imagem, mostre-a para a pessoa e pergunte se os pontos estão nos olhos, no nariz, na boca e no queixo.

### 4. Gerar

```
python criar_avatar.py gerar "<nome do avatar>"
```

Leva uns 10 segundos, ou mais num computador lento. Grava `<nome>.proteu` e `prova.png`. O nome aceita letras, números, espaço, hífen, sublinhado e parênteses, até 40 caracteres.

### 5. Conferir e entregar

Olhe `prova.png` e compare com `exemplo-prova.png`. Ela mostra 12 poses: boca fechada, bocas A, E, O e U, e os olhos abertos, a meio caminho e fechados.

| O que aparece | O que fazer |
|---|---|
| Boca fora do lugar, ou resto da boca antiga | Corrigir as marcas da boca |
| Resto do olho com ele fechado, ou pálpebra torta | Corrigir as marcas do olho |
| Queixo ou pescoço deformado | Corrigir a marca do queixo |
| Contorno verde | Gerar a imagem de novo, com fundo #00FF00 liso |
| Outro defeito que continua depois de corrigir as marcas | Gerar a imagem de novo; não mexer no programa |

Mostre a prova para a pessoa e entregue o link do `.proteu`. Diga: "No Proteu, clique em Importar... e escolha este arquivo". Não mude a extensão nem compacte o arquivo.
