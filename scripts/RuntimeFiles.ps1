# SPDX-License-Identifier: GPL-3.0-only

function Get-RuntimeFiles {
    [xml]$allowlist = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'RuntimeFiles.props') -Raw
    'UnknownInventoryTerminal.dll'
    'UnknownInventoryTerminal.Core.dll'
    'LICENSE'
    'Lang/en_us.json'
    'Lang/zh_cn.json'
    foreach ($item in $allowlist.SelectNodes('/Project/ItemGroup/BundledResourceFile[@Include]')) {
        $item.GetAttribute('Include')
    }
}
