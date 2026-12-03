#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

export STACKS_CONNECTION_STRING="${STACKS_CONNECTION_STRING:-Server=localhost,1433;User Id=sa;Password=Stacks_demo_2026!;TrustServerCertificate=True;Encrypt=False}"

docker compose up -d --wait

mkdir -p .run

start_pattern() {
  local slug="$1"
  local port="$2"
  local project="$3"

  if [[ ! -f "$project" ]]; then
    echo "skip  $slug (not implemented yet)"
    return
  fi

  if [[ -f ".run/$slug.pid" ]] && kill -0 "$(cat ".run/$slug.pid")" 2>/dev/null; then
    echo "ready $slug (already running on $port)"
    return
  fi

  (
    exec dotnet run --project "$project" --no-launch-profile --urls "http://localhost:$port"
  ) > ".run/$slug.log" 2>&1 &
  echo $! > ".run/$slug.pid"
  echo "start $slug on http://localhost:$port"
}

start_pattern sql-first 5081 patterns/sql-first/src/TheStacks.SqlFirst.Web/TheStacks.SqlFirst.Web.csproj
start_pattern dapper 5082 patterns/dapper/src/TheStacks.Dapper.Web/TheStacks.Dapper.Web.csproj
start_pattern ef-core 5083 patterns/ef-core/src/TheStacks.EfCore.Web/TheStacks.EfCore.Web.csproj
start_pattern layered 5084 patterns/layered/src/TheStacks.Layered.Web/TheStacks.Layered.Web.csproj
start_pattern vertical-slice 5085 patterns/vertical-slice/src/TheStacks.VerticalSlice.Web/TheStacks.VerticalSlice.Web.csproj
start_pattern clean 5086 patterns/clean/src/TheStacks.Clean.Web/TheStacks.Clean.Web.csproj
start_pattern ddd 5087 patterns/ddd/src/TheStacks.Ddd.Web/TheStacks.Ddd.Web.csproj
start_pattern cqrs 5088 patterns/cqrs/src/TheStacks.Cqrs.Web/TheStacks.Cqrs.Web.csproj
start_pattern event-sourcing 5089 patterns/event-sourcing/src/TheStacks.EventSourcing.Web/TheStacks.EventSourcing.Web.csproj
start_pattern modular-monolith 5090 patterns/modular-monolith/src/TheStacks.ModularMonolith.Web/TheStacks.ModularMonolith.Web.csproj

if [[ -f ".run/hub.pid" ]] && kill -0 "$(cat ".run/hub.pid")" 2>/dev/null; then
  echo "ready hub (already running on 5080)"
else
  (
    exec dotnet run --project hub/TheStacks.Hub/TheStacks.Hub.csproj --no-launch-profile --urls http://localhost:5080
  ) > .run/hub.log 2>&1 &
  echo $! > .run/hub.pid
  echo "start hub on http://localhost:5080"
fi

echo
echo "Waiting for the hub and the running backends..."
for _ in $(seq 1 90); do
  if curl -fsS http://localhost:5080/api/health >/dev/null 2>&1; then
    break
  fi
  sleep 1
done

for port in 5081 5082 5083 5084 5085 5086 5087 5088 5089 5090; do
  for _ in $(seq 1 30); do
    if curl -fsS "http://localhost:$port/api/health" >/dev/null 2>&1; then
      echo "  http://localhost:$port"
      break
    fi
    sleep 1
  done
done

echo
echo "The Stacks: http://localhost:5080"
echo "Logs: .run/<slug>.log"
