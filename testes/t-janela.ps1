. "$PSScriptRoot\base.ps1" 'janela'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
Nova 'Alfa' 0.4 40
try { Subir
 Clica (El 'maximizar'); Start-Sleep -Milliseconds 800; $m1=(El 'maximizar').Current.Name; $b=(El 'fechar').Current.BoundingRectangle; $j=$w.Current.BoundingRectangle; Foto 't-max'; Clica (El 'maximizar'); Start-Sleep -Milliseconds 600; Ok 'maximiza e restaura' ($m1 -eq 'Restaurar' -and (El 'maximizar').Current.Name -eq 'Maximizar') "fechar $b, janela $j"
 Clica (El 'minimizar'); Start-Sleep -Milliseconds 500; $v=$w.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern); $q=$v.Current.WindowVisualState; $v.SetWindowVisualState('Normal'); Start-Sleep -Milliseconds 500; Ok 'minimiza e volta' ($q -eq 'Minimized')
 Clica (El 'fechar'); Start-Sleep 1; $c=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty,$p.Id); Ok 'fechar fecha a janela' (-not [Windows.Automation.AutomationElement]::RootElement.FindFirst('Children',$c))
} finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }