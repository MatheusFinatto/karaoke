. "$PSScriptRoot\base.ps1" 'video-queda'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
if(@(Get-Content "$dir\ultimo.txt")[0] -match ' ligado'){ 'MIC EM USO: nao testei'; exit }
function Chave($id){ (El $id).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState }
try { Subir; Clica (El 'camera'); Start-Sleep -Milliseconds 1200; Ok 'sem camera: avisa e desliga' ((Chave 'camera') -eq 'Off' -and (Txt 'erroTexto') -match 'nenhuma') (Txt 'erroTexto') } finally { Fim }
try {
 Subir @{KARAOKE_CAMERA='falsa';KARAOKE_FALHA_CAMERA='5'}; Clica (El 'camera'); Start-Sleep -Milliseconds 800; Clica (El 'gravar'); Start-Sleep -Milliseconds 6500; $a=Txt 'palcoAvisoTexto'; $e=Txt 'palcoEstado'; Clica (El 'parar'); Start-Sleep -Milliseconds 3500
 $u=@(Get-ChildItem $kar -Directory)[-1].FullName; Ok 'camera cai no meio: som segue e video fecha' ($a -match 'parou' -and $e -eq 'Gravando' -and (Test-Path "$u\voz.wav") -and (Test-Path "$u\video.mp4")) "'$a' | $((Get-ChildItem $u).Name -join ', ')"
} finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }
