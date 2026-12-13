param(
    [Parameter(Mandatory=$true)][string]$BuildPath,
    [string]$OutputPath,
    [string]$Version = '0.2.0'
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$buildRoot = (Resolve-Path -LiteralPath $BuildPath).Path
if (-not $OutputPath) { $OutputPath = Join-Path $repoRoot "builds/mipt-survive-rpg-windows-$Version.zip" }
$archivePath = [IO.Path]::GetFullPath($OutputPath)
if (Test-Path -LiteralPath $archivePath) { throw "Archive already exists: $archivePath. Choose another OutputPath." }
foreach ($required in @('MIPTSurviveRPG.exe','UnityPlayer.dll','MIPTSurviveRPG_Data','MonoBleedingEdge')) {
    if (-not (Test-Path -LiteralPath (Join-Path $buildRoot $required))) { throw "Missing player component: $required" }
}
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $archivePath) | Out-Null
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$packageName = "mipt-survive-rpg-windows-$Version"
$stream = [IO.File]::Open($archivePath, [IO.FileMode]::CreateNew)
$archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
try {
    $runtimeFiles = @(Get-ChildItem -LiteralPath $buildRoot -File | Where-Object {
        $_.Extension -eq '.dll' -or $_.Name -in @('MIPTSurviveRPG.exe','UnityCrashHandler64.exe')
    })
    foreach ($directory in @('MIPTSurviveRPG_Data','MonoBleedingEdge','D3D12')) {
        $directoryPath = Join-Path $buildRoot $directory
        if (Test-Path -LiteralPath $directoryPath) { $runtimeFiles += Get-ChildItem -LiteralPath $directoryPath -File -Recurse }
    }
    foreach ($file in $runtimeFiles) {
        $relative = $file.FullName.Substring($buildRoot.Length).TrimStart('\','/').Replace('\','/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, "$packageName/$relative", [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    foreach ($file in Get-ChildItem -LiteralPath (Join-Path $repoRoot 'docs') -File) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, "$packageName/docs/$($file.Name)", [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    $entry = $archive.CreateEntry("$packageName/START-HERE.txt")
    $writer = [IO.StreamWriter]::new($entry.Open(), [Text.UTF8Encoding]::new($false))
    try {
        $writer.WriteLine("MIPT Survive RPG $Version / Windows x64")
        $writer.WriteLine('Распакуйте весь архив и запустите MIPTSurviveRPG.exe. Папки Data, MonoBleedingEdge и DLL должны оставаться рядом.')
        $writer.WriteLine('Unity, браузер и интернет не нужны. Управление и правила находятся на стартовом экране и в docs/build-readme.md.')
        $writer.WriteLine('Исходники: https://github.com/dimapchik/mipt_survive_rpg/tree/codex/mipt-rpg-prototype/Unity')
    } finally { $writer.Dispose() }
} finally { $archive.Dispose(); $stream.Dispose() }
$hash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$archivePath.sha256", "$hash  $([IO.Path]::GetFileName($archivePath))`n", [Text.UTF8Encoding]::new($false))
[pscustomobject]@{ Archive=$archivePath; Bytes=(Get-Item -LiteralPath $archivePath).Length; SHA256=$hash }
