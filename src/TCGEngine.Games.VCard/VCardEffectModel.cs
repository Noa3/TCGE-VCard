// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>When the lines of one ability run.</summary>
/// <remarks>
/// The trigger is derived from the card's Effect Type (4.4.0) and, for Passive effects, from the printed
/// condition head (4.4.1.2-4.4.1.4). Every member names the paragraph that schedules it.
/// </remarks>
public enum VCardTrigger
{
    /// <summary>Snap (4.4.3.1), the first half of Echo (4.4.4.1), a Boost (4.1.3.4a): on play from hand.</summary>
    OnPlay = 0,

    /// <summary>Lock (4.4.2.4): when the card is Locked by the turn action of 6.2.2.2g.</summary>
    OnLock = 1,

    /// <summary>The second half of Echo (4.4.4.2): at the end of the After Combat Phase.</summary>
    EndOfAfterCombat = 2,

    /// <summary>A Passive "After combat, ..." (4.4.1.4, resolved in the After Combat Effects Phase 7.4.2).</summary>
    AfterCombat = 3,

    /// <summary>A Passive "At the start of your turn, ..." (6.2.1.1).</summary>
    StartOfYourTurn = 4,

    /// <summary>A Passive "At the end of your turn, ..." (6.2.3.2).</summary>
    EndOfYourTurn = 5,

    /// <summary>A Passive "When/After you play a &lt;kind&gt;, ..." (4.4.1.4, ordered by 4.6.6).</summary>
    YouPlay = 6,

    /// <summary>A Passive "When/After your Opp. plays a &lt;kind&gt;, ..." (4.4.1.4, ordered by 4.6.6).</summary>
    OpponentPlays = 7,

    /// <summary>A conditional-ongoing Passive (4.4.1.5): a Power Level bonus read from the board while it holds.</summary>
    Static = 8,

    /// <summary>Erupt (8.1): when the card is drawn from its owner's deck (searching counts, 8.2.1.3).</summary>
    OnDraw = 9,

    /// <summary>"When this VT is discarded from anywhere, ...": the card itself arrives in its owner's discard pile.</summary>
    ThisDiscarded = 10,

    /// <summary>"When/After you Undertow an Opp's VT, ...": the Undertowed card is the effect's subject ("that VT").</summary>
    YouUndertow = 11,

    /// <summary>"When/After you evolve a VT, ..." (4.6.6.2's example is one); the evolved VTuber is the subject.</summary>
    YouEvolve = 12,

    /// <summary>"When/After your Opp. evolves a VT, ..."; the evolved VTuber is the subject.</summary>
    OpponentEvolves = 13,

    /// <summary>Bloom (8.1): when the VTuber with Bloom evolves.</summary>
    OnEvolve = 14,

    /// <summary>"If this is on your Backstage when you win combat": the moment its controller wins combat (7.3.0.2).</summary>
    YouWinCombat = 15,

    /// <summary>"When you activate a Chain": a Chain effect of the player's triggered; "that VT" is the VTuber with it.</summary>
    YouChain = 16,

    /// <summary>"When you Generate": the player Generated Mana (8.1 Generate).</summary>
    YouGenerate = 17,

    /// <summary>"After you trigger an Aftershock": an Aftershock effect of the player's triggered at the end of the turn (8.1).</summary>
    YouAftershock = 18,

    /// <summary>"The first time you evolve a VT [to a PL9 VT] each turn": only that turn's first such evolution.</summary>
    YouEvolveFirst = 19,

    /// <summary>[v1] An event the turn ledger watches (<see cref="VCardAbility.Watch"/> names it): a Lock, an Unlock, a status applied, a World's play head.</summary>
    Watch = 20,

    /// <summary>[v1] A World's activated ability ("Players may use this ability once on their turn"): a Main Phase action.</summary>
    WorldAbility = 21,

    /// <summary>[final8] "When this Mascot changes which VT it is Paired with" (4.1.2.6d, 8.1 Corrupt): while it is the Active Mascot.</summary>
    PairingChanged8 = 22,

    /// <summary>[final8] "When this Food is discarded" (Doki's True Form): a Food token this card's Feed placed left its VTuber - queued for the
    /// card's controller wherever the card is now (<c>VCardRules.FoodCompared8</c>).</summary>
    FoodDiscarded8 = 23,
}

/// <summary>One ability of a card: when it runs and what it does.</summary>
/// <param name="Trigger">When the lines run.</param>
/// <param name="Lines">The period-separated effects (4.5.2.3), in printed order.</param>
/// <param name="EventKind">For <see cref="VCardTrigger.YouPlay"/>/<see cref="VCardTrigger.OpponentPlays"/>: the card kind played.</param>
/// <param name="Before">4.6.6.2: a "When" effect resolves before the event it names; "After" (the default, 4.6.6.4) after.</param>
/// <param name="EventSubtype">For a Support named by its subtype ("an Ally"): only that subtype triggers it.</param>
/// <param name="EventLevel">For an evolution event naming a level ("evolve a VT to a PL10 VT"): only that level.</param>
/// <param name="Watch">[v1] For <see cref="VCardTrigger.Watch"/>: the event and its limits (VCardEffectReader.Triggers5.cs).</param>
/// <param name="NamesSubject">
/// [cards3] The trigger names the VTuber of its event, so "that VT" has an antecedent before any instruction: a
/// Reinforcement whose head names a VTuber played or Locked (<see cref="VCardReinforcementHead.NamesVt"/>).
/// </param>
public sealed record VCardAbility(
    VCardTrigger Trigger,
    IReadOnlyList<VCardLine> Lines,
    VCardCardKind? EventKind = null,
    bool Before = false,
    VCardSupportSubtype? EventSubtype = null,
    int? EventLevel = null,
    bool NamesSubject = false,
    VCardWatch? Watch = null);

/// <summary>Keywords of 8.1.0.1 that gate whether a line triggers, read as a registry rather than per card.</summary>
public enum VCardGateKind
{
    /// <summary>Jolt: only if it is the first card you play in a turn.</summary>
    Jolt,

    /// <summary>Low Tide: during the first three turns of the round (8.2.12).</summary>
    LowTide,

    /// <summary>High Tide: during the last three turns of the round.</summary>
    HighTide,

    /// <summary>Positive: the card is its controller's Active VTuber.</summary>
    Positive,

    /// <summary>Negative: the card is on its controller's Backstage.</summary>
    Negative,

    /// <summary>Coastline: the VTuber with Coastline is on the Backstage.</summary>
    Coastline,

    /// <summary>Chain: adjacent (8.3.5) to a VTuber of the same Element.</summary>
    Chain,

    /// <summary>Circuit: the controller's Active VTuber has Positive and a Backstage VTuber has Negative.</summary>
    Circuit,

    /// <summary>Calamity: a Chaos VTuber on both the left-most and the right-most Backstage spot.</summary>
    Calamity,

    /// <summary>Ash Self X: the controller has at least X cards in their discard pile.</summary>
    AshSelf,

    /// <summary>Ash Opp. X: the opponent has at least X cards in their discard pile.</summary>
    AshOpponent,

    /// <summary>Unity(X): the controller controls at least X unique cards with Unity.</summary>
    Unity,

    /// <summary>Crit / Crit(X): the resolving player flips X coins (default 1); heads is a success (8.1).</summary>
    Crit,

    /// <summary>Grow: at the start of the controller's next turn.</summary>
    Grow,

    /// <summary>Havoc: at the start of the opponent's next turn.</summary>
    Havoc,

    /// <summary>Aftershock: at the start of the End of Turn Phase of the controller's next turn.</summary>
    Aftershock,

    /// <summary>[v1] "... at the end of this turn", "... when a World is played until after combat": the line is kept and runs when
    /// its <see cref="VCardGate.Later"/> event happens (VCardRules.Effects.Triggers5.cs).</summary>
    Later,

