[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$installRoot = [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot '.tools'))
$manifestPath = Join-Path $PSScriptRoot 'tool-versions.json'
$manifest = Get-Content -Raw -LiteralPath $manifestPath | ConvertFrom-Json

if (-not $installRoot.StartsWith($repositoryRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "The tool directory must remain inside the repository: $installRoot"
}

function Get-VerifiedArtifact {
    param(
        [Parameter(Mandatory)]
        [string] $Uri,

        [Parameter(Mandatory)]
        [string] $ExpectedSha256,

        [Parameter(Mandatory)]
        [string] $Destination
    )

    if (Test-Path -LiteralPath $Destination -PathType Leaf) {
        $existingHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $Destination).Hash
        if ($existingHash.Equals($ExpectedSha256, [System.StringComparison]::OrdinalIgnoreCase)) {
            Write-Host "Already verified: $Destination"
            return
        }

        throw "An existing artifact has an unexpected hash: $Destination"
    }

    $temporaryPath = "$Destination.download"
    if (Test-Path -LiteralPath $temporaryPath) {
        throw "A partial download already exists. Remove it after verifying the path: $temporaryPath"
    }

    Write-Host "Downloading $Uri"
    Invoke-WebRequest -UseBasicParsing -Uri $Uri -OutFile $temporaryPath

    $actualHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $temporaryPath).Hash
    if (-not $actualHash.Equals($ExpectedSha256, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Checksum mismatch for $Uri. Expected $ExpectedSha256 but received $actualHash."
    }

    Move-Item -LiteralPath $temporaryPath -Destination $Destination
    Write-Host "Verified SHA-256: $Destination"
}

New-Item -ItemType Directory -Force -Path $installRoot | Out-Null

$ytDlpDirectory = Join-Path $installRoot (Join-Path 'yt-dlp' $manifest.ytDlp.version)
New-Item -ItemType Directory -Force -Path $ytDlpDirectory | Out-Null
$ytDlpPath = Join-Path $ytDlpDirectory $manifest.ytDlp.fileName
Get-VerifiedArtifact -Uri $manifest.ytDlp.url -ExpectedSha256 $manifest.ytDlp.sha256 -Destination $ytDlpPath

$ffmpegParentDirectory = Join-Path $installRoot 'ffmpeg'
New-Item -ItemType Directory -Force -Path $ffmpegParentDirectory | Out-Null
$ffmpegArchivePath = Join-Path $ffmpegParentDirectory $manifest.ffmpeg.archiveName
Get-VerifiedArtifact -Uri $manifest.ffmpeg.url -ExpectedSha256 $manifest.ffmpeg.sha256 -Destination $ffmpegArchivePath

$ffmpegExtractDirectory = Join-Path $ffmpegParentDirectory $manifest.ffmpeg.version
if (-not (Test-Path -LiteralPath $ffmpegExtractDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $ffmpegExtractDirectory | Out-Null
    Expand-Archive -LiteralPath $ffmpegArchivePath -DestinationPath $ffmpegExtractDirectory
}

$ffmpegExecutables = @(Get-ChildItem -LiteralPath $ffmpegExtractDirectory -Recurse -File -Filter 'ffmpeg.exe')
$ffprobeExecutables = @(Get-ChildItem -LiteralPath $ffmpegExtractDirectory -Recurse -File -Filter 'ffprobe.exe')
if ($ffmpegExecutables.Count -ne 1 -or $ffprobeExecutables.Count -ne 1) {
    throw 'The FFmpeg archive did not contain exactly one ffmpeg.exe and one ffprobe.exe.'
}

$toolPaths = [ordered]@{
    ytDlp = $ytDlpPath
    ffmpeg = $ffmpegExecutables[0].FullName
    ffprobe = $ffprobeExecutables[0].FullName
}

$toolPathsPath = Join-Path $installRoot 'tool-paths.json'
$toolPaths | ConvertTo-Json | Set-Content -Encoding utf8 -LiteralPath $toolPathsPath

Write-Host "Tool paths written to $toolPathsPath"
Write-Output ($toolPaths | ConvertTo-Json -Compress)
