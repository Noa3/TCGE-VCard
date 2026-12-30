// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>
/// One card of the printed VCard catalogue, as the official card database records it.
/// </summary>
/// <remarks>
/// <para>
/// <b>One entry per card type, not per printing.</b> The browser lists first-edition and unlimited
/// art, collector ranks (god rare, box topper, promo) and secret-rarity repeats as separate rows;
/// 1 645 of those rows are <see cref="VCardCatalog"/>'s input but <b>972</b> cards are its output.
/// Behaviour keys on the identity, so a card cannot have two rules depending on which foil a player
/// happens to own - the usual split between printings and types.
/// </para>
/// <para>
/// <b><see cref="TextKind"/> gates the reader.</b> The source field carries the *printed* text, and
/// on PL9/PL10 evolutions and promos that text is flavour or product prose, not a rule. Measured
/// over the whole corpus: 530 `rule`, 423 `flavor`, 19 `maybe-rule`. Only <see cref="VCardTextKind.Rule"/>
/// may be parsed into effects; <see cref="VCardTextKind.MaybeRule"/> is a written-down human review
/// list, and treating either of the others as rules would invent a game nobody plays.
/// </para>
/// </remarks>
public sealed record VCardCard
{
    /// <summary>Stable id, e.g. <c>vcard:rs-001</c>. Part of replay compatibility.</summary>
    public required string Id { get; init; }

    /// <summary>The name as printed.</summary>
    public required string Name { get; init; }

    /// <summary>The publisher's clarifications of the card's text, as printed in the catalogue (none: empty).</summary>
    public IReadOnlyList<string> Clarifications { get; init; } = [];

    /// <summary>Who drew the card, as the catalogue credits them; null where it names nobody.</summary>
    public string? Artist { get; init; }

    /// <summary>The set's display name, e.g. <c>Rising Stars</c>.</summary>
    public required string Set { get; init; }

    /// <summary>The set's short code, e.g. <c>RS</c>.</summary>
    public required string SetCode { get; init; }

    /// <summary>
    /// The collector number, or null where the source prints none (some promos and box toppers).
    /// </summary>
    /// <remarks>
    /// Not unique and not usable as an identity: the corpus contains numbers up to 47 474 and 104
    /// rows without one at all. It is metadata for a collection view, nothing more.
    /// </remarks>
    public string? CollectorNumber { get; init; }

    /// <summary>What kind of card this is - VT, Mascot, Support or World.</summary>
    public required VCardCardKind Kind { get; init; }

    /// <summary>
    /// The printed power level of a VT: 8, 9 or 10. Always null for Mascots, Supports and Worlds.
    /// </summary>
    /// <remarks>
    /// Null is not "unknown" for those kinds: the rulebook gives them no power level at all, and a
    /// Mascot carrying one would make a Mascot look fightable. The catalogue refuses the
    /// contradiction at load time rather than letting a rules module discover it at the table.
    /// </remarks>
    public int? PowerLevel { get; init; }

    /// <summary>The element, or null for a Neutral card.</summary>
    public string? Element { get; init; }

    /// <summary>
    /// The element this card is strong against, as the corpus records it - or null.
    /// </summary>
    /// <remarks>
    /// <b>Not the same answer as the rule.</b> Rule 4.3.1.1 states an element ring, and 81 of the
    /// 972 cards disagree with it (see <c>docs/research/vcard/rules/EXTRACTION.md</c>, open question
    /// 1). The module follows the ring; this field is stored so the disagreement stays visible and
    /// checkable instead of being silently dropped. A Mascot's value is meaningless - Mascots do not
    /// fight - which is part of why the deviation is a data question.
    /// </remarks>
    public string? Strength { get; init; }

    /// <summary>The element that beats this card, as the corpus records it - or null.</summary>
    /// <remarks>
    /// Unlike <see cref="Strength"/> this agrees with the ring on every card that has it (0
    /// mismatches measured), which is the strongest hint that the deviations are a strength-column
    /// issue rather than a different rule.
    /// </remarks>
    public string? Weakness { get; init; }

    /// <summary>The printed text, verbatim - or null when the card prints none.</summary>
    public string? Text { get; init; }

    /// <summary>What <see cref="Text"/> actually is. Only <c>Rule</c> may be parsed.</summary>
    public required VCardTextKind TextKind { get; init; }

