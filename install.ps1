# Archives the current installation, then copies bin. The previous version is kept, and nothing happens while the app is open.
# The application starts it with -After (process to wait for), -Note (file that receives the result) and -Open.
param([string]$App=(Join-Path (Split-Path $PSScriptRoot) 'App'),[string]$Archives=(Join-Path (Split-Path $PSScriptRoot) 'Anciennes-versions'),[int]$After,[string]$Note,[switch]$Open)
$ErrorActionPreference='Stop'
# In a downloaded release the files are beside this script.
$bin=Join-Path $PSScriptRoot 'bin';if(!(Test-Path $bin)){$bin=$PSScriptRoot}
$files='AtelierAI.exe','AtelierOutils.exe','AtelierMoteur.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','LICENSE.txt','LICENSE-fit.txt','atelier.ico','index.html','paths.js','memory.js','ui.js','workspace.js','workspace.css','studio.js','studio.css','services.js','services.css','decisions.js','attente.js','missions.js','notices.js','vue.js','vue.css','echanges.js','fiches.js','ensemble.js','voix.js','dictee.js','dessin.js','lib'
function Test-Running{[bool](Get-Process AtelierAI,AtelierOutils,AtelierMoteur -ErrorAction SilentlyContinue | Where-Object {$_.Path -and $_.Path.StartsWith("$App\",[StringComparison]::OrdinalIgnoreCase)})}
# A program that has just closed may still hold the folder for a moment.
function Move-Folder($from,$to){
 for($i=0;;$i++){
  try{[IO.Directory]::Move($from,$to);return}catch{if($i -ge 40){throw "Dossier protégé ou utilisé par un autre programme : $from"};Start-Sleep -Milliseconds 500}
 }
}
function Install-Build{
 foreach($f in $files){if(!(Test-Path (Join-Path $bin $f))){throw "Fichier absent, lancer build.ps1 : $f"}}
 if($After){
  Wait-Process -Id $After -Timeout 60 -ErrorAction SilentlyContinue
  for($i=0;$i -lt 60 -and (Test-Running);$i++){Start-Sleep -Milliseconds 500}
 }
 if(Test-Running){throw 'Atelier AI est ouvert. Ferme-le, puis relance install.ps1.'}
 $version=(Get-Item (Join-Path $bin 'AtelierAI.exe')).VersionInfo.FileVersion
 $next="$App-nouvelle-"+[guid]::NewGuid().ToString('N').Substring(0,8)
 New-Item -ItemType Directory $next | Out-Null
 $old=''
 try{
  foreach($f in $files){Copy-Item (Join-Path $bin $f) $next -Recurse}
  Copy-Item (Join-Path $PSScriptRoot 'README.md'),(Join-Path $PSScriptRoot 'LICENSE') $next
  if(Test-Path $App){
   New-Item -ItemType Directory -Force $Archives | Out-Null
   $old=Join-Path $Archives ("App-avant-$version-"+(Get-Date -Format 'yyyyMMdd-HHmmss'))
   Move-Folder $App $old
   Write-Output "Version précédente : $old"
  }
  Move-Folder $next $App
 }catch{
  if($old -and (Test-Path $old) -and !(Test-Path $App)){Move-Folder $old $App}
  if(Test-Path $next){Remove-Item $next -Recurse -Force -ErrorAction SilentlyContinue}
  throw
 }
 Write-Output "Installée : $App\AtelierAI.exe"
}
try{
 $said=@(Install-Build)
 $said
 if($Note){[IO.File]::WriteAllText($Note,"OK`n"+($said -join "`n"))}
}catch{
 if($Note){[IO.File]::WriteAllText($Note,"ECHEC`n"+$_.Exception.Message)}
 throw
}finally{
 if($Open -and (Test-Path "$App\AtelierAI.exe")){Start-Process "$App\AtelierAI.exe" -WorkingDirectory $App}
}
