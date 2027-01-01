. "$PSScriptRoot\base.ps1" 'cima-queda'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
if(@(Get-Content "$dir\ultimo.txt")[0] -match ' ligado'){ 'MIC EM USO: nao testei'; exit }
function Ultima { @(Get-ChildItem $kar | Where-Object Name -ne 'Base' | Sort-Object Name)[-1].FullName }
function Dur($f){ [math]::Round(((Get-Item $f).Length-44)/$(if($f -match 'voz'){96000}else{192000}),2) }
Nova 'Base' 0.0004 8
try {
 Subir @{KARAOKE_FALHA_MIC='2'}; Escolhe 'Base'; Start-Sleep -Milliseconds 800; Clica (El 'porCima'); Start-Sleep -Milliseconds 9000; Clica (El 'parar'); Start-Sleep -Milliseconds 2500; $u=Ultima
 Ok 'mic cai e volta' ((Test-Path "$u\voz.wav") -and [math]::Abs((Dur "$u\voz.wav")-(Dur "$u\musica.wav")) -lt 0.2) "voz $(Dur "$u\voz.wav")s musica $(Dur "$u\musica.wav")s"
} finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }
