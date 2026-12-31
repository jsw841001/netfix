[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$dist = Join-Path $root 'dist'

if (-not (Test-Path -LiteralPath $dist)) {
    New-Item -ItemType Directory -Path $dist | Out-Null
}

$compilerCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$csc = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $csc) {
    throw 'C# compiler (csc.exe, .NET Framework 4.x) was not found. Install .NET Framework 4.8 first.'
}

Push-Location $root
try {
    $outFile = Join-Path $dist 'NetFix.exe'
    $manifest = Join-Path 'src' 'app.manifest'
    $icon = Join-Path 'src' 'app.ico'
    $sources = @(
        (Join-Path 'src' 'Program.cs'),
        (Join-Path 'src' 'Core.cs'),
        (Join-Path 'src' 'Theme.cs'),
        (Join-Path 'src' 'Controls.cs'),
        (Join-Path 'src' 'AssemblyInfo.cs')
    )

    $compilerArgs = @(
        '/nologo',
        '/target:winexe',
        '/platform:anycpu',
        '/optimize+',
        '/codepage:65001',
        ('/win32manifest:' + $manifest),
        ('/win32icon:' + $icon),
        ('/out:' + $outFile)
    ) + $sources + @(
        '/r:System.dll',
        '/r:System.Core.dll',
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll'
    )

    & $csc @compilerArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

$output = Get-Item -LiteralPath (Join-Path $dist 'NetFix.exe')
$hash = Get-FileHash -LiteralPath $output.FullName -Algorithm SHA256
Write-Host ("Built: {0} ({1} bytes)" -f $output.FullName, $output.Length)
Write-Host ("SHA256: {0}" -f $hash.Hash)
