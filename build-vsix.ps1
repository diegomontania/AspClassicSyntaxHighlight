# Empacota o VSIX manualmente (zip com layout VSIX).
# O pipeline clássico do VSSDK depende de PrepareForRun e não roda sob dotnet build.
param(
    [string]$Configuration = "Debug"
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
Copy-Item (Join-Path $vsixDir "bin\$Configuration\net8.0-windows\AspClassic.Vsix.dll") $stage
Copy-Item (Join-Path $vsixDir "bin\$Configuration\net8.0-windows\AspClassic.Core.dll") $stage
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
  <Override PartName="/NOTICE" ContentType="text/plain" />
</Types>
'@
[System.IO.File]::WriteAllText((Join-Path $stage "[Content_Types].xml"), $contentTypes, (New-Object System.Text.UTF8Encoding($true)))

$zipOut = Join-Path $vsixDir "bin\$Configuration\AspClassic.Vsix.zip"
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zipOut -Force
Move-Item $zipOut $out -Force
Write-Host "VSIX criado: $out"
