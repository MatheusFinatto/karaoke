# Instala, atualiza e desinstala dentro de uma pasta de teste, pela janela e sem janela
. "$PSScriptRoot\base.ps1" 'instalar'
$t="$run\pc"; $ex="$n\..\pacote\Instalar-Karaoke.exe"; $pasta="$t\local\Programs\Karaoke"; $ch='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Karaoke-teste'
function Ok($nm,$b,$x=''){ "$(if($b){'PASSOU'}else{'FALHOU'}) $nm $x" }
function Espera($q,$s=12){ for($i=0;$i -lt $s*5;$i++){ if(& $q){return $true}; Start-Sleep -Milliseconds 200 }; $false }
function Janela($exe,$a){ $script:p=if($a){Start-Process $exe $a -PassThru}else{Start-Process $exe -PassThru}; $script:w=$null; [void](Espera { $script:w=[Windows.Automation.AutomationElement]::RootElement.FindAll('Children',(New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty,$script:p.Id))) | Where-Object {$_.Current.Name -like '*Karaok*'} | Select-Object -First 1; $script:w -and (El 'agir') }) }
$env:KARAOKE_TESTE=$t
try {
 Janela $ex; Ok 'abre' ($null -ne $w) (Txt 'titulo'); Clica (El 'agir'); $f=Espera { (Txt 'titulo') -eq 'Tudo pronto' }; Ok 'instala pela janela' $f "$(Txt 'titulo') / $(Txt 'texto')"
 $sh=New-Object -ComObject WScript.Shell; $la=@(Get-ChildItem "$t\mesa","$t\menu" -Filter *.lnk); $c0=Join-Path $t 'x.lnk'; if($la){ Copy-Item -LiteralPath $la[0].FullName $c0 }; Ok 'dois atalhos certos' ($la.Count -eq 2 -and $sh.CreateShortcut($c0).TargetPath -like '*\Programs\Karaoke\Karaoke.exe') ($la.Name -join ', ')
 $k=Get-ItemProperty $ch -ErrorAction SilentlyContinue; Ok 'aparece nos aplicativos' ($k.DisplayVersion -eq '1.0.0' -and (Test-Path "$pasta\Desinstalar.exe")) "$($k.DisplayName) $($k.EstimatedSize) KB"
 Ok 'programa igual ao do pacote' ((Get-FileHash "$pasta\Karaoke.exe").Hash -eq (Get-FileHash "$n\..\pacote\EscutarMic.exe").Hash); Clica (El 'sair'); Start-Sleep 1
 # app aberto durante a atualizacao: fecha sozinho e atualiza
 Nova 'Uma' 0.3 5; $env:KARAOKE_PASTA=$kar; $env:KARAOKE_SAIR='1'; $app=Start-Process "$pasta\Karaoke.exe" '--fundo' -PassThru; Start-Sleep -Milliseconds 700; & "$pasta\Karaoke.exe" | Out-Null; Start-Sleep 3; $env:KARAOKE_PASTA=$null; $env:KARAOKE_SAIR=$null
 $vivo=-not $app.HasExited; $u=Start-Process $ex '--silencioso' -PassThru -Wait; Ok 'atualiza com o app aberto' ($vivo -and $u.ExitCode -eq 0 -and $app.HasExited) "aberto $vivo, saida $($u.ExitCode), fechou $($app.HasExited)"
 Janela "$pasta\Desinstalar.exe" '--desinstalar'; $ti=Txt 'titulo'; Clica (El 'agir'); [void](Espera { (Txt 'titulo') -eq 'Karaokê desinstalado' }); $tf=Txt 'titulo'; Clica (El 'agir')
 $f=Espera { -not (Test-Path $pasta) } 15; Ok 'desinstala e some a pasta' $f "$ti -> $tf"
 Ok 'limpa atalhos e registro' (-not (Get-ChildItem "$t\mesa","$t\menu" -Filter *.lnk) -and -not (Test-Path $ch)); Ok 'gravacoes ficam' (Test-Path "$kar\Uma\voz.wav")
} finally { if($p -and -not $p.HasExited){ Stop-Process -Id $p.Id -Force }; if($app -and -not $app.HasExited){ Stop-Process -Id $app.Id -Force }; $env:KARAOKE_TESTE=$null }