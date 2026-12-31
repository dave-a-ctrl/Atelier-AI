# Prepares the ZIP of a GitHub release from bin. Nothing is published.
# Release: tag v<version>, this file attached under its own name. GitHub computes the digest that the update button checks.
param([string]$Out=(Join-Path $PSScriptRoot 'paquet'))
$ErrorActionPreference='Stop'
$version=(Get-Item (Join-Path $PSScriptRoot 'bin\AtelierAI.exe')).VersionInfo.FileVersion
$work=Join-Path $env:TEMP ('atelier-paquet-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
try{
 & (Join-Path $PSScriptRoot 'install.ps1') -App "$work\App" -Archives "$work\vide" | Out-Null
 Copy-Item (Join-Path $PSScriptRoot 'install.ps1') "$work\App"
 New-Item -ItemType Directory -Force $Out | Out-Null
 $zip=Join-Path $Out "Atelier-AI-v$version-win-x64.zip"
 if(Test-Path $zip){Remove-Item $zip}
 & "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C "$work\App" (Get-ChildItem "$work\App" -Name)
 if($LASTEXITCODE){throw 'Archive'}
}finally{Remove-Item $work -Recurse -Force}
$zip
'SHA-256 '+(Get-FileHash $zip -Algorithm SHA256).Hash
