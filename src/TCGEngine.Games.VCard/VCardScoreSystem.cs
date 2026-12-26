// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// VCard's score: points, starting at zero, and the format decides how many win (rule 2.1.0.1).
/// </summary>
/// <remarks>
/// <para>
/// <b>Not the inherited life total.</b> <see cref="IGameRules.ScoreSystem"/> defaults to a public life
/// total starting at 20 and lost at zero, which is the right answer for a life-total duel and a wrong one
/// here: VCard has no life, and reaching the target is a <em>win</em>, not a loss to avoid. A module
/// that leaves the default in place tells every client the wrong number in the wrong direction.
/// </para>
/// <para>
/// <b><see cref="IsDefeated"/> stays false on purpose.</b> Reaching the target is a win (7.4.3.2), and
/// running out of cards is explicitly not a loss (8.2.10.1). This module has no losing condition yet,
/// so it says so rather than borrowing the life rule's "0 or less".
/// </para>
/// <para>
/// <b>The score lives in <see cref="PlayerState.Life"/>,</b> because that is the field the engine
/// already carries and snapshots per player. It is points here, and the display name says so; adding a
/// second counter would put match state somewhere the snapshot does not restore.
/// </para>
/// </remarks>
public sealed class VCardScoreSystem : IScoreSystem
{
    private readonly VCardFormat _format;

    /// <summary>Builds the score system for one format, which fixes how many points win.</summary>
    public VCardScoreSystem(VCardFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        _format = format;
    }

    /// <inheritdoc />
    public string Id => "vcard.points";

    /// <inheritdoc />
    public string DisplayName => "Points";

    /// <inheritdoc />
    public bool IsPublic => true;

    /// <inheritdoc />
    public int StartingScore => 0;

    /// <summary>How many points this format needs to win (2.1.0.1).</summary>
    public int PointsToWin => _format.PointsToWin;

    /// <inheritdoc />
    public int ScoreOf(MatchState state, PlayerId player)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Player(player).Life;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Clamped to 0..<see cref="PointsToWin"/>. A score that could pass the target would make "has
    /// won" a range rather than a value, and a card that removes a point from a player on zero must
    /// not be able to record a negative score as if it had done something.
    /// </remarks>
    public int ChangeScore(MatchState state, PlayerId player, int delta)
    {
        ArgumentNullException.ThrowIfNull(state);

        var target = state.Player(player);
        target.Life = Math.Clamp(target.Life + delta, 0, _format.PointsToWin);
        return target.Life;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Always false: this game's score is a way to win, not a resource to lose. The empty-deck rule
    /// (8.2.10.1) reduces power levels instead of ending the game, so there is no losing condition to
    /// report here yet.
    /// </remarks>
    public bool IsDefeated(MatchState state, PlayerId player) => false;

    /// <inheritdoc />
    /// <remarks>
    /// Null, because nothing in this module eliminates a player. Returning a sentence here would
    /// describe a defeat the rules do not have; compare the inherited life system, which reports
    /// "Life total reached 0 or less" - the wrong game's reason.
    /// </remarks>
    public string? DefeatReason(MatchState state, PlayerId player) => null;

    /// <summary>True when this player has reached the format's winning score.</summary>
    public bool HasWon(MatchState state, PlayerId player) =>
        ScoreOf(state, player) >= _format.PointsToWin;
}
