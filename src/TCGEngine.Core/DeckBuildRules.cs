// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

using System;

/// <summary>
/// What a game's deck editor has to know: its cards, and the rules a deck must satisfy.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists.</b> The deck editor was first written against one game's card pool and
/// format objects, so a player could build decks for one game only - and the deck rules were read
/// off that game's format object, including a comparison of that object's IDENTITY against a static
/// instance to decide whether the format has a leader at all. A second game could not have used it
/// without a second editor.
/// </para>
/// <para>
/// <b>The card lookup is supplied, not reimplemented.</b> Finding a card by the name a deck file
/// prints is not a one-line lookup in this codebase: a game's pool builds a name index, normalises,
/// and breaks ties between printings in favour of the one the engine can actually run - because a
/// deck lists a NAME and a name can hold several printings. Reimplementing that here would be a
/// second implementation of a subsystem that already exists and is already tested, so a game hands
/// its own over instead.
/// </para>
/// <para>
/// <b>What is deliberately NOT here.</b> Anything the editor does not ask: how a card is played,
/// what a Level means, when a summon is legal. A wider interface would move game rules into the
/// editor, which is the coupling this file exists to remove.
/// </para>
/// </remarks>
public interface IDeckSource
{
    /// <summary>The game as the player sees it, for messages like "Constructed wants at least 60".</summary>
    string DisplayName { get; }

    /// <summary>Stable file-format identifier. Older sources may omit it without inventing a game.</summary>
    string FormatName => string.Empty;

    /// <summary>The rules a deck built from this source must satisfy.</summary>
    DeckBuildRules Rules { get; }

    /// <summary>Every card the editor may offer.</summary>
    IReadOnlyCollection<CardDefinition> All { get; }

    /// <summary>
    /// The card behind the name a player typed or a deck file printed, or null.
    /// </summary>
    /// <remarks>
    /// The game's own lookup, with whatever it does about printings and normalisation. Null means
    /// "no such card", never "not implemented" - the two are different answers and only one of them
    /// is about the name that was typed.
    /// </remarks>
    CardDefinition? Find(string name);

    /// <summary>
    /// The set names of this source's cards that a set code stands for, or none.
    /// </summary>
    /// <remarks>
    /// A deck list of another tool names a printing by its set's code, and a source may list its cards under
    /// the set's full name. Only the game can say which name a code means, and only from a list: the default is
    /// that a set is called what the cards call it, and nothing else.
    /// </remarks>
    IReadOnlyCollection<string> SetNamesFor(string setCode) => Array.Empty<string>();

    /// <summary>
    /// The printing played for one a deck file names and this source does not list, or null when a missing printing is a missing card.
    /// </summary>
    /// <remarks>
    /// Only a game in which every printing of a name is the same card to the rules may answer; the default is that a
    /// printing is a card of its own. The caller tells the player which lines this happened to.
    /// </remarks>
    /// <param name="name">The card's name as the file writes it.</param>
    /// <param name="sameSet">A printing of that name in the set the file names, or null.</param>
    CardDefinition? StandInFor(string name, CardDefinition? sameSet) => null;
}

/// <summary>
/// The rules a deck must satisfy, as data rather than as one game's format object.
/// </summary>
/// <remarks>
/// <para>
/// <b>Every member here was read off the first game's format and is used by the builder.</b> That is the
/// whole justification: these are the questions a deck is asked, and a game that answers them can
/// use the editor. Nothing was added because it sounded like a deck rule.
/// </para>
/// <para>
/// <b><see cref="SupportsLeader"/> replaces an identity comparison.</b> The builder decided whether a
/// format has a leader by comparing the format with one static instance. That is true only for the
/// object it names, so a second format with a leader, or a copy of the same one, silently had none. A
/// flag says what was meant, and every game with a leader or an ace card can set it.
/// </para>
/// </remarks>
public sealed partial record DeckBuildRules
{
    /// <summary>The most copies of one card the deck may hold, or null for no limit.</summary>
    public int? MaxCopiesPerCard { get; init; }

    /// <summary>The most copies of the leader, when the format caps it separately.</summary>
    public int? LeaderMaxCopies { get; init; }

    /// <summary>Whether this format has a leader at all.</summary>
    public bool SupportsLeader { get; init; }

    /// <summary>Whether every card name may appear only once, as a singleton format wants.</summary>
    public bool UniqueCardNames { get; init; }

    /// <summary>The fewest cards a legal deck holds.</summary>
    public int MinimumSize { get; init; }

    /// <summary>The most cards a legal deck holds, or null for no maximum.</summary>
    public int? MaximumSize { get; init; }

    /// <summary>
    /// The most cards a deck may keep beside it for changes between games (a Side Deck), or null when the format keeps
    /// none. Such cards are written in their own section of the deck file and never dealt.
    /// </summary>
    public int? MaxSideSize { get; init; }

    /// <summary>The most cards the game sets aside at setup (see <see cref="DealtAside"/>), or null for no limit of its own.</summary>
    public int? MaxExtraSize { get; init; }

    /// <summary>
    /// The cards the game sets aside at setup instead of drawing them; they do not count towards
    /// <see cref="MinimumSize"/> and <see cref="MaximumSize"/>. Null when the game sets nothing aside.
    /// </summary>
    public Func<CardDefinition, bool>? DealtAside { get; init; }

    /// <summary>Card types the format refuses outright.</summary>
    public IReadOnlyList<string> BannedTypes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// A per-card rule the numbers cannot express, or null.
    /// </summary>
    /// <remarks>
    /// <paramref name="copies"/> is the count the deck would hold AFTER the change being judged,
    /// not the number being added - a rule written against the amount added answers a different
    /// question and permits one too many.
    /// </remarks>
    public Func<string, int, string?>? ValidateCard { get; init; }

    /// <summary>Whether a leader is allowed and the format caps or shapes it further.</summary>
    public bool HasLeaderRules => SupportsLeader || LeaderMaxCopies is not null;
}
