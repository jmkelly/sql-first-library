#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

stopped=0
for pidfile in .run/*.pid; do
  [[ -e "$pidfile" ]] || continue
  pid="$(cat "$pidfile")"
  if kill -0 "$pid" 2>/dev/null; then
    # dotnet run owns the app as a child process; stop the child first.
    pkill -P "$pid" 2>/dev/null || true
    kill "$pid" 2>/dev/null || true
    stopped=$((stopped + 1))
  fi
  rm -f "$pidfile"
done

echo "Stopped $stopped app process(es)."

if [[ "${1:-}" == "--sql" ]]; then
  docker compose stop
  echo "Stopped the SQL Server container."
fi