    /// <summary>Fuel (8.1): triggers by discarding an Ally attached to the VTuber with Fuel; none attached, no trigger.</summary>
    Fuel,

    /// <summary>Greed[X] (8.1): triggers once for every X cards the player discards from hand for it.</summary>
    Greed,

    /// <summary>Invoke[X] (8.1, 8.3.14): triggers when the player spends X Mana (Bless -1 each, min 1; Fracture +1).</summary>
    Invoke,

    /// <summary>Surge (8.1): triggers X times, X being the opponent's Points; none at zero Points.</summary>
    Surge,
}

/// <summary>One keyword gate on a line.</summary>
/// <param name="Kind">The keyword.</param>
/// <param name="Amount">Its number (Crit(X), Ash X, Unity(X), Invoke(X), Greed(X)).</param>
/// <param name="Who">[cards3] Who acts for it: "they Crit" - the opponent of the card's controller flips (8.1 Crit).</param>
/// <param name="May">[v1] "you may Crit:" (4.5.2.7): the flipping player is asked first; a refusal triggers neither outcome.</param>
/// <param name="Count">[choices5] "For each Unlocked VT you control, Crit: ...": one coin per counted thing, read when the coins
/// are flipped (none counted: no Crit, the line does not trigger).</param>
public sealed record VCardGate(VCardGateKind Kind, int Amount = 0, VCardSide Who = VCardSide.You, bool May = false, VCardCount? Count = null,
    VCardWatch? Later = null);

/// <summary>The board-state conditions an "If ..." clause may name (1.1.0.3, 4.4.1.5).</summary>
public enum VCardConditionKind
{
    ActiveWorldIs,
    ActiveWorldIsNot,
    MascotPaired,
    ThisIsActive,

    /// <summary>[cards3] "if it is attached to your Active VT": the Ally itself (the source) is attached to its player's Active VTuber.</summary>
    ThisAllyOnActive,
    ThisIsBackstage,
    OpponentHandAtLeast,
    OwnHandMoreThan,
    OwnHandLessThan,
    ControlsAtLeastOfLevel,
    PlayedKindThisTurn,
    FewerPointsThanOpponent,
    OpponentBackstageCount,

    /// <summary>"If you do, ...": the optional instruction before it was taken (4.5.2.7).</summary>
    YouDid,

    /// <summary>"If this VT has at least N PL": the source VTuber's Power Level as combat would count it.</summary>
    ThisLevelAtLeast,

    /// <summary>"If it's a Support, ...": the card the previous instruction moved (milled, revealed) matches a filter.</summary>
    SubjectIs,

    /// <summary>"If the combined PL of your board is higher than the combined PL of your Opp's board".</summary>
    CombinedBoardHigher,

    /// <summary>"If you evolved a VT to a PL10 VT this turn".</summary>
    EvolvedToLevelThisTurn,

    /// <summary>"If you removed a status effect affecting an Opp's VT" (the removal before it, in the same effect).</summary>
    RemovedOpponentStatus,

    /// <summary>"If this VT has at least two Allies attached".</summary>
    AlliesAttachedAtLeast,

    /// <summary>"While your Backstage is full" (all four Backstage Spots, 3.1.3.1).</summary>
    BackstageFull,

    /// <summary>"If both fail": every coin of the last Crit(X) failed.</summary>
    AllFailed,

    /// <summary>
    /// "If you control a VT that is Buffed", "If your Opp. controls at least 2 Decayed VT's", "If your Opp's Active VT is
    /// Decayed": at least <see cref="VCardCondition.Amount"/> VTubers match <see cref="VCardCondition.Target"/> (seen
    /// from the player who resolves the effect).
    /// </summary>
    Exists,

    /// <summary>"players with 1 or less Points": the resolving player's Points are at most the amount.</summary>
    PointsAtMost,

    /// <summary>"if they did not play 2 Supports this turn": fewer plays of the kind this turn than the amount.</summary>
    PlayedKindFewerThan,

    /// <summary>
    /// "If you triggered Chain this turn", "If you Generated this turn", "If you applied a Buff this turn": this turn's
    /// history of the resolving player holds the fact <see cref="VCardCondition.Value"/> at least
    /// <see cref="VCardCondition.Amount"/> times (1 when unset).
    /// </summary>
    DidThisTurn,

    /// <summary>"If your Opp. evolved a VT last turn": the previous turn's history of the opponent holds the fact.</summary>
    OpponentDidLastTurn,

    /// <summary>"If you played 2 Supports of the same subtype this turn".</summary>
    SameSubtypeSupportsThisTurn,

    /// <summary>"If this is the first Support you played this turn": the card itself is the only one of its kind so far.</summary>
    FirstOfKindThisTurn,

    /// <summary>"If your Opp. has 6 or less cards in their hand".</summary>
    OpponentHandAtMost,

    /// <summary>"If you have at least 6 Coins".</summary>
    CoinsAtLeast,

    /// <summary>"If Opp. has a Burn": Burn tokens on the opponent's spots, at least the amount.</summary>
    OpponentBurnsAtLeast,

    /// <summary>"If your Active VT and the Active World are the same element".</summary>
    ActiveMatchesWorld,

    /// <summary>"if it matches the element of the Active World", "While this VT is the same element as the Active World".</summary>
    ThisMatchesWorld,

    /// <summary>"If your Mascot is Paired with your Active VT".</summary>
    MascotPairedWithActive,

    /// <summary>"If your Opp's Active VT is Paired": the opponent's Mascot is Paired with their Active VTuber.</summary>
    OpponentActivePaired,

    /// <summary>"If this affected 2 or more VT's": the instruction before it in the same effect hit at least the amount.</summary>
    AffectedAtLeast,

    /// <summary>"If your Opp's Active VT's PL is higher than your Active VT's PL" (both as combat would count them).</summary>
    OpponentActiveHigher,

    /// <summary>"If the combined PL of you and your Opp's Active VT's is at least 22 PL".</summary>
    CombinedActivesAtLeast,

    /// <summary>"If you control more attached Allies than your Opp.".</summary>
    MoreAlliesThanOpponent,

    /// <summary>"If this Mascot is the same element as the Active World": the card itself, not a VTuber it stands for.</summary>
    SourceMatchesWorld,

    /// <summary>"If the Active World was not played this turn": there is an Active World and no World was played this turn.</summary>
    WorldNotPlayedThisTurn,

    /// <summary>"If the Active World was played by your Opp.": the Active World belongs to the opponent.</summary>
    WorldPlayedByOpponent,

    /// <summary>"If Happiness-Chan is attached to this VT": an Ally of that name (<see cref="VCardCondition.Value"/>) is on it.</summary>
    AllyNamedAttached,

    /// <summary>"If this VT has Snap": the VTuber this card stands for prints that Effect Type (an evolved one its PL8's, 4.1.1.3g).</summary>
    ThisVtHasEffectType,

    /// <summary>"If you played the Active World": the Active World belongs to the resolving player.</summary>
    WorldPlayedByYou,

    /// <summary>[v1] A read of the turn ledger: <see cref="VCardCondition.Value"/> is <c>[not|]turn|actor|fact[,fact]</c> (VCardRules.Effects.Triggers5.cs).</summary>
    Ledger,

    /// <summary>[v1] "If you lost the previous combat": the most recent combat had a winner, and it was the opponent.</summary>
    LostPreviousCombat,

    /// <summary>[v1] "if this VT was not played this turn": the card in the source's spot did not come from a hand this turn.</summary>
    ThisNotPlayedThisTurn,

    /// <summary>[v1] "If this is the second Support you played this turn": the card itself is that play of its kind.</summary>
    NthOfKindThisTurn,

    /// <summary>[v1] "if you have 2 or more empty spots on your Backstage".</summary>
    EmptyBackstageAtLeast,

    /// <summary>[choices5] "Otherwise, ...": the condition of the sentence before it did not hold when that sentence was read.</summary>
    Otherwise,

    /// <summary>[choices5] "If you control 4 Backstage VT's of the same Element": that many of one Element on the Backstage.</summary>
    SameElementBackstage,

    /// <summary>[choices5] "Return a card from your hand to your deck to take a card from your discard pile": both piles hold a card.</summary>
    HandAndDiscard,

    /// <summary>[choices5] "If you moved any VT's this way": the effect moved at least one VTuber.</summary>
    MovedThisWay,

    /// <summary>[choices5] "If this Generated at least twice": the effect's Generates reached <c>Amount</c>.</summary>
    GeneratedAtLeast,

    /// <summary>[choices5] "If the discarded World was not Water": the World this effect discarded is (<c>Amount</c> 0) or is not
    /// (<c>Amount</c> 1) of the Element <c>Value</c>. Nothing discarded: false either way.</summary>
    DiscardedWorldElement,

    /// <summary>[choices5] "If this card was drawn during your Opp's turn" inside its own Erupt (8.1: Erupt triggers when the card is
    /// drawn, so the turn it resolves in is the turn it was drawn in): the Erupt resolves in the opponent's turn.</summary>
    EruptOnOpponentsTurn,

    /// <summary>[choices5] "If the discarded VT was Fire": the VTuber this effect discarded ("that card") is of the Element <c>Value</c>.</summary>
    ThatCardElement,

    /// <summary>[choices5] "to trigger a Snap": the player controls another card on the board whose label is <see cref="VCardCondition.Value"/>.</summary>
    ControlsOtherLabelled,

    /// <summary>[choices5] "If you control more PL10 VT's than your Opp.": more VTubers of level <c>Amount</c> than the opponent.</summary>
    MoreOfLevelThanOpponent,

    /// <summary>[choices5] "If your Active VT has Elemental Advantage": the rules' own Elemental Advantage (4.3.1.2) holds for the player.</summary>
    ActiveHasElementalAdvantage,

    /// <summary>[choices5] "If the discarded World was played by your Opp.": the World this effect discarded is the opponent's card.</summary>
    DiscardedWorldOpponents,

    /// <summary>[choices5] "If that World is the same element as your Active VT": the card this effect searched out shares its Element.</summary>
    FoundSameElementAsActive,

    /// <summary>[choices5] "If your Opp. has an empty spot on their Backstage": one of the opponent's Backstage Spots is empty.</summary>
    OpponentEmptyBackstageSpot,
}

/// <summary>One "If ..." condition.</summary>
/// <param name="And">[v1] A second condition that must hold too ("If this is your Active VT and has at least 16 PL").</param>
public sealed record VCardCondition(VCardConditionKind Kind, int Amount = 0, string? Value = null, VCardCardKind? CardKind = null,
    VCardSupportSubtype? Subtype = null, VCardCardFilter? Filter = null, VCardTarget? Target = null, VCardCondition? And = null);

/// <summary>Whose side an instruction names, from the point of view of the player who resolves the card (8.3.3).</summary>
public enum VCardSide
{
    You,
    Opponent,
    Any,
    Both,
}

/// <summary>Where a targeted VTuber stands.</summary>
public enum VCardPlace
{
    Any,
    Active,
    Backstage,
    This,
    Adjacent,

    /// <summary>"that VT": the effect's subject (the Undertowed or evolved VTuber).</summary>
    Subject,

    /// <summary>[choices5] "1 of them", "both VT's that moved this way": the VTubers this effect's last swap moved.</summary>
    Moved,

    /// <summary>[choices5] "a VT adjacent to that VT": a Backstage neighbour (8.3.5) of the effect's subject.</summary>
    SubjectAdjacent,

    /// <summary>[choices5] "those VT's" after "Each player chooses one of their VT's": the VTubers this effect's players chose.</summary>
    Chosen,

    /// <summary>[choices5] "all VT's adjacent to that spot": the VTubers on the Backstage Spots beside the spot the effect chose (8.3.5).</summary>
    SpotAdjacent,

    /// <summary>[choices5] "the VT on that spot": the VTuber on the spot the effect removed a token from.</summary>
    SpotOccupant,
}

/// <summary>A printed target phrase ("a Backstage VT you control", "2 of your Opp's VT's", "all VT's").</summary>
/// <param name="Side">Whose VTubers (8.3.3; "Opp." is the player not in control, 4.5.1.5).</param>
/// <param name="Place">Which spots.</param>
/// <param name="Count">How many must be chosen (4.5.1.3: fewer legal targets than that and the effect does not resolve).</param>
/// <param name="UpTo">"up to N": zero to N.</param>
/// <param name="All">"all ..."/"... VT's": every matching VTuber, no choice.</param>
/// <param name="Other">"another"/"a different": never the source VTuber itself.</param>
/// <param name="Level">"PL10 VT's": only that printed level.</param>
/// <param name="Levels">"a PL9 or PL10 VT": any of these printed levels.</param>
/// <param name="Element">"Water VT's": only that Element.</param>
/// <param name="NotElement">"VT's that are not Water".</param>
/// <param name="DifferentElement">"a VT of a different Element" (from the source VTuber).</param>
/// <param name="Keyword">"VT's with Tide": cards whose printed text carries the keyword.</param>
/// <param name="WithStatus">"VT's affected by a status effect" (8.2.7: a status token on the VTuber or its spot).</param>
/// <param name="States">"Unlocked", "evolved", "Decayed", "with Food", "that are Bolstered": states every named VTuber is in.</param>
/// <param name="AlliesMin">"with at least 1 attached Ally": at least this many Allies attached (4.1.3.5a).</param>
/// <param name="AlliesMax">"with no attached Allies": at most this many Allies attached.</param>
/// <param name="MinPower">"with at least 13 PL": the VTuber's Power Level as combat would count it is at least this.</param>
/// <param name="MaxPower">"has less than 9 PL": the VTuber's Power Level as combat would count it is at most this.</param>
/// <param name="NotSubject">
/// "Bolster a VT you control, +1 PL to a different VT you control": different from the VTuber the instruction before it
/// went to, not from the card itself.
/// </param>
public sealed record VCardTarget(
    VCardSide Side,
    VCardPlace Place,
    int Count = 1,
    bool UpTo = false,
    bool All = false,
    bool Other = false,
    int? Level = null,
    IReadOnlyList<int>? Levels = null,
    string? Element = null,
    string? NotElement = null,
    bool DifferentElement = false,
    string? Keyword = null,
    bool WithStatus = false,
    IReadOnlyList<VCardVtState>? States = null,
    int? AlliesMin = null,
    int? AlliesMax = null,
    int? MinPower = null,
    int? MaxPower = null,
    bool NotSubject = false,
    string? Name = null,
    bool NotAdjacent = false);

/// <summary>A state a printed target phrase can require of a VTuber ("Unlocked VT's", "a Decayed VT", "VT's with Food").</summary>
public enum VCardVtState
{
    /// <summary>4.4.2.7: only a card with Lock is Unlocked - one that has Lock and is not Locked.</summary>
    Unlocked,

    /// <summary>4.4.2.3: Locked (rotated).</summary>
    Locked,

    /// <summary>A PL9 or PL10 VTuber on the board: an evolution (4.1.1.3b).</summary>
    Evolved,

    /// <summary>8.1 Decay: at least one Decay token.</summary>
    Decayed,

    /// <summary>8.1 Submerge.</summary>
    Submerged,

    /// <summary>8.1 Exalt.</summary>
    Exalted,

    /// <summary>8.1 Bless.</summary>
    Blessed,

    /// <summary>8.1 Bolster.</summary>
    Bolstered,

    /// <summary>8.2.6: at least one Buff token (Food, Bless, Bolster).</summary>
    Buffed,

    /// <summary>8.1 Feed: "with Food" - at least one Food token.</summary>
    Fed,

    /// <summary>8.1 Fracture: on a spot with a Fracture token.</summary>
    Fractured,

    /// <summary>8.1 Burn: on a spot with a Burn token.</summary>
    Burned,

    /// <summary>[choices5] "that matches the element of the Active World": the VTuber's Element is the Active World's.</summary>
    MatchesWorld,

    /// <summary>[choices5] "adjacent to empty board spots", "has an empty spot adjacent to it": a Backstage VTuber with an empty
    /// neighbouring Backstage Spot (8.3.5: only Backstage spots are adjacent).</summary>
    NextToEmptySpot,

    /// <summary>[choices5] "the VT you control with the most attached Allies": no other VTuber of its controller has more (ties: the player picks).</summary>
    MostAttachedAllies,

    /// <summary>[choices5] "a VT you control with Lock": its effect type is Lock (4.4.2.7).</summary>
    WithLock,

    /// <summary>[choices5] "a VT your Opp. controls with Lock or a Passive": its printed label (4.1.1.2d) is Lock or Passive.</summary>
    LockOrPassive,

    /// <summary>[choices5] "a Backstage VT with a Passive": its printed label is Passive.</summary>
    WithPassive,

    /// <summary>[choices5] "VT's your Opp. controls that are the same element as your Opp's Mascot": the Element of its controller's Mascot.</summary>
    SameElementAsOwnMascot,

    /// <summary>[final8] "VT's adjacent to a VT of the same element": a Backstage neighbour (8.3.5) has this VTuber's Element.</summary>
    AdjacentSameElement8,
}

/// <summary>What a "for each ..." clause counts.</summary>
public enum VCardCountKind
{
    /// <summary>"for each success": coins of the line's Crit(X) that came up heads.</summary>
    Successes,

    /// <summary>"for each fail".</summary>
    Fails,

    /// <summary>"for each Support you discarded", "for each Coin spent": the count the effect's previous instruction produced.</summary>
    Tally,

    /// <summary>"for each Backstage VT you control", "for all your Backstage VT's that are not Water": VTubers on the board.</summary>
    BoardVts,

    /// <summary>"for each PL8 VT in your discard pile": cards in a discard pile.</summary>
    DiscardPile,

    /// <summary>"for every two Burns your Opp. has": Burn tokens on a player's spots.</summary>
    Burns,

    /// <summary>"for each VT you targeted this way": the VTubers this effect changed so far.</summary>
    Hits,

    /// <summary>
    /// "for each VT you evolved this turn", "for each Negative you triggered this turn", "for each Ally your Opp. played
    /// last turn": a count from the turn history (<see cref="VCardCount.Fact"/>; <see cref="VCardCount.LastTurn"/> reads the
    /// previous turn's).
    /// </summary>
    TurnFact,

    /// <summary>"for every 3 Decay tokens on your Opp's VT's": tokens of <see cref="VCardCount.Fact"/> on that side's VTubers.</summary>
    Tokens,

    /// <summary>Greed[X]: how often the effect triggers - the cards discarded for it, divided by X.</summary>
    GreedTimes,

    /// <summary>[v1] A count read from the turn ledger: <see cref="VCardCount.Fact"/> is <c>turn|actor|fact</c>.</summary>
    Ledger,

    /// <summary>[choices5] 8.1 Surge's X: the Points of the resolving player's opponent; it multiplies, it never repeats a choice.</summary>
    OpponentPoints,

    /// <summary>[choices5] "for each Ally attached to your Opp's Active VT": Allies attached to the VTubers <see cref="VCardCount.Vts"/> names.</summary>
    AttachedAllies,

    /// <summary>[choices5] "If both succeed, X", "If 2 or more succeed, X": 1 when the line's Crit had at least <see cref="VCardCount.Threshold"/> successes, else 0.</summary>
    FlipAtLeast,

    /// <summary>[choices5] "Otherwise, X" after such a sentence: 1 when the Crit had fewer than <see cref="VCardCount.Threshold"/> successes.</summary>
    FlipBelow,

    /// <summary>[choices5] "For every PL9 VT you discarded this way": the cards this effect discarded from the deck that match <see cref="VCardCount.Cards"/>.</summary>
    MilledMatching,

    /// <summary>[choices5] "For each PL8 VT revealed this way": the revealed cards still waiting for a place that match <see cref="VCardCount.Cards"/>.</summary>
    RevealedMatching,
}

/// <summary>A "for each ..." multiplier: the instruction's amount is multiplied by <c>count / Per</c> (rounded down).</summary>
/// <remarks>[choices5] <c>Threshold</c>: the successes <see cref="VCardCountKind.FlipAtLeast"/> and <see cref="VCardCountKind.FlipBelow"/> compare with.</remarks>
public sealed record VCardCount(VCardCountKind Kind, int Per = 1, VCardTarget? Vts = null, VCardCardFilter? Cards = null,
    VCardSide Side = VCardSide.You, string? Fact = null, bool LastTurn = false, int Threshold = 0, int Max = 0); // [v1] Max: "(Max: +3 PL)"

/// <summary>The instruction vocabulary the reader admits. Anything else refuses the card.</summary>
public enum VCardInstructionKind
{
    Draw,
    PowerLevel,
    Mill,
    DiscardFromHand,
    Search,
    Generate,
    CoinPile,
    Token,
    SpotStatus,
    Swap,
    MoveMascotToDeck,
    DiscardMascot,
    DiscardWorld,
    Undertow,
    Unlock,

    /// <summary>"Discard 1 of your Backstage PL8 VT's": VTubers leave the board for the discard pile.</summary>
    DiscardVt,

    /// <summary>"Return a PL9 or PL10 VT your Opp. controls to their deck" (8.2.11; the deck is shuffled, 8.3.6).</summary>
    ReturnToDeck,

    /// <summary>"swap this VT with another VT you control" (8.2.2).</summary>
    SwapWithThis,

    /// <summary>"Reveal the top 3 cards of your deck" (public) / "Look at the top 3 cards" (private).</summary>
    RevealTop,

    /// <summary>"add 1 to your hand" / "you may draw 1": revealed cards to their owner's hand (8.2.1.3: drawing).</summary>
    RevealedToHand,

    /// <summary>"you may discard any Supports you revealed this way" / "Discard 1 of them".</summary>
    RevealedDiscard,

    /// <summary>"put the rest on the bottom of your deck" / "put 1 on the bottom of their deck".</summary>
    RevealedToBottom,

    /// <summary>"put the other back on top of your deck".</summary>
    RevealedToTop,

    /// <summary>"either discard it or put it back on top": the resolving player decides for the looked-at card.</summary>
    RevealedDiscardOrTop,

    /// <summary>"search your discard pile for a Support" (8.2.1: drawn into the hand, revealed).</summary>
    SearchDiscard,

    /// <summary>"Your Opp. chooses to either X or Y": the alternatives are <see cref="VCardInstruction.Alternatives"/>.</summary>
    Choice,

    /// <summary>"remove a status effect" (8.2.7.7: one token).</summary>
    RemoveStatus,

    /// <summary>"Unlock two Allies on a different VT".</summary>
    UnlockAllies,

    /// <summary>"for each Opp's VT Crit: -1 PL to each VT that failed": one coin per VTuber.</summary>
    CritEach,

    /// <summary>"discard an additional Ally from another VT you control".</summary>
    DiscardAlly,

    /// <summary>"your Opp. may do the same with their discard pile": the previous instruction again, for the opponent.</summary>
    Repeat,

    /// <summary>"return it to the top or bottom of their deck": the chooser decides for each waiting revealed card.</summary>
    RevealedToTopOrBottom,

