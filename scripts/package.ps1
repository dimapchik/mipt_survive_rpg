$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $projectRoot
try {
    node scripts/build.cjs
    if ($LASTEXITCODE -ne 0) { throw 'Portable build failed.' }
    $buildFolder = Join-Path $projectRoot 'builds'
    New-Item -ItemType Directory -Force -Path $buildFolder | Out-Null
    $archive = Join-Path $buildFolder 'mipt-survive-rpg-0.1.0.zip'
    Compress-Archive -Path (Join-Path $projectRoot 'dist\mipt-survive-rpg\*') -DestinationPath $archive -Force
    Write-Output $archive
} finally {
    Pop-Location
}
