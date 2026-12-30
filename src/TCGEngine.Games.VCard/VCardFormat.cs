// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>
/// What a VCard match is played with: deck size, board slots, round length, points to win and the
/// copy limits — every number from the printed rulebook, each one cited to its paragraph.
/// </summary>
/// <remarks>
/// <para>
/// <b>Every number here is the rule rather than a default.</b> Rule 5.1.0.1 says "exactly 50 cards";
/// 5.1.0.2 demands at least one Power Level 8 VTuber; 3.1.3.1 gives four Backstage Spots; 8.2.12.2
/// composes a Round of six Turns; 5.1.1.1 allows at most two unique Elements; 5.1.1.3/5.1.1.4 cap
/// copies at three (VT, Support, World) and two (Mascot). A format that stored a "typical" value and
/// left the real one in a comment would be a format whose validator accepts a 51-card deck.
/// </para>
/// <para>
/// <b>The victory points are a choice, the rest is not.</b> Rule 2.1.0.1 fixes three points. the owner
/// asked for that number to be configurable, so it is a field with named formats rather than a
/// constant - but the number still travels through the ordinary format channel
/// (<c>MatchConfig.Options["format"]</c>, replay-pinned), which is why a one-point replay can never
/// be confused with a three-point one. Everything else stays at the printed value; this is not a
/// house-rules struct.
/// </para>
/// </remarks>
public sealed record VCardFormat
{
    /// <summary>The name a deck file and a lobby both use, e.g. <c>vcard-standard</c>.</summary>
    public required string Name { get; init; }

    /// <summary>What this format is called on a shelf, for a menu.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Exactly how many cards a deck holds (rule 5.1.0.1).</summary>
    public required int DeckSize { get; init; }

    /// <summary>Cards drawn before the first turn (rule 6.1.1.4a).</summary>
    public required int StartingHandSize { get; init; }

    /// <summary>Active Spots per player (rule 3.1.2.1). Always one.</summary>
    public required int ActiveSlots { get; init; }

    /// <summary>Backstage Spots per player (rule 3.1.3.1). Always four.</summary>
    public required int BackstageSlots { get; init; }

    /// <summary>Turns per player before combat (rule 7.1.0.1, 8.2.12.2).</summary>
    public required int TurnsPerRound { get; init; }

    /// <summary>Points needed to win (rule 2.1.0.1). The one field a format may vary.</summary>
    public required int PointsToWin { get; init; }

    /// <summary>How many unique Elements a deck may contain (rule 5.1.1.1).</summary>
    public required int MaxElementsPerDeck { get; init; }

    /// <summary>How many Power Level 8 VTubers a deck must contain at least (rule 5.1.0.2).</summary>
    public required int MinimumPowerLevel8Count { get; init; }

    /// <summary>Whether a hand without a PL8 is shuffled back and redrawn (rule 6.1.1.4b).</summary>
    public required bool MulliganUntilPowerLevel8 { get; init; }

    /// <summary>Copies allowed for a VTuber, Support or World (rule 5.1.1.3).</summary>
    public required int MaxCopies { get; init; }

    /// <summary>Copies allowed for a Mascot (rule 5.1.1.4).</summary>
    public required int MaxMascotCopies { get; init; }

    /// <summary>
    /// What a deck has to satisfy, as one text: every number that limits which cards a deck holds, and not the points a
    /// match is played to. Two formats with the same text take the same decks.
    /// </summary>
    public string DeckRulesKey => $"{DeckSize}/{MaxElementsPerDeck}/{MinimumPowerLevel8Count}/{MaxCopies}/{MaxMascotCopies}";

    /// <summary>
    /// How many copies of one card a deck may hold, by kind.
    /// </summary>
    /// <remarks>
    /// A method rather than a dictionary so an unknown kind cannot silently return zero copies and
    /// make every deck illegal. Mascots are the single exception the rulebook states, and they are
    /// expressed here rather than in a second loop at the call site.
    /// </remarks>
    public int MaxCopiesFor(VCardCardKind kind) =>
        kind == VCardCardKind.Mascot ? MaxMascotCopies : MaxCopies;

    /// <summary>The Standard format: everything the rulebook states, including three points.</summary>
    /// <remarks>
    /// <b>Qualified names, because a format name is how a lobby finds its game.</b>
    /// <c>SpielRegistry.SpielIdAusFormat</c> answers null when two registered games publish the same name,
    /// and the room is then refused. These formats were first called <c>standard</c>, <c>quick</c> and
    /// <c>marathon</c>; another game already publishes <c>standard</c>, so registering VCard made both games'
    /// Standard rooms impossible to create (found in review). The repository's answer to that clash is the
    /// game prefix, and VCard follows it. Nothing had been
    /// stored under the old names: the module was not registered on any server before the rename.
    /// </remarks>
    public static readonly VCardFormat Standard = new()
    {
        Name = "vcard-standard",
        DisplayName = "Standard · 3 Punkte",
        DeckSize = 50,
        StartingHandSize = 7,
        ActiveSlots = 1,
        BackstageSlots = 4,
        TurnsPerRound = 6,
        PointsToWin = 3,
        MaxElementsPerDeck = 2,
        MinimumPowerLevel8Count = 1,
        MulliganUntilPowerLevel8 = true,
        MaxCopies = 3,
        MaxMascotCopies = 2,
    };

    /// <summary>
    /// A shorter duel: one point. Everything else is Standard.
    /// </summary>
    /// <remarks>
    /// Only <see cref="PointsToWin"/> differs, on purpose. A "quick" format that also shrank the
    /// deck or the board would be a different game with a familiar name, and a player comparing two
    /// replays would have no way to see which they were watching.
    /// </remarks>
    public static readonly VCardFormat Quick = Standard with
    {
        Name = "vcard-quick",
        DisplayName = "Kurzduell · 1 Punkt",
        PointsToWin = 1,
    };

    /// <summary>A longer duel: five points. Everything else is Standard.</summary>
    public static readonly VCardFormat Marathon = Standard with
    {
        Name = "vcard-marathon",
        DisplayName = "Marathon · 5 Punkte",
        PointsToWin = 5,
    };

    /// <summary>Every format a lobby and a deck file may name.</summary>
    public static readonly IReadOnlyList<VCardFormat> All = [Standard, Quick, Marathon];

    /// <summary>
    /// The format with this name, or null when nothing carries it.
    /// </summary>
    /// <remarks>
    /// Null rather than a silent fallback to Standard: a lobby that asks for a format this module
    /// does not have has a bug, and playing a different game than the one requested is the worst
    /// available way to report it. The caller decides whether that is a refusal or a menu rebuild.
    /// </remarks>
    public static VCardFormat? ByName(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? null
            : All.FirstOrDefault(f => string.Equals(f.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
}
