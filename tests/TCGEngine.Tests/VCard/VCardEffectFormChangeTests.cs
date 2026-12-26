// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// A VTuber stays the same VTuber when its top card changes (4.1.1.3e): by an evolution, or when an effect returns only the
/// evolution card (Ebiko's printed clarification). What the rules and the effects remember about it by a card id has to follow.
/// </summary>
public sealed class VCardEffectFormChangeTests
{
    private const string Ebiko = "vcard:rs-007";       // Water PL8 Snap: If your Opp. evolved a VT last turn, return that card to their deck.
    private const string Chestplate = "vcard:dc-245";  // World: The first time your Opp. targets a VT you control during their turn, +1 PL to a different VT you control.
    private const string SpringBao = "vcard:aw-085";   // Grass PL8 Lock: Feed 1 VT. If this VT participates in combat, return an attached Ally to your hand instead ...
    private const string SpringBao9 = "vcard:aw-086";  // its PL9, no rules text
    private const string Guumi = "vcard:dc-008";       // Mascot Snap: Submerge an Opp's VT. While that VT is Submerged this way, -1 PL to 2 VT's ... when that VT moves.
    private const string HotSwap = "vcard:fp-254";     // Support: Swap the position of 2 of your VT's that are different elements. ...
    private const string CyanideChan = "vcard:rs-181"; // an Ally
    private const string Fire8 = "vcard:rs-049";
    private const string Fire9 = "vcard:rs-050";
    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static void Restore(VCardEffectFixture fixture)
    {
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
    }

    private static CardInstance Evolve(VCardEffectFixture fixture, PlayerId player, string form, CardInstance onto)
    {
        var card = fixture.InHand(player, form);
        var evolved = fixture.Engine.Submit(new PlayCardAction { Card = card, Player = player, Targets = [onto.Id] });
        Assert.True(evolved.Accepted, evolved.Error);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(form, fixture.State.Cards.GetDefinition(card).Id);
        return fixture.Card(card);
    }

    [Fact]
    public void AVtWhoseEvolutionEbikoReturnedIsStillTheTargetedOneForChestplateChamber()
    {
        var fixture = new VCardEffectFixture([Ebiko, Chestplate], [Fire8, Fire9]);
        fixture.Place(fixture.Me, Chestplate, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var active = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var eight = fixture.Place(fixture.Opponent, Fire8, VCardRules.BackstageSlot(fixture.Opponent, 0));
        fixture.ToMain(fixture.Opponent);
        var nine = Evolve(fixture, fixture.Opponent, Fire9, eight);
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Me && fixture.State.Phase == VCardRules.PhaseMain, "Me's Main Phase");

        Assert.True(fixture.Play(fixture.Me, Ebiko).Accepted);
        for (var guard = 0; guard < 40; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                // "+1 PL to a different VT": the targeted VTuber, now its PL8 form, is never among the choices.
                Assert.DoesNotContain(open.Options, option => option.Id == VCardEffectFixture.Option(eight));
                Restore(fixture);
                VCardQuestions.AnswerAll(fixture.Engine);
                continue;
            }

            if (fixture.PowerLevel(fixture.Card(active.Id)) != 0 || fixture.PowerLevel(fixture.Card(eight.Id)) != 0)
                break;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.Equal(ZoneKind.Library, fixture.Card(nine.Id).Zone.Kind);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Opponent, 0), fixture.Card(eight.Id).Zone);
        Assert.Equal((1, 0), (fixture.PowerLevel(fixture.Card(active.Id)), fixture.PowerLevel(fixture.Card(eight.Id))));
    }

    [Fact]
    public void SpringBaoIsStillThisVtAfterItEvolved()
    {
        var fixture = new VCardEffectFixture([SpringBao, SpringBao9, CyanideChan], []);
        var bao = fixture.Place(fixture.Me, SpringBao, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var zone = ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 0);
        if (!fixture.State.TryGetZone(zone, out _))
            fixture.State.RegisterZone(zone);
        var ally = fixture.Place(fixture.Me, CyanideChan, zone);
        ally.AttachedTo = bao.Id;
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = bao.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Evolve(fixture, fixture.Me, SpringBao9, bao);
        Restore(fixture);
        var returned = $"returns {fixture.State.Cards.GetDefinition(ally.Id).Name} to their hand instead of discarding it.";
        var combat = 1 + 2 * VCardFormat.Standard.TurnsPerRound;
        for (var guard = 0; guard < 400 && fixture.State.TurnNumber < combat; guard++)
        {
            if (VCardQuestions.AnswerAll(fixture.Engine) == 0)
                Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Contains(fixture.State.EventLines, line => line.Contains(returned, StringComparison.Ordinal));
    }

    [Fact]
    public void GuumiStillWatchesTheVtItSubmergedAfterThatVtEvolved()
    {
        var fixture = new VCardEffectFixture([Guumi], [HotSwap, Fire8, Fire9, Water, Water]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var active = fixture.Place(fixture.Opponent, Water, VCardRules.ActiveSpot(fixture.Opponent));
        var eight = fixture.Place(fixture.Opponent, Fire8, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var other = fixture.Place(fixture.Opponent, Water, VCardRules.BackstageSlot(fixture.Opponent, 1));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Guumi).Accepted);
        fixture.Question();
        fixture.Answer(VCardEffectFixture.Option(eight));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(1, fixture.Card(eight.Id).CounterTotal(VCardTokens.Submerge));

        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "the Opp's Main Phase");
        var nine = Evolve(fixture, fixture.Opponent, Fire9, eight);
        Assert.Equal(1, nine.CounterTotal(VCardTokens.Submerge));
        Restore(fixture);
        var swap = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Opponent, HotSwap), Player = fixture.Opponent });
        Assert.True(swap.Accepted, swap.Error);
        fixture.Question();
        fixture.Answer($"pair:{active.Id.Value}:{nine.Id.Value}");
        DecisionRequest? asked = null;
        for (var guard = 0; guard < 40 && asked is null; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Player == fixture.Me && open.Prompt.Contains("Abyssal Guumi", StringComparison.Ordinal))
                {
                    asked = open;
                    break;
                }

                // One question at a time: Guumi's may be the next one, and AnswerAll would answer it too.
                var picks = open.Options.Where(option => option.Enabled).Take(Math.Max(1, open.MinSelections)).Select(option => option.Id).ToList();
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, picks)).Accepted);
                continue;
            }

            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.NotNull(asked);
        Assert.Contains(asked!.Options, option => option.Id == VCardEffectFixture.Option(other));
        Assert.Equal(VCardRules.ActiveSpot(fixture.Opponent), fixture.Card(nine.Id).Zone);
    }
}
