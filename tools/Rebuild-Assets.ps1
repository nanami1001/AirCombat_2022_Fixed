[CmdletBinding()]
param(
    [string]$UnityPath = "",
    [switch]$BuildWindowsPlayer,
    [string]$OutputPath = ""
)

$ErrorActionPreference = "Stop"
$projectPath = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($UnityPath)) {
    $UnityPath = Get-ChildItem "C:\Program Files\Unity\Hub\Editor" -Filter Unity.exe -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -like "*2022.3.62f3*" } |
        Select-Object -ExpandProperty FullName -First 1
}

if ([string]::IsNullOrWhiteSpace($UnityPath) -or -not (Test-Path -LiteralPath $UnityPath)) {
    throw "Unity 2022.3.62f3 was not found. Pass -UnityPath with Unity.exe."
}

function Invoke-UnityMethod([string]$methodName) {
    & $UnityPath -batchmode -quit -nographics -projectPath $projectPath -executeMethod $methodName -logFile -
    if ($LASTEXITCODE -ne 0) {
        throw "Unity method failed: $methodName, exit code=$LASTEXITCODE."
    }
}

# Build models, prefabs and FighterData in the fighters.json array order.
Invoke-UnityMethod "FighterAssetBuilder.BuildCatalogAssets"

if ($BuildWindowsPlayer) {
    if (-not [string]::IsNullOrWhiteSpace($OutputPath)) { $env:AIRCOMBAT_BUILD_OUTPUT = $OutputPath }
    Invoke-UnityMethod "WindowsPlayerBuild.Build"
    Remove-Item Env:AIRCOMBAT_BUILD_OUTPUT -ErrorAction SilentlyContinue
}

$inventoryScript = Join-Path $PSScriptRoot "Generate-AssetInventory.ps1"
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $inventoryScript
if ($LASTEXITCODE -ne 0) { throw "Inventory generation failed, exit code=$LASTEXITCODE." }
Write-Host "Asset rebuild complete: Unity assets updated and docs/ASSET_INVENTORY.csv generated."
