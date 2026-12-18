$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /out:WinampPresence.exe Program.cs
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
& $csc /nologo /target:exe /main:Tests /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /out:Tests.exe Program.cs Tests.cs
if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
& .\Tests.exe
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
