// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// How a game tracks what a player has. One implementation per TCG, because the question "what is
/// this player's score" does not have one answer.
///
/// The core holds a single number named <see cref="PlayerState.Life"/>. What it means differs: one game
/// counts life down, another counts points up, another counts cards taken and loses when enough are
/// gone. So the number stays a number and what it *means* comes from the game module, which is the
/// only place that knows the answer.
///
/// Why this is an interface rather than a class: the alternative is a base class in the core with
/// a subclass per game, and every one of them would be an `if (game == ...)` wearing a disguise.
/// The engine asks the game; the game answers.
/// </summary>
public interface IScoreSystem
{
    /// <summary>Stable id, e.g. "life" or "life-and-prizes". Part of replay compatibility.</summary>
    string Id { get; }

    /// <summary>
    /// The name a player sees for their score. "Life total", "Life Points", "Prizes" - the client
    /// renders this, so it is data and not a hard-coded string somewhere in the UI.
    /// </summary>
    string DisplayName { get; }

    /// <summary>Whether the score is public. A score counted from a hidden zone is not; a life total is.</summary>
    bool IsPublic { get; }
    /// <summary>Opt in only when positive GainLife results mean life gain, not prizes or another score.</summary>
    bool SupportsLifeGainPresentation => false;

    /// <summary>Starting value per player, for this format.</summary>
    int StartingScore { get; }

    /// <summary>The current score. Reached only when <see cref="IsPublic"/> is true.</summary>
    int ScoreOf(MatchState state, PlayerId player);

    /// <summary>
    /// Applies a change and returns what the score actually became.
    /// </summary>
    /// <remarks>
    /// Returning the real result rather than assuming is what makes a clamped score possible:
    /// a score that cannot go below 0 is not taken to -2 by an effect that "loses 5" against a player
    /// on 3, and is not recorded as if it had.
    /// </remarks>
    int ChangeScore(MatchState state, PlayerId player, int delta);

    /// <summary>
    /// True when this player's score has reached a losing state.
    /// </summary>
    /// <remarks>
    /// Separate from <see cref="ChangeScore"/> because the two are different questions. One game loses
    /// at 0 or less, another at exactly 0, another when a count of cards is used up and the life total is
    /// irrelevant - and asking the game is the only way to tell those apart without a condition per TCG
    /// in the core.
    /// </remarks>
    bool IsDefeated(MatchState state, PlayerId player);

    /// <summary>The reason shown in the log when this player is eliminated. Null while they are playing.</summary>
    string? DefeatReason(MatchState state, PlayerId player);
}

/// <summary>
/// The resource kinds a player can hold, named by the game rather than by the core.
/// </summary>
/// <remarks>
/// This is deliberately a string-keyed bag, because the alternatives are worse: an enum would put a
/// game without resources, an energy game's "spent energy this turn" and a game's five coloured pools
/// into the same type, and every user would then need a null check. A bag with game-chosen keys
/// costs a dictionary lookup and buys the ability to add a resource type without a core change.
/// </remarks>
public static class ResourceKind
{
    /// <summary>A generic pool a game can use for anything. Prefixed so a colour cannot collide.</summary>
    public const string Generic = "generic";

    /// <summary>True when the key belongs to no game and is a bare, unstructured counter.</summary>
    public static bool IsGeneric(string key) =>
        !key.StartsWith(SharedResourcePrefixes.Mana, StringComparison.Ordinal)
        && !key.StartsWith(SharedResourcePrefixes.Prize, StringComparison.Ordinal);

    /// <summary>Returns a key in the game's own namespace, refusing one that is not.</summary>
    /// <remarks>
    /// A key is used as a dictionary key and ends up in replays and client payloads. A typo in a
    /// prefix would otherwise create a second, invisible pool - and a player would watch mana they
    /// produced vanish into somewhere the rules cannot see.
    /// </remarks>
    public static string Scoped(string prefix, string name)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            throw new ArgumentException("Resource prefix must not be empty.", nameof(prefix));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Resource name must not be empty.", nameof(name));

        return prefix + name;
    }
}

/// <summary>
/// The life-total scoring every game gets unless it defines its own, kept in the core only because it
/// is the one case a game module is not required to repeat.
/// </summary>
public sealed class DefaultLifeScoreSystem : IScoreSystem
{
    public string Id => "core.life";

    public string DisplayName => "Life total";

    public bool IsPublic => true;

    public int StartingScore => 20;

    public int ScoreOf(MatchState state, PlayerId player) => state.Player(player).Life;

    public int ChangeScore(MatchState state, PlayerId player, int delta)
    {
        var p = state.Player(player);
        p.Life += delta;
        return p.Life;
    }

    public bool IsDefeated(MatchState state, PlayerId player) => state.Player(player).Life <= 0;

    public string? DefeatReason(MatchState state, PlayerId player) =>
        state.Player(player).Life <= 0 ? "Life total reached 0 or less" : null;
}

/// <summary>
/// Prefixes the currently implemented games use. Not a closed set - a new game brings its own.
/// </summary>
public static class SharedResourcePrefixes
{
    public const string Mana = "mana.";
    public const string Prize = "prize.";
}
