# Builds the shaders, particle prefabs and wheels of the bodyshop and copies the bundle to Assets/fx/bodyshopfx.
$ErrorActionPreference = 'Stop'
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.32f1\Editor\Unity.exe'
$project = $PSScriptRoot
$log = Join-Path $project 'build.log'
$p = Start-Process -FilePath $unity -ArgumentList @('-batchmode', '-quit', '-projectPath', "`"$project`"",
    '-executeMethod', 'BuildBodyshopFx.Go', '-logFile', "`"$log`"") -PassThru -Wait
Select-String -Path $log -Pattern 'BS_|error CS|Shader error|An error occurred' | ForEach-Object { $_.Line } | Select-Object -Unique
Write-Output "exit $($p.ExitCode)"
exit $p.ExitCode
