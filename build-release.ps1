#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Bouwt RadioBridge voor Windows x64 en Linux x64, zipped de output,
    en uploadt beide naar de GitHub release v0.9.

.GEBRUIK
    .\build-release.ps1

    Vereisten:
      - .NET 10 SDK  (dotnet in PATH)
      - gh CLI       (winget install GitHub.cli  of  https://cli.github.com)
      - Ingelogd bij gh  (gh auth login)
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$version    = "v0.9"
$repoRoot   = $PSScriptRoot
$distDir    = Join-Path $repoRoot "dist"
$projectDir = Join-Path $repoRoot "RadioBridge"

Write-Host ""
Write-Host "=== RadioBridge build-release.ps1 ===" -ForegroundColor Cyan
Write-Host "Versie  : $version"
Write-Host "Root    : $repoRoot"
Write-Host ""

# ── Stap 1: opruimen ──────────────────────────────────────────────────────────
Write-Host "→ dist/ opruimen..." -ForegroundColor Yellow
if (Test-Path $distDir) {
    try {
        Remove-Item $distDir -Recurse -Force -ErrorAction Stop
    } catch {
        # Map wordt vastgehouden (Verkenner, terminal, ...) — bouw in een nieuwe map
        $distDir = Join-Path $repoRoot ("dist-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
        Write-Host "  ⚠ dist\ is in gebruik door een ander proces — bouw in $distDir" -ForegroundColor DarkYellow
    }
}
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

# ── Stap 2: publish Windows x64 ───────────────────────────────────────────────
Write-Host "→ Publish Windows x64..." -ForegroundColor Yellow
$winOut = Join-Path $distDir "win-x64"
dotnet publish $projectDir `
    -r win-x64 `
    --self-contained `
    -c Release `
    -o $winOut `
    /p:PublishSingleFile=false `
    --nologo
if ($LASTEXITCODE -ne 0) { Write-Error "Windows publish mislukt!"; exit 1 }
Write-Host "  ✅ Windows build klaar: $winOut" -ForegroundColor Green

# ── Stap 3: publish Linux x64 ─────────────────────────────────────────────────
Write-Host "→ Publish Linux x64..." -ForegroundColor Yellow
$linOut = Join-Path $distDir "linux-x64"
dotnet publish $projectDir `
    -r linux-x64 `
    --self-contained `
    -c Release `
    -o $linOut `
    /p:PublishSingleFile=false `
    --nologo
if ($LASTEXITCODE -ne 0) { Write-Error "Linux publish mislukt!"; exit 1 }
Write-Host "  ✅ Linux build klaar: $linOut" -ForegroundColor Green

# ── Stap 4: zippen ────────────────────────────────────────────────────────────
Write-Host "→ Zippen..." -ForegroundColor Yellow

$winZip = Join-Path $repoRoot "RadioBridge-$version-win-x64.zip"
$linZip = Join-Path $repoRoot "RadioBridge-$version-linux-x64.zip"

if (Test-Path $winZip) { Remove-Item $winZip -Force }
if (Test-Path $linZip) { Remove-Item $linZip -Force }

# Windows zip: bestanden in RadioBridge\ submap
$winStage = Join-Path $distDir "stage-win\RadioBridge"
New-Item -ItemType Directory -Path $winStage -Force | Out-Null
Copy-Item "$winOut\*" $winStage -Recurse
Compress-Archive -Path (Join-Path $distDir "stage-win\*") -DestinationPath $winZip
Write-Host "  ✅ $winZip" -ForegroundColor Green

# Linux zip: gebruik 7-Zip als beschikbaar, anders PowerShell (geen execute-bits)
$linStage = Join-Path $distDir "stage-lin\RadioBridge"
New-Item -ItemType Directory -Path $linStage -Force | Out-Null
Copy-Item "$linOut\*" $linStage -Recurse

$sz = Get-Command "7z" -ErrorAction SilentlyContinue
if ($sz) {
    & 7z a -tzip $linZip (Join-Path $distDir "stage-lin\*") | Out-Null
    Write-Host "  ✅ $linZip  (via 7-Zip)" -ForegroundColor Green
} else {
    Compress-Archive -Path (Join-Path $distDir "stage-lin\*") -DestinationPath $linZip
    Write-Host "  ✅ $linZip  (via PowerShell — execute-bits mogelijk verloren; zie opmerking)" -ForegroundColor Yellow
    Write-Host "     TIP: installeer 7-Zip voor correcte Linux-permissies in de zip." -ForegroundColor DarkYellow
}

# ── Stap 5: upload naar GitHub release ───────────────────────────────────────
Write-Host ""
Write-Host "→ Uploaden naar GitHub release $version..." -ForegroundColor Yellow

# Controleer gh CLI
if (-not (Get-Command "gh" -ErrorAction SilentlyContinue)) {
    Write-Host "⚠  gh CLI niet gevonden. Installeer via:" -ForegroundColor Red
    Write-Host "   winget install GitHub.cli" -ForegroundColor Red
    Write-Host ""
    Write-Host "Zips zijn aangemaakt — upload handmatig:" -ForegroundColor Yellow
    Write-Host "  $winZip"
    Write-Host "  $linZip"
    exit 0
}

# Verwijder bestaande assets met dezelfde naam (overschrijft)
foreach ($asset in @("RadioBridge-$version-win-x64.zip", "RadioBridge-$version-linux-x64.zip")) {
    Write-Host "  Verwijder eventueel bestaand asset: $asset"
    gh release delete-asset $version $asset --yes 2>$null | Out-Null
}

# Upload zips
gh release upload $version $winZip $linZip --clobber
if ($LASTEXITCODE -ne 0) { Write-Error "Upload mislukt! Controleer: gh auth status"; exit 1 }

# Update release description
Write-Host "→ Release notes bijwerken..." -ForegroundColor Yellow
$notes = @"
## RadioBridge $version

### Wat is nieuw
- **Native audio engine**: NAudio vervangen door [miniaudio](https://miniaud.io) C native shim — geen externe dependencies meer
- **Volledige duplex audio**: capture + playback tegelijk, Opus codec, RNNoise ruisonderdrukking
- **Cross-platform**: Windows x64 + Linux x64
- **Serieel over TCP**: CAT en PTT poorten worden doorgestuurd naar de client
- **com0com ondersteuning**: automatische detectie van virtuele COM-paren (Windows)
- **Linux PTY**: automatisch /dev/pts/N aanmaken voor logger-koppeling
- **VU-meter**: live opname- en afspeelniveau met kleurcodering (groen/geel/rood)
- **Volume regelaars**: opname en afspelen apart instelbaar 0–400%
- **2-kolom layout**: links audio, rechts poorten — server en client tonen elk alleen relevante instellingen
- **Server herstart**: na client-disconnect worden audio-instellingen opnieuw ingelezen
- **Testtoon**: sinusgolf injecteren voor verbindingstest

### Download
| Platform    | Bestand                            |
|-------------|------------------------------------|
| Windows x64 | ``RadioBridge-$version-win-x64.zip`` |
| Linux x64   | ``RadioBridge-$version-linux-x64.zip`` |

### Vereisten
- Windows: [com0com](https://sourceforge.net/projects/com0com/) voor virtuele COM-paren (optioneel)
- Linux: geen extra drivers nodig
"@
gh release edit $version --notes $notes
if ($LASTEXITCODE -ne 0) { Write-Host "⚠  Release notes bijwerken mislukt (niet kritiek)." -ForegroundColor Yellow }

Write-Host ""
Write-Host "=== Klaar! ===" -ForegroundColor Green
Write-Host "Release : https://github.com/pe5jw/RadioBridge/releases/tag/$version"
Write-Host "Windows : RadioBridge-$version-win-x64.zip"
Write-Host "Linux   : RadioBridge-$version-linux-x64.zip"
Write-Host ""
