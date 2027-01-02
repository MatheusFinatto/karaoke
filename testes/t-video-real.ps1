# So a mao: abre a webcam DE VERDADE (os outros testes de video usam uma falsa). Rode direto, sem o isolado.ps1, para as fotos sairem
. "$PSScriptRoot\base.ps1" 'video-real'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
if(@(Get-Content "$dir\ultimo.txt")[0] -match ' ligado'){ 'MIC EM USO: nao testei'; exit }
Nova 'Base' 0.0004 10
try {
 Subir @{KARAOKE_CAMERA='real'}; $s=[Diagnostics.Stopwatch]::StartNew(); Clica (El 'camera'); for($k=0;$k -lt 60 -and -not (El 'previaImagem') -and -not (El 'erroTexto');$k++){ Start-Sleep -Milliseconds 100 }; Ok 'camera abre' ([bool](El 'previaImagem')) "$($s.ElapsedMilliseconds) ms $(Txt 'erroTexto')"
 Escolhe 'Base'; Start-Sleep -Milliseconds 600; $c0=$p.TotalProcessorTime.TotalSeconds; $s.Restart(); Clica (El 'porCima'); Start-Sleep -Milliseconds 6000; $p.Refresh(); $cpu=($p.TotalProcessorTime.TotalSeconds-$c0)/$s.Elapsed.TotalSeconds; Foto 'r-palco'
 for($k=0;$k -lt 60 -and -not (El 'gravar');$k++){ Start-Sleep -Milliseconds 200 }; Start-Sleep -Milliseconds 1500; $u=@(Get-ChildItem $kar -Directory | Where-Object Name -ne 'Base')[-1].FullName
 Ok 'grava som e imagem' ((Test-Path "$u\video.mp4") -and -not (El 'erroTexto')) "video $((Get-Item "$u\video.mp4").Length) bytes, $([math]::Round($cpu,2)) nucleo de processador | $(Txt 'erroTexto')"
 Get-Content "$run\ultima-gravacao.txt" | Select-Object -Skip 1
 Clica (El 'tocar'); Start-Sleep -Milliseconds 3000; Foto 'r-toca'; Ok 'toca com o video' (-not (El 'videoTexto')) (Txt 'agora'); Clica (El 'tocar')
 Clica (El 'salvarVideo'); for($k=0;$k -lt 100 -and -not (@(Get-ChildItem $u -Filter 'Karaoke*.mp4').Count);$k++){ Start-Sleep -Milliseconds 200 }; $v=@(Get-ChildItem $u -Filter 'Karaoke*.mp4')[0]; Ok 'salva o video' ([bool]$v) "$($v.FullName) $($v.Length) bytes"
 Clica (El 'camera'); Start-Sleep -Milliseconds 800; Ok 'desliga a camera' (-not (El 'previaImagem'))
} finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }
