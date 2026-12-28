# SPDX-License-Identifier: GPL-3.0-only
param([string]$GameRoot = (Join-Path $PSScriptRoot '..\..\..'))
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).ProviderPath
$sourceDir = Join-Path $projectRoot 'dist'
$gameDir = Get-Item -LiteralPath $GameRoot -ErrorAction SilentlyContinue
if (!$gameDir -or !$gameDir.PSIsContainer -or !(Test-Path -LiteralPath (Join-Path $gameDir.FullName 'CasualtiesUnknown_Data\Managed\Assembly-CSharp.dll') -PathType Leaf)) { throw 'Invalid game directory.' }
if (!(Test-Path -LiteralPath (Join-Path $gameDir.FullName 'BepInEx\plugins\CUCoreLib.dll') -PathType Leaf)) { throw 'CUCoreLib is required.' }
$destinationDir = Join-Path $gameDir.FullName 'BepInEx\plugins\UnknownInventoryTerminal'
if (Get-Process -Name CasualtiesUnknown -ErrorAction SilentlyContinue) { throw 'Close the game before installation.' }
. (Join-Path $PSScriptRoot 'RuntimeFiles.ps1')
$langSubdir = 'Lang'
$files = @(Get-RuntimeFiles)
foreach ($file in $files) {
    if (!(Test-Path -LiteralPath (Join-Path $sourceDir $file) -PathType Leaf)) { throw "Missing build artifact: $file. Run Build.ps1 first." }
}

# Preserve existing PNGs, including edits to bundled packs. Other allowlisted files
# such as pack.json manifests are refreshed from the build output.
foreach ($file in $files) {
    $source = Join-Path $sourceDir $file
    $destination = Join-Path $destinationDir $file
    $isTexture = $file.EndsWith('.png', [StringComparison]::OrdinalIgnoreCase)
    if ($isTexture -and (Test-Path -LiteralPath $destination)) { continue }
    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    if ($isTexture) {
        [IO.File]::Copy($source, $destination, $false)
    } else {
        Copy-Item -LiteralPath $source -Destination $destination -Force
    }
}
# Install optional language packs from the build output only when the user has not already supplied one.
$sourceLanguages = Join-Path $sourceDir $langSubdir
$destinationLanguages = Join-Path $destinationDir $langSubdir
foreach ($language in Get-ChildItem -LiteralPath $sourceLanguages -Filter '*.json' -File) {
    if ($language.Name -in @('en_us.json', 'zh_cn.json')) { continue }
    $destination = Join-Path $destinationLanguages $language.Name
    if (Test-Path -LiteralPath $destination) { continue }
    New-Item -ItemType Directory -Path $destinationLanguages -Force | Out-Null
    Copy-Item -LiteralPath $language.FullName -Destination $destination
}
Write-Output "Installed in $destinationDir"
