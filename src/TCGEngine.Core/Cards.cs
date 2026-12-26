// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;

namespace TCGEngine.Core;

/// <summary>Well-known zones. Games may add their own zone kinds through the rules module.</summary>
public enum ZoneKind
{
    Library = 0,
    Hand = 1,
    Battlefield = 2,
    Graveyard = 3,
    Exile = 4,
    CommandZone = 5,
    Stack = 6,
    OutsideTheGame = 7,

    /// <summary>
    /// One creature-slot zone, addressed by <see cref="ZoneId.Slot"/>. A game that counts them has five in
    /// its main mode and three in its quick one, and none of them are the same zone.
    /// </summary>
    MonsterZone = 8,

    /// <summary>The Single Field Zone. Cards that occupy the whole field go here.</summary>
    FieldZone = 9,

    /// <summary>One Spell &amp; Trap Zone, addressed by <see cref="ZoneId.Slot"/>. Five or three.</summary>
    SpellTrapZone = 10,

    /// <summary>
    /// The extra field zone: one zone outside the counted ones, where a card summoned from the
    /// separate deck lands in the main mode. The quick mode has no such zone at all.
    /// </summary>
    ExtraMonsterZone = 11,

    /// <summary>
    /// The separate deck beside the main one. Not a library: its contents are known to its owner, and
    /// "put a card from it onto the field" is a move, not a draw. The game that has it gives every
    /// player fifteen cards of their own there, not one shared deck.
    /// </summary>
    ExtraDeck = 12,

    /// <summary>Banished cards. A graveyard nothing can be played from again.</summary>
    Banished = 13,

    /// <summary>Cards set aside before the duel, drawn from in a side-deck swap.</summary>
    SideDeck = 14,

    // ---- Leader card game zones (one module) ----
    //
    // Appended, never renumbered: every value above keeps its numeric identity, so a snapshot,
    // a replay or a saved match written before this block still reads back the same zones. That
    // is the whole reason a new game adds values here rather than replacing the enum.

    /// <summary>
    /// The Leader Area: the Leader Card, face-up, for as long as the match runs.
    /// </summary>
    /// <remarks>
    /// Its own zone and not <see cref="CommandZone"/> because the two kinds of leader are
    /// different things that happen to both live at the table: one kind is removed from the
    /// game when it dies, and a Leader Card stays where it is and is fought over for the rest of
    /// the match. One zone for both would have to pick one of those behaviours, and the game that
    /// did not get its own would silently play the other's.
    /// </remarks>
    LeaderZone = 15,

    /// <summary>
    /// The Battle Area: the Battle Cards a player has in play, in Active and Rest Mode.
    /// </summary>
    /// <remarks>
    /// Not <see cref="Battlefield"/>. That zone implies summoning sickness - the core stamps
    /// <c>TurnEnteredPlay</c> when a card moves onto it - and this game has no such rule: an
    /// official rule states that "Battle Cards can attack in the same turn that they're played".
    /// Reusing the battlefield would have had the core stamp a restriction the game's rules then
    /// have to spend a second rule undoing.
    /// </remarks>
    BattleZone = 16,

    /// <summary>One Combo Area: cards whose Combo Power adds to the battle they are in.</summary>
    ComboZone = 17,

    /// <summary>
    /// The Energy Area: the energy cards a player has charged, in Active and Rest Mode.
    /// </summary>
    /// <remarks>
    /// A zone of cards rather than a counter, because energy is physical in this game: a player
    /// pays by switching energy cards to Rest Mode, so how much a player has left to spend, and
    /// how they are laid out, is something a client has to be able to see.
    /// </remarks>
    EnergyZone = 18,

    /// <summary>
    /// The Drop Area: Battle Cards knocked out, and Extra Cards spent.
    /// </summary>
    /// <remarks>
    /// Not <see cref="Graveyard"/>. A graveyard can be searched and cards can return from it; a
    /// Drop Area is where a KO'd card stays for the rest of the game. The two games disagree about
    /// whether a card in that pile is still reachable, so the zone says which question is being
    /// asked.
    /// </remarks>
    DropZone = 19,

