param([string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.7f1/Editor/Unity.exe',
    [string]$Model)
$ErrorActionPreference = 'Stop'

$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $PSScriptRoot '.local/WildDogTrainingProject'
$assets = Join-Path $project 'Assets/Project'
$log = Join-Path $PSScriptRoot 'logs/wilddog-build.log'

New-Item -ItemType Directory -Force -Path (Join-Path $assets 'Scripts/AI'), (Join-Path $assets 'Editor'), (Join-Path $project 'Packages'), (Join-Path $project 'ProjectSettings'), (Split-Path $log -Parent) | Out-Null
foreach ($name in @('WildDogSearchAgent', 'WildDogSearchTraining')) {
    Copy-Item (Join-Path $repo "TetIsHome/Assets/Project/Scripts/AI/$name.cs") (Join-Path $assets 'Scripts/AI') -Force
    Copy-Item (Join-Path $repo "TetIsHome/Assets/Project/Scripts/AI/$name.cs.meta") (Join-Path $assets 'Scripts/AI') -Force
}
$builder = Get-Content (Join-Path $repo 'TetIsHome/Assets/Project/Editor/WildDogSearchSceneBuilder.cs') -Raw
$builder.Replace('../ML/builds', '../../builds') | Set-Content (Join-Path $assets 'Editor/WildDogSearchSceneBuilder.cs') -Encoding UTF8
Copy-Item (Join-Path $repo 'TetIsHome/Assets/Project/Editor/WildDogSearchSceneBuilder.cs.meta') (Join-Path $assets 'Editor') -Force
$method = 'WildDogSearchSceneBuilder.BuildPlayer'
$player = Join-Path $PSScriptRoot 'builds/WildDogSearch.exe'
if ($Model) {
    $modelPath = (Resolve-Path $Model).Path
    $modelAssets = Join-Path $assets 'AI/WildDogSearch'
    New-Item -ItemType Directory -Force -Path $modelAssets | Out-Null
    Copy-Item -LiteralPath $modelPath -Destination (Join-Path $modelAssets 'WildDogSearch.onnx') -Force
    Copy-Item (Join-Path $PSScriptRoot 'WildDogSearchEvaluationBuilder.cs') (Join-Path $assets 'Editor') -Force
    $method = 'WildDogSearchEvaluationBuilder.BuildPlayer'
    $player = Join-Path $PSScriptRoot 'builds/WildDogSearchEval.exe'
}
$manifest = @'
{
  "dependencies": {
    "com.unity.ai.navigation": "2.0.9",
    "com.unity.ml-agents": "4.0.0",
    "com.unity.modules.ai": "1.0.0",
    "com.unity.modules.physics": "1.0.0"
  }
}
'@
[System.IO.File]::WriteAllText((Join-Path $project 'Packages/manifest.json'), $manifest, (New-Object System.Text.UTF8Encoding($false)))
Copy-Item (Join-Path $repo 'TetIsHome/ProjectSettings/ProjectVersion.txt') (Join-Path $project 'ProjectSettings') -Force

$arguments = @('-batchmode', '-nographics', '-quit', "-projectPath `"$project`"", '-executeMethod', $method, "-logFile `"$log`"")
$env:UNITY_BURST_DISABLE_COMPILATION = '1'
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
if ($process.ExitCode -ne 0 -or -not (Test-Path $player)) {
    throw "Wild dog build failed (Unity exit $($process.ExitCode)); see $log"
}
Write-Output $player
