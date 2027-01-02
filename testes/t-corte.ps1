# Cortar: o som emendado e igual ao original fora das emendas, sem estalo; e o caminho todo pela tela
. "$PSScriptRoot\base.ps1" 'corte'
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
[IO.File]::WriteAllText("$run\C.cs",@'
using System; using System.Linq;
public static class C {
 const int S=48000; static void Ok(string n,bool c,string x){ Console.WriteLine((c?"PASSOU":"FALHOU")+"  "+n+"  "+x); }
 static short[] Som(string p,Cortes c,int at,int ruido){ var e=(int[])Estudio.Padrao.Clone(); e[Estudio.RUIDO]=ruido; return Mistura.Inteira(p,1,1,0,at,e,0,-1,c); }
 public static void Tudo(string p,int inteiro){
  var c=new Cortes(inteiro); c=c.Tirar(3*S,5*S); c=c.Tirar(6*S,7*S); Ok("segundo corte conta a partir do que se ouve",c.Fora.Length==2&&c.Fora[1][0]==8*S&&c.Fora[1][1]==9*S&&c.Dur==inteiro-3*S,c.ToString());
  var g=Cortes.Ler(c.ToString().Trim(),inteiro); Ok("guarda e le igual",g.ToString()==c.ToString()&&g.Dur==c.Dur,""); var k=new Cortes(inteiro).Manter(2*S,4*S); Ok("ficar so com o pedaco",k.Dur==2*S&&k.FimCortado&&k.Original(0)==2*S,k.ToString());
  foreach(int at in new[]{0,200,-300}) foreach(int ru in new[]{0,50}){ var a=Som(p,null,at,ru); foreach(var x in new[]{c,k}){ var b=Som(p,x,at,ru); int pior=0,salto=0,normal=0; for(int i=S/2;i<x.Dur;i++){ int q=x.Peca(i); if(i-x.Ini[q]<S/5) continue; pior=Math.Max(pior,Math.Abs(b[i*2]-a[x.Original(i)*2])); }
   for(int i=1;i<a.Length/2;i++) normal=Math.Max(normal,Math.Abs(a[i*2]-a[i*2-2])); for(int i=1;i<b.Length/2;i++) salto=Math.Max(salto,Math.Abs(b[i*2]-b[i*2-2]));
   if(b.Length/2!=x.Dur+Mistura.CAUDA||pior>40||salto>normal*1.3) Ok("emenda",false,"atraso "+at+" ruido "+ru+x+": diferenca "+pior+", salto "+salto+" de "+normal); else if(x==k) Ok("emendas iguais ao original e sem estalo",true,"atraso "+at+", limpar "+ru+": diferenca "+pior+", salto "+salto+" de "+normal); } }
  var m=new Mistura(p,c){Efeitos=Estudio.Padrao}; m.Preparar(0,-1,0); float[] v1,m1; m.Medir(out v1,out m1); var pv=m.PicosVoz; double d=0; for(int i=0;i<pv.Length;i++) d=Math.Max(d,Math.Abs(v1[i]-pv[i])); Ok("barras do corte",v1.Length==pv.Length&&d<0.1,"diferenca "+d.ToString("F3"));
 } }
'@)
& "$fw\csc.exe" /nologo /target:library "/out:$run\C.dll" "/r:$run\Teste.exe" "$run\C.cs"
Nova 'Longa' 0.1 20; Nova 'Outra' 0.05 8
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "[void][Reflection.Assembly]::LoadFrom('$run\Teste.exe'); [void][Reflection.Assembly]::LoadFrom('$run\C.dll'); [C]::Tudo('$kar\Longa',960000)"
function Marca($t){ (El2).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($t); Start-Sleep -Milliseconds 200 }
function El2 { $w.FindFirst('Descendants',(New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty,('Posi'+[char]0xE7+[char]0xE3+'o na grava'+[char]0xE7+[char]0xE3+'o, em segundos')))) }
function Linha { @(Get-Content "$kar\Longa\ajustes.txt")[0] }
$antes=(Get-FileHash "$kar\Longa\voz.wav","$kar\Longa\musica.wav").Hash -join ' '; [IO.File]::WriteAllText("$kar\Longa\ajustes.txt","100 100 25 0 v2`r`n100 100 25 0 v2`r`n"); [IO.File]::WriteAllBytes("$kar\Longa\Longa.mp3",(New-Object byte[] 100))
try {
 Subir; Escolhe 'Longa'; Start-Sleep -Milliseconds 900; $em=Txt 'salvarTexto'; Clica (El 'cortar'); Start-Sleep -Milliseconds 300; Ok 'abre o corte sem nada marcado' ((El 'corteTexto') -and -not (El 'corteTirar').Current.IsEnabled -and -not (El 'corteVoltar')) (Txt 'corteTexto')
 Marca '5-8.5'; Ok 'marca um pedaco' ((El 'corteTirar').Current.IsEnabled) (Txt 'corteTexto'); Foto 'c-marca'
 Clica (El 'corteTirar'); Start-Sleep -Milliseconds 900; Ok 'tira o pedaco' ((Txt 'fim') -match '0:16' -and (Linha) -match ' c:240000-408000 v2$' -and (El 'corteVoltar')) "$(Txt 'fim') | $(Linha) | $(Txt 'recadoTexto')"; Ok 'mp3 antigo fica como outra versao' ((Txt 'salvarTexto') -ne $em) "$em -> $(Txt 'salvarTexto')"; Foto 'c-depois'
 Clica (El 'tocar'); Start-Sleep -Milliseconds 2600; Ok 'toca passando pela emenda' ((El 'tocar').Current.Name -eq 'Pausar') (Txt 'agora'); Clica (El 'tocar')
 Marca '2-6'; Clica (El 'corteManter'); Start-Sleep -Milliseconds 600; Ok 'fica so com o pedaco' ((Txt 'fim') -match '0:04') "$(Txt 'fim') | $(Linha)"
 Clica (El 'recadoBotao'); Start-Sleep -Milliseconds 500; Ok 'desfazer volta um passo' ((Txt 'fim') -match '0:16' -and (Linha) -match ' c:240000-408000 v2$') (Linha)
 Escolhe 'Outra'; Start-Sleep -Milliseconds 700; Ok 'trocar de gravacao fecha o corte' (-not (El 'corteTirar') -and (Txt 'fim') -match '0:08'); Escolhe 'Longa'; Start-Sleep -Milliseconds 700
} finally { Fim }
try { Subir; Escolhe 'Longa'; Start-Sleep -Milliseconds 900; Ok 'lembra o corte ao reabrir' ((Txt 'fim') -match '0:16') (Txt 'fim'); Clica (El 'cortar'); Start-Sleep -Milliseconds 300; Clica (El 'corteVoltar'); Start-Sleep -Milliseconds 500; Ok 'volta ao original' ((Txt 'fim') -match '0:20' -and (Linha) -eq '100 100 25 0 v2' -and (Txt 'salvarTexto') -eq $em) "$(Txt 'fim') | $(Linha) | $(Txt 'salvarTexto')" } finally { Fim }
Ok 'arquivos da gravacao intactos' (((Get-FileHash "$kar\Longa\voz.wav","$kar\Longa\musica.wav").Hash -join ' ') -eq $antes)
if(Test-Path "$run\erro-janela.txt"){ 'FALHOU  erro'; Get-Content "$run\erro-janela.txt" }