    /// <summary>
    /// The Unison Area: the one Unison Card a player has in play, with its markers.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Its own area, because a Unison Card is not a Battle Card.</b> The official rules are
    /// explicit: "Unison Cards are played to a new area: the Unison Area. Only one Unison Card can be
    /// played in your Unison Area at a time." It is attacked differently, it cannot combo
    /// defensively ("for Unison Cards, the Defense Step is skipped"), and it leaves play when its
    /// markers run out rather than when it loses a comparison. None of that is a Battle Card with
    /// different numbers.
    /// </para>
    /// <para>
    /// The cards stacked underneath it share this zone rather than having one each, because the
    /// rule is about the stack: "place a Unison Card from your hand under the Unison Card in play
    /// if they both have the same card number ... add a marker to the Unison Card in play." Only the
    /// top card is in play; the others are held, and the area is what says so.
    /// </para>
    /// </remarks>
    UnisonArea = 21,

    /// <summary>
    /// The Life Area: the face-down life cards a player takes damage with.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The reason this game does not have a life total.</b> A player starts with eight face-down
    /// cards and takes one per point of damage, and is defeated when the area is empty. The core
    /// holds one number for a player's score; here that number is how many cards are left in a
    /// hidden zone, and <c>IsPublic</c> answers "how many", never "which cards".
    /// </para>
    /// <para>
    /// It is not <see cref="Library"/> either. Both hold face-down cards, but the top of a library
    /// is drawn and the top of a life card is taken as damage - two different operations on two
    /// different things, and a shared zone would have to answer "which one is this" for every
    /// caller that touched either.
    /// </para>
    /// </remarks>
    LifeZone = 20,

    // ---- Base and soul zones (one module) ----
    //
    // Appended, never renumbered, for the same reason as the block above: a snapshot or a replay
    // written before these values existed keeps reading the zones it was written with.

    /// <summary>
    /// A player's base: the area where creatures, structures and gears are deployed and
    /// used. One per player, and the area an attack is aimed at.
    /// </summary>
    /// <remarks>
    /// Counted as a field by the core so <c>TurnEnteredPlay</c> is stamped on deploy: the
    /// Overloaded Pals rule has to tell the Pal placed most recently from one that has stood
    /// there for turns, and that timestamp is the only record of it.
    /// </remarks>
    Base = 21,

    /// <summary>
    /// A player's soul deck: the ten soul cards a player brings, drawn down over the
    /// game. Not a library - its cards are never drawn and its order is not tracked.
    /// </summary>
    SoulDeck = 22,

    /// <summary>
    /// A player's soul area: the souls that pay card costs. The cards sit there in the
    /// stand or rest state, which is exactly what "pay two souls" rests.
    /// </summary>
    SoulArea = 23,

    // ---- Active and bench zones (one module) ----
    //
    // Appended, never renumbered, for the same reason as the blocks above: a snapshot, a replay or
    // a saved match written before these values existed keeps reading the zones it was written
    // with. A new game adds values here; it never replaces or reorders the enum.

    /// <summary>
    /// The Active Spot: the one creature a player has in front of them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Not <see cref="Battlefield"/>.</b> The game has no summoning sickness - an Attack comes
    /// from the Active this turn or never - and the core stamps "arrived this turn" onto anything
    /// that moves onto a battlefield, which is a restriction this game does not have. More
    /// importantly, a creature in play is in a named position, and the rules are about positions:
    /// "the player whose creature was Knocked Out chooses a new Active from the Bench", and Retreat
    /// is a move between two of them.
    /// </para>
    /// <para>
    /// <b>Not counted.</b> A player always has exactly one Active and there is no rule that
    /// refuses one more, so the limit of five belongs to <see cref="Bench"/> alone.
    /// </para>
    /// </remarks>
    ActiveSpot = 24,

    /// <summary>
    /// One Bench slot, addressed by <see cref="ZoneId.Slot"/>. Five per player.
    /// </summary>
    /// <remarks>
    /// Five addressable slots, for the reason <see cref="ZoneId.Slot"/> exists: "your Bench can
    /// hold up to 5 creatures" is a rule about a count, and a count can only be enforced by the
    /// engine if each position is a zone. One zone holding a list would leave the rules module
    /// tracking the number itself in a field that no snapshot carries.
    /// </remarks>
    Bench = 25,

    /// <summary>
    /// Prize cards, face down. Six per player, taken off the top of the deck at setup.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Real cards, not a number.</b> A Prize card is a card out of the deck: it goes back into
    /// the deck when a player takes a mulligan, into the hand when the opponent's creature is
    /// Knocked Out, and "the first player to take their last one wins" counts cards in a face-down
    /// pile. A counter on the player would get the win condition right and everything else wrong,
    /// and a Deck-Out would have nothing to shuffle back.
    /// </para>
    /// <para>
    /// <b>Hidden, so the count is the only public fact about it.</b>
    /// <see cref="IGameRules.CanSeeCard"/> hides this zone from every viewer including its owner,
    /// which is exactly what the rules allow: both players know how many Prize cards are left and
    /// nothing about which cards they are.
    /// </para>
    /// </remarks>
    PrizeCards = 26,

    /// <summary>
    /// The Stadium in play: one for the whole table, whoever played it last.
    /// </summary>
    /// <remarks>
    /// Shared and owner-less, because "only one Stadium can be in play at a time - if a new one
    /// comes into play, discard the old one" is a table-wide rule and both players' Stadiums are
    /// the same card. A per-player zone would make the rule a question about ownership that the
    /// rulebook does not ask.
    /// </remarks>
    Stadium = 27,

    // ---- Shared resolution zone (one module) ----
    //
    // Appended after every block above, never renumbered, for the same reason as the blocks
    // above it.

    /// <summary>
    /// The shared resolution zone (its game's rule 4.11): where a card sits while its
    /// effect resolves. One zone for both players.
    /// </summary>
    /// <remarks>
    /// Not the core's <see cref="Stack"/>: the view builder projects the stack as its own list
    /// and leaves it out of the zone list, so a card parked there would be invisible to the
    /// client. The resolution zone is a real zone a player can see, which is what rule 4.11.2
    /// says it is.
    /// </remarks>
    ResolutionZone = 28,

    // ---- Counted field zones (one module) ----

    /// <summary>
    /// Xyz Materials: the monsters attached under an Xyz Monster.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A zone rather than a list on the card, because a material is a card that moved.</b> An
    /// attached monster is still in the duel, still owned and controlled by the player who attached
    /// it, and still readable — it is simply no longer on the field. Those facts are exactly what
    /// <see cref="CardInstance.Zone"/> already records, so a list of ids on the parent would be a
    /// second account of where a card is, and the two would disagree the first time a material moved
    /// by anything other than the summon that attached it.
    /// </para>
    /// <para>
    /// <b>Not the Graveyard, and that is not a detail.</b> A material sent to the Graveyard would
    /// change a public zone other rules read: the card used as material is not in the Graveyard, and
    /// anything that revives from it would be revived from a pile it never entered. The zone exists
    /// so the material can leave the field without arriving anywhere its card was never printed to.
    /// </para>
    /// <para>
    /// Deliberately not in <see cref="ZoneId.IsCounted"/>: materials occupy none of the five Monster
    /// Zones, and a field count that included them would refuse a summon on a board that is free.
    /// </para>
    /// </remarks>
    XyzMaterials = 29,

    // ---- Ordered backstage spots, a mascot spot, attached supports and a shared world ----
    //
    // Appended, never renumbered, for the same reason as the blocks above: a snapshot or a replay
    // written before these values existed keeps reading the zones it was written with.

