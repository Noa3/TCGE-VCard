#!/usr/bin/env python3
# Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
# No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

"""Read every VCard rule card's printed label (Effect Type or Support subtype) from the publisher's card images.

Why this tool exists
--------------------
Rule 4.1.1.2d puts a VTuber's Effect Type "at the bottom-left of the art on a card", and 4.4.0.1 names four of
them: Passive, Lock, Snap and Echo. The card database the catalogue is generated from carries the effect *text*
but almost never its *type* - only 14 Supports write "Lock:" or "Passive:" into the text. Without the type,
"Draw 1 card." could trigger on play (Snap), when the card is locked (Lock), on play and after combat (Echo) or
under a printed condition (Passive), so a rules module cannot run a single effect without it.

What is printed where (measured with vision on samples of every kind and set, then on every card):
- VTuber: a gold plate at the lower left of the art window (x 81-166 on a card scaled to 588 px wide).
- Mascot: a gold plate right of the "MASCOT" plate (x 198-292).
- Support: no Effect Type plate. The subtype of 4.1.3.1 is printed right of the "SUPPORT" plate as white text on
  a coloured plate: green ALLY, blue BOOST, red REINFORCEMENT. Allies "may have the same types as VTubers"
  (4.1.3.5b) and write them into the text ("Lock:", "Passive:" - the 14 prefixes).
- World: only the "WORLD" plate; no label on any of the 42. Rule 4.1.4.4 makes a World's effect Passive unless
  the card says otherwise, so the module derives the type from the rule, not from this file.

Input:   src/TCGEngine.Games.VCard/Data/vcard-cards.json   (the generated catalogue; read only)
         tools/vcard/effect-type-errata.json                (human answers for cards the reader cannot read)
         tools/vcard/text-class-decisions.json              (reviewed rule/flavour class of every maybe-rule card)
Output:  src/TCGEngine.Games.VCard/Data/vcard-effect-types.json

Method
------
1. Pick one printing per card (`preferred_printings`): the main rarity bucket of the card's kind first (VT
   UNCOMMON, MASCOT, SUPPORT, WORLD), playable before unplayable, unlimited before first edition. Only the two
   publisher hosts are accepted (`ALLOWED_HOSTS`); a URL elsewhere is refused, never fetched.
2. Download into a content cache outside the repository (`--cache`, required): art is never committed.
3. Scale the image to 588 px wide (the publisher serves the same frame from 588x798 to 2464x3338).
4. VT / Mascot: find the gold plate (`find_plate`: gold pixels in a window, connected components, plate-sized
   box) and read it with tesseract (`--psm 7`, capital letters only) in up to six variants (normalised or
   original resolution x three thresholds); a label counts as read when two variants agree on one word of
   `LABELS` and no variant reads a different one. Further plate-sized gold boxes on the same row are read too
   (a second label would be recorded in printed order; none exists in the measured corpus).
5. Support: classify the subtype plate by its colour (`support_plate_colour`, median hue of the plate rows) and
   confirm it with tesseract on the plate's white lettering. A colour the OCR contradicts is a problem.
6. World: confirm the "WORLD" plate reads WORLD and record that no label is printed.
7. Apply the errata: every card the reader cannot read confidently is answered by a person who looked at the
   picture, with a reason per entry. An erratum for a card the reader reads confidently is reported as
   redundant (the run fails), so the ledger cannot silently overrule a good reading.
8. Cross-check: every text prefix ("Lock:" / "Passive:") must sit on an Ally.
9. Text class: a card the catalogue generator could only call `maybe-rule` (too few rule words for its structure) is
   decided by a person looking at the same picture - `rule` when its text is printed as an effect, `flavour` when it is
   flavour text - and the decision is copied into its entry as `textClass` (text-class-decisions.json). Every
   maybe-rule card must have one, and only maybe-rule cards may have one; the catalogue itself is never edited.

The output is deterministic (sorted by id, no timestamps, no absolute paths), names the catalogue `dataVersion`
it belongs to and carries a `contentHash` over its entries. Never hand-edit it: change the errata and regenerate.

Usage
-----
    python3 tools/vcard/extract_effect_types.py --cache <dir>            # read, write the data file
    python3 tools/vcard/extract_effect_types.py --cache <dir> --check    # regenerate in memory, diff, no write
    python3 tools/vcard/extract_effect_types.py --cache <dir> --report <file.json>   # per-card OCR details
"""

from __future__ import annotations

import argparse
import colorsys
import concurrent.futures
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.parse
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CATALOGUE = ROOT / "src" / "TCGEngine.Games.VCard" / "Data" / "vcard-cards.json"
OUT = ROOT / "src" / "TCGEngine.Games.VCard" / "Data" / "vcard-effect-types.json"
ERRATA = ROOT / "tools" / "vcard" / "effect-type-errata.json"
TEXT_CLASSES = ROOT / "tools" / "vcard" / "text-class-decisions.json"

# The two answers a text-class decision may give (text-class-decisions.json).
TEXT_CLASS_VALUES = ("rule", "flavour")

FORMAT_VERSION = "1"

# The publisher's two hosts. A URL anywhere else is refused rather than fetched (the same rule the client's
# VCardCardImageProvider applies): the catalogue only ever hands out these.
ALLOWED_HOSTS = ("cdn.gamersupps.gg", "gamersupps.s3.us-east-2.amazonaws.com")

# Rule 4.4.0.1: the four Effect Types (VT and Mascot plates). Closed on purpose - another word is a finding.
LABELS = ("Snap", "Lock", "Passive", "Echo")

# Rule 4.1.3.1: the three Support subtypes, keyed by the plate colour they are printed on.
SUBTYPES = ("Boost", "Ally", "Reinforcement")

# The main rarity bucket of each kind: its frame is the one the label positions were measured on.
MAIN_BUCKET = {"Vt": "UNCOMMON", "Mascot": "MASCOT", "Support": "SUPPORT", "World": "WORLD"}

NORMAL_WIDTH = 588

# Where the gold plate is searched for, on a card scaled to 588 px wide: (x0, y0, x1, y1). Measured: VT plates
# at x 81-167, y 545-584; Mascot plates at x 198-293, y 521-551 (all four sets).
PLATE_WINDOWS = {"Vt": (50, 500, 220, 610), "Mascot": (170, 490, 320, 580)}
# The same row, widened to the right, to notice a second label.
ROW_WINDOWS = {"Vt": (50, 500, 380, 610), "Mascot": (170, 490, 480, 580)}

TESSERACT = shutil.which("tesseract") or "/usr/sbin/tesseract"


