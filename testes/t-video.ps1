. "$PSScriptRoot\base.ps1" 'video'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
if(@(Get-Content "$dir\ultimo.txt")[0] -match ' ligado'){ 'MIC EM USO: nao testei'; exit }
function Chave($id){ (El $id).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState }
function Ultima { @(Get-ChildItem $kar -Directory | Where-Object Name -ne 'Base' | Sort-Object Name)[-1].FullName }
Nova 'Base' 0.0004 5
try {
 Subir @{KARAOKE_CAMERA='falsa'}; Escolhe 'Base'; Start-Sleep -Milliseconds 500; Ok 'camera comeca desligada, sem video na tela' ((Chave 'camera') -eq 'Off' -and -not (El 'previaImagem') -and -not (El 'salvarVideo'))
 Clica (El 'camera'); Start-Sleep -Milliseconds 1500; Ok 'mostra a previa' ((Chave 'camera') -eq 'On' -and (El 'previaImagem')); Foto 'v-previa'
 Clica (El 'porCima'); Start-Sleep -Milliseconds 2500; $trava=-not (El 'camera').Current.IsEnabled; Foto 'v-palco'
 for($k=0;$k -lt 40 -and -not (El 'gravar');$k++){ Start-Sleep -Milliseconds 200 }; Start-Sleep -Milliseconds 1500; $u=Ultima
 Ok 'grava som e imagem' ($trava -and (Test-Path "$u\video.mp4") -and (Test-Path "$u\voz.wav") -and (El 'salvarVideo') -and -not (El 'erroTexto')) ((Get-ChildItem $u).Name -join ', ')
 Clica (El 'camera'); Clica (El 'tocar'); Start-Sleep -Milliseconds 2500; Foto 'v-toca'; Ok 'toca com o video aberto' ((El 'tocar').Current.Name -eq 'Pausar' -and -not (El 'videoTexto')) (Txt 'agora'); Clica (El 'tocar')
 Ok 'desligar a chave some com a previa' ((Chave 'camera') -eq 'Off' -and -not (El 'previaImagem'))
 Clica (El 'salvarVideo'); for($k=0;$k -lt 100 -and -not (@(Get-ChildItem $u -Filter 'Karaoke*.mp4').Count);$k++){ Start-Sleep -Milliseconds 200 }; Start-Sleep -Milliseconds 400; Ok 'salva o video' (@(Get-ChildItem $u -Filter 'Karaoke*.mp4').Count -eq 1 -and -not (Test-Path "$u\video-salvando.mp4")) "$(Txt 'recadoTexto') $((Get-ChildItem $u -Filter 'Karaoke*.mp4').Length) bytes"
 Clica (El 'renomear'); Start-Sleep -Milliseconds 300; (El 'editor').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Show'); Clica (El 'renomear'); Start-Sleep -Milliseconds 1200; Ok 'renomeia com o video aberto' ((Test-Path "$kar\Show\video.mp4") -and (Test-Path "$kar\Show\Show.mp4") -and (El 'salvarVideo')) "$((Get-ChildItem "$kar\Show").Name -join ', ')"
 Escolhe 'Base'; Start-Sleep -Milliseconds 600; Ok 'gravacao sem video segue como antes' (-not (El 'salvarVideo') -and (El 'tocar'))
} finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }
