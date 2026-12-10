# Uploads Accessibility Pack to the Steam Workshop.
#
# Run it from PowerShell with the game closed:
#     powershell -ExecutionPolicy Bypass -File workshop\upload.ps1
#
# What it does:
# 1. Builds the mod (Release) and copies the files the game needs into workshop\content.
# 2. Checks for workshop\preview.png and SteamCMD.
# 3. Runs SteamCMD. SteamCMD asks for your Steam password and Steam Guard code itself;
#    this script never sees them.
#
# After the first upload SteamCMD writes the new item's id into item.vdf
# ("publishedfileid"), so later runs update the same Workshop item.

$ErrorActionPreference = "Stop"
$workshop = $PSScriptRoot
$repo = Split-Path $workshop -Parent
$steamCmd = "C:\steamcmd\steamcmd.exe"

if (Get-Process | Where-Object { $_.ProcessName -like "*SlayTheSpire*" }) {
    Write-Host "Close Slay the Spire 2 first (the build can't replace the mod file while the game runs)." -ForegroundColor Red
    exit 1
}

# 1. Build and package
Write-Host "Building..."
dotnet build "$repo\AccessibilityPack\AccessibilityPack.csproj" -c Release -v quiet
if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed." -ForegroundColor Red
    exit 1
}
$content = Join-Path $workshop "content\AccessibilityPack"
if (Test-Path (Join-Path $workshop "content")) {
    Remove-Item (Join-Path $workshop "content") -Recurse -Force
}
New-Item -ItemType Directory -Force $content | Out-Null
Copy-Item "$repo\AccessibilityPack\.godot\mono\temp\bin\Release\AccessibilityPack.dll" $content
Copy-Item "$repo\AccessibilityPack\AccessibilityPack.json" $content
Write-Host "Packaged:"
Get-ChildItem $content | ForEach-Object { Write-Host "  $($_.Name)" }

# 2. Checks
$preview = Join-Path $workshop "preview.png"
if (-not (Test-Path $preview)) {
    Write-Host "Missing workshop\preview.png (a square PNG under 1 MB)." -ForegroundColor Red
    exit 1
}
if ((Get-Item $preview).Length -ge 1MB) {
    Write-Host "workshop\preview.png must be under 1 MB." -ForegroundColor Red
    exit 1
}
if (-not (Test-Path $steamCmd)) {
    Write-Host "SteamCMD not found at $steamCmd. See workshop\UPLOAD.md, step 1." -ForegroundColor Red
    exit 1
}

# 3. Upload
$user = Read-Host "Steam username"
& $steamCmd +login $user +workshop_build_item (Join-Path $workshop "item.vdf") +quit
