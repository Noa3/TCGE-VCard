// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;

namespace TCGEngine.Server;

public sealed partial class MatchRoom
{
    private enum BotActionFailureSite
    {
        BlockPolicy, AttackPolicy, DamagePolicy, ActionPolicy, UnofferedAction, MissingAction, RulesRefusal,
    }

    private sealed record FailedBotAction(
        MatchEngine Engine,ITcgBot Bot,PlayerId Seat,long LogicalTime,int TurnNumber,
        string Phase,PlayerId ActivePlayer,PlayerId PriorityPlayer,string? CombatStep);

    private FailedBotAction? _failedBotAction;

    // Runtime events advance LogicalTime; explicit turn/phase/priority also distinguish step changes.
    private bool IsBlockedBotAction(PlayerId seat,ITcgBot bot) =>
        _failedBotAction is { } failed && ReferenceEquals(failed.Engine,Engine)
        && ReferenceEquals(failed.Bot,bot) && failed.Seat==seat
        && failed.LogicalTime==Engine!.State.LogicalTime
        && failed.TurnNumber==Engine.State.TurnNumber && failed.Phase==Engine.State.Phase
        && failed.ActivePlayer==Engine.State.ActivePlayer && failed.PriorityPlayer==Engine.State.PriorityPlayer
        && failed.CombatStep==null;

    // Called under the room gate. Never expose the action, bot name or engine refusal text to peers.
    private bool ReportBotActionFailure(PlayerId seat,ITcgBot bot, BotActionFailureSite site,
        IReadOnlyList<LegalAction> offered, out string? failure)
    {
        var engine=Engine!;
        var state=engine.State;
        _failedBotAction=new FailedBotAction(engine,bot,seat,state.LogicalTime,state.TurnNumber,
            state.Phase,state.ActivePlayer,state.PriorityPlayer,null);
        failure=$"Bot seat {seat} could not perform an action.";
        // Fixed categories and public timing/actor facts only; no action, card, exception or refusal text.
        var phase = state.Phase;
        var step = "None";
        Console.Error.WriteLine($"BOT_ACTION_FAILURE: site={site} seat={seat.Value} turn={state.TurnNumber} "
            + $"phase={phase} step={step} priority={state.PriorityPlayer.Value} active={state.ActivePlayer.Value} "
            + $"stepOwner={StepOwner(state).Value} passOffered={offered.Any(value => value.Action is PassPriorityAction)}");
        foreach(var sink in _sinks.Values)
            sink.Send(new ErrorMessage
            {
                Reason="A bot could not perform an action in this match. Its state was preserved.",
            });
        return true;
    }
}
