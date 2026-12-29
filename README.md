# Mythos Proteu

Câmera virtual do Windows 11. Os outros programas (reunião, gravador, navegador) veem a câmera "Mythos Proteu", com um avatar que mexe a boca quando você fala, ou com uma imagem parada.

## Projetos

- `Mythos.Proteu.App`: o programa. Desenha os quadros, liga e desliga a câmera e instala o componente.
- `Mythos.Proteu.Camera`: o componente que o serviço de câmera do Windows carrega. Só repassa o último quadro recebido.
- `Mythos.Proteu.Tests`: testes.

## Instalar e abrir

Precisa do Windows 11 e do .NET 11 Desktop Runtime x64.

1. Rode `scripts\criar-atalho.ps1`. Ele publica o programa em `publish` e cria o atalho na área de trabalho.
2. Abra o Mythos Proteu e clique em **Instalar**. O Windows pede a autorização de administrador uma vez.
3. Escolha **Avatar** ou **Imagem parada** e clique em **Ligar câmera**. Fechar a janela desliga a câmera.

Para tirar o componente do Windows, use **Remover**, na mesma janela.

`Mythos.Proteu.exe --dados <pasta>` usa outra pasta de dados, para testes. A normal é `%APPDATA%\Mythos\Proteu`.

## Escolher o avatar

- Com **Avatar** marcado, abra a lista e escolha o avatar, pelo rosto e pelo nome. O programa lembra a escolha.
- Dá para trocar com a câmera ligada: ela mostra o anterior até o novo ficar pronto.
- O microfone, a sensibilidade, o movimento e o fundo são os mesmos para todos.
- O **Movimento** diz quanto a cabeça e o cabelo se mexem, mais na fala e quase nada no silêncio. No 0, ficam parados; a respiração e as sobrancelhas continuam.

## Importar, exportar, renomear e remover avatares

- **Importar** adiciona um avatar de um arquivo `.proteu` e já o escolhe. Se houver outro importado com o mesmo nome, o programa pergunta antes de trocar.
- **Exportar** grava o avatar escolhido num `.proteu`, para guardar ou mandar para outra pessoa. O nome que você der ao arquivo passa a ser o do avatar dentro dele; o da lista não muda.
- **Renomear**, no botão `...`, muda o nome do avatar escolhido, se foi importado.
- **Remover**, no mesmo botão, apaga o avatar escolhido, se foi importado. Os que vêm com o programa ficam.
- Os importados ficam em `Avatares`, na pasta de dados. Para fazer o seu, veja [Criar um avatar](#criar-um-avatar).

O `.proteu` é um zip com `avatar.json` (`{"formato": 1, "nome": "..."}`), `camadas.json` e os PNGs das camadas, tudo na raiz. A imagem inteira tem de 740 a 2048 pixels de lado.

## Avatar e microfone

- A boca abre quando o volume passa do risco do medidor. Se não abrir, ou se abrir com o ruído da sala, ajuste a **Sensibilidade**.
- O volume da voz abre a boca, e o tom escolhe o formato dela: A, E/I, O ou U. É uma estimativa, para o avatar parecer que fala.
- Do microfone, o programa só mede o volume e o tom, no próprio computador. Ele não reconhece palavras, e nada é gravado, guardado nem enviado.
- O microfone só fica aberto com o avatar escolhido e à vista (na câmera ligada ou na janela). **Parar a boca** o solta.

## Fundo do avatar

- O fundo é uma cor ou uma imagem PNG ou JPG. O **+** adiciona uma imagem, que preenche o quadro: o que sobra dos lados ou em cima e embaixo é cortado por igual.
- Um clique troca o fundo, também com a câmera ligada. O **Desfoque** vai de nítido (0) a bem borrado (100).
- O programa guarda uma cópia reduzida de cada imagem em `fundos`, na pasta de dados: o original pode ser movido ou apagado. Cabem 16.
- Para remover, clique com o botão direito na miniatura. Só a cópia é apagada.

## Desenvolvimento

- `dotnet test` não instala nada nem mexe no registro.
- Nova fonte de imagem: implemente `IOrigemQuadro`, no App. O componente não muda.
- Mudou o componente? Aumente a `<Version>` de `Mythos.Proteu.Camera.csproj`. Cada versão tem a sua pasta, porque o Windows pode estar usando a anterior.
- Mudou o formato da memória comum? Aumente também a versão em `MemoriaQuadros`.

## Enviar para outra pessoa

`scripts\gerar-zip.ps1` gera `dist\Mythos-Proteu-<versão>-win-x64.zip`, com um executável só e o `LEIA-ME.txt`. Gere depois do commit e aumente a `<Version>` do App a cada zip enviado.

Quem recebe precisa instalar o .NET 11 Desktop Runtime x64. Ele não pode ir junto: o Windows carrega a câmera fora do programa, e ela só acha o .NET instalado no computador.

## Criar um avatar

A pasta `arte\criar-avatar` faz um `.proteu` a partir de uma imagem só do personagem, de frente e com fundo verde.

- **Com um assistente de IA** que gera imagens e roda Python, como o ChatGPT: compacte os arquivos da pasta num zip, anexe numa conversa nova e peça para seguir o `INSTRUCOES.md`.
- **No computador**, com Python, `numpy`, `opencv-python` e `pillow`: siga o `INSTRUCOES.md` a partir de "Preparar".

O personagem não pode usar óculos. Se a sobrancelha encostar no cabelo, ela fica parada.

## Trocar os avatares que vêm com o programa

Cada pasta de `Mythos.Proteu.App\Avatar\Camadas` é um avatar que vem com o programa e aparece na tela com o nome dela. Tem 30 PNGs e o `camadas.json`, os mesmos arquivos de um `.proteu`:

- `Base`: o personagem inteiro, sem as sobrancelhas, com o fundo transparente.
- `Boca.Fechada` e as bocas da fala, da menos à mais aberta: `Boca.A.1` a `8`, `Boca.E.1` a `5`, `Boca.O.1` a `6`, `Boca.U.1` a `4`.
- `Olhos.Aberto`, `Olhos.Meio`, `Olhos.Quase`, `Olhos.Fechado` e `Sobrancelhas`.
- `camadas.json`: o tamanho da imagem, o lugar de cada camada (`[x, y, largura, altura]`) e, em `movimento`, onde ficam o queixo, a gola, o centro do rosto e o cabelo, em pixels.

Quanto a cabeça e o cabelo se mexem é igual para todos: `ForcaCabeca` e `ForcaCabelo`, em `Movimento.cs`.

Para um avatar pessoal, prefira o `.proteu` importado: ele fica fora do código. Exporte um dos genéricos para ver um arquivo completo.

## Licença

O código usa a licença MIT (`LICENSE`). Os avatares não: as imagens de `Mythos.Proteu.App\Avatar\Camadas` e os exemplos de `arte\criar-avatar` não podem ser reutilizadas sem autorização.
