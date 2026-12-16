param([string]$RunId = 'fire-discrete-v2', [switch]$Resume, [string]$InitializeFrom = '',
    [ValidateSet('auto','cpu','cuda')][string]$Device = 'auto',
    [string]$Player = 'ML/builds/FireTraining.exe', [int]$EpisodeOffset = 0, [int]$BasePort = 5005,
    [string]$Config = 'ML/config/FireEvacuation.yaml')
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$trainer = Join-Path $PSScriptRoot '.venv/Scripts/mlagents-learn.exe'
$previousCudaVisibility = $env:CUDA_VISIBLE_DEVICES
if ($Device -eq 'cpu') { $env:CUDA_VISIBLE_DEVICES = '-1' }
$selectedDevice = if ($Device -eq 'auto') { & (Join-Path $PSScriptRoot '.venv/Scripts/python.exe') -c "import torch; print('cuda' if torch.cuda.is_available() else 'cpu')" } else { $Device }
$arguments = @($Config, "--env=$Player",
    "--run-id=$RunId", '--results-dir=ML/results', '--seed=42817', "--torch-device=$selectedDevice", "--base-port=$BasePort", '--no-graphics')
if ($Resume) { $arguments += '--resume' }
if ($InitializeFrom) { $arguments += "--initialize-from=$InitializeFrom" }
$arguments += @('--env-args', '--fire-evacuation-training', '--burst-disable-compilation', '--evacuation-episode-offset', "$EpisodeOffset")
try {
    & $trainer @arguments
    $trainingExitCode = $LASTEXITCODE
} finally {
    $env:CUDA_VISIBLE_DEVICES = $previousCudaVisibility
}
exit $trainingExitCode
