#!/usr/bin/env bash
set -euo pipefail

base="${1:-http://localhost:5080}"

python3 - "$base" <<'PY'
import json
import re
import subprocess
import sys
import urllib.request

base = sys.argv[1].rstrip("/")
patterns = json.load(urllib.request.urlopen(f"{base}/api/patterns"))

for pattern in patterns:
    slug = pattern["slug"]
    url = f"{base}/?pattern={slug}"
    dom = subprocess.run(
        [
            "chromium",
            "--headless",
            "--no-sandbox",
            "--disable-gpu",
            "--virtual-time-budget=6000",
            "--dump-dom",
            url,
        ],
        check=True,
        capture_output=True,
        text=True,
    ).stdout

    assert '<article class="book-card' in dom, f"{slug}: no book cards"
    assert dom.count('<article class="book-card') == 8, f"{slug}: expected 8 books"
    assert dom.count('<article class="member-row') == 3, f"{slug}: expected 3 members"
    assert 'id="db-status-text">Live' in dom, f"{slug}: backend not live"
    assert f'id="database-name">{pattern["database"]}' in dom, f"{slug}: wrong database"
    assert f'id="headline-text">{pattern["headline"]}' in dom, f"{slug}: wrong headline"
    assert f'id="headline-emphasis">{pattern["headlineEmphasis"]}' in dom, f"{slug}: wrong emphasis"
    for candidate in patterns:
        assert f'<option value="{candidate["slug"]}">' in dom, f"{slug}: missing {candidate['slug']} option"

    print(f"{slug:20} ui ok")

print("All patterns render through the shared UI.")
PY
