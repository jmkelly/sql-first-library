#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

export STACKS_CONNECTION_STRING="${STACKS_CONNECTION_STRING:-Server=localhost,1433;User Id=sa;Password=Stacks_demo_2026!;TrustServerCertificate=True;Encrypt=False}"
export STACKS_TEST_CONNECTION_STRING="${STACKS_TEST_CONNECTION_STRING:-$STACKS_CONNECTION_STRING}"

docker compose up -d --wait

echo "== Hub =="
dotnet build hub/TheStacks.Hub/TheStacks.Hub.csproj --nologo
dotnet test hub/TheStacks.Hub.Tests/TheStacks.Hub.Tests.csproj --nologo

for solution in patterns/*/*.slnx; do
  [[ -e "$solution" ]] || continue
  echo
  echo "== $solution =="
  dotnet test "$solution" --nologo
done

echo
echo "All pattern solutions passed."
