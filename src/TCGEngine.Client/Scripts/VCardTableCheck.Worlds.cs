// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The VCard table check's part for rules version 12: a World's own ability used by a click on the World card, and a
/// question that wants two of its three alternatives, answered on two rows of the rail. Both seats' cards are stacked by
/// <see cref="VCardTableScenario.WorldAbilityDecks"/>; the managed tests play the same moves on the engine alone.
/// </summary>
public partial class VCardTableCheck
{
    private async Task PlayWorldAbility()
    {
        var (mine, theirs) = VCardTableScenario.WorldAbilityDecks();
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["world-mine"] = mine, ["world-theirs"] = theirs };
        var engine = new MatchEngine(new MatchConfig
        {
            Players = [new PlayerConfig { DisplayName = "Du", DeckListId = "world-mine" }, new PlayerConfig { DisplayName = "Gegner", DeckListId = "world-theirs" }],
            Options = new Dictionary<string, string>
            {
                ["format"] = VCardFormat.Standard.Name, [VCardRules.StackedLibraryKey] = "true", [VCardRules.StartingPlayerKey] = "0",
            },
        }, new VCardRules(VCardCatalog.Load(), decks), decks, seed: VCardTableScenario.Seed);
        var me = engine.State.Players[0].Id;
        ResyncHud(engine.ViewFor(me)); // a match of its own: the badges' points start over
        _screen.Bind(action => _sent.Add(action), (id, picks) => _answers.Add((id, picks.ToArray())));
        bool used = false, choseTwo = false;
        for (var step = 0; step < 300 && engine.Outcome is null && !choseTwo; step++)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                if (request.Player == me && request is { Kind: DecisionKind.ChooseMode, MaxSelections: 2 }) choseTwo = await ChooseTwoOnScreen(engine, me);
                else AnswerFirst(engine, request);
                continue;
            }
            var actor = engine.State.PriorityPlayer;
            var offers = engine.ViewFor(actor).LegalActions;
            var move = actor == me ? VCardTableScenario.NextWorldMove(offers, used) : offers.First(offer => offer.Action is PassPriorityAction);
            if (move.Action is ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId })
            {
                used = true;
                if (await UseWorldOnScreen(engine, me)) continue;
            }
            Submit(engine, move.Action);
        }
        Check(used && choseTwo, $"worlds: the match reached a World's own ability and a question for two (ability {used}, two {choseTwo})");
        _screen.Bind(_ => { }, (id, picks) => _answers.Add((id, picks.ToArray())));
    }

    private async Task<bool> UseWorldOnScreen(MatchEngine engine, PlayerId me)
    {
        var view = engine.ViewFor(me);
        var offer = view.LegalActions.First(candidate => candidate.Action is ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId });
        var card = ((ActivateAbilityAction)offer.Action).Card;
        await Show(view);
        await Frames(10);
        var body = _screen.TableCardsOnScreen().FirstOrDefault(entry => entry["id"].AsInt64() == card.Value);
        Check(body is not null && _screen.LightOf(card) == GlowState.Actionable, $"worlds: {offer.CardName} is lit as a card that can do something");
        if (body is null) return false;
        await Click(body["rect"].AsRect2().GetCenter());
        await Frames(12);
        var expected = UiLocalization.Text("match.vcard.world_ability", offer.CardName ?? "");
        var captions = _screen.ActionRingCaptions();
        var index = Array.FindIndex(captions, caption => caption.Contains(expected, StringComparison.Ordinal));
        Check(index >= 0, $"worlds: the World's round button names its ability in the player's language ('{expected}'; ring: {string.Join(" | ", captions)})");
        if (index < 0) return false;
        var button = _screen.GetNode<CardActionRing>("TableLayer/ActionRing").Buttons[index];
        await Move(button.GetGlobalRect().GetCenter());
        await Frames(6);
        await Shot("worlds-01-ability-ring");
        var before = _sent.Count;
        await Click(button.GetGlobalRect().GetCenter());
        await Frames(4);
        Check(_sent.Count == before + 1 && ReferenceEquals(_sent[^1], offer.Action), $"worlds: the button sends exactly the received offer ({offer.Label})");
        if (_sent.Count != before + 1) return false;
        Submit(engine, _sent[^1]);
        var after = engine.ViewFor(me);
        Check(after.LegalActions.All(candidate => candidate.Action is not ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId }),
            "worlds: the ability is not offered a second time in the same turn");
        await Show(after);
        await Shot("worlds-02-ability-question");
        return true;
    }

    private async Task<bool> ChooseTwoOnScreen(MatchEngine engine, PlayerId me)
    {
        var view = engine.ViewFor(me);
        var decision = view.PendingDecisions[0];
        await Show(view);
        var confirm = _screen.GetNode<Button>("Rail/Content/Buttons/Confirm");
        Check(confirm.Disabled, "worlds: nothing can be confirmed before two are chosen");
        var picks = await SelectOnScreen(view, decision, "other");
        if (picks is null) { AnswerFirst(engine, engine.State.PendingDecisions[0]); return false; }
        Check(picks.Length == 2 && !confirm.Disabled, $"worlds: two rows are chosen and can be confirmed ({string.Join(", ", picks)})");
        await Shot("worlds-03-choose-two");
        var before = _answers.Count;
        await Click(confirm.GetGlobalRect().GetCenter());
        await Frames(4);
        Check(_answers.Count == before + 1 && _answers[^1].Id == decision.Id && _answers[^1].Picks.ToHashSet().SetEquals(picks),
            "worlds: the main button answers with exactly the two chosen alternatives");
        if (_answers.Count != before + 1) { AnswerFirst(engine, engine.State.PendingDecisions[0]); return false; }
        var result = engine.SubmitAnswer(new DecisionAnswer(_answers[^1].Id, _answers[^1].Picks));
        Check(result.Accepted, $"worlds: the rules accept the two alternatives ({result.Error})");
        await Show(engine.ViewFor(me));
        return result.Accepted;
    }
}
