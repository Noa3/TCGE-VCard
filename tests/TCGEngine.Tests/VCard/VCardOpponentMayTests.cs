// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round 4 (cards3): "Your Opp. may/can X" - X, printed in the opponent's words, is resolved by the opponent as "you": they
/// are asked (4.5.2.7), they choose, and it acts on their deck, hand and VTubers. Each on a real card, with the "no".
/// </summary>
/// <remarks>On <see cref="VCardEffectFixture"/>: stacked libraries, rules version 9's open start, seat 0 (Me) active first.</remarks>
public sealed class VCardOpponentMayTests
{
    private const string Lampchamp = "vcard:rs-150"; // Mascot Snap: Draw 2 cards. Your Opp. can search their deck for a Mascot.
    private const string FeFe = "vcard:aw-049";      // Water PL8 Lock: Positive: +2 PL to a Backstage VT you control. Your Opp. may swap
                                                     // the position of 2 of their VT's or draw 1 card. Negative: ...
    private const string Pestonini = "vcard:rs-128"; // a Mascot to search for

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static int CountIn(VCardEffectFixture fixture, ZoneId zone, string cardId) =>
        fixture.Zone(zone).Count(id => fixture.State.Cards.GetDefinition(id).Id == cardId);

    [Fact]
    public void LampchampLetsTheOpponentSearchTheirDeckForAMascotAndTheyMayDecline()
    {
        foreach (var accept in new[] { true, false })
        {
            var theirs = Enumerable.Repeat(Fire, 7).Append(Pestonini).ToList(); // the Mascot waits in their library
            var fixture = new VCardEffectFixture([Lampchamp], theirs);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var mine = fixture.Hand(fixture.Me).Count;

            // "Draw 2 cards." for Me; then "Your Opp. can search their deck for a Mascot." is asked to the opponent.
            Assert.True(fixture.Play(fixture.Me, Lampchamp).Accepted);
            var question = fixture.Question();
            Assert.Equal(fixture.Opponent, question.Player);
            Assert.Equal(DecisionKind.YesNo, question.Kind);
            fixture.Answer(accept ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.Equal(mine - 1 + 2, fixture.Hand(fixture.Me).Count);
            Assert.Equal(accept ? 1 : 0, CountIn(fixture, ZoneId.Of(ZoneKind.Hand, fixture.Opponent), Pestonini));
            Assert.Equal(accept ? 0 : 1, CountIn(fixture, ZoneId.Of(ZoneKind.Library, fixture.Opponent), Pestonini));
        }
    }

    [Fact]
    public void FeFeLetsTheOpponentChooseTheirDrawAndADeclineLeavesThemAsTheyWere()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([FeFe], []);
            var fefe = fixture.Place(fixture.Me, FeFe, VCardRules.ActiveSpot(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            var theirs = fixture.Hand(fixture.Opponent).Count;

            // Positive (Active): "+2 PL to a Backstage VT you control" (Me's only one), then the opponent's choice.
            Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = fefe.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);
            Assert.Equal(2, fixture.PowerLevel(fixture.Card(back.Id)));
            var may = fixture.Question();
            Assert.Equal(fixture.Opponent, may.Player);
            fixture.Answer(accept ? "yes" : "no");
            if (accept)
            {
                var choice = fixture.Question();
                Assert.Equal(fixture.Opponent, choice.Player);
                fixture.Answer(choice.Options.First(option => option.Label.Contains("draw", StringComparison.OrdinalIgnoreCase)).Id);
            }

            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(theirs + (accept ? 1 : 0), fixture.Hand(fixture.Opponent).Count);
        }
    }
}