    /// <summary>
    /// One of a player's four Backstage Spots: the ordered bench a VTuber can be played to,
    /// moved between, and promoted from.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Its own zone, not <see cref="Bench"/>.</b> A bench holds up to five creatures and no
    /// rule in that game reads their order; the four Backstage Spots are addressed "from left to
    /// right" in the after-combat sequence (rule 7.4.2.2) and define adjacency (rule 8.3.5.1:
    /// "Only Backstage VTubers can be considered Adjacent"). Sharing the zone would mean one game
    /// inheriting the other's ordering semantics, and a position-based rule would silently read a
    /// position that means nothing in the other game.
    /// </para>
    /// <para>
    /// Counted, like <see cref="Bench"/>: rule 3.1.3.1 fixes four spots, and a fifth VTuber must be
    /// refused by a count rather than by a rules module that remembers the number.
    /// </para>
    /// </remarks>
    Backstage = 30,

    /// <summary>A player's Mascot Spot: space for exactly one Mascot.</summary>
    /// <remarks>
    /// Rule 3.1.1.2 gives the spot space for one Mascot, and 3.1.1.3 restricts playing it to your
    /// own spot. It is not a counted slot: there is one, and a "how many slots" question has no
    /// limit to enforce.
    /// </remarks>
    MascotSlot = 31,

    /// <summary>
    /// The Supports attached to one VTuber: Ally cards, which are discarded with it.
    /// </summary>
    /// <remarks>
    /// An attachment zone rather than a board slot, so it is deliberately not counted. Boosts and
    /// Reinforcements never sit here at all - they resolve and are discarded (rule 4.1.3.4c) - which
    /// is why this is not a general "support area".
    /// </remarks>
    AttachedSupport = 32,

    /// <summary>The World Spot all players share: one World in play at a time.</summary>
    /// <remarks>
    /// Shared, not player-relative, like <see cref="Battlefield"/> and <see cref="Stack"/>: rule
    /// 3.3.0.1 states "There is one World Spot that all Players share", so giving it an owner would
    /// make two worlds expressible that the rule forbids.
    /// </remarks>
    WorldZone = 33,

    // ---- Plane zones of a variant (one module, CR 901) ----
    //
    // Appended, never renumbered, like every block above.

    /// <summary>
    /// A player's face-down planar deck (CR 901.3): an ordered pile of plane and phenomenon cards,
    /// hidden from every player like a library.
    /// </summary>
    /// <remarks>
    /// The comprehensive rules keep these cards "in the command zone throughout the game" (CR 901.4);
    /// a zone of its own is how the engine tells the face-down, ordered, hidden part of that zone
    /// from the face-up plane, which sits in <see cref="CommandZone"/> where every player sees it.
    /// Rules that ask "is this card in the command zone" for a plane answer for both zones.
    /// </remarks>
    PlanarDeck = 34,

    // ---- Scheme zones of a variant (one module, CR 314, 904) ----
    //
    // Appended, never renumbered, like every block above.

    /// <summary>
    /// A face-down scheme deck (CR 904.3): an ordered pile of scheme cards, hidden from
    /// every player like a library.
    /// </summary>
    /// <remarks>
    /// CR 314.2 and 904.4 keep scheme cards "in the command zone throughout the game"; a zone of its own
    /// is how the engine tells the face-down, ordered, hidden part of that zone from the face-up schemes,
    /// which sit in <see cref="CommandZone"/> where every player sees them (the same split as
    /// <see cref="PlanarDeck"/>). Rules that ask "is this card in the command zone" for a scheme answer
    /// for both zones.
    /// </remarks>
    SchemeDeck = 35,
}

/// <summary>
/// Identifies a zone. Player-relative zones (hand, library, graveyard, exile, command zone) are
/// qualified by their owner; shared zones (battlefield, stack) have no owner.
/// </summary>
/// <remarks>
/// <para>
/// <b>The slot is what makes a counted field expressible.</b> A battlefield is one zone with
    /// no upper bound, so it never needed one. A counted field has five creature slots and three in a
    /// quick mode, and a rule like "you may not summon a fourth monster" is a rule about a count, not about
