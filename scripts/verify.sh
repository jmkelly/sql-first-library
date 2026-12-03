#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

unset STACKS_CONNECTION_STRING
unset STACKS_TEST_CONNECTION_STRING
export STACKS_DB_DIR="${STACKS_DB_DIR:-$PWD/.run/test-data}"
mkdir -p "$STACKS_DB_DIR"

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
