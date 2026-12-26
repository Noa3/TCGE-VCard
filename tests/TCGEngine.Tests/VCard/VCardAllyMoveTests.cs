// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round 4 (cards3): moving Allies (8.2.2.5-6) - an attached Ally detaches and attaches to another VTuber its player controls,
/// never to one that may not hold it (8.1 Submerge, a Shield's host rule) - each on a real card with a case where nothing moves.
/// </summary>
/// <remarks>On <see cref="VCardEffectFixture"/>: stacked libraries, rules version 9's open start, seat 0 (Me) active first.</remarks>
public sealed class VCardAllyMoveTests
{
    private const string Dragoons = "vcard:rs-137";        // Mascot Snap: Move an Opp's Ally to a different Opp's VT.
    private const string Benson = "vcard:rs-145";          // Mascot Snap: Attach one of your discarded Ally's to a Backstage VT you control.
    private const string ForTheAlliance = "vcard:dc-264";  // Ally: Passive: +1 PL to this VT. At the start of your turn, you may move this
                                                           // Ally to a Backstage VT you control. At the end of your turn, discard this Ally
                                                           // if it is attached to your Active VT.
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: ...
    private const string FireShield = "vcard:rs-169";      // Ally: Must be attached to a Fire VT. ...

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Attachments(PlayerId player, int slot) => ZoneId.OfSlot(ZoneKind.AttachedSupport, player, slot);

    /// <summary>Puts an Ally from the player's library or hand onto one of their VTubers - fixture setup, not a play.</summary>
    private static CardInstance Attach(VCardEffectFixture fixture, PlayerId player, string ally, CardInstance host, int slot)
    {
        var card = fixture.Place(player, ally, Attachments(player, slot));
        card.AttachedTo = host.Id;
        return card;
    }

    [Fact]
    public void DragoonsMovesAnOpponentsAllyToTheirOtherVtButNotWhereItMayNotGo()
    {
        foreach (var shield in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Dragoons], [shield ? FireShield : CriticalCondition, Fire, Water]);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirActive = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var theirBack = fixture.Place(fixture.Opponent, Water, VCardRules.BackstageSlot(fixture.Opponent, 0));
            var ally = Attach(fixture, fixture.Opponent, shield ? FireShield : CriticalCondition, theirActive, 0);
            fixture.ToMain(fixture.Me);

            // "Move an Opp's Ally to a different Opp's VT": their only other VTuber is a Water one - a Fire Shield may not go there.
            Assert.True(fixture.Play(fixture.Me, Dragoons).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var moved = fixture.Card(ally.Id);
            Assert.Equal(shield ? theirActive.Id : theirBack.Id, moved.AttachedTo);
            Assert.Equal(Attachments(fixture.Opponent, shield ? 0 : 1), moved.Zone);
            Assert.Equal(!shield, fixture.State.EventLines.Any(line => line.Contains("moves to", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public void BensonAttachesADiscardedAllyToABackstageVtAndWithoutOneNothingHappens()
    {
        foreach (var backstage in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Benson, CriticalCondition], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var back = backstage ? fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0)) : null;
            var discarded = fixture.Place(fixture.Me, CriticalCondition, ZoneId.Of(ZoneKind.Graveyard, fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Benson).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var ally = fixture.Card(discarded.Id);
            if (back is null)
            {
                Assert.Equal(ZoneKind.Graveyard, ally.Zone.Kind); // no Backstage VTuber: nothing to attach it to
                continue;
            }

            Assert.Equal(back.Id, ally.AttachedTo);
            Assert.Equal(Attachments(fixture.Me, 1), ally.Zone);
        }
    }

    [Fact]
    public void ForTheAllianceIsDiscardedAtTheEndOfTheTurnOnlyFromTheActiveVt()
    {
        foreach (var onActive in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ForTheAlliance], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            var card = fixture.InHand(fixture.Me, ForTheAlliance);
            var play = onActive
                ? new PlayCardAction { Card = card, Player = fixture.Me }
                : new PlayCardAction { Card = card, Player = fixture.Me, Targets = [back.Id] };
            Assert.True(fixture.Engine.Submit(play).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);

            // "At the end of your turn, discard this Ally if it is attached to your Active VT."
            fixture.ToMain(fixture.Opponent);
            var ally = fixture.Card(card);
            if (onActive)
            {
                Assert.Equal(ZoneKind.Graveyard, ally.Zone.Kind);
                continue;
            }

            Assert.Equal(back.Id, ally.AttachedTo);
            Assert.Equal(ZoneKind.AttachedSupport, ally.Zone.Kind);
        }
    }
}
