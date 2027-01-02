# Mede a forca dos efeitos, a limpeza de ruido e os picos da onda numa gravacao falsa. Com um caminho, so mede a velocidade naquela gravacao (leitura)
param([string]$pasta='')
$ErrorActionPreference='Stop'; $n=$PSScriptRoot; $run="$n\r-efeitos-"+(Get-Date -Format HHmmss)+"-$PID"; New-Item -ItemType Directory "$run\g" | Out-Null; Copy-Item "$n\..\pacote\EscutarMic.exe" "$run\Teste.exe"; $fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
[IO.File]::WriteAllText("$run\E.cs",@'
using System; using System.IO; using System.Linq;
public static class E {
 const int S=48000; static void Ok(string n,bool c,string x){ Console.WriteLine((c?"PASSOU":"FALHOU")+"  "+n+"  "+x); }
 static void Wav(string f,int ch,Func<int,double> g,int n){ using(var w=new BinaryWriter(new BufferedStream(File.Create(f)))){ w.Write(0x46464952);w.Write(36+n*ch*2);w.Write(0x45564157);w.Write(0x20746D66);w.Write(16);w.Write((short)1);w.Write((short)ch);w.Write(S);w.Write(S*ch*2);w.Write((short)(ch*2));w.Write((short)16);w.Write(0x61746164);w.Write(n*ch*2); for(int i=0;i<n;i++){ short v=(short)Math.Max(-32768,Math.Min(32767,g(i)*32767)); for(int c=0;c<ch;c++) w.Write(v);} } }
 // canta 1,6 s e para 0,9 s, com chiado o tempo todo
 static double Voz(int i,Random r){ double t=i/(double)S,f=t%2.5,a=f<1.6?Math.Min(1,Math.Min(f,1.6-f)*25)*(0.35+0.65*((int)(t/2.5)%2)):0,s=0; for(int h=1;h<25;h++) s+=Math.Sin(2*Math.PI*(180+40*((int)(t/2.5)%3))*h*t)/h; return s*a*0.06+(r.NextDouble()*2-1)*0.004; }
 static double Db(double x){ return 20*Math.Log10(Math.Max(1e-9,x)); }
 static float[] Som(string p,int[] e,double eco){ var x=new Mistura(p){Voz=1,Musica=0,Eco=(float)eco,Efeitos=e}; x.Preparar(0,-1,e[Estudio.RUIDO]); var r=new float[x.Total*2]; var s=new short[9600]; int n,j=0; while((n=x.Gerar(s,4800))>0) for(int i=0;i<n*2;i++) r[j++]=s[i]/32768f; return r; }
 static double Rms(float[] x,Func<double,bool> q,bool agudo){ double a=0,ant=0,y=0; int n=0; for(int i=0;i<x.Length/2;i++){ double v=x[i*2]; if(agudo){ y=0.5*(y+v-ant); ant=v; v=y; } if(!q(i/(double)S)) continue; a+=v*v; n++; } return Db(Math.Sqrt(a/Math.Max(1,n))); }
 static int[] So(int k,int v){ var e=(int[])Estudio.Padrao.Clone(); e[k]=v; return e; }
 public static void Tempo(string p){ var w=System.Diagnostics.Stopwatch.StartNew(); var x=new Mistura(p){Voz=1,Musica=1,Eco=0.3f,Efeitos=Estudio.Sugestao}; long a=w.ElapsedMilliseconds; w.Restart(); x.Preparar(0,-1,50); long b=w.ElapsedMilliseconds; w.Restart(); float[] v,m; x.Medir(out v,out m); Console.WriteLine("  "+x.Total/S+"s de gravacao: abre "+a+" ms, limpa "+b+" ms, barras "+w.ElapsedMilliseconds+" ms"); }
 public static void Tudo(string p){ var r=new Random(1); Wav(p+"\\voz.wav",1,i=>Voz(i,r),S*25); Wav(p+"\\musica.wav",2,i=>0.1*Math.Sin(2*Math.PI*220*i/S)*(0.6+0.4*Math.Sin(i*3.0/S)),S*25);
  Func<double,bool> canta=t=>t<24&&t%2.5>0.2&&t%2.5<1.4, pausa=t=>t<24&&t%2.5>2.1&&t%2.5<2.4, forte=t=>canta(t)&&(int)(t/2.5)%2==1, fraco=t=>canta(t)&&(int)(t/2.5)%2==0;
  var b=Som(p,Estudio.Padrao,0); var c=Som(p,So(Estudio.BRILHO,100),0); double d5=Rms(Som(p,So(Estudio.BRILHO,50),0),canta,true)-Rms(b,canta,true),d=Rms(c,canta,true)-Rms(b,canta,true); Ok("brilho",d>10&&d5>1&&d5<d/2,"agudos +"+d5.ToString("F0")+" dB em 50%, +"+d.ToString("F0")+" dB em 100%");
  c=Som(p,So(Estudio.COMP,100),0); double a0=Rms(b,forte,false)-Rms(b,fraco,false),a1=Rms(c,forte,false)-Rms(c,fraco,false); Ok("compressor aproxima forte e fraco",a1<a0*0.4,a0.ToString("F1")+" -> "+a1.ToString("F1")+" dB");
  double com=0,resto=0; for(int i=0;i<c.Length/2;i++){ double f=i/(double)S%2.5; if(i<S*24){ double z=Math.Abs(c[i*2]); if(f<0.08) com=Math.Max(com,z); else if(f>0.4&&f<1.4) resto=Math.Max(resto,z); } } Ok("compressor no maximo nao estala no comeco",com<resto*1.5,"comeco "+com.ToString("F2")+", resto "+resto.ToString("F2"));
  foreach(int f in new[]{30,100}){ c=Som(p,So(Estudio.RUIDO,f),0); double q=Rms(c,pausa,false)-Rms(b,pausa,false),v=Rms(c,canta,false)-Rms(b,canta,false); Ok("limpar ruido "+f+"%",q<(f==30?-12:-30)&&Math.Abs(v)<1,"pausa "+q.ToString("F0")+" dB, voz "+v.ToString("F1")+" dB"); }
  b=Som(p,So(Estudio.RUIDO,100),0); c=Som(p,So(Estudio.RUIDO,100),1); Ok("eco enche as pausas",Rms(c,pausa,false)-Rms(b,pausa,false)>20,"+"+(Rms(c,pausa,false)-Rms(b,pausa,false)).ToString("F0")+" dB");
  c=Som(p,new[]{100,100,100,100,100,100,100,100},1); Ok("tudo em 100% nao estoura nem some",c.All(z=>!float.IsNaN(z)&&Math.Abs(z)<=1)&&Rms(c,canta,false)>-30,"pico "+c.Max().ToString("F2")+", media "+Rms(c,canta,false).ToString("F0")+" dB");
  // cada valor antigo tem de soar igual na escala nova
  double pior=0; for(int k=0;k<8;k++) if(k!=Estudio.RUIDO&&k!=Estudio.ECO) for(int v=0;v<=100;v+=5) pior=Math.Max(pior,Math.Abs(Estudio.Forca(k,Estudio.Converter(k,v)/100.0)-v/100.0)); for(int v=0;v<=100;v+=5) pior=Math.Max(pior,Math.Abs(Estudio.Molhado(Estudio.ConverterEco(v)/100.0)-0.9*v/100)); Ok("valores antigos soam igual",pior<0.04&&Estudio.Converter(Estudio.ECO,50)==50&&Estudio.Converter(Estudio.BRILHO,0)==0,"maior diferenca "+(pior*100).ToString("F1")+"%, brilho 100 antigo = "+Estudio.Converter(Estudio.BRILHO,100)+" novo");
  // barras
  var x=new Mistura(p){Voz=1,Musica=1,Eco=0,Efeitos=Estudio.Padrao}; x.Preparar(0,-1,0); float[] vo,mu; x.Medir(out vo,out mu); double e1=0; for(int i=0;i<vo.Length;i++) e1=Math.Max(e1,Math.Abs(vo[i]-x.PicosVoz[i])); for(int i=0;i<mu.Length;i++) e1=Math.Max(e1,Math.Abs(mu[i]-x.PicosMusica[i])); Ok("barras sem efeito = som original",e1<0.06,"maior diferenca "+e1.ToString("F3"));
  Func<float[],double> pa=z=>{ double s=0; int n=0; for(int i=0;i<z.Length;i++) if(pausa(i/20.0)){s+=z[i];n++;} return s/n; }; double p0=pa(vo); x.Efeitos=So(Estudio.RUIDO,100); x.Preparar(0,-1,100); float[] v2,m2; x.Medir(out v2,out m2); double p1=pa(v2); x.Efeitos=So(Estudio.ESPACO,100); x.Preparar(0,-1,0); x.Medir(out v2,out m2); double mc=0,mp=0; int nc=0,np=0; for(int i=0;i<m2.Length;i++){ if(canta(i/20.0)){mc+=m2[i]/mu[i];nc++;} if(pausa(i/20.0)){mp+=m2[i]/mu[i];np++;} } Ok("barras acompanham",p1<p0*0.3&&mc/nc<0.4&&mp/np>mc/nc*1.5,"limpar: pausa "+p0.ToString("F3")+" -> "+p1.ToString("F3")+" | abrir espaco: musica cantando "+(mc/nc).ToString("F2")+", parado "+(mp/np).ToString("F2"));
 } }
'@)
& "$fw\csc.exe" /nologo /target:library "/out:$run\E.dll" "/r:$run\Teste.exe" "$run\E.cs"; if($LASTEXITCODE){ 'FALHOU  nao compilou'; exit 1 }
[void][Reflection.Assembly]::LoadFrom("$run\Teste.exe"); [void][Reflection.Assembly]::LoadFrom("$run\E.dll")
if($pasta){ [E]::Tempo($pasta) } else { [E]::Tudo("$run\g") }
