// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>Who moves next in the VCard lesson, and how.</summary>
public enum VCardLessonMove
{
    /// <summary>The match is over, or nobody the lesson knows is asked.</summary>
    Nothing,
    /// <summary>The learner is asked a question by a card effect: the table shows it, the veil steps aside.</summary>
    LearnerAnswers,
    /// <summary>The sparring partner is asked: the bot answers it.</summary>
    BotAnswers,
    /// <summary>The sparring partner acts.</summary>
    BotActs,
    /// <summary>A phase where the learner's only offer is "continue": the lesson presses it.</summary>
    Continue,
    /// <summary>The learner acts on the table.</summary>
    LearnerActs,
}

/// <summary>
/// The lesson's turn order, Godot-free: a question an effect asks comes before every action (the rules refuse
/// actions while one is open, 4.6.4.7), and whose question it is decides who answers - not whose priority it is.
/// </summary>
/// <remarks>
/// <b>Why a question gets its own branch.</b> The lesson first knew only priority: the bot acted when it had
/// priority, the learner otherwise. A question asked of the sparring partner during the learner's turn would have
/// left the learner with nothing to do and the bot waiting for priority it never gets; a question asked of the
/// learner had no way back to the engine (the screen's answer callback was empty). The lesson's own cards raise no
/// question today (fx report), but effects grow, so both paths exist and are tested.
/// </remarks>
public static class VCardLessonTurns
{
    /// <param name="autoWindows">
    /// A Reinforcement window in the sparring partner's turn that offers the learner nothing but a pass is passed by the lesson
    /// (<see cref="VCardLessonMove.Continue"/>), so a lesson that never asks about windows never waits on one.
    /// </param>
    public static VCardLessonMove Next(MatchEngine engine, PlayerId learner, PlayerId opponent, bool autoWindows = false)
    {
        ArgumentNullException.ThrowIfNull(engine);
        if (engine.Outcome is not null) return VCardLessonMove.Nothing;
        if (engine.State.PendingDecisions.Count > 0)
        {
            var asked = engine.State.PendingDecisions[0].Player;
            return asked == learner ? VCardLessonMove.LearnerAnswers
                : asked == opponent ? VCardLessonMove.BotAnswers : VCardLessonMove.Nothing;
        }
        var seat = engine.State.PriorityPlayer;
        if (seat == opponent) return VCardLessonMove.BotActs;
        if (seat != learner) return VCardLessonMove.Nothing;
        var view = engine.ViewFor(seat);
        var own = view.LegalActions.Where(offer => offer.Action.Player == learner).ToArray();
        var onlyPass = own.Length > 0 && own.All(offer => offer.Action is PassPriorityAction);
        var window = autoWindows && engine.State.ActivePlayer == opponent && onlyPass;
        return own is [{ Action: PassPriorityAction }] && engine.State.Phase != VCardRules.PhaseMain || window
            ? VCardLessonMove.Continue : VCardLessonMove.LearnerActs;
    }
}