/// a zone. Modelling each as its own zone is the only way the engine can enforce the count instead
/// of trusting the rules module to remember it - and the two modes then differ in one number
/// rather than in a second implementation.
/// </para>
/// <para>
/// <b>Slot 0 for everything that is not a field slot, always.</b> The default is 0 and no existing
/// caller passes it explicitly, so every zone identifier that exists today is unchanged. A replay
/// written before this field reads back with slot 0, which is where its cards already were - a new
/// positional field on a record struct is the cheapest backwards-compatible change available.
/// </para>
/// </remarks>
public readonly record struct ZoneId(ZoneKind Kind, PlayerId? Owner, int Slot = 0)
{
    public static readonly ZoneId Battlefield = new(ZoneKind.Battlefield, null);
    public static readonly ZoneId Stack = new(ZoneKind.Stack, null);

    public bool IsPlayerRelative => Owner.HasValue;

    public PlayerId RequireOwner() =>
        Owner ?? throw new InvalidOperationException($"Zone {Kind} is not player-relative.");

    public static ZoneId Of(ZoneKind kind, PlayerId owner) => new(kind, owner);

    /// <summary>
    /// One of several identical slots, addressed by number. The count lives in the rules module
    /// that declared it; this only names one of the slots.
    /// </summary>
    /// <remarks>
    /// Named <c>OfSlot</c> rather than <c>Slot</c> because the record already has a <c>Slot</c>
    /// property, and a static method and a property of the same name is the kind of thing a reader
    /// has to stop and check.
    /// </remarks>
    public static ZoneId OfSlot(ZoneKind kind, PlayerId owner, int slot) => new(kind, owner, slot);

    /// <summary>
    /// True for a zone that is one of several identical slots, so a caller that needs all of them
    /// can ask without knowing how many the rules module created.
    /// </summary>
    /// <remarks>
    /// <b>Bench is counted, and that is a deliberate addition.</b> "Your Bench can hold up to 5
    /// creatures" is the same kind of rule as five counted creature slots: a limit the engine can
    /// only enforce if each position is a zone it can count. Leaving it out would have made a
    /// caller enumerate the kinds it happened to know about, which is how a new game's bench
    /// silently gets no limit.
    /// </remarks>
    public bool IsCounted => Kind is ZoneKind.MonsterZone or ZoneKind.SpellTrapZone or ZoneKind.Bench
        or ZoneKind.Backstage;

    public override string ToString() => Slot == 0
        ? Owner is { } o ? $"{Kind}:{o}" : Kind.ToString()
        : Owner is { } s ? $"{Kind}:{s}#{Slot}" : $"{Kind}#{Slot}";
}

/// <summary>Numeric values a card exposes. Generic: games map them onto their own combat model.</summary>
public sealed class CardStats
{
    public static readonly CardStats Empty = new(0, 0);

    public CardStats(int power, int toughness)
    {
        Power = power;
        Toughness = toughness;
    }

    public int Power { get; init; }

    public int Toughness { get; init; }

    /// <summary>Game-specific numeric stats (e.g. level, cost, HP) that do not fit the power/toughness pair.</summary>
    public IReadOnlyDictionary<string, int> Extra { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);
}

/// <summary>A stat change applied by an effect. Never mutates the card definition.</summary>
public sealed class StatModifier
{
    public StatModifier(string stat, int delta, string source, int durationTurns = int.MaxValue)
    {
        Stat = stat;
        Delta = delta;
        Source = source;
        DurationTurns = durationTurns;
    }

    public string Stat { get; }

    public int Delta { get; }

    /// <summary>Tag of the ability that granted the modifier; used for cleanup when the source leaves.</summary>
    public string Source { get; }

    public int DurationTurns { get; }
}

