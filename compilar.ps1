# Compila o app com o compilador que ja vem no Windows e monta pacote\
param([string[]]$Extra=@(),[string]$Saida="$PSScriptRoot\pacote")
$src="$PSScriptRoot\src"; $out=$Saida; New-Item -ItemType Directory -Force $out | Out-Null
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $w="$fw\WPF"; $wm="$env:WINDIR\System32\WinMetadata"
& "$fw\csc.exe" /nologo /optimize+ /platform:x64 /target:winexe "/win32icon:$src\karaoke.ico" "/win32manifest:$src\app.manifest" `
  "/resource:$src\karaoke.ico,karaoke.ico" "/resource:$src\tela.xaml,tela.xaml" "/out:$out\EscutarMic.exe" `
  "/r:$w\PresentationCore.dll" "/r:$w\PresentationFramework.dll" "/r:$w\WindowsBase.dll" "/r:$w\UIAutomationProvider.dll" "/r:$w\UIAutomationTypes.dll" `
  "/r:$fw\System.Xaml.dll" "/r:$fw\Microsoft.VisualBasic.dll" "/r:$fw\System.Runtime.dll" "/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll" `
  "/r:$fw\System.Runtime.WindowsRuntime.dll" "/r:$wm\Windows.Foundation.winmd" "/r:$wm\Windows.Media.winmd" "/r:$wm\Windows.Storage.winmd" "/r:$wm\Windows.Graphics.winmd" "/r:$wm\Windows.Devices.winmd" "$src\EscutarMic.cs" "$src\Janela.cs" "$src\Camera.cs" "$src\Limpador.cs" "$src\Cortes.cs" "$src\Imagem.cs" $Extra
if($LASTEXITCODE){ 'nao compilou'; exit 1 }
if(-not $Extra){
  $i="$PSScriptRoot\instalador"
  & "$fw\csc.exe" /nologo /optimize+ /target:winexe "/win32icon:$src\karaoke.ico" "/win32manifest:$src\app.manifest" "/resource:$out\EscutarMic.exe,Karaoke.exe" "/resource:$src\karaoke.ico,karaoke.ico" "/resource:$i\instalador.xaml,instalador.xaml" `
    "/out:$out\Instalar-Karaoke.exe" "/r:$w\PresentationCore.dll" "/r:$w\PresentationFramework.dll" "/r:$w\WindowsBase.dll" "/r:$fw\System.Xaml.dll" "$i\Instalador.cs"
  if($LASTEXITCODE){ 'instalador nao compilou'; exit 1 }
}
"pronto: $out"