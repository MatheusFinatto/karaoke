# A camera de mentira fica clara nos segundos pares do relogio do PC: da para saber se cada imagem esta na hora certa
if([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'MTA'){ powershell.exe -NoProfile -MTA -ExecutionPolicy Bypass -File $PSCommandPath; exit } # como as linhas de trabalho do app
$n=$PSScriptRoot; $run="$n\r-video-arquivo-"+(Get-Date -Format HHmmss); New-Item -ItemType Directory $run | Out-Null; Copy-Item "$n\..\pacote\EscutarMic.exe" "$run\Teste.exe"
function Ok($n2,$c,$x=''){ "$(if($c){'PASSOU'}else{'FALHOU'})  $n2  $x" }
$env:KARAOKE_PASTA=$run; $env:KARAOKE_CAMERA='falsa'; $fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $wm="$env:WINDIR\System32\WinMetadata"
$ErrorActionPreference='Stop'; [IO.File]::WriteAllText("$run\V.cs",@'
using System; using System.IO; using System.Threading; using Windows.Foundation; using Windows.Storage; using Windows.Media.Editing;
public static class V {
 static T E<T>(IAsyncOperation<T> o){ while(o.Status==AsyncStatus.Started)Thread.Sleep(2); if(o.Status!=AsyncStatus.Completed) throw o.ErrorCode; return o.GetResults(); }
 public static double Agora(){ return (double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency; }
 public static void Wav(string f,double dur,double clique){ int n=(int)(48000*dur); using(var w=new BinaryWriter(File.Create(f))){ w.Write(0x46464952);w.Write(36+n*4);w.Write(0x45564157);w.Write(0x20746D66);w.Write(16);w.Write((short)1);w.Write((short)2);w.Write(48000);w.Write(192000);w.Write((short)4);w.Write((short)16);w.Write(0x61746164);w.Write(n*4); for(int i=0;i<n;i++){ double t=i/48000.0-clique; short v=(short)(t>=0&&t<0.2?12000*Math.Sin(t*2*Math.PI*1000):0); w.Write(v);w.Write(v);} } }
 public static double Clique(string mp4,string wav){ var de=E(StorageFile.GetFileFromPathAsync(mp4)); File.WriteAllBytes(wav,new byte[0]); var p=E(new Windows.Media.Transcoding.MediaTranscoder().PrepareFileTranscodeAsync(de,E(StorageFile.GetFileFromPathAsync(wav)),Windows.Media.MediaProperties.MediaEncodingProfile.CreateWav(Windows.Media.MediaProperties.AudioEncodingQuality.High))); var o=p.TranscodeAsync(); while(o.Status==AsyncStatus.Started)Thread.Sleep(5); var b=File.ReadAllBytes(wav); int taxa=0,q=4,d=12; while(BitConverter.ToInt32(b,d)!=0x61746164){ if(BitConverter.ToInt32(b,d)==0x20746D66){ taxa=BitConverter.ToInt32(b,d+12); q=BitConverter.ToInt16(b,d+20); } d+=8+BitConverter.ToInt32(b,d+4); } d+=8; for(int i=d;i+1<b.Length;i+=q) if(Math.Abs((int)BitConverter.ToInt16(b,i))>2000) return (double)(i-d)/q/taxa; return -1; }
 static int Luz(MediaComposition c,double t){ using(var s=E(c.GetThumbnailAsync(TimeSpan.FromSeconds(t),160,90,VideoFramePrecision.NearestFrame))) { var b=new Windows.Storage.Streams.Buffer((uint)s.Size); var r=s.ReadAsync(b,(uint)s.Size,Windows.Storage.Streams.InputStreamOptions.None); while(r.Status==AsyncStatus.Started)Thread.Sleep(2); var x=Windows.Storage.Streams.DataReader.FromBuffer(r.GetResults()); var a=new byte[x.UnconsumedBufferLength]; x.ReadBytes(a); using(var i=new System.Drawing.Bitmap(new MemoryStream(a))) return i.GetPixel(80,10).R; } }
 // Instante (s) em que a luz muda perto de "perto"; 99 = nao mudou
 public static string Medir(string mp4,double perto){ var k=E(MediaClip.CreateFromFileAsync(E(StorageFile.GetFileFromPathAsync(mp4)))); var c=new MediaComposition(); c.Clips.Add(k); double a=perto-0.3,b=perto+0.3; bool la=Luz(c,a)>128; if((Luz(c,b)>128)==la) return "99 "+k.OriginalDuration.TotalSeconds.ToString("F2"); while(b-a>0.008){ double m=(a+b)/2; if((Luz(c,m)>128)==la)a=m; else b=m; } return ((a+b)/2).ToString("F3")+" "+k.OriginalDuration.TotalSeconds.ToString("F2"); }
}
'@)
& "$fw\csc.exe" /nologo /target:library "/out:$run\V.dll" "/r:$fw\System.Drawing.dll" "/r:$fw\System.Runtime.dll" "/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll" "/r:$wm\Windows.Foundation.winmd" "/r:$wm\Windows.Media.winmd" "/r:$wm\Windows.Storage.winmd" "/r:$wm\Windows.Graphics.winmd" "$run\V.cs"
[void][Reflection.Assembly]::LoadFile("$run\V.dll"); [void][Reflection.Assembly]::LoadFile("$run\Teste.exe")
$ci=[Globalization.CultureInfo]::InvariantCulture; [Threading.Thread]::CurrentThread.CurrentCulture=$ci
[Camera]::Ligar(); Ok 'camera abre' ([Camera]::Pronta()) "$([Camera]::Falha)"
$d="$run\g"; New-Item -ItemType Directory $d | Out-Null; $t0=[V]::Agora(); [Camera]::Filmar($d,$t0); Start-Sleep -Milliseconds 6000; $dur=[V]::Agora()-$t0
$m0=(Get-Process -Id $PID).PrivateMemorySize64/1MB; $ok=[Camera]::PararFilme($dur+1.2); [Camera]::Desligar(); Ok 'fecha o video' ($ok -and (Test-Path "$d\video.mp4")) "$([Camera]::Resumo), memoria $([int]$m0) MB"
$muda=[math]::Ceiling($t0)-$t0+2; $r=[V]::Medir("$d\video.mp4",$muda).Split(' '); Ok 'imagem na hora certa' ([math]::Abs([double]$r[0]-$muda) -lt 0.06) "esperado $($muda.ToString('F3')), achou $($r[0])"
Ok 'video do tamanho do som' ([math]::Abs([double]$r[1]-$dur-1.2) -lt 0.15) "som $(($dur+1.2).ToString('F2'))s, video $($r[1])s"
[V]::Wav("$d\som.wav",$dur+1.2,$muda)
foreach($a in 0,-300,200){ $s=[Diagnostics.Stopwatch]::StartNew(); [Camera]::Juntar("$d\video.mp4","$d\som.wav","$d\final$a.mp4",$a,$null); $seg=$s.Elapsed.TotalSeconds
 $ev=$muda+[math]::Min(0,$a)/1000; $es=$muda-[math]::Max(0,$a)/1000; $r=[V]::Medir("$d\final$a.mp4",$ev).Split(' '); $c=[V]::Clique("$d\final$a.mp4","$d\c.wav")
 Ok "som e imagem juntos, atraso $a" ([math]::Abs([double]$r[0]-$ev) -lt 0.06 -and [math]::Abs($c-$es) -lt 0.05) "imagem $($r[0]) de $($ev.ToString('F3')), som $($c.ToString('F3')) de $($es.ToString('F3')), $($r[1])s, feito em $($seg.ToString('F1'))s" }
# tira 1 s antes da mudanca de luz e tudo 1 s depois dela: a mudanca tem de cair 1 s mais cedo, na imagem e no som
$q=48000; $c=New-Object Cortes([int](($dur)*$q)),$null; $c=$c.Tirar([int](($muda-1.5)*$q),[int](($muda-0.5)*$q)).Tirar([int]($muda*$q),$c.Dur); $ev=$muda-1; [V]::Wav("$d\corte.wav",$c.Dur/$q+1.2,$ev)
[Camera]::Juntar("$d\video.mp4","$d\corte.wav","$d\corte.mp4",0,$null,$c); $r=[V]::Medir("$d\corte.mp4",$ev).Split(' '); $k=[V]::Clique("$d\corte.mp4","$d\c.wav")
Ok 'video cortado junto com o som' ([math]::Abs([double]$r[0]-$ev) -lt 0.07 -and [math]::Abs($k-$ev) -lt 0.05 -and [math]::Abs([double]$r[1]-$c.Dur/$q-1.2) -lt 0.15) "imagem $($r[0]), som $($k.ToString('F3')) de $($ev.ToString('F3')), $($r[1])s de $(($c.Dur/$q+1.2).ToString('F2'))s"
