. "$PSScriptRoot\base.ps1" 'tela'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
Nova '2026-12-20 20-00-00' 0.0004 14; Nova 'Alfa' 0.0004 90; Nova 'Beta' 0.0004 12; New-Item -ItemType Directory "$kar\2026-12-19 10-00-00" | Out-Null; [F]::Wav("$kar\2026-12-19 10-00-00\voz.wav",1,0,0,0); [F]::Wav("$kar\2026-12-19 10-00-00\musica.wav",2,0,0,1)
# uma gravacao interrompida: voz.tmp cru e musica com cabecalho zerado
$i='2026-12-18 09-00-00'; Nova $i 0.0004 9; $v=[IO.File]::ReadAllBytes("$kar\$i\voz.wav"); [IO.File]::WriteAllBytes("$kar\$i\voz.tmp",$v[44..($v.Length-1)]); Remove-Item "$kar\$i\voz.wav"; $m=[IO.File]::ReadAllBytes("$kar\$i\musica.wav"); 40..43 | ForEach-Object {$m[$_]=0}; [IO.File]::WriteAllBytes("$kar\$i\musica.wav",$m)
try {
 Subir; Ok 'recupera interrompida' ((Test-Path "$kar\$i\voz.wav") -and -not (Test-Path "$kar\$i\voz.tmp") -and (Itens) -contains '18 de dez, 09:00') "aviso: $(Txt 'recadoTexto')"
 Escolhe '19 de dez, 10:00'; Start-Sleep -Milliseconds 600; Clica (El 'tocar'); Start-Sleep -Milliseconds 300; Ok 'gravacao vazia nao trava' ($p.Responding)
 Escolhe 'Alfa'; Start-Sleep -Milliseconds 700; Clica (El 'tocar'); Start-Sleep -Milliseconds 1500; $t1=Txt 'agora'; $n1=(El 'tocar').Current.Name
 Clica (El 'ajustar'); Start-Sleep -Milliseconds 200; Clica (El 'modo'); Start-Sleep -Milliseconds 300; Valor 'mEco' 60; Valor 'mAtraso' -120; Start-Sleep -Milliseconds 300; Ok 'ajuste nao para a musica' ($n1 -eq 'Pausar' -and (El 'tocar').Current.Name -eq 'Pausar') "em $t1"
 $o=ElN 'Posição na gravação, em segundos'; $o.GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).SetValue(8); Start-Sleep -Milliseconds 700; Ok 'pula tocando' ((Txt 'agora') -match '0:(0[89]|1\d)') (Txt 'agora')
 Clica (El 'tocar'); Start-Sleep -Milliseconds 300; $x=Txt 'agora'; Start-Sleep -Milliseconds 500; Ok 'pausa e fica' ((Txt 'agora') -eq $x -and (El 'tocar').Current.Name -eq 'Tocar') $x
 Escolhe 'Beta'; Start-Sleep -Milliseconds 500; $e1=Txt 'nEco'; Escolhe 'Alfa'; Start-Sleep -Milliseconds 500; Ok 'ajustes por gravacao' ($e1 -eq '25%' -and (Txt 'nEco') -eq '60%' -and (Txt 'nAtraso') -match '120') "Beta $e1, Alfa $(Txt 'nEco') $(Txt 'nAtraso')"
 Clica (El 'salvar'); for($k=0;$k -lt 30 -and (Txt 'salvarTexto') -ne 'Mostrar MP3';$k++){Start-Sleep -Milliseconds 200}; Ok 'salva mp3' (Test-Path "$kar\Alfa\Alfa.mp3") "$(Txt 'salvarTexto') | $(Txt 'recadoTexto')"; Foto 't-mp3'
 Valor 'mVoz' 140; Start-Sleep -Milliseconds 300; Ok 'avisa mp3 velho' ((Txt 'salvarTexto') -eq 'Salvar outro MP3')
 Clica (El 'renomear'); Start-Sleep -Milliseconds 300; $ed=(El 'editor').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern); $ed.SetValue('Beta'); Clica (El 'renomear'); Start-Sleep -Milliseconds 300; Ok 'nome repetido avisa e mantem' ((El 'editor') -and (Txt 'info') -match 'Já existe') (Txt 'info'); Foto 't-nome'
 $ed.SetValue('ALFA'); Clica (El 'renomear'); Start-Sleep -Milliseconds 400; Ok 'troca so maiusculas' ((Itens) -ccontains 'ALFA' -and (Get-ChildItem $kar).Name -ccontains 'ALFA') "mp3: $((Get-ChildItem "$kar\ALFA" -Filter *.mp3).Name)"
 Clica (ElN 'Excluir Beta'); Start-Sleep -Milliseconds 400; $some=-not ((Itens) -contains 'Beta'); $txt=Txt 'recadoTexto'; Foto 't-desfazer'; Clica (El 'recadoBotao'); Start-Sleep -Milliseconds 400; Ok 'excluir e desfazer' ($some -and (Itens) -contains 'Beta' -and (Test-Path "$kar\Beta")) $txt
 Clica (ElN 'Excluir Beta'); Start-Sleep -Milliseconds 9300; Ok 'exclusao vale depois do prazo' (-not (Test-Path "$kar\Beta") -and -not (El 'recadoTexto')); Ok 'outras intactas' ((Get-ChildItem $kar).Count -eq 4) ((Get-ChildItem $kar).Name -join ', ')
} finally { Fim }
try { Subir; Escolhe 'ALFA'; Start-Sleep -Milliseconds 500; Clica (El 'ajustar'); Start-Sleep -Milliseconds 300; Ok 'lembra ajustes ao reabrir' ((Txt 'nVoz') -eq '140%' -and (Txt 'nEco') -eq '60%' -and (Txt 'salvarTexto') -eq 'Salvar outro MP3') } finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }
