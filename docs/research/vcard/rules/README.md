# VCard rules corpus — provenance

This folder holds the rules snapshot the `TCGEngine.Games.VCard` module is pinned to. It exists
so a card's behaviour can always be traced back to a dated document instead of somebody's memory
of a YouTube video.

## Files

| File | What it is |
| --- | --- |
| `VCard-Game-Rules-2026-01-15.txt` | Text extraction of the official rules PDF, laid out as printed (`pdftotext -layout`). Section numbers are the document's own and are cited from the module. |

The PDF itself is **not** committed. It is a copyrighted GamerSupps document and the repository's
standing position is that rules *text* is data while the publisher's files and artwork are not.
The text extraction is enough to cite and to diff; the hash below proves which file it came from.

## Source

- URL: `https://cdn.gamersupps.gg/VCARD/files/VCard+Game+Rules.pdf`
- PDF title (metadata): `Post Set 3 VCard Game Rules`
- Stated effective date: **January 15th, 2026**
- Pages: 32
- SHA-256 of the fetched PDF: `1a815d755d0fd0942d5e9cc06221b5a20bb8d12ba23c233f19ded91443d442ba`
- Fetched: 2026-12-05

## What this snapshot covers, and what it does not

The document says **Post Set 3**, and that matches its content: it defines the seven elements
including `Divine` and `Chaos`, and sections 8.2.14 / 8.3.14 define the shared **Mana** resource
with `Generate` and `Invoke`. Both arrived with Divine Chaos (Set 3).

It does **not** mention Set 4 (Fractured Paradox) by name, and the string `Paradox` does not occur
in it. The Set 4 card bucket named `PARADOX` was checked against the card data and found to be a
*rarity*, not a new card kind: its level-10 rows repeat the `ULTRA_RARE` text verbatim and its
level-less rows repeat Mascot text verbatim. So the rulebook gap is currently a
*printing/rarity* gap, not a missing mechanic.

**Consequence for the module:** `RulesVersion` is `vcard-rules-2026-01-15`, named after the
document, not after the fetch date. If Set 4 later publishes a rules revision, that is a new
`RulesVersion` plus a new catalogue `dataVersion`, never a silent edit — replays pin the value
they were played on.

## Reproducing

```
curl -sSL -A "<browser UA>" "https://cdn.gamersupps.gg/VCARD/files/VCard+Game+Rules.pdf" -o rules.pdf
sha256sum rules.pdf        # must match the hash above
pdftotext -layout rules.pdf VCard-Game-Rules-2026-01-15.txt
```

A hash mismatch means the publisher replaced the file at the same URL. Re-read it before updating
this snapshot; do not silently accept the new text.

## Open questions for a human

Rules that the document states but that the card corpus cannot settle by itself are collected in
`docs/research/vcard/open-questions.md` (added when W1 reaches them). The engine never guesses one
of these; it refuses and records the refusal.