    /// <summary>"shuffle the rest back into your deck" (8.3.6).</summary>
    RevealedShuffle,

    /// <summary>"Spend 1 Coin", "You may spend up to 4 Coins", "spend any number of Coins" (8.1 Coin Pile): the spent count is the tally.</summary>
    SpendCoins,

    /// <summary>"they discard down to 8 cards": the player discards (choosing) until the hand holds the amount.</summary>
    DiscardDownTo,

    /// <summary>"Discard an Ally attached to one of your Opp's VT": an attached Ally of that side goes to its owner's discard pile.</summary>
    DiscardAttachedAlly,

    /// <summary>"remove all Decay": every token of <see cref="VCardInstruction.Token"/> leaves every VTuber on the board.</summary>
    RemoveAllTokens,

    /// <summary>"Shuffle 1 VT from your discard pile into your deck": the player picks a matching card; it goes back, the deck is shuffled.</summary>
    ShuffleFromDiscard,

    /// <summary>
    /// 8.1 Revive: the targeted VTuber returns to its owner's deck (shuffled, 8.3.6); every card and token attached to it
    /// is discarded (its Allies when it is the Active VTuber; its tokens and counters go with it).
    /// </summary>
    Revive,

    /// <summary>
    /// "Trigger Jolt on a VT you control", "trigger your Active VT's Negative effect", "trigger the Positive effect of a
    /// Negative VT": the chosen VTuber's lines behind that keyword (<see cref="VCardInstruction.Token"/>) are queued as
    /// if the keyword's own condition held; everything else on those lines (conditions, costs, coins) still applies.
    /// </summary>
    TriggerKeyword,

    /// <summary>
    /// [cards3] 8.3.4 Cancel: "cancel its effect then discard it" (Reaper), "to cancel theirs", "to cancel the Reinforcement":
    /// the card whose play the effect answers is discarded without triggering its effect (it still counts as played).
    /// </summary>
    CancelAnswered,

    /// <summary>
    /// [cards3] 4.6.1 Immediate: "play this as a copy of it immediately" (Doppelganger) - the source card becomes a copy of
    /// the answered card and its effect triggers at once for the source's controller.
    /// </summary>
    CopyAnswered,

    /// <summary>[cards3] "that VT does not Lock and cannot be Locked this turn": the Lock it answers is undone and barred.</summary>
    CancelLock,

    /// <summary>[cards3] "Generate(1) at the start of your next turn": Mana that arrives with the controller's next turn (8.1).</summary>
    GenerateNextTurn,

    /// <summary>[cards3] "return an Ally you control to your hand" (8.2.11.1): an Ally attached to one of your VTubers.</summary>
    ReturnAllyToHand,

    /// <summary>[cards3] "discard this Ally": the source Ally leaves its VTuber for the discard pile (its host is kept as "this VT").</summary>
    DiscardThisAlly,

    /// <summary>[cards3] "stop them from moving" (Restraining Order): the move or swap the window answers does not happen.</summary>
    StopEvent,

    /// <summary>[cards3] "you may move it to a different spot or VT you control" (Let's Play): the status just applied moves.</summary>
    MoveStatus,

    /// <summary>[cards3] "copy its effect and trigger it immediately" (Shift D, 4.6.1): the triggered Snap or Echo runs for you first.</summary>
    CopyTriggered,

    /// <summary>[cards3] "You cannot play another Reinforcement this turn": a turn-long restriction on the resolving player.</summary>
    NoMoreReinforcements,

    /// <summary>[cards3] "they must attempt that Crit again" (Swagger's Helmet): the Crit the window answers is flipped again.</summary>
    RepeatCrit,

    /// <summary>
    /// [cards3] A turn-long restriction (Havoc's "turn-long Effects", 8.1): "Your Opp. cannot trigger Snaps this turn" and the
    /// like - <see cref="VCardInstruction.Fact"/> names it (<see cref="VCardRestrictions"/>), <see cref="VCardInstruction.Side"/>
    /// whom it binds, <see cref="VCardInstruction.Amount"/> its number (a draw cap, extra cards).
    /// </summary>
    Restrict,

    /// <summary>
    /// [cards3] "This VT Corrupts your Mascot" (8.1 Corrupt): a Corrupt token on the VTuber the target names - the player's Active
    /// Mascot is Paired with it; one Corrupted VTuber per player; Corrupting a Corrupted or Paired one is +1 PL.
    /// </summary>
    Corrupt,

    /// <summary>[cards3] An Ally's "Must be attached to a Fire VT": a static rule on its host (<see cref="VCardInstruction.Filter"/>'s Element).</summary>
    AttachOnlyTo,

    /// <summary>[cards3] An Ally's "Your Opp's Active VT does not get elemental advantage from this VT" (the Shields, 4.3.1.2).</summary>
    DenyElementalAdvantage,

    /// <summary>
    /// [cards3] 8.2.2.5: "Move an Ally you control to a different VT you control" - an attached Ally of the player
    /// <see cref="VCardInstruction.Side"/> names goes to another VTuber that player controls (<see cref="VCardInstruction.Target"/>:
    /// which ones); <see cref="VCardInstruction.Fact"/> <c>this-ally</c> moves the card itself, <c>from-discard</c> attaches an
    /// Ally from the discard pile.
    /// </summary>
    MoveAlly,

    /// <summary>
    /// [v1] A standing effect that starts later or lasts longer than the instruction: "Your Opp. can only play one Support
    /// their next turn" - <see cref="VCardInstruction.Fact"/> names the restriction (<see cref="VCardRestrictions"/>),
    /// <see cref="VCardInstruction.Token"/> when it binds (<c>next-turn</c>, <c>this-turn</c>), <see cref="VCardInstruction.Side"/> whom.
    /// </summary>
    Standing,

    /// <summary>
    /// [choices5] "You and your Opp. Unlock a card", "You and your Opp. may search your deck for a Mascot": the instructions of
    /// <see cref="VCardInstruction.Alternatives"/>[0] for the resolving player, then for the opponent, each in their own words
    /// (their deck, hand and cards); the inner instruction's <see cref="VCardInstruction.Optional"/> asks each player. One player
    /// unable to does not stop the other.
    /// </summary>
    EachPlayer,

    /// <summary>[choices5] "shuffle the top card of your discard into your deck" (8.3.6).</summary>
    TopDiscardToDeck,

    /// <summary>[choices5] "return your Mascot to your hand" (8.2.11.1).</summary>
    ReturnMascotToHand,

    /// <summary>[choices5] "search your discard pile for a Mascot, reveal it, and return it to the top of your deck".</summary>
    DiscardPileToDeckTop,

    /// <summary>[choices5] "Return Opp's Ally to the top of their deck": an Ally attached to an opponent's VTuber (8.2.11.1).</summary>
    AllyToDeckTop,

    /// <summary>
    /// [choices5] "Remove 1 Decay token from an Opp's VT", "Remove a Bolster on a VT you control", "Remove all Food from a VT":
    /// up to <see cref="VCardInstruction.Amount"/> tokens of <see cref="VCardInstruction.Token"/> leave one VTuber the target
    /// names; it becomes "that VT", and the number removed is the tally.
    /// </summary>
    RemoveToken,

    /// <summary>
    /// [choices5] Status Effects (8.2.7.7) leave one VTuber: "remove a status effect affecting that VT" (one), "Remove all status
    /// effects affecting a VT you control" (all, its spot's too), "Remove up to 2 status effects attached to a VT"
    /// (<see cref="VCardInstruction.Any"/>: up to the amount, <see cref="VCardInstruction.Fact"/> <c>attached</c>: the VTuber's
    /// own tokens only).
    /// </summary>
    RemoveStatuses,

    /// <summary>[choices5] "Remove X status effects from your VT's or your board spots": one token per repetition, the player's own.</summary>
    RemoveOwnStatus,

