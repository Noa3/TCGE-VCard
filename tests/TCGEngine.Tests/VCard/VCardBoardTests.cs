// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Rules version 11: where a card goes on the board - an Evolution onto any VTuber its player controls (6.2.2.2h, G11),
/// an Ally onto any VTuber, following it when it moves (4.1.3.5a, 4.1.1.3e, 8.2.2, 8.2.11.2, G14), the lower forms under
/// the evolved VTuber (4.1.1.3, 8.2.11.2, G15) and the Backstage Spot a PL8 VTuber is played onto (3.1.3, 4.1.1.4a, G16).
/// </summary>
/// <remarks>On the effect fixture: stacked libraries, rules version 9's open start, so each test builds its own board.</remarks>
public sealed class VCardBoardTests
{
    private const string Monarch = "vcard:rs-001";       // Water PL8
    private const string MonarchNine = "vcard:rs-002";   // Water PL9, evolves from Monarch
    private const string Bao = VCardEffectFixture.WaterFiller; // Water PL8 (Lock only)
    private const string WaterShield = "vcard:rs-170";   // Ally (its text is refused: a blank body)

    private static List<LegalAction> OffersFor(VCardEffectFixture fixture, CardInstanceId card) =>
        fixture.Rules.GetLegalActions(fixture.State, fixture.Me)
            .Where(offer => offer.Action is PlayCardAction play && play.Card == card)
            .ToList();

    private static ZoneId Attached(PlayerId player, int slot) => ZoneId.OfSlot(ZoneKind.AttachedSupport, player, slot);

    // ------------------------------------------------------------------ G11 6.2.2.2h, G15 4.1.1.3 / 8.2.11.2

