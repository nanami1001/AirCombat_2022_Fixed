[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$projectPath = Split-Path -Parent $PSScriptRoot
$assetsRoot = Join-Path $projectPath "Assets"
$outputPath = Join-Path $projectPath "docs\ASSET_INVENTORY.csv"
$rows = [System.Collections.Generic.List[object]]::new()

function Get-AssetKind([System.IO.FileInfo]$file) {
    switch ($file.Extension.ToLowerInvariant()) {
        ".cs" { "source-code"; break }; ".json" { "config"; break }
        ".asset" { "generated-data"; break }; ".prefab" { "generated-prefab"; break }
        ".unity" { "scene"; break }; ".fbx" { "model"; break }; ".obj" { "model"; break }
        ".mtl" { "model-material"; break }; ".png" { "image"; break }; ".jpg" { "image"; break }
        ".jpeg" { "image"; break }; ".dds" { "image"; break }; ".wav" { "audio"; break }
        ".mp3" { "audio"; break }; ".ogg" { "audio"; break }; ".shader" { "shader"; break }
        ".cginc" { "shader"; break }; ".mixer" { "audio-mixer"; break }; default { "other" }
    }
}

Get-ChildItem -LiteralPath $assetsRoot -Recurse -File |
    Where-Object { $_.Extension -ne ".meta" } |
    Sort-Object FullName |
    ForEach-Object {
        $relative = $_.FullName.Substring($projectPath.Length + 1).Replace("\", "/")
        if ($relative -match 'Fighters|fighter|Models') { $requirement = 'fighters / models' }
        elseif ($relative -match 'Audio|\.wav$|\.mp3$|\.ogg$') { $requirement = 'audio / music-and-sfx' }
        elseif ($relative -match 'VFX|\.png$|\.jpg$|\.jpeg$|\.dds$') { $requirement = 'vfx-or-ui / images' }
        elseif ($relative -match 'JetFighterUI') { $requirement = 'ui' }
        elseif ($relative -match 'Data|\.json$') { $requirement = 'data / configuration' }
        else { $requirement = 'runtime / editor' }
        $source = if ($relative -like "Assets/AirCombat/Resources/*" -or $relative -like "Assets/JetFighterUI/Resources/*") {
            "SourceAssets/OriginalBundles/* or retained legacy import; verify ASSET_CREDITS.md"
        } else { "project source or Unity-authored asset" }
        $rows.Add([pscustomobject]@{
            path = $relative; kind = Get-AssetKind $_; bytes = $_.Length
            dimensions_or_length = "not measured; inspect Unity import settings"
            source_program = "not applicable / Unity import"; source = $source
            requirement_section = $requirement
        })
    }

$rows | Export-Csv -LiteralPath $outputPath -NoTypeInformation -Encoding utf8
Write-Host "已產生 $($rows.Count) 筆素材清單：$outputPath"
