#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 1 ]]; then
    printf 'Usage: bash install-dux.sh <Vagrus game directory>\n' >&2
    exit 2
fi

game="$(cd -- "$1" && pwd -P)"
package="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)"
plugins='BepInEx/plugins'
dux="$plugins/VagrusDux"
assembly='VagrusDux.dll'
legacy_assembly='VagrusRouteNavigator.Diagnostics.dll'

if [[ ! -f "$game/Vagrus.exe" || ! -f "$game/BepInEx/core/BepInEx.Unity.IL2CPP.dll" ]]; then
    printf 'Install BepInEx 6 for Unity IL2CPP in the Windows build of Vagrus first (use Proton on Linux).\n' >&2
    exit 1
fi
if [[ ! -f "$package/$dux/$assembly" ]]; then
    printf 'Run this script from the extracted Dux release.\n' >&2
    exit 1
fi
for folder in "$plugins/VagrusRouteNavigator.Diagnostics" "$dux"; do
    if [[ -f "$game/$folder/$legacy_assembly" ]]; then
        printf 'Move %s/%s out of BepInEx/plugins before installing Dux.\n' "$folder" "$legacy_assembly" >&2
        exit 1
    fi
done

if [[ "$package" != "$game" ]]; then
    mkdir -p -- "$game/$dux"
    cp -- "$package/$dux/$assembly" "$package/$dux/"{README.md,CHANGELOG.md,LICENSE,THIRD-PARTY-NOTICES.md,SOURCE.txt} "$game/$dux/"
    cp -R -- "$package/$dux/src" "$game/$dux/"
    if [[ -d "$package/Mods/VagrusDux" ]]; then
        mkdir -p -- "$game/Mods/VagrusDux"
        cp -- "$package/Mods/VagrusDux/"{mcm.json,mod.lua} "$game/Mods/VagrusDux/"
    fi
fi
printf 'Dux: %s\n' "$game/$dux/$assembly"
