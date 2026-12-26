# VCard rules — condensed extraction for the rules module

Source: `VCard-Game-Rules-2026-01-15.txt` (official PDF, "Post Set 3", effective 2026-01-15,
SHA-256 `1a815d755d0fd0942d5e9cc06221b5a20bb8d12ba23c233f19ded91443d442ba`).
Every line below cites the document's **own paragraph id**. Where a rule is quoted, the quote is
verbatim from that paragraph.

This file exists so `TCGEngine.Games.VCard` can cite `4.3.1.2` in a comment instead of citing a
YouTube video. It is *not* a replacement for the snapshot: when in doubt, the snapshot wins.

---

## 1. Objective and score

| Id | Rule |
| --- | --- |
| `2.1.0.1` | "The Objective of VCard is to reach **3 points** before your Opponent does." |
| `2.1.0.2` | Points are awarded when Combat is resolved (`7.0`). |
| `7.3.0.2` | "The Player that won combat is rewarded **1 Point**." |
| `7.4.3.1` | If neither player is at 3 points after the After-Combat effects, the next Round starts. |
| `7.4.3.2` | A player at 3 points is declared the winner and the game is over. |

**Configurable points (project decision, not a rule).** The document fixes 3. The module offers
named formats so the number can be chosen per lobby; the number lives in `VCardFormat`, and the
format name travels through `MatchConfig.Options["format"]` into `MatchReplay.Config`, so a replay
pins the number it was played with. The rulebook's 3 is the default format, not the only one.

## 2. Board layout

| Id | Rule |
| --- | --- |
| `3.1.0.2` | "Each board consists of **5 types of Spots**: Mascot, Active, Backstage, Deck, and Discard." |
| `3.1.1.1–3.1.1.3` | One Mascot Spot per player, space for exactly one Mascot. |
| `3.1.2.1–3.1.2.3` | One Active Spot per player, space for one VTuber. |
| `3.1.3.1–3.1.3.3` | **4 Backstage Spots** per player, space for one VTuber each. |
| `3.1.4.2` | Deck Spot holds that player's legal Deck face-down. |
| `3.1.5.3–3.1.5.5` | Discarded cards go on top of the Discard Spot; either discard pile may be counted at any time, order may not be rearranged. |
| `3.2.0.1` | Hands are hidden; a player may reveal voluntarily or when a card says so. |
| `3.2.0.3` | "There is **no hand size limit** during Player's turns." (The down-to-7 rule only exists after combat, `7.4.1.4`.) |
| `3.3.0.1–3.3.0.3` | **One shared World Spot**; the World there is the Active World. |

Board layout is **1 Active + 4 ordered Backstage + Deck + Discard + Mascot per player, one shared
World**. Backstage order is rules-relevant (`7.4.2.2` "left to right", `8.3.5.1–8.3.5.2` adjacency),
which is why it cannot share another game's bench or drop zone.

## 3. Card properties

| Id | Rule |
| --- | --- |
| `4.1.1.3a` | Every VTuber is PL8, PL9 or PL10; the level determines where and when it can be played. |
| `4.1.1.3b–4.1.1.3d` | Evolving = playing the **same VTuber at a higher level** onto one you control; PL8→PL9→PL10 only, never PL8→PL10. |
| `4.1.1.3e` | Attached cards, buffs/debuffs and status effects **remain** through an evolution. |
| `4.1.1.3f` | An effect can never target the previous evolution on the board. |
| `4.1.1.3g` | An evolved VTuber **retains the effect of its PL8** card. |
| `4.1.1.3h` | VTubers from **different sets may not evolve** into each other — same VTuber, matching set symbol. |
| `4.1.1.3i` | Different **editions** of the same set may evolve into each other. |
| `4.2.0.1–4.2.0.3` | PL is printed on the card and decides combat; there is **no upper or lower limit** to PL. |
| `4.3.0.2–4.3.0.3` | **7 elements**: Fire, Water, Grass, Platinum, Electric, Divine, Chaos. Neutral cards have no element. |
| `4.4.0.1` | "There are 4 Effect Types in VCard: **Passive, Lock, Snap, and Echo**." |
| `4.4.1.4`–`4.4.1.5` | Passive splits into *Conditional-Repeatable* and *Conditional-Ongoing*. |
| `4.4.2.1–4.4.2.7` | Lock: enters Unlocked, is rotated 90°, triggers when locked, unlocks in the After-Combat Phase, and a card without Lock can never be locked. |
| `4.4.3.1` | Snap triggers when the card is **played from hand onto the board**. |
| `4.4.4.1–4.4.4.2` | Echo triggers when played **and** at the end of the After-Combat Phase. |

