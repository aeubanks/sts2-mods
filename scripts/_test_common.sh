#!/usr/bin/env bash
# Shared build, settings, and shard helpers for scripts/test*.sh.

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
MOD_DIR="$ROOT_DIR/RandomSts1Mods"
STS2_DIR="${STS2_DIR:-$HOME/.local/share/Steam/steamapps/common/Slay the Spire 2}"
STS2_BIN="$STS2_DIR/SlayTheSpire2"
DEPLOY_DIR="$STS2_DIR/mods/RandomSts1Mods"

export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"

default_jobs() {
  local cpus
  cpus="$(nproc 2>/dev/null || echo 4)"
  if (( cpus > 8 )); then
    cpus=8
  fi
  echo "$cpus"
}

build_mod() {
  local tag="$1"
  local force_pack="${2:-0}"
  local skip_build="${3:-0}"

  if [[ "$skip_build" -eq 1 ]]; then
    return 0
  fi

  local need_pack="$force_pack"
  local pck_file="$DEPLOY_DIR/RandomSts1Mods.pck"
  if [[ ! -f "$pck_file" ]]; then
    need_pack=1
  elif [[ -n "$(find "$MOD_DIR/Downfall" "$MOD_DIR/Packmaster" "$MOD_DIR/RandomSts1Mods" "$MOD_DIR/images" "$MOD_DIR/project.godot" "$MOD_DIR/export_presets.cfg" -newer "$pck_file" 2>/dev/null)" ]]; then
    need_pack=1
  fi

  if [[ "$need_pack" -eq 1 ]]; then
    echo "[$tag] Running dotnet publish -c Debug (rebuilding .dll + .pck)..."
    (cd "$MOD_DIR" && dotnet publish -c Debug -v minimal)
  else
    echo "[$tag] Running dotnet build -c Debug (code-only fast path)..."
    (cd "$MOD_DIR" && dotnet build -c Debug -v minimal)
  fi
}

write_test_settings() {
  local settings_path="$1"
  mkdir -p "$(dirname "$settings_path")"
  cat <<'JSON' > "$settings_path"
{
  "seen_ea_disclaimer": true,
  "skip_intro_logo": true,
  "mod_settings": {
    "mods_enabled": true,
    "mod_list": [
      {"id": "BaseLibCompatibilityHelper", "is_enabled": true, "source": "mods_directory"},
      {"id": "BaseLib", "is_enabled": true, "source": "mods_directory"},
      {"id": "RandomSts1Mods", "is_enabled": true, "source": "mods_directory"}
    ]
  }
}
JSON
}

run_sharded_suite() {
  local tag="$1"
  local suite_env="$2"
  local other_env="$3"
  local filter_env="$4"
  local shard_env="$5"
  local filter="$6"
  local jobs="$7"

  _SHARD_WORK_DIR="$(mktemp -d "/tmp/${tag}_autotest.XXXXXX")"
  _SHARD_PIDS=()
  cleanup_shards() {
    for pid in "${_SHARD_PIDS[@]:-}"; do
      [[ -n "$pid" ]] && kill "$pid" 2>/dev/null || true
    done
    [[ -n "${_SHARD_WORK_DIR:-}" ]] && rm -rf "$_SHARD_WORK_DIR"
  }
  trap cleanup_shards EXIT

  echo "[$tag] Launching headless SlayTheSpire2 autotest (jobs=$jobs${filter:+, filter=$filter})..."
  local t_start
  t_start=$(date +%s)

  local logs=()
  for ((i = 0; i < jobs; i++)); do
    local shard_xdg="$_SHARD_WORK_DIR/xdg_$i"
    write_test_settings "$shard_xdg/SlayTheSpire2/default/1/settings.save"
    local log_file="$_SHARD_WORK_DIR/shard_$i.log"
    logs+=("$log_file")
    local shard_spec=""
    if (( jobs > 1 )); then
      shard_spec="$i/$jobs"
    fi
    env \
      XDG_DATA_HOME="$shard_xdg" \
      "${other_env}=0" \
      "${suite_env}=1" \
      "${filter_env}=${filter}" \
      "${shard_env}=${shard_spec}" \
      timeout --kill-after=10 240 "$STS2_BIN" --headless --fixed-fps 60 --force-steam=off --audio-driver Dummy </dev/null >"$log_file" 2>&1 &
    _SHARD_PIDS+=($!)
  done

  local any_fail=0
  local total_passed=0
  for ((i = 0; i < jobs; i++)); do
    set +e
    wait "${_SHARD_PIDS[$i]}"
    local rc=$?
    set -e
    local log_file="${logs[$i]}"
    if (( jobs > 1 )); then
      echo "--- Shard $((i + 1))/$jobs (exit=$rc) ---"
    fi
    grep -E '^\[AUTOTEST\]|^\[ERROR\]' "$log_file" || true
    if [[ "$rc" -ne 0 ]] || ! grep -q '^\[AUTOTEST\] SUMMARY: ALL PASSED' "$log_file"; then
      any_fail=1
      echo "[$tag] Shard $((i + 1))/$jobs FAILED (exit=$rc). Last 40 lines of log:" >&2
      tail -n 40 "$log_file" >&2
    else
      local shard_pass
      shard_pass=$(grep -oE 'ALL PASSED \([0-9]+/' "$log_file" | grep -oE '[0-9]+' | head -n 1 || echo 0)
      total_passed=$((total_passed + shard_pass))
    fi
  done

  local t_end elapsed
  t_end=$(date +%s)
  elapsed=$((t_end - t_start))

  if [[ "$any_fail" -ne 0 ]] || [[ "$total_passed" -le 0 ]]; then
    echo "[$tag] FAILED (passed=$total_passed) in ${elapsed}s" >&2
    return 1
  fi

  echo "[$tag] SUCCESS! ($total_passed/$total_passed passed in ${elapsed}s wall-clock)"
}
