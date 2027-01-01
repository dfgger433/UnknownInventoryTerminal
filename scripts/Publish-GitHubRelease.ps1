# SPDX-License-Identifier: GPL-3.0-only
#Requires -Version 7.0
<#
.SYNOPSIS
Resolves release targets, validates built release artifacts, and publishes GitHub Pre-releases or explicit Latest Releases.

.DESCRIPTION
Reads the canonical version (x.y.z or x.y.z-dev[.N]) from src/Directory.Build.props and
release notes from docs/CHANGELOG.md, verifies dist/UnknownInventoryTerminal-<Version>.zip,
and creates or updates a GitHub Release via the GitHub REST API without external CLI wrappers.

Release channels:
- Development pre-release (x.y.z-dev or x.y.z-dev.N): auto-publishes on master version bumps,
  dev tag pushes, and workflow_dispatch as a public Pre-release (draft=false, prerelease=true,
  make_latest=false).
- Formal Latest release (x.y.z, no -dev suffix): never auto-publishes on master branch pushes;
  requires an explicit v<x.y.z> tag push or workflow_dispatch with publish_stable=true
  (-AllowStable) after operator approval (draft=false, prerelease=false, make_latest=true
  unless a higher stable release already exists).

Modes:
- Default: validates metadata and archive, then creates or updates the GitHub Release.
- -PrepareOnly: validates metadata and archive offline and outputs the release payload JSON.
- -ResolveTarget: inspects Git refs/commits for GitHub Actions triggers and outputs target JSON.
- -ResolveGameRoot: locates a Casualties Unknown directory containing required build references.
#>
[CmdletBinding()]
param(
    [string]$ProjectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).ProviderPath,
    [string]$Target = $env:GITHUB_SHA,
    [string]$ExpectedVersion = '',
    [string]$Repository = $(if (-not [string]::IsNullOrWhiteSpace($env:GH_REPO)) { $env:GH_REPO } else { $env:GITHUB_REPOSITORY }),
    [string]$ApiBaseUrl = $(if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_API_URL)) { $env:GITHUB_API_URL } else { 'https://api.github.com' }),
    [string]$OutputDirectory = '',
    [switch]$PrepareOnly,
    [switch]$ResolveTarget,
    [switch]$WriteGitHubOutput,
    [string]$EventName = $env:GITHUB_EVENT_NAME,
    [string]$GitRef = $env:GITHUB_REF,
    [string]$BeforeSha = $env:GITHUB_EVENT_BEFORE,
    [string]$InputTag = '',
    [switch]$AllowStable,
    [switch]$ResolveGameRoot,
    [string]$GameRoot = ''
)

$ErrorActionPreference = 'Stop'
$modName = 'UnknownInventoryTerminal'
$releaseTitlePrefix = 'Unknown Inventory Terminal'
$script:VersionRegex = '^(?<core>\d+\.\d+\.\d+)(?:-(?<pre>dev(?:\.[1-9]\d*)?))?$'
$ProjectRoot = (Resolve-Path -LiteralPath $ProjectRoot).ProviderPath
$ApiBaseUrl = $ApiBaseUrl.TrimEnd('/')

function Test-ValidGameRoot([string]$candidate) {
    if ([string]::IsNullOrWhiteSpace($candidate)) {
        return $false
    }
    $dir = Get-Item -LiteralPath $candidate -ErrorAction SilentlyContinue
    if (-not $dir -or -not $dir.PSIsContainer) {
        return $false
    }
    $assemblyCSharp = Join-Path $dir.FullName 'CasualtiesUnknown_Data/Managed/Assembly-CSharp.dll'
    $cuCoreLib = Join-Path $dir.FullName 'BepInEx/plugins/CUCoreLib.dll'
    return (Test-Path -LiteralPath $assemblyCSharp -PathType Leaf) -and (Test-Path -LiteralPath $cuCoreLib -PathType Leaf)
}

