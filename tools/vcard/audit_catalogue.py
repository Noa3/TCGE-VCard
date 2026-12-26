#!/usr/bin/env python3
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

"""Audit the generated VCard catalogue against the archived corpus.

The generator's job is to be useful; this script's job is to be suspicious. It answers
one question per rule, and every rule is something that would otherwise ship as a
silently wrong card:

  * is every source row accounted for — attached as a printing or listed as unattached?
  * does every playable identity carry art, and is no placeholder art stored?
  * does every evolution link resolve inside its own set to a lower power level?
  * is `textKind: rule` only claimed where text exists?
  * do the kinds agree with their stats (a VT has a power level, a Support does not)?

Exit code 0 means every check passed. Any failure prints the offending rows and exits 1,
so this can gate W0 acceptance instead of being advisory.

Usage:
    python3 tools/vcard/audit_catalogue.py            # content checks against the corpus
    python3 tools/vcard/audit_catalogue.py --verify   # committed file == fresh generation
"""

from __future__ import annotations

import json
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CORPUS = ROOT / "docs" / "research" / "vcard"
CATALOGUE = ROOT / "src" / "TCGEngine.Games.VCard" / "Data" / "vcard-cards.json"

ALLOWED_ART_HOSTS = ("cdn.gamersupps.gg", "gamersupps.s3.us-east-2.amazonaws.com")
KINDS = {"Vt", "Mascot", "Support", "World"}
NO_POWER_LEVEL = {"Mascot", "Support", "World"}

# The element ring as stated by rule 4.3.1.1–4.3.1.2 of the pinned snapshot. The card corpus
# also carries `strength` per card, and it disagrees with the ring on a minority of identities.
# That is an open question for a human (see docs/research/vcard/rules/EXTRACTION.md), so this
# script *reports* the deviations instead of failing on them — a silent divergence would be the
# bug, a named one is a question.
ELEMENT_RING = {"Fire": "Grass", "Grass": "Platinum", "Platinum": "Electric",
                "Electric": "Water", "Water": "Fire", "Divine": "Chaos"}


class Audit:
    def __init__(self) -> None:
        self.failures: list[str] = []

    def check(self, ok: bool, message: str) -> None:
        if not ok:
            self.failures.append(message)

    def report(self) -> int:
        if not self.failures:
            print("audit: all checks passed")
            return 0
        print(f"audit: {len(self.failures)} failure(s)", file=sys.stderr)
        for failure in self.failures:
            print(f"  - {failure}", file=sys.stderr)
        return 1


