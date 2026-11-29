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

# Validate the installed index before writing any plugin files. Preserve its order,
# custom IDs and other fields, and append only missing bundled IDs.
$bundledIndex = Get-BundledPackIndex $sourceDir
$indexPath = Join-Path $destinationDir $resourcePackIndex
$installedIndex = $null
$missingIds = @()
if (Test-Path -LiteralPath $indexPath) {
    if ((Get-Item -LiteralPath $indexPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Refusing to change a linked resource-pack index: $indexPath"
    }
    $installedIndex = Read-ResourcePackIndex $indexPath
    $missingIds = @($bundledIndex.Ids | Where-Object { $_ -cnotin $installedIndex.Ids })
}

# Leave the legacy layout and any existing PNGs alone, including edits to a
# bundled pack. Other allowlisted files are refreshed from the build output.
foreach ($file in $files) {
    if ($file -ceq $resourcePackIndex) { continue }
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
if ($null -eq $installedIndex) {
    [IO.File]::Copy((Join-Path $sourceDir $resourcePackIndex), $indexPath, $false)
} elseif ($missingIds.Count) {
    foreach ($id in $missingIds) {
        $entry = $installedIndex.Document.CreateElement('item')
        $entry.SetAttribute('type', 'string')
        $entry.InnerText = $id
        $null = $installedIndex.Packs.AppendChild($entry)
    }
    Write-ResourcePackIndex $installedIndex.Document $indexPath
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