function Resolve-CasualtiesUnknownGameRoot {
    $explicitCandidates = @(
        @{ Name = '-GameRoot'; Value = $GameRoot },
        @{ Name = 'UIT_GAME_ROOT (Actions variable)'; Value = $env:ACTIONS_UIT_GAME_ROOT },
        @{ Name = 'UIT_GAME_ROOT'; Value = $env:UIT_GAME_ROOT },
        @{ Name = 'CASUALTIES_UNKNOWN_GAME_ROOT'; Value = $env:CASUALTIES_UNKNOWN_GAME_ROOT }
    )
    foreach ($entry in $explicitCandidates) {
        if (-not [string]::IsNullOrWhiteSpace($entry.Value)) {
            if (-not (Test-ValidGameRoot $entry.Value)) {
                throw "Configured $($entry.Name) '$($entry.Value)' is missing CasualtiesUnknown_Data/Managed/Assembly-CSharp.dll or BepInEx/plugins/CUCoreLib.dll."
            }
            return (Resolve-Path -LiteralPath $entry.Value).ProviderPath
        }
    }

    $relativeCandidate = Join-Path $ProjectRoot '../../..'
    if (Test-ValidGameRoot $relativeCandidate) {
        return (Resolve-Path -LiteralPath $relativeCandidate).ProviderPath
    }

    if ($IsWindows) {
        $steamRoots = [System.Collections.Generic.List[string]]::new()
        foreach ($reg in @(
            @{ Path = 'HKCU:\Software\Valve\Steam'; Property = 'SteamPath' },
            @{ Path = 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam'; Property = 'InstallPath' },
            @{ Path = 'HKLM:\SOFTWARE\Valve\Steam'; Property = 'InstallPath' }
        )) {
            $item = Get-ItemProperty -Path $reg.Path -ErrorAction SilentlyContinue
            if ($null -ne $item) {
                $val = [string]$item.($reg.Property)
                if (-not [string]::IsNullOrWhiteSpace($val)) {
                    $steamRoots.Add($val)
                }
            }
        }

        foreach ($steamRoot in $steamRoots) {
            $directGame = Join-Path $steamRoot 'steamapps/common/Casualties Unknown'
            if (Test-ValidGameRoot $directGame) {
                return (Resolve-Path -LiteralPath $directGame).ProviderPath
            }
            $vdfPath = Join-Path $steamRoot 'steamapps/libraryfolders.vdf'
            if (Test-Path -LiteralPath $vdfPath -PathType Leaf) {
                $vdfText = Get-Content -LiteralPath $vdfPath -Raw
                foreach ($match in [regex]::Matches($vdfText, '"path"\s+"([^"]+)"')) {
                    $libraryPath = $match.Groups[1].Value -replace '\\\\', '\'
                    $libraryGame = Join-Path $libraryPath 'steamapps/common/Casualties Unknown'
                    if (Test-ValidGameRoot $libraryGame) {
                        return (Resolve-Path -LiteralPath $libraryGame).ProviderPath
                    }
                }
            }
        }
    }

    throw 'Could not locate a Casualties Unknown installation with Assembly-CSharp.dll and BepInEx/plugins/CUCoreLib.dll. Set the UIT_GAME_ROOT repository variable or runner environment variable.'
}

function Test-PreReleaseVersion([string]$version) {
    return ($version -cmatch '-dev(?:\.[1-9]\d*)?$')
}

function Get-CoreSemVer([string]$version) {
    if ($version -cnotmatch $script:VersionRegex) {
        throw "Invalid semantic version '$version'. Expected x.y.z or x.y.z-dev[.N]."
    }
    return [version]$Matches['core']
}

function Parse-ReleaseVersion([string]$xmlText, [string]$sourceLabel) {
    try {
        [xml]$props = $xmlText
    } catch {
        throw "Could not parse XML version source '$sourceLabel': $($_.Exception.Message)"
    }
    $node = $props.SelectSingleNode('/Project/PropertyGroup/Version')
    $version = if ($null -ne $node) { ([string]$node.InnerText).Trim() } else { '' }
    if ($version -cnotmatch $script:VersionRegex) {
        throw "Invalid <Version> '$version' in $sourceLabel. Expected x.y.z or x.y.z-dev[.N]."
    }
    return $version
}

function Get-ProjectVersion {
    $propsPath = Join-Path $ProjectRoot 'src/Directory.Build.props'
    if (-not (Test-Path -LiteralPath $propsPath -PathType Leaf)) {
        throw "Version source not found: $propsPath"
    }
    $version = Parse-ReleaseVersion (Get-Content -LiteralPath $propsPath -Raw) $propsPath
    if (-not [string]::IsNullOrWhiteSpace($ExpectedVersion) -and $version -cne $ExpectedVersion.Trim()) {
        throw "Project version '$version' in $propsPath does not match expected version '$($ExpectedVersion.Trim())'."
    }
    return $version
}

function Get-GitCommitVersion([string]$commitish) {
    $blob = & git -C $ProjectRoot show "${commitish}:src/Directory.Build.props" 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Could not read src/Directory.Build.props from Git commit '$commitish'."
    }
    $xmlText = ($blob | ForEach-Object { [string]$_ }) -join "`n"
    return Parse-ReleaseVersion $xmlText "${commitish}:src/Directory.Build.props"
}

