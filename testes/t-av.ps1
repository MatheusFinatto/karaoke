. "$PSScriptRoot\base.ps1" 'av'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
Nova 'Antiga' 0.0004 20; Nova 'Outra' 0.0004 20; [IO.File]::WriteAllText("$kar\Antiga\ajustes.txt","120 90 40 -30`r`n120 90 40 -30`r`n"); [IO.File]::WriteAllBytes("$kar\Antiga\Antiga.mp3",(New-Object byte[] 100))
try {
 Subir; Escolhe 'Antiga'; Start-Sleep -Milliseconds 700; Clica (El 'ajustar'); Start-Sleep -Milliseconds 400; Ok 'le ajustes antigos e mp3 continua em dia' ((Txt 'nEco') -eq '40%' -and (Txt 'salvarTexto') -eq 'Mostrar MP3')
 Clica (El 'iEco'); Start-Sleep -Milliseconds 400; Foto 'a-basico'; Clica (El 'modo'); Start-Sleep -Milliseconds 500; Ok 'abre avancado' ((El 'mE0') -and (El 'mVoz'))
 Clica (El 'tocar'); Start-Sleep -Milliseconds 600; Clica (El 'sugestao'); Start-Sleep -Milliseconds 400; Ok 'sugestao com a musica tocando' ((El 'tocar').Current.Name -eq 'Pausar' -and (Txt 'nE0') -eq '45%' -and (Txt 'nE6') -eq '45%') "$((0..7|ForEach-Object{Txt "nE$_"}) -join ' ')"; Clica (El 'tocar')
 Valor 'mE4' 60; Start-Sleep -Milliseconds 900; Ok 'guarda no arquivo e avisa mp3' ((Txt 'salvarTexto') -eq 'Salvar outro MP3') (Get-Content "$kar\Antiga\ajustes.txt")[0]
 Valor 'mAfina' 70; Start-Sleep -Milliseconds 900; Ok 'autotune guarda e mostra o tom' ((Get-Content "$kar\Antiga\ajustes.txt")[0] -match ' 70 -1$' -and (Txt 'tomTexto') -match 'Autom') "$(Txt 'tomTexto') | $((Get-Content "$kar\Antiga\ajustes.txt")[0])"
 Clica (El 'tocar'); Start-Sleep -Milliseconds 500; Valor 'mAfina' 100; Start-Sleep -Milliseconds 700; Ok 'muda autotune tocando' ((El 'tocar').Current.Name -eq 'Pausar'); Clica (El 'tocar')
 Clica (El 'iAfina'); Start-Sleep -Milliseconds 400; Foto 'a-avancado'
 Escolhe 'Outra'; Start-Sleep -Milliseconds 500; $o=Txt 'nE4'; Escolhe 'Antiga'; Start-Sleep -Milliseconds 700; Ok 'autotune por gravacao' ((Txt 'nAfina') -eq '100%') (Txt 'nAfina'); Ok 'efeitos por gravacao' ($o -eq '0%' -and (Txt 'nE4') -eq '60%') "outra $o, antiga $(Txt 'nE4')"
 Clica (El 'salvar'); for($k=0;$k -lt 40 -and (Txt 'salvarTexto') -ne 'Mostrar MP3';$k++){Start-Sleep -Milliseconds 200}; Ok 'mp3 com efeitos' ((Get-Item "$kar\Antiga\Antiga (2).mp3").Length -gt 50000 -and (Get-Item "$kar\Antiga\Antiga.mp3").Length -eq 100) "novo ao lado, antigo intacto"
 Clica (El 'restaurar'); Start-Sleep -Milliseconds 300; $e="$(Txt 'nE0') $(Txt 'nEco') $(Txt 'nAfina')"; Clica (El 'recadoBotao'); Start-Sleep -Milliseconds 300; $d="$(Txt 'nE0') $(Txt 'nEco') $(Txt 'nAfina') $(Txt 'nAtraso')"; Ok 'restaurar e desfazer' ($e -eq '0% 25% 0%' -and $d -match '^45% 40% 100% .30 ms') "$e -> $d"
 Clica (El 'tom'); Start-Sleep -Milliseconds 500; $c1=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty,$p.Id); $c2=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::MenuItem)
 $it=@([Windows.Automation.AutomationElement]::RootElement.FindAll('Children',$c1) | ForEach-Object { $_.FindAll('Descendants',$c2) | ForEach-Object {$_} }); if($it.Count){ Clica $it[-1] }; Start-Sleep -Milliseconds 400; Ok 'escolhe o ultimo tom da lista' ((Txt 'tomTexto') -eq 'Si menor') "$($it.Count) itens, ficou $(Txt 'tomTexto')"
 Tam 1560 840; Clica (El 'iE0'); Start-Sleep -Milliseconds 400; Foto 'a-min'
} finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }