// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// [final7] WIP: the Active World's rule that the first time a player fails a Crit on their turn they may attempt that Crit
/// again; if they do, they give the price (-1 PL to a VT they control) whether the second attempt succeeds or fails.
/// Every Crit flip of the module resumes here for the question between the first flip and the rest of its step.
/// </summary>
public sealed partial class VCardRules
{
    private const string CritFailedFact7 = "crit-failed";
    private const int CritRetryGate7 = 1;
    private const int CritRetrySearch7 = 2;
    private const int CritRetryForEach7 = 3;
    private const int CritRetryEach7 = 4;
    private const int CritRetryTouched7 = 5;
    private const int CritRetryOr7 = 6;

    /// <summary>The Active World's price for the retry (the signed PL change its rule prints), or null when no World carries it.</summary>
    private int? CritRetryPrice7(MatchState state) => WorldCap5(state, VCardFinal7.CritRetry);

    /// <summary>The After Combat steps are no turn (7.1.0.2), so a Crit in them is not "on their turn".</summary>
    private bool AfterCombat7(MatchState state) =>
        Effects(state)?.Queue.Any(entry => entry.Kind is { } kind
            && (kind.StartsWith("ac-", StringComparison.Ordinal) || kind == "after-combat-cleanup")) == true;

    /// <summary>The name of the Active World that carries the rule, or a neutral word when its card is gone.</summary>
    private string CritRetryName7(MatchState state) =>
        ActiveWorld(state).Where(world => HasRule5(world, VCardFinal7.CritRetry))
            .Select(world => state.Cards.GetDefinition(world.Id).Name).FirstOrDefault() ?? "The Active World";

    /// <summary>
    /// [after a Crit of <paramref name="flipper"/> failed] Asks the retry question when the rule applies: the Active World
    /// carries it, it is the flipper's turn (not After Combat), this is their first failed Crit this turn and they control a
    /// VTuber for the price. A failure enters the turn's history whether or not the World is there yet, as every other "the
    /// first time ... each turn" does (<c>RaiseWatch5</c>). True when the question was asked.
    /// </summary>
    private bool StartRetry7(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId flipper, int site)
    {
        if (flipper != state.ActivePlayer || AfterCombat7(state))
            return false;
        BumpTurn(state, flipper, CritFailedFact7);
        if (TurnCount(state, flipper, CritFailedFact7) > 1 || CritRetryPrice7(state) is not { } price || OwnVts(state, flipper).Count == 0)
            return false;
        entry.CritRetry7 = 1;
        entry.CritRetrySite7 = site;
        Ask(state, entry, runtime, flipper, DecisionKind.YesNo,
            $"{CritRetryName7(state)}: attempt the failed Crit again? If you do, {price} PL to a VT you control.",
            [new DecisionOption("yes", "Yes"), new DecisionOption("no", "No")], 1, 1);
        return true;
    }

    /// <summary>Asks the retry's price: a VTuber the flipper controls gets the rule's Power Level change.</summary>
    private void AskRetryVt7(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId flipper)
    {
        var price = CritRetryPrice7(state) ?? 0;
        Ask(state, entry, runtime, flipper, DecisionKind.ChooseTarget,
            $"{CritRetryName7(state)}: choose a VT you control to get {price} PL.",
            OwnVts(state, flipper).Select(vt => new DecisionOption($"card:{vt.Id.Value}", CardLabel(state, vt), vt.Id)).ToList(), 1, 1);
    }

    /// <summary>Applies the price to the VTuber the flipper chose.</summary>
    private void ApplyRetryVt7(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId flipper)
    {
        var price = CritRetryPrice7(state) ?? 0;
        var answer = TakeAnswer(entry);
        var vt = OwnVts(state, flipper).FirstOrDefault(card => answer.Contains($"card:{card.Id.Value}"))
                 ?? OwnVts(state, flipper).FirstOrDefault();
        if (vt is null)
            return;
        AddPowerLevel(vt, price);
        runtime.Log($"{CritRetryName7(state)}: {state.Cards.GetDefinition(vt.Id).Name} gets {price} PL.");
    }

    /// <summary>
    /// [called on re-entry where a retry question was asked] Takes the yes/no answer or the VTuber answer: on "yes" it
    /// flips the Crit again (the whole Crit(X), a normal flip) and asks for the VTuber, returning true while it waits;
    /// otherwise it finishes and returns the final result in <paramref name="success"/> (the first result when declined).
    /// </summary>
    private bool ResumeRetry7(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId flipper,
        Func<bool> flipAgain, out bool success)
    {
        success = false;
        if (entry.CritRetry7 == 1)
        {
            if (TakeAnswer(entry).FirstOrDefault() != "yes")
            {
                entry.CritRetry7 = 0;
                entry.CritRetrySite7 = 0;
                return false;
            }

            entry.CritRetry7 = 2;
            runtime.Log($"{state.Player(flipper).DisplayName} attempts the Crit again.");
            success = flipAgain();
            entry.CritRetrySuccess7 = success;
            AskRetryVt7(state, entry, runtime, flipper);
            return true;
        }

        ApplyRetryVt7(state, entry, runtime, flipper);
        entry.CritRetry7 = 0;
        entry.CritRetrySite7 = 0;
        success = entry.CritRetrySuccess7;
        return false;
    }

