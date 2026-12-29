// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>
/// The records the deck import passes between reading a deck text and placing it in a room.
/// </summary>
/// <remarks>
/// An edition with a module that reads deck texts of its own grammar takes these from that module (the project
/// file leaves this file out then); otherwise the records live here with the same shape, and the import code is the
/// same in every edition.
/// </remarks>
public static class DeckFormats
{
    /// <summary>A read deck text: its name, format, header card, entries and the reader's warnings.</summary>
    public sealed record Parsed(
        string Name,
        string Format,
        string? Leader,
        IReadOnlyList<Entry> Cards,
        IReadOnlyList<string> Sideboard,
        IReadOnlyList<string> Warnings)
    {
        /// <summary>The number of cards in the main deck.</summary>
        public int Total => Cards.Sum(c => c.Count);

        /// <summary>The finish asked for the header card.</summary>
        public string LeaderFinish { get; init; } = CardFinish.None;

        /// <summary>A second header card; this edition's game has none.</summary>
        public string? SignatureSpell { get; init; }

        /// <summary>The <c># VERSION:</c> lines (<see cref="CopyVersions"/>): which copies have which version of their card.</summary>
        public IReadOnlyList<CopyVersions.Line> Versions { get; init; } = Array.Empty<CopyVersions.Line>();
    }

    /// <summary>One deck line: a card name, how many, and the printing when the line names one.</summary>
    public sealed record Entry(string Name, int Count, string? SetCode, string? CollectorNumber)
    {
        /// <summary>The finish the line asked for.</summary>
        public string Finish { get; init; } = CardFinish.None;
    }
}

/// <summary>The outcome of a deck import, as the session reports it to the client.</summary>
public static class DeckListLoader
{
    /// <summary>The imported deck's id (empty when refused), its name, format, header card, size and refusals.</summary>
    public sealed record Result(
        string DeckId,
        string Name,
        string Format,
        string? Leader,
        int CardsRegistered,
        IReadOnlyList<string> Unresolved)
    {
        /// <summary>Whether every line was read.</summary>
        public bool Complete => Unresolved.Count == 0;

        /// <summary>Whether a deck id was issued.</summary>
        public bool Registered => DeckId.Length > 0;

        /// <summary>A second header card; this edition's game has none.</summary>
        public string? SignatureSpell { get; init; }

        /// <summary>The deck lines whose finish could not be kept.</summary>
        public IReadOnlyList<string> FinishesNotKept { get; init; } = Array.Empty<string>();

        /// <summary>The lines whose printing is not listed; another printing of the same card is dealt.</summary>
        public IReadOnlyList<string> PrintingsReplaced { get; init; } = Array.Empty<string>();
    }
}
