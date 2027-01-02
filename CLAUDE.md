# Karaokê

App de Windows (WPF, .NET Framework) que grava voz e som do PC, ajusta e salva em MP3. O README é para usuário leigo; tudo que é técnico fica aqui.

## Compilar

Usa o `csc.exe` que já vem no Windows, sem instalar nada:

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1
```

Gera `pacote\EscutarMic.exe` (o app) e `pacote\Instalar-Karaoke.exe` (o instalador, com o app dentro). A pasta `pacote\` não vai para o git; na release vai só o instalador.

## Testar

Depois de compilar:

```powershell
powershell -ExecutionPolicy Bypass -File .\testes\isolado.ps1 't-tela,t-av,t-mp3,t-gravar,t-cima,t-cima-queda,t-janela,t-instalar,t-sair'
powershell -ExecutionPolicy Bypass -File .\testes\isolado.ps1 't-video,t-video-queda,t-video-arquivo,t-efeitos,t-corte,t-imagem'
powershell -ExecutionPolicy Bypass -File .\testes\isolado.ps1 't-delay'
```

- Rodam em paralelo, com gravações falsas e numa área de trabalho separada. O resultado de cada um fica em `testes\saida-<nome>.txt`.
- `t-gravar`, `t-cima`, `t-cima-queda`, `t-video`, `t-video-queda` e `t-delay` usam o microfone de verdade. O `t-delay` tranca o mic por alguns segundos: rode sozinho e nunca durante uma ligação ou gravação.
- Os testes de vídeo usam uma câmera falsa (`KARAOKE_CAMERA=falsa`) e nunca abrem a webcam. Só o `t-video-real.ps1` abre a de verdade: peça antes e rode direto, sem o `isolado.ps1`.
- A área separada não serve para medir fluidez nem arrastar com o mouse.

## Código

- `src/EscutarMic.cs`: microfone e gravação
- `src/Janela.cs`: tela, tocador, efeitos, autotune e MP3
- `src/Camera.cs`: webcam, gravação do vídeo e junção com o som
- `src/Limpador.cs`: Limpar ruído
- `src/Cortes.cs`: pedaços tirados da gravação
- `src/Imagem.cs`: ajustes do vídeo (zoom, cores, formato, atraso)
- `src/tela.xaml`: desenho da tela
- `instalador/`: instalador e desinstalador

## Cuidados

- O compilador só aceita C# 5: nada de `$""`, `?.` ou `out var`.
- Arquivos `.ps1` e `.cs` com acento precisam ser UTF-8 com BOM.
- Nunca altere nem apague as gravações em `Músicas\Karaoke`.
- Por padrão o app divide o microfone com os outros programas. Só o botão **Menor delay** pode trancar o mic.
- Em **Cantar por cima**, a base sai pela linha de áudio do microfone (`Gravador.Fundo`), que anota a hora em que cada bloco toca. É isso que alinha a voz; não toque a base pelo `Toque`.
- A câmera começa desligada e só abre pela chave **Gravar vídeo**. O `video.mp4` não tem som e começa no mesmo instante da voz (`Gravador.zero`); o **Atraso da voz** desloca a imagem junto.
- O `MediaElement` prende a pasta da gravação: feche com `AbrirVideo(null)` antes de mover.
- Os efeitos vão de 0 a 100% e o máximo é exagerado de propósito. Mudou a força de algum? Troque também a conversão (`Estudio.Converter` e o `v2` do `ajustes.txt`), senão as gravações já ajustadas mudam de som.
- As barras mostram o som já com os efeitos: `Mistura.Medir` passa a gravação pelo mesmo `Gerar` do tocador.
- Cortar nunca muda os arquivos: os pedaços ficam anotados no `ajustes.txt` (`c:de-ate`, em quadros da gravação original). Dentro da `Mistura`, `Posicao` e `Total` contam o que se ouve; use `Cortes.Original` para achar o ponto no arquivo.
- Ajustar o vídeo nunca muda o `video.mp4`: fica anotado no `imagem.txt`. A prévia usa a placa de vídeo (`Tinte`) e o arquivo salvo usa `Revelar.Conta`; as duas contas precisam continuar iguais (o `t-imagem` compara).
- Na tela: em cima fica o que mexe na gravação (Cortar, Ajustar, Cantar por cima); embaixo, tocar, gravar e salvar. Os nomes dos botões não mudam conforme o estado.
- As barras da onda são pintadas como imagem. Não volte a desenhar uma forma por barra, porque a tela trava.
