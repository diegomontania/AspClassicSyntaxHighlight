# Dev loop: builds the VSIX with Visual Studio's MSBuild (VSSDK pipeline: generated
# pkgdef, VSIX v3 with catalog.json/manifest.json), deploys it to the Experimental
# instance and forces VS 2026 to rescan per-user extensions.
# 'dotnet build' compiles the code but cannot run the VSSDK deployment tasks.
param(
    [string]$Configuration = "Debug",
    [string]$InstanceId = "d608b307",
    [string]$RootSuffix = "Exp"
)

$ErrorActionPreference = "Stop"

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = (& $vswhere -all -prerelease -products * -format json | Out-String | ConvertFrom-Json) |
    Where-Object { $_.instanceId -eq $InstanceId }
if (-not $vs) { throw "Visual Studio instance '$InstanceId' not found" }

# Deploy overwrites the extension DLLs, which a running Experimental instance keeps locked.
$running = Get-CimInstance Win32_Process -Filter "Name = 'devenv.exe'" |
    Where-Object { $_.CommandLine -match "/rootsuffix\s+$RootSuffix\b" }
if ($running) { throw "Close the '$RootSuffix' instance first (devenv pid $($running.ProcessId))" }

$msbuild = Join-Path $vs.installationPath "MSBuild\Current\Bin\amd64\MSBuild.exe"
& $msbuild (Join-Path $PSScriptRoot "AspClassic.Vsix\AspClassic.Vsix.csproj") -restore -nologo -v:m `
    "-p:Configuration=$Configuration" `
    "-p:DeployExtension=true" `
    "-p:DeployTargetInstanceId=$InstanceId" `
    "-p:VSSDKTargetPlatformRegRootSuffix=$RootSuffix"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# The VSSDK 17.14 deploy copies the files and enables the extension, but VS 2026 only
# refreshes its per-user extension list (ExtensionMetadata2.0.mpack) and the MEF cache
# when this marker changes. Without the touch, a new extension never loads and a
# changed one keeps its stale MEF part definitions.
$major = $vs.installationVersion.Split('.')[0]
$hive = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$major.0_$InstanceId$RootSuffix"
$marker = Join-Path $hive "Extensions\extensions.configurationchanged"
if (-not (Test-Path $marker)) { New-Item -ItemType File -Path $marker | Out-Null }
(Get-Item $marker).LastWriteTime = Get-Date

# The marker refreshes the extension list but NOT the MEF catalog list
# (ComponentModelCache\*.catalogs): after an extension is disabled/removed and
# re-enabled, VS keeps composing without its MEF parts. Clearing the cache
# forces a full MEF rescan on next boot (first boot after clearing is slower).
Remove-Item (Join-Path $hive "ComponentModelCache\*") -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "Deployed to $RootSuffix; rescan marker touched and MEF cache cleared: $hive"
