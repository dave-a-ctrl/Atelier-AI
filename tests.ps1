param([switch]$Codex,[string]$Ssh2)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
foreach($file in Get-ChildItem web\*.js){
 node --check $file.FullName
 if($LASTEXITCODE){throw $file.Name}
}
$csc="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs='/r:System.Web.Extensions.dll','/r:bin/Microsoft.Web.WebView2.Core.dll','/r:bin/Microsoft.Web.WebView2.WinForms.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll'
foreach($name in 'TestStudio','TestServices'){
 & $csc /nologo /codepage:65001 /target:exe /main:$name /platform:x64 /out:bin/$name.exe $refs "tests\$name.cs" 'src\*.cs'
 if($LASTEXITCODE){throw "Compilation $name"}
}
$server=$null;$env:ATELIER_TEST_SFTP=''
if($Ssh2){
 $sftp=Join-Path $env:TEMP ('atelier-sftp-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory "$sftp\racine" | Out-Null
 $server=Start-Process node -ArgumentList ('tests/test-sftp.js "{0}" "{1}\racine" "{1}\info"' -f $Ssh2,$sftp) -PassThru -WindowStyle Hidden
 for($i=0;$i -lt 50 -and !(Test-Path "$sftp\info");$i++){Start-Sleep -Milliseconds 200}
 $env:ATELIER_TEST_SFTP=(Get-Content "$sftp\info" -Raw)+"|$sftp\racine|$sftp\info.log"
}
$paquet=Join-Path $env:TEMP ('atelier-zip-'+[guid]::NewGuid().ToString('N'))
$env:ATELIER_TEST_PAQUET=@(.\package.ps1 -Out $paquet)[0]
# Each group has its own folder, port and processes: they run together, and every one is read at the end.
$groups=@(@{name='natif';exe='TestStudio';args=' '},@{name='moteur';exe='TestStudio';args='moteur'})
foreach($g in 'donnees','google','depot','apercu','maj','site'){$groups+=@{name=$g;exe='TestServices';args=$g}}
try{
 foreach($g in $groups){
  $g.out=[IO.Path]::GetTempFileName();$g.err=[IO.Path]::GetTempFileName()
  $g.process=Start-Process ".\bin\$($g.exe).exe" -ArgumentList $g.args -PassThru -WindowStyle Hidden -RedirectStandardOutput $g.out -RedirectStandardError $g.err
  $null=$g.process.Handle
 }
 # The installer, on a copy of the files and with a harmless program in place of the application.
 $maj=Join-Path $env:TEMP ('atelier-maj-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory "$maj\Source\bin","$maj\App" | Out-Null
 Copy-Item install.ps1,README.md,LICENSE "$maj\Source"
 Get-ChildItem web\*,bin\*.dll,bin\LICENSE*,bin\AtelierOutils.exe,bin\AtelierMoteur.exe | Copy-Item -Destination "$maj\Source\bin" -Recurse
 Copy-Item bin\lib "$maj\Source\bin" -Recurse
 Set-Content "$maj\App\ancienne.txt" 'x'
 Set-Content "$maj\faux.cs" '[assembly:System.Reflection.AssemblyFileVersion("7.8.9")]class F{static void Main(){System.IO.File.WriteAllText(System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory,"ouverte.txt"),"x");}}'
 & $csc /nologo /target:winexe "/out:$maj\Source\bin\AtelierAI.exe" "$maj\faux.cs"
 # This one still works in the old folder for a while.
 $busy=Start-Process cmd.exe -ArgumentList '/d /c ping -n 4 127.0.0.1 >nul' -WorkingDirectory "$maj\App" -PassThru -WindowStyle Hidden
 $setup=Start-Process powershell.exe -ArgumentList ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}\Source\install.ps1" -App "{0}\App" -After {1} -Note "{0}\note.txt" -Open' -f $maj,$busy.Id) -PassThru -WindowStyle Hidden
 # Meanwhile, in this window: the interface tests share one profile, so they stay one after the other.
node tests/test-memory.js
if($LASTEXITCODE){throw 'mémoire'}
node tests/test-paths.js
if($LASTEXITCODE){throw 'xterm links'}
Add-Type -Path .\src\Handoff.cs,.\src\Relocation.cs,.\src\Windows.cs
$fixture=Join-Path $env:TEMP ('atelier-test-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path "$fixture\Images" | Out-Null
Set-Content "$fixture\scene.blend" -Value 'test'
@'
ATELIER-V1
PERMANENT: Durable
ETAT: Prêt
SUITE: Vérifier
RENDUS: Images
RENDUS: \\test\invalid
LIEN: Scène | scene.blend
LIEN: Interdit | \\invalid\share
LIEN: Absent | missing.txt
FIN-ATELIER
Ne jamais inclure dans la reprise courte.
'@ | Set-Content "$fixture\report.md" -Encoding utf8
$h=[Handoff]::Read($fixture,"$fixture\report.md")
if(!$h.structured -or $h.memo -ne 'Prêt' -or $h.links.Count -ne 1 -or $h.renders.Count -ne 1){throw 'Fiche invalide'}
@'
## Objectif
Produire une image.
## État
En cours.
## Fichiers
Scene : `scene.blend`
## Prochaine étape
Tester.
'@ | Set-Content "$fixture\legacy.md" -Encoding utf8
$h=[Handoff]::Read($fixture,"$fixture\legacy.md")
if($h.structured -or $h.memo -ne 'En cours.' -or $h.next -ne 'Tester.' -or $h.links.Count -ne 1){throw 'Ancien rapport'}
# A project moved with its parent folder, a junction left at the old place.
$old="$fixture\Ancien";$new="$fixture\1-Projets\Nouveau"
New-Item -ItemType Directory -Path "$old\UE","$old\Rapports","$fixture\1-Projets","$fixture\Voisin" | Out-Null
Set-Content "$old\UE\a.uproject" -Value 'test'
Move-Item $old $new
New-Item -ItemType Junction -Path $old -Target $new | Out-Null
$new=[Relocation]::Real($new)
$places=[string[]]@("$old\UE")
if([Relocation]::Real("$old\UE") -ne "$new\UE"){throw 'Jonction'}
if([Relocation]::Follow($places,"$new\UE","$old\Rapports") -ne "$new\Rapports"){throw 'Rapports hors du projet'}
Set-Content "$fixture\moved.md" -Value "ATELIER-V1`nETAT: x`nSUITE: y`nLIEN: Unreal | $old\UE\a.uproject`nFIN-ATELIER" -Encoding utf8
$h=[Handoff]::Read("$new\UE","$fixture\moved.md")
if($h.links.Count -ne 1 -or $h.links[0].path -ne "$new\UE\a.uproject"){throw 'Ancien lien du rapport'}
# Delete() removes the junction itself, never its target.
[IO.Directory]::Delete($old)
if(!(Test-Path "$new\UE\a.uproject")){throw 'Cible de la jonction'}
if([Relocation]::Follow($places,"$new\UE","$old\UE\a.uproject") -ne "$new\UE\a.uproject"){throw 'Sans jonction'}
$h=[Handoff]::Read("$new\UE","$fixture\moved.md",$places)
if($h.links.Count -ne 1 -or $h.links[0].path -ne "$new\UE\a.uproject"){throw 'Ancien lien sans jonction'}
foreach($path in "$fixture\Voisin","$old\UE\absent.txt","$old\UE2\a.uproject"){
 if([Relocation]::Follow($places,"$new\UE",$path) -ne $path){throw "Chemin inchange $path"}
}
$root=Join-Path $PSScriptRoot 'src'
foreach($path in 'App.cs','.\App.cs:18:2','./App.cs#L71',"$root\App.cs", "file:///$($root.Replace('\','/'))/App.cs"){
 if([ProjectPath]::Resolve($root,$path,$false) -ne "$root\App.cs"){throw $path}
}
foreach($pair in @('www.atelierexemple.fr/en','https://www.atelierexemple.fr/en'),@('http://localhost:3000/a?b=1','http://localhost:3000/a?b=1')){
 if([WebLink]::Clean($pair[0]) -ne $pair[1]){throw $pair[0]}
}
foreach($url in 'file:///C:/Windows/notepad.exe','javascript:alert(1)','ms-settings:','C:\Windows\notepad.exe','https://exemple.fr@autre.fr','www.'){
 if([WebLink]::Clean($url)){throw "unexpected address $url"}
}
foreach($path in '\\host\share\x','https://example.org','unknown.bin','cmd /c echo test'){
 if([ProjectPath]::Resolve($root,$path,$false)){throw "unexpected target $path"}
}
$flags=@('--test','--test-fin','--test-retour')
if($Codex){$flags+='--test-codex'}
foreach($flag in $flags){
 $start=Get-Date
 $process=Start-Process .\bin\AtelierAI.exe -ArgumentList $flag -PassThru -WindowStyle Hidden
 if(!$process.WaitForExit(20000)){throw "Timeout $flag"}
 $log=Get-Item bin\test.log
 $summary=Get-Content $log.FullName -Raw -Encoding utf8
 if($log.LastWriteTime -lt $start -or $summary -notmatch '^OK '){throw "$flag $summary"}
 Write-Output $summary
}
 $failed=@()
 if(!$setup.WaitForExit(60000)){throw 'install.ps1 : délai dépassé'}
 $said=Get-Content "$maj\note.txt" -Raw -Encoding utf8
 for($i=0;$i -lt 40 -and !(Test-Path "$maj\App\ouverte.txt");$i++){Start-Sleep -Milliseconds 250}
 if($said -notmatch '^OK' -or !(Test-Path "$maj\App\ouverte.txt") -or !(Test-Path "$maj\Anciennes-versions\App-avant-7.8.9-*\ancienne.txt") -or (Get-ChildItem $maj -Filter 'App-nouvelle-*')){throw "install.ps1 : $said"}
 # A missing file must leave the installed version untouched and say why.
 Remove-Item "$maj\Source\bin\notices.js","$maj\App\ouverte.txt"
 $refused=Start-Process powershell.exe -ArgumentList ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}\Source\install.ps1" -App "{0}\App" -Note "{0}\note.txt"' -f $maj) -PassThru -WindowStyle Hidden
 if(!$refused.WaitForExit(30000)){throw 'install.ps1 : délai dépassé'}
 $said=Get-Content "$maj\note.txt" -Raw -Encoding utf8
 if($said -notmatch 'ECHEC[\s\S]*notices.js' -or !(Test-Path "$maj\App\notices.js")){throw "install.ps1 refus : $said"}
 # The layout of a published release, in a folder that does not exist yet.
 New-Item -ItemType Directory "$maj\recu" | Out-Null
 & "$env:SystemRoot\System32\tar.exe" -xf $env:ATELIER_TEST_PAQUET -C "$maj\recu"
 & "$maj\recu\install.ps1" -App "$maj\App2" -Archives "$maj\Anciennes-versions" | Out-Null
 if((Get-FileHash "$maj\App2\AtelierAI.exe").Hash -ne (Get-FileHash bin\AtelierAI.exe).Hash -or !(Test-Path "$maj\App2\lib\package\lib\xterm.js")){throw 'install.ps1 : paquet'}
 'OK mise à jour : attente de la fermeture, archive, remplacement, réouverture, refus sans dégât'
 foreach($g in $groups){
  if(!$g.process.WaitForExit(120000)){Stop-Process -Id $g.process.Id -Confirm:$false;$failed+="$($g.name) : délai dépassé"}
  elseif($g.process.ExitCode){$failed+=$g.name+' : '+(Get-Content $g.err -Raw -Encoding oem)}
  Get-Content $g.out -Encoding oem | Where-Object {$_ -match '^(OK|Ignoré)' -or $_ -match '>OK '} | ForEach-Object {$_ -replace '^.*>OK ','OK '}
  Remove-Item $g.out,$g.err
 }
 if($failed){throw ($failed -join "`n")}
}finally{
 # A failed run may leave the tools of its own groups behind.
 if($failed -isnot [array] -or $failed){Get-Process AtelierOutils -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq "$PSScriptRoot\bin\AtelierOutils.exe"} | Stop-Process -Confirm:$false}
 $env:ATELIER_TEST_PAQUET='';if(Test-Path $paquet){Remove-Item $paquet -Recurse -Force}
 if($maj -and (Test-Path $maj)){Remove-Item $maj -Recurse -Force -ErrorAction SilentlyContinue}
 if($fixture -and (Test-Path $fixture)){Remove-Item $fixture -Recurse -Force}
 foreach($g in $groups){if($g.process -and !$g.process.HasExited){Stop-Process -Id $g.process.Id -Confirm:$false}}
 $env:ATELIER_TEST_SFTP=''
 if($server){Stop-Process -Id $server.Id -Confirm:$false;Remove-Item $sftp -Recurse -Force}
}
