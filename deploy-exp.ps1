# Dev loop: builds the VSIX and installs it into the Experimental instance with
# VSIXInstaller (the Extension Manager API). The VSSDK deploy target defaults
# DeployExtension=true and copies the extension to
# Extensions\<Publisher>\<Name>\<Version>; in VS 2026 that copy is not registered
# by the Extension Manager and, when it coexists with the VSIXInstaller copy
# (same extension ID), VS drops both from the MEF catalog. So the build does not
# deploy; installation is explicit here.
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

# The installer overwrites the extension DLLs, which a running Experimental
# instance keeps locked.
$running = Get-CimInstance Win32_Process -Filter "Name = 'devenv.exe'" |
    Where-Object { $_.CommandLine -match "/rootsuffix\s+$RootSuffix\b" }
if ($running) { throw "Close the '$RootSuffix' instance first (devenv pid $($running.ProcessId))" }

$msbuild = Join-Path $vs.installationPath "MSBuild\Current\Bin\amd64\MSBuild.exe"
& $msbuild (Join-Path $PSScriptRoot "AspClassic.Vsix\AspClassic.Vsix.csproj") -restore -nologo -v:m `
    "-p:Configuration=$Configuration" `
    "-p:DeployExtension=false"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$vsix = Join-Path $PSScriptRoot "AspClassic.Vsix\bin\$Configuration\net48\AspClassic.Vsix.vsix"
if (-not (Test-Path $vsix)) { throw "VSIX not generated: $vsix" }

$installer = Join-Path $vs.installationPath "Common7\IDE\VSIXInstaller.exe"
$extensionId = "AspClassicSyntaxHighlight.09f4c1b2-5e7d-4a3b-9c8e-2d6f0a7b3e51"

# Uninstall the previous registration first: installing the same version over
# itself is a no-op and would keep the old DLLs. This fails harmlessly when the
# extension is not installed yet.
$uninstallLog = Join-Path $env:TEMP "AspClassic-uninstall-$RootSuffix.log"
Start-Process -FilePath $installer -Wait -ArgumentList @(
    '/quiet', "/rootsuffix:$RootSuffix", "/instanceIds:$InstanceId",
    "/logFile:$uninstallLog", "/uninstall:$extensionId") | Out-Null

$installLog = Join-Path $env:TEMP "AspClassic-install-$RootSuffix.log"
$install = Start-Process -FilePath $installer -Wait -PassThru -ArgumentList @(
    '/quiet', "/rootsuffix:$RootSuffix", "/instanceIds:$InstanceId",
    "/logFile:$installLog", $vsix)
if ($install.ExitCode -ne 0) {
    throw "VSIXInstaller failed with exit code $($install.ExitCode); see $installLog"
}

# VSIXInstaller updates the Extension Manager caches; the MEF catalog is separate
# and is rebuilt from scratch when ComponentModelCache is cleared.
$major = $vs.installationVersion.Split('.')[0]
$hive = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$major.0_$InstanceId$RootSuffix"
$marker = Join-Path $hive "Extensions\extensions.configurationchanged"
if (-not (Test-Path $marker)) { New-Item -ItemType File -Path $marker | Out-Null }
(Get-Item $marker).LastWriteTime = Get-Date
Remove-Item (Join-Path $hive "ComponentModelCache\*") -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "Installed $vsix into $RootSuffix ($InstanceId); MEF cache cleared: $hive"
