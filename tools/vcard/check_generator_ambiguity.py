#!/usr/bin/env python3
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

"""Prove the generator's ambiguity path — the branch the real corpus never reaches.

Why this exists
---------------
In the committed corpus all 47 unattached printings have reason ``no unique identity``, i.e. an
empty candidate list. The branch that *writes* candidates therefore never executes in a real run,
so a bug there would ship silently. One did: the candidate ids were read from identities before
the canonical ids existed, so every candidate would have been written as ``""``. It was fixed, and
this script is the evidence that the fix works — without it the fix is a claim.

What it does
------------
1. Builds a throwaway corpus with two cards that share a name but differ in element, plus a third
   row of a collector rarity that matches both. That is exactly the ambiguous case.
2. Runs the real generator against it (``--corpus``/``--out``) and reads the output.
3. Asserts the ambiguous row carries **two real ids that exist in the catalogue**, and that a row
   with no counterpart carries an empty list and the matching reason.
4. Asserts nothing internal (``_candidates``) leaks into the written file.

Exit code 0 means the generator's ambiguity reporting is proven. Anything else prints the failure.

Usage:
    python3 tools/vcard/check_generator_ambiguity.py
"""

from __future__ import annotations

import json
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GENERATOR = ROOT / "tools" / "vcard" / "generate_catalog.py"


def variant(name: str, playable: bool) -> dict:
    return {
        "unlimited": {
            "url": f"https://cdn.gamersupps.gg/fixture/{name}.png",
            "edition": "unlimited",
            "playable": playable,
            "collectible": True,
            "imageUrl": f"https://cdn.gamersupps.gg/fixture/{name}.png",
        }
    }


def card(name: str, bucket: str, element: str | None, level: str | None,
         number: int, text: str, playable: bool = True) -> dict:
    return {
        "cardId": f"CARD#{number}",
        "cardNumber": number,
        "name": name,
        "cardType": bucket,
        "element": element,
        "level": level,
        "strength": None,
        "weakness": None,
        "cardDescription": text,
        "personalityId": f"person-{name.lower()}",
        "personalityName": name,
        "artistName": "Fixture Artist",
        "clarifications": [],
        "variants": variant(name, playable),
    }


def main() -> int:
    failures: list[str] = []

    with tempfile.TemporaryDirectory(prefix="vcard-ambiguity-") as tmp:
        corpus = Path(tmp) / "corpus"
        corpus.mkdir()
        out = Path(tmp) / "catalogue.json"

        # Two identities share the name "Twin" but differ in element, so a later row that names
        # "Twin" without an element cannot be attributed to either one.
        payload = {
            "source": "fixture",
            "fetchedAt": "2026-12-05T00:00:00+00:00",
            "set": {"setCode": "TS", "setId": 99, "name": "Test Set"},
            "buckets": {},
            "cards": [
                card("Twin", "UNCOMMON", "FIRE", "8", 1, "Snap: Draw 1 card."),
                card("Twin", "UNCOMMON", "WATER", "8", 2, "Snap: Draw 2 cards."),
                # Ambiguous: same name, no element, no level, different text.
                card("Twin", "GOD_RARE", None, None, 3, "Collector reprint, no element.", False),
                # Unattributable: nothing else in this set carries the name.
                card("Lonely", "PROMO", "GRASS", "9", 4, "Promo text.", False),
            ],
        }
        (corpus / "test-set.json").write_text(json.dumps(payload), encoding="utf-8")

        run = subprocess.run(
            [sys.executable, str(GENERATOR), "--corpus", str(corpus),
             "--out", str(out), "--sets", "test-set"],
            capture_output=True, text=True,
        )
        if run.returncode != 0:
            print(run.stdout)
            print(run.stderr, file=sys.stderr)
            print(f"generator failed with exit {run.returncode}", file=sys.stderr)
            return 1

        catalogue = json.loads(out.read_text(encoding="utf-8"))
        ids = {c["id"] for c in catalogue["cards"]}
        orphans = catalogue["unattachedPrintings"]
        raw = out.read_text(encoding="utf-8")

        if "_candidates" in raw:
            failures.append("internal key '_candidates' leaked into the written catalogue")

        ambiguous = [o for o in orphans if o["reason"] == "ambiguous identity"]
        if len(ambiguous) != 1:
            failures.append(f"expected exactly 1 ambiguous orphan, got {len(ambiguous)}")
        else:
            candidates = ambiguous[0]["candidates"]
            if len(candidates) != 2:
                failures.append(f"ambiguous orphan should name 2 candidates, got {candidates}")
            for candidate in candidates:
                if not candidate:
                    failures.append("ambiguous orphan wrote an empty candidate id")
                elif candidate not in ids:
                    failures.append(f"candidate id {candidate!r} is not in the catalogue")

        unattributable = [o for o in orphans if o["reason"] == "no unique identity"]
        if len(unattributable) != 1:
            failures.append(f"expected exactly 1 unattributable orphan, got {len(unattributable)}")
        elif unattributable[0]["candidates"]:
            failures.append("unattributable orphan should carry no candidates")

    if failures:
        print(f"ambiguity check: {len(failures)} failure(s)", file=sys.stderr)
        for failure in failures:
            print(f"  - {failure}", file=sys.stderr)
        return 1

    print("ambiguity check: passed")
    print(f"  ambiguous orphan candidates: 2 real ids, no empty strings, no leaked keys")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
