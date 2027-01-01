. "$PSScriptRoot\base.ps1" 'gravar'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
if(@(Get-Content "$dir\ultimo.txt")[0] -match ' ligado'){ 'MIC EM USO: nao testei'; exit }
function Dur($f){ [math]::Round(((Get-Item $f).Length-44)/$(if($f -match 'voz'){96000}else{192000}),2) }
try {
 Subir @{KARAOKE_NIVEL='1'}; Clica (El 'gravar'); Start-Sleep -Milliseconds 5500; Foto 'g-palco'; Clica (El 'palcoOuvir'); Start-Sleep -Milliseconds 700; $e=Txt 'palcoEstado'; $t=(El 'palcoOuvir').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState
 Ok 'parar de ouvir nao encerra' ($e -eq 'Gravando' -and $t -eq 'Off') "$e, chave $t, $(Txt 'palcoTempo')"
 Clica (El 'parar'); Start-Sleep -Milliseconds 2200; $g=@(Get-ChildItem $kar)[0].FullName; Ok 'grava e mostra' (@(Itens).Count -eq 1) "voz $(Dur "$g\voz.wav")s musica $(Dur "$g\musica.wav")s | $(Txt 'recadoTexto')"; Get-Content "$run\ultima-gravacao.txt" | Select-Object -Skip 1; @(Get-Content "$run\ultimo.txt")[3..4]; Foto 'g-depois'
 # queda no meio
 Clica (El 'gravar'); Start-Sleep -Milliseconds 5200
} finally { Fim }
$q=@(Get-ChildItem $kar | Sort-Object Name)[-1].FullName; $ficou=(Get-ChildItem $q).Name -join ','
try { Subir; Start-Sleep -Milliseconds 500; Ok 'queda no meio: recupera' (@(Itens).Count -eq 2 -and (Test-Path "$q\voz.wav")) "ficou $ficou -> voz $(Dur "$q\voz.wav")s musica $(Dur "$q\musica.wav")s | $(Txt 'recadoTexto')" } finally { Fim }
try {
 Subir @{KARAOKE_FALHA_DISCO='3'}; Clica (El 'gravar'); Start-Sleep -Milliseconds 7500; Ok 'disco falha: para sozinho, avisa e salva' ((El 'erroTexto') -and @(Itens).Count -eq 3) (Txt 'erroTexto'); Foto 'g-erro'
} finally { Fim }
try {
 Subir @{KARAOKE_FALHA_MIC='3'}; Clica (El 'gravar'); Start-Sleep -Milliseconds 5200; $a=Txt 'palcoAvisoTexto'; Foto 'g-mic'; Start-Sleep -Milliseconds 4300; $b=Txt 'palcoAvisoTexto'; $e=Txt 'palcoEstado'; Clica (El 'parar'); Start-Sleep -Milliseconds 2000
 $u=@(Get-ChildItem $kar | Sort-Object Name)[-1].FullName; Ok 'mic cai e volta' ($a -match 'caiu' -and $b -notmatch 'caiu' -and $e -eq 'Gravando' -and [math]::Abs((Dur "$u\voz.wav")-(Dur "$u\musica.wav")) -lt 0.2) "durante: '$a' depois: '$b' | voz $(Dur "$u\voz.wav")s musica $(Dur "$u\musica.wav")s"
} finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }
