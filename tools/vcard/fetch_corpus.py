#!/usr/bin/env python3
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

"""Fetch the official VCard card corpus from vcardtcg.com into docs/research/vcard/.

Why this exists
---------------
The card browser is a Next.js page. Its card data does not arrive as a separate JSON
API; it is embedded in the React Server Components "flight" payload as
``self.__next_f.push([1, "<chunk>"])``. Concatenating those chunks yields a text blob
that contains ``initialCardsData``: one bucket per printed category, each holding the
cards of that set with their rules text, element, level, strength/weakness and both
printing variants.

That blob is the only honest machine-readable source for card text we have found, so it
is what this script stores. It archives the *data*, not the page, and records the URL and
fetch date next to it — a catalogue generated from it can therefore always say which pull
it came from.

What is deliberately not stored
-------------------------------
Nothing but the card data. No HTML, no images. Card art stays at the CDN and is never
committed; the catalogue keeps the URL the official site handed out, nothing more.

Usage
-----
    python3 tools/vcard/fetch_corpus.py            # all sets
    python3 tools/vcard/fetch_corpus.py rising-stars

Exit code is non-zero if a set could not be parsed, so a CI step cannot mistake a broken
selector for an empty set.
"""

from __future__ import annotations

import json
import re
import sys
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs" / "research" / "vcard"
BASE = "https://www.vcardtcg.com/cards/"

# The four published sets, in release order. Slugs are the site's own.
SETS = {
    "rising-stars": {"setCode": "RS", "setId": 1, "name": "Rising Stars"},
    "awakened-worlds": {"setCode": "AW", "setId": 2, "name": "Awakened Worlds"},
    "divine-chaos": {"setCode": "DC", "setId": 3, "name": "Divine Chaos"},
    "fractured-paradox": {"setCode": "FP", "setId": 4, "name": "Fractured Paradox"},
}

USER_AGENT = (
    "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 "
    "(KHTML, like Gecko) Chrome/122.0 Safari/537.36"
)

FLIGHT_CHUNK = re.compile(r'self\.__next_f\.push\(\[1,("(?:[^"\\]|\\.)*")\]\)')


def fetch_html(slug: str) -> str:
    request = urllib.request.Request(BASE + slug, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(request, timeout=90) as response:
        if response.status != 200:
            raise RuntimeError(f"{slug}: HTTP {response.status}")
        return response.read().decode("utf-8", errors="replace")


def flight_text(html: str) -> str:
    chunks = FLIGHT_CHUNK.findall(html)
    if not chunks:
        raise RuntimeError("no React flight chunks found — the page shape changed")
    return "".join(json.loads(chunk) for chunk in chunks)


def embedded_object(text: str, key: str):
    """Decode the JSON object that follows ``"<key>":`` in the flight text."""
    marker = f'"{key}":'
    index = text.find(marker)
    if index < 0:
        raise RuntimeError(f"key {key!r} not present in the payload")
    start = text.find("{", index)
    if start < 0:
        raise RuntimeError(f"key {key!r} has no object value")
    value, _ = json.JSONDecoder().raw_decode(text, start)
    return value


def main(argv: list[str]) -> int:
    wanted = argv[1:] or list(SETS)
    unknown = [slug for slug in wanted if slug not in SETS]
    if unknown:
        print(f"unknown set(s): {', '.join(unknown)}", file=sys.stderr)
        return 2

    OUT.mkdir(parents=True, exist_ok=True)
    failures = 0

    for slug in wanted:
        meta = SETS[slug]
        try:
            html = fetch_html(slug)
            buckets = embedded_object(flight_text(html), "initialCardsData")
        except Exception as error:  # noqa: BLE001 - reported, not swallowed
            print(f"{slug}: FAILED — {error}", file=sys.stderr)
            failures += 1
            continue

        cards = [card for bucket in buckets.values() for card in bucket]
        payload = {
            "source": BASE + slug,
            "fetchedAt": datetime.now(timezone.utc).isoformat(timespec="seconds"),
            "set": meta,
            "buckets": {name: len(items) for name, items in buckets.items()},
            "cards": cards,
        }
        target = OUT / f"{slug}.json"
        target.write_text(json.dumps(payload, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
        print(f"{slug}: {len(cards)} card identities, {len(buckets)} buckets -> {target.relative_to(ROOT)}")

    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