## 4. Targeting and effect grammar (the part that decides how a reader must work)

| Id | Rule |
| --- | --- |
| `4.5.1.3` | "If an Effect has a condition, and there are **no valid targets** to that condition, the Effect **does not trigger or resolve**." |
| `4.5.1.4` | "If an Effect's condition **is met**, but has no valid targets, the effect **still resolves** but does not target anything." |
| `4.5.2.1` | Effects are separated by a **comma or a period**. |
| `4.5.2.2` | A **comma** means the effects happen together, and the part before the comma is a **condition** for the part after it. |
| `4.5.2.3` | A **period** separates independent effects, not conditional on one another. |
| `4.5.2.4` | Underlined words inside an effect are Keywords (`8.1.0`). |
| `1.1.0.1` | **Golden Rule:** "If a Card's Effect contradicts with a Rule, the Card's Effect takes [precedence]." |

`4.5.2.2` versus `4.5.2.3` is the single most important rule for the reader: punctuation carries
semantics, so a reader that normalises `,` and `.` away changes what a card does. The catalogue
stores `text` verbatim for exactly this reason.

## 5. Deck construction

| Id | Rule |
| --- | --- |
| `5.1.0.1` | "A Player's deck must consist of **exactly 50 cards**." |
| `5.1.0.2` | "A Deck must contain **at least one Power Level 8 VTuber**." |
| `5.1.1.1` | "A Deck may only contain up to **2 unique Elements**; this includes Mascots, VT's, and Worlds." |
| `5.1.1.2` | **Neutral cards do not count** towards the elemental limit. |
| `5.1.1.3` | Up to **3 copies** of each VT, Support, or World. |
| `5.1.1.4` | Up to **2 copies** of each Mascot. |
| `5.1.2.1–5.1.2.2` | A Promo is a **variant of an existing card** and may be substituted for it, counting towards the same copy limits. |

## 6. Game procedures

| Id | Rule |
| --- | --- |
| `6.1.1.2` | Players agree on a Starting Player (coin, dice, …). |
| `6.1.1.4a` | Starting hand size **7**. |
| `6.1.1.4b` | No PL8 in the opening hand → reveal, shuffle back, draw 7 again; repeat until a PL8 is held. |
| `6.1.1.4c` | A player holding a PL8 **may not choose** to mulligan anyway. |
| `6.1.1.5a` | Starting Player places 1 PL8 VT face-down on Active and up to 4 more on Backstage, face-down. |
| `6.1.1.6a–6.1.1.6c` | Reveal Phase at the start of each player's first turn: flip Active, then left-most Backstage, one at a time; each flipped VT triggers **as if drawn and played from hand**. |
| `6.1.1.6e` | A revealed VT may target a face-down opponent VT **only** if no further information is required (element-specific wording may not). |
| `6.2.0.1` | A turn has **4 phases**: Start of Turn, Draw, Main, Turn End. |
| `6.2.1.2` | Draw **1 card** at the start of the Draw Phase. |
| `6.2.2.2a` | Discard 3 to draw 2: allowed **only if no other Turn Action has been taken**, and it **ends the turn**. |
| `6.2.2.2b` | Up to **2 Support** cards from hand during the Main Phase. |
| `6.2.2.2c` | **Any number of Reinforcements** on any phase of the **opponent's** turn. |
| `6.2.2.2d` | Up to **1 Mascot** per Main Phase. |
| `6.2.2.2e` | **Any number of PL8 VTs** during the Main Phase. |
| `6.2.2.2f` | Up to **1 World** per Main Phase. |
| `6.2.2.2g` | May Lock cards to trigger Lock effects. |
| `6.2.2.2h` | May evolve any VTs, following `4.1.1.3`. |
| `6.2.2.2i` | A player is **not required** to take an action before passing. |
| `8.2.12.2` | "Each Round is composed of **6 Turns**." |

## 7. Combat

| Id | Rule |
| --- | --- |
| `7.1.0.1` | "After each player takes **6 turns**, both players move into Combat." |
| `7.1.0.2` | Combat is not a turn; no Turn Actions. |
| `7.2.0.1` | The player who went first calculates first. |
| `7.2.0.2` | PL total, in any order: **Evolutions, PL Counters, Status Effects, Mascot Pairing, Mascot Elemental PL bonus, Allies, Worlds**. |
| `7.3.0.1` | Higher Active PL wins combat. |
| `7.3.1.1–7.3.1.3` | Tie → both add Backstage PL, using the **fewest Backstage VTubers controlled by a player** as the count. |
| `7.3.1.7` | Backstage VTs that joined a tie **are not discarded** afterwards and keep their Allies. |
| `7.3.1.8a–7.3.1.8b` | Still tied → **Complete Tie**: no point, discard all Allies/Buffs/Status Effects from both Active VTs, skip `7.4.1.1`. |

