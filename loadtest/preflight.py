#!/usr/bin/env python3
"""Check that a freshly started pattern backend has the contract seed data."""

from __future__ import annotations

import json
import sys
import urllib.request


def get(base: str, path: str) -> object:
    request = urllib.request.Request(base + path, headers={"accept": "application/json"})
    with urllib.request.urlopen(request, timeout=10) as response:
        if response.status != 200:
            raise SystemExit(f"{path}: HTTP {response.status}")
        return json.load(response)


def main() -> int:
    if len(sys.argv) != 3:
        raise SystemExit("usage: preflight.py <base-url> <slug>")

    base, slug = sys.argv[1].rstrip("/"), sys.argv[2]
    health = get(base, "/api/health")
    if not isinstance(health, dict) or health.get("status") != "ok":
        raise SystemExit(f"/api/health is not ok: {health!r}")
    if health.get("pattern") != slug:
        raise SystemExit(f"/api/health reports pattern {health.get('pattern')!r}, expected {slug!r}")

    books = get(base, "/api/books")
    members = get(base, "/api/members")
    loans = get(base, "/api/loans")

    if not isinstance(books, list) or len(books) != 8:
        raise SystemExit(f"expected 8 books, got {len(books) if isinstance(books, list) else books!r}")
    if not isinstance(members, list) or len(members) != 3:
        raise SystemExit(
            f"expected 3 members, got {len(members) if isinstance(members, list) else members!r}"
        )
    if loans != []:
        raise SystemExit(f"expected no loans on the fresh database, got {len(loans)}")

    book_keys = {"BookId", "Title", "Author", "Isbn", "IsAvailable"}
    member_keys = {
        "MemberId",
        "FullName",
        "Email",
        "IsActive",
        "JoinedAt",
        "ActiveLoans",
        "OutstandingFines",
    }
    for book in books:
        missing = book_keys - set(book)
        if missing:
            raise SystemExit(f"book is missing PascalCase keys: {sorted(missing)}")
        if not book["IsAvailable"]:
            raise SystemExit(f"seed book {book['BookId']} is not available")
    for member in members:
        missing = member_keys - set(member)
        if missing:
            raise SystemExit(f"member is missing PascalCase keys: {sorted(missing)}")
        if member["ActiveLoans"] != 0 or float(member["OutstandingFines"]) != 0:
            raise SystemExit(f"seed member {member['MemberId']} has loans or fines")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
