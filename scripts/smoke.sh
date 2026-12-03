#!/usr/bin/env bash
set -euo pipefail

base="${1:-http://localhost:5080}"

patterns="$(
  curl -fsS "$base/api/patterns" |
    python3 -c 'import json,sys; print(" ".join(p["slug"] for p in json.load(sys.stdin)))'
)"

for slug in $patterns; do
  printf '%-20s ' "$slug"

  health="$(curl -fsS "$base/proxy/$slug/health")"
  printf '%s' "$health" |
    python3 -c 'import json,sys; body=json.load(sys.stdin); slug=sys.argv[1]; assert body.get("pattern")==slug, body; assert body.get("status")=="ok", body' "$slug"

  books="$(curl -fsS "$base/proxy/$slug/books")"
  members="$(curl -fsS "$base/proxy/$slug/members")"
  loans="$(curl -fsS "$base/proxy/$slug/loans")"

  printf '%s' "$books" |
    python3 -c 'import json,sys; rows=json.load(sys.stdin); assert rows, "no books"; assert all("BookId" in r and "Title" in r and "IsAvailable" in r for r in rows)'

  printf '%s' "$members" |
    python3 -c 'import json,sys; rows=json.load(sys.stdin); assert rows, "no members"; assert all("MemberId" in r and "FullName" in r and "OutstandingFines" in r for r in rows)'

  printf '%s' "$loans" |
    python3 -c 'import json,sys; rows=json.load(sys.stdin); assert isinstance(rows,list); assert all("LoanId" in r and "BookTitle" in r and "MemberName" in r for r in rows)'

  status="$(
    curl -s -o /dev/null -w '%{http_code}' \
      -X POST "$base/proxy/$slug/loans/999999/return"
  )"
  [[ "$status" == "404" ]] || {
    echo "expected 404 for unknown loan, got $status"
    exit 1
  }

  echo "ok"
done

echo "All patterns answered through the hub."
