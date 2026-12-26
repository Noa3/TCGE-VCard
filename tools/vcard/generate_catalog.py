#!/usr/bin/env python3
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

"""Generate the VCard card catalogue from the archived corpus.

Input:  docs/research/vcard/<set>.json   (written by tools/vcard/fetch_corpus.py)
Output: src/TCGEngine.Games.VCard/Data/vcard-cards.json

Identity versus printing
------------------------
The card browser lists *printings*: the same playable card appears once per rarity bucket
(UNCOMMON / RARE / ULTRA_RARE / GOD_RARE / SECRET_RARE / BOX_TOPPER / PROMO / PARADOX)
and once per edition (firstEdition / unlimited). Behaviour must not depend on which of
those a player owns, so this generator emits one **identity** per (name, kind, power
level, element) and hangs every source row under it as a *printing* — exactly the split
other card-text modules use for their printings and types.

What is derived and what is refused
-----------------------------------
Derived from the printed data: name, kind, power level, element, strength/weakness,
rules text, art URL per printing, playability flag, artist and creator.

Derived with a rule that is written down here because it is a judgement: the *kind*.
The bucket alone is not enough (GOD_RARE is a rarity, not a card kind; Set 2 stores no
`level` for most cards). The rule is, in order:

1. bucket MASCOT  -> Mascot
2. bucket SUPPORT -> Support
3. bucket WORLD   -> World
4. numeric level 8/9/10 -> Vt with that power level
5. otherwise      -> Unclassified, and the row is listed in the report

Nothing is invented for an Unclassified row: it keeps its text and art, and the audit
names it so a human decides rather than a regex.

`textKind` is recorded because the source field `cardDescription` is **not** always rules
text: PL9/PL10 printings and Promos carry flavour or product text there. A reader that
treats that prose as a rule would build a game nobody plays, so the classification is
stored next to the text and the reader may only read `rule`.

Usage
-----
    python3 tools/vcard/generate_catalog.py            # write the catalogue + report
    python3 tools/vcard/generate_catalog.py --check     # report only, no write
"""

from __future__ import annotations

import hashlib
import json
import re
import sys
import unicodedata
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CORPUS = ROOT / "docs" / "research" / "vcard"
OUT = ROOT / "src" / "TCGEngine.Games.VCard" / "Data" / "vcard-cards.json"

SET_ORDER = ["rising-stars", "awakened-worlds", "divine-chaos", "fractured-paradox"]

# Buckets that describe a card *kind* directly.
KIND_BUCKETS = {"MASCOT": "Mascot", "SUPPORT": "Support", "WORLD": "World"}

# Buckets that are rarities/art variants of a card that also appears in a main bucket.
# Their rows are attached as printings, never as their own identity — unless no main
# bucket carries the name, in which case the row keeps its own identity and is flagged.
VARIANT_BUCKETS = {"BOX_TOPPER", "GOD_RARE", "PROMO", "SECRET_RARE", "PARADOX"}
MAIN_BUCKETS = {"UNCOMMON", "RARE", "ULTRA_RARE", "MASCOT", "SUPPORT", "WORLD"}

# Words that only appear in rules text. Used to separate rules from flavour in
# `cardDescription`; two hits are a rule, zero hits in a quoted/italic line are flavour.
RULE_WORDS = re.compile(
    r"\b(?:PL|VT|VTs|Opp|draw|discard|Mascot|Support|Ally|Boost|Reinforcement|Lock|Echo|Coin|Coins|"
    r"Mana|Backstage|Active|deck|hand|combat|shuffle|search|evolve|evolves|trigger|Snap|Jolt|Grow|"
    r"Decay|Chain|Tide|Surge|Unity|Invoke|Bless|Exalt|Corrupt|Fracture|Calamity|Havoc|Burn|Submerge|"
    r"Undertow|Coastline|Bloom|Aftershock|Circuit|Fuel|Ash|Feed|Greed|Revive|Crit)\b"
)

# When a variant bucket's name matches several identities, the bucket itself says which
# rank it belongs to: a God Rare is the collector version of the highest playable rank of
# that card, a Secret Rare repeats the Support/World slot. Box Toppers carry no such hint
# and stay unattached rather than guessed.
BUCKET_PREFERRED_KIND = {
    "GOD_RARE": ("Vt",),
    "SECRET_RARE": ("Support", "World", "Mascot"),
    "PROMO": ("Vt", "Mascot", "Support", "World"),
}
RANK_ORDER = {"ULTRA_RARE": 0, "GOD_RARE": 0, "RARE": 1, "UNCOMMON": 2,
              "MASCOT": 3, "SUPPORT": 3, "WORLD": 3}

