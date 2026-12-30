param([switch]$Codex)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
foreach($file in 'ui.js','studio.js','paths.js','workspace.js','memory.js'){
 node --check $file
 if($LASTEXITCODE){throw $file}
}
$csc="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:exe /main:TestStudio /platform:x64 /out:bin/TestStudio.exe /r:System.Web.Extensions.dll /r:bin/Microsoft.Web.WebView2.Core.dll /r:bin/Microsoft.Web.WebView2.WinForms.dll TestStudio.cs App.cs Pty.cs Windows.cs Workspace.cs Handoff.cs Relocation.cs Studio.cs Transcript.cs Vault.cs
if($LASTEXITCODE){throw 'Compilation des tests'}
.\bin\TestStudio.exe
if($LASTEXITCODE){throw 'Tests natifs'}
node test-memory.js
if($LASTEXITCODE){throw 'mémoire'}
node test-paths.js
if($LASTEXITCODE){throw 'xterm links'}
Add-Type -Path .\Handoff.cs,.\Relocation.cs,.\Windows.cs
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
$root=(Get-Location).Path
foreach($path in 'App.cs','.\App.cs:18:2','./App.cs#L71',"$root\App.cs", "file:///$($root.Replace('\','/'))/App.cs"){
 if([ProjectPath]::Resolve($root,$path,$false) -ne "$root\App.cs"){throw $path}
}
foreach($path in '\\host\share\x','https://example.org','unknown.bin','cmd /c echo test'){
 if([ProjectPath]::Resolve($root,$path,$false)){throw "unexpected target $path"}
}
$flags=@('--test','--test-fin')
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
