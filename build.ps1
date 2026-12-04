param(
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot 'src\LastCopy\LastCopy.csproj'
$publishDir = Join-Path $PSScriptRoot 'publish_out'
$outputExe = Join-Path $PSScriptRoot 'LastCopy.exe'

if (Test-Path $publishDir) {
    Remove-Item -Path $publishDir -Recurse -Force
}

$publishArgs = @(
    'publish', $project,
    '-c', 'Release',
    '-r', 'win-x64',
    '--self-contained', 'false',
    '-p:PublishSingleFile=true',
    '-p:RestoreIgnoreFailedSources=true',
    '-o', $publishDir
)
if ($NoRestore) {
    $publishArgs += '--no-restore'
}

& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$publishedExe = Join-Path $publishDir 'LastCopy.exe'
if (-not (Test-Path $publishedExe)) {
    throw "Published executable not found at $publishedExe"
}

Copy-Item -Path $publishedExe -Destination $outputExe -Force
Remove-Item -Path $publishDir -Recurse -Force

$item = Get-Item $outputExe
Write-Host ("Built {0} ({1:N0} bytes)" -f $item.FullName, $item.Length)
