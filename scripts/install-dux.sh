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
assembly='VagrusRouteNavigator.Diagnostics.dll'

if [[ ! -f "$game/Vagrus.exe" || ! -f "$game/BepInEx/core/BepInEx.Unity.IL2CPP.dll" ]]; then
    printf 'Install BepInEx 6 for Unity IL2CPP in the Windows build of Vagrus first (use Proton on Linux).\n' >&2
    exit 1
fi
if [[ ! -f "$package/$dux/$assembly" ]]; then
    printf 'Run this script from the extracted Dux release.\n' >&2
    exit 1
fi
if [[ -f "$game/$plugins/VagrusRouteNavigator.Diagnostics/$assembly" ]]; then
    printf 'Move the old Route Navigator Diagnostics folder out of BepInEx/plugins before installing Dux.\n' >&2
    exit 1
fi

if [[ "$package" != "$game" ]]; then
    mkdir -p -- "$game/$dux"
    cp -- "$package/$dux/"{VagrusRouteNavigator.Diagnostics.dll,README.md,CHANGELOG.md,LICENSE,THIRD-PARTY-NOTICES.md} "$game/$dux/"
fi
printf 'Dux: %s\n' "$game/$dux/$assembly"
