#!/usr/bin/env bash
# Download the pinned Origo framework NuGet bundle from GitHub Releases into
# .origo-packages/ so dotnet restore resolves Origo.* packages locally.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="${1:-0.2.0-preview.1}"
REPO="${ORIGO_REPO:-51193/origo}"
DEST="$ROOT/.origo-packages"
ARCHIVE="origo-framework-${VERSION}.tar.gz"
URL="https://github.com/${REPO}/releases/download/v${VERSION}/${ARCHIVE}"

if [[ -f "$DEST/Origo.Core.${VERSION}.nupkg" && -f "$DEST/Origo.GodotAdapter.${VERSION}.nupkg" && -f "$DEST/Origo.Testing.${VERSION}.nupkg" ]]; then
    echo "Origo ${VERSION} packages already present in $DEST"
    exit 0
fi

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

echo "Downloading ${URL}..."
if command -v gh >/dev/null 2>&1 && gh auth status >/dev/null 2>&1; then
    gh release download "v${VERSION}" --repo "${REPO}" --pattern "${ARCHIVE}" --dir "$WORK"
else
    curl -fSL --retry 3 -o "$WORK/$ARCHIVE" "$URL"
fi

tar -xzf "$WORK/$ARCHIVE" -C "$WORK"
mkdir -p "$DEST"
find "$WORK" -name '*.nupkg' -exec cp -f {} "$DEST/" \;

echo "Installed Origo ${VERSION} NuGet packages into $DEST:"
ls -lh "$DEST"/Origo.*."${VERSION}".nupkg
