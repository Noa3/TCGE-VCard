// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Runtime.CompilerServices;

namespace TCGEngine.Core;

/// <summary>
/// The result of one coin toss, named the way the games that use it name it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Two values, and the split is the whole point.</b> Heads and tails are not an implementation
/// detail of a boolean: games name the two sides in their own words and some only ever ask "heads or
/// not". A game that has to map a bool onto its own words in several places gets one of them wrong,
/// and the wrong one is invisible in a log.
/// </para>
/// <para>
/// <b>The enum is in the games project, not the core.</b> The core does not know what a coin is -
/// it knows that a match draws from a deterministic source. A "heads" value in the core would be
/// the core knowing about a coin, which is the same mistake as putting one game's card type there.
/// </para>
/// </remarks>
public enum CoinFace
{
    /// <summary>Heads (shown as 1 in the public outcome feed).</summary>
    Heads = 0,

    /// <summary>Tails (shown as 2 in the public outcome feed).</summary>
    Tails = 1,
}

/// <summary>
/// One coin toss, and where it came from.
/// </summary>
/// <param name="Face">Which side came up.</param>
/// <param name="Who">The player who tossed it, for the log and for the replay.</param>
/// <param name="Why">The card or effect that asked, so a replay line is readable later.</param>
public readonly record struct CoinToss(CoinFace Face, PlayerId Who, string Why);

/// <summary>
/// Tosses coins, deterministically and identically for every game.
/// </summary>
/// <remarks>
/// <para>
/// <b>One implementation for every game.</b> A private helper per game would be one more place to forget
/// that a toss consumes a draw from the match's random stream.
/// </para>
/// <para>
/// <b>The stream belongs to the match, not to this object.</b>
/// <see cref="IRandomSource.Fork"/> derives a fresh stream from the parent's next value, so forking
/// twice gives two different streams - and a cache on the instance is not enough, because a rules
/// module that constructs a tosser per card would then fork per card and "the third flip of the
/// match" would mean something different depending on which card asked.
/// </para>
/// <para>
/// So the fork is remembered on the runtime, keyed by label, and the first tosser in a match pays
/// for it. A second tosser - in another rule, in another game module, in a test - finds the stream
/// already there and draws from the same sequence. That is what makes the order of tosses a
/// property of the match rather than of the code path that happened to run.
/// </para>
/// <para>
/// <b>Every toss is announced.</b> A coin flip is hidden information neither game: both players
/// are supposed to see it. Logging it means a player can reconstruct why a card resolved the way
/// it did, and it means a replay viewer can show the same sequence without re-running the match.
/// </para>
/// <para>
/// <b>And every toss is shown.</b> Each call writes one entry - every coin of that call, heads as 1
/// and tails as 2 - into the match's <see cref="MatchState.RandomOutcomes"/>, which every seat's
/// view carries as <see cref="PlayerView.RandomOutcomes"/>. Recording draws nothing and emits
/// nothing: the stream, the log lines and the events are exactly those of a toss that is not shown.
/// </para>
/// </remarks>
public sealed partial class CoinTosser
{
    private static readonly ConditionalWeakTable<IEffectRuntime, Dictionary<string, IRandomSource>>
        Streams = new();

    private readonly object _gate = new();
    private readonly IEffectRuntime _runtime;

    /// <summary>Creates a tosser bound to one match.</summary>
    /// <param name="runtime">
    /// The runtime whose random source the draws come from. Every game already has one, so the
    /// toss needs no new plumbing to be available - which is the reason this is a small class
    /// rather than a new subsystem.
    /// </param>
    public CoinTosser(IEffectRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        _runtime = runtime;
    }

