# VCard rules conformance audit (round 4, engineer "rules")

> **State:** this audit was written by the rules engineer of round 4 against rules version 11 (2026-12-08); the rows
> G12, G14, G17 and G18 were brought up to date after the round-4 card run (281 of 549 cards, responses, Cancel,
> Immediate). Code: `src/TCGEngine.Games.VCard/`. Card-text coverage (which printed sentences run) is not this
> file's subject: `VCardEffectCoverageTests` writes it (`VCARD_COVERAGE_DIR`).

Rulebook: `docs/research/vcard/rules/VCard-Game-Rules-2026-01-15.txt` (effective 2026-01-15).
Code audited: workspace `ws/rules` at tag `baseline` (engine revision of that day), module `src/TCGEngine.Games.VCard`, rules version 9.
Status words: **implemented** (code + test), **gap** (a player meets a missing or wrong rule), **reader** (printed-card
vocabulary: the effect reader's job, owned by the cards engineer - listed so the row is not silently missing),
**n/a** (does not apply to a digital two-player game, with the reason).

This file was written in two passes: the audit before any code (column "Baseline", rules version 9), and
the status after this round's work (column "Now", rules versions 10 and 11), from the code and the test runs in REPORT.md.

## Gap list, in the order a player meets them (baseline and now)

| # | Paragraph | What a player sees today | Size / where | Now (rules 11) |
| --- | --- | --- | --- | --- |
| G1 | 6.1.1.2 Starting Player | Seat 0 always starts (`state.Players.First()`), the host of a room always goes first | `VCardRules.Setup` | **implemented** (rules 10): coin flip from the match RNG, or the room option `vcard-starting-player` (agreed seat); logged - `VCardSetupTests.TheStartingPlayerIsACoinFlip...`, `AnAgreedStartingPlayerGoesFirst...` |
| G2 | 6.1.1.4b redraw | A seven-card hand without a PL8 VTuber is kept; the first turns cannot put a body in the Active Spot | `Setup`; format flag `MulliganUntilPowerLevel8` exists and is read nowhere | **implemented**: redraw until a PL8 is in hand (guarded: no PL8 in the deck keeps the hand, 500-redraw cap); room option `opening-hand-assist` deals one PL8 instead - `VCardSetupTests.AnOpeningHandWithoutAPowerLevel8...`, `TheOpeningHandAssist...`, `ADeckWithoutAnyPowerLevel8Vtuber...` (x2), `ALibrarySmallerThanTheOpeningHand...` (x2) |
| G3 | 6.1.1.5a/b Board Setup | No setup at all: the board starts empty and the first VTuber is played face up in the Main Phase | `Setup` | **implemented**: Setup phase `Setup`, a question per player (Active: exactly 1; Backstage: 0..n), Starting Player first; a player without a PL8 places nothing and the match goes on - `VCardSetupTests.TheBoardSetupAsksTheStartingPlayerFirst...` |
| G4 | 6.1.1.6a-e Reveal Phase, face-down VTubers | Nothing is ever face down; no Reveal Phase; 6.1.1.6e (targeting face-down VTubers) cannot arise | `Setup`, `CanSeeCard` says "a Reveal-Phase concept this module does not implement yet" | **implemented**: phase `Reveal` opens each player's first turn; Active then Backstage left to right, each played "as if played"; face-down contract in `CanSeeCard` + keyword `vcard:face-down`; 6.1.1.6e via `HidesFrom` - `VCardSetupTests.TheRevealPhaseFlips...`, `VCardHiddenInformationTests.ABoardSetupVtuberIsFaceDown...` |
| G5 | 8.1 Erupt in setup | Erupts of the opening hand fire at the end of setup (an approximation) instead of at the end of the owner's Reveal Phase | `Setup` (end) | **implemented**: opening-hand cards are tagged; their Erupt triggers at the end of the owner's Reveal Phase - `VCardSetupTests.AnEruptDrawnInTheSetupWaits...` |
| G6 | 1.1.0.5 empty Active Spot outside combat | An effect that discards or returns the Active VTuber leaves the Active Spot empty until after combat; a round can be fought with an empty Active Spot while a Backstage VTuber waits | only 7.4.1.2 moves up (`AfterCombatStep "ac-move-up"`) | **implemented**: after every action an empty Active Spot is refilled from the Backstage (a question when there are several) - `VCardTimingTests.AnActiveSpotEmptiedOutsideOfCombat...` |
| G7 | 6.2.2.2a discard three, draw two | The turn action is not offered | `GetLegalActions` | **implemented**: `TakeSpecialAction` `vcard:discard-three-draw-two`, offered as "Discard three cards and draw two"; begins the Turn End - `VCardTimingTests.DiscardingThreeToDrawTwo...`, `DiscardingThreeIsRefused...` |
| G8 | 4.1.4.2 / 6.2.2.2f one World per turn | A second (and third) World in one turn is accepted | `Validate` has no World limit | **implemented** - `VCardTimingTests.OnlyOneWorldMayBePlayedPerTurn` |
| G9 | 4.1.1.6b PL9 to PL10 draws two | Evolving into PL10 draws nothing (only PL8 to PL9 draws, 4.1.1.5b) | `PlayFromHand` evolution branch | **implemented** - `VCardTimingTests.EvolvingIntoAPowerLevel10VtuberDrawsTwoCards` |
| G10 | 4.6.6.2 When before the evolution | "When you evolve a VT ..." Passives resolve after the evolution's draw; the rulebook's own example (4.6.6.2) resolves the Burn first, then draws | `PlayFromHand` + `QueueEvolveTriggers` (Effects) | **implemented**: "When" evolve abilities resolve before the evolution's draw, the others after - `VCardTimingTests.AWhenEvolveEffectResolvesBeforeTheEvolutionsDraw` |
| G11 | 6.2.2.2h evolve any VTuber you control | Only the Active VTuber can be evolved; a Backstage PL8 cannot | `Validate` / `PlayFromHand` | **implemented** (rules 11): an offer per lower form the player controls, Active or Backstage (`Targets`), the evolution stays in its spot - `VCardBoardTests.ABackstageVtuberEvolvesInItsOwnSpot...`, `AnEvolutionIsOfferedOncePerLowerForm...` |
| G12 | 4.6.1-4.6.5 Queue, Priority, Snap and Reinforcement speed; 4.1.3.3, 4.1.3.6, 6.2.2.2c | The opponent never gets priority; Reinforcements (17 cards) are refused as a kind and play as blank Supports on their owner's own turn | reader refusal `reinforcement-speed`; `HasPriority` = active player; `Validate` refuses every non-active action | **implemented**: every Turn Action begins a Queue (`VCardRules.Timing.cs`), and since the round-4 card run an event inside a resolving effect opens a window too (4.6.3.1 "or Effect being triggered"); the opponent gains priority only when they hold a Reinforcement whose condition is met, else they pass at once; responses resolve LIFO. 16 of 17 Reinforcements run; Butcher's Blade stays refused ("that VT" after an Ally is Locked, open question) - `VCardTimingTests`, `VCardReinforcementTests`, `VCardEffectWindowTests` |
| G13 | 8.3.5 / 7.4.2.2 adjacency note | Adjacency is implemented for effects (`AdjacentVts`, Chain, "adjacent VT") but `FreeBackstageSlot`'s remark says "adjacency (8.3.5.1) is not implemented" | stale comment, `VCardRules.cs` ~874 | **done**: the stale remark in `FreeBackstageSlot` now says adjacency is read from the slot order by the effects |
| G14 | 4.1.3.5a Allies on any VTuber you control | Supports attach to the Active VTuber only; attachments belong to the spot, so a swap (8.2.2) leaves an Ally with whichever VTuber moves into the Active Spot | `Validate`, `PlayFromHand`, `AttachedZone` (slot 0 only) | **implemented** (rules 11): an offer per VTuber an Ally may attach to; attachments of Backstage Spot k in `AttachedSupport` slot 1+k with `AttachedTo`; they follow their VTuber and are discarded when it leaves the board (`FollowHost`); the stage lays them under their Backstage VTuber - `VCardBoardTests`, client `VCardStageTests.AnAllyUnderABackstageVTuberTucksUnderItsHostOnTheStage`. An Ally's PL bonus on a Backstage VTuber counts in a tie's Backstage total (7.3.1.3; `VCardEffectFinal9Tests.AnAllysBonusOnABackstageVtCountsInItsTiePowerLevel`) |
| G15 | 4.1.1.3 evolution stack, 8.2.11.2, 8.1 Revive | The lower forms go to the discard pile at once when a VTuber evolves, instead of staying under it until it leaves the board; discard-pile counts (Ash, "for each ... in your discard pile") see them a round early | `PlayFromHand` evolution branch | **implemented** (rules 11): the lower forms lie under the VTuber in `OutsideTheGame` slot of its spot (out of play, not in the discard pile) and go to the discard pile when it leaves the board, without a second discard trigger - `VCardBoardTests.ABackstageVtuberEvolves...`, `VCardCombatTests.EvolutionPutsTheHigherFormInPlayAndDrawsACard` |
| G16 | 3.1.3 / 4.1.1.4a / 6.1.1.5a spot choice | A PL8 goes to the Active Spot when free, otherwise to the left-most free Backstage Spot; the player cannot choose a Backstage Spot (matters for Chain, Calamity, adjacency texts) | `FreeBackstageSlot` | **implemented** (rules 11): plays - an offer per free Backstage Spot (`ChosenModes` `vcard:backstage:<slot>`); Board Setup - one VTuber, then its spot (`backstage:<slot>`, side list) - `VCardBoardTests.APowerLevel8VtuberGoesOntoTheBackstageSpotItsPlayerChooses`, `VCardSetupTests.TheBoardSetupAsksTheStartingPlayerFirst...` |
| G17 | 8.3.4 Cancel | No cancel mechanic; the three cancelling cards (Reaper, Pool Party Droid, Cash Withdraw) are refused | reader + queue | **implemented** (round-4 card run): a `Cancelled` flag on the Queue item, honoured when it resolves; a cancelled card still counts as played, a cancelled Lock unlocks the card - Reaper, Pool Party Droid, Cash Withdraw in `VCardReinforcementTests` |
| G18 | 4.6.1 Immediate speed | No Immediate effects; the only two cards that print "immediately" (Shift D, Doppelganger) are Reinforcements that copy another effect | reader | **implemented** (round-4 card run): an Immediate copy resolves before the effect it interrupts (Shift D on a Snap or Echo, Doppelganger as a copy tag) - `VCardReinforcementTests`, `VCardEffectWindowTests` |

Stale class doc: the remarks at the top of `VCardRules.cs` still list "the replacement of an Active Mascot by a new one
(4.1.2.3; a second Mascot is refused instead)" as missing; it is implemented since rules version 9
(`ASecondMascotReplacesTheActiveOneAndOnlyOneMascotMayBePlayedPerTurn`).

## Paragraph table

Test names are xUnit methods in `tests/TCGEngine.Tests/VCard/` unless a path is given. "Effects" = `VCardRules.Effects.cs`.

### 1 Introduction

| Paragraph | Baseline | Now (rules 11) | Code | Test |
| --- | --- | --- | --- | --- |
| 1.1.0.1 card text over rules | reader: a read card's program runs; a refused card plays as a blank body | unchanged | Effects `Advance` | `VCardEffectCoverageTests` |
| 1.1.0.2 "can't" over "can" | reader: no admitted card prints a prohibition that meets a permission | unchanged | - | - |
| 1.1.0.3 unmet condition, no trigger | implemented | unchanged | Effects `ChooseCards`, `DiscardFromHand` ("Discard 2 ..." with one card) | `ADiscardFromHandAsksWhichCardAndCoinPileGivesACoinEitherWay`, `ASentenceWithoutATargetDoesNothing...` |
| 1.1.0.4 official cards only | implemented | unchanged | catalogue + `VCardDeckValidator` (playable printings) | `ADeckOfAnUnplayablePrintingIsRefused` |
| 1.1.0.5 empty Active Spot outside combat | **gap G6** | **implemented** (G6) | `SettleActiveSpots` (Setup.cs), called after every action | `VCardTimingTests.AnActiveSpotEmptiedOutsideOfCombatIsRefilledFromTheBackstageAtOnce` |

### 2 How to win

| 2.1.0.1 three points | implemented (format-bound: Quick 1, Standard 3, Marathon 5) | unchanged | `VCardScoreSystem`, `GetOutcome` | `TwoPointsDoNotEndTheMatchAndThreeDo`, `TheQuickFormatWinsAtOnePoint...` |
| --- | --- | --- | --- | --- |
| 2.1.0.2 points when combat resolves | implemented | unchanged | `ResolveCombat`/`AwardPoint` | `AHigherPowerLevelWinsTheCombatAndScoresExactlyOnePoint` |

### 3 Game layout

| Paragraph | Baseline | Now (rules 11) | Code | Test |
| --- | --- | --- | --- | --- |
| 3.1.0.1-5 spots, empty spot, one board each | implemented | unchanged | `Setup` zones | `VCardZoneTests` |
| 3.1.1.1-3 Mascot Spot | implemented | unchanged | `MascotSpot`, `PlayFromHand` | `ASecondMascotReplacesTheActiveOne...` |
| 3.1.2.1-3 Active Spot | implemented | unchanged | `ActiveSpot` | `VtubersFillTheActiveSpotAndThenTheBackstageSpotsLeftToRight` |
| 3.1.3.1-3 four Backstage Spots | implemented; spot choice see G16 | unchanged; the spot is chosen since rules 11 (G16) | `BackstageSlot`, `FreeBackstageSlot` | `ASixthVtuberIsRefused...` |
| 3.1.4.1-2 Deck Spot, face down | implemented (library hidden from everyone) | unchanged | `CanSeeCard` | `AViewNamesItsOwnHandButNotTheOpponentsHandOrAnyDeck` |
| 3.1.5.1-4 Discard Spot, on top | implemented (`MoveCard` inserts at the top) | unchanged | Core `PlaceMovedCard` | (indirect) `AnEmptyLibraryReducesEveryVtuber...` |
| 3.1.5.5 count, no rearranging | n/a: the pile is public and nothing offers a reorder | unchanged | - | - |
| 3.2.0.1 hands hidden | implemented | unchanged; face-down board VTubers hidden from the opponent (6.1.1.5a) | `CanSeeCard` | `VCardHiddenInformationTests.ABoardSetupVtuberIsFaceDown...` |
| 3.2.0.1 voluntary reveal | n/a: a voluntary reveal has no rules consequence; the client offers none | unchanged | - | - |
| 3.2.0.2 play at the right time | implemented | unchanged | `Validate` | `VCardMatchTests` |
| 3.2.0.3 no hand limit in a turn | implemented (only 7.4.1.4 after combat) | unchanged | `ac-hand-limit` | `VCardAfterCombatTests` |
| 3.3.0.1-3 one shared World Spot | implemented | unchanged | `WorldSpot` | `TheWorldZoneIsSharedAndThePlayerZonesAreNot` |

### 4 Properties of cards

| Paragraph | Baseline | Now (rules 11) | Code | Test |
| --- | --- | --- | --- | --- |
| 4.1.0.1-3 types, subtypes, edition | implemented (edition = printing attribute) | unchanged | catalogue, `VCardEffectTypes` | `VCardCatalogTests`, `VCardEffectTypesTests` |
| 4.1.1.1-2 VTuber properties | implemented (catalogue fields) | unchanged | `VCardCard` | `VCardCatalogTests` |
| 4.1.1.3a-d evolution steps | implemented (catalogue link) | unchanged | `Validate` | `EvolutionPutsTheHigherFormInPlayAndDrawsACard`, `EvolutionLinksStayInsideTheirSetAndGoUpward` |
| 4.1.1.3e attachments and tokens stay | implemented (Active) | unchanged | `PlayFromHand` | `BloomTriggersWhenTheVtWithBloomEvolves...` |
| 4.1.1.3f no targeting a previous evolution | implemented by construction (the lower form leaves the board; see G15) | unchanged | - | - |
| 4.1.1.3g evolved VT keeps the PL8 effect | implemented | unchanged | Effects `ProgramIdOf` | `BloomTriggers...` |
| 4.1.1.3h-i same set, any edition | implemented (identity link) | unchanged | catalogue | `AnEvolutionAcrossSetsIsRefused` |
| 4.1.1.3 evolution stack under the VT | **gap G15** | **implemented** (rules 11): the lower forms lie under the VTuber in `OutsideTheGame` slot of its spot (out of play, not in the discard pile) and go to the discard pile when it leaves the board, without a second discard trigger - `VCardBoardTests.ABackstageVtuberEvolves...`, `VCardCombatTests.EvolutionPutsTheHigherFormInPlayAndDrawsACard` | `PlayFromHand` | - |
| 4.1.1.4a-c PL8 onto an empty spot, no limit | implemented (spot choice G16) | **implemented**: any empty Backstage Spot (G16, rules 11) | `PlayOffers` (Board.cs) | `VCardBoardTests.APowerLevel8VtuberGoesOntoTheBackstageSpot...` |
| 4.1.1.5a-d PL9, draw one | implemented (Active only, G11) | **implemented**; the draw resolves after the evolution's When effects (4.6.6.2) | `QueueEvolutionDraw` (Setup.cs) | `VCardTimingTests.AWhenEvolveEffectResolvesBeforeTheEvolutionsDraw` |
| 4.1.1.6a-d PL10, draw two | **gap G9** (no draw) | **implemented** (G9) | `QueueEvolutionDraw` | `VCardTimingTests.EvolvingIntoAPowerLevel10VtuberDrawsTwoCards` |
| 4.1.2.1-2 Mascots in the Main Phase | implemented | unchanged | `Validate` | `ASecondMascotReplaces...` |
| 4.1.2.3-4 replacement, one per turn | implemented (rules 9) | unchanged | `PlayFromHand`, `Validate` | `ASecondMascotReplacesTheActiveOneAndOnlyOneMascotMayBePlayedPerTurn` |
| 4.1.2.5 element bonus | implemented | unchanged | `MascotElementBonus` | `AMascotOfTheSameElementAddsExactlyOnePowerLevel` |
| 4.1.2.6a-d Paired | implemented (personality + set) | unchanged | `VCardPairing` | `APairedMascotOfTheSameElementContributesBothBonuses`, `ABackstageVTuberShowsThePairing...` |
| 4.1.3.1 three subtypes | implemented (label file) | unchanged | `VCardEffectTypes` | `TheCountsPerLabelAndKindAreTheMeasuredOnes` |
| 4.1.3.2 two Supports per turn | implemented | unchanged | `Validate` | `AThirdSupportInOneMainPhaseIsRefusedByRuleSixTwoTwoTwoB` |
| 4.1.3.3 opponent's Reinforcements unlimited | **gap G12** | **implemented**: a response does not count toward the Support limit | `PlayResponse` (Timing.cs) | `VCardTimingTests.APlayTheOpponentCanAnswerWaitsOnTheQueue...` (SupportsPlayed stays 0) |
| 4.1.3.4a-d Boosts | implemented (Snap speed see G12) | **implemented**; a Boost's effect waits on the Queue while the opponent may respond | `BeginQueue` | `VCardTimingTests.APlayTheOpponentCanAnswer...` |
| 4.1.3.5a-c Allies | partial: Active VTuber only (**gap G14**) | **implemented** (rules 11): an offer per VTuber an Ally may attach to; attachments of Backstage Spot k in `AttachedSupport` slot 1+k with `AttachedTo`; they follow their VTuber (swap, move-up) and are discarded when it leaves the board (`FollowHost`) - `VCardBoardTests.AnAllyAttachesToABackstageVtuber...`, `TwoSwappedVtubersKeepTheirOwnAllies`. An Ally's PL bonus on a Backstage VTuber counts in a tie's Backstage total (7.3.1.3; `VCardEffectFinal9Tests.AnAllysBonusOnABackstageVtCountsInItsTiePowerLevel`); the stage lays out slot 0 only | `Validate`, `PlayFromHand` | `AnAllysPrintedBonusIsTheAlliesTerm` |
| 4.1.3.5d Allies at Snap speed | **gap G12** | **implemented** (every play begins a Queue) | `BeginQueue` | `VCardTimingTests.APlayNobodyCanAnswerResolvesAtOnce...` |
| 4.1.3.6a-d Reinforcements | **gap G12** (refused as a kind) | **implemented** for the 4 Reinforcements whose head and body are read (Pyro Baddie, Midnight Snack, Bust Down, Butcher's Blade); 13 refused by sentence (cards engineer); played only in response, discarded after resolving | `VCardReinforcementHead`, `PlayResponse`, reader hook | `VCardTimingTests.APlayTheOpponentCanAnswer...`, `AnAfterReinforcement...`, `VCardEffectEngineTests.ABoostThatRunsIsDiscarded...` |
| 4.1.4.1, 4.1.4.3-4 Worlds | implemented | unchanged | `PlayFromHand`, `WorldBonus` | `EffectTypesFollowTheLabel...ForWorlds` |
| 4.1.4.2 one World per turn | **gap G8** | **implemented** (G8) | `Validate` | `VCardTimingTests.OnlyOneWorldMayBePlayedPerTurn` |
| 4.2.0.1-3 Power Levels, no limit | implemented (rules 9 removed the floor) | unchanged | `EffectiveLevel` | `TheBreakdownNamesEveryTermOfRuleSevenTwoZeroTwo` |
| 4.3.0.1-3 Elements, Neutral | implemented | unchanged | catalogue, validator | `ANeutralWorldDoesNotSpendTheElementLimit...` |
| 4.3.1.1-2 Elemental Advantage | implemented (ring VD15) | unchanged | `ElementalAdvantage` | `VCardPowerLevelTests` |
| 4.4.0.1 four effect types | implemented (printed label file) | unchanged | `VCardEffectTypes` | `EffectTypesFollowTheLabelForVtubersAndMascots...` |
| 4.4.1.1-5 Passive (repeatable / ongoing) | implemented for the heads the reader reads (`passive-trigger` 44, `static-effect` 34 refused) | unchanged | reader `ReadPassive`, Effects `StaticBonus` | `AConditionalOngoingPassiveCountsWhileItsKeywordHolds...`, `APassiveWatchesTheOpponentsPlaysOfItsSubtypeOnly` |
| 4.4.2.1-7 Lock | implemented | unchanged | Effects `LockOffers`, `ExecuteLock`, `ac-unlock` | `LockIsATurnActionThatRotatesTheCardRunsItsEffectAndCannotRepeat` |
| 4.4.3.1 Snap | implemented | unchanged | `OnCardPlayed` | `SnapMovesTheOpponentsMascotIntoTheirDeck...` |
| 4.4.4.1-2 Echo | implemented | unchanged | reader `EchoOf`, `ac-effects` | `EchoTriggersOnPlayAndAgainAtTheEndOfTheAfterCombatPhase` |
| 4.5.0.1-4 effects, keywords | reader | unchanged | reader | `VCardEffectCoverageTests` |
| 4.5.1.1-5 targeting | implemented | unchanged | Effects `Candidates`, `ChooseCards` | `ATargetQuestionIsAskedWhenThereIsAChoiceAndTheAnswerDecides` |
| 4.5.2.1-7 grammar (comma, period, may, you) | implemented in the reader/engine | unchanged | reader, Effects `Advance` (Stop) | `ASentenceWithoutATargetDoesNothing...`, `MayAsksYesOrNoAndOnlyWhenItsConditionHolds` |
| 4.5.3.1-4 flavour text | implemented (PL9/PL10 prose is not parsed) | unchanged | catalogue `textKind` | `OnlyRuleTextIsMarkedAsRuleAndItIsAlwaysPresent` |
| 4.6.0.1 timing | **gap G12** | **implemented** (G12) | `VCardRules.Timing.cs` | `VCardTimingTests` |
| 4.6.1.1-3 Immediate speed | gap G18 (no admitted card prints it) | gap G18 (open): both Immediate cards copy another effect (Shift D, Doppelganger), which the reader does not read; an Immediate effect would be pushed on top of the Queue and resolved before the item it interrupts (4.6.1.1-2) | - | - |
| 4.6.2.1-2 Snap speed, opponent gains priority | **gap G12** | **implemented**; priority goes to the opponent only when they hold a response whose condition is met (otherwise an automatic pass, 4.6.4.6) | `BeginQueue`, `GivePriority` | `VCardTimingTests.APlayTheOpponentCanAnswer...`, `APlayNobodyCanAnswer...` |
| 4.6.3.1-3 Reinforcement speed | **gap G12** | **implemented** | `Validate` refuses outside a window; `WindowOffers` | `VCardTimingTests.APlayTheOpponentCanAnswer...`, `VCardEffectEngineTests.ABoostThatRunsIsDiscarded...` |
| 4.6.4.1-7 the Queue | **gap G12** (the effect queue resolves triggered effects in order; no player Queue, no LIFO) | **implemented**: `VCardTiming` items (play / reinforcement / lock / discard-three); pass after an action hands priority over, pass without one resolves top-down; the Queue survives a snapshot | `VCardTiming`, `PassInQueue`, `ContinueQueue` | `VCardTimingTests.APassWithoutAResponse...`, `AnOpenQueueSurvivesASnapshot...` |
| 4.6.5.1-4 Priority | **gap G12** (`HasPriority` = active player) | **implemented**: `MatchState.PriorityPlayer`; only the priority holder is offered anything | `HasPriority`, `GetLegalActions` | `VCardTimingTests.APlayTheOpponentCanAnswer...`, `TheBotAnswersAPriorityWindow...` |
| 4.6.6.1-4 When vs After | implemented for plays; **gap G10** for evolutions | **implemented** for plays, Locks, responses and evolutions | `OnCardPlayed`, `QueueEvolveTriggers(before)`, head `When`/`After` | `VCardTimingTests.AnAfterReinforcementResolvesAfterTheActionItAnswers`, `AWhenEvolveEffectResolvesBeforeTheEvolutionsDraw` |

### 5 Deck construction

| 5.1.0.1 fifty cards | implemented | unchanged | `VCardDeckValidator` | `OneCardTooFewIsRefusedByRuleFiveOneZeroOne` |
| --- | --- | --- | --- | --- |
| 5.1.0.2 a PL8 VTuber | implemented | unchanged | validator | `ADeckWithoutAPowerLevel8VtIsRefusedByRuleFiveOneZeroTwo` |
| 5.1.1.1-2 two Elements, Neutral free | implemented | unchanged | validator | `AThirdElementIsRefusedByRuleFiveOneOneOne`, `ANeutralWorldDoesNotSpendTheElementLimitByRuleFiveOneOneTwo` |
| 5.1.1.3-4 copies | implemented (per identity) | unchanged | validator | `AFourthCopyOfAVtIsRefusedByRuleFiveOneOneThree`, `AThirdCopyOfAMascotIsRefusedByRuleFiveOneOneFour` |
| 5.1.2.1-2 promos | implemented by construction (a promo is a printing of its identity, counted with it) | unchanged | catalogue | `TheCanonicalPrintingPrefersTheUnlimitedEdition` |

### 6 Game procedures

| Paragraph | Baseline | Now (rules 11) | Code | Test |
| --- | --- | --- | --- | --- |
| 6.1.0.1 legal decks before setup | implemented | unchanged | `ValidateDeckForConfiguration`, `VCardPool` | `AnIllegalDeckIsRefusedWhenThePoolIsBuilt` |
| 6.1.1.1 setup is not a turn | implemented trivially (no setup phase) - becomes real with G3 | **implemented**: phase `Setup` refuses every Turn Action; its questions are its only moves | `Validate`, `GetLegalActions` | `VCardSetupTests.TheBoardSetupAsksTheStartingPlayerFirst...` |
| 6.1.1.2 Starting Player | **gap G1** | **implemented** (G1) | `ChooseStartingPlayer` (Setup.cs) | `VCardSetupTests.TheStartingPlayerIsACoinFlip...`, `AnAgreedStartingPlayerGoesFirst...` |
| 6.1.1.3 shuffle | implemented | unchanged | `Setup` `runtime.Shuffle` | `TheSameSeedProducesTheSameOpeningHands` |
| 6.1.1.3 cutting / shuffling the opponent's deck | n/a: the server shuffles every deck from the match's seeded random source; nobody handles another player's cards | unchanged | - | - |
| 6.1.1.4a seven cards | implemented | unchanged | `Setup` | `SetupDealsSevenCardsToEachSeatAndLeavesTheRestInTheLibrary` |
| 6.1.1.4b redraw without a PL8 | **gap G2** | **implemented** (G2) | `DealOpeningHand` (Setup.cs) | `VCardSetupTests.AnOpeningHandWithoutAPowerLevel8...`, `TheOpeningHandAssist...`, `ADeckWithoutAnyPowerLevel8...`, `ALibrarySmaller...` |
| 6.1.1.4c no voluntary mulligan | implemented by construction (nothing offers one) | unchanged | - | - |
| 6.1.1.5a-b Board Setup, face down | **gap G3** | **implemented** (G3); each Backstage VTuber onto the spot its player chooses (G16, rules 11) | `BoardSetupStep` (Setup.cs) | `VCardSetupTests.TheBoardSetupAsks...`, `TheBotSetsUpReveals...` |
| 6.1.1.6a-d Reveal Phase | **gap G4** | **implemented** (G4) | `BeginReveal`, `RevealDueKind` (Setup.cs) | `VCardSetupTests.TheRevealPhaseFlips...` |
| 6.1.1.6e targeting face-down VTubers | **gap G4** | **implemented**: a face-down VTuber is a legal target only where the target needs no further information (no Element, level, name or keyword filter) | `HidesFrom` (Setup.cs), hooks in Effects `Candidates` | `VCardSetupTests.TheRevealPhaseFlips...` (FroggyLoch Submerges the face-down VTuber) |
| 6.2.0.1 four phases | implemented | unchanged | `AdvancePhase` | `PassingWalksAllFourPhasesAndTheNextPlayerDrawsExactlyOneCard` |
| 6.2.1.1-2 Start of Turn effects in order | implemented | unchanged | Effects `OnTurnStarted`, `QueueDelayed` | `GrowWaitsForTheStartOfYourNextTurn` |
| 6.2.1 Draw Phase (1-2) | implemented | unchanged | `AdvancePhase` | `PassingWalksAllFourPhases...` |
| 6.2.2.1 Main Phase | implemented | unchanged | `Validate` | `VCardMatchTests` |
| 6.2.2.2a discard three, draw two | **gap G7** | **implemented** (G7) | `TakeDiscardThree` (Timing.cs) | `VCardTimingTests.DiscardingThree...` (2 tests) |
| 6.2.2.2b two Supports | implemented | unchanged | `Validate` | `AThirdSupportInOneMainPhase...` |
| 6.2.2.2c Reinforcements in the opponent's turn | **gap G12** | **implemented** (G12) | `PlayResponse` | `VCardTimingTests.APlayTheOpponentCanAnswer...` |
| 6.2.2.2d one Mascot | implemented | unchanged | `Validate` | `ASecondMascotReplaces...` |
| 6.2.2.2e any number of PL8 | implemented | unchanged | `Validate` | `VtubersFillTheActiveSpot...` |
| 6.2.2.2f one World | **gap G8** | **implemented** (G8) | `Validate` | `VCardTimingTests.OnlyOneWorldMayBePlayedPerTurn` |
| 6.2.2.2g Lock | implemented | unchanged | Effects `LockOffers` | `LockIsATurnAction...` |
| 6.2.2.2h evolve any VTuber you control | partial: Active only (**gap G11**) | **implemented** (rules 11): an offer per lower form the player controls, Active or Backstage (`Targets`), the evolution stays in its spot - `VCardBoardTests.ABackstageVtuberEvolvesInItsOwnSpot...`, `AnEvolutionIsOfferedOncePerLowerForm...` | `Validate` | `TheBotEvolvesItsActiveVTuberWhenTheEngineOffersIt` |
| 6.2.2.2i no turn action required | implemented ("End the Main Phase" always offered) | unchanged | `GetLegalActions` | `TheBotPassesWhenItHasNothingToPlay` |
| 6.2.3.1-3 End of Turn | implemented (Aftershock first) | unchanged | Effects `OnTurnEndBegins` | `VCardEffectEngineTests` (Aftershock via delayed lines) |

### 7 Combat

| Paragraph | Baseline | Now (rules 11) | Code | Test |
| --- | --- | --- | --- | --- |
| 7.1.0.1 after six turns each | implemented | unchanged | `AdvancePhase` `TurnsTakenKey` | `ThreeRoundsOfWonCombatsEndTheMatchWithAWinner` |
| 7.1.0.2 combat is not a turn | implemented (resolved in the turn hand-over, no actions) | unchanged | `AdvancePhase` | - |
| 7.2.0.1/7.2.0.3 calculation order | n/a: the totals are computed simultaneously; the order of calculation changes nothing | unchanged | - | - |
| 7.2.0.2 the seven terms | implemented (itemised) | unchanged | `PowerLevelOf` | `TheBreakdownNamesEveryTermOfRuleSevenTwoZeroTwo` |
| 7.3.0.1-3 higher PL wins one point | implemented | unchanged | `ResolveCombat` | `AHigherPowerLevelWinsTheCombat...` |
| 7.3.1.1-4 ties, Backstage added (fewest count) | implemented (highest Backstage levels taken - a reading) | unchanged; each Backstage VT counted "in the same way" (7.3.1.3), its Allies' printed PL included (`BackstagePowerLevelOf`, since rules 11) | `ResolveCombat` | `EqualPowerLevelsAwardNoPointBecauseTheTieIsComplete`, `AnAllysPlOnABackstageVtCountsInTheTiesBackstageTotal` |
| 7.3.1.7 Backstage VTubers stay | implemented | unchanged | `ac-discard-active` touches the Active only | `TheWinnersActiveVtAndItsAlliesAreDiscarded...` |
| 7.3.1.8a-b complete tie | implemented | unchanged | Effects `CompleteTieCleanup` | `ACompleteTieKeepsTheActiveVtsButDiscardsTheirAlliesAndBuffs` |
| 7.4.0.1 winner first, alternating | implemented (no winner: turn order) | unchanged | Effects `OnAfterCombat` | `TheWinnersActiveVtAndItsAlliesAreDiscarded...` |
| 7.4.1.1-4 procedures | implemented | unchanged | Effects `AfterCombatStep` | `VCardAfterCombatTests` |
| 7.4.2.1-4 After Combat Effects order | implemented | unchanged | Effects `ac-effects` | `EchoTriggersOnPlayAndAgainAtTheEndOfTheAfterCombatPhase` |
| 7.4.2.2 "Backstage left to right" | implemented (slot order) | unchanged | Effects `BoardInOrder` | - |
| 7.4.3.1 combat winner begins | implemented (complete tie: the turn passes on in order - a reading) | unchanged | `AdvancePhase` | `ThreeRoundsOfWonCombats...` |
| 7.4.3.2 winner at the target | implemented | unchanged | `GetOutcome` | `VCardScoreTests` |

### 8 Glossary

| Paragraph | Baseline | Now (rules 11) | Code | Test |
| --- | --- | --- | --- | --- |
| 8.1 Aftershock, Grow, Havoc | implemented (delayed lines); Havoc refused on 2 cards (`keyword`) | unchanged | Effects `OpenLine` | `GrowWaitsForTheStartOfYourNextTurn` |
| 8.1 Ash, Calamity, Chain, Circuit, Coastline, Jolt, Low/High Tide, Positive/Negative, Unity | implemented as gates | unchanged | Effects `GateHolds` | `JoltRunsOnlyForTheFirstCardOfTheTurn`, `LowTideRunsInTheFirstThreeTurns...` |
| 8.1 Bless, Bolster, Burn, Decay, Exalt, Feed, Fracture, Submerge | implemented as tokens | unchanged | Effects `TokenAllowed`, `StatusLevel`, `PayInvoke` | `FeedPutsFoodOnAVtYouControl...`, `SubmergeIsAStatusOnAnOpponentsVt...` |
| 8.1 Bloom | implemented | unchanged | reader `OnEvolve` | `BloomTriggersWhenTheVtWithBloomEvolves...` |
| 8.1 Coin Pile, Generate, Invoke | implemented | unchanged | Effects | `CoinsComeFromCoinPile...`, `GenerateGivesManaThatInvokeSpends...` |
| 8.1 Corrupt | reader: refused (sentence) | unchanged | - | - |
| 8.1 Crit | implemented (`CoinTosser`) | unchanged | Effects `OpenLine` | `MayAsksYesOrNo...` |
| 8.1 Erupt | implemented for draws; setup timing approximated (**gap G5**) | **implemented** incl. the setup timing (end of the owner's Reveal Phase) | `SetupDrawnTag`, `BeginReveal` | `VCardSetupTests.AnEruptDrawnInTheSetupWaits...` |
| 8.1 Fuel | implemented | unchanged | Effects `PayFuel` | `FuelDiscardsAnAttachedAlly...` |
| 8.1 Greed, Surge, Revive | reader: refused (`keyword`: Greed 7, Surge 8, Revive 5 cards) | unchanged | reader `UnsupportedKeywords` | `VCardEffectCoverageTests` |
| 8.1 Undertow | implemented | unchanged | Effects `Undertow` | `AnUndertowPassiveTriggersForAnUndertowedVtOnly` |
| 8.1 Paired | see 4.1.2.6 | unchanged |  |  |
| 8.2.1.1-6 Searching | implemented | unchanged | Effects `SearchDeck` | `EruptTriggersWhenTheCardIsDrawn...` (search counts as draw) |
| 8.2.2.1-4 swapping and moving VTubers | implemented for swaps; "move to an empty spot" is reader vocabulary | unchanged | Effects `SwapVts`, `MoveVt` | `VCardEffectFamiliesTests` |
| 8.2.2.5-6 moving Allies | reader (refused) + G14 | reader (moving an Ally by an effect is refused); attachments follow their VTuber (G14, rules 11) | - | - |
| 8.2.3.1-4 attaching vs playing, cancelled still played | implemented for plays; cancel G17 | unchanged | `OnCardPlayed` | - |
| 8.2.6.1-4 Buffs | implemented | unchanged | Effects `TokenAllowed` | `FeedPutsFoodOnAVtYouControl...` |
| 8.2.7.1-7 Status Effects | implemented | unchanged | Effects `TokenAllowed`, `SpotStatus`, `RemoveStatus` | `SubmergeIsAStatusOnAnOpponentsVtAndADifferentStatusBlocksIt` |
| 8.2.10.1 Empty Deck | implemented | unchanged | `HandleEmptyLibrary` | `AnEmptyLibraryReducesEveryVtuberByOneAndShufflesTheDiscardBack` |
| 8.2.11.1-2 returning cards | implemented (evolutions: G15) | unchanged | Effects `ReturnToDeck` | - |
| 8.2.12.1-2 Round | implemented (6 turns per player; Low/High Tide count the active player's turns) | unchanged | `TurnsTakenKey` | `LowTideRunsInTheFirstThreeTurnsOfTheRound...` |
| 8.2.13 Reveal (8.3.13.1-2) | implemented (log line, question to the looker) | unchanged | Effects `RevealTop`, `SearchDeck` | `LookingAtTheOpponentsTopCardShowsItToTheLookerOnly` |
| 8.2.14 Mana (8.3.14.1-4) | implemented | unchanged | Effects, `OnTurnEnded` | `GenerateGivesMana...` |
| 8.3.1.1-2 players, Active Player | implemented | unchanged | `ActivePlayer` | - |
| 8.3.2.1-2 control, nobody controls the World | implemented | unchanged | Effects `YouOf` | - |
| 8.3.3.1-5 You vs Your Opp., Worlds | implemented | unchanged | Effects `YouOf`, reader | `VCardEffectEngineTests` |
| 8.3.4.1-2 Cancel | gap G17 | gap G17 (open): needs the reader's "cancel its effect" instruction (cards engineer); the Queue seam would be a `Cancelled` flag on `VCardQueueItem` honoured by `ResolveItem` (8.2.3.4: a cancelled card still counts as played) | - | - |
| 8.3.5.1-2 Adjacent | implemented in effects; stale note G13 | implemented in effects; the stale note is fixed (G13) | Effects `AdjacentVts` | `AKeywordCountMeansCardsThatHaveTheKeyword...` (Chain fixture) |
| 8.3.6.1 shuffling | implemented (seeded) | unchanged | Core `Shuffle` | `TheSameSeedProducesTheSameOpeningHands` |
| 8.3.6.2 the owner chooses the shuffle form | n/a: the server shuffles; no player shuffles another's deck | unchanged | - | - |
| 8.3.6.3 shuffling an empty deck still triggers | implemented by construction (`Shuffle` of an empty zone is a no-op, effects after it run) | unchanged | - | - |

## Our readings, round r1226 (rules 13)

Five cards whose wording the publisher has not clarified run under the lead's readings (`VCardRules.Effects.Final8.cs`, tests
`VCardEffectFinal8Tests`):

| Card | Our reading (short) | Paragraphs |
| --- | --- | --- |
| D.A.D. (aw-188) | both players choose a Backstage VT first, then one coin each (active player first); heads +1 PL; not a Crit | 8.1 Crit (not printed) |
| Sweet Doughmain (aw-226) | the evolution's draw is replaced: +1 PL per card that would have been drawn, on one other VT of either board | 4.1.1.5b, 4.1.1.6b, 4.6.6.2, 8.2.10.1 |
| Chat (fp-157) | a Corrupt token given, moved or lost makes the Active Mascot Paired with a new VT: +1 PL to a VT you control | 4.1.2.6d, 8.1 Corrupt |
| Chibidoki (fp-158) | -1 PL to every VT with a Backstage neighbour of its own Element, both boards, once each, itself included | 8.3.5 |
| Doki's True Form (rs-031) | only the Food it places; when such a Food is discarded by any cause, +1 PL to a VT or draw 1 card, once per Food | 8.1 Feed, 8.2.6 |