    /// <summary>One Crit of a line (8.1 Crit): the widget fails if "fail their next Crit" is pending; coins are shown and logged.</summary>
    private void FlipCrit7(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId flipper, int crit)
    {
        // Every seat sees the coins under the card's name (PlayerView.RandomOutcomes); the log keeps the line's own words.
        var tosses = ForcedCritFail5(state, runtime, entry, flipper, crit) // [v1] "cause your Opp. to fail their next Crit"
                     ?? new CoinTosser(runtime) { Crit = true, Caption = _catalogue.Find(entry.CardId)?.Name }.Toss(flipper, line.Text, crit);
        entry.CritCoins = crit;
        entry.Successes = CoinTosser.CountOf(tosses, CoinFace.Heads);
        entry.Fails = crit - entry.Successes;
        if (entry.Successes > 0)
            RaiseWatch5(state, VCardWatchEvents.CritSuccess, flipper, null); // [v1] "The first time you Crit successfully each turn"
        runtime.Log(crit == 1
            ? entry.Successes == 1 ? "Crit: success." : "Crit: fail."
            : $"Crit({crit}): {entry.Successes} success(es), {entry.Fails} fail(s).");
    }

    /// <summary>
    /// [after a line's Crit was flipped] Opens the Crit window if the opponent holds a response (the line waits and
    /// comes back to <c>AfterCritWindow</c>), otherwise the line's outcome from the flip.
    /// </summary>
    private LineVerdict FinishCrit7(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId flipper, int crit)
    {
        if (OpenEffectWindow(state, entry, new VCardQueueItem { Kind = EventCrit, Card = entry.Source, Player = flipper.Value }))
        {
            entry.CritStage = 1;
            return LineVerdict.Wait;
        }

        return CritVerdict(entry, line, crit);
    }

    /// <summary>[the search Crit of a Havoc] Flips the Crit once; a success raises CritSuccess (only the final result does).</summary>
    private bool TossSearchCrit7(MatchState state, IEffectRuntime runtime, VCardPendingEffect entry, PlayerId player, int crit, string why)
    {
        var tosses = ForcedCritFail5(state, runtime, entry, player, crit)
                     ?? new CoinTosser(runtime) { Crit = true, Caption = why }.Toss(player, "they must Crit: On fail, they do not search", crit);
        var success = CoinTosser.CountOf(tosses, CoinFace.Heads) > 0;
        if (success)
            RaiseWatch5(state, VCardWatchEvents.CritSuccess, player, null);
        return success;
    }

    /// <summary>[the outcome of the search Crit] Success: the search goes ahead (null). Fail: the search stops here.</summary>
    private StepOutcome? SearchCritResult7(MatchState state, IEffectRuntime runtime, PlayerId player, bool success)
    {
        if (success)
        {
            runtime.Log($"{state.Player(player).DisplayName} Crits before searching their deck: success, the search goes ahead.");
            return null;
        }

        runtime.Log($"{state.Player(player).DisplayName} Crits before searching their deck: fail, they do not search.");
        return StepOutcome.Stop;
    }

    /// <summary>
    /// "For each ..., Crit" is one Crit per counted thing (8.1), each with its own success or fail; a Crit(X) is one Crit of X
    /// coins. Such a line asks at the first single coin that failed, and only that one is flipped again.
    /// </summary>
    private static bool SeparateCrits7(VCardLine line) => line.Gates.Any(gate => gate is { Kind: VCardGateKind.Crit, Count: not null });

    /// <summary>The second attempt of one failed Crit among the counted ones of a line: its result takes the failed one's place.</summary>
    private bool FlipOneAgain7(MatchState state, VCardPendingEffect entry, VCardLine line, IEffectRuntime runtime, PlayerId flipper)
    {
        var tosses = ForcedCritFail5(state, runtime, entry, flipper, 1)
                     ?? new CoinTosser(runtime) { Crit = true, Caption = _catalogue.Find(entry.CardId)?.Name }.Toss(flipper, line.Text, 1);
        var success = CoinTosser.CountOf(tosses, CoinFace.Heads) > 0;
        if (success)
        {
            entry.Successes++;
            entry.Fails--;
            if (entry.Successes == 1) // the other Crits of the line raised it already
                RaiseWatch5(state, VCardWatchEvents.CritSuccess, flipper, null);
        }

        runtime.Log(success ? "Crit: success." : "Crit: fail.");
        return success;
    }

    /// <summary>How many of the VTubers were flipped for before the one whose Crit asked the retry question; 0 on the first pass.</summary>
    private static int CritsDone7(VCardPendingEffect entry, int site, IReadOnlyList<CardInstance> vts) =>
        entry.CritRetrySite7 == site || entry.HelmetSite9 == site // [final9] or the window after it (Swagger's Helmet)
            ? vts.TakeWhile(vt => vt.Id.Value != entry.CritRetryVt7).Count() : 0;

    /// <summary>
    /// The Crit of one VTuber in a "for each VT" instruction, with its retry and [final9] the window after it (Swagger's Helmet,
    /// <c>Crit9</c>); null while a question or the window is open.
    /// </summary>
    private bool? CritFor7(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, PlayerId flipper, int site, CardInstance vt,
        string name, string text)
    {
        if (Crit9(state, entry, runtime, flipper, site, () => TossCoin7(state, entry, runtime, name, flipper, text)) is { } success)
            return success;
        entry.CritRetryVt7 = vt.Id.Value;
        return null;
    }

    /// <summary>
    /// One coin of a Crit instruction, flipped for <paramref name="flipper"/> under the card's name. [final9] A Crit like any:
    /// "cause your Opp. to fail their next Crit" makes it fail (Cutie Pie), and a success is a "Crit successfully" (Batsard Cat).
    /// </summary>
    private bool TossCoin7(MatchState state, VCardPendingEffect entry, IEffectRuntime runtime, string caption, PlayerId flipper, string text)
    {
        var success = ForcedCritFail5(state, runtime, entry, flipper, 1) is null
                      && new CoinTosser(runtime) { Crit = true, Caption = caption }.Toss(flipper, text).Face == CoinFace.Heads;
        if (success)
            RaiseWatch5(state, VCardWatchEvents.CritSuccess, flipper, null);
        return success;
    }
}