    /// <summary>
    /// The coin stream, derived once per match.
    /// </summary>
    /// <remarks>
    /// <b>Locked, because two rules that both toss must not each derive their own stream.</b> The
    /// second one to arrive would get a different sequence than the first, and a replay would then
    /// disagree with the match it recorded - the exact failure the fork mechanism exists to
    /// prevent when used correctly and to cause when used twice.
    /// </remarks>
    private IRandomSource Stream
    {
        get
        {
            // Fast path: the common case is a match that has already tossed at least once.
            if (Streams.TryGetValue(_runtime, out var vorhanden)
                && vorhanden.TryGetValue(Label, out var stream))
                return stream;

            lock (_gate)
            {
                // Re-checked under the lock. Two threads arriving together would otherwise both
                // find nothing and both fork - and then one of those forks would silently be the
                // stream that every later toss comes from, which is a coin sequence that depends on
                // thread timing and on nothing else.
                if (!Streams.TryGetValue(_runtime, out var map))
                {
                    map = new Dictionary<string, IRandomSource>(StringComparer.Ordinal);
                    Streams.Add(_runtime, map);
                }

                if (!map.TryGetValue(Label, out stream))
                {
                    stream = _runtime.Rng.Fork(Label);
                    map[Label] = stream;
                }

                return stream;
            }
        }
    }

    /// <summary>
    /// The key this tosser's stream is remembered under.
    /// </summary>
    /// <remarks>
    /// One label per match-wide stream, and "coin" is the only one today. It is a constant rather
    /// than a parameter because two tossers in the same match must share a stream, and a parameter
    /// would make that a decision every caller could get wrong.
    /// </remarks>
    private const string Label = "coin";

    /// <summary>
    /// What the public feed names as the reason for this tosser's throws (<see cref="RandomOutcomeView.Why"/>):
    /// the card or rule, in English. Null uses the <c>why</c> of each call, which is also the log's reason.
    /// </summary>
    /// <remarks>
    /// Separate from <c>why</c> because the log line is part of the replay fingerprint and keeps its words: a
    /// flip may log the effect it gates ("if you lose the flip, ..."), while a player watching the coin
    /// wants the card that flipped it.
    /// </remarks>
    public string? Caption { get; init; }

    /// <summary>The flip is for a Crit: the public outcome says so (<see cref="RandomOutcomeView.Crit"/>) and a client may show it as one.</summary>
    public bool Crit { get; init; }

    /// <summary>
    /// Tosses one coin.
    /// </summary>
    /// <param name="who">The player tossing it, recorded for the log and the replay.</param>
    /// <param name="why">The card or effect asking for the toss.</param>
    public CoinToss Toss(PlayerId who, string why)
    {
        var toss = TossOne(who, why);
        Show(who, why, [toss]);
        return toss;
    }

    /// <summary>One draw from the stream and its log line; shown by the public method that called it.</summary>
    private CoinToss TossOne(PlayerId who, string why)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(why);

        var face = Stream.NextInt(2) == 0 ? CoinFace.Heads : CoinFace.Tails;

        _runtime.Log($"{who} tosses for {why}: {(face == CoinFace.Heads ? "heads" : "tails")}.");