function Get-GitTagCommit([string]$tagName) {
    $resolved = & git -C $ProjectRoot rev-parse --verify --quiet "refs/tags/$tagName^{commit}" 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $resolved) {
        return $null
    }
    return ($resolved | Select-Object -First 1).Trim().ToLowerInvariant()
}

function New-TargetResolution([bool]$shouldPublish, [string]$version, [string]$tag, [string]$targetSha, [string]$reason) {
    $isPreRelease = Test-PreReleaseVersion $version
    return [ordered]@{
        should_publish = $shouldPublish
        version        = $version
        tag            = $tag
        target_sha     = $targetSha
        prerelease     = $isPreRelease
        channel        = $(if ($isPreRelease) { 'prerelease' } else { 'stable' })
        reason         = $reason
    }
}

function Resolve-ReleaseTargetInfo {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
        throw 'git is required to resolve the release target.'
    }
    $headOut = & git -C $ProjectRoot rev-parse HEAD 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Could not resolve HEAD in $ProjectRoot."
    }
    $headSha = ($headOut | Select-Object -First 1).Trim().ToLowerInvariant()

    if ($EventName -eq 'workflow_dispatch') {
        $version = ''
        $tag = ''
        $targetSha = ''
        $reason = ''

        if (-not [string]::IsNullOrWhiteSpace($InputTag)) {
            $trimmedInput = $InputTag.Trim()
            if ($trimmedInput -cnotmatch '^v?(?<ver>\d+\.\d+\.\d+(?:-dev(?:\.[1-9]\d*)?)?)$') {
                throw "Invalid tag input '$InputTag'. Expected vx.y.z or vx.y.z-dev[.N] (for example v1.0.1-dev or v1.0.1)."
            }
            $version = $Matches['ver']
            $tag = "v$version"
            $tagCommit = Get-GitTagCommit $tag
            if ($null -ne $tagCommit) {
                $tagVersion = Get-GitCommitVersion $tagCommit
                if ($tagVersion -cne $version) {
                    throw "Tag $tag points to $tagCommit, whose src/Directory.Build.props version is $tagVersion."
                }
                $targetSha = $tagCommit
                $reason = "workflow_dispatch for existing tag $tag"
            } else {
                $headVersion = Get-GitCommitVersion $headSha
                if ($headVersion -cne $version) {
                    throw "Tag $tag does not exist in Git, and HEAD ($headSha) has version $headVersion rather than $version."
                }
                $targetSha = $headSha
                $reason = "workflow_dispatch for HEAD version $version"
            }
        } else {
            $version = Get-GitCommitVersion $headSha
            $tag = "v$version"
            $tagCommit = Get-GitTagCommit $tag
            if ($null -ne $tagCommit) {
                $tagVersion = Get-GitCommitVersion $tagCommit
                if ($tagVersion -cne $version) {
                    throw "Tag $tag points to $tagCommit, whose src/Directory.Build.props version is $tagVersion."
                }
                $targetSha = $tagCommit
            } else {
                $targetSha = $headSha
            }
            $reason = "workflow_dispatch default target $tag"
        }

        if (-not (Test-PreReleaseVersion $version) -and -not $AllowStable) {
            throw "Stable Latest release '$version' requires publish_stable=true (or -AllowStable). Only -dev prereleases publish without explicit stable confirmation."
        }

        return New-TargetResolution $true $version $tag $targetSha $reason
    }

    if ($GitRef -match '^refs/tags/(?<tag>.+)$') {
        $pushedTag = $Matches['tag']
        if ($pushedTag -cnotmatch '^v(?<ver>\d+\.\d+\.\d+(?:-dev(?:\.[1-9]\d*)?)?)$') {
            throw "Invalid release tag '$pushedTag'. Expected vx.y.z or vx.y.z-dev[.N]."
        }
        $version = $Matches['ver']
        $tagCommit = Get-GitTagCommit $pushedTag
        $targetSha = if ($null -ne $tagCommit) { $tagCommit } else { $headSha }
        $commitVersion = Get-GitCommitVersion $targetSha
        if ($commitVersion -cne $version) {
            throw "Tag $pushedTag points to commit $targetSha whose src/Directory.Build.props version is $commitVersion."
        }
        return New-TargetResolution $true $version $pushedTag $targetSha "tag push $pushedTag"
    }

    $headVersion = Get-GitCommitVersion $headSha
    $beforeVersion = $null
    if (-not [string]::IsNullOrWhiteSpace($BeforeSha) -and $BeforeSha.Trim() -notmatch '^0+$') {
        $trimmedBefore = $BeforeSha.Trim()
        & git -C $ProjectRoot cat-file -e "$trimmedBefore^{commit}" 2>$null
        if ($LASTEXITCODE -eq 0) {
            & git -C $ProjectRoot cat-file -e "${trimmedBefore}:src/Directory.Build.props" 2>$null
            if ($LASTEXITCODE -eq 0) {
                $beforeVersion = Get-GitCommitVersion $trimmedBefore
            }
        }
    }

    if ($beforeVersion -ceq $headVersion) {
        return New-TargetResolution $false $headVersion "v$headVersion" $headSha "src/Directory.Build.props version unchanged ($headVersion)"
    }

    if (-not (Test-PreReleaseVersion $headVersion)) {
        return New-TargetResolution $false $headVersion "v$headVersion" $headSha "stable version ($headVersion) does not auto-publish on branch push; push tag v$headVersion or run workflow_dispatch with publish_stable=true after explicit release approval"
    }

    $tag = "v$headVersion"
    $tagCommit = Get-GitTagCommit $tag
    if ($null -ne $tagCommit) {
        $tagVersion = Get-GitCommitVersion $tagCommit
        if ($tagVersion -cne $headVersion) {
            throw "Tag $tag already points to $tagCommit (version $tagVersion)."
        }
        & git -C $ProjectRoot merge-base --is-ancestor $tagCommit $headSha 2>$null
        if ($LASTEXITCODE -ne 0) {
            throw "Tag $tag already points to $tagCommit, which is not an ancestor of $headSha. Bump <Version> instead of moving an existing tag."
        }
        $targetSha = $tagCommit
    } else {
        $targetSha = $headSha
    }

    $transition = if ([string]::IsNullOrWhiteSpace($beforeVersion)) { "initial -> $headVersion" } else { "$beforeVersion -> $headVersion" }
    return New-TargetResolution $true $headVersion $tag $targetSha "prerelease version updated ($transition)"
}

