. "$PSScriptRoot\base.ps1" 'delay'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
function Outro { $r=(& "$n\..\pacote\EscutarMic.exe" --medir 1.5 0 2>&1 | Out-String).Trim(); if($r -match '8889000A'){'bloqueado'}elseif($r -match 'atraso medio'){'ouve'}else{"? $r"} }
function Chave { (El 'menorDelay').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState }
function Resumo { $u=Get-Content "$run\ultimo.txt"; "$(@($u -match '^mic')[0]) | $(@($u -match 'atraso medio')[0])" }
if(@(Get-Content "$dir\ultimo.txt")[0] -match ' ligado'){ 'MIC EM USO: nao testei'; exit }
Nova 'Alfa' 0.3 12
try { Subir; Ok 'escondido com a voz desligada' (-not (El 'menorDelay')); Clica (El 'ouvir'); Start-Sleep -Milliseconds 1500; Valor 'volume' 0
 Ok 'comeca desligado e mic livre' ((Chave) -eq 'Off' -and (Outro) -eq 'ouve') (Txt 'delayTexto')
 Clica (El 'menorDelay'); Start-Sleep -Milliseconds 2500; if(Test-Path "$PSScriptRoot\gancho"){ [IO.File]::WriteAllText("$run\pedido.txt","$n\f-delay.png"); Start-Sleep -Milliseconds 800 }
 $a=Outro; Ok 'ligado: so o Karaoke usa' ((Chave) -eq 'On' -and $a -eq 'bloqueado') "$a | $(Txt 'delayTexto')"
 Start-Sleep 2; Clica (El 'ouvir'); Start-Sleep -Milliseconds 1200; $r=Resumo; Ok 'delay menor' ($r -match 'periodo 3\.' -and $r -match 'atraso medio (\d+)' -and [int]$Matches[1] -lt 35) $r; Ok 'voz desligada solta o mic' ((Outro) -eq 'ouve')
 Clica (El 'ouvir'); Start-Sleep -Milliseconds 1800; Clica (El 'menorDelay'); Start-Sleep -Milliseconds 2000; $a=Outro; Ok 'desligar o botao solta na hora' ($a -eq 'ouve') "$a | $(Txt 'delayTexto')"
 Clica (El 'menorDelay'); Start-Sleep -Milliseconds 1500; Clica (El 'gravar'); Start-Sleep -Milliseconds 5000; Clica (El 'parar'); Start-Sleep -Milliseconds 2200; $g=(Get-Content "$run\ultima-gravacao.txt"); Ok 'grava com menor delay' ($g -match 'erro: nenhum' -and $g -match 'buracos 0') "$(@($g -match '^voz')[0])" } finally { Fim }
try { Subir; Clica (El 'ouvir'); Start-Sleep -Milliseconds 1500; Ok 'reabrir o app volta desligado' ((Chave) -eq 'Off') } finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" -TotalCount 6 }