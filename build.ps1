$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
foreach($dir in 'deps','bin','bin/lib','bin/lib/package','bin/lib/package/lib','bin/lib/package/css'){
 New-Item -ItemType Directory -Force $dir | Out-Null
}
function Get-VerifiedDependency($name,$url,$sha){
 $file="deps/$name"
 if(!(Test-Path $file)){Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $file}
 if((Get-FileHash $file -Algorithm SHA256).Hash -ne $sha){throw "SHA256 mismatch: $name"}
}
Get-VerifiedDependency web.zip https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74
Get-VerifiedDependency x.tgz https://registry.npmjs.org/@xterm/xterm/-/xterm-5.5.0.tgz BD954FA721872170188CC5D7E83E88DB3C83C9A18A4E8D24C2783D26491F59D2
Get-VerifiedDependency fit.tgz https://registry.npmjs.org/@xterm/addon-fit/-/addon-fit-0.10.0.tgz 917AC44972453D5EED52EDC1E50260C76398CE48CF2290C2E60671102BBA0B33
tar.exe -xf deps/web.zip -C deps lib/net462/Microsoft.Web.WebView2.Core.dll lib/net462/Microsoft.Web.WebView2.WinForms.dll runtimes/win-x64/native/WebView2Loader.dll LICENSE.txt
if($LASTEXITCODE){throw 'WebView2'}
Copy-Item deps/lib/net462/*.dll,deps/runtimes/win-x64/native/*.dll,deps/LICENSE.txt bin
tar.exe -xf deps/x.tgz -C bin/lib package/lib/xterm.js package/css/xterm.css package/LICENSE
if($LASTEXITCODE){throw 'xterm'}
tar.exe -xf deps/fit.tgz -C deps package/lib/addon-fit.js package/LICENSE
if($LASTEXITCODE){throw 'addon-fit'}
Copy-Item deps/package/lib/addon-fit.js bin/lib/package/lib/
Copy-Item deps/package/LICENSE bin/LICENSE-fit.txt
Get-ChildItem web -File | Copy-Item -Destination bin
$csc="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$sources='src\*.cs'
$refs='/r:System.Web.Extensions.dll','/r:bin/Microsoft.Web.WebView2.Core.dll','/r:bin/Microsoft.Web.WebView2.WinForms.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll'
& $csc /nologo /codepage:65001 /target:winexe /main:App /platform:x64 /win32icon:web/atelier.ico /out:bin/AtelierAI.exe $refs $sources
if($LASTEXITCODE){throw 'Compilation'}
& $csc /nologo /codepage:65001 /target:exe /main:Tools /platform:x64 /win32icon:web/atelier.ico /out:bin/AtelierOutils.exe $refs $sources
if($LASTEXITCODE){throw 'Compilation'}
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:web/atelier.ico /r:System.Web.Extensions.dll /out:bin/AtelierMoteur.exe src\Moteur.cs src\Session.cs src\Relocation.cs src\Pty.cs
if($LASTEXITCODE){throw 'Compilation'}
& $csc /nologo /out:bin/Probe.exe tests\Probe.cs
if($LASTEXITCODE){throw 'Probe'}
Write-Output 'bin\AtelierAI.exe'
