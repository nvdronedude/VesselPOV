#!/usr/bin/env bash
set -euo pipefail
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
VERSION="${1:-$(tr -d '\r\n' < "$ROOT_DIR/VERSION")}"
OUTPUT_PATH="${2:-$ROOT_DIR/dist/VesselPOV-v${VERSION}-KSP-1.12.5-GameData.zip}"
DLL_PATH="$ROOT_DIR/GameData/VesselPOV/Plugins/VesselPOV.dll"
[[ -s "$DLL_PATH" ]] || { echo "Compiled plugin missing: $DLL_PATH" >&2; exit 1; }
mkdir -p "$(dirname "$OUTPUT_PATH")"
OUTPUT_PATH="$(cd "$(dirname "$OUTPUT_PATH")" && pwd)/$(basename "$OUTPUT_PATH")"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
mkdir -p "$TMP/GameData/VesselPOV/Plugins"
cp "$DLL_PATH" "$TMP/GameData/VesselPOV/Plugins/VesselPOV.dll"
cp "$ROOT_DIR/GameData/VesselPOV/INSTALL.txt" "$TMP/GameData/VesselPOV/INSTALL.txt"
cp "$ROOT_DIR/LICENSE.txt" "$TMP/GameData/VesselPOV/LICENSE.txt"
(cd "$TMP" && zip -9 -qr "$OUTPUT_PATH" GameData)
echo "Created $OUTPUT_PATH"