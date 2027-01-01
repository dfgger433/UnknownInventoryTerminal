# SPDX-License-Identifier: GPL-3.0-only
#Requires -Version 7.0
$ErrorActionPreference = 'Stop'

$projectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).ProviderPath
$publishScript = Join-Path $projectRoot 'scripts/Publish-GitHubRelease.ps1'
$testRoot = Join-Path ([IO.Path]::GetTempPath()) ('uit-publish-test-' + [guid]::NewGuid().ToString('N'))
$fixtureOutput = Join-Path $testRoot 'prepared'
$fixtureSucceeded = $false

$savedGithubToken = $env:GITHUB_TOKEN
$savedGhToken = $env:GH_TOKEN
$savedGithubRepo = $env:GITHUB_REPOSITORY
$savedGhRepo = $env:GH_REPO
$savedGithubOutput = $env:GITHUB_OUTPUT

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Write-FixtureFile([string]$root, [string]$relativePath, [string]$content) {
    $file = Join-Path $root $relativePath
    New-Item -ItemType Directory -Path (Split-Path -Parent $file) -Force | Out-Null
    Set-Content -LiteralPath $file -Value $content -Encoding utf8NoBOM -NoNewline
}

function Write-FixtureArchive([string]$root, [string]$version, [string[]]$entries = @(
    'UnknownInventoryTerminal/UnknownInventoryTerminal.dll',
    'UnknownInventoryTerminal/UnknownInventoryTerminal.Core.dll',
    'UnknownInventoryTerminal/LICENSE',
    'UnknownInventoryTerminal/LGPL-3.0.txt'
)) {
    $zipPath = Join-Path $root "dist/UnknownInventoryTerminal-$version.zip"
    New-Item -ItemType Directory -Path (Split-Path -Parent $zipPath) -Force | Out-Null
    if (Test-Path -LiteralPath $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force
    }
    $archive = [IO.Compression.ZipFile]::Open($zipPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entryName in $entries) {
            $entry = $archive.CreateEntry($entryName, [IO.Compression.CompressionLevel]::Optimal)
            $stream = $entry.Open()
            try {
                $bytes = [System.Text.Encoding]::UTF8.GetBytes("fixture:${entryName}:${version}")
                $stream.Write($bytes, 0, $bytes.Length)
            } finally {
                $stream.Dispose()
            }
        }
    } finally {
        $archive.Dispose()
    }
    return $zipPath
}

try {
    New-Item -ItemType Directory -Path $testRoot | Out-Null
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>1.0.1-dev</Version></PropertyGroup></Project>'
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 1.0.1-dev.2`n`n- 第二次开发版修复。`n`n## 1.0.1-dev`n`n- 首个开发版预发布。`n- 自动校验并上传 dist 发布压缩包。`n`n## 1.0.0`n`n- 正式版基线。`n"
    $zipPath = Write-FixtureArchive $testRoot '1.0.1-dev'

    # 1. PrepareOnly metadata and ZIP validation for -dev prerelease
    $prepared = (& $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput) -join "`n" | ConvertFrom-Json
    if ($prepared.version -ne '1.0.1-dev' -or $prepared.tag -ne 'v1.0.1-dev' -or $prepared.title -ne 'Unknown Inventory Terminal v1.0.1-dev') {
        throw "Unexpected prerelease identity: $($prepared | ConvertTo-Json -Compress)"
    }
    if ($prepared.draft -ne $false -or $prepared.prerelease -ne $true -or $prepared.make_latest -ne 'false' -or $prepared.channel -ne 'prerelease' -or $prepared.public -ne $true) {
        throw "Prepared dev release must be a public prerelease (make_latest=false): $($prepared | ConvertTo-Json -Compress)"
    }
    $expectedNotes = "- 首个开发版预发布。`n- 自动校验并上传 dist 发布压缩包。`n"
    if ($prepared.notes -ne $expectedNotes -or $prepared.notes -match '1\.0\.0|1\.0\.1-dev\.2|正式版基线|第二次开发版修复') {
        throw 'Prepared notes did not isolate the 1.0.1-dev changelog section.'
    }
    if ($prepared.assetName -ne 'UnknownInventoryTerminal-1.0.1-dev.zip') {
        throw "Unexpected asset name: $($prepared.assetName)"
    }

    # PrepareOnly for 1.0.1-dev.2 must isolate its own section
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>1.0.1-dev.2</Version></PropertyGroup></Project>'
    Write-FixtureArchive $testRoot '1.0.1-dev.2' | Out-Null
    $preparedDev2 = (& $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput) -join "`n" | ConvertFrom-Json
    if ($preparedDev2.version -ne '1.0.1-dev.2' -or $preparedDev2.prerelease -ne $true -or $preparedDev2.notes -ne "- 第二次开发版修复。`n") {
        throw "Prepared 1.0.1-dev.2 metadata mismatch: $($preparedDev2 | ConvertTo-Json -Compress)"
    }

    # PrepareOnly for stable 1.0.0 reports prerelease=false, make_latest=true
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>1.0.0</Version></PropertyGroup></Project>'
    Write-FixtureArchive $testRoot '1.0.0' | Out-Null
    $preparedStable = (& $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput) -join "`n" | ConvertFrom-Json
    if ($preparedStable.prerelease -ne $false -or $preparedStable.make_latest -ne 'true' -or $preparedStable.channel -ne 'stable') {
        throw "Prepared stable 1.0.0 metadata mismatch: $($preparedStable | ConvertTo-Json -Compress)"
    }

    # Missing required DLL entry inside ZIP must fail validation
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>1.0.1-dev</Version></PropertyGroup></Project>'
    Write-FixtureArchive $testRoot '1.0.1-dev' @('UnknownInventoryTerminal/LICENSE') | Out-Null
    try {
        & $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput | Out-Null
        throw 'Incomplete archive unexpectedly passed validation.'
    } catch {
        if ($_.Exception.Message -notmatch 'missing required entry') { throw }
    }
    Write-FixtureArchive $testRoot '1.0.1-dev' | Out-Null

    # Missing changelog section must fail validation
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 1.0.0`n`n- 正式版基线。`n"
    try {
        & $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput | Out-Null
        throw 'Missing changelog section unexpectedly passed validation.'
    } catch {
        if ($_.Exception.Message -notmatch "no '## 1\.0\.1-dev' release section") { throw }
    }

    # Reject invalid prerelease suffix (non-dev)
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>1.0.1-alpha</Version></PropertyGroup></Project>'
    try {
        & $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput | Out-Null
        throw 'Invalid prerelease suffix unexpectedly passed validation.'
    } catch {
        if ($_.Exception.Message -notmatch 'Expected x\.y\.z or x\.y\.z-dev') { throw }
    }
    Write-Output 'PASS offline metadata extraction, -dev/stable channel classification, and ZIP archive validation'

    # 2. ResolveTarget tests across master push, stable skip guard, dev bump, tag push, and workflow_dispatch
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>0.8.0</Version></PropertyGroup></Project>'
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 0.8.0`n`n- 旧版基线。`n"
    & git -C $testRoot init --quiet
    & git -C $testRoot config user.name 'Release Test'
    & git -C $testRoot config user.email 'release-test@example.invalid'
    & git -C $testRoot add src docs
    & git -C $testRoot commit --quiet -m 'chore: baseline 0.8.0'
    $commit080 = (& git -C $testRoot rev-parse HEAD).Trim().ToLowerInvariant()

    # Switching to stable 1.0.0 on master MUST NOT auto-publish Latest
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>1.0.0</Version></PropertyGroup></Project>'
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 1.0.0`n`n- 进入 1.0.0 版本基线。`n`n## 0.8.0`n`n- 旧版基线。`n"
    & git -C $testRoot add src docs
    & git -C $testRoot commit --quiet -m 'chore: enter 1.0.0 baseline'
    $commit100 = (& git -C $testRoot rev-parse HEAD).Trim().ToLowerInvariant()

    $stablePush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/heads/master' -BeforeSha $commit080) -join "`n" | ConvertFrom-Json
    if ($stablePush.should_publish -ne $false -or $stablePush.prerelease -ne $false -or $stablePush.channel -ne 'stable') {
        throw "Stable version bump on master must NOT auto-publish: $($stablePush | ConvertTo-Json -Compress)"
    }

    # workflow_dispatch on stable 1.0.0 without -AllowStable must fail
    try {
        & $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'workflow_dispatch' -GitRef 'refs/heads/master' | Out-Null
        throw 'workflow_dispatch for stable 1.0.0 unexpectedly succeeded without -AllowStable.'
    } catch {
        if ($_.Exception.Message -notmatch 'publish_stable=true') { throw }
    }

    # workflow_dispatch on stable 1.0.0 WITH -AllowStable must succeed as stable
    $dispatchStable = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'workflow_dispatch' -GitRef 'refs/heads/master' -AllowStable) -join "`n" | ConvertFrom-Json
    if ($dispatchStable.should_publish -ne $true -or $dispatchStable.version -ne '1.0.0' -or $dispatchStable.prerelease -ne $false -or $dispatchStable.channel -ne 'stable') {
        throw "workflow_dispatch with -AllowStable did not resolve 1.0.0: $($dispatchStable | ConvertTo-Json -Compress)"
    }

    # Bump to 1.0.1-dev on master MUST auto-publish as prerelease
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>1.0.1-dev</Version></PropertyGroup></Project>'
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 1.0.1-dev`n`n- 开发版修复。`n`n## 1.0.0`n`n- 进入 1.0.0 版本基线。`n"
    & git -C $testRoot add src docs
    & git -C $testRoot commit --quiet -m 'fix: dev prerelease 1.0.1-dev'
    $commit101Dev = (& git -C $testRoot rev-parse HEAD).Trim().ToLowerInvariant()
    & git -C $testRoot tag v1.0.1-dev $commit101Dev

    $devPush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/heads/master' -BeforeSha $commit100) -join "`n" | ConvertFrom-Json
    if ($devPush.should_publish -ne $true -or $devPush.version -ne '1.0.1-dev' -or $devPush.tag -ne 'v1.0.1-dev' -or $devPush.prerelease -ne $true -or $devPush.channel -ne 'prerelease' -or $devPush.target_sha -ne $commit101Dev) {
        throw "Dev version bump push did not resolve 1.0.1-dev prerelease: $($devPush | ConvertTo-Json -Compress)"
    }

    # Doc-only push on master must skip publishing
    Write-FixtureFile $testRoot 'AGENTS.md' "# 协作规范`n"
    & git -C $testRoot add AGENTS.md
    & git -C $testRoot commit --quiet -m 'docs: update AGENTS.md without version bump'
    $commitDocs = (& git -C $testRoot rev-parse HEAD).Trim().ToLowerInvariant()

    $docPush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/heads/master' -BeforeSha $commit101Dev) -join "`n" | ConvertFrom-Json
    if ($docPush.should_publish -ne $false) {
        throw 'Doc-only push without version bump should not trigger a release build.'
    }

    # workflow_dispatch on 1.0.1-dev works without -AllowStable and resolves tagged commit
    $dispatchDev = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'workflow_dispatch' -GitRef 'refs/heads/master') -join "`n" | ConvertFrom-Json
    if ($dispatchDev.should_publish -ne $true -or $dispatchDev.tag -ne 'v1.0.1-dev' -or $dispatchDev.prerelease -ne $true -or $dispatchDev.target_sha -ne $commit101Dev) {
        throw "workflow_dispatch default dev backfill failed: $($dispatchDev | ConvertTo-Json -Compress)"
    }

    # Tag push v1.0.1-dev writes prerelease=true to GITHUB_OUTPUT
    $ghOutputFile = Join-Path $testRoot 'github-output.txt'
    $env:GITHUB_OUTPUT = $ghOutputFile
    $devTagPush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -WriteGitHubOutput -EventName 'push' -GitRef 'refs/tags/v1.0.1-dev') -join "`n" | ConvertFrom-Json
    if ($devTagPush.should_publish -ne $true -or $devTagPush.prerelease -ne $true -or $devTagPush.target_sha -ne $commit101Dev) {
        throw 'Tag push v1.0.1-dev did not resolve prerelease target.'
    }
    $ghOutContent = Get-Content -LiteralPath $ghOutputFile -Raw
    if ($ghOutContent -notmatch 'should_publish=true' -or $ghOutContent -notmatch 'tag=v1\.0\.1-dev' -or $ghOutContent -notmatch 'prerelease=true' -or $ghOutContent -notmatch 'channel=prerelease') {
        throw "Unexpected GITHUB_OUTPUT content: $ghOutContent"
    }

    # Consolidating into formal 1.0.1: master push skips, explicit v1.0.1 tag push publishes stable
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>1.0.1</Version></PropertyGroup></Project>'
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 1.0.1`n`n- 合并开发版全部修复并发布正式版。`n`n## 1.0.0`n`n- 进入 1.0.0 版本基线。`n"
    & git -C $testRoot add src docs
    & git -C $testRoot commit --quiet -m 'chore: release 1.0.1'
    $commit101 = (& git -C $testRoot rev-parse HEAD).Trim().ToLowerInvariant()
    & git -C $testRoot tag v1.0.1 $commit101

    $stableMasterPush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/heads/master' -BeforeSha $commitDocs) -join "`n" | ConvertFrom-Json
    if ($stableMasterPush.should_publish -ne $false) {
        throw 'Formal 1.0.1 commit on master must wait for explicit tag push or workflow_dispatch.'
    }

    $stableTagPush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/tags/v1.0.1') -join "`n" | ConvertFrom-Json
    if ($stableTagPush.should_publish -ne $true -or $stableTagPush.version -ne '1.0.1' -or $stableTagPush.prerelease -ne $false -or $stableTagPush.channel -ne 'stable' -or $stableTagPush.target_sha -ne $commit101) {
        throw "Explicit tag push v1.0.1 did not resolve stable release: $($stableTagPush | ConvertTo-Json -Compress)"
    }

    # Mismatched tag must fail
    & git -C $testRoot tag v1.9.9-dev $commit101
    try {
        & $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/tags/v1.9.9-dev' | Out-Null
        throw 'Mismatched tag push unexpectedly succeeded.'
    } catch {
        if ($_.Exception.Message -notmatch 'version is 1\.0\.1') { throw }
    }
    Write-Output 'PASS Git trigger target resolution (dev auto-publish, stable branch guard, tag push, workflow_dispatch confirmation)'

    # 3. Simulated GitHub REST API tests
    $zip101Dev = Write-FixtureArchive $testRoot '1.0.1-dev'
    $zip101DevSize = (Get-Item -LiteralPath $zip101Dev).Length
    $zip101 = Write-FixtureArchive $testRoot '1.0.1'
    $zip101Size = (Get-Item -LiteralPath $zip101).Length
    $env:GITHUB_TOKEN = 'fixture-token'
    $env:GITHUB_REPOSITORY = 'dfgger433/UnknownInventoryTerminal'
    $env:GH_TOKEN = $null
    $env:GH_REPO = $null

    $mockState = @{
        Mode          = 'new-dev'
        ActiveTag     = 'v1.0.1-dev'
        ActiveAsset   = 'UnknownInventoryTerminal-1.0.1-dev.zip'
        ActiveSize    = $zip101DevSize
        ActiveNotes   = "- 开发版修复。`n"
        LastPayload   = $null
        DeletedAssets = [System.Collections.Generic.List[int]]::new()
        UploadedFile  = $null
        UploadedUri   = $null
        Calls         = [System.Collections.Generic.List[string]]::new()
    }

    function global:Invoke-RestMethod {
        param(
            [string]$Method = 'Get',
            [string]$Uri,
            [hashtable]$Headers,
            $Body,
            [string]$ContentType,
            [string]$InFile
        )
        $mockState.Calls.Add("$($Method.ToUpperInvariant()) $Uri")
        $tagNow = $mockState.ActiveTag
        $assetNow = $mockState.ActiveAsset
        $sizeNow = $mockState.ActiveSize
        $notesNow = $mockState.ActiveNotes

        if ($Method -ieq 'Get' -and $Uri -eq "https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/tags/$tagNow") {
            if ($mockState.Mode -eq 'published') {
                return [pscustomobject]@{
                    id         = 202
                    tag_name   = $tagNow
                    name       = "Unknown Inventory Terminal $tagNow"
                    draft      = $false
                    prerelease = ($tagNow -match '-dev')
                    body       = 'old notes'
                    upload_url = 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/202/assets{?name,label}'
                }
            }
            throw 'Response status code does not indicate success: 404 (Not Found).'
        }

        if ($Method -ieq 'Get' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases?per_page=100') {
            if ($mockState.Mode -eq 'draft') {
                return @(
                    [pscustomobject]@{
                        id         = 202
                        tag_name   = $tagNow
                        name       = "Draft $tagNow"
                        draft      = $true
                        prerelease = $true
                        body       = 'draft notes'
                        upload_url = 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/202/assets{?name,label}'
                    }
                )
            }
            return @(
                [pscustomobject]@{
                    id         = 200
                    tag_name   = 'v1.0.0'
                    name       = 'Unknown Inventory Terminal v1.0.0'
                    draft      = $false
                    prerelease = $false
                },
                [pscustomobject]@{
                    id         = 201
                    tag_name   = 'v2.0.0-dev'
                    name       = 'Unknown Inventory Terminal v2.0.0-dev'
                    draft      = $false
                    prerelease = $true
                }
            )
        }

        if ($Method -ieq 'Post' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases') {
            $jsonText = [System.Text.Encoding]::UTF8.GetString([byte[]]$Body)
            $mockState.LastPayload = $jsonText | ConvertFrom-Json
            return [pscustomobject]@{
                id         = 202
                tag_name   = $mockState.LastPayload.tag_name
                name       = $mockState.LastPayload.name
                draft      = $mockState.LastPayload.draft
                prerelease = $mockState.LastPayload.prerelease
                body       = $mockState.LastPayload.body
                html_url   = "https://github.com/dfgger433/UnknownInventoryTerminal/releases/tag/$tagNow"
                upload_url = 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/202/assets{?name,label}'
            }
        }

        if ($Method -ieq 'Patch' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/202') {
            $jsonText = [System.Text.Encoding]::UTF8.GetString([byte[]]$Body)
            $mockState.LastPayload = $jsonText | ConvertFrom-Json
            return [pscustomobject]@{
                id         = 202
                tag_name   = $tagNow
                name       = $mockState.LastPayload.name
                draft      = $mockState.LastPayload.draft
                prerelease = $mockState.LastPayload.prerelease
                body       = $mockState.LastPayload.body
                html_url   = "https://github.com/dfgger433/UnknownInventoryTerminal/releases/tag/$tagNow"
                upload_url = 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/202/assets{?name,label}'
            }
        }

        if ($Method -ieq 'Get' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/202/assets?per_page=100') {
            if ($mockState.Mode -in @('draft', 'published')) {
                return @(
                    [pscustomobject]@{ id = 555; name = $assetNow }
                )
            }
            return @()
        }

        if ($Method -ieq 'Delete' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/assets/555') {
            $mockState.DeletedAssets.Add(555)
            return $null
        }

        if ($Method -ieq 'Post' -and $Uri -like 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/202/assets?name=*') {
            $mockState.UploadedUri = $Uri
            $mockState.UploadedFile = $InFile
            return [pscustomobject]@{ id = 556; name = $assetNow; size = $sizeNow; state = 'uploaded' }
        }

        if ($Method -ieq 'Get' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/202') {
            return [pscustomobject]@{
                id         = 202
                tag_name   = $tagNow
                name       = $mockState.LastPayload.name
                draft      = $mockState.LastPayload.draft
                prerelease = $mockState.LastPayload.prerelease
                body       = $notesNow
                html_url   = "https://github.com/dfgger433/UnknownInventoryTerminal/releases/tag/$tagNow"
                assets     = @(
                    [pscustomobject]@{ id = 556; name = $assetNow; size = $sizeNow; state = 'uploaded' }
                )
            }
        }

        throw "Unexpected REST API call: $Method $Uri"
    }

    # 3a. Create new -dev Pre-release (works without -AllowStable; sets prerelease=true, make_latest=false)
    & git -C $testRoot checkout --quiet $commit101Dev
    & $publishScript -ProjectRoot $testRoot -Target $commit101Dev -ExpectedVersion '1.0.1-dev' -OutputDirectory $fixtureOutput | Out-Null
    if ($mockState.LastPayload.draft -ne $false -or $mockState.LastPayload.prerelease -ne $true -or $mockState.LastPayload.make_latest -ne 'false') {
        throw "Dev release must set draft=false, prerelease=true, make_latest=false: $($mockState.LastPayload | ConvertTo-Json -Compress)"
    }
    if ($mockState.LastPayload.tag_name -ne 'v1.0.1-dev' -or $mockState.LastPayload.name -ne 'Unknown Inventory Terminal v1.0.1-dev' -or $mockState.LastPayload.target_commitish -ne $commit101Dev) {
        throw 'New dev prerelease payload identity fields did not match.'
    }
    if ($mockState.UploadedUri -notlike '*?name=UnknownInventoryTerminal-1.0.1-dev.zip') {
        throw "Unexpected dev asset upload URI: $($mockState.UploadedUri)"
    }

    # 3b. Refusing formal 1.0.1 release without -AllowStable
    & git -C $testRoot checkout --quiet master
    $mockState.Mode = 'new-stable'
    $mockState.ActiveTag = 'v1.0.1'
    $mockState.ActiveAsset = 'UnknownInventoryTerminal-1.0.1.zip'
    $mockState.ActiveSize = $zip101Size
    $mockState.ActiveNotes = "- 合并开发版全部修复并发布正式版。`n"
    try {
        & $publishScript -ProjectRoot $testRoot -Target $commit101 -ExpectedVersion '1.0.1' -OutputDirectory $fixtureOutput | Out-Null
        throw 'Stable release unexpectedly published without -AllowStable.'
    } catch {
        if ($_.Exception.Message -notmatch '-AllowStable') { throw }
    }

    # 3c. Publishing formal 1.0.1 Latest release WITH -AllowStable ignores higher 2.0.0-dev prerelease for make_latest
    & $publishScript -ProjectRoot $testRoot -Target $commit101 -ExpectedVersion '1.0.1' -AllowStable -OutputDirectory $fixtureOutput | Out-Null
    if ($mockState.LastPayload.draft -ne $false -or $mockState.LastPayload.prerelease -ne $false -or $mockState.LastPayload.make_latest -ne 'true') {
        throw "Formal release must set draft=false, prerelease=false, make_latest=true: $($mockState.LastPayload | ConvertTo-Json -Compress)"
    }
    if ($mockState.LastPayload.tag_name -ne 'v1.0.1' -or $mockState.LastPayload.name -ne 'Unknown Inventory Terminal v1.0.1') {
        throw 'Formal release payload identity fields did not match.'
    }

    # 3d. Promote existing draft release to formal Latest and replace existing asset
    $mockState.Mode = 'draft'
    $mockState.DeletedAssets.Clear()
    & $publishScript -ProjectRoot $testRoot -Target $commit101 -AllowStable -OutputDirectory $fixtureOutput | Out-Null
    if ($mockState.LastPayload.draft -ne $false -or $mockState.LastPayload.prerelease -ne $false -or $mockState.LastPayload.tag_name -ne 'v1.0.1' -or -not $mockState.DeletedAssets.Contains(555)) {
        throw 'Existing draft release was not promoted to formal Latest or old asset was not replaced.'
    }

    # 3e. Update existing published release in place without resending tag_name
    $mockState.Mode = 'published'
    $mockState.DeletedAssets.Clear()
    & $publishScript -ProjectRoot $testRoot -Target $commit101 -AllowStable -OutputDirectory $fixtureOutput | Out-Null
    if ($mockState.LastPayload.PSObject.Properties.Name -contains 'tag_name') {
        throw 'Updating an already-published release should not resend tag_name.'
    }
    if ($mockState.LastPayload.draft -ne $false -or $mockState.LastPayload.prerelease -ne $false -or -not $mockState.DeletedAssets.Contains(555)) {
        throw 'Existing published release update failed.'
    }

    Write-Output 'PASS GitHub Release REST API tests (dev prerelease, stable guard, formal Latest promotion, idempotent asset replacement)'
    $fixtureSucceeded = $true
} finally {
    $env:GITHUB_TOKEN = $savedGithubToken
    $env:GH_TOKEN = $savedGhToken
    $env:GITHUB_REPOSITORY = $savedGithubRepo
    $env:GH_REPO = $savedGhRepo
    $env:GITHUB_OUTPUT = $savedGithubOutput
    Remove-Item Function:\Invoke-RestMethod -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $testRoot) {
        $resolved = Get-Item -LiteralPath $testRoot -Force
        if ($resolved.FullName -eq $testRoot -and -not ($resolved.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            Remove-Item -LiteralPath $resolved.FullName -Recurse -Force
        }
    }
    if (-not $fixtureSucceeded -and $Error.Count -eq 0) {
        throw 'PublishGitHubRelease tests did not complete.'
    }
}