function Get-ReleaseNotes([string]$version) {
    $changelogPath = Join-Path $ProjectRoot 'docs/CHANGELOG.md'
    if (-not (Test-Path -LiteralPath $changelogPath -PathType Leaf)) {
        throw "Changelog not found: $changelogPath"
    }
    $text = Get-Content -LiteralPath $changelogPath -Raw
    $escaped = [regex]::Escape($version)
    $headingCore = "(?:v?$escaped|\[v?$escaped\])"
    $pattern = "(?ms)^##[ \t]+$headingCore(?:[ \t]+-[ \t]*[^\r\n]*)?[ \t]*\r?\n(?<body>.*?)(?=^##[ \t]+|\z)"
    $match = [regex]::Match($text, $pattern)
    if (-not $match.Success) {
        throw "docs/CHANGELOG.md has no '## $version' release section."
    }
    $notes = $match.Groups['body'].Value.Trim()
    if ([string]::IsNullOrWhiteSpace($notes) -or $notes -notmatch '(?m)^[ \t]*[-*+][ \t]+\S') {
        throw "docs/CHANGELOG.md has no bullet entries under '## $version'."
    }
    return (($notes -replace "`r`n", "`n") + "`n")
}

function Get-ValidatedReleaseArchive([string]$version) {
    $distPath = Join-Path $ProjectRoot 'dist'
    $zipName = "$modName-$version.zip"
    $zipPath = Join-Path $distPath $zipName
    if (-not (Test-Path -LiteralPath $zipPath -PathType Leaf)) {
        throw "Release archive not found: $zipPath. Run scripts/Package.ps1 before publishing."
    }
    $item = Get-Item -LiteralPath $zipPath
    if ($item.Length -le 0) {
        throw "Release archive is empty: $zipPath"
    }

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $requiredEntries = @(
        "$modName/$modName.dll",
        "$modName/$modName.Core.dll",
        "$modName/LICENSE",
        "$modName/LGPL-3.0.txt"
    )
    $archive = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $entryNames = @($archive.Entries | ForEach-Object { $_.FullName -replace '\\', '/' })
        foreach ($required in $requiredEntries) {
            if ($required -cnotin $entryNames) {
                throw "Release archive $zipPath is missing required entry '$required'."
            }
        }
    } finally {
        $archive.Dispose()
    }

    $sha256 = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    return [ordered]@{
        Path   = $item.FullName
        Name   = $zipName
        Size   = [int64]$item.Length
        Sha256 = $sha256
    }
}

