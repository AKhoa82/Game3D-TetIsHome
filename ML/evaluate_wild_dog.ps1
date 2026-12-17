param([string]$RunId = 'wild-dog-search-v4', [int]$Episodes = 50, [switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
Set-Location $repo
$run = Join-Path $PSScriptRoot "results/$RunId"
$model = Join-Path $run 'WildDogSearch.onnx'
if (-not (Test-Path $model)) { throw "Model not found: $model" }
$player = Join-Path $PSScriptRoot 'builds/WildDogSearchEval.exe'
if (-not $SkipBuild) {
    $player = & (Join-Path $PSScriptRoot 'build_wild_dog.ps1') -Model $model
    $player = $player | Select-Object -Last 1
}
if (-not (Test-Path $player)) { throw "Evaluation player not found: $player" }
$logDirectory = Join-Path $PSScriptRoot 'logs'
New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
$results = @{}
foreach ($mode in @('baseline', 'model')) {
    $log = Join-Path $logDirectory "wilddog-$RunId-$mode.log"
    $arguments = @('-batchmode', '-nographics', "-logFile `"$log`"", "--wild-dog-eval=$Episodes")
    if ($mode -eq 'baseline') { $arguments += '--wild-dog-baseline' }
    $process = Start-Process -FilePath $player -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    $line = Get-Content $log | Select-String 'WILD_DOG_EVAL episodes=' | Select-Object -Last 1
    if (-not $line -or $line.Line -notmatch 'episodes=(\d+) found=(\d+) missed=(\d+) success_rate=([0-9.]+)') {
        throw "Evaluation $mode did not complete (exit $($process.ExitCode)); see $log"
    }
    $results[$mode] = [ordered]@{
        episodes = [int]$Matches[1]
        found = [int]$Matches[2]
        missed = [int]$Matches[3]
        success_rate = [double]$Matches[4]
        log = $log
    }
}
$scenarios = @{}
foreach ($mode in @('baseline', 'model')) {
    $scenarios[$mode] = @(Select-String 'WILD_DOG_START episode=' $results[$mode].log |
        Select-Object -First $Episodes | ForEach-Object Line)
    if ($scenarios[$mode].Count -ne $Episodes) { throw "Missing episode starts for $mode" }
}
if ([string]::Join('|', $scenarios['baseline']) -ne [string]::Join('|', $scenarios['model'])) {
    throw 'Baseline and model did not receive the same dog, target, and sound starts'
}
$summary = [ordered]@{
    run_id = $RunId
    baseline = $results['baseline']
    model = $results['model']
    matching_episode_starts = $true
    model_beats_baseline = $results['model'].found -gt $results['baseline'].found
}
$summary | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $run 'evaluation.json') -Encoding UTF8
$summary | ConvertTo-Json -Depth 4
