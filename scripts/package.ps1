[CmdletBinding()]
param(
    [string]$Version,
    [switch]$SkipBuild,
    [string]$Configuration = 'Release',
    [string]$OutputDir = 'dist'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$configPath = Join-Path $root 'App.config'
$updateJsonPath = Join-Path $root 'Update.json'
$solutionPath = Join-Path $root 'GeekDesk.sln'

[xml]$cfg = Get-Content -Path $configPath -Raw
$configVersion = ($cfg.configuration.appSettings.add | Where-Object { $_.key -eq 'Version' }).value
$updateJson = Get-Content -Path $updateJsonPath -Raw | ConvertFrom-Json
$jsonVersion = $updateJson.version

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = $configVersion
}
if ($Version -ne $configVersion) {
    throw "version mismatch: argument=$Version, App.config=$configVersion"
}
if ($Version -ne $jsonVersion) {
    throw "version mismatch: App.config=$configVersion, Update.json=$jsonVersion"
}
Write-Host "packaging GeekDesk $Version"

function Find-MSBuild {
    $cmd = Get-Command msbuild.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $candidates = @(
        'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe'
    )
    foreach ($item in $candidates) {
        if (Test-Path $item) { return $item }
    }
    throw 'MSBuild not found, run this script from a Visual Studio developer prompt or install Build Tools'
}

if (-not $SkipBuild) {
    $msbuild = Find-MSBuild
    Write-Host "restoring packages"
    & $msbuild $solutionPath /t:Restore /p:RestorePackagesConfig=true /v:m
    if ($LASTEXITCODE -ne 0) { throw "restore failed with exit code $LASTEXITCODE" }

    Write-Host "building $Configuration"
    & $msbuild $solutionPath /t:Build /p:Configuration=$Configuration /v:m
    if ($LASTEXITCODE -ne 0) { throw "build failed with exit code $LASTEXITCODE" }
}

$source = Join-Path $root "bin\$Configuration"
if (-not (Test-Path (Join-Path $source 'GeekDesk.exe'))) {
    throw "build output not found: $source"
}

$distRoot = Join-Path $root $OutputDir
$stage = Join-Path $distRoot "GeekDesk-$Version"
$zipPath = Join-Path $distRoot "GeekDesk-$Version.zip"

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null

# Data is a runtime data file (no extension), logs/bak are runtime folders,
# Everything.db/日志是插件的运行时产物, 都不能进安装包
robocopy $source $stage /E /XD logs bak /XF Data *.pdb *.db *.db.tmp *.log /NFL /NDL /NJH /NJS /NP | Out-Null
$robocopyExit = $LASTEXITCODE
$global:LASTEXITCODE = 0
if ($robocopyExit -ge 8) { throw "robocopy failed with exit code $robocopyExit" }

foreach ($excluded in @('Data', 'logs', 'bak')) {
    $leaked = Join-Path $stage $excluded
    if (Test-Path $leaked) { throw "unexpected runtime folder in package: $leaked" }
}
$leakedDb = Get-ChildItem $stage -Recurse -File -Filter *.db -ErrorAction SilentlyContinue
if ($leakedDb) { throw "unexpected runtime database in package: $($leakedDb[0].FullName)" }

Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zipPath -CompressionLevel Optimal -Force

$sizeMb = [math]::Round((Get-Item $zipPath).Length / 1MB, 1)
Write-Host "package: $zipPath ($sizeMb MB)"
exit 0
