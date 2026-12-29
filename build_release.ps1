param(
    [switch]$IncludeSelfContained
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectPath = Join-Path $RepoRoot "src\AlbertFpsOptimizer\AlbertFpsOptimizer.csproj"
$ReleaseRoot = Join-Path $RepoRoot "release"
$SlimDir = Join-Path $ReleaseRoot "win-x64"
$SelfContainedDir = Join-Path $ReleaseRoot "win-x64-self-contained"
$HashFile = Join-Path $ReleaseRoot "SHA256SUMS.txt"

Write-Host "==================================================================" -ForegroundColor Magenta
Write-Host "  ALBERT FPS OPTIMIZER v4.2 — NATIVE CLI RELEASE PACKAGER (.NET 8)" -ForegroundColor White
Write-Host "==================================================================" -ForegroundColor Magenta

if (Test-Path $ReleaseRoot) {
    Remove-Item -Path $ReleaseRoot -Recurse -Force
}
New-Item -ItemType Directory -Path $SlimDir -Force | Out-Null

Write-Host "`n[1/3] Publicando ALBERT_FPS_Optimizer.exe (Single-File Framework-Dependent)..." -ForegroundColor Cyan
dotnet publish $ProjectPath `
    -c Release `
    -r win-x64 `
    --self-contained false `
    /p:PublishSingleFile=true `
    /p:DebugType=None `
    /p:DebugSymbols=false `
    -o $SlimDir

if ($LASTEXITCODE -ne 0) {
    throw "Falha na compilacao dotnet publish (Framework-Dependent)."
}

$GeneratedFiles = @(
    Join-Path $SlimDir "ALBERT_FPS_Optimizer.exe"
)

if ($IncludeSelfContained) {
    New-Item -ItemType Directory -Path $SelfContainedDir -Force | Out-Null
    Write-Host "`n[2/3] Publicando ALBERT_FPS_Optimizer.exe (Single-File Self-Contained)..." -ForegroundColor Cyan
    dotnet publish $ProjectPath `
        -c Release `
        -r win-x64 `
        --self-contained true `
        /p:PublishSingleFile=true `
        /p:IncludeNativeLibrariesForSelfExtract=true `
        /p:EnableCompressionInSingleFile=true `
        /p:DebugType=None `
        /p:DebugSymbols=false `
        -o $SelfContainedDir

    if ($LASTEXITCODE -ne 0) {
        throw "Falha na compilacao dotnet publish (Self-Contained)."
    }

    $GeneratedFiles += (Join-Path $SelfContainedDir "ALBERT_FPS_Optimizer.exe")
} else {
    Write-Host "`n[2/3] Build Self-Contained opcional ignorado (use -IncludeSelfContained para gerar ambos)." -ForegroundColor DarkGray
}

Write-Host "`n[3/3] Calculando hashes criptograficos SHA-256 (SHA256SUMS.txt)..." -ForegroundColor Cyan
$HashLines = @()
foreach ($file in $GeneratedFiles) {
    if (Test-Path $file) {
        $hashObj = Get-FileHash -LiteralPath $file -Algorithm SHA256
        $relPath = $file.Substring($ReleaseRoot.Length + 1).Replace('\', '/')
        $sizeMb = [math]::Round((Get-Item -LiteralPath $file).Length / 1MB, 2)
        $line = "$($hashObj.Hash.ToLowerInvariant())  $relPath"
        $HashLines += $line
        Write-Host "  [OK] $relPath ($sizeMb MB)" -ForegroundColor Green
        Write-Host "       SHA256: $($hashObj.Hash.ToLowerInvariant())" -ForegroundColor Gray
    }
}

[System.IO.File]::WriteAllLines($HashFile, $HashLines, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "`n==================================================================" -ForegroundColor Magenta
Write-Host "  RELEASE CONCLUIDA COM SUCESSO!" -ForegroundColor Green
Write-Host "  Executavel: $SlimDir\ALBERT_FPS_Optimizer.exe" -ForegroundColor White
Write-Host "  Checksums : $HashFile" -ForegroundColor White
Write-Host "==================================================================" -ForegroundColor Magenta
