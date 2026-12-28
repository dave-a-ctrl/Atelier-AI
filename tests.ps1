param([switch]$Codex)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
foreach($file in 'ui.js','paths.js','workspace.js','memory.js'){
 node --check $file
 if($LASTEXITCODE){throw $file}
}
node test-memory.js
if($LASTEXITCODE){throw 'mémoire'}
node test-paths.js
if($LASTEXITCODE){throw 'xterm links'}
Add-Type -Path .\Handoff.cs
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
Add-Type -Path .\Windows.cs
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