ELEMENTS = {
    "fire": "Fire", "water": "Water", "grass": "Grass", "platinum": "Platinum",
    "electric": "Electric", "divine": "Divine", "chaos": "Chaos", "neutral": "Neutral",
}


def norm(value: str | None) -> str:
    text = unicodedata.normalize("NFKD", (value or "").strip().lower())
    return re.sub(r"[^a-z0-9]+", " ", text).strip()


def element(value: str | None) -> str | None:
    key = (value or "").strip().lower()
    return ELEMENTS.get(key)


def power_level(row: dict) -> int | None:
    raw = str(row.get("level") or "").strip()
    return int(raw) if raw in {"8", "9", "10"} else None


def kind_of(row: dict) -> str:
    bucket = row.get("cardType")
    if bucket in KIND_BUCKETS:
        return KIND_BUCKETS[bucket]
    if power_level(row) is not None:
        return "Vt"
    return "Unclassified"


def text_kind(text: str | None, kind: str, power_level: int | None) -> str:
    """Classify what the publisher actually put into `cardDescription`.

    The card's structure decides, the vocabulary only confirms it. VCard prints an ability
    on PL8 VTs, Mascots, Supports and Worlds, and flavour or product prose on the PL9/PL10
    evolutions — measured over the whole corpus: of the PL9/PL10 rows, 419 of 423 are
    prose. A keyword vote alone would therefore *discard real rules* the moment a PL10
    does print one, which is silent under-coverage. So a structurally unexpected text is
    classified `maybe-rule`: it stays on the human review list instead of being quietly
    re-labelled flavour, and a reader may not parse it without that review.
    """
    body = (text or "").strip()
    if not body:
        return "none"
    hits = len(RULE_WORDS.findall(body))
    expects_rule = kind != "Vt" or power_level == 8
    if expects_rule:
        return "rule" if hits >= 2 else "maybe-rule"
    return "maybe-rule" if hits >= 2 else "flavor"


def printings_of(row: dict) -> list[dict]:
    """One entry per edition the site lists, keeping the URL it handed out."""
    out = []
    for name, variant in (row.get("variants") or {}).items():
        out.append({
            "edition": variant.get("edition") or name,
            "rarity": row.get("cardType"),
            "art": variant.get("imageUrl") or variant.get("url"),
            "playable": bool(variant.get("playable")),
            "collectible": bool(variant.get("collectible")),
        })
    return out


def identity_key(row: dict, set_code: str) -> tuple:
    return (set_code, norm(row.get("name")), kind_of(row), power_level(row), element(row.get("element")))


def _arg(argv: list[str], name: str) -> str | None:
    """Read ``--name value`` or ``--name=value``. Absent means the default is used."""
    prefix = name + "="
    for index, value in enumerate(argv):
        if value == name and index + 1 < len(argv):
            return argv[index + 1]
        if value.startswith(prefix):
            return value[len(prefix):]
    return None


