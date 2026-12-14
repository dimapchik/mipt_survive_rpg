param(
    [Parameter(Mandatory=$true)][string]$BuildPath,
    [string]$OutputPath,
    [string]$Version
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$contentSource = Get-Content -LiteralPath (Join-Path $repoRoot 'Unity/Assets/Mipt/Scripts/MiptContent.cs') -Raw
$sourceVersion = [regex]::Match($contentSource, 'Version="([^"]+)"').Groups[1].Value
if (-not $sourceVersion -or ($Version -and $Version -ne $sourceVersion)) { throw 'Package version must match Content.Version' }
$Version = $sourceVersion
$submissionVersion = (Get-Content -LiteralPath (Join-Path $repoRoot 'docs/submission-version.txt') -Raw).Trim()
if ($submissionVersion -ne $Version) { throw 'Submission materials must match the game version before packaging' }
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
    foreach ($folder in @('docs','output/pdf')) {
        foreach ($file in Get-ChildItem -LiteralPath (Join-Path $repoRoot $folder) -File -Recurse) {
            $relative = $file.FullName.Substring($repoRoot.Length).TrimStart('\','/').Replace('\','/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, "$packageName/$relative", [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    }
    $sourceCommit = git -C $repoRoot rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify the source commit' }
    $buildInfo = @{ version=$Version; source_commit=$sourceCommit.Trim(); platform='Windows x64'; source_url="https://github.com/dimapchik/mipt_survive_rpg/tree/$($sourceCommit.Trim())" } | ConvertTo-Json
    $infoEntry = $archive.CreateEntry("$packageName/BUILD-INFO.json")
    $infoWriter = [IO.StreamWriter]::new($infoEntry.Open(), [Text.UTF8Encoding]::new($false))
    try { $infoWriter.WriteLine($buildInfo) } finally { $infoWriter.Dispose() }
    $entry = $archive.CreateEntry("$packageName/START-HERE.txt")
    $writer = [IO.StreamWriter]::new($entry.Open(), [Text.UTF8Encoding]::new($false))
    try {
        $writer.WriteLine("MIPT Survive RPG $Version / Windows x64")
        $writer.WriteLine('Распакуйте весь архив и запустите MIPTSurviveRPG.exe. Папки Data, MonoBleedingEdge и DLL должны оставаться рядом.')
        $writer.WriteLine('Unity, браузер и интернет не нужны. Управление: docs/build-readme.md. Выберите «Короткое демо» в главном меню. Сценарий: docs/submission.md.')
        $writer.WriteLine('Сайд-квесты: поговорите с Асей, Лизой, Сашей или Соней и спросите о поручении. Q — журнал заданий. Правила и перенос сохранений: docs/side-quests.md.')
        $writer.WriteLine("Игра и PDF в output/pdf относятся к комплекту сдачи $submissionVersion. Сценарий показа: docs/submission.md. Цели и награды: docs/side-quests.md.")
        $writer.WriteLine("Исходники этой сборки: https://github.com/dimapchik/mipt_survive_rpg/tree/$($sourceCommit.Trim())")
        $writer.WriteLine("Комплект сдачи: https://github.com/dimapchik/mipt_survive_rpg/releases/tag/v$submissionVersion")
    } finally { $writer.Dispose() }
} finally { $archive.Dispose(); $stream.Dispose() }
$hash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$archivePath.sha256", "$hash  $([IO.Path]::GetFileName($archivePath))`n", [Text.UTF8Encoding]::new($false))
[pscustomobject]@{ Archive=$archivePath; Bytes=(Get-Item -LiteralPath $archivePath).Length; SHA256=$hash }