    /// <summary>
    /// For a PL9/PL10 VT: the id of the lower stage it evolves from, inside the same set.
    /// </summary>
    /// <remarks>
    /// An evolution must be the same VTuber with a matching set symbol (rule 4.1.1.3h), so the link
    /// never crosses sets. Null for a PL8 base, a Mascot, a Support and a World.
    /// </remarks>
    public string? EvolvesFrom { get; init; }

    /// <summary>
    /// The VTuber this card belongs to, shared by a Mascot and the VTuber line it depicts.
    /// </summary>
    /// <remarks>
    /// <b>This is what makes Mascot Pairing computable.</b> Rule 4.1.2.6a pairs a Mascot with the
    /// VTuber "shown in the top right of the Active Mascot card", which no field records directly - but
    /// the source gives both cards the same personality, and 4.1.2.6b adds that they must share a set.
    /// Measured before relying on it: 212 of 212 playable Mascots and 636 of 636 playable VTubers carry
    /// a personality, 195 groups resolve to one VTuber name, and the remaining 17 are evolution lines
    /// whose stages carry different names of the same person - which 4.1.2.6a covers by saying "or any
    /// evolutions of that VTuber". Null for the 42 Worlds and 11 Supports that print none.
    /// </remarks>
    public string? PersonalityId { get; init; }

    /// <summary>
    /// Whether at least one printing of this card is tournament-playable.
    /// </summary>
    /// <remarks>
    /// The source marks playability per printing, and collector ranks are not playable: god rares,
    /// box toppers and most promos. A card the deck builder offers must have one playable printing,
    /// or a legal-looking deck becomes unplayable at the table.
    /// </remarks>
    public required bool Playable { get; init; }

    /// <summary>Every printing of this card the source lists.</summary>
    public required IReadOnlyList<VCardPrinting> Printings { get; init; }

    /// <summary>
    /// The printing a card face should use when the caller does not care which one: the unlimited
    /// edition if it exists, otherwise the first edition.
    /// </summary>
    public VCardPrinting CanonicalPrinting =>
        Printings.FirstOrDefault(p => p.Edition == "unlimited") ?? Printings[0];
}

/// <summary>What kind of card a definition is.</summary>
/// <remarks>
/// Closed on purpose: a new kind is a rules change, not a data variation. An unknown bucket in the
/// source is a load failure rather than a new enum member invented at runtime.
/// </remarks>
public enum VCardCardKind
{
    /// <summary>A VTuber - PL8, PL9 or PL10, the only kind that fights.</summary>
    Vt = 0,

    /// <summary>A Mascot: one per player, grants power-level bonuses, never fights.</summary>
    Mascot = 1,

    /// <summary>A Support: Boost, Reinforcement or Ally.</summary>
    Support = 2,

    /// <summary>A World: one shared spot, replaced by the next one played.</summary>
    World = 3,
}

/// <summary>What a card's <see cref="VCardCard.Text"/> actually contains.</summary>
public enum VCardTextKind
{
    /// <summary>Printed rules text: the only value a reader may parse.</summary>
    Rule = 0,

    /// <summary>Probably a rule, but structurally unexpected - a human decides before it is parsed.</summary>
    MaybeRule = 1,

    /// <summary>Flavour text. Carries no rule.</summary>
    Flavor = 2,

    /// <summary>The card prints no text.</summary>
    None = 3,
}

/// <summary>One printing of a card: an edition plus the rarity bucket it was printed in.</summary>
/// <param name="Edition">The source's edition key: <c>unlimited</c> or <c>firstEdition</c>.</param>
/// <param name="Rarity">The source's bucket, e.g. <c>UNCOMMON</c>, <c>GOD_RARE</c>, <c>BOX_TOPPER</c>.</param>
/// <param name="Art">
/// The URL the official site handed out for this printing, or null. Never a constructed path: at
/// least one first-edition file is a <c>.jpeg</c> while its unlimited sibling is a <c>.png</c>.
/// </param>
/// <param name="Playable">Whether this printing is tournament-playable.</param>
/// <param name="Collectible">Whether this printing is collectible.</param>
public sealed record VCardPrinting(
    string Edition,
    string Rarity,
    string? Art,
    bool Playable,
    bool Collectible);