function New-GitHubHeaders([string]$token) {
    return @{
        Accept                 = 'application/vnd.github+json'
        Authorization          = "Bearer $token"
        'X-GitHub-Api-Version' = '2022-11-28'
        'User-Agent'           = "$modName-ReleasePublisher"
    }
}

function Invoke-GitHubJson([string]$method, [string]$uri, [hashtable]$headers, $payload = $null) {
    $params = @{
        Method  = $method
        Uri     = $uri
        Headers = $headers
    }
    if ($null -ne $payload) {
        $json = $payload | ConvertTo-Json -Depth 6 -Compress
        $params.Body = [System.Text.Encoding]::UTF8.GetBytes($json)
        $params.ContentType = 'application/json; charset=utf-8'
    }
    return Invoke-RestMethod @params
}

function Get-PublishedReleaseByTag([string]$repo, [string]$tag, [hashtable]$headers) {
    $escapedTag = [uri]::EscapeDataString($tag)
    try {
        return Invoke-GitHubJson 'Get' "$ApiBaseUrl/repos/$repo/releases/tags/$escapedTag" $headers
    } catch {
        $statusCode = $null
        if ($null -ne $_.Exception.Response) {
            $statusCode = [int]$_.Exception.Response.StatusCode
        }
        if ($statusCode -eq 404 -or $_.Exception.Message -match '\b404\b|Not Found') {
            return $null
        }
        throw
    }
}

if ($ResolveGameRoot) {
    Write-Output (Resolve-CasualtiesUnknownGameRoot)
    return
}

if ($ResolveTarget) {
    $targetInfo = Resolve-ReleaseTargetInfo
    if ($WriteGitHubOutput) {
        if ([string]::IsNullOrWhiteSpace($env:GITHUB_OUTPUT)) {
            throw 'GITHUB_OUTPUT is not set for -WriteGitHubOutput.'
        }
        $lines = @(
            "should_publish=$($targetInfo.should_publish.ToString().ToLowerInvariant())",
            "version=$($targetInfo.version)",
            "tag=$($targetInfo.tag)",
            "target_sha=$($targetInfo.target_sha)",
            "prerelease=$($targetInfo.prerelease.ToString().ToLowerInvariant())",
            "channel=$($targetInfo.channel)"
        )
        Add-Content -LiteralPath $env:GITHUB_OUTPUT -Value ($lines -join "`n") -Encoding utf8NoBOM
    }
    Write-Output ($targetInfo | ConvertTo-Json -Depth 4)
    return
}

