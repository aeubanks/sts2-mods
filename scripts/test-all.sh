#!/usr/bin/env bash
set -euo pipefail
source "$(cd "$(dirname "$0")" && pwd)/_test_common.sh"

FORCE_PACK=0
FILTER="${ALL_AUTOTEST_FILTER:-}"
JOBS="${ALL_AUTOTEST_JOBS:-}"
while [[ $# -gt 0 ]]; do
  case "$1" in
    --pack) FORCE_PACK=1; shift ;;
    --filter)
      if [[ $# -lt 2 ]]; then echo "Missing argument for --filter" >&2; exit 2; fi
      FILTER="$2"; shift 2 ;;
    --jobs|-j)
      if [[ $# -lt 2 ]]; then echo "Missing argument for $1" >&2; exit 2; fi
      JOBS="$2"; shift 2 ;;
    *) echo "Unknown arg: $1" >&2; exit 2 ;;
  esac
done

if [[ -z "$JOBS" ]]; then
  JOBS=$([[ -n "$FILTER" ]] && echo 1 || default_jobs)
fi
[[ "$JOBS" =~ ^[1-9][0-9]*$ ]] || { echo "Invalid --jobs value: '$JOBS'" >&2; exit 2; }

T_START=$(date +%s)
build_mod "test-all.sh" "$FORCE_PACK" 0

# Run Packmaster + Downfall together in one shared sharded pool (eliminates 8 duplicate Godot boot cycles).
run_sharded_suite "test-all.sh" "ALL_AUTOTEST" "PACKMASTER_AUTOTEST" "ALL_AUTOTEST_FILTER" "ALL_AUTOTEST_SHARD" "$FILTER" "$JOBS"

if [[ -z "$FILTER" ]]; then
  "$ROOT_DIR/scripts/test-multiplayer.sh" --no-build
fi

T_END=$(date +%s)
echo "[test-all.sh] ALL SUITES PASSED in $((T_END - T_START))s total!"
