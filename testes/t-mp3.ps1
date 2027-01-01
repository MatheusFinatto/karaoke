. "$PSScriptRoot\base.ps1" 'mp3'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
function Espera { for($k=0;$k -lt 50 -and (Txt 'salvarTexto') -ne 'Mostrar MP3';$k++){Start-Sleep -Milliseconds 100}; Start-Sleep -Milliseconds 200 }
function Mp3($q){ @(Get-ChildItem "$kar\$q" -Filter *.mp3 | Sort-Object Name | ForEach-Object Name) -join ' | ' }
function Marca($f){ (Get-FileHash "$kar\$f").Hash }
Nova 'Creep' 0.3 12; Nova 'Velha' 0.3 12; [IO.File]::WriteAllText("$kar\Velha\ajustes.txt","100 100 25 0`r`n100 100 25 0`r`n"); [IO.File]::WriteAllBytes("$kar\Velha\Velha.mp3",(New-Object byte[] 100))
Nova '2026-12-20 20-00-00' 0.3 12
try { Subir
 Escolhe 'Velha'; Start-Sleep -Milliseconds 500; Clica (El 'ajustar'); Start-Sleep -Milliseconds 300; Ok 'gravacao antiga com MP3 continua em dia' ((Txt 'salvarTexto') -eq 'Mostrar MP3' -and -not (El 'salvarMais'))
 $h=Marca 'Velha\Velha.mp3'; Valor 'mVoz' 150; Start-Sleep -Milliseconds 300; Ok 'mudou ajuste: oferece outro' ((Txt 'salvarTexto') -eq 'Salvar outro MP3' -and (El 'salvarMais')); Clica (El 'salvar'); Espera; Ok 'antigo fica igual, novo ao lado' ((Mp3 'Velha') -eq 'Velha (2).mp3 | Velha.mp3' -and (Marca 'Velha\Velha.mp3') -eq $h) "$(Mp3 'Velha') | $(Txt 'recadoTexto')"
 Escolhe 'Creep'; Start-Sleep -Milliseconds 500; Clica (El 'salvar'); Espera; $h1=Marca 'Creep\Creep.mp3'
 Valor 'mEco' 80; Clica (El 'salvar'); Espera; Valor 'mVoz' 40; Clica (El 'salvar'); Espera; Ok 'tres versoes' ((Mp3 'Creep') -eq 'Creep (2).mp3 | Creep (3).mp3 | Creep.mp3' -and (Marca 'Creep\Creep.mp3') -eq $h1 -and (Marca 'Creep\Creep (2).mp3') -ne $h1) (Mp3 'Creep')
 Valor 'mVoz' 100; Start-Sleep -Milliseconds 300; Ok 'voltar o ajuste reconhece a versao pronta' ((Txt 'salvarTexto') -eq 'Mostrar MP3')
 $h2=Marca 'Creep\Creep (2).mp3'; $h3=Marca 'Creep\Creep (3).mp3'; Valor 'mVoz' 170; Start-Sleep -Milliseconds 300; Clica (El 'salvarMais'); Start-Sleep -Milliseconds 500
 $c1=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty,$p.Id); $c2=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::MenuItem)
 $it=@([Windows.Automation.AutomationElement]::RootElement.FindAll('Children',$c1) | ForEach-Object { $_.FindAll('Descendants',$c2) | ForEach-Object {$_} }); $nm=$it[0].Current.Name; Clica $it[0]; Start-Sleep -Milliseconds 300; Espera
 Ok 'substituir troca so a ultima' ((Mp3 'Creep') -eq 'Creep (2).mp3 | Creep (3).mp3 | Creep.mp3' -and (Marca 'Creep\Creep.mp3') -eq $h1 -and (Marca 'Creep\Creep (2).mp3') -eq $h2 -and (Marca 'Creep\Creep (3).mp3') -ne $h3) "$nm -> $(Txt 'recadoTexto')"
 Clica (El 'renomear'); Start-Sleep -Milliseconds 300; (El 'editor').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Radiohead'); Clica (El 'renomear'); Start-Sleep -Milliseconds 500; Ok 'renomear leva todas' ((Mp3 'Radiohead') -eq 'Radiohead (2).mp3 | Radiohead (3).mp3 | Radiohead.mp3' -and (Txt 'salvarTexto') -eq 'Mostrar MP3') (Mp3 'Radiohead')
 Remove-Item "$kar\Radiohead\Radiohead (3).mp3"; Clica (El 'salvar'); Start-Sleep -Milliseconds 300; Espera; Ok 'apagado por fora: salva de novo' ((Mp3 'Radiohead') -eq 'Radiohead (2).mp3 | Radiohead (3).mp3 | Radiohead.mp3') (Mp3 'Radiohead')
 Escolhe '20 de dez, 20:00'; Start-Sleep -Milliseconds 500; Clica (El 'salvar'); Espera; Valor 'mVoz' 60; Clica (El 'salvar'); Espera; Ok 'sem nome tambem' ((Mp3 '2026-12-20 20-00-00') -eq 'Karaoke 2026-12-20 20h00 (2).mp3 | Karaoke 2026-12-20 20h00.mp3') (Mp3 '2026-12-20 20-00-00')
} finally { Fim }
try { Subir; Escolhe 'Radiohead'; Start-Sleep -Milliseconds 500; Clica (El 'ajustar'); Start-Sleep -Milliseconds 300; $a=Txt 'salvarTexto'; Valor 'mVoz' 100; Start-Sleep -Milliseconds 200; $b=Txt 'salvarTexto'; Valor 'mVoz' 95; Start-Sleep -Milliseconds 200; Ok 'lembra as versoes ao reabrir' ($a -eq 'Mostrar MP3' -and $b -eq 'Mostrar MP3' -and (Txt 'salvarTexto') -eq 'Salvar outro MP3') "$a / $b / $(Txt 'salvarTexto')" } finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }