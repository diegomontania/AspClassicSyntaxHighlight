# Dev loop: builds the VSIX and installs it into the Experimental instance with
# VSIXInstaller (the Extension Manager API).
#
# Do NOT uninstall before installing. VSIXInstaller records the removed folder in
# a pending-deletion list that the next Visual Studio start processes; when the
# reinstall uses the same extension ID, the pending deletion takes the new
# registration down with it and the extension disappears from the MEF catalog.
# An install with a HIGHER version upgrades in a single transaction (old folder
# deleted by the same commit), so bump Version in source.extension.vsixmanifest
# before running this script.
#
# The VSSDK deploy target (DeployExtension) is disabled in the csproj: it copies
# to Extensions\<Publisher>\<Name>\<Version>, a copy the Extension Manager does
# not register. If that copy coexists with the VSIXInstaller one (same ID), VS
# drops both.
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

# Same-version install is a no-op, so the new DLLs would never reach the hive.
# Require a version bump before deploying, and fail with the reason.
$builtManifest = Join-Path $PSScriptRoot "AspClassic.Vsix\bin\$Configuration\net48\extension.vsixmanifest"
$identity = [regex]::Match((Get-Content $builtManifest -Raw),
    'Id="(AspClassicSyntaxHighlight[^"]*)"\s+Version="([^"]+)"')
if (-not $identity.Success) { throw "Identity not found in $builtManifest" }
$newId = $identity.Groups[1].Value
$newVersion = [version]$identity.Groups[2].Value

$major = $vs.installationVersion.Split('.')[0]
$hive = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$major.0_$InstanceId$RootSuffix"
$installedVersion = $null
$oldIds = New-Object System.Collections.Generic.List[string]
Get-ChildItem (Join-Path $hive "Extensions") -Recurse -Filter "extension.vsixmanifest" -ErrorAction SilentlyContinue |
    ForEach-Object {
        $m = [regex]::Match((Get-Content $_.FullName -Raw),
            'Id="(AspClassicSyntaxHighlight[^"]*)"\s+Version="([^"]+)"')
        if (-not $m.Success) { return }
        $id = $m.Groups[1].Value
        $version = [version]$m.Groups[2].Value
        if ($id -ne $newId) {
            # Identidade antiga (troca de publisher mudou o GUID): precisa sair
            # antes, senao as duas registram o MESMO Package GUID. A pending
            # deletion e de outro ID, entao nao derruba a instalacao nova.
            if (-not $oldIds.Contains($id)) { $oldIds.Add($id) }
            return
        }
        if ($null -eq $installedVersion -or $version -gt $installedVersion) {
            $installedVersion = $version
        }
    }
if ($null -ne $installedVersion -and $newVersion -le $installedVersion) {
    throw "Version $newVersion is not newer than the installed $installedVersion. Bump Version in AspClassic.Vsix\source.extension.vsixmanifest before deploying."
}

$installer = Join-Path $vs.installationPath "Common7\IDE\VSIXInstaller.exe"
foreach ($oldId in $oldIds) {
    $oldLog = Join-Path $env:TEMP "AspClassic-remove-old-$RootSuffix.log"
    Start-Process -FilePath $installer -Wait -ArgumentList @(
        '/quiet', "/rootsuffix:$RootSuffix", "/instanceIds:$InstanceId",
        "/logFile:$oldLog", "/uninstall:$oldId") | Out-Null
}
$installLog = Join-Path $env:TEMP "AspClassic-install-$RootSuffix.log"
$install = Start-Process -FilePath $installer -Wait -PassThru -ArgumentList @(
    '/quiet', "/rootsuffix:$RootSuffix", "/instanceIds:$InstanceId",
    "/logFile:$installLog", $vsix)
if ($install.ExitCode -ne 0) {
    throw "VSIXInstaller failed with exit code $($install.ExitCode); see $installLog"
}

# VSIXInstaller updates the Extension Manager caches; the MEF catalog is separate
# and is rebuilt from scratch when ComponentModelCache is cleared.
$marker = Join-Path $hive "Extensions\extensions.configurationchanged"
if (-not (Test-Path $marker)) { New-Item -ItemType File -Path $marker | Out-Null }
(Get-Item $marker).LastWriteTime = Get-Date
Remove-Item (Join-Path $hive "ComponentModelCache\*") -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "Installed $vsix ($newVersion) into $RootSuffix ($InstanceId); MEF cache cleared: $hive"
