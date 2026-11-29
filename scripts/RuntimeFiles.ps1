# SPDX-License-Identifier: GPL-3.0-only

$resourcePackIndex = 'resourcepacks/index.json'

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

function Read-ResourcePackIndex {
    param([string]$Path)

    try {
        $text = [IO.File]::ReadAllText($Path)
        # Reject trailing content before using the JSON/XML mapping to retain
        # duplicate keys for validation and preserve extension field values.
        if ($PSVersionTable.PSEdition -eq 'Desktop') {
            Add-Type -AssemblyName System.Web.Extensions
            $serializer = [Web.Script.Serialization.JavaScriptSerializer]::new()
            $null = $serializer.DeserializeObject($text)
        } else {
            [System.Text.Json.JsonDocument]::Parse($text, [System.Text.Json.JsonDocumentOptions]::new()).Dispose()
        }
        Add-Type -AssemblyName System.Runtime.Serialization
        $reader = [Runtime.Serialization.Json.JsonReaderWriterFactory]::CreateJsonReader(
            [Text.Encoding]::UTF8.GetBytes($text), [Xml.XmlDictionaryReaderQuotas]::Max)
        try {
            $document = [xml]::new()
            $document.PreserveWhitespace = $true
            $document.Load($reader)
        } finally {
            $reader.Dispose()
        }
        $root = $document.PSBase.DocumentElement
        if ($root.GetAttribute('type') -cne 'object') { throw "Expected a JSON object with a 'packs' array." }

        $packs = $null
        foreach ($object in $root.SelectNodes('descendant-or-self::*[@type="object"]')) {
            $keys = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            if ($object.HasAttribute('__type')) { $null = $keys.Add('__type') }
            foreach ($property in $object.SelectNodes('*')) {
                $key = if ($property.PSBase.NamespaceURI -ceq 'item') { $property.GetAttribute('item') } else { $property.PSBase.LocalName }
                if (!$keys.Add($key)) { throw "Duplicate JSON property: $key." }
                if ($object -eq $root -and $key -ceq 'packs') { $packs = $property }
            }
        }
        if (!$packs -or $packs.GetAttribute('type') -cne 'array') { throw "Expected a 'packs' array." }
        $ids = @($packs.SelectNodes('*') | ForEach-Object {
            if ($_.GetAttribute('type') -cne 'string' -or $_.InnerText -cnotmatch '\A[a-z0-9][a-z0-9_-]{0,47}\z') {
                throw "Expected each entry in 'packs' to be a lowercase resource-pack ID."
            }
            $_.InnerText
        })
        return @{ Document = $document; Packs = $packs; Ids = $ids }
    } catch {
        throw "Invalid resource-pack index '$Path': $($_.Exception.Message) Repair or back up and move the file before retrying."
    }
}

function Get-BundledPackIndex {
    param([string]$Root)

    $path = Join-Path $Root $resourcePackIndex
    $index = Read-ResourcePackIndex $path
    if ($index.Ids.Count -ne 2 -or $index.Ids[0] -cne 'default' -or $index.Ids[1] -cne 'modernity_dark') {
        throw "Invalid bundled resource-pack index '$path': expected default and modernity_dark only, in that order."
    }
    return $index
}

function Write-ResourcePackIndex {
    param([xml]$Document, [string]$Path)

    $directory = Split-Path -Parent $Path
    $temporaryPath = Join-Path $directory ('.index-' + [guid]::NewGuid().ToString('N') + '.tmp')
    $stream = [IO.File]::Open($temporaryPath, [IO.FileMode]::CreateNew)
    try {
        try {
            $writer = [Runtime.Serialization.Json.JsonReaderWriterFactory]::CreateJsonWriter(
                $stream, [Text.UTF8Encoding]::new($false), $false, $true, '  ')
            try { $Document.WriteTo($writer) } finally { $writer.Dispose() }
        } finally {
            $stream.Dispose()
        }
        # This path is used only for merging an existing index. Publish atomically.
        [IO.File]::Replace($temporaryPath, $Path, [NullString]::Value)
    } finally {
        if ([IO.File]::Exists($temporaryPath)) { [IO.File]::Delete($temporaryPath) }
    }
}
