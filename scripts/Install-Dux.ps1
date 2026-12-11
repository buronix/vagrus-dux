param([Parameter(Mandatory)][string] $GamePath)

$ErrorActionPreference = 'Stop'
if (Get-Process -Name Vagrus -ErrorAction SilentlyContinue) { throw 'Close Vagrus before installing Dux.' }
$game = (Resolve-Path -LiteralPath $GamePath).Path
$plugins = 'BepInEx/plugins'
$dux = "$plugins/VagrusDux"
$assembly = 'VagrusDux.dll'
$legacyAssembly = 'VagrusRouteNavigator.Diagnostics.dll'
if (!(Test-Path -LiteralPath (Join-Path $game 'Vagrus.exe') -PathType Leaf) -or
    !(Test-Path -LiteralPath (Join-Path $game 'BepInEx/core/BepInEx.Unity.IL2CPP.dll') -PathType Leaf)) {
    throw 'Install BepInEx 6 for Unity IL2CPP in the Windows build of Vagrus first.'
}
$source = Join-Path $PSScriptRoot $dux
if (!(Test-Path -LiteralPath (Join-Path $source $assembly) -PathType Leaf)) {
    throw 'Run this script from the extracted Dux release.'
}
foreach ($folder in @("$plugins/VagrusRouteNavigator.Diagnostics", $dux)) {
    if (Test-Path -LiteralPath (Join-Path $game "$folder/$legacyAssembly") -PathType Leaf) {
        throw "Move $folder/$legacyAssembly out of BepInEx/plugins before installing Dux."
    }
}

$target = Join-Path $game $dux
if ($game -ne $PSScriptRoot) {
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    foreach ($file in @($assembly, 'README.md', 'CHANGELOG.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'SOURCE.txt')) {
        Copy-Item -LiteralPath (Join-Path $source $file) -Destination (Join-Path $target $file) -Force
    }
    Copy-Item -LiteralPath (Join-Path $source 'src') -Destination $target -Recurse -Force
    $menu = Join-Path $PSScriptRoot 'Mods/VagrusDux'
    if (Test-Path -LiteralPath $menu -PathType Container) {
        $menuTarget = Join-Path $game 'Mods/VagrusDux'
        New-Item -ItemType Directory -Path $menuTarget -Force | Out-Null
        foreach ($file in @('mcm.json', 'mod.lua')) { Copy-Item -LiteralPath (Join-Path $menu $file) -Destination $menuTarget -Force }
    }
}
Write-Output (Join-Path $target $assembly)
