<#
.SYNOPSIS
    Tags the current commit v<version> and pushes the tag, which starts the NuGet publish workflow.

.EXAMPLE
    .\git-release.ps1 10.0.5
    .\git-release.ps1 v10.0.6-beta
    .\git-release.ps1 10.0.5 -WhatIf     # show what would happen without tagging or pushing
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Version
)

$ErrorActionPreference = 'Stop'

# accept "10.0.5" or "v10.0.5"
$Version = $Version.Trim() -replace '^v', ''
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') {
    throw "'$Version' is not a valid version. Use major.minor.patch, e.g. 10.0.5 or 10.0.5-beta."
}
$Tag = "v$Version"

Push-Location $PSScriptRoot
try {
    # uncommitted changes would not be part of the release
    if (git status --porcelain) {
        throw "There are uncommitted changes. Commit or stash them first."
    }

    git fetch --tags --quiet origin
    if ($LASTEXITCODE -ne 0) { throw "git fetch failed." }

    if (git tag --list $Tag) {
        throw "Tag $Tag already exists."
    }

    $branch = git rev-parse --abbrev-ref HEAD
    $commit = git log -1 --format='%h %s'
    if ($branch -ne 'main') {
        Write-Warning "You are on '$branch', not 'main'."
    }

    # the tag push sends the commit too, but warn so an unpushed commit isn't released by surprise
    if (-not (git branch -r --contains HEAD)) {
        Write-Warning "This commit has not been pushed to any remote branch yet."
    }

    Write-Host "Releasing $Tag from $branch at $commit"

    if ($PSCmdlet.ShouldProcess("$Tag on $commit", 'Create and push tag')) {
        git tag $Tag
        if ($LASTEXITCODE -ne 0) { throw "git tag failed." }

        git push origin $Tag
        if ($LASTEXITCODE -ne 0) {
            git tag -d $Tag | Out-Null
            throw "git push failed; the local tag $Tag was removed."
        }

        Write-Host "Pushed $Tag. The 'NuGet (Build & Publish)' workflow will publish $Version." -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