$version = Get-ProjectVersion
$isPreRelease = Test-PreReleaseVersion $version
$channel = if ($isPreRelease) { 'prerelease' } else { 'stable' }
$tag = "v$version"
$title = "$releaseTitlePrefix v$version"
$notes = Get-ReleaseNotes $version
$archiveInfo = Get-ValidatedReleaseArchive $version

$createdTempOutput = $false
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path ([IO.Path]::GetTempPath()) ('uit-release-' + [guid]::NewGuid().ToString('N'))
    $createdTempOutput = $true
} else {
    $OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

try {
    $notesPath = Join-Path $OutputDirectory 'notes.md'
    Set-Content -LiteralPath $notesPath -Value $notes -Encoding utf8NoBOM -NoNewline

    $summary = [ordered]@{
        version     = $version
        tag         = $tag
        title       = $title
        notes       = $notes
        notesFile   = $notesPath
        asset       = $archiveInfo.Path
        assetName   = $archiveInfo.Name
        assetSize   = $archiveInfo.Size
        sha256      = $archiveInfo.Sha256
        target      = $Target
        repository  = $Repository
        draft       = $false
        prerelease  = $isPreRelease
        make_latest = $(if ($isPreRelease) { 'false' } else { 'true' })
        channel     = $channel
        public      = $true
    }

    if ($PrepareOnly) {
        Write-Output ($summary | ConvertTo-Json -Depth 6)
        return
    }

    if (-not $isPreRelease -and -not $AllowStable) {
        throw "Refusing to publish stable Latest release '$version' without -AllowStable. Automated releases must use a -dev prerelease version; formal Latest releases require explicit user approval."
    }

    $token = if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_TOKEN)) { $env:GITHUB_TOKEN } else { $env:GH_TOKEN }
    if ([string]::IsNullOrWhiteSpace($Target) -or $Target.Trim() -notmatch '^[0-9a-fA-F]{40}$') {
        throw 'A full 40-character commit SHA is required in -Target or GITHUB_SHA.'
    }
    if ([string]::IsNullOrWhiteSpace($Repository) -or $Repository.Trim() -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') {
        throw "Invalid GitHub repository '$Repository'. Set GITHUB_REPOSITORY or GH_REPO to owner/repository."
    }
    if ([string]::IsNullOrWhiteSpace($token)) {
        throw 'GITHUB_TOKEN or GH_TOKEN is required to create or update the GitHub Release.'
    }
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
        throw 'git is required to verify existing release tags.'
    }

    $Target = $Target.Trim().ToLowerInvariant()
    $Repository = $Repository.Trim()

    $existingTagCommit = Get-GitTagCommit $tag
    if ($null -ne $existingTagCommit -and $existingTagCommit -cne $Target) {
        throw "Tag $tag already points to $existingTagCommit, not $Target. Bump <Version> instead of moving a published release tag."
    }

    $headers = New-GitHubHeaders $token
    $existing = Get-PublishedReleaseByTag $Repository $tag $headers
    $recentReleases = @(Invoke-GitHubJson 'Get' "$ApiBaseUrl/repos/$Repository/releases?per_page=100" $headers)

    if ($null -eq $existing) {
        $existing = $recentReleases | Where-Object { $_.tag_name -ceq $tag } | Select-Object -First 1
    }

    if ($isPreRelease) {
        $makeLatest = 'false'
    } else {
        $makeLatest = 'true'
        $currentCoreSemVer = Get-CoreSemVer $version
        foreach ($item in $recentReleases) {
            if ($null -eq $item -or [bool]$item.draft -or [bool]$item.prerelease -or $item.tag_name -ceq $tag) {
                continue
            }
            if ([string]$item.tag_name -cmatch '^v?(?<other>\d+\.\d+\.\d+)$') {
                if ([version]$Matches['other'] -gt $currentCoreSemVer) {
                    $makeLatest = 'false'
                    break
                }
            }
        }
    }

    if ($null -eq $existing) {
        $createPayload = [ordered]@{
            tag_name         = $tag
            target_commitish = $Target
            name             = $title
            body             = $notes
            draft            = $false
            prerelease       = $isPreRelease
            make_latest      = $makeLatest
        }
        $release = Invoke-GitHubJson 'Post' "$ApiBaseUrl/repos/$Repository/releases" $headers $createPayload
        $action = 'Created'
    } else {
        $updatePayload = [ordered]@{}
        if ([bool]$existing.draft) {
            $updatePayload.tag_name = $tag
            $updatePayload.target_commitish = $Target
        }
        $updatePayload.name = $title
        $updatePayload.body = $notes
        $updatePayload.draft = $false
        $updatePayload.prerelease = $isPreRelease
        $updatePayload.make_latest = $makeLatest

        $release = Invoke-GitHubJson 'Patch' "$ApiBaseUrl/repos/$Repository/releases/$($existing.id)" $headers $updatePayload
        $action = 'Updated'
    }

    $releaseId = [string]$release.id
    if ($releaseId -notmatch '^\d+$') {
        throw 'GitHub API did not return a numeric release id.'
    }

    $currentAssets = @(Invoke-GitHubJson 'Get' "$ApiBaseUrl/repos/$Repository/releases/$releaseId/assets?per_page=100" $headers)
    foreach ($oldAsset in $currentAssets) {
        if ($null -ne $oldAsset -and $oldAsset.name -ceq $archiveInfo.Name) {
            Invoke-GitHubJson 'Delete' "$ApiBaseUrl/repos/$Repository/releases/assets/$($oldAsset.id)" $headers | Out-Null
        }
    }

    $uploadBase = ([string]$release.upload_url) -replace '\{\?.*\}$', ''
    if ([string]::IsNullOrWhiteSpace($uploadBase)) {
        $uploadsRoot = $ApiBaseUrl -replace '://api\.github\.com\b', '://uploads.github.com'
        $uploadBase = "$uploadsRoot/repos/$Repository/releases/$releaseId/assets"
    }
    $uploadUri = "${uploadBase}?name=$([uri]::EscapeDataString($archiveInfo.Name))"
    Invoke-RestMethod -Method Post -Uri $uploadUri -Headers $headers -ContentType 'application/zip' -InFile $archiveInfo.Path | Out-Null

    $published = Invoke-GitHubJson 'Get' "$ApiBaseUrl/repos/$Repository/releases/$releaseId" $headers
    if ($published.tag_name -cne $tag -or $published.name -cne $title -or [bool]$published.draft -or ([bool]$published.prerelease -ne $isPreRelease)) {
        $expectedKind = if ($isPreRelease) { 'public pre-release' } else { 'public stable release' }
        throw "GitHub Release $tag was not saved as a $expectedKind with title '$title'."
    }
    $publishedBody = ([string]$published.body).Replace("`r`n", "`n").TrimEnd()
    if ($publishedBody -cne $notes.TrimEnd()) {
        throw "GitHub Release $tag body does not match docs/CHANGELOG.md."
    }
    $uploadedAsset = @($published.assets) | Where-Object { $_.name -ceq $archiveInfo.Name } | Select-Object -First 1
    if ($null -eq $uploadedAsset) {
        throw "GitHub Release $tag is missing uploaded asset '$($archiveInfo.Name)'."
    }
    if ($null -ne $uploadedAsset.size -and [int64]$uploadedAsset.size -ne $archiveInfo.Size) {
        throw "Uploaded asset '$($archiveInfo.Name)' size ($($uploadedAsset.size)) does not match local archive size ($($archiveInfo.Size))."
    }
    if (-not [string]::IsNullOrWhiteSpace([string]$uploadedAsset.state) -and [string]$uploadedAsset.state -cne 'uploaded') {
        throw "Uploaded asset '$($archiveInfo.Name)' is in unexpected state '$($uploadedAsset.state)'."
    }

    $releaseLabel = if ($isPreRelease) { 'GitHub Pre-release' } else { 'public GitHub Latest Release' }
    Write-Output "$action ${releaseLabel}: $title ($tag)"
    Write-Output "URL: $($published.html_url)"
    Write-Output "Asset: $($archiveInfo.Name) ($($archiveInfo.Size) bytes, sha256=$($archiveInfo.Sha256))"
} finally {
    if ($createdTempOutput -and (Test-Path -LiteralPath $OutputDirectory)) {
        Remove-Item -LiteralPath $OutputDirectory -Recurse -Force -ErrorAction SilentlyContinue
    }
}
