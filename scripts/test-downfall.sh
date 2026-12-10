#!/usr/bin/env bash
set -euo pipefail
source "$(cd "$(dirname "$0")" && pwd)/_test_common.sh"

FORCE_PACK=0
NO_BUILD=0
FILTER="${DOWNFALL_AUTOTEST_FILTER:-}"
JOBS="${DOWNFALL_AUTOTEST_JOBS:-}"
while [[ $# -gt 0 ]]; do
  case "$1" in
    --pack) FORCE_PACK=1; shift ;;
    --no-build) NO_BUILD=1; shift ;;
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

build_mod "test-downfall.sh" "$FORCE_PACK" "$NO_BUILD"
run_sharded_suite "test-downfall.sh" "DOWNFALL_AUTOTEST" "PACKMASTER_AUTOTEST" "DOWNFALL_AUTOTEST_FILTER" "DOWNFALL_AUTOTEST_SHARD" "$FILTER" "$JOBS"
