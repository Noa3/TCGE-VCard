// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Answers the questions card effects ask (Core's decision mechanism), the way the stock bot does: the first
/// options, as many as the question requires.
/// </summary>
/// <remarks>
/// <b>Why the older fixtures need this.</b> Before rules version 8 no VCard rule asked anything, so a fixture could
/// drive a match with passes and plays alone. Now a Snap can search the deck (the Water starter's Mascot does),
/// combat ends with "which Backstage VTuber moves up" (7.4.1.2) and "discard down to seven" (7.4.1.4), and the
/// engine refuses every other action while a question is open. The helpers submit an action and then answer what
/// it raised, so each fixture still tests what it tested - with the questions answered rather than ignored.
/// </remarks>
internal static class VCardQuestions
{
    private static readonly System.Text.RegularExpressions.Regex OneSidedSpot = new(@"\b(Your|Opponent's) (Active|Backstage) Spot");

    /// <summary>
    /// The first log line that names a board spot from one player's side ("Your Active Spot", "Opponent's Backstage Spot 2"), or
    /// null. Both players read the same line, so it would be wrong for one of them; such labels belong into questions only.
    /// </summary>
    public static string? OneSidedLogLine(PlayerView view) => view.Log.FirstOrDefault(line => OneSidedSpot.IsMatch(line));

    /// <summary>
    /// Answers what is still open (an opening-hand Erupt asks at the end of setup, 8.1), submits an action, then answers
    /// every question it left open. Returns the action's own result.
    /// </summary>
    public static ActionResult Submit(MatchEngine engine, GameAction action)
    {
        AnswerAll(engine);
        var result = engine.Submit(action);
        if (result.Accepted)
            AnswerAll(engine);
        return result;
    }

    /// <summary>Answers every open question with its first enabled options; returns how many were answered.</summary>
    public static int AnswerAll(MatchEngine engine)
    {
        var answered = 0;
        while (engine.State.PendingDecisions.Count > 0 && engine.Outcome is null)
        {
            var request = engine.State.PendingDecisions[0];
            var count = Math.Max(request.MinSelections, Math.Min(1, request.MaxSelections));
            var picks = request.Options.Where(option => option.Enabled).Take(count).Select(option => option.Id).ToList();
            var result = engine.SubmitAnswer(new DecisionAnswer(request.Id, picks));
            Assert.True(result.Accepted, $"The answer to '{request.Prompt}' was refused: {result.Error}");
            if (++answered > 500)
                throw new InvalidOperationException("More than 500 questions in a row: the effect queue does not settle.");
        }

        return answered;
    }
}