def load_json(path: Path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def rule_cards(catalogue: dict) -> list[dict]:
    """Every card whose text is a rule or a probable rule, in id order."""
    return sorted(
        (card for card in catalogue["cards"] if card.get("textKind") in ("rule", "maybe-rule")),
        key=lambda card: card["id"],
    )


def preferred_printings(card: dict) -> list[dict]:
    """The card's printings with art, best first: main bucket, playable, unlimited."""
    printings = [p for p in card.get("printings", []) if p.get("art")]

    def rank(printing: dict):
        return (
            0 if printing.get("rarity") == MAIN_BUCKET.get(card["kind"]) else 1,
            0 if printing.get("playable") else 1,
            0 if printing.get("edition") == "unlimited" else 1,
            printing.get("art", ""),
        )

    return sorted(printings, key=rank)


def host_of(url: str) -> str | None:
    match = re.match(r"^https://([^/]+)/", url or "")
    return match.group(1) if match else None


def cache_path(cache: Path, url: str) -> Path:
    digest = hashlib.sha256(url.encode("utf-8")).hexdigest()[:32]
    suffix = Path(url.split("?")[0]).suffix.lower() or ".img"
    return cache / f"{digest}{suffix}"


def fetch(cache: Path, url: str) -> Path:
    """Downloads one image into the cache (once) and returns its path."""
    if host_of(url) not in ALLOWED_HOSTS:
        raise ValueError(f"refused host for {url!r}")
    path = cache_path(cache, url)
    if path.exists() and path.stat().st_size > 0:
        return path
    # Some file names are not ASCII (an accented name, a CJK character); the request line must be
    # percent-encoded, while the cache key stays the catalogue's own URL.
    parts = urllib.parse.urlsplit(url)
    quoted = urllib.parse.urlunsplit(
        (parts.scheme, parts.netloc, urllib.parse.quote(parts.path, safe="/%"), parts.query, parts.fragment))
    request = urllib.request.Request(quoted, headers={"User-Agent": "TCGEngine-vcard-effect-types/1"})
    with urllib.request.urlopen(request, timeout=90) as response:
        data = response.read()
    partial = path.with_suffix(path.suffix + ".part")
    partial.write_bytes(data)
    os.replace(partial, path)
    return path


# ------------------------------------------------------------------------------------------------ image reading

def _pil():
    from PIL import Image, ImageOps  # Pillow ships with the system Python here; imported late so --help works.

    return Image, ImageOps


def normalised(path: Path):
    Image, _ = _pil()
    with Image.open(path) as image:
        image = image.convert("RGB")
        width, height = image.size
        scaled = image.resize((NORMAL_WIDTH, round(height * NORMAL_WIDTH / width)), Image.Resampling.LANCZOS)
        original = image.copy()
    return scaled, original


def is_gold(pixel) -> bool:
    red, green, blue = pixel
    return red > 165 and green > 125 and blue < 175 and red - blue > 45 and red >= green >= blue - 5


def gold_boxes(image, window) -> list[tuple[int, tuple[int, int, int, int]]]:
    """Connected gold areas inside a window, largest first: (pixel count, box)."""
    x0, y0, x1, y1 = window
    region = image.crop(window)
    width, height = region.size
    pixels = region.load()
    mask = [[is_gold(pixels[x, y]) for x in range(width)] for y in range(height)]
    seen = [[False] * width for _ in range(height)]
    found = []
    for y in range(height):
        for x in range(width):
            if not mask[y][x] or seen[y][x]:
                continue
            stack = [(x, y)]
            seen[y][x] = True
            count, min_x, max_x, min_y, max_y = 0, x, x, y, y
            while stack:
                cx, cy = stack.pop()
                count += 1
                min_x, max_x, min_y, max_y = min(min_x, cx), max(max_x, cx), min(min_y, cy), max(max_y, cy)
                for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                    if 0 <= nx < width and 0 <= ny < height and mask[ny][nx] and not seen[ny][nx]:
                        seen[ny][nx] = True
                        stack.append((nx, ny))
            found.append((count, (min_x + x0, min_y + y0, max_x + x0 + 1, max_y + y0 + 1)))
    found.sort(key=lambda item: (-item[0], item[1]))
    return found


def plate_shaped(count: int, box) -> bool:
    width, height = box[2] - box[0], box[3] - box[1]
    return 70 <= width <= 105 and 18 <= height <= 34 and count >= 0.35 * width * height


def tesseract_line(image, work: Path, tag: str) -> str:
    target = work / f"{tag}.png"
    image.save(target)
    result = subprocess.run(
        [TESSERACT, str(target), "stdout", "--psm", "7", "-l", "eng",
         "-c", "tessedit_char_whitelist=ABCDEFGHIJKLMNOPQRSTUVWXYZ"],
        capture_output=True, text=True, check=False,
    )
    target.unlink(missing_ok=True)
    return " ".join(result.stdout.split())


def read_plate(source, box, scale: float, threshold: int, dark_text: bool, work: Path, tag: str,
               inset=(9, 4)) -> str:
    Image, ImageOps = _pil()
    x0, y0, x1, y1 = (round(value * scale) for value in box)
    dx, dy = round(inset[0] * scale), round(inset[1] * scale)
    crop = source.crop((x0 + dx, y0 + dy, x1 - dx, y1 - dy))
    factor = max(1, round(5 / max(scale, 1)))
    crop = crop.resize((crop.width * factor, crop.height * factor), Image.Resampling.LANCZOS)
    gray = ImageOps.grayscale(crop)
    if dark_text:
        binary = gray.point(lambda value: 0 if value < threshold else 255)
    else:
        binary = gray.point(lambda value: 0 if value > threshold else 255)
    return tesseract_line(ImageOps.expand(binary, border=25, fill=255), work, tag)


def read_gold_label(card: dict, path: Path, work: Path) -> dict:
    """VT and Mascot: locate the gold plate and read it until two variants agree."""
    scaled, original = normalised(path)
    scale = original.size[0] / NORMAL_WIDTH
    primary = next((box for count, box in gold_boxes(scaled, PLATE_WINDOWS[card["kind"]]) if plate_shaped(count, box)),
                   None)
    if primary is None:
        return {"labels": [], "confidence": "none", "raw": "", "reads": [], "box": None}

    def variants():
        for threshold in (120, 100, 145):
            yield ("original", original, scale, threshold)
            yield ("normalised", scaled, 1.0, threshold)

    def read(box, prefix):
        reads = []
        for index, (name, source, factor, threshold) in enumerate(variants()):
            text = read_plate(source, box, factor, threshold, True, work, f"{prefix}{index}")
            reads.append(f"{name}/{threshold}:{text}")
            exact = [word for word in text.split() if word.capitalize() in LABELS]
            words = [entry.split(":", 1)[1] for entry in reads]
            agreed = [label for label in LABELS if sum(1 for word in words if word == label.upper()) >= 2]
            if agreed:
                return agreed, reads
            if exact and len({w for w in words if w.capitalize() in LABELS}) > 1:
                return [], reads
        return [], reads

    labels, reads = read(primary, card["id"].replace(":", "_") + "-a")
    confidence = "agreed" if len(labels) == 1 else "none"
    raw = reads[-1].split(":", 1)[1] if reads else ""
    if labels:
        raw = labels[0].upper()

    # A second label would sit on the same row, further right.
    for count, box in gold_boxes(scaled, ROW_WINDOWS[card["kind"]]):
        if box == primary or not plate_shaped(count, box) or abs(box[1] - primary[1]) > 6 or box[0] <= primary[2]:
            continue
        extra, extra_reads = read(box, card["id"].replace(":", "_") + f"-b{box[0]}")
        reads.extend(f"second:{entry}" for entry in extra_reads)
        for label in extra:
            if label not in labels:
                labels.append(label)
                raw = f"{raw} / {label.upper()}"

    return {"labels": labels if confidence == "agreed" else [], "confidence": confidence, "raw": raw,
            "reads": reads, "box": list(primary)}


def support_plate_colour(scaled) -> tuple[str | None, int]:
    """The Support subtype plate's colour class: green Ally, blue Boost, red Reinforcement (median hue)."""
    pixels = scaled.load()
    height = scaled.size[1]
    hues = []
    for y in range(round(0.690 * height), round(0.750 * height)):
        samples = [pixels[x, y] for x in range(400, 481, 4)]
        red = sum(p[0] for p in samples) / len(samples)
        green = sum(p[1] for p in samples) / len(samples)
        blue = sum(p[2] for p in samples) / len(samples)
        hue, saturation, value = colorsys.rgb_to_hsv(red / 255, green / 255, blue / 255)
        if saturation > 0.30 and value > 0.30:
            hues.append(hue * 360)
    if len(hues) < 8:
        return None, len(hues)
    hues.sort()
    median = hues[len(hues) // 2]
    if median < 25 or median > 335:
        return "Reinforcement", round(median)
    if 85 < median < 165:
        return "Ally", round(median)
    if 180 < median < 250:
        return "Boost", round(median)
    return None, round(median)


def read_support(card: dict, path: Path, work: Path) -> dict:
    scaled, _ = normalised(path)
    colour, hue = support_plate_colour(scaled)
    height = scaled.size[1]
    box = (345, round(0.693 * height), 568, round(0.744 * height))
    reads = []
    confirmed = None
    for index, threshold in enumerate((215, 235, 190)):
        text = read_plate(scaled, box, 1.0, threshold, False, work, card["id"].replace(":", "_") + f"-s{index}",
                          inset=(0, 0))
        reads.append(f"normalised/{threshold}:{text}")
        for subtype in SUBTYPES:
            word = subtype.upper()
            # The long word loses letters at the plate's end more often than at its start.
            if any(token == word or (len(word) > 8 and token.startswith(word[:9])) for token in text.split()):
                confirmed = confirmed or subtype
        if confirmed:
            break
    if colour is None:
        return {"labels": [], "confidence": "none", "raw": " | ".join(reads), "reads": reads, "hue": hue}
    if confirmed is not None and confirmed != colour:
        return {"labels": [], "confidence": "conflict", "raw": " | ".join(reads), "reads": reads, "hue": hue}
    return {"labels": [colour], "confidence": "agreed" if confirmed else "colour", "raw": colour.upper(),
            "reads": reads, "hue": hue}


def read_world(card: dict, path: Path, work: Path) -> dict:
    """Worlds print no label (measured on all 42): confirm that no gold plate beside the WORLD plate reads one."""
    scaled, original = normalised(path)
    scale = original.size[0] / NORMAL_WIDTH
    height = scaled.size[1]
    window = (150, round(0.765 * height), 450, round(0.865 * height))
    reads = []
    labels = []
    for count, box in gold_boxes(scaled, window):
        if not plate_shaped(count, box):
            continue
        text = read_plate(original, box, scale, 120, True, work, card["id"].replace(":", "_") + f"-w{box[0]}")
        reads.append(f"gold box {list(box)}:{text}")
        labels.extend(label for label in LABELS if label.upper() in text.split() and label not in labels)
    return {"labels": labels, "confidence": "none-printed" if not labels else "unexpected-label",
            "raw": " | ".join(reads), "reads": reads}


def read_card(card: dict, path: Path, work: Path) -> dict:
    if card["kind"] in PLATE_WINDOWS:
        return read_gold_label(card, path, work)
    if card["kind"] == "Support":
        return read_support(card, path, work)
    return read_world(card, path, work)


# ------------------------------------------------------------------------------------------------ the document

def text_prefix_type(text: str | None) -> str | None:
    match = re.match(r"^\s*(Lock|Passive|Snap|Echo)\s*:", text or "")
    return match.group(1) if match else None


def build(cache: Path, report_path: Path | None, workers: int) -> tuple[dict, list[str]]:
    catalogue = load_json(CATALOGUE)
    errata = load_json(ERRATA) if ERRATA.exists() else {"entries": []}
    errata_by_id = {entry["id"]: entry for entry in errata.get("entries", [])}
    decisions = load_json(TEXT_CLASSES) if TEXT_CLASSES.exists() else {"decisions": []}
    decision_by_id = {entry["id"]: entry for entry in decisions.get("decisions", [])}
    cards = rule_cards(catalogue)
    problems: list[str] = []

    with concurrent.futures.ThreadPoolExecutor(16) as pool:
        downloads = {card["id"]: pool.submit(fetch, cache, preferred_printings(card)[0]["art"]) for card in cards}
        paths = {card_id: future.result() for card_id, future in downloads.items()}

    with tempfile.TemporaryDirectory(prefix="vcard-labels-") as tmp:
        work = Path(tmp)
        with concurrent.futures.ThreadPoolExecutor(workers) as pool:
            jobs = {card["id"]: pool.submit(read_card, card, paths[card["id"]], work) for card in cards}
            details = {card_id: jobs[card_id].result() for card_id in sorted(jobs)}

    entries = []
    used_errata = set()
    for card in cards:
        detail = details[card["id"]]
        printing = preferred_printings(card)[0]
        erratum = errata_by_id.get(card["id"])
        prefix = text_prefix_type(card.get("text"))
        read_ok = detail["confidence"] in ("agreed", "colour", "none-printed")
        if erratum is not None:
            used_errata.add(card["id"])
            if read_ok and list(erratum["labels"]) == detail["labels"]:
                problems.append(f"{card['id']}: erratum is redundant, the reader reads {detail['labels']}.")
            if read_ok and list(erratum["labels"]) != detail["labels"]:
                problems.append(f"{card['id']}: erratum {erratum['labels']} overrules a confident read "
                                f"{detail['labels']}; check the picture again.")
            labels = list(erratum["labels"])
            method = "errata"
        elif read_ok:
            labels = detail["labels"]
            method = {"agreed": "ocr", "colour": "plate-colour", "none-printed": "none-printed"}[detail["confidence"]]
            if card["kind"] == "Support" and detail["confidence"] == "agreed":
                method = "plate-colour+ocr"
        else:
            labels = []
            method = "unread"
            problems.append(
                f"{card['id']} ({card['kind']}, {card['name']}): label not read confidently "
                f"({detail['confidence']}, ocr '{detail['raw']}'); add an erratum.")
        vocabulary = SUBTYPES if card["kind"] == "Support" else LABELS
        for label in labels:
            if label not in vocabulary:
                problems.append(f"{card['id']}: '{label}' is not a {card['kind']} label.")
        if prefix is not None and labels != ["Ally"]:
            problems.append(f"{card['id']}: text prefix '{prefix}:' on a card whose label is {labels}; "
                            "rule 4.1.3.5b gives VT effect types to Allies only.")
        entry = {
            "id": card["id"],
            "kind": card["kind"],
            "labels": labels,
            "method": method,
            "ocr": detail["raw"],
            "textPrefix": prefix,
            "printing": {"edition": printing["edition"], "rarity": printing["rarity"], "art": printing["art"]},
        }
        decision = decision_by_id.get(card["id"])
        if card.get("textKind") == "maybe-rule":
            if decision is None:
                problems.append(f"{card['id']} ({card['name']}): maybe-rule text without a reviewed decision; "
                                "add one to text-class-decisions.json.")
            elif decision.get("textClass") not in TEXT_CLASS_VALUES:
                problems.append(f"{card['id']}: text class {decision.get('textClass')!r} is not one of {TEXT_CLASS_VALUES}.")
            else:
                entry["textClass"] = decision["textClass"]
        elif decision is not None:
            problems.append(f"{card['id']}: a text-class decision names a card whose text is "
                            f"'{card.get('textKind')}', not maybe-rule.")
        entries.append(entry)

    for card_id in sorted(set(errata_by_id) - used_errata):
        problems.append(f"{card_id}: erratum names a card without rule text.")
    for card_id in sorted(set(decision_by_id) - {card["id"] for card in cards}):
        problems.append(f"{card_id}: text-class decision names a card without rule or maybe-rule text.")

    body = json.dumps(entries, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
    document = {
        "formatVersion": FORMAT_VERSION,
        "catalogueDataVersion": catalogue["dataVersion"],
        "contentHash": "vcard-fx-" + hashlib.sha256(body.encode("utf-8")).hexdigest()[:12],
        "generator": "tools/vcard/extract_effect_types.py",
        "labels": {"Vt": list(LABELS), "Mascot": list(LABELS), "Support": list(SUBTYPES), "World": []},
        "counts": counts(entries),
        "cards": entries,
    }
    if report_path is not None:
        report_path.write_text(json.dumps(details, ensure_ascii=False, indent=1, sort_keys=True), encoding="utf-8")
    return document, problems


def counts(entries: list[dict]) -> dict:
    def tally(values) -> dict:
        result: dict[str, int] = {}
        for value in values:
            result[value] = result.get(value, 0) + 1
        return dict(sorted(result.items()))

    def key(entry: dict) -> str:
        return "+".join(entry["labels"]) if entry["labels"] else "none"

    return {
        "cards": len(entries),
        "byLabel": tally(key(entry) for entry in entries),
        "byKind": {kind: tally(key(entry) for entry in entries if entry["kind"] == kind)
                   for kind in sorted({entry["kind"] for entry in entries})},
        "byMethod": tally(entry["method"] for entry in entries),
        "textPrefixes": tally(f"{entry['textPrefix']} on {key(entry)}" for entry in entries if entry["textPrefix"]),
        "textClassDecisions": tally(entry["textClass"] for entry in entries if "textClass" in entry),
    }


def render(document: dict) -> str:
    return json.dumps(document, ensure_ascii=False, indent=1) + "\n"


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="Read VCard effect-type labels from the publisher's card images.")
    parser.add_argument("--cache", required=True, type=Path, help="image cache directory (outside the repo)")
    parser.add_argument("--check", action="store_true", help="regenerate in memory and diff against the file")
    parser.add_argument("--report", type=Path, help="write per-card OCR details to this JSON file")
    parser.add_argument("--workers", type=int, default=min(24, os.cpu_count() or 4))
    args = parser.parse_args(argv)

    cache = args.cache.resolve()
    if cache == ROOT.resolve() or ROOT.resolve() in cache.parents:
        print("The image cache must live outside the repository: art is never committed.", file=sys.stderr)
        return 2
    cache.mkdir(parents=True, exist_ok=True)

    document, problems = build(cache, args.report, args.workers)
    for problem in problems:
        print("PROBLEM", problem, file=sys.stderr)
    text = render(document)
    print(json.dumps(document["counts"], sort_keys=True))
    if args.check:
        current = OUT.read_text(encoding="utf-8") if OUT.exists() else ""
        if current != text:
            print("vcard-effect-types.json differs from a fresh generation.", file=sys.stderr)
            return 1
        print("vcard-effect-types.json matches a fresh generation.")
        return 1 if problems else 0
    if problems:
        print(f"{len(problems)} problem(s); the data file is not written.", file=sys.stderr)
        return 1
    with open(OUT, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)
    print(f"wrote {OUT.relative_to(ROOT)} ({document['contentHash']})")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