def main(argv: list[str]) -> int:
    check_only = "--check" in argv

    # The real run uses the committed corpus in release order. A test may point the generator at
    # a temporary corpus with its own slugs, which is how the ambiguity path gets exercised at all:
    # in the real data every unattached printing has no candidate, so that branch would ship
    # untested otherwise.
    corpus_dir = Path(_arg(argv, "--corpus") or CORPUS)
    out_path = Path(_arg(argv, "--out") or OUT)
    forced_sets = _arg(argv, "--sets")
    if forced_sets:
        order = forced_sets.split(",")
    elif _arg(argv, "--corpus") is None:
        order = list(SET_ORDER)
    else:
        order = [p.stem for p in sorted(corpus_dir.glob("*.json"))]

    sets = {}
    for slug in order:
        path = corpus_dir / f"{slug}.json"
        if not path.exists():
            print(f"missing corpus file: {path}", file=sys.stderr)
            return 2
        sets[slug] = json.loads(path.read_text(encoding="utf-8"))

    identities: dict[tuple, dict] = {}
    orphans: list[dict] = []
    unclassified: list[dict] = []

    def new_identity(row: dict, slug: str, meta: dict) -> dict:
        text = (row.get("cardDescription") or "").strip() or None
        kind = kind_of(row)
        level = power_level(row)
        number = row.get("cardNumber")
        return {
            # Provisional: rebuilt from the cluster's smallest printed number once every
            # row has been attached, because a printing's own number is not stable enough
            # to name the card that replays pin.
            "id": "",
            "name": row.get("name"),
            "set": meta["name"],
            "setCode": meta["setCode"],
            "collectorNumber": str(number) if isinstance(number, int) else None,
            "kind": kind,
            "powerLevel": level,
            "element": element(row.get("element")),
            "strength": element(row.get("strength")),
            "weakness": element(row.get("weakness")),
            "text": text,
            "textKind": text_kind(text, kind, level),
            "keywords": [],
            "evolvesFrom": None,
            "personalityId": row.get("personalityId"),
            "artist": row.get("artistName"),
            "creator": row.get("personalityName"),
            "clarifications": [c for c in (row.get("clarifications") or []) if c],
            "printings": [],
            "sourceCardIds": [],
            "_numbers": [],
        }

    for slug in order:
        payload = sets[slug]
        meta = payload["set"]

        # Pass 1: main buckets define identities.
        for row in payload["cards"]:
            if row.get("cardType") not in MAIN_BUCKETS:
                continue
            key = identity_key(row, meta["setCode"])
            item = identities.get(key)
            if item is None:
                item = identities[key] = new_identity(row, slug, meta)
            elif item["text"] is None and (row.get("cardDescription") or "").strip():
                # A later printing can carry the text an earlier one lacked.
                item["text"] = row["cardDescription"].strip()
                item["textKind"] = text_kind(item["text"], item["kind"], item["powerLevel"])
            item["printings"].extend(printings_of(row))
            item["sourceCardIds"].append(row.get("cardId"))
            item["_numbers"].append(row.get("cardNumber"))
            if item["kind"] == "Unclassified":
                unclassified.append({"setCode": meta["setCode"], "name": row.get("name"),
                                     "bucket": row.get("cardType"), "id": item["id"]})

        # Pass 2: variant buckets attach to the identity that carries the same name.
        for row in payload["cards"]:
            bucket = row.get("cardType")
            if bucket not in VARIANT_BUCKETS:
                continue
            name = norm(row.get("name"))
            candidates = [item for item in identities.values()
                          if item["setCode"] == meta["setCode"] and norm(item["name"]) == name]
            # Narrow by element when the source gives one, and by power level when it does.
            elem = element(row.get("element"))
            if elem is not None:
                candidates = [i for i in candidates if i["element"] == elem] or candidates
            level = power_level(row)
            if level is not None:
                candidates = [i for i in candidates if i["powerLevel"] == level] or candidates
            # The printed text is the strongest hint the source gives: a rarity variant
            # repeats the text of the card it reprints. It is what identifies a God Rare
            # as the collector version of the PL10 and a Paradox row as a Mascot repeat.
            row_text = (row.get("cardDescription") or "").strip()
            if len(candidates) > 1 and row_text:
                by_text = [i for i in candidates if (i["text"] or "").strip() == row_text]
                if by_text:
                    candidates = by_text
            # The bucket itself names the rank it belongs to (a God Rare is the collector
            # version of the highest playable rank; a Secret Rare repeats the support slot).
            preferred = BUCKET_PREFERRED_KIND.get(bucket)
            if preferred and len(candidates) > 1:
                by_kind = [i for i in candidates if i["kind"] in preferred]
                candidates = by_kind or candidates
            if len(candidates) > 1:
                # Last resort that is still a rule and not a guess: prefer the identity that
                # already owns the highest-ranked playable printing of that name.
                def best_rank(item: dict) -> int:
                    return min((RANK_ORDER.get(p.get("rarity"), 9) for p in item["printings"]), default=9)
                candidates = sorted(candidates, key=best_rank)
                if best_rank(candidates[0]) == best_rank(candidates[1]):
                    candidates = candidates  # genuinely ambiguous: keep for the orphan report
                else:
                    candidates = candidates[:1]
            if len(candidates) == 1:
                item = candidates[0]
                item["printings"].extend(printings_of(row))
                item["sourceCardIds"].append(row.get("cardId"))
                item["_numbers"].append(row.get("cardNumber"))
                continue
            orphans.append({
                "setCode": meta["setCode"],
                "name": row.get("name"),
                "bucket": bucket,
                # Resolved after the canonical ids exist: see the note below.
                "candidates": [],
                "_candidates": candidates,
                "cardId": row.get("cardId"),
                "reason": "no unique identity" if not candidates else "ambiguous identity",
            })

    # Canonical ids, collector numbers and playability, assigned only after every row has
    # been clustered. Replays pin card definition ids, so an id must not depend on which
    # printing happened to be read first: it is the smallest printed number of the card.
    used_ids: set[str] = set()
    for item in identities.values():
        numbers = [n for n in item.pop("_numbers", []) if isinstance(n, int)]
        if numbers:
            item["collectorNumber"] = str(min(numbers))
            suffix = f"{min(numbers):03d}"
        else:
            digits = sorted((re.sub(r"\D", "", str(s)) for s in item["sourceCardIds"]),
                            key=lambda d: (len(d), d))
            suffix = digits[0] if digits and digits[0] else "000"
            item["collectorNumber"] = None
        base = f"vcard:{item['setCode'].lower()}-{suffix}"
        candidate, counter = base, 2
        while candidate in used_ids:
            candidate = f"{base}-{counter}"
            counter += 1
        used_ids.add(candidate)
        item["id"] = candidate
        # The source marks printability per printing (first editions and collector ranks
        # are not playable). A card whose every printing is unplayable must not be deckable,
        # so the flag belongs on the identity the deck builder sees.
        item["playable"] = any(p.get("playable") for p in item["printings"])

    # Orphan records are built in Pass 2, before any identity has its canonical id, so their
    # candidate lists can only be written now. Writing `[i["id"] for i in candidates]` at
    # creation time stored an empty string for every candidate and destroyed exactly the
    # diagnosis the field exists for.
    for orphan in orphans:
        orphan["candidates"] = [c["id"] for c in orphan.pop("_candidates", [])]
        # Guard: a candidate that is empty or unknown means the resolution ran against the wrong
        # stage again. Failing here is cheap; failing silently ships a lost diagnosis.
        for candidate in orphan["candidates"]:
            if not candidate or candidate not in used_ids:
                raise SystemExit(
                    f"orphan {orphan.get('name')!r}: candidate id {candidate!r} is empty or unknown"
                )

    # Evolution links inside a set: the PL8/PL9 of the same personality.
    by_personality = defaultdict(list)
    for item in identities.values():
        if item["kind"] == "Vt" and item["personalityId"]:
            by_personality[(item["setCode"], item["personalityId"])].append(item)
    unresolved_evolution = []
    for (set_code, personality), stages in by_personality.items():
        for item in stages:
            if item["powerLevel"] in (9, 10):
                lower = sorted((s for s in stages if s["powerLevel"] and s["powerLevel"] < item["powerLevel"]),
                               key=lambda s: s["powerLevel"])
                if lower:
                    item["evolvesFrom"] = lower[-1]["id"]
                else:
                    unresolved_evolution.append(item["id"])

    set_rank = {sets[slug]["set"]["setCode"]: index for index, slug in enumerate(order)}
    cards = sorted(identities.values(), key=lambda c: (set_rank[c["setCode"]], c["id"]))

    catalogue = {
        "formatVersion": "1",
        # A content hash, not a month stamp: `MatchReplay.CardDataVersion` points here, and a
        # mid-month data change that kept the same stamp would make two different catalogues
        # look identical to a replay that is meant to be reproducible.
        "dataVersion": "vcard-" + hashlib.sha256(
            json.dumps(cards, ensure_ascii=False, sort_keys=True, separators=(",", ":")).encode("utf-8")
        ).hexdigest()[:12],
        "sourceFetchDate": max(payload["fetchedAt"] for payload in sets.values()),
        "rulesVersion": "vcard-rules-2026-01-15",
        "cards": cards,
        # Collector-only printings whose card has no playable identity in the same set:
        # promos for creators whose card was never printed in a main bucket, and box
        # toppers of older cards. They are kept here rather than dropped, because a
        # collection view may want them and because "not attached" is a fact worth
        # reporting, not a silence. The playable catalogue never reads this list.
        "unattachedPrintings": orphans,
    }

    # ---- report ----
    print(f"sets: {len(sets)}")
    total_printings = 0
    for slug in order:
        payload = sets[slug]
        code = payload["set"]["setCode"]
        mine = [c for c in cards if c["setCode"] == code]
        printings = sum(len(c["printings"]) for c in mine)
        total_printings += printings
        kinds = Counter(c["kind"] for c in mine)
        texts = Counter(c["textKind"] for c in mine)
        print(f"\n{code} {payload['set']['name']}")
        print(f"  identities={len(mine):4}  printings={printings:4}  {dict(kinds)}")
        print(f"  textKind={dict(texts)}")
    print(f"\nTOTAL identities={len(cards)}  printings={total_printings}")
    print(f"unclassified identities: {len(unclassified)}")
    for row in unclassified[:10]:
        print("   ", row)
    print(f"orphan printings (not attached): {len(orphans)}")
    for row in orphans[:10]:
        print("   ", row)
    print(f"unresolved evolution links: {len(unresolved_evolution)} {unresolved_evolution[:8]}")

    if check_only:
        return 0

    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(catalogue, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    print(f"\nwrote {out_path} ({out_path.stat().st_size / 1024:.0f} KiB)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