## 8. After combat (ordered — the order is the rule)

| Id | Rule |
| --- | --- |
| `7.4.1.1` | Discard the Active VTuber and everything attached to it. |
| `7.4.1.2` | If a Backstage VTuber is controlled, **immediately** move one into the Active Spot. |
| `7.4.1.3` | Locked cards unlock. |
| `7.4.1.4` | Discard down to **7 cards** in hand. |
| `7.4.2.2` | After-Combat effects resolve in this order: **Buffs, Debuffs, Active World, Active Mascot, Active VTuber, Backstage left→right, then Echo effects**. |
| `7.4.2.3` | Allies trigger after the VTuber they are attached to, in attach order. |
| `7.4.3.1` | Next Round begins with the combat winner's Start of Turn Phase. |

## 9. Resources and edge rules

| Id | Rule |
| --- | --- |
| `8.2.10.1` | Empty deck + must interact with it → **every VT the player controls loses 1 PL**, then shuffle the discard pile into the deck and continue. |
| `8.2.14` / `8.3.14.1–8.3.14.3` | Mana is gained by **Generate** effects, spent on **Invoke** effects, and **unspent Mana is lost at the end of the turn**. |
| `8.2.6.1–8.2.6.4` | Buffs apply only to **your own** VTubers, may stack per keyword, are represented by tokens. |
| `8.2.7.1–8.2.7.4` | Status Effects apply only to an **opponent's** VTuber or board spot, are permanent unless removed, and **a second, different status cannot be applied** to a slot that has one. |
| `8.3.5.1–8.3.5.2` | Adjacent = directly next to each other; **only Backstage VTubers are adjacent**, the Active VTuber never is. |
| `1.1.0.4` | Only official VCard cards may be used. |
| `1.1.0.5` | Outside combat, if your Active Spot is empty and you control a Backstage VTuber, you **must** move one to Active immediately. |

---

## Open question 1 — Elemental advantage is a ring, but the card data is not

`4.3.1.1` says "Each Element has Elemental Advantage over another Element", and `4.3.1.2` grants
**+1 PL while the Active VTuber has Elemental Advantage**. That is an **element-level ring**:

Fire → Grass → Platinum → Electric → Water → Fire, and Divine → Chaos.

The card corpus, however, carries `strength` and `weakness` **per card**, and it disagrees with the
ring on **81 of the 972 identities** (measured):

| Set | follows the ring | deviates |
| --- | --- | --- |
| Rising Stars | 161 | 7 |
| Awakened Worlds | 159 | 0 |
| Divine Chaos | 115 | 47 |
| Fractured Paradox | 156 | 27 |

The pattern of the deviations is systematic, not random: in Divine Chaos and Fractured Paradox
every element's VTs are listed with `strength: Divine` (e.g. a Water VT strong against Divine), and
two Divine Worlds are listed strong against `Neutral`. In Rising Stars the deviations are six
**Mascots** (Water Mascots strong against Grass) and one VT with `strength: Platinum` and no
weakness at all.

**Decision for W1 (VD15):** the engine uses the **ring from `4.3.1.1`** for the +1 PL, because that
is the rule, and it stores the per-card fields as metadata. A Mascot's `strength` is not used at
all — Mascots do not fight (`4.1.2`), and the six deviating Mascots show the field is not
meaningful for that kind. The 81 deviations are not silently ignored: they are listed by the audit
and are **open question 1** for a human to check against a physical card or the publisher's FAQ
before W2 closes.

`weakness` is consistent with the ring for every card that has it (0 mismatches measured), which is
why the deviations are almost certainly a *strength* column issue rather than a different rule.

## Open question 2 — Set 4 has no rulebook

The snapshot says "Post Set 3". Set 4 (Fractured Paradox) cards exist in the catalogue, but no
Set-4 rules revision has been published at the same URL. Its `PARADOX` bucket turned out to be a
rarity (text-identical to `ULTRA_RARE` and `MASCOT`), so no missing *mechanic* is known — but that
was determined from data, not from a rulebook. Re-check before W3 declares full coverage.

## Open question 3 — Mascot pairing wording

`7.2.0.2` lists "Mascot Pairing" and "Mascot Elemental PL bonus" as separate addends, and `8.1.0`
defines a `Corrupt` token that "pairs" the opponent's Active Mascot with a VTuber. The exact
stacking (element match +1, identity match +1) is described on the learn-to-play page but the
paragraphs in the PDF should be re-read end-to-end in W2 before the PL calculation is implemented.
