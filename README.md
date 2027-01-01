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

1. Baixe o **Instalar-Karaoke.exe** na página de Releases.
2. Abra e clique em **Instalar**.

Não precisa ser administrador. Se o Windows mostrar "O Windows protegeu o computador", clique em **Mais informações** e em **Executar assim mesmo**: o aviso aparece porque o programa não tem assinatura digital.

Para remover, vá em Configurações, Aplicativos. Suas gravações não são apagadas.

Feito e testado no Windows 11 de 64 bits.
## Onde ficam as gravações

Em `Músicas\Karaoke`, uma pasta para cada gravação. Excluir pelo app manda a pasta para a Lixeira.

## Compilar

Usa o compilador que já vem no Windows, sem instalar nada:

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1
```

O programa e o instalador saem em `pacote\`. Para testar, depois de compilar:

```powershell
powershell -ExecutionPolicy Bypass -File .\testes\isolado.ps1 't-tela,t-av,t-mp3,t-gravar,t-janela,t-delay'
```

Os testes usam gravações falsas e uma área de trabalho separada. `t-gravar` e `t-delay` usam o microfone de verdade.

## Código

- `src/EscutarMic.cs`: microfone e gravação
- `src/Janela.cs`: tela, tocador, efeitos, autotune e MP3
- `src/tela.xaml`: desenho da tela
- `instalador/`: instalador e desinstalador
