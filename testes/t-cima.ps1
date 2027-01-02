. "$PSScriptRoot\base.ps1" 'cima'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
if(@(Get-Content "$dir\ultimo.txt")[0] -match ' ligado'){ 'MIC EM USO: nao testei'; exit }
Add-Type -TypeDefinition @'
using System; using System.IO;
public static class C {
 static short[] Ler(string f){ var b=File.ReadAllBytes(f); var x=new short[(b.Length-44)/2]; Buffer.BlockCopy(b,44,x,0,x.Length*2); return x; }
 // Onde a base comeca na musica nova, e quantas amostras diferem dali em diante
 public static string Comparar(string nova,string wav){ short[] n=Ler(nova),b=Ler(wav); int i=0,j=0; while(i<n.Length&&n[i]==0)i++; while(j<b.Length&&b[j]==0)j++; int d=(i/2-j/2)*2,dif=0,q=0; for(int k=j;k<b.Length&&k+d<n.Length;k++){ q++; if(n[k+d]!=b[k])dif++; } return (d/96.0).ToString("F0")+" "+dif+" "+q/2; }
}
'@
Nova 'Base' 0.0004 8; $antes=(Get-ChildItem "$kar\Base" | Get-FileHash).Hash -join ','
function Ultima { @(Get-ChildItem $kar | Where-Object Name -ne 'Base' | Sort-Object Name)[-1].FullName }
function Dur($f){ [math]::Round(((Get-Item $f).Length-44)/$(if($f -match 'voz'){96000}else{192000}),2) }
try {
 Subir; Escolhe 'Base'; Start-Sleep -Milliseconds 800; Clica (El 'ajustar'); Tam 1560 840; $some=-not (El 'porCima'); Clica (El 'painelFechar'); Start-Sleep -Milliseconds 400; Ok 'sem espaco, sai do cabecalho e volta' ($some -and (El 'porCima'))
 Clica (El 'porCima'); Start-Sleep -Milliseconds 7000; $e=Txt 'palcoEstado'; $a=Txt 'palcoAvisoTexto'; Ok 'grava sem pedir musica' ($e -eq 'Gravando' -and $a -notmatch 'soltar') "$e '$a'"
 for($k=0;$k -lt 40 -and -not (El 'gravar');$k++){ Start-Sleep -Milliseconds 200 }; Start-Sleep -Milliseconds 800; $u=Ultima
 Ok 'para sozinho no fim' ((El 'gravar') -and @(Itens).Count -eq 2 -and [math]::Abs((Dur "$u\voz.wav")-(Dur "$u\musica.wav")) -lt 0.2 -and (Dur "$u\musica.wav") -gt 9) "voz $(Dur "$u\voz.wav")s musica $(Dur "$u\musica.wav")s"
 Get-Content "$run\ultima-gravacao.txt" | Select-Object -Skip 1
 $as=[Reflection.Assembly]::LoadFile("$run\Teste.exe"); $as.GetType('Mistura').GetMethod('Fazer').Invoke($null,@("$kar\Base","$run\base.wav",[double]1,[double]1,[double]0.25,0,$null,0,-1,$null)) | Out-Null
 $c=[C]::Comparar("$u\musica.wav","$run\base.wav").Split(' '); Ok 'base entra inteira e igual' ([int]$c[1] -eq 0 -and [int]$c[2] -gt 400000 -and [int]$c[0] -ge 0 -and [int]$c[0] -lt 200) "comeca em $($c[0]) ms, $($c[1]) diferentes de $($c[2])"
 Ok 'gravacao original intacta' ($antes -eq ((Get-ChildItem "$kar\Base" | Get-FileHash).Hash -join ','))
 Escolhe 'Base'; Start-Sleep -Milliseconds 800; Clica (El 'porCima'); Clica (El 'porCima'); Start-Sleep -Milliseconds 3500; Clica (El 'parar'); Start-Sleep -Milliseconds 2000; $u=Ultima
 Ok 'dois cliques e parar antes' (@(Itens).Count -eq 3 -and (Dur "$u\musica.wav") -gt 1 -and (Dur "$u\musica.wav") -lt 9) "$(@(Itens).Count) itens, musica $(Dur "$u\musica.wav")s voz $(Dur "$u\voz.wav")s"
 Clica (El 'gravar'); Start-Sleep -Milliseconds 3000; Clica (El 'parar'); Start-Sleep -Milliseconds 2000; $u=Ultima; $c=[C]::Comparar("$u\musica.wav","$run\base.wav").Split(' '); Ok 'gravar normal depois nao leva a base' (@(Itens).Count -eq 4 -and [int]$c[1] -ne 0 -or [int]$c[2] -eq 0) "$(@(Itens).Count) itens, musica $(Dur "$u\musica.wav")s, $($c[1]) diferentes de $($c[2])"
} catch { "FALHOU  parou no meio  $_" } finally { Fim }
if(Test-Path "$run\erro-janela.txt"){ Get-Content "$run\erro-janela.txt" }
