# Empacota o VSIX manualmente (zip com layout VSIX).
# O pipeline clássico do VSSDK depende de PrepareForRun e não roda sob dotnet build.
param(
    [string]$Configuration = "Debug",
    [switch]$Install,
    [string]$RootSuffix = "Exp"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$vsixDir = Join-Path $root "AspClassic.Vsix"
$stage = Join-Path $vsixDir "obj\vsix-stage"
$out = Join-Path $vsixDir "bin\$Configuration\AspClassic.Vsix.vsix"

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $stage "Grammars") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $stage "Licenses") | Out-Null
New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null

# Manifesto na raiz com o nome canônico do VSIX
Copy-Item (Join-Path $vsixDir "source.extension.vsixmanifest") (Join-Path $stage "extension.vsixmanifest")

Copy-Item (Join-Path $vsixDir "languages.pkgdef") $stage
Copy-Item (Join-Path $vsixDir "bin\$Configuration\net48\AspClassic.Vsix.dll") $stage
Copy-Item (Join-Path $vsixDir "bin\$Configuration\net48\AspClassic.Core.dll") $stage
Copy-Item (Join-Path $vsixDir "Grammars\asp.html.tmLanguage.json") (Join-Path $stage "Grammars")
Copy-Item (Join-Path $vsixDir "Grammars\asp.configuration.json") (Join-Path $stage "Grammars")
Copy-Item (Join-Path $vsixDir "NOTICE") $stage
Copy-Item (Join-Path $vsixDir "Licenses\*") (Join-Path $stage "Licenses")

$contentTypes = @'
<?xml version="1.0" encoding="utf-8"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="vsixmanifest" ContentType="text/xml" />
  <Default Extension="pkgdef" ContentType="text/plain" />
  <Default Extension="json" ContentType="text/plain" />
  <Default Extension="txt" ContentType="text/plain" />
  <Default Extension="dll" ContentType="application/octet-stream" />
  <Override PartName="/NOTICE" ContentType="text/plain" />
</Types>
'@
[System.IO.File]::WriteAllText((Join-Path $stage "[Content_Types].xml"), $contentTypes, (New-Object System.Text.UTF8Encoding($true)))

# Zip manual com forward slash nos paths internos (Compress-Archive usa backslash,
# que o VSIXInstaller não casa) e [Content_Types].xml como primeira entrada (OPC).
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $out) { Remove-Item $out -Force }
$fs = [System.IO.File]::Create($out)
$zip = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create)

function Add-Entry($fullPath, $entryName) {
    $entry = $zip.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
    $es = $entry.Open()
    $bytes = [System.IO.File]::ReadAllBytes($fullPath)
    $es.Write($bytes, 0, $bytes.Length)
    $es.Close()
}

Add-Entry (Join-Path $stage "[Content_Types].xml") "[Content_Types].xml"
Get-ChildItem $stage -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($stage.Length + 1) -replace '\\', '/'
    if ($rel -eq "[Content_Types].xml") { return }
    Add-Entry $_.FullName $rel
}
$zip.Dispose()
$fs.Close()
Write-Host "VSIX created: $out"

if ($Install) {
    # Dev loop: colocação direta no layout legado (Publisher\Nome\Versao).
    # VSIXInstaller extrai de forma errática; VS enumera esse layout no startup
    # e mescla o pkgdef (stamp extensions.configurationchanged força tudo).
    $instanceMatch = "*" + $(if ($RootSuffix) { $RootSuffix } else { "_d608b307" })
    $extRoots = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\VisualStudio" -Directory |
        Where-Object { $_.Name -like "18.0*" -and $_.Name -like $instanceMatch }
    $extRoot = $extRoots | Select-Object -First 1
    if (-not $extRoot) { Write-Host "Instance not found"; exit 1 }
    $legacy = Join-Path $extRoot.FullName "Extensions\Diego\AspClassicSyntaxHighlight\0.1.0"
    if (Test-Path $legacy) { Remove-Item $legacy -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $legacy | Out-Null
    Copy-Item (Join-Path $stage "*") $legacy -Recurse -Force
    Remove-Item (Join-Path $extRoot.FullName "Extensions\ExtensionMetadataCache.mpack") -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $extRoot.FullName "Extensions\ExtensionMetadata2.0.mpack") -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $extRoot.FullName "ComponentModelCache\*") -Recurse -Force -ErrorAction SilentlyContinue
    Set-ItemProperty (Join-Path $extRoot.FullName "Extensions\extensions.configurationchanged") -Name LastWriteTime -Value (Get-Date)
    Write-Host "Placed directly: $legacy (caches cleared)"
}
