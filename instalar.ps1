# Cria o atalho do Karaoke na area de trabalho. Rode na pasta onde o EscutarMic.exe vai ficar.
param([string]$Mesa=[Environment]::GetFolderPath('Desktop'))
$exe=Join-Path $PSScriptRoot 'EscutarMic.exe'
if(-not (Test-Path $exe)){ 'Nao achei o EscutarMic.exe nesta pasta.'; exit 1 }
$s=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $Mesa 'Gravar Karaoke.lnk'))
$s.TargetPath=$exe; $s.Arguments='--janela'; $s.WorkingDirectory=$PSScriptRoot; $s.Save()
'Atalho criado na area de trabalho.'