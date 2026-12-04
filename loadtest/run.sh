#!/usr/bin/env bash
# Publish every pattern in Release, give it a fresh SQLite file and drive the
# same Locust workload at it. Results land in loadtest/results/<timestamp>/.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"
cd "$ROOT"
ORIGINAL_ARGS=("$@")

usage() {
  cat <<'EOF'
Usage: loadtest/run.sh [options]

Scenarios:
  --scenario read|write|both   Workload to run (default: both)
  --users N                    Readers for the read scenario (default: 16)
  --writers N                  Writers for the write scenario, max 6 (default: 1)

Load:
  --run-time DURATION          Measured Locust duration (default: 15s)
  --warmup-time DURATION       Warm-up duration before each measurement (default: 3s)
  --spawn-rate N               Locust spawn rate (default: --users)
  --repeat N                   Repeat every run N times; medians are reported (default: 1)
  --read-wait-ms N             Think time between reader tasks (default: 0)
  --writer-wait-ms N           Wait between borrow/return cycles (default: 50)

Build and isolation:
  --patterns LIST              Comma-separated slugs; default: all ten
  --no-build                   Reuse the last Release publish output
  --port-base N                First test port minus one (default: 5080; use 16080 to run beside the demo)
  --stop-demo                  Stop the demo (./scripts/stop-all.sh) before measuring
  --keep-data                  Keep the temporary SQLite files
  --results-dir DIR            Output directory (default: loadtest/results/<UTC timestamp>)

Examples:
  ./loadtest/run.sh --stop-demo
  ./loadtest/run.sh --scenario read --users 32 --run-time 30s
  ./loadtest/run.sh --scenario write --writers 4 --writer-wait-ms 0 --repeat 3
  ./loadtest/run.sh --patterns sql-first,dapper --no-build
EOF
}

SCENARIO_ARG="both"
PATTERNS_ARG=""
USERS=16
WRITERS=1
SPAWN_RATE=""
RUN_TIME="15s"
WARMUP_TIME="3s"
REPEAT=1
BUILD=1
PORT_BASE=5080
KEEP_DATA=0
STOP_DEMO=0
RESULTS_DIR=""
READ_WAIT_MS=0
WRITER_WAIT_MS=50

while [[ $# -gt 0 ]]; do
  case "$1" in
    --scenario) SCENARIO_ARG="${2:?--scenario needs a value}"; shift 2 ;;
    --patterns) PATTERNS_ARG="${2:?--patterns needs a value}"; shift 2 ;;
    --users) USERS="${2:?--users needs a value}"; shift 2 ;;
    --writers) WRITERS="${2:?--writers needs a value}"; shift 2 ;;
    --spawn-rate) SPAWN_RATE="${2:?--spawn-rate needs a value}"; shift 2 ;;
    --run-time) RUN_TIME="${2:?--run-time needs a value}"; shift 2 ;;
    --warmup-time) WARMUP_TIME="${2:?--warmup-time needs a value}"; shift 2 ;;
    --repeat) REPEAT="${2:?--repeat needs a value}"; shift 2 ;;
    --read-wait-ms) READ_WAIT_MS="${2:?--read-wait-ms needs a value}"; shift 2 ;;
    --writer-wait-ms) WRITER_WAIT_MS="${2:?--writer-wait-ms needs a value}"; shift 2 ;;
    --port-base) PORT_BASE="${2:?--port-base needs a value}"; shift 2 ;;
    --results-dir) RESULTS_DIR="${2:?--results-dir needs a value}"; shift 2 ;;
    --no-build) BUILD=0; shift ;;
    --stop-demo) STOP_DEMO=1; shift ;;
    --keep-data) KEEP_DATA=1; shift ;;
    -h|--help) usage; exit 0 ;;
    *) echo "unknown option: $1" >&2; usage >&2; exit 2 ;;
  esac
done

case "$SCENARIO_ARG" in
  read|write|both) ;;
  *) echo "--scenario must be read, write or both" >&2; exit 2 ;;
esac

[[ "$USERS" =~ ^[0-9]+$ && "$USERS" -gt 0 ]] || { echo "--users must be a positive integer" >&2; exit 2; }
[[ "$WRITERS" =~ ^[0-9]+$ && "$WRITERS" -ge 0 && "$WRITERS" -le 6 ]] || {
  echo "--writers must be 0-6 (there are six member/book pairs)" >&2
  exit 2
}
if [[ "$SCENARIO_ARG" == "write" || "$SCENARIO_ARG" == "both" ]]; then
  [[ "$WRITERS" -gt 0 ]] || { echo "--writers must be at least 1 for the write scenario" >&2; exit 2; }
fi
[[ "$REPEAT" =~ ^[0-9]+$ && "$REPEAT" -gt 0 ]] || { echo "--repeat must be a positive integer" >&2; exit 2; }
[[ "$PORT_BASE" =~ ^[0-9]+$ ]] || { echo "--port-base must be an integer" >&2; exit 2; }
[[ "$READ_WAIT_MS" =~ ^[0-9]+([.][0-9]+)?$ ]] || { echo "--read-wait-ms must be a number" >&2; exit 2; }
[[ "$WRITER_WAIT_MS" =~ ^[0-9]+([.][0-9]+)?$ ]] || { echo "--writer-wait-ms must be a number" >&2; exit 2; }

if [[ -z "$SPAWN_RATE" ]]; then
  SPAWN_RATE="$USERS"
fi

SCENARIOS=()
case "$SCENARIO_ARG" in
  read) SCENARIOS=(read) ;;
  write) SCENARIOS=(write) ;;
  both) SCENARIOS=(read write) ;;
esac

# slug | logical database name | web project | canonical slot
PATTERN_TABLE=(
  "sql-first|StacksSqlFirst|patterns/sql-first/src/TheStacks.SqlFirst.Web/TheStacks.SqlFirst.Web.csproj|1"
  "dapper|StacksDapper|patterns/dapper/src/TheStacks.Dapper.Web/TheStacks.Dapper.Web.csproj|2"
  "ef-core|StacksEfCore|patterns/ef-core/src/TheStacks.EfCore.Web/TheStacks.EfCore.Web.csproj|3"
  "layered|StacksLayered|patterns/layered/src/TheStacks.Layered.Web/TheStacks.Layered.Web.csproj|4"
  "vertical-slice|StacksVerticalSlice|patterns/vertical-slice/src/TheStacks.VerticalSlice.Web/TheStacks.VerticalSlice.Web.csproj|5"
  "clean|StacksClean|patterns/clean/src/TheStacks.Clean.Web/TheStacks.Clean.Web.csproj|6"
  "ddd|StacksDdd|patterns/ddd/src/TheStacks.Ddd.Web/TheStacks.Ddd.Web.csproj|7"
  "cqrs|StacksCqrs|patterns/cqrs/src/TheStacks.Cqrs.Web/TheStacks.Cqrs.Web.csproj|8"
  "event-sourcing|StacksEventSourcing|patterns/event-sourcing/src/TheStacks.EventSourcing.Web/TheStacks.EventSourcing.Web.csproj|9"
  "modular-monolith|StacksModularMonolith|patterns/modular-monolith/src/TheStacks.ModularMonolith.Web/TheStacks.ModularMonolith.Web.csproj|10"
)

SELECTED=()
if [[ -z "$PATTERNS_ARG" ]]; then
  SELECTED=("${PATTERN_TABLE[@]}")
else
  IFS=',' read -ra requested <<< "$PATTERNS_ARG"
  for requested_slug in "${requested[@]}"; do
    requested_slug="${requested_slug//[[:space:]]/}"
    [[ -n "$requested_slug" ]] || continue
    found=""
    for row in "${PATTERN_TABLE[@]}"; do
      IFS='|' read -r slug _dbname _project _slot <<< "$row"
      if [[ "$slug" == "$requested_slug" ]]; then
        found="$row"
        break
      fi
    done
    [[ -n "$found" ]] || { echo "unknown pattern: $requested_slug" >&2; exit 2; }
    SELECTED+=("$found")
  done
fi
[[ ${#SELECTED[@]} -gt 0 ]] || { echo "no patterns selected" >&2; exit 2; }

for row in "${SELECTED[@]}"; do
  IFS='|' read -r _slug _dbname project slot <<< "$row"
  port=$((PORT_BASE + slot))
  if ((port > 65535)); then
    echo "port $port is out of range; lower --port-base" >&2
    exit 2
  fi
  [[ -f "$project" ]] || { echo "missing project: $project" >&2; exit 2; }
done

if [[ -z "$RESULTS_DIR" ]]; then
  RESULTS_DIR="$HERE/results/$(date -u +%Y%m%dT%H%M%SZ)"
fi
mkdir -p "$(dirname "$RESULTS_DIR")"
RESULTS_DIR="$(cd "$(dirname "$RESULTS_DIR")" && pwd)/$(basename "$RESULTS_DIR")"
mkdir -p "$RESULTS_DIR"

if [[ -d /tmp/opencode ]]; then
  TMP_ROOT="/tmp/opencode"
else
  TMP_ROOT="${TMPDIR:-/tmp}"
fi
RUN_DATA_DIR="$TMP_ROOT/stacks-loadtest/$(basename "$RESULTS_DIR")"
mkdir -p "$RUN_DATA_DIR"

VENV="$HERE/.venv"
if [[ ! -x "$VENV/bin/locust" ]]; then
  echo "Creating the Locust environment in $VENV ..."
  if command -v uv >/dev/null 2>&1; then
    uv venv "$VENV" >/dev/null
    uv pip install --python "$VENV/bin/python" -r "$HERE/requirements.txt" >/dev/null
  else
    python3 -m venv "$VENV"
    "$VENV/bin/python" -m pip install --disable-pip-version-check -q -r "$HERE/requirements.txt"
  fi
fi
PYTHON="${STACKS_PYTHON:-$VENV/bin/python}"
LOCUST="${STACKS_LOCUST:-$VENV/bin/locust}"
[[ -x "$PYTHON" ]] || { echo "missing Python: $PYTHON" >&2; exit 1; }
[[ -x "$LOCUST" ]] || { echo "missing Locust: $LOCUST" >&2; exit 1; }

APP_PID=""
APP_DB=""
APP_LOG=""

stop_app() {
  local pid="${APP_PID:-}"
  if [[ -z "$pid" ]]; then
    return 0
  fi
  if kill -0 "$pid" 2>/dev/null; then
    kill "$pid" 2>/dev/null || true
    for _ in $(seq 1 100); do
      if ! kill -0 "$pid" 2>/dev/null; then
        break
      fi
      sleep 0.1
    done
    if kill -0 "$pid" 2>/dev/null; then
      echo "warning: forcing app $pid to stop" >&2
      kill -9 "$pid" 2>/dev/null || true
    fi
    wait "$pid" 2>/dev/null || true
  fi
  APP_PID=""
}

cleanup() {
  local code=$?
  trap - EXIT INT TERM
  stop_app
  if [[ "${KEEP_DATA:-0}" != 1 && -n "${RUN_DATA_DIR:-}" && -d "${RUN_DATA_DIR:-}" ]]; then
    rm -rf "$RUN_DATA_DIR"
  fi
  exit "$code"
}
trap cleanup EXIT INT TERM

start_app() {
  local slug="$1"
  local dbname="$2"
  local project="$3"
  local port="$4"
  local scenario="$5"
  local rep="$6"
  local publish_dir="$HERE/.publish/$slug"
  local dll

  dll="$(find "$publish_dir" -maxdepth 1 -name '*.Web.dll' -print -quit 2>/dev/null || true)"
  if [[ -z "$dll" ]]; then
    echo "missing Release publish for $slug; run without --no-build" >&2
    return 1
  fi

  local db="$RUN_DATA_DIR/$scenario-$slug-r$rep.db"
  rm -f "$db" "$db-wal" "$db-shm" "$db-journal"
  local server_log="$RESULTS_DIR/${scenario}__${slug}__r${rep}.server.log"

  (
    cd "$publish_dir"
    exec env \
      ASPNETCORE_ENVIRONMENT=Production \
      DOTNET_ENVIRONMENT=Production \
      ASPNETCORE_URLS="http://127.0.0.1:$port" \
      Logging__LogLevel__Default=Warning \
      Logging__LogLevel__Microsoft.AspNetCore=Warning \
      "ConnectionStrings__$dbname=Data Source=$db" \
      "STACKS_CONNECTION_STRING=Data Source=$db" \
      "Database__Path=$db" \
      dotnet "$dll"
  ) >"$server_log" 2>&1 &
  APP_PID=$!
  APP_DB="$db"
  APP_LOG="$server_log"

  local base="http://127.0.0.1:$port"
  local ready=0
  for _ in $(seq 1 240); do
    if ! kill -0 "$APP_PID" 2>/dev/null; then
      echo "app $slug exited during startup; see $server_log" >&2
      tail -30 "$server_log" >&2 || true
      return 1
    fi
    if curl -fsS --max-time 1 "$base/api/health" >/dev/null 2>&1; then
      ready=1
      break
    fi
    sleep 0.25
  done
  if [[ "$ready" != 1 ]]; then
    echo "app $slug did not become healthy on $base; see $server_log" >&2
    tail -30 "$server_log" >&2 || true
    return 1
  fi
  if [[ ! -f "$db" ]]; then
    echo "app $slug did not create the expected database $db" >&2
    return 1
  fi
  if ! "$PYTHON" "$HERE/preflight.py" "$base" "$slug"; then
    echo "preflight failed for $slug on $base" >&2
    return 1
  fi
}

run_locust() {
  local scenario="$1"
  local slug="$2"
  local rep="$3"
  local base="$4"
  local prefix="$5"
  local users="$6"
  local duration="$7"
  local html="$8"
  local readers="$9"
  local writers="${10}"

  local args=(
    -f "$HERE/locustfile.py"
    --headless
    --host "$base"
    --users "$users"
    --spawn-rate "$SPAWN_RATE"
    --run-time "$duration"
    --csv "$prefix"
    --only-summary
    --loglevel WARNING
    --exit-code-on-error 1
    --stop-timeout 5
  )
  if [[ -n "$html" ]]; then
    args+=(--html "$html")
  fi

  set +e
  STACKS_READERS="$readers" \
  STACKS_WRITERS="$writers" \
  STACKS_READ_WAIT_MS="$READ_WAIT_MS" \
  STACKS_WRITER_WAIT_MS="$WRITER_WAIT_MS" \
  STACKS_REQUEST_TIMEOUT="${STACKS_REQUEST_TIMEOUT:-10}" \
    "$LOCUST" "${args[@]}" > "$prefix.locust.log" 2>&1
  local rc=$?
  set -e
  echo "$rc" > "$prefix.exit"
  return "$rc"
}

{
  echo "started_utc=$(date -u +%Y-%m-%dT%H:%M:%SZ)"
  echo "command=$0 ${ORIGINAL_ARGS[*]}"
  echo "host=$(hostname)"
  echo "kernel=$(uname -srm)"
  echo "cpu=$(lscpu 2>/dev/null | awk -F: '/Model name/{gsub(/^ +| +$/,"",$2); print $2; exit}')"
  echo "cpus=$(nproc)"
  echo "mem_kb=$(awk '/MemTotal/{print $2}' /proc/meminfo)"
  echo "dotnet=$(dotnet --version)"
  echo "locust=$("$LOCUST" --version 2>&1 | head -1)"
  echo "scenarios=$(IFS=,; echo "${SCENARIOS[*]}")"
  pattern_slugs=()
  for row in "${SELECTED[@]}"; do
    IFS='|' read -r _slug _dbname _project _slot <<< "$row"
    pattern_slugs+=("$_slug")
  done
  echo "patterns=$(IFS=,; echo "${pattern_slugs[*]}")"
  echo "read_users=$USERS"
  echo "write_users=$WRITERS"
  echo "spawn_rate=$SPAWN_RATE"
  echo "run_time=$RUN_TIME"
  echo "warmup_time=$WARMUP_TIME"
  echo "repeat=$REPEAT"
  echo "port_base=$PORT_BASE"
  echo "read_wait_ms=$READ_WAIT_MS"
  echo "writer_wait_ms=$WRITER_WAIT_MS"
  echo "results_dir=$RESULTS_DIR"
} > "$RESULTS_DIR/metadata.txt"

demo_running=0
for demo_port in 5080 5081 5082 5083 5084 5085 5086 5087 5088 5089 5090; do
  if curl -fsS --max-time 1 "http://127.0.0.1:$demo_port/api/health" >/dev/null 2>&1; then
    demo_running=1
    break
  fi
done
if [[ "$demo_running" == 1 ]]; then
  if [[ "$STOP_DEMO" == 1 ]]; then
    echo "Stopping the demo on 5080-5090 ..."
    "$ROOT/scripts/stop-all.sh" || true
    sleep 1
  else
    echo "warning: the demo is running on 5080-5090; CPU and memory contention will skew results"
    echo "         stop it with ./scripts/stop-all.sh, or pass --stop-demo"
  fi
fi

for row in "${SELECTED[@]}"; do
  IFS='|' read -r _slug _dbname _project slot <<< "$row"
  test_port=$((PORT_BASE + slot))
  if command -v ss >/dev/null 2>&1 && ss -H -ltn "sport = :$test_port" 2>/dev/null | grep -q .; then
    echo "port $test_port is already in use; choose another --port-base" >&2
    exit 1
  fi
done

if [[ "$BUILD" == 1 ]]; then
  for row in "${SELECTED[@]}"; do
    IFS='|' read -r slug _dbname project _slot <<< "$row"
    echo "publish $slug"
    log="$RESULTS_DIR/publish__$slug.log"
    if ! dotnet publish "$project" -c Release -o "$HERE/.publish/$slug" --nologo -v:minimal >"$log" 2>&1; then
      echo "publish failed for $slug; tail of $log:" >&2
      tail -40 "$log" >&2 || true
      exit 1
    fi
  done
fi

FAILED=0
for scenario in "${SCENARIOS[@]}"; do
  if [[ "$scenario" == "read" ]]; then
    run_users="$USERS"
    run_readers="$USERS"
    run_writers=0
  else
    run_users="$WRITERS"
    run_readers=0
    run_writers="$WRITERS"
  fi

  for row in "${SELECTED[@]}"; do
    IFS='|' read -r slug dbname project slot <<< "$row"
    port=$((PORT_BASE + slot))
    base="http://127.0.0.1:$port"

    for rep in $(seq 1 "$REPEAT"); do
      echo
      echo "=== $scenario / $slug / rep $rep of $REPEAT (port $port)"
      if ! start_app "$slug" "$dbname" "$project" "$port" "$scenario" "$rep"; then
        FAILED=1
        stop_app
        continue
      fi

      warm_prefix="$RESULTS_DIR/warmup__${scenario}__${slug}__r${rep}"
      if ! run_locust "$scenario" "$slug" "$rep" "$base" "$warm_prefix" \
        "$run_users" "$WARMUP_TIME" "" "$run_readers" "$run_writers"; then
        echo "warning: warm-up for $scenario/$slug saw failures; see $warm_prefix.locust.log"
      fi

      measured_prefix="$RESULTS_DIR/${scenario}__${slug}__r${rep}"
      if ! run_locust "$scenario" "$slug" "$rep" "$base" "$measured_prefix" \
        "$run_users" "$RUN_TIME" "$measured_prefix.html" "$run_readers" "$run_writers"; then
        echo "warning: measured run for $scenario/$slug saw failures; see $measured_prefix.locust.log"
        FAILED=1
      fi

      stop_app
      if [[ "$KEEP_DATA" != 1 && -n "$APP_DB" ]]; then
        rm -f "$APP_DB" "$APP_DB-wal" "$APP_DB-shm" "$APP_DB-journal"
      fi
      APP_DB=""
    done
  done
done

echo "finished_utc=$(date -u +%Y-%m-%dT%H:%M:%SZ)" >> "$RESULTS_DIR/metadata.txt"

echo
echo "Summarizing ..."
set +e
"$PYTHON" "$HERE/summarize.py" "$RESULTS_DIR"
summary_rc=$?
set -e
if [[ "$summary_rc" != 0 ]]; then
  FAILED=1
fi

echo
if [[ "$KEEP_DATA" == 1 ]]; then
  echo "SQLite files kept in $RUN_DATA_DIR"
fi
echo "Summary: $RESULTS_DIR/summary.md"
echo "Raw run data: $RESULTS_DIR"

exit "$FAILED"