    /// <summary>[choices5] "choose two: A, B, or C": the resolving player picks two different alternatives; they run in printed order.</summary>
    ChooseTwo,

    /// <summary>[choices5] "Discard any number of Mascots from your hand": none or more of the matching hand cards; the number is the tally.</summary>
    DiscardAnyFromHand,

    /// <summary>[choices5] "chooses one of their VT's", "may target a VT": one VTuber the target names, kept for "those VT's".</summary>
    ChooseVt,

    /// <summary>[choices5] "draw the top 2 cards of your discard pile": the newest cards of the pile into the hand, as draws (8.2.1.3).</summary>
    DrawFromDiscardTop,

    /// <summary>[choices5] "choose one at random to return to their deck": a random card of the hand, shuffled into its owner's deck.</summary>
    RandomHandToDeck,

    /// <summary>[choices5] "discard ... 1 card from your Opp's hand": a random card of the hidden hand, discarded.</summary>
    DiscardRandomFromHand,

    /// <summary>[choices5] "If your Opp. has an empty spot on their Backstage, ... that spot": the empty Backstage Spot the player picks.</summary>
    ChooseEmptySpot,

    /// <summary>[choices5] "Trigger a VT's High Tide effect", "trigger that VT's Chain", "Trigger up to 2 Surge effects you control as if your
    /// Opp. has 1 Point": the chosen cards' effect behind that head (<see cref="VCardInstruction.Token"/>: the gate, <c>Fact</c>: the
    /// printed head, <c>Amount</c>: the Points Surge reads, 0 the real ones; <c>Any</c>: any card, not only a VTuber), run after this one.</summary>
    TriggerEffect,

    /// <summary>[choices5] "then if you have less than 5 cards in your hand, draw 1 more card": <c>Amount</c> cards while the hand holds
    /// fewer than <see cref="VCardInstruction.Fact"/> (read when it resolves).</summary>
    DrawIfHandBelow,

    /// <summary>[choices5] "Move all Decay tokens on one of your Opp's VT's to one on their Backstage": every such token (<see
    /// cref="VCardInstruction.Token"/>) from one opposing VTuber the player picks to a different one on that player's Backstage.</summary>
    MoveTokens,

    /// <summary>[choices5] "remove a Burn from a spot": one such spot token (8.2.7.7) of either board, the spot kept for "the VT on that spot".</summary>
    RemoveSpotToken,

    /// <summary>[choices5] "discard up to 3 cards from the top of your deck": the player says how many.</summary>
    MillUpTo,

    /// <summary>[choices5] "return a VT you control to your hand": its lowest form to the hand; the forms above it, its Allies and its
    /// tokens to the discard pile (a card clarification; 8.2.11.2). An emptied Active Spot is filled afterwards (1.1.0.5).</summary>
    ReturnVtToHand,

    /// <summary>[choices5] "+1 PL to a VT you control and move it to an empty spot": the effect's subject to an empty spot of its board.</summary>
    MoveItToEmptySpot,

    /// <summary>[choices5] "Move your Active VT to an empty spot on your Backstage": the subject "that VT" names afterwards.</summary>
    MoveActiveToBackstage,

    /// <summary>[choices5] "Move a VT you control to your Active spot": a Backstage VTuber into the empty Active Spot.</summary>
    MoveToActive,

    /// <summary>[choices5] "return your last discarded Ally to your hand": the topmost card of the discard pile that matches
    /// <see cref="VCardInstruction.Filter"/>; the card "The returned Ally" names.</summary>
    ReturnLastDiscarded,

    /// <summary>[choices5] "The taken card cannot be played until after combat": the card the effect named, until the next combat ends.</summary>
    NoPlayUntilCombat,

    /// <summary>[choices5] "Each player chooses a VT they control", "Ikamaru's ... that VT": one VTuber the target names, chosen by
    /// <see cref="VCardInstruction.Chooser"/>; it is the effect's subject ("that VT") afterwards.</summary>
    ChooseSubject,

    /// <summary>[choices5] "you may discard 1 Support from your hand and remove Submerge from that VT": the discard (a Support:
    /// <see cref="VCardInstruction.Filter"/>) pays for removing one <see cref="VCardInstruction.Token"/> from the subject.</summary>
    DiscardToRemove,

    /// <summary>[choices5] "Swap all status effects affecting 2 VT's": the VTubers' own status tokens change places; spot tokens stay.</summary>
    SwapStatuses,

    /// <summary>[choices5] "-1 PL to 2 VT's your Opp. controls that are adjacent and the same element": one pair the player picks of
    /// two adjacent Backstage VTubers (8.3.5) of one Element, both hit by <c>Amount</c>.</summary>
    AdjacentPair,

    /// <summary>[choices5] "For each VT you control with at least 1 attached Ally, Crit: +1 PL to that VT": one coin for each VTuber
    /// the target names, each success hits its own VTuber by <c>Amount</c>.</summary>
    CritForEach,

    /// <summary>[choices5] "If this VT is on your Backstage, you may store up to 3 coins after combat." (a Lock effect): remembered on
    /// this VTuber until after the next combat; in its own After Combat step (7.4.2.3 order), only while it is on a Backstage spot,
    /// 0 to min(<c>Amount</c>, Coins) Coins are kept through the After Combat Coin discard, on top of the standing "Store 1 Coin".</summary>
    StoreCoinsUpTo,

    /// <summary>[choices5] "Greed(2): Remove a status effect or +1 PL to a VT you control that is Buffed.": Greed triggers the whole
    /// effect once per X cards discarded (8.1), so the choice between <see cref="VCardInstruction.Alternatives"/> is made once per trigger,
    /// one after the other, each judged on the board as it then is (only alternatives that can do something are offered).
    /// <c>Count</c> is the Greed triggers.</summary>
    ChoicePerTrigger,

    /// <summary>[choices5] "If this VT participates in combat, return an attached Ally to your hand instead of discarding it after
    /// combat": remembered on this VTuber until after the next combat; if it is the Active VTuber of that combat, one of its Allies goes to
    /// the hand instead of the discard pile (7.4.1.1), the owner choosing when it has several (the lead's reading).</summary>
    AllyReturnAfterCombat,

    /// <summary>[choices5] "While that VT is Submerged this way, -1 PL to 2 VT's your Opp. controls when that VT moves.": remembered on
    /// "that VT" until it is no longer Submerged (the lead's reading); each move of it to another spot runs
    /// <see cref="VCardInstruction.Alternatives"/>[0] once for the player who resolved the card.</summary>
    SubmergedMoveWatch,

    /// <summary>[choices5] "You may use it to evolve a PL9 VT you played this turn. If you do, only draw 1 card when evolving that VT.":
    /// the card the search found evolves one such VTuber by this effect (the lead's reading: allowed although it was played this turn;
    /// the evolution draws <c>Amount</c>; every other evolution rule and event stays).</summary>
    EvolveWithFound,

    /// <summary>[choices5] "Search your deck for 2 Supports of different subtypes": one Support after the other, each of a subtype not
    /// taken yet; the deck is shuffled after (8.3.6). The cards found are remembered.</summary>
    SearchDifferentSubtypes,

    /// <summary>[choices5] "Your Opp. may search their deck for a Support of a subtype you did not search for": the opponent may take one
    /// Support of a subtype none of the remembered cards has.</summary>
    OpponentSearchOtherSubtype,

    /// <summary>[choices5] "Reveal the top 2 cards of you and your Opp's deck": both players' top cards, revealed to both (remembered).</summary>
    RevealBothTop,

    /// <summary>[choices5] "You may discard 1 of your Opp's cards or draw 1 of yours": one question over the revealed cards - an
    /// opponent's one to discard, one of the player's own to draw, or nothing (the lead's reading).</summary>
    DiscardTheirsOrDrawMine,

