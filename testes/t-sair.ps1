# Sem o arquivo extra, fechar a janela encerra o programa, mas so depois de terminar o MP3
. "$PSScriptRoot\base.ps1" 'sair'
function Ok($nm,$b,$x=''){ "$(if($b){'PASSOU'}else{'FALHOU'}) $nm $x" }
Nova 'Longa' 0.3 400
try { Subir @{KARAOKE_SAIR='1'}; Escolhe 'Longa'; Start-Sleep -Milliseconds 900
 $cr=[Diagnostics.Stopwatch]::StartNew(); Clica (El 'salvar'); for($i=0;$i -lt 300 -and (Txt 'salvarTexto') -ne 'Mostrar MP3';$i++){ Start-Sleep -Milliseconds 50 }; $normal=$cr.ElapsedMilliseconds; $inteiro=(Get-Item "$kar\Longa\Longa.mp3").Length
 Remove-Item "$kar\Longa\Longa.mp3"; $salvar=El 'salvar'; $fechar=El 'fechar'; Clica (El 'ajustar'); Start-Sleep -Milliseconds 600; Valor 'mEco' 30; Start-Sleep -Milliseconds 500
 Clica $salvar; Clica $fechar; $cr.Restart(); $fim=$p.WaitForExit(30000); $levou=$cr.ElapsedMilliseconds; $m=@(Get-ChildItem "$kar\Longa" -Filter *.mp3)
 Ok 'espera o MP3 antes de sair' ($fim -and $m.Count -eq 1 -and [math]::Abs($m[0].Length-$inteiro) -lt $inteiro*0.02) "salvar leva $normal ms, saiu em $levou ms, $([int]($m[0].Length/1KB)) de $([int]($inteiro/1KB)) KB"
} finally { Fim }