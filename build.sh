#!/usr/bin/env bash
set -euo pipefail
if [[ -z "${KSP_MANAGED_DIR:-}" ]]; then
  if [[ -n "${KSP_ROOT:-}" ]]; then
    KSP_MANAGED_DIR="$KSP_ROOT/KSP_x64_Data/Managed"
    [[ -d "$KSP_ROOT/KSP_Data/Managed" ]] && KSP_MANAGED_DIR="$KSP_ROOT/KSP_Data/Managed"
  else echo "Set KSP_MANAGED_DIR or KSP_ROOT." >&2; exit 1; fi
fi
dotnet build "$(dirname "$0")/VesselPOV.csproj" -c Release -p:KspManagedDir="$KSP_MANAGED_DIR"