param([string]$nome='a')
$n=$PSScriptRoot; $dir="$env:USERPROFILE\Documents\Escutar Mic"; $fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$run="$n\r-$nome-"+(Get-Date -Format HHmmss); $kar="$run\kar"; New-Item -ItemType Directory -Force $kar | Out-Null; Copy-Item "$n\..\pacote\EscutarMic.exe" "$run\Teste.exe"
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.IO; using System.Drawing; using System.Runtime.InteropServices;
public static class F {
 public static void Wav(string f,int ch,double amp,double dur,int tipo){ int n=(int)(48000*dur); var r=new Random(7+ch); double e=0,alvo=0; using(var w=new BinaryWriter(new BufferedStream(File.Create(f),1<<18))){ w.Write(0x46464952);w.Write(36+n*ch*2);w.Write(0x45564157);w.Write(0x20746D66);w.Write(16);w.Write((short)1);w.Write((short)ch);w.Write(48000);w.Write(48000*ch*2);w.Write((short)(ch*2));w.Write((short)16);w.Write(0x61746164);w.Write(n*ch*2);
  for(int i=0;i<n;i++){ double t=i/48000.0; if(i%2400==0){ if(tipo==0){ double fr=t%6.5; alvo=(t<3||fr>4.6)?0.01:(0.35+0.65*r.NextDouble())*(0.6+0.4*Math.Sin(t*0.4)); } else { double b=t%0.5; alvo=(0.45+0.25*Math.Sin(t*0.15)+0.3*r.NextDouble())*(b<0.12?1:0.7); } } e+=(alvo-e)*0.002; short v=(short)(32767*amp*e*Math.Sin(2*Math.PI*(tipo==0?300:180)*t)); for(int c=0;c<ch;c++) w.Write(v);} } }
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,IntPtr l); public static int Onde(IntPtr h,int x,int y){ return (int)SendMessage(h,0x84,IntPtr.Zero,(IntPtr)((y<<16)|(x&0xFFFF))); } public struct R{public int l,t,r,b;} [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out R r); [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint f); [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c); [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int a,uint f); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 public static void Foto(IntPtr h,string f){ R r; GetWindowRect(h,out r); using(var b=new Bitmap(r.r-r.l,r.b-r.t)){ using(var g=Graphics.FromImage(b)){ var dc=g.GetHdc(); PrintWindow(h,dc,2); g.ReleaseHdc(dc);} b.Save(f);} }
}
'@
[void][F]::SetProcessDpiAwarenessContext([IntPtr](-4))
function Nova($pasta,$amp,$seg){ $d="$kar\$pasta"; New-Item -ItemType Directory $d | Out-Null; [F]::Wav("$d\voz.wav",1,$amp,$seg,0); [F]::Wav("$d\musica.wav",2,$amp,$seg,1) }
function Subir($extra=@{}){ $env:KARAOKE_PASTA=$kar; foreach($k in $extra.Keys){ [Environment]::SetEnvironmentVariable($k,$extra[$k]) }; $script:p=Start-Process "$run\Teste.exe" '--fundo' -PassThru; Start-Sleep -Milliseconds 700; & "$run\Teste.exe" | Out-Null; Remove-Item Env:KARAOKE_PASTA; foreach($k in $extra.Keys){ [Environment]::SetEnvironmentVariable($k,$null) }
 for($i=0;$i -lt 40;$i++){ Start-Sleep -Milliseconds 200; $c=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty,$p.Id); $script:w=[Windows.Automation.AutomationElement]::RootElement.FindFirst('Children',$c); if($w){break} }
 if(-not $w){ "SEM JANELA"; Get-Content "$run\erro-janela.txt" -ErrorAction SilentlyContinue; return }; $script:h=[IntPtr]$w.Current.NativeWindowHandle; Start-Sleep -Milliseconds 900 }
function El($id){ $w.FindFirst('Descendants',(New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::AutomationIdProperty,$id))) }
function ElN($nm){ $w.FindFirst('Descendants',(New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty,$nm))) }
function Clica($e){ if(-not $e){ "  (nao achei o botao)"; return }; $pt=$null; if($e.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern,[ref]$pt)){ $pt.Invoke() } elseif($e.TryGetCurrentPattern([Windows.Automation.TogglePattern]::Pattern,[ref]$pt)){ $pt.Toggle() } else { "  (sem clique)" } }
function Valor($id,$v){ (El $id).GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).SetValue($v) }
function Txt($id){ $e=El $id; if($e){$e.Current.Name}else{'(oculto)'} }
function EstadoMp3 { (El 'salvar').Current.ItemStatus }
function Itens { @($w.FindAll('Descendants',(New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::ListItem))) | ForEach-Object {$_.Current.Name}) }
function Escolhe($nm){ $e=$w.FindAll('Descendants',(New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::ListItem))) | Where-Object {$_.Current.Name -eq $nm}; $e.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select() }
function Tam($l,$a){ [void][F]::SetWindowPos($h,[IntPtr]::Zero,-9000,90,$l,$a,0x14); Start-Sleep -Milliseconds 700 }
function Foto($f){ [F]::Foto($h,"$n\$f.png") }
function Fim { if($p -and -not $p.HasExited){ Stop-Process -Id $p.Id -Force; [void]$p.WaitForExit(3000) } }
