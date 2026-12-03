#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 1 ]]; then
    printf 'Usage: bash scripts/build.sh <Vagrus game directory>\n' >&2
    exit 2
fi

export VAGRUS_GAME_DIR
VAGRUS_GAME_DIR="$(cd -- "$1" && pwd -P)"
repo="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd -- "$repo"
dotnet build src/Dux/Dux.csproj -c Release -t:PackageMod