def main(argv: list[str] | None = None) -> int:
    argv = list(sys.argv[1:] if argv is None else argv)

    # `--verify` enforces the generator's monopoly: the committed catalogue must be byte-identical
    # to a fresh generation. Without this, "hand-editing the JSON is forbidden" is a comment, and a
    # hand-edited file would pass every content check because those check internal consistency.
    if "--verify" in argv:
        import subprocess
        import tempfile

        with tempfile.TemporaryDirectory(prefix="vcard-verify-") as tmp:
            fresh = Path(tmp) / "catalogue.json"
            run = subprocess.run(
                [sys.executable, str(ROOT / "tools" / "vcard" / "generate_catalog.py"),
                 "--out", str(fresh)],
                capture_output=True, text=True,
            )
            if run.returncode != 0:
                print(run.stdout)
                print(run.stderr, file=sys.stderr)
                print(f"verify: the generator failed with exit {run.returncode}", file=sys.stderr)
                return 1
            if CATALOGUE.read_bytes() != fresh.read_bytes():
                print("verify: the committed catalogue differs from a fresh generation",
                      file=sys.stderr)
                print("  -> it was edited by hand, or the corpus changed without regenerating",
                      file=sys.stderr)
                return 1
        print("verify: committed catalogue is byte-identical to a fresh generation")
        return 0

    audit = Audit()
    catalogue = json.loads(CATALOGUE.read_text(encoding="utf-8"))
    cards = catalogue["cards"]
    unattached = catalogue.get("unattachedPrintings", [])

    # ---- 1. Row accounting: every corpus row is attached or named as unattached ----
    corpus_rows = 0
    for slug in ("rising-stars", "awakened-worlds", "divine-chaos", "fractured-paradox"):
        payload = json.loads((CORPUS / f"{slug}.json").read_text(encoding="utf-8"))
        corpus_rows += len(payload["cards"])
    attached_rows = sum(len(c["sourceCardIds"]) for c in cards) + len(unattached)
    audit.check(
        attached_rows == corpus_rows,
        f"row accounting: corpus={corpus_rows}, attached+unattached={attached_rows}",
    )

    # ---- 2. Identity uniqueness and required fields ----
    ids = [c["id"] for c in cards]
    duplicates = [card_id for card_id, count in Counter(ids).items() if count > 1]
    audit.check(not duplicates, f"duplicate identity ids: {duplicates[:10]}")
    audit.check(all(c["id"] for c in cards), "an identity has an empty id")
    audit.check(
        all(c["kind"] in KINDS for c in cards),
        f"unknown kinds: {sorted({c['kind'] for c in cards} - KINDS)}",
    )
    audit.check(
        catalogue.get("dataVersion", "").startswith("vcard-")
        and len(catalogue["dataVersion"]) == len("vcard-") + 12,
        f"dataVersion is not a content hash: {catalogue.get('dataVersion')!r}",
    )

    # ---- 3. Stats agree with kind ----
    for card in cards:
        if card["kind"] == "Vt":
            audit.check(
                card["powerLevel"] in {8, 9, 10},
                f"{card['id']}: Vt without a printed power level ({card['powerLevel']})",
            )
        elif card["kind"] in NO_POWER_LEVEL:
            audit.check(
                card["powerLevel"] is None,
                f"{card['id']}: {card['kind']} carries power level {card['powerLevel']}",
            )

    # ---- 4. Every identity has at least one printing with usable art ----
    for card in cards:
        audit.check(bool(card["printings"]), f"{card['id']}: no printings")
        usable = [p for p in card["printings"] if p.get("art")]
        audit.check(bool(usable), f"{card['id']}: no printing carries an art URL")
        for printing in usable:
            url = printing["art"]
            audit.check(
                any(host in url for host in ALLOWED_ART_HOSTS),
                f"{card['id']}: art from an unexpected host: {url}",
            )
            audit.check(
                "Placeholder" not in url,
                f"{card['id']}: placeholder art stored as the real picture: {url}",
            )

    # ---- 4b. Playability: the flag matches the printings, and no card is unplayable ----
    # The source marks printability per printing (first editions, God Rares, box toppers and
    # promos are collector-only). A card the deck builder offers must have at least one
    # playable printing, or a legal-looking deck becomes unplayable at the table.
    for card in cards:
        audit.check("playable" in card, f"{card['id']}: no playable flag")
        expected = any(p.get("playable") for p in card["printings"])
        audit.check(
            card.get("playable") == expected,
            f"{card['id']}: playable={card.get('playable')} but printings say {expected}",
        )
        audit.check(
            expected,
            f"{card['id']}: no playable printing at all (only collector ranks)",
        )

    # ---- 5. Text claims match the text that is actually there ----
    for card in cards:
        if card["textKind"] == "rule":
            audit.check(bool(card["text"]), f"{card['id']}: textKind=rule with no text")
        if card["text"] is None:
            audit.check(card["textKind"] == "none", f"{card['id']}: no text but textKind={card['textKind']}")

    # ---- 6. Evolution links resolve inside their own set, to a lower stage ----
    by_id = {c["id"]: c for c in cards}
    for card in cards:
        source = card["evolvesFrom"]
        if source is None:
            continue
        target = by_id.get(source)
        audit.check(target is not None, f"{card['id']}: evolvesFrom {source} does not exist")
        if target is not None:
            audit.check(target["setCode"] == card["setCode"], f"{card['id']}: evolution crosses sets")
            audit.check(
                (target["powerLevel"] or 0) < (card["powerLevel"] or 0),
                f"{card['id']}: evolution from {target['powerLevel']} to {card['powerLevel']} is not upward",
            )

    # ---- 7. Unattached printings carry a stated reason ----
    for row in unattached:
        audit.check(bool(row.get("reason")), f"unattached row without reason: {row}")

    # ---- 8. Report (do not fail) where card data disagrees with the element ring ----
    # Rule 4.3.1.1 states the ring. The corpus carries per-card strength, and it disagrees on a
    # minority. This is an open question with a citation, not an error in the catalogue, so it is
    # printed with its count and per-set breakdown rather than raised as a failure.
    deviations: list[tuple[str, str, str, str]] = []
    weakness_mismatches: list[tuple[str, str, str]] = []
    reverse = {beaten: bearer for bearer, beaten in ELEMENT_RING.items()}
    for card in cards:
        element, strength, weakness = card["element"], card["strength"], card["weakness"]
        if not element:
            continue
        # Chaos is defined per card by the rules, so it is neither ring nor deviation.
        if element != "Chaos" and strength and ELEMENT_RING.get(element) != strength:
            deviations.append((card["setCode"], card["name"], element, strength))
        if element != "Chaos" and weakness and reverse.get(element) != weakness:
            weakness_mismatches.append((card["setCode"], card["name"], weakness))

    audit.check(
        not weakness_mismatches,
        f"weakness disagrees with the element ring on {len(weakness_mismatches)} card(s): "
        f"{weakness_mismatches[:5]}",
    )

    # ---- report ----
    print(f"identities: {len(cards)}")
    print(f"attached source rows: {attached_rows - len(unattached)}  unattached: {len(unattached)}  corpus: {corpus_rows}")
    for code in ("RS", "AW", "DC", "FP"):
        mine = [c for c in cards if c["setCode"] == code]
        print(f"  {code}: identities={len(mine):3} printings={sum(len(c['printings']) for c in mine):4} "
              f"kinds={dict(Counter(c['kind'] for c in mine))}")
    print(f"  text kinds: {dict(Counter(c['textKind'] for c in cards))}")
    print(f"  element-ring deviations (card data vs rule 4.3.1.1): {len(deviations)}")
    for code in ("RS", "AW", "DC", "FP"):
        mine = [d for d in deviations if d[0] == code]
        if mine:
            print(f"    {code}: {len(mine)} e.g. {mine[:2]}")
    return audit.report()


if __name__ == "__main__":
    raise SystemExit(main())
