# Aplica as entradas do languages.pkgdef na hive do usuario via VsRegEdit
# (VSIXInstaller 2026 nao mescla pkgdef; VsRegEdit nao precisa de admin).
param([string]$Suffix = "Exp")

$ErrorActionPreference = "Stop"
$vsregedit = "C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\VsRegEdit.exe"
$guid = "8F3C2B6A-1D4E-4A7B-9C5E-3F6A2B8D1E47"
$autoLoadCtx = "ADFC4E64-0397-11D1-9F4E-00A0C911004F"

function Set-Val($key, $name, $type, $value) {
    $args = @("set", "local", $Suffix, "hkcu", $key, $name, $type, $value)
    & $vsregedit @args | Out-Null
}

Set-Val "Packages\{$guid}" "@" "string" "AspClassic.Vsix.AspClassicPackage, AspClassic.Vsix"
Set-Val "Packages\{$guid}" "InprocServer32" "string" "`$WinDir`$\SYSTEM32\MSCOREE.DLL"
Set-Val "Packages\{$guid}" "Class" "string" "AspClassic.Vsix.AspClassicPackage"
Set-Val "Packages\{$guid}" "CodeBase" "string" "`$PackageFolder`$\AspClassic.Vsix.dll"
Set-Val "Packages\{$guid}" "AllowsBackgroundLoad" "dword" "1"
Set-Val "AutoLoadPackages\{$autoLoadCtx}" $guid "dword" "2"
Set-Val "BindingPaths\{$guid}" "`$PackageFolder`$" "string" ""
Set-Val "TextMate\Repositories" "AspClassic" "string" "`$PackageFolder`$\Grammars"
Set-Val "TextMate\LanguageConfiguration\GrammarMapping" "text.html.asp" "string" "`$PackageFolder`$\Grammars\asp.configuration.json"

Write-Host "pkgdef aplicado na hive ($Suffix)"
