// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// The match's recent coin flips and die rolls - what <see cref="PlayerView.RandomOutcomes"/> shows every seat.
/// </summary>
/// <remarks>
/// <para>
/// <b>A record of draws the rules already made, never a draw of its own.</b> A toss or a roll is decided by the
/// rule that needs it, on the match's seeded stream (<see cref="CoinTosser"/>, a variant's die), and this log
/// only writes the result down. It holds no random source, so recording cannot move a later shuffle or draw; and
/// a match that never threw keeps an empty log, builds its views with a null feed and writes its snapshots
/// without the field - byte for byte what it wrote before the log existed.
/// </para>
/// <para>
/// <b>Public, and the same for every viewer.</b> Coins and dice are thrown in the open (a between-turns flip,
/// a card's upkeep flip, a rolled die, a critical hit), so unlike the card-damage feed nothing here is
/// filtered per viewer: every seat and every spectator receives the identical list.
/// </para>
/// <para>
/// <b>Bounded, sequenced, and part of the snapshot.</b> The last <see cref="Capacity"/> throws are kept, oldest
/// first. <see cref="RandomOutcomeView.Sequence"/> counts from 1 and only ever grows, so a client animates each
/// throw exactly once. A snapshot carries the entries and a restore puts them back, so a reconnect or a savepoint
/// shows the same recent list.
/// </para>
/// <para>
/// <b>A restore never lowers the counter of the engine it restores into.</b> The sequence is the client's
/// animation identity, not game state: after a rollback to a point before a throw, the rules may throw again (on
/// the restored stream, so often with the very same result), and that is a throw the players watch happen again.
/// Restoring the counter with the entries would hand the repeated throw a number the clients have already
/// animated, and they would show nothing. A fresh engine restoring the same snapshot continues after its last
/// entry. The card-damage feed solves the same problem with an epoch, which this contract does not have.
/// </para>
/// </remarks>
public sealed class RandomOutcomeLog
{
    /// <summary>How many recent throws the feed keeps (oldest first).</summary>
    public const int Capacity = 16;

    /// <summary>The largest die this log accepts; a d100 is the largest die any supported game prints.</summary>
    public const int MaxDieSides = 1000;

    /// <summary>
    /// The most coins or dice one entry carries - far above any printed card (a <see cref="CoinTosser.TossUntil"/>
    /// gives up at <see cref="CoinTosser.MaxTosses"/>); <see cref="CoinTosser"/> splits a larger call into entries.
    /// </summary>
    public const int MaxResults = 1000;

    private readonly object _gate = new();
    private readonly List<RandomOutcomeView> _recent = new();
    private readonly MatchState _state;
    private long _lastSequence;

    internal RandomOutcomeLog(MatchState state) => _state = state;

    /// <summary>The recent throws, oldest first; a copy.</summary>
    public IReadOnlyList<RandomOutcomeView> Recent
    {
        get
        {
            lock (_gate)
                return _recent.ToArray();
        }
    }

    /// <summary>The sequence of the latest throw this engine recorded or restored; 0 before the first.</summary>
    public long LastSequence
    {
        get
        {
            lock (_gate)
                return _lastSequence;
        }
    }

    /// <summary>
    /// Writes down one throw a rule made: all coins or dice of that throw, with the results the rule used.
    /// </summary>
    /// <param name="who">The player who flipped or rolled.</param>
    /// <param name="kind">Coins or dice.</param>
    /// <param name="sides">2 for coins; the die's faces otherwise.</param>
    /// <param name="results">One value per coin or die in throw order: 1 = heads, 2 = tails for coins; 1..sides for dice.</param>
    /// <param name="why">The card or rule that asked, in English (a card name, "planar die").</param>
    /// <returns>The recorded entry, carrying its sequence.</returns>
    /// <exception cref="ArgumentException">The throw is not one a rule can make (an unknown player, a coin with
    /// other than two sides, a result outside the faces, no results, an empty reason).</exception>
    public RandomOutcomeView Record(PlayerId who, RandomOutcomeKind kind, int sides, IReadOnlyList<int> results, string why, bool crit = false)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentException.ThrowIfNullOrWhiteSpace(why);
        if (!_state.TryGetPlayer(who, out _))
            throw new ArgumentException($"Player {who} is not seated in this match.", nameof(who));
        if (!IsValidThrow(kind, sides, results, why))
            throw new ArgumentException(
                $"A {kind} throw with {sides} sides and results [{string.Join(", ", results)}] is not a throw the rules can make.",
                nameof(results));

        lock (_gate)
        {
            var entry = new RandomOutcomeView(++_lastSequence, who, kind, sides, Array.AsReadOnly(results.ToArray()), why, crit ? true : null);
            _recent.Add(entry);
            if (_recent.Count > Capacity)
                _recent.RemoveAt(0);
            return entry;
        }
    }

    /// <summary>The feed every viewer receives, or null while the match has no throw to show.</summary>
    internal RandomOutcomeFeedView? BuildFeed()
    {
        lock (_gate)
            return _recent.Count == 0 ? null : new RandomOutcomeFeedView(Array.AsReadOnly(_recent.ToArray()));
    }

    /// <summary>Replaces the entries with a snapshot's (already validated) list; never lowers the counter.</summary>
    internal void Restore(IReadOnlyList<RandomOutcomeView> entries)
    {
        lock (_gate)
        {
            _recent.Clear();
            _recent.AddRange(entries);
            if (entries.Count > 0)
                _lastSequence = Math.Max(_lastSequence, entries[^1].Sequence);
        }
    }

    /// <summary>
    /// Whether one throw is a shape a rule can make: a defined kind, two-sided coins, a die of 2 to
    /// <see cref="MaxDieSides"/> faces, 1 to <see cref="MaxResults"/> results each within the faces, and a reason.
    /// </summary>
    internal static bool IsValidThrow(RandomOutcomeKind kind, int sides, IReadOnlyList<int>? results, string? why) =>
        Enum.IsDefined(kind)
        && (kind == RandomOutcomeKind.Coin ? sides == 2 : sides is >= 2 and <= MaxDieSides)
        && results is { Count: >= 1 and <= MaxResults }
        && results.All(result => result >= 1 && result <= sides)
        && !string.IsNullOrWhiteSpace(why);

    /// <summary>
    /// Whether a stored list is one this log can have written: at most <see cref="Capacity"/> valid throws by
    /// seated players, with sequences from 1 strictly increasing.
    /// </summary>
    internal static bool IsValidHistory(IReadOnlyList<RandomOutcomeView?>? entries, IReadOnlySet<PlayerId> seats)
    {
        ArgumentNullException.ThrowIfNull(seats);
        if (entries is null || entries.Count > Capacity)
            return false;

        var previous = 0L;
        foreach (var entry in entries)
        {
            if (entry is null || entry.Sequence <= previous || !seats.Contains(entry.Who)
                || !IsValidThrow(entry.Kind, entry.Sides, entry.Results, entry.Why))
                return false;
            previous = entry.Sequence;
        }

        return true;
    }
}
