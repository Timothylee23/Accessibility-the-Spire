# Uploads Accessibility Pack to the Steam Workshop with ModUploader.
#
# Run it from PowerShell with the game closed and Steam running:
#     powershell -ExecutionPolicy Bypass -File workshop\upload.ps1
#
# ModUploader signs in through the running Steam app, so no password is needed.
# It reads workshop.json (title, description, visibility, change note), image.png and
# the content folder, and updates the item whose id is in mod_id.txt.

param([string]$Uploader = "C:\Users\there\sts2-mod-uploader\ModUploader.exe")

$ErrorActionPreference = "Stop"
$workshop = $PSScriptRoot
$repo = Split-Path $workshop -Parent

if (Get-Process | Where-Object { $_.ProcessName -like "*SlayTheSpire*" }) {
    Write-Host "Close Slay the Spire 2 first (the build can't replace the mod file while the game runs)." -ForegroundColor Red
    exit 1
}
if (-not (Get-Process -Name "steam" -ErrorAction SilentlyContinue)) {
    Write-Host "Start Steam first: ModUploader uploads through the Steam app." -ForegroundColor Red
    exit 1
}
if (-not (Test-Path $Uploader)) {
    Write-Host "ModUploader not found at $Uploader. Pass its path with -Uploader." -ForegroundColor Red
    exit 1
}

# Build and package the files the game needs.
Write-Host "Building..."
dotnet build "$repo\AccessibilityPack\AccessibilityPack.csproj" -c Release -v quiet
if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed." -ForegroundColor Red
    exit 1
}
$contentRoot = Join-Path $workshop "content"
$content = Join-Path $contentRoot "AccessibilityPack"
if (Test-Path $contentRoot) {
    Remove-Item $contentRoot -Recurse -Force
}
New-Item -ItemType Directory -Force $content | Out-Null
Copy-Item "$repo\AccessibilityPack\.godot\mono\temp\bin\Release\AccessibilityPack.dll" $content
Copy-Item "$repo\AccessibilityPack\AccessibilityPack.json" $content

# ModUploader expects to run from its own folder (it reads steam_appid.txt there).
Push-Location (Split-Path $Uploader -Parent)
try {
    & $Uploader upload -w $workshop
} finally {
    Pop-Location
}
