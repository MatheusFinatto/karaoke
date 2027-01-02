param([string]$quais)
$n=$PSScriptRoot
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Mesa {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct SI { public int cb; public string r1,desk,title; public int x,y,w,h,cx,cy,fill,flags; public short show,r2; public IntPtr r3,i,o,e; }
 [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p,t; public int pid,tid; }
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateDesktop(string n,IntPtr a,IntPtr b,int f,uint acesso,IntPtr s);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string a,System.Text.StringBuilder c,IntPtr x,IntPtr y,bool h,uint f,IntPtr e,string d,ref SI s,out PI p);
 public static int Rodar(string mesa,string cmd){ IntPtr d=CreateDesktop(mesa,IntPtr.Zero,IntPtr.Zero,0,0x10000000,IntPtr.Zero); if(d==IntPtr.Zero) throw new Exception("mesa "+Marshal.GetLastWin32Error()); var s=new SI(); s.cb=Marshal.SizeOf(typeof(SI)); s.desk=mesa; PI p; if(!CreateProcess(null,new System.Text.StringBuilder(cmd),IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,null,ref s,out p)) throw new Exception("processo "+Marshal.GetLastWin32Error()); return p.pid; }
}
'@
$sw=[Diagnostics.Stopwatch]::StartNew(); $ps=@()
foreach($f in $quais.Split(',')){ $s="$n\saida-$f.txt"; Set-Content $s ''; $id=[Mesa]::Rodar("Karaoke-$f","cmd.exe /c `"powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$n\$f.ps1`" > `"$s`" 2>&1`""); $ps+=Get-Process -Id $id -ErrorAction SilentlyContinue }
$ps | ForEach-Object { [void]$_.WaitForExit([math]::Max(1,75000-$sw.ElapsedMilliseconds)) }
foreach($f in $quais.Split(',')){ "========== $f"; Get-Content "$n\saida-$f.txt" -Encoding Oem -TotalCount 60; if(Select-String -Path "$n\saida-$f.txt" -Pattern 'FullyQualifiedErrorId' -Quiet){ "FALHOU  $f teve erro de script" } }; "tempo $([int]$sw.Elapsed.TotalSeconds)s"