/// <summary>
/// Immutable, data-driven description of a card. Thousands of cards share definitions;
/// only <see cref="CardInstance"/> carries mutable match state.
/// </summary>
public sealed class CardDefinition
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string OracleText { get; init; } = string.Empty;

    public string RulesText { get; init; } = string.Empty;

    public IReadOnlyList<string> Types { get; init; } = Array.Empty<string>();

    public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();

    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

    public CardStats Stats { get; init; } = CardStats.Empty;

    public IReadOnlyList<ICost> Costs { get; init; } = Array.Empty<ICost>();

    public IReadOnlyList<ICardAbility> Abilities { get; init; } = Array.Empty<ICardAbility>();

    /// <summary>
    /// Generic portion of the mana cost. Combined with <see cref="ManaColors"/> this is the
    /// full cost the mana system validates against.
    /// </summary>
    public int ManaValue { get; init; }

    /// <summary>Coloured symbols in the printed mana cost.</summary>
    public IReadOnlyList<string> ManaColors { get; init; } = Array.Empty<string>();

    /// <summary>
    /// The printed mana cost exactly as it appears on the card, e.g. "{1}{W}{U}", "{2/W}" or
    /// "{X}{R}".
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Null and empty are different answers.</b> Null means the data never stated the cost -
    /// an older definition or a card written by hand without it - and a reader derives what it can
    /// from <see cref="ManaValue"/> and <see cref="ManaColors"/>. The empty string means the card
    /// prints no mana cost at all, which is a land or a card that genuinely has none; deriving a
    /// "{0}" from it would put a cost on a card that shows none.
    /// </para>
    /// <para>
    /// <b>The raw string is the only place a variable or hybrid cost survives.</b> "generic value
    /// plus coloured symbols" cannot express "{X}", "{2/W}" or a Phyrexian "{W/P}", so those cards
    /// keep their printed text here rather than being reconstructed into a shape that loses them.
    /// </para>
    /// </remarks>
    public string? PrintedManaCost { get; init; }

    public string SetCode { get; init; } = string.Empty;

    public string CollectorNumber { get; init; } = string.Empty;

    public string Rarity { get; init; } = string.Empty;

    /// <summary>Version of the rules/card data. Replays pin this so old replays stay reproducible.</summary>
    public string RulesVersion { get; init; } = "0";

    /// <summary>Game-specific payload (a TCG module defines what lives here).</summary>
    public IReadOnlyDictionary<string, JsonElement> Extra { get; init; } =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> LocalizedNames { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public bool HasType(string type) =>
        ContainsOrdinalIgnoreCase(Types, type);

    public bool HasKeyword(string keyword) =>
        ContainsOrdinalIgnoreCase(Keywords, keyword);

    private static bool ContainsOrdinalIgnoreCase(IReadOnlyList<string> source, string value)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Catalogue interpretation and legal-action queries call this repeatedly. Avoid a captured
        // predicate and interface enumerator without caching potentially caller-owned list contents.
        for (var i = 0; i < source.Count; i++)
            if (string.Equals(source[i], value, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    public override string ToString() => $"{Name} ({Id})";
}

/// <summary>A physical card in a match: definition reference plus all mutable state.</summary>
/// <summary>
/// An effect that expires when the turn it was granted in ends.
/// </summary>
/// <param name="Kind">What the effect is, for the rules that have to recognise it.</param>
/// <param name="Keyword">
/// The keyword it grants, when it grants one - "hexproof", "indestructible", "flying". Null for an
/// effect with no keyword, such as a body of mana that will not empty until the turn ends.
/// </param>
/// <param name="ExpiresOnTurn">The turn number at whose start the effect stops applying.</param>
/// <param name="ExpiresOnTurn">
/// The turn number at whose start the effect stops applying, or null for one that does not stop on
/// its own.
/// </param>
/// <remarks>
/// <para>
/// <b>Null is not "never expires" as a sentinel value.</b> It is a different rule: "creatures you
/// control have flying" lasts as long as the card is on the battlefield, and it stops when the card
/// leaves, which is not a turn boundary and not something the expiry sweep can express. Storing
/// <c>int.MaxValue</c> instead would have been a number that never compares as expired, and a
/// number like that gets subtracted from somewhere in a later change without anybody noticing.
/// </para>
/// <para>
/// The sweep of turn-bound effects in a game's rules keeps an effect when this is null, and
/// keeps a turn-bound one while it is greater than the current turn number. Those are the two rules
/// CR 507.2 and CR 514.2 actually give, and both are one line here.
/// </para>
/// </remarks>
public readonly record struct TurnBoundEffect(string Kind, string? Keyword, int? ExpiresOnTurn)
{
    public ObjectEffectBinding? Objects { get; init; }
}

/// <summary>Identifies the two zone objects and relative order of a source-linked continuous effect.</summary>
public sealed record ObjectEffectBinding(CardInstanceId Source, long SourceIncarnation, CardInstanceId Target, long TargetIncarnation, long Timestamp);

public sealed class CardInstance
{
    public CardInstance(CardInstanceId id, string definitionId, ZoneId zone, PlayerId owner, PlayerId controller)
    {
        Id = id;
        DefinitionId = definitionId;
        Zone = zone;
        Owner = owner;
        Controller = controller;
    }

    public CardInstanceId Id { get; }

    public string DefinitionId { get; private set; }

    /// <summary>
    /// Turns this card to another face of the same physical card, such as the back face of a double-faced card. The
    /// face is a definition the match registry knows; snapshots keep whichever face is showing.
    /// </summary>
    public void ShowFace(string definitionId)
    {
        ArgumentException.ThrowIfNullOrEmpty(definitionId);
        DefinitionId = definitionId;
    }

    public ZoneId Zone
    {
        get => _zone;
        set
        {
            if (_zone == value) return;
            _zone = value;
            Registry?.PositionsChanged();
        }
    }

    private ZoneId _zone;

    /// <summary>The registry whose index of the battlefield depends on this card's zone.</summary>
    internal CardRegistry? Registry { get; set; }

    public PlayerId Owner { get; set; }

    public PlayerId Controller { get; set; }

    /// <summary>True while the card is face down; the identity is then hidden from every player view.</summary>
    public bool IsFaceDown { get; set; }

    /// <summary>
    /// The finish of this physical copy (<see cref="CardFinish"/>): foil or etched, or empty for an ordinary copy.
    /// </summary>
    /// <remarks>
    /// Cosmetic and nothing else: no rule reads it. It belongs to the copy a seat brought, so the engine sets it
    /// once after dealing from <see cref="PlayerConfig.Finishes"/>; a token or a copy made later is ordinary.
    /// Shown wherever the card's identity is shown (<see cref="CardView.Finish"/>), never anywhere else.
    /// </remarks>
    public string Finish { get; set; } = CardFinish.None;

    public bool IsTapped { get; set; }

    /// <summary>
    /// True while this permanent is phased out (CR 702.26): treated as though it does not
    /// exist. Set only by the untap-step phasing toggle; a permanent that leaves the
    /// battlefield phases back in before it goes.
    /// </summary>
    public bool PhasedOut { get; set; }

    /// <summary>
    /// Text-changing effects on this card (CR 613.6): ordered "from&gt;to" word substitutions
    /// (effects that change a word of a card's text) applied to its rules text. Every definition read for
    /// this instance goes through <see cref="CardRegistry.GetDefinition(CardInstanceId)"/>,
    /// which substitutes them.
    /// </summary>
    public List<string> TextReplacements { get; set; } = [];

    public bool IsToken { get; set; }

    /// <summary>
    /// The card entered the battlefield this turn and its controller has not controlled it since.
    /// Games call this summoning sickness; the concept is generic enough for every game to reuse it.
    /// </summary>
    public bool HasSummoningSickness { get; set; }

    public int TurnEnteredPlay { get; set; }

    public int Damage { get; set; }

    /// <summary>
    /// Damage that has been prevented and not yet used (CR 615).
    /// </summary>
    /// <remarks>
    /// A number rather than a flag, because "prevent the next 3 damage" is a real sentence and a flag
    /// can only say yes. The amount is spent as damage arrives, so a prevention of three stops exactly
    /// three damage and the fourth goes through - which is the difference between a shield that works
    /// and one that is either permanent or useless.
    /// int.MaxValue is reserved for an all-damage effect and is not consumed by damage packets;
    /// the rules module still retires it at the effect's expiration boundary.
    /// </remarks>
    public int PreventedDamage { get; set; }

    /// <summary>
    /// Whether damage to this permanent is currently prevented (CR 615).
    /// </summary>
    /// <remarks>
    /// Asked by the damage path itself, not by the effect that set it: a prevention only the effect
    /// can see is a prevention the combat rules walk past. A card in 24 of 82 real multiplayer
    /// decks works entirely through this.
    ///
    /// "All damage" is the common case and all this tracks. A prevention that stops only the next N
    /// damage of one source, or that an attacking player may choose to redirect, is a different
    /// sentence and is refused rather than half-implemented.
    /// </remarks>
    public bool PreventsDamage => PreventedDamage > 0;


    public readonly List<Counter> Counters = new();

    public readonly List<StatModifier> StatModifiers = new();

    /// <summary>For a permanent that is attacking: the player it attacks.</summary>
    public PlayerId AttackingPlayer { get; set; }

    public bool IsAttacking { get; set; }

    /// <summary>Blockers ordered by the defending player (attack damage is assigned in that order).</summary>
    public readonly List<CardInstanceId> BlockedBy = new();

    public bool HasBeenBlocked { get; set; }

    public IReadOnlyList<Counter> CountersOfType(string type) =>
        Counters.Where(c => string.Equals(c.Type, type, StringComparison.Ordinal)).ToList();

    public int CounterTotal(string type) => CountersOfType(type).Sum(c => c.Amount);

    public bool HasFlag(string flag) => Tags.Contains(flag);

    /// <summary>Arbitrary, game-defined status flags (e.g. "charmed", "attacked").</summary>
    public HashSet<string> Tags { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Effects that last until the end of the current turn (CR 514.2).
    /// </summary>
    /// <remarks>
    /// "Permanents you control gain hexproof and indestructible until end of turn" is a sentence
    /// with a duration in it, and there was nowhere to put the duration: a tag on the permanent would
    /// have had to be removed by something that knew which card granted it, and a second grant of
    /// the same ability would have removed the first one's marker too.
    ///
    /// <para>
    /// Stamped with the turn it expires on rather than "remove it next turn", so the cleanup is a
    /// comparison and not a guess - and so a snapshot taken mid-turn still says when the effect ends,
    /// which is what a rollback has to restore.
    /// </para>
    /// </remarks>
    public readonly List<TurnBoundEffect> TurnBound = new();

    /// <summary>Whether a "until end of turn" effect of the given kind is currently on this card.</summary>
    public bool HasTurnBound(string kind) =>
        TurnBound.Any(e => string.Equals(e.Kind, kind, StringComparison.Ordinal));

    /// <summary>
    /// Whether a permanent currently has an ability of the given kind, granted for any length of time.
    /// </summary>
    /// <remarks>
    /// A keyword granted by an effect is not on the card's definition, so the combat and targeting
    /// rules have to ask the card rather than its definition. Without this, "gains indestructible
    /// until end of turn" printed a word the engine had no way to honour.
    /// </remarks>
    public bool HasGranted(string keyword) =>
        TurnBound.Any(e => string.Equals(e.Keyword, keyword, StringComparison.Ordinal));

    /// <summary>
    /// The permanent this one is attached to, when it is an Aura or an Equipment.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Part of the card's own state rather than a table beside it, and that is the whole design: a
    /// snapshot copies cards field by field, so an attachment is restored by a rollback without
    /// anything extra knowing to restore it. A separate attachment table would have had to be
    /// snapshotted, restored and cleared in step with the zones, and a rollback that got one of those
    /// wrong would produce a match where an Aura is attached to nothing.
    /// </para>
    /// <para>
    /// A bare id and not a reference, because ids are what the snapshot carries and a reference would
    /// point into a card list that a restore has just replaced.
    /// </para>
    /// </remarks>
    public CardInstanceId? AttachedTo { get; set; }

    /// <summary>True when this permanent is an Aura or Equipment and is currently attached.</summary>
    public bool IsAttached => AttachedTo is { } host && host.IsValid;

    public override string ToString() => $"{Id}({DefinitionId})@{Zone}";
}