    [Fact]
    public void ABackstageVtuberEvolvesInItsOwnSpotAndItsLowerFormLiesUnderItUntilItLeaves()
    {
        var fixture = new VCardEffectFixture([MonarchNine, Monarch], []);
        var active = fixture.Place(fixture.Me, Bao, VCardRules.ActiveSpot(fixture.Me));
        var lower = fixture.Place(fixture.Me, Monarch, VCardRules.BackstageSlot(fixture.Me, 0));
        lower.Counters.Add(new Counter(VCardTokens.PowerLevel, 1));
        fixture.ToMain(fixture.Me);
        var nine = fixture.InHand(fixture.Me, MonarchNine);

        // Only the Backstage Monarch is its lower form: one offer, captioned with its spot; it needs no target (the rules
        // take the only lower form), so the client plays it with one click.
        var offer = Assert.Single(OffersFor(fixture, nine));
        Assert.Equal("Play Monarch onto Backstage Spot 1", offer.Label);
        Assert.Empty(((PlayCardAction)offer.Action).Targets);

        var hand = fixture.Hand(fixture.Me).Count;
        Assert.True(fixture.Engine.Submit(offer.Action).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);

        // The PL9 stands where the PL8 stood, keeps its counters (4.1.1.3e), and its player drew a card (4.1.1.5b).
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 0), fixture.Card(nine).Zone);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(nine)));
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(active.Id).Zone);
        Assert.Equal(hand - 1 + 1, fixture.Hand(fixture.Me).Count);

        // G15: the lower form lies under it, out of play - not in the discard pile (Ash counts), not on the board.
        Assert.Equal(ZoneKind.OutsideTheGame, fixture.Card(lower.Id).Zone.Kind);
        Assert.DoesNotContain(lower.Id, fixture.Zone(ZoneId.Of(ZoneKind.Graveyard, fixture.Me)));
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me),
            offer => offer.Action is ActivateAbilityAction locked && locked.Card == lower.Id);

        // 8.2.11.2: when the VTuber is returned to its deck, its evolutions are discarded.
        fixture.Engine.Runtime.MoveCard(nine, ZoneId.Of(ZoneKind.Library, fixture.Me));
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(lower.Id).Zone.Kind);
    }

    [Fact]
    public void AnEvolutionIsOfferedOncePerLowerFormAndANamedTargetMustBeOne()
    {
        var fixture = new VCardEffectFixture([MonarchNine, Monarch, Monarch], []);
        var active = fixture.Place(fixture.Me, Monarch, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Monarch, VCardRules.BackstageSlot(fixture.Me, 1));
        var bao = fixture.Place(fixture.Me, Bao, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.ToMain(fixture.Me);
        var nine = fixture.InHand(fixture.Me, MonarchNine);

        var offers = OffersFor(fixture, nine);
        Assert.Equal(["Play Monarch", "Play Monarch onto Backstage Spot 2"], offers.Select(offer => offer.Label));
        Assert.Empty(((PlayCardAction)offers[0].Action).Targets); // the Active one: what the rules take without a target
        Assert.Equal([fixture.State.Zone(VCardRules.BackstageSlot(fixture.Me, 1)).Order.Single()], ((PlayCardAction)offers[1].Action).Targets);

        var wrong = fixture.Engine.Submit(new PlayCardAction { Card = nine, Player = fixture.Me, Targets = [bao.Id] });
        Assert.False(wrong.Accepted);
        Assert.Contains("6.2.2.2h", wrong.Error);

        // Without a target the Active VTuber evolves, as before rules version 11.
        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = nine, Player = fixture.Me }).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me), fixture.Card(nine).Zone);
        Assert.Equal(ZoneKind.OutsideTheGame, fixture.Card(active.Id).Zone.Kind);
    }

    // ------------------------------------------------------------------ G14 4.1.3.5a, 4.1.1.3e, 8.2.2, 8.2.11.2

    [Fact]
    public void AnAllyAttachesToABackstageVtuberAndGoesWhereItGoes()
    {
        var fixture = new VCardEffectFixture([WaterShield, Monarch], []);
        var active = fixture.Place(fixture.Me, Bao, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, Monarch, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.ToMain(fixture.Me);
        var shield = fixture.InHand(fixture.Me, WaterShield);

        var offers = OffersFor(fixture, shield);
        Assert.Equal(["Play Water Shield", "Play Water Shield onto Backstage Spot 1"], offers.Select(offer => offer.Label));
        Assert.True(fixture.Engine.Submit(offers[1].Action).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(Attached(fixture.Me, 1), fixture.Card(shield).Zone);
        Assert.Equal(back.Id, fixture.Card(shield).AttachedTo);

        // The Active VTuber leaves; the Backstage one moves up (1.1.0.5) and its Ally goes along.
        fixture.Engine.Runtime.MoveCard(active.Id, ZoneId.Of(ZoneKind.Graveyard, fixture.Me));
        fixture.Engine.Runtime.MoveCard(back.Id, VCardRules.ActiveSpot(fixture.Me));
        Assert.Equal(Attached(fixture.Me, 0), fixture.Card(shield).Zone);

        // Returned to the hand: its attached cards are discarded (8.2.11.2).
        fixture.Engine.Runtime.MoveCard(back.Id, ZoneId.Of(ZoneKind.Hand, fixture.Me));
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(shield).Zone.Kind);
        Assert.Null(fixture.Card(shield).AttachedTo);
    }

    [Fact]
    public void TwoSwappedVtubersKeepTheirOwnAllies()
    {
        var fixture = new VCardEffectFixture([WaterShield, WaterShield, Monarch], []);
        var a = fixture.Place(fixture.Me, Bao, VCardRules.ActiveSpot(fixture.Me));
        var b = fixture.Place(fixture.Me, Monarch, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.ToMain(fixture.Me);

        var first = fixture.InHand(fixture.Me, WaterShield);
        Assert.True(fixture.Engine.Submit(OffersFor(fixture, first)[0].Action).Accepted);
        var second = fixture.InHand(fixture.Me, WaterShield);
        Assert.True(fixture.Engine.Submit(OffersFor(fixture, second)[1].Action).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal((a.Id, b.Id), (fixture.Card(first).AttachedTo!.Value, fixture.Card(second).AttachedTo!.Value));

        // A swap moves both VTubers (8.2.2.1, 8.2.2.3): A onto B's spot while B still stands there, then B onto A's.
        fixture.Engine.Runtime.MoveCard(a.Id, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Engine.Runtime.MoveCard(b.Id, VCardRules.ActiveSpot(fixture.Me));
        Assert.Equal(Attached(fixture.Me, 1), fixture.Card(first).Zone);
        Assert.Equal(Attached(fixture.Me, 0), fixture.Card(second).Zone);
        Assert.Equal((a.Id, b.Id), (fixture.Card(first).AttachedTo!.Value, fixture.Card(second).AttachedTo!.Value));
    }

    // ------------------------------------------------------------------ G16 3.1.3 / 4.1.1.4a

    [Fact]
    public void APowerLevel8VtuberGoesOntoTheBackstageSpotItsPlayerChooses()
    {
        var fixture = new VCardEffectFixture([Monarch, Monarch], []);
        fixture.Place(fixture.Me, Bao, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Bao, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.ToMain(fixture.Me);
        var monarch = fixture.InHand(fixture.Me, Monarch);

        // Free: Backstage 1, 3 and 4. The plain offer takes the left-most; the others are offers of their own.
        var offers = OffersFor(fixture, monarch);
        Assert.Equal(["Play Monarch", "Play Monarch onto Backstage Spot 3", "Play Monarch onto Backstage Spot 4"],
            offers.Select(offer => offer.Label));
        Assert.Equal([VCardRules.BackstageModeOf(3)], ((PlayCardAction)offers[2].Action).ChosenModes);

        Assert.True(fixture.Engine.Submit(offers[2].Action).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(VCardRules.BackstageSlot(fixture.Me, 3), fixture.Card(monarch).Zone);

        // A spot that is taken is refused.
        var other = fixture.InHand(fixture.Me, Monarch);
        var taken = fixture.Rules.Validate(fixture.State,
            new PlayCardAction { Card = other, Player = fixture.Me, ChosenModes = [VCardRules.BackstageModeOf(1)] });
        Assert.False(taken.Accepted);
        Assert.Contains("4.1.1.4a", taken.Error);
    }
}
