# Karaokê

App de Windows para gravar a própria voz cantando por cima de qualquer música que esteja tocando no PC, ajustar o som e salvar em MP3.

![Tela do Karaokê](docs/tela.png)

## O que faz

- Grava a voz e o som do PC em arquivos separados, então dá para mudar o volume de cada um depois.
- Toca a sua voz no fone enquanto você canta.
- Ajusta voz, música, eco e atraso enquanto a gravação toca.
- No **Avançado**, tem autotune e oito efeitos: compressor, limpar ruído, suavizar o S, brilho, calor, voz dobrada, tamanho do eco e abrir espaço.
- Salva vários MP3 da mesma gravação, cada um com seus ajustes.

## Instalar

1. Baixe o `Karaoke-v1.zip` na página de Releases e extraia numa pasta que você não vá apagar.
2. Abra o PowerShell nessa pasta e rode:

```powershell
powershell -ExecutionPolicy Bypass -File .\instalar.ps1
```

Isso cria o atalho **Gravar Karaoke** na área de trabalho e faz o app iniciar com o Windows, para os atalhos de teclado funcionarem. O programa não é assinado, então o Windows pode mostrar um aviso na primeira vez.

Feito e testado no Windows 11 de 64 bits.

## Atalhos

| Teclas | O que faz |
|---|---|
| Ctrl + Shift + Alt + Y | Liga e desliga ouvir a sua voz |
| Ctrl + Shift + Alt + R | Começa e para de gravar |

## Delay no fone

Medido num PC só; no seu pode ser diferente.

| Menor delay | Delay | Outros programas usam o mic? |
|---|---|---|
| Desligado (padrão) | uns 32 ms | Sim |
| Ligado | uns 11 ms | Não |

## Onde ficam as gravações

Em `Músicas\Karaoke`, uma pasta para cada gravação. Excluir pelo app manda a pasta para a Lixeira.

## Compilar

Usa o compilador que já vem no Windows, sem instalar nada:

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1
```

O resultado sai em `pacote\`. Para testar, depois de compilar:

```powershell
powershell -ExecutionPolicy Bypass -File .\testes\isolado.ps1 't-tela,t-av,t-mp3,t-gravar,t-janela,t-delay'
```

Os testes usam gravações falsas e uma área de trabalho separada. `t-gravar` e `t-delay` usam o microfone de verdade.

## Código

- `src/EscutarMic.cs`: microfone, gravação e atalhos de teclado
- `src/Janela.cs`: tela, tocador, efeitos, autotune e MP3
- `src/tela.xaml`: desenho da tela
