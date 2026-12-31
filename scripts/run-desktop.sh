#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
bash "$ROOT/scripts/fetch-origo-packages.sh"
GODOT="${GODOT_BIN:-$(bash "$ROOT/scripts/download-godot.sh")}"
dotnet build "$ROOT/src/CrimsonReliquary/CrimsonReliquary.csproj" --nologo -v minimal
exec "$GODOT" --path "$ROOT/src/CrimsonReliquary" "$@"