    /// <summary>[choices5] "Shuffle the rest back in their owner's decks": both decks are shuffled.</summary>
    ShuffleBothDecks,

    /// <summary>[choices5] "Swap the position of 2 attached Allies you control": two Allies on two different VTubers change hosts; both
    /// are moved and attached (8.2.2.5, 8.2.3.3), one <c>pair:{a}:{b}</c> option per such pair (the lead's reading).</summary>
    SwapAttachedAllies,

    /// <summary>[choices5] "Discard up to 3 attached Allies you control": the hosts are remembered, each once (the lead's reading).</summary>
    DiscardAlliesUpTo,

    /// <summary>[choices5] "+2 PL to each VT you discarded an Ally from": each remembered host still on the board.</summary>
    PowerLevelToTouched,

    /// <summary>[choices5] "You may remove up to 2 Exalt tokens from your Opp's VT's": one option per token; the VTuber each came from
    /// is remembered once per token.</summary>
    RemoveExaltUpTo,

    /// <summary>[choices5] "For each Exalt token removed this way, -1 PL to those VT's and Generate(1)": per token, -1 PL to the VTuber it
    /// came from and one Generate (the lead's reading).</summary>
    ExaltPayback,

    /// <summary>[choices5] "Target all VT's you control": every one of them is targeted and remembered in board order.</summary>
    TargetAllOwn,

    /// <summary>[choices5] "For each VT you targeted this way, you may Crit: On success, X. On fail, Y.": per remembered VTuber in order,
    /// a Yes/No, one coin, then <see cref="VCardInstruction.Alternatives"/>[0] or [1] with that VTuber as "that VT".</summary>
    MayCritEachTouched,

    /// <summary>[choices5] "You may remove a status effect on this VT or Crit: Draw 1 card", "Coin Pile or Crit: Draw 1 card": one
    /// question - the first half (one option per status effect when it removes one), "Crit" (one coin; on success the second half,
    /// <see cref="VCardInstruction.Alternatives"/>[1]) and, with "may", nothing.</summary>
    OrCrit,

    /// <summary>[choices5] "remove a status effect on this VT": one token of one status effect on the VTuber the target names
    /// (8.2.7.7), the first half of <see cref="OrCrit"/>.</summary>
    RemoveStatusOn,

    /// <summary>[choices5] "Return an adjacent PL10 VT to your deck": only the top form goes, shuffled into its owner's deck; the form
    /// below keeps the spot (the lead's reading, <c>ReturnTopForm</c>). Only VTubers with a lower form are offered.</summary>
    ReturnTopForm,

    /// <summary>[choices5] "If your Opp. evolved a VT last turn, return that card to their deck": one of the opponent's VTubers whose
    /// top card evolved in the opponent's last turn, its top form returned (<c>ReturnTopForm</c>).</summary>
    ReturnEvolvedLastTurn,

    /// <summary>[choices5] "That adjacent VT cannot evolve until your Opp. plays a Mascot or until after combat": a bar on that VTuber.</summary>
    NoEvolveUntilMascotOrCombat,

    /// <summary>[choices5] "put the rest back on top in any order": the revealed or looked-at cards left go back on top in the order the
    /// player gives (one ordering question, <see cref="DecisionRequest.RequiresOrdering"/>; with one card or none, no question).</summary>
    RevealedOrderTop,

    /// <summary>[choices5] "you may put them both on top or bottom in any order": one question - the place and the order together
    /// (<c>top:{a}:{b}</c>, a above b).</summary>
    RevealedPlaceAndOrder,

    /// <summary>[choices5] "return the rest to the top or bottom of your deck": one answer for all the revealed cards left, which
    /// keep their revealed order (the card prints no "in any order").</summary>
    RevealedRestTopOrBottom,

    /// <summary>[choices5] "For every Burn token on your Opp's board, Generate(1) (Max: Generate(3))": one Generate of <c>Amount</c> per
    /// counted thing (<see cref="VCardInstruction.Count"/>), at most as many as <see cref="VCardInstruction.Fact"/> ("1:3") allows; the tally keeps how many.</summary>
    GenerateEach,

    /// <summary>[choices5] "Return up to 2 cards with Snap from your discard pile to your deck": up to <c>Amount</c> such cards, shuffled in.</summary>
    ShuffleUpToFromDiscard,

    /// <summary>[choices5] "Swap the position of 2 of your VT's that are different elements": one pair of own VTubers of two Elements
    /// the player picks (<c>pair:</c> options), through the move windows; both are "a VT that moved this way".</summary>
    SwapPair,

    /// <summary>[choices5] "You may swap the position of all VT's you control once": swaps pair by pair, each VTuber in at most one,
    /// until the player answers "done" or no pair is left; one move window per swap.</summary>
    SwapEachOnce,

    /// <summary>[choices5] "you cannot swap your VT's again until after combat": a bar on the player's swaps that the next combat ends.</summary>
    NoSwapUntilCombat,

    /// <summary>[choices5] "Swap an attached Ally you control with a different Ally from your hand": the attached one to the hand, the hand
    /// one attached to its VTuber in its place - not played (no Support Limit, no play event), Unlocked, attached (8.2.3.3).</summary>
    SwapAllyFromHand,

    /// <summary>[choices5] "trigger a Snap": the Snap effect (<see cref="VCardInstruction.Fact"/>: the label) of another card the
    /// player controls on the board, run after this one.</summary>
    TriggerLabelled,

    /// <summary>[choices5] "Discard up to 2 other PL8 VT's you control": VTubers the target names, discarded; the number discarded is the tally.</summary>
    DiscardVtsCounted,

    /// <summary>[v1] "That Mascot cannot be played this turn", "That VT cannot be Locked this turn", "You cannot play a VT in that
    /// spot this turn": a bar on the card or spot an earlier instruction of the line named (<see cref="VCardInstruction.Fact"/>).</summary>
    ThatBar,

    /// <summary>[v1] "return all PL10 VT's on the board back to their deck": both boards (8.2.11.2).</summary>
    ReturnAllPl10,

    /// <summary>[v1] "Discard the highest PL VT you control": ties picked by the resolving player (the lead's reading, r1223).</summary>
    DiscardHighestVt,

    /// <summary>[v1] "that VT" of "If you triggered Fuel this turn": a VT whose Fuel triggered this turn (Subject afterwards).</summary>
    ChooseFueledVt,

    /// <summary>[v1] "move a VT you control to an empty spot" (8.2.2.2): the VT, then the empty spot of its player's board.</summary>
    MoveToEmptySpot,

    /// <summary>[v1] "Shuffle 1 card from your hand into your deck" (8.3.6): the player picks it, only they see which.</summary>
    HandToDeck,

    /// <summary>[v1] "both players may discard up to 3 cards from their hand and draw the same amount": each player, the active one
    /// first (the lead's decision, r1223), up to <see cref="VCardInstruction.Amount"/>.</summary>
    BothDiscardDraw,

    /// <summary>[v1] "Target an empty spot on your Opp's Backstage": the spot the next instruction names as "that spot".</summary>
    TargetSpot,

    /// <summary>[v1] "Target a VT or Mascot your Opp. controls, that card's Passives do not trigger their effects until the end of
    /// your Opp's next turn."</summary>
    Silence,

    /// <summary>[final] "Undertow the attached Ally" (8.1 Undertow): the card the event named, an opponent's Unlocked card with Lock, is
    /// forced into a Locked state without its Lock effect.</summary>
    UndertowSubject,

    /// <summary>[final8] D.A.D.: "Each player chooses a Backstage VT they control and take turns flipping a coin, starting with the Active
    /// player. +1 PL to those VT's for every heads flipped by that player." - both choices first, then one coin each (not a Crit).</summary>
    FlipForChosen8,
}

