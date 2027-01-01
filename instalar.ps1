# Cria os atalhos do Karaoke: iniciar com o Windows e area de trabalho. Rode na pasta onde o EscutarMic.exe vai ficar.
param([string]$Inicio=[Environment]::GetFolderPath('Startup'),[string]$Mesa=[Environment]::GetFolderPath('Desktop'),[switch]$NaoAbrir)
$exe=Join-Path $PSScriptRoot 'EscutarMic.exe'
if(-not (Test-Path $exe)){ 'Nao achei o EscutarMic.exe nesta pasta.'; exit 1 }
$shell=New-Object -ComObject WScript.Shell
foreach($a in @(@((Join-Path $Inicio 'Escutar Mic.lnk'),'--fundo'),@((Join-Path $Mesa 'Gravar Karaoke.lnk'),'--janela'))){
  $s=$shell.CreateShortcut($a[0]); $s.TargetPath=$exe; $s.Arguments=$a[1]; $s.WorkingDirectory=$PSScriptRoot; $s.Save()
}
if(-not $NaoAbrir){ explorer.exe (Join-Path $Inicio 'Escutar Mic.lnk'); Start-Sleep 2; explorer.exe (Join-Path $Mesa 'Gravar Karaoke.lnk') }
'Atalhos criados.'