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
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>0.7.1</Version></PropertyGroup></Project>'
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 0.7.1`n`n- 支持 GitHub Actions 自动创建并直接公开 Release。`n- 自动校验并上传 dist 发布压缩包。`n`n## 0.7.0`n`n- 旧版本记录。`n"
    $zipPath = Write-FixtureArchive $testRoot '0.7.1'

    # 1. PrepareOnly metadata and ZIP validation
    $prepared = (& $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput) -join "`n" | ConvertFrom-Json
    if ($prepared.version -ne '0.7.1' -or $prepared.tag -ne 'v0.7.1' -or $prepared.title -ne 'Unknown Inventory Terminal v0.7.1') {
        throw "Unexpected release identity: $($prepared | ConvertTo-Json -Compress)"
    }
    if ($prepared.draft -ne $false -or $prepared.prerelease -ne $false -or $prepared.public -ne $true) {
        throw 'Prepared release must be public (draft=false, prerelease=false).'
    }
    $expectedNotes = "- 支持 GitHub Actions 自动创建并直接公开 Release。`n- 自动校验并上传 dist 发布压缩包。`n"
    if ($prepared.notes -ne $expectedNotes -or $prepared.notes -match '0\.7\.0|旧版本记录') {
        throw 'Prepared notes did not isolate the 0.7.1 changelog section.'
    }
    if ($prepared.assetName -ne 'UnknownInventoryTerminal-0.7.1.zip') {
        throw "Unexpected asset name: $($prepared.assetName)"
    }

    # Missing required DLL entry inside ZIP must fail validation
    Write-FixtureArchive $testRoot '0.7.1' @('UnknownInventoryTerminal/LICENSE') | Out-Null
    try {
        & $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput | Out-Null
        throw 'Incomplete archive unexpectedly passed validation.'
    } catch {
        if ($_.Exception.Message -notmatch 'missing required entry') { throw }
    }
    $zipPath = Write-FixtureArchive $testRoot '0.7.1'

    # Missing changelog section must fail validation
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 0.7.0`n`n- 旧版本记录。`n"
    try {
        & $publishScript -ProjectRoot $testRoot -PrepareOnly -OutputDirectory $fixtureOutput | Out-Null
        throw 'Missing changelog section unexpectedly passed validation.'
    } catch {
        if ($_.Exception.Message -notmatch "no '## 0.7.1' release section") { throw }
    }
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 0.7.1`n`n- 支持 GitHub Actions 自动创建并直接公开 Release。`n- 自动校验并上传 dist 发布压缩包。`n`n## 0.7.0`n`n- 旧版本记录。`n"
    Write-Output 'PASS offline metadata extraction and ZIP archive validation'

    # 2. ResolveTarget tests across master push, doc-only push, tag push, and workflow_dispatch backfill
    & git -C $testRoot init --quiet
    & git -C $testRoot config user.name 'Release Test'
    & git -C $testRoot config user.email 'release-test@example.invalid'
    & git -C $testRoot add src docs
    & git -C $testRoot commit --quiet -m 'chore: release 0.7.1'
    $commit071 = (& git -C $testRoot rev-parse HEAD).Trim().ToLowerInvariant()
    & git -C $testRoot tag v0.7.1 $commit071

    Write-FixtureFile $testRoot 'AGENTS.md' "# 协作规范`n"
    & git -C $testRoot add AGENTS.md
    & git -C $testRoot commit --quiet -m 'docs: update AGENTS.md without version bump'
    $commitDocs = (& git -C $testRoot rev-parse HEAD).Trim().ToLowerInvariant()

    # Doc-only push on master must skip publishing
    $docPush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/heads/master' -BeforeSha $commit071) -join "`n" | ConvertFrom-Json
    if ($docPush.should_publish -ne $false) {
        throw 'Doc-only push without version bump should not trigger a release build.'
    }

    # workflow_dispatch on master with existing v0.7.1 tag must resolve to v0.7.1 tagged commit (backfill scenario)
    $dispatchDefault = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'workflow_dispatch' -GitRef 'refs/heads/master') -join "`n" | ConvertFrom-Json
    if ($dispatchDefault.should_publish -ne $true -or $dispatchDefault.tag -ne 'v0.7.1' -or $dispatchDefault.target_sha -ne $commit071) {
        throw "workflow_dispatch default backfill did not resolve to tagged commit ${commit071}: $($dispatchDefault | ConvertTo-Json -Compress)"
    }

    $dispatchExplicit = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'workflow_dispatch' -GitRef 'refs/heads/master' -InputTag 'v0.7.1') -join "`n" | ConvertFrom-Json
    if ($dispatchExplicit.should_publish -ne $true -or $dispatchExplicit.target_sha -ne $commit071) {
        throw 'workflow_dispatch explicit v0.7.1 backfill did not resolve to tagged commit.'
    }

    # Version bump commit on master must trigger publishing
    Write-FixtureFile $testRoot 'src/Directory.Build.props' '<Project><PropertyGroup><Version>0.7.2</Version></PropertyGroup></Project>'
    Write-FixtureFile $testRoot 'docs/CHANGELOG.md' "# 更新记录`n`n## 0.7.2`n`n- 新版本修复。`n`n## 0.7.1`n`n- 支持 GitHub Actions 自动创建并直接公开 Release。`n- 自动校验并上传 dist 发布压缩包。`n"
    & git -C $testRoot add src docs
    & git -C $testRoot commit --quiet -m 'chore: release 0.7.2'
    $commit072 = (& git -C $testRoot rev-parse HEAD).Trim().ToLowerInvariant()

    $bumpPush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/heads/master' -BeforeSha $commitDocs) -join "`n" | ConvertFrom-Json
    if ($bumpPush.should_publish -ne $true -or $bumpPush.version -ne '0.7.2' -or $bumpPush.tag -ne 'v0.7.2' -or $bumpPush.target_sha -ne $commit072) {
        throw "Version bump push did not resolve 0.7.2: $($bumpPush | ConvertTo-Json -Compress)"
    }

    # Tag push v0.7.2 must trigger publishing; mismatched tag must fail
    & git -C $testRoot tag v0.7.2 $commit072
    $ghOutputFile = Join-Path $testRoot 'github-output.txt'
    $env:GITHUB_OUTPUT = $ghOutputFile
    $tagPush = (& $publishScript -ProjectRoot $testRoot -ResolveTarget -WriteGitHubOutput -EventName 'push' -GitRef 'refs/tags/v0.7.2') -join "`n" | ConvertFrom-Json
    if ($tagPush.should_publish -ne $true -or $tagPush.target_sha -ne $commit072) {
        throw 'Tag push v0.7.2 did not resolve target commit.'
    }
    $ghOutContent = Get-Content -LiteralPath $ghOutputFile -Raw
    if ($ghOutContent -notmatch 'should_publish=true' -or $ghOutContent -notmatch 'tag=v0\.7\.2') {
        throw "Unexpected GITHUB_OUTPUT content: $ghOutContent"
    }

    & git -C $testRoot tag v0.9.9 $commit072
    try {
        & $publishScript -ProjectRoot $testRoot -ResolveTarget -EventName 'push' -GitRef 'refs/tags/v0.9.9' | Out-Null
        throw 'Mismatched tag push unexpectedly succeeded.'
    } catch {
        if ($_.Exception.Message -notmatch 'version is 0\.7\.2') { throw }
    }
    Write-Output 'PASS Git trigger target resolution (master bump, doc skip, tag push, workflow_dispatch backfill)'

    # 3. Simulated GitHub REST API tests (new public release, draft -> public promotion, idempotent asset replacement)
    $zip072 = Write-FixtureArchive $testRoot '0.7.2'
    $zip072Size = (Get-Item -LiteralPath $zip072).Length
    $env:GITHUB_TOKEN = 'fixture-token'
    $env:GITHUB_REPOSITORY = 'dfgger433/UnknownInventoryTerminal'
    $env:GH_TOKEN = $null
    $env:GH_REPO = $null

    $mockState = @{
        Mode           = 'new'
        LastPayload    = $null
        DeletedAssets  = [System.Collections.Generic.List[int]]::new()
        UploadedFile   = $null
        UploadedUri    = $null
        Calls          = [System.Collections.Generic.List[string]]::new()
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
        $expectedNotes072 = "- 新版本修复。`n"

        if ($Method -ieq 'Get' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/tags/v0.7.2') {
            if ($mockState.Mode -eq 'published') {
                return [pscustomobject]@{
                    id         = 102
                    tag_name   = 'v0.7.2'
                    name       = 'Unknown Inventory Terminal v0.7.2'
                    draft      = $false
                    prerelease = $false
                    body       = 'old notes'
                    upload_url = 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/102/assets{?name,label}'
                }
            }
            throw 'Response status code does not indicate success: 404 (Not Found).'
        }

        if ($Method -ieq 'Get' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases?per_page=100') {
            if ($mockState.Mode -eq 'draft') {
                return @(
                    [pscustomobject]@{
                        id         = 102
                        tag_name   = 'v0.7.2'
                        name       = 'Draft 0.7.2'
                        draft      = $true
                        prerelease = $false
                        body       = 'draft notes'
                        upload_url = 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/102/assets{?name,label}'
                    }
                )
            }
            return @(
                [pscustomobject]@{
                    id         = 101
                    tag_name   = 'v0.7.1'
                    name       = 'Unknown Inventory Terminal v0.7.1'
                    draft      = $false
                    prerelease = $false
                }
            )
        }

        if ($Method -ieq 'Post' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases') {
            $jsonText = [System.Text.Encoding]::UTF8.GetString([byte[]]$Body)
            $mockState.LastPayload = $jsonText | ConvertFrom-Json
            return [pscustomobject]@{
                id         = 102
                tag_name   = $mockState.LastPayload.tag_name
                name       = $mockState.LastPayload.name
                draft      = $mockState.LastPayload.draft
                prerelease = $mockState.LastPayload.prerelease
                body       = $mockState.LastPayload.body
                html_url   = 'https://github.com/dfgger433/UnknownInventoryTerminal/releases/tag/v0.7.2'
                upload_url = 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/102/assets{?name,label}'
            }
        }

        if ($Method -ieq 'Patch' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/102') {
            $jsonText = [System.Text.Encoding]::UTF8.GetString([byte[]]$Body)
            $mockState.LastPayload = $jsonText | ConvertFrom-Json
            return [pscustomobject]@{
                id         = 102
                tag_name   = 'v0.7.2'
                name       = $mockState.LastPayload.name
                draft      = $mockState.LastPayload.draft
                prerelease = $mockState.LastPayload.prerelease
                body       = $mockState.LastPayload.body
                html_url   = 'https://github.com/dfgger433/UnknownInventoryTerminal/releases/tag/v0.7.2'
                upload_url = 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/102/assets{?name,label}'
            }
        }

        if ($Method -ieq 'Get' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/102/assets?per_page=100') {
            if ($mockState.Mode -ne 'new') {
                return @(
                    [pscustomobject]@{ id = 555; name = 'UnknownInventoryTerminal-0.7.2.zip' }
                )
            }
            return @()
        }

        if ($Method -ieq 'Delete' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/assets/555') {
            $mockState.DeletedAssets.Add(555)
            return $null
        }

        if ($Method -ieq 'Post' -and $Uri -like 'https://uploads.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/102/assets?name=*') {
            $mockState.UploadedUri = $Uri
            $mockState.UploadedFile = $InFile
            return [pscustomobject]@{ id = 556; name = 'UnknownInventoryTerminal-0.7.2.zip'; size = $zip072Size; state = 'uploaded' }
        }

        if ($Method -ieq 'Get' -and $Uri -eq 'https://api.github.com/repos/dfgger433/UnknownInventoryTerminal/releases/102') {
            return [pscustomobject]@{
                id         = 102
                tag_name   = 'v0.7.2'
                name       = $mockState.LastPayload.name
                draft      = $mockState.LastPayload.draft
                prerelease = $mockState.LastPayload.prerelease
                body       = $expectedNotes072
                html_url   = 'https://github.com/dfgger433/UnknownInventoryTerminal/releases/tag/v0.7.2'
                assets     = @(
                    [pscustomobject]@{ id = 556; name = 'UnknownInventoryTerminal-0.7.2.zip'; size = $zip072Size; state = 'uploaded' }
                )
            }
        }

        throw "Unexpected REST API call: $Method $Uri"
    }

    # 3a. Create new public release
    & $publishScript -ProjectRoot $testRoot -Target $commit072 -ExpectedVersion '0.7.2' -OutputDirectory $fixtureOutput | Out-Null
    if ($mockState.LastPayload.draft -ne $false -or $mockState.LastPayload.prerelease -ne $false -or $mockState.LastPayload.make_latest -ne 'true') {
        throw 'New release must set draft=false, prerelease=false, make_latest=true.'
    }
    if ($mockState.LastPayload.tag_name -ne 'v0.7.2' -or $mockState.LastPayload.name -ne 'Unknown Inventory Terminal v0.7.2' -or $mockState.LastPayload.target_commitish -ne $commit072) {
        throw 'New release payload identity fields did not match.'
    }
    if ($mockState.UploadedUri -notlike '*?name=UnknownInventoryTerminal-0.7.2.zip') {
        throw "Unexpected asset upload URI: $($mockState.UploadedUri)"
    }

    # 3b. Promote existing draft release directly to public and replace existing asset
    $mockState.Mode = 'draft'
    $mockState.DeletedAssets.Clear()
    & $publishScript -ProjectRoot $testRoot -Target $commit072 -OutputDirectory $fixtureOutput | Out-Null
    if ($mockState.LastPayload.draft -ne $false -or $mockState.LastPayload.tag_name -ne 'v0.7.2' -or -not $mockState.DeletedAssets.Contains(555)) {
        throw 'Existing draft release was not promoted to public or old asset was not replaced.'
    }

    # 3c. Update existing published release in place without trying to recreate tag
    $mockState.Mode = 'published'
    $mockState.DeletedAssets.Clear()
    & $publishScript -ProjectRoot $testRoot -Target $commit072 -OutputDirectory $fixtureOutput | Out-Null
    if ($mockState.LastPayload.PSObject.Properties.Name -contains 'tag_name') {
        throw 'Updating an already-published release should not resend tag_name.'
    }
    if ($mockState.LastPayload.draft -ne $false -or -not $mockState.DeletedAssets.Contains(555)) {
        throw 'Existing published release update failed.'
    }

    Write-Output 'PASS public GitHub Release REST API create, draft-promotion, update, and asset upload'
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