/// <summary>A card filter for a search (8.2.1): kinds, and optionally a level, an element or a subtype.</summary>
/// <param name="Kinds">The card kinds that match.</param>
/// <param name="Level">Only VTubers of this printed level.</param>
/// <param name="Element">Only this Element.</param>
/// <param name="Subtype">Only Supports of this subtype (other kinds in <paramref name="Kinds"/> still match as kinds).</param>
/// <param name="SameSubtypeAsSubject">"a Support of the same subtype" as the card the effect discarded before.</param>
/// <remarks>
/// <c>EvolvesFromBackstage</c>: "a Fire VT that evolves from one on your Backstage" - a VTuber whose lower form (its
/// <c>EvolvesFrom</c>) is a card on the searching player's Backstage. [cards3] <c>SameSubtypeAsAnswered</c>: "a Support
/// from your hand of the same subtype" as the card whose play the effect answers (Pool Party Droid).
/// </remarks>
/// <remarks>[choices5] <c>SameElementAsActive</c>: the searching player's Active VTuber's Element; <c>SameKindAsSubject</c>: the card
/// kind of the card the effect discarded last ("the same card type as the discarded card"); <c>SameKindAsOwnMilled</c>: of the last
/// card the player discarded from their own deck ("the card you discarded"); <c>SameSubtypeAsFound</c>: the Support subtype of the
/// card the effect searched out ("a Support of the same subtype").</remarks>
public sealed record VCardCardFilter(IReadOnlyList<VCardCardKind> Kinds, int? Level = null, string? Element = null,
    VCardSupportSubtype? Subtype = null, bool SameSubtypeAsSubject = false, bool EvolvesFromBackstage = false,
    bool SameSubtypeAsAnswered = false, bool SameElementAsActive = false, bool SameKindAsSubject = false,
    bool SameKindAsOwnMilled = false, bool SameSubtypeAsFound = false, string? Label = null);

/// <summary>One instruction of a line.</summary>
/// <param name="Kind">What it does.</param>
/// <param name="Text">The printed clause, for prompts and the log; never rebuilt from fragments.</param>
/// <param name="Amount">The printed number (cards, PL, Mana, Coins, token count).</param>
/// <param name="Target">The VTubers it names, if any.</param>
/// <param name="Side">Whose deck, hand or Mascot.</param>
/// <param name="Optional">4.5.2.7: "may"/"can" - the resolving player is asked.</param>
/// <param name="Token">For <see cref="VCardInstructionKind.Token"/>/<see cref="VCardInstructionKind.SpotStatus"/>: the token kind.</param>
/// <param name="Filter">For searches and filtered discards.</param>
/// <param name="Times">"twice": the instruction runs this many times.</param>
/// <param name="Count">"for each ...": the amount is multiplied by this count.</param>
/// <param name="Private">For <see cref="VCardInstructionKind.RevealTop"/>: "look at" (only the resolving player sees them).</param>
/// <param name="Any">"any Supports": zero or more of the matching cards (the player chooses).</param>
/// <param name="Rest">"the rest" / "the last 1": every revealed card still waiting.</param>
/// <param name="Chooser">Who decides: the resolving player, or the opponent ("Your Opp. chooses ...").</param>
/// <param name="Alternatives">For <see cref="VCardInstructionKind.Choice"/>: the instruction lists to choose between.</param>
/// <param name="Occupied">For <see cref="VCardInstructionKind.SpotStatus"/>: "any spot a VT is on" - only a spot a VTuber stands on.</param>
/// <param name="Mirror">[cards3] "Your Opp. may swap the position of 2 of their VT's": the opponent resolves the instruction as
/// "you" (asked, choosing, their VTubers, deck and hand).</param>
/// <param name="Fact">[cards3] For <see cref="VCardInstructionKind.Restrict"/>: the restriction (<see cref="VCardRestrictions"/>); for
/// <see cref="VCardInstructionKind.Corrupt"/>: <c>this-mascot</c> when the card Corrupts "this Mascot".</param>
public sealed record VCardInstruction(
    VCardInstructionKind Kind,
    string Text,
    int Amount = 0,
    VCardTarget? Target = null,
    VCardSide Side = VCardSide.You,
    bool Optional = false,
    string? Token = null,
    VCardCardFilter? Filter = null,
    int Times = 1,
    VCardCount? Count = null,
    bool Private = false,
    bool Any = false,
    bool Rest = false,
    VCardSide Chooser = VCardSide.You,
    IReadOnlyList<IReadOnlyList<VCardInstruction>>? Alternatives = null,
    bool Occupied = false,
    string? Fact = null,
    bool Mirror = false);

/// <summary>One period-separated effect (4.5.2.3).</summary>
/// <param name="Text">The printed sentence, verbatim.</param>
/// <param name="Gates">Keyword gates that must hold (or, for Grow/Havoc/Aftershock, that delay it).</param>
/// <param name="Condition">An "If ..." condition (1.1.0.3).</param>
/// <param name="Steps">Comma-chained instructions: each one is a condition for the next (4.5.2.2).</param>
/// <param name="OnFail">"Crit: On success, X. On fail, Y.": the instructions of a failed flip.</param>
/// <param name="Continues">
/// The sentence prints no keyword of its own and follows one that did ("Invoke(1): -1 PL to this VT. +1 PL to 3
/// Backstage VT's you control."): it belongs to that keyword's effect and runs only when that keyword triggered -
/// its cost paid once, its coin flipped once (a following "If both fail"/"For each fail" reads that flip; any other
/// sentence after a Crit runs on a success, 8.1 Crit's default). A delayed keyword (Grow, Havoc, Aftershock) takes
/// these sentences along to the turn it fires on.
/// </param>
/// <param name="ConditionFirst">[cards3] The condition is printed before a delayed keyword ("If ..., Havoc: ..."): it is read when
/// the effect triggers, and the delayed line runs without reading it again.</param>
public sealed record VCardLine(
    string Text,
    IReadOnlyList<VCardGate> Gates,
    VCardCondition? Condition,
    IReadOnlyList<VCardInstruction> Steps,
    IReadOnlyList<VCardInstruction>? OnFail = null,
    bool Continues = false,
    bool ConditionFirst = false);

/// <summary>A card's printed effect read completely: every ability the rules run for it.</summary>
public sealed record VCardProgram(string CardId, IReadOnlyList<VCardAbility> Abilities)
{
    /// <summary>The abilities with one trigger.</summary>
    public IEnumerable<VCardAbility> With(VCardTrigger trigger) => Abilities.Where(ability => ability.Trigger == trigger);
}

/// <summary>
/// The reader's verdict on one card: a complete program, or a refusal with its reason - never half (VD6).
/// </summary>
/// <param name="CardId">The card.</param>
/// <param name="Program">The program when every sentence was read; null when refused.</param>
/// <param name="Reason">Why it was refused: a stable reason code (<see cref="VCardRefusal"/>).</param>
/// <param name="Sentence">The first sentence the reader could not read, verbatim, or null.</param>
/// <param name="Keyword">The keyword the refusal is about, when it is one (e.g. <c>Invoke</c>), or null.</param>
public sealed record VCardReading(string CardId, VCardProgram? Program, string? Reason, string? Sentence, string? Keyword)
{
    /// <summary>True when the card's printed effect runs.</summary>
    public bool Supported => Program is not null;
}

/// <summary>Stable refusal reason codes. The client contract names them; the coverage report groups by them.</summary>
public static class VCardRefusal
{
    public const string NotARule = "not-a-rule";
    public const string MaybeRule = "maybe-rule";
    public const string NoEffectType = "no-effect-type";
    public const string Reinforcement = "reinforcement-speed";
    public const string UnsupportedKeyword = "keyword";
    public const string UnreadSentence = "sentence";
    public const string UnsupportedPassive = "passive-trigger";
    public const string UnsupportedStatic = "static-effect";
}
