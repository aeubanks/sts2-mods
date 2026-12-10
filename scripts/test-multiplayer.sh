#!/usr/bin/env bash
set -euo pipefail
source "$(cd "$(dirname "$0")" && pwd)/_test_common.sh"

FORCE_PACK=0
NO_BUILD=0
SCENARIOS=()
while [[ $# -gt 0 ]]; do
  case "$1" in
    --pack) FORCE_PACK=1; shift ;;
    --no-build) NO_BUILD=1; shift ;;
    --scenario)
      if [[ $# -lt 2 ]]; then echo "Missing argument for --scenario" >&2; exit 2; fi
      SCENARIOS+=("$2"); shift 2 ;;
    *) echo "Unknown arg: $1" >&2; exit 2 ;;
  esac
done

if [[ ${#SCENARIOS[@]} -eq 0 ]]; then
  SCENARIOS=("dual_packmaster" "mutator_and_architect")
fi

build_mod "test-multiplayer.sh" "$FORCE_PACK" "$NO_BUILD"

WORK_DIR="$(mktemp -d /tmp/sts2_mp_autotest.XXXXXX)"
PIDS=()
cleanup() {
  for pid in "${PIDS[@]}"; do
    kill "$pid" 2>/dev/null || true
  done
  rm -rf "$WORK_DIR"
}
trap cleanup EXIT

pick_free_port() {
  python3 -c 'import socket; s=socket.socket(socket.AF_INET, socket.SOCK_DGRAM); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1]); s.close()'
}

T_START=$(date +%s)
HOST_PIDS=()
CLIENT_PIDS=()
HOST_LOGS=()
CLIENT_LOGS=()

# Launch all multiplayer scenarios in parallel (each uses an isolated port and XDG_DATA_HOME).
for sc in "${SCENARIOS[@]}"; do
  port="$(pick_free_port)"
  host_xdg="$WORK_DIR/${sc}_host_xdg"
  client_xdg="$WORK_DIR/${sc}_client_xdg"
  host_log="$WORK_DIR/${sc}_host.log"
  client_log="$WORK_DIR/${sc}_client.log"

  write_test_settings "$host_xdg/SlayTheSpire2/default/1/settings.save"
  write_test_settings "$client_xdg/SlayTheSpire2/default/1/settings.save"

  echo "[test-multiplayer.sh] === Launching 2-process ENet scenario: $sc (port=$port) ==="

  XDG_DATA_HOME="$host_xdg" MP_AUTOTEST=host MP_PORT="$port" MP_SCENARIO="$sc" \
    timeout --kill-after=10 120 "$STS2_BIN" --headless --force-steam=off --audio-driver Dummy </dev/null >"$host_log" 2>&1 &
  hpid=$!
  PIDS+=("$hpid")
  HOST_PIDS+=("$hpid")
  HOST_LOGS+=("$host_log")

  XDG_DATA_HOME="$client_xdg" MP_AUTOTEST=client MP_PORT="$port" MP_SCENARIO="$sc" \
    timeout --kill-after=10 120 "$STS2_BIN" --headless --force-steam=off --audio-driver Dummy </dev/null >"$client_log" 2>&1 &
  cpid=$!
  PIDS+=("$cpid")
  CLIENT_PIDS+=("$cpid")
  CLIENT_LOGS+=("$client_log")
done

ANY_FAIL=0
for idx in "${!SCENARIOS[@]}"; do
  sc="${SCENARIOS[$idx]}"
  host_log="${HOST_LOGS[$idx]}"
  client_log="${CLIENT_LOGS[$idx]}"

  set +e
  wait "${HOST_PIDS[$idx]}"
  host_rc=$?
  wait "${CLIENT_PIDS[$idx]}"
  client_rc=$?
  set -e

  echo "--- Host ($sc, exit=$host_rc) ---"
  grep -E '^\[MP-TEST:|^\[ERROR\]|Node needs a parent|Child is not a child|StateDiverg|NullReferenceException' "$host_log" || true
  echo "--- Client ($sc, exit=$client_rc) ---"
  grep -E '^\[MP-TEST:|^\[ERROR\]|Node needs a parent|Child is not a child|StateDiverg|NullReferenceException' "$client_log" || true

  if [[ "$host_rc" -ne 0 ]] || ! grep -q "^\[MP-TEST:host\] PASS $sc" "$host_log"; then
    echo "[test-multiplayer.sh] Host FAILED for $sc (exit=$host_rc). Tail of host log:" >&2
    tail -n 45 "$host_log" >&2
    ANY_FAIL=1
  fi
  if [[ "$client_rc" -ne 0 ]] || ! grep -q "^\[MP-TEST:client\] PASS $sc" "$client_log"; then
    echo "[test-multiplayer.sh] Client FAILED for $sc (exit=$client_rc). Tail of client log:" >&2
    tail -n 45 "$client_log" >&2
    ANY_FAIL=1
  fi
  if grep -qE 'Node needs a parent to be reparented|Child is not a child of this node|StateDiverg|NullReferenceException' "$host_log" "$client_log"; then
    echo "[test-multiplayer.sh] Detected forbidden multiplayer error in logs for $sc!" >&2
    ANY_FAIL=1
  fi
done

T_END=$(date +%s)
if [[ "$ANY_FAIL" -ne 0 ]]; then
  echo "[test-multiplayer.sh] FAILED in $((T_END - T_START))s" >&2
  exit 1
fi

echo "[test-multiplayer.sh] SUCCESS! All ${#SCENARIOS[@]} 2-process ENet multiplayer scenarios passed in $((T_END - T_START))s!"