        return new CoinToss(face, who, why);
    }

    /// <summary>
    /// Writes one call's coins into the match's public feed: one entry with every coin of the call.
    /// </summary>
    /// <remarks>
    /// <para>
    /// After the draws and the log lines, and drawing nothing itself, so a shown toss and an unshown one
    /// leave the same stream, the same log and the same events behind.
    /// </para>
    /// <para>
    /// <b>Only for a seated player.</b> A toss in a match always names one; a bare test runtime over an
    /// empty state has nobody to show it to, and the feed refuses an unknown player because a snapshot
    /// holding one could not be restored. A call beyond <see cref="RandomOutcomeLog.MaxResults"/> coins - no
    /// printed card comes near it - is shown as consecutive entries rather than refused.
    /// </para>
    /// </remarks>
    private void Show(PlayerId who, string why, IReadOnlyList<CoinToss> tosses)
    {
        if (tosses.Count == 0 || !_runtime.State.TryGetPlayer(who, out _))
            return;

        var faces = tosses.Select(toss => toss.Face == CoinFace.Heads ? 1 : 2).ToArray();
        var shownWhy = string.IsNullOrWhiteSpace(Caption) ? why : Caption;
        for (var start = 0; start < faces.Length; start += RandomOutcomeLog.MaxResults)
            _runtime.State.RandomOutcomes.Record(who, RandomOutcomeKind.Coin, 2,
                faces[start..Math.Min(faces.Length, start + RandomOutcomeLog.MaxResults)], shownWhy, Crit);
    }

    /// <summary>
    /// Tosses several coins at once.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Ordered, and the order is part of the answer.</b> "Flip two coins" is not the same as
    /// "flip two coins and reverse if the first is tails", and a card that cares has to be able to
    /// say so. Returning them in draw order means the caller can inspect index 0 rather than
    /// re-deriving which one came first.
    /// </para>
    /// <para>Shown as one throw with all <paramref name="count"/> coins (nothing for zero).</para>
    /// </remarks>
    /// <param name="who">The player tossing them.</param>
    /// <param name="why">The card or effect asking.</param>
    /// <param name="count">How many to toss. Zero is allowed and produces nothing.</param>
    public IReadOnlyList<CoinToss> Toss(PlayerId who, string why, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var ergebnis = new CoinToss[count];

        for (var i = 0; i < count; i++)
            ergebnis[i] = TossOne(who, why);

        Show(who, why, ergebnis);
        return ergebnis;
    }

    /// <summary>
    /// Tosses until one of them lands a particular way.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Bounded, always.</b> A rule that says "flip until you get tails" has no other exit, and
    /// an unbounded loop over a deterministic stream is a hang with a seed attached. The bound is
    /// generous enough that a legitimate game never reaches it and small enough that the failure is
    /// a clear exception rather than a match that stops responding.
    /// </para>
    /// <para>
    /// <b>The stream is consumed exactly as the drawn coins say.</b> One draw per toss, including
    /// the last one - stopping after the check would skip the draw that produced the match, and
    /// every later coin in the match would then be wrong.
    /// </para>
    /// <para>
    /// Shown as one throw with every coin it took: the coins that missed, then the one that matched.
    /// </para>
    /// </remarks>
    /// <param name="who">The player tossing.</param>
    /// <param name="why">The card or effect asking.</param>
    /// <param name="until">The face to stop on.</param>
    /// <returns>The toss that matched, and how many it took.</returns>
    /// <exception cref="InvalidOperationException">
    /// No toss matched within <see cref="MaxTosses"/>. That is a stream that would otherwise hang
    /// the match, so it fails loudly.
    /// </exception>
    public CoinToss TossUntil(
        PlayerId who,
        string why,
        CoinFace until)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(why);

        var geworfen = new List<CoinToss>();

        for (var i = 1; i <= MaxTosses; i++)
        {
            var toss = TossOne(who, why);
            geworfen.Add(toss);

            if (toss.Face == until)
            {
                Show(who, why, geworfen);
                return toss;
            }
        }

        // The coins were thrown and logged; they are shown before the rule reports its broken loop.
        Show(who, why, geworfen);
        throw new InvalidOperationException(
            $"Tossing for {why} did not produce {until} within {MaxTosses} tosses.");
    }

    /// <summary>
    /// How many tosses <see cref="TossUntil"/> will make before giving up.
    /// </summary>
    /// <remarks>
    /// A hundred is far past any honest game state - a fair coin fails to produce one face in a
    /// hundred tries with probability two to the hundredth power - and small enough that a broken
    /// rule is reported instead of running until somebody notices the match has stopped.
    /// </remarks>
    public const int MaxTosses = 100;

    /// <summary>
    /// How many of a set of coins came up a particular way.
    /// </summary>
    /// <param name="tosses">The results to count.</param>
    /// <param name="face">The face to count.</param>
    public static int CountOf(IReadOnlyList<CoinToss> tosses, CoinFace face)
    {
        ArgumentNullException.ThrowIfNull(tosses);

        var anzahl = 0;

        foreach (var toss in tosses)
        {
            if (toss.Face == face)
                anzahl++;
        }

        return anzahl;
    }
}