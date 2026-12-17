param([string]$RunId = 'wild-dog-search-v1', [string]$Player = 'ML/builds/WildDogSearch.exe',
    [switch]$Resume, [ValidateSet('cpu','cuda')][string]$Device = 'cpu')
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$trainer = Join-Path $PSScriptRoot '.venv/Scripts/mlagents-learn.exe'
if (-not (Test-Path $trainer)) { throw 'Create ML/.venv and install ML/requirements.txt first.' }
if (-not (Test-Path $Player)) { throw "Build the WildDogSearch training scene to $Player first." }
# grpc_csharp_ext cannot load reliably from a Windows path containing non-ASCII characters.
$asciiBuild = Join-Path $env:TEMP 'wilddogtrain'
New-Item -ItemType Directory -Path $asciiBuild -Force | Out-Null
$sourceBuild = (Resolve-Path (Split-Path $Player -Parent)).Path
Copy-Item -Path (Join-Path $sourceBuild '*') -Destination $asciiBuild -Recurse -Force
$playerCopy = Join-Path $asciiBuild (Split-Path $Player -Leaf)
$arguments = @('ML/config/WildDogSearch.yaml', "--env=$playerCopy", "--run-id=$RunId",
    '--results-dir=ML/results', "--torch-device=$Device", '--no-graphics', '--timeout-wait=120')
if ($Resume) { $arguments += '--resume' }
& $trainer @arguments
exit $LASTEXITCODE
