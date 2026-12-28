param([switch]$Codex)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
foreach($file in 'ui.js','paths.js','workspace.js'){
 node --check $file
 if($LASTEXITCODE){throw $file}
}
node test-paths.js
if($LASTEXITCODE){throw 'xterm links'}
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
