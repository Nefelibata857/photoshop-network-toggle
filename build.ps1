$ErrorActionPreference = 'Stop'

$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET'
$compiler = Join-Path $frameworkRoot 'Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $frameworkRoot 'Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw '.NET Framework 4.x C# compiler not found.'
}

$output = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$executable = Join-Path $output 'PhotoshopNetworkToggle.exe'
$manifest = Join-Path $PSScriptRoot 'app.manifest'
$source = Join-Path $PSScriptRoot 'PhotoshopNetworkToggle.cs'

& $compiler /nologo /target:winexe /optimize+ /codepage:65001 /reference:Microsoft.CSharp.dll "/win32manifest:$manifest" "/out:$executable" $source
if ($LASTEXITCODE -ne 0) {
    throw "Build failed (exit code $LASTEXITCODE)."
}
Write-Output $executable
