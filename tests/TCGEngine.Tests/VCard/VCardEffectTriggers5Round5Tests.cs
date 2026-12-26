// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1, round 5: turn memory (kinds applied, VTs moved, cards played by name, a Mascot replaced, Erupts with a cap), later
/// lines, triggers, Worlds and standing rules - each played in a real <see cref="MatchEngine"/> with a case where it must not happen.
/// </summary>
public sealed class VCardEffectTriggers5Round5Tests
{
    private const string Tenshi = "vcard:fp-218";            // Divine PL8 Lock: For each unique Buff you applied this turn, +1 PL to a VT you control. For each unique status effect ..., -1 PL to your Opp's Active VT.
    private const string PetalPals = "vcard:rs-140";         // Grass Mascot: Feed a VT twice.
    private const string OrcaPup = "vcard:rs-134";           // Water Mascot: Submerge 1 Opp's VT.
    private const string Geckos = "vcard:fp-093";            // Fire Mascot: For each Erupt you triggered this turn, +1 PL to a Backstage VT you control. (Max: +3 PL)
    private const string Erupter = "vcard:fp-082";           // Fire PL8: ... Erupt: Discard 1 card from your hand.
    private const string Punkalopi = "vcard:rs-058";         // Fire PL8 Lock: Fuel: Draw 2 cards.
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. ...
    private const string Limon = "vcard:rs-138";             // Grass Mascot: Feed all VT's that moved this turn.
    private const string WhiteKnight = "vcard:rs-185";       // Support: Swap the position of 2 of your VT's.
    private const string Cyanide = "vcard:aw-232";           // Support: -1 PL to an Opp's Backstage VT with no adjacent VT's. If you played Soaked in Happiness this turn, return all PL10 VT's on the board back to their deck.
    private const string Soaked = "vcard:aw-233";            // Support: -1 PL to ... If you played Cyanide-Chan's Revenge this turn, remove a status effect.
    private const string HuntersMoon = "vcard:fp-076";       // Fire PL10 (flavour text)
    private const string Neapolitan = "vcard:dc-266";        // Support: If you replaced your Mascot with one of a different element this turn, +1 PL to up to 3 VT's you control of the new element.
    private const string Froglodyte = "vcard:rs-131";        // Water Mascot: Your Opp. can only play one Support their next turn.
    private const string Rancid = "vcard:rs-143";            // Fire Mascot: Discard the top card of Opp's deck.
    private const string PyroPup = "vcard:rs-149";           // Fire Mascot: -1 PL to target Backstage VT.

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Active(PlayerId player) => VCardRules.ActiveSpot(player);

    private static ZoneId Back(PlayerId player, int slot) => VCardRules.BackstageSlot(player, slot);

    private static ZoneId Graveyard(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller });

    private static void Restore(VCardEffectFixture fixture)
    {
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
    }

    /// <summary>Answers the open questions (never with a card of <paramref name="keep"/>) and passes until the active player may act.</summary>
    private static void Settle(VCardEffectFixture fixture, params string[] keep)
    {
        for (var guard = 0; guard < 80; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Kind == DecisionKind.YesNo)
                {
                    Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, ["yes"])).Accepted);
                    continue;
                }

                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                var options = open.Options.Where(option => option.Enabled)
                    .OrderBy(option => Kept(fixture, option, keep) ? 1 : 0);
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, options.Take(count).Select(option => option.Id).ToList())).Accepted);
                continue;
            }

            if (fixture.State.PriorityPlayer == fixture.State.ActivePlayer)
                return;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.Fail("The Queue did not settle.");
    }

    private static bool Kept(VCardEffectFixture fixture, DecisionOption option, string[] keep)
    {
        var id = option.Card ?? (option.Id.StartsWith("card:", StringComparison.Ordinal) && long.TryParse(option.Id[5..], out var value)
            ? new CardInstanceId(value) : (CardInstanceId?)null);
        return id is { } card && fixture.State.Cards.TryGet(card) is not null && keep.Contains(fixture.State.Cards.GetDefinition(card).Id);
    }

    private static void AttachFromHand(VCardEffectFixture fixture, CardInstanceId ally, CardInstance host)
    {
        var offers = fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(candidate => candidate.Action).OfType<PlayCardAction>().ToList();
        var offer = offers.FirstOrDefault(play => play.Card == ally && play.Targets.Contains(host.Id)) ?? offers.First(play => play.Card == ally);
        Assert.True(fixture.Engine.Submit(offer).Accepted);
        for (var guard = 0; guard < 10 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
        {
            var on = open.Options.FirstOrDefault(option => option.Id == VCardEffectFixture.Option(host)) ?? open.Options[0];
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [on.Id])).Accepted);
        }

        Settle(fixture);
    }

    /// <summary>Puts <paramref name="count"/> copies of a card of the player's library on top of it - fixture setup.</summary>
    private static void OnTop(VCardEffectFixture fixture, PlayerId player, string cardId, int count)
    {
        var library = fixture.State.Zone(Library(player));
        foreach (var id in library.Order.Where(id => fixture.State.Cards.GetDefinition(id).Id == cardId).Take(count).ToList())
        {
            library.Remove(id);
            library.InsertAtTop(id);
        }
    }

    /// <summary>Moves a card of the player's library into the hand without a draw - fixture setup.</summary>
    private static void ToHand(VCardEffectFixture fixture, PlayerId player, string cardId)
    {
        if (fixture.Hand(player).Any(id => fixture.State.Cards.GetDefinition(id).Id == cardId))
            return;
        var id = fixture.Zone(Library(player)).First(candidate => fixture.State.Cards.GetDefinition(candidate).Id == cardId);
        fixture.State.Zone(Library(player)).Remove(id);
        fixture.State.Zone(ZoneId.Of(ZoneKind.Hand, player)).InsertAtTop(id);
        fixture.State.Cards.Get(id).Zone = ZoneId.Of(ZoneKind.Hand, player);
    }

    private static int Mine(VCardEffectFixture fixture) =>
        new[] { Active(fixture.Me) }.Concat(Enumerable.Range(0, VCardRules.BackstageSlots).Select(slot => Back(fixture.Me, slot)))
            .SelectMany(fixture.Zone).Sum(id => fixture.PowerLevel(fixture.Card(id)));

    // ------------------------------------------------------------------ turn memory

    [Fact]
    public void TenshiCountsTheKindsAppliedThisTurnNotTheTokens()
    {
        foreach (var mascot in new string?[] { null, PetalPals, OrcaPup })
        {
            var fixture = new VCardEffectFixture(mascot is null ? [Tenshi] : [Tenshi, mascot], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var tenshi = fixture.Place(fixture.Me, Tenshi, Back(fixture.Me, 0));
            var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (mascot is not null)
            {
                Assert.True(fixture.Play(fixture.Me, mascot).Accepted); // "Feed a VT twice": one kind, two tokens
                Settle(fixture);
            }

            Restore(fixture);
            Assert.True(Lock(fixture, tenshi).Accepted);
            Settle(fixture);
            Assert.Equal(mascot == PetalPals ? 1 : 0, Mine(fixture));
            Assert.Equal(mascot == OrcaPup ? -1 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
        }
    }

    [Fact]
    public void GeckosCountsTheEruptsOfThisTurnUpToThree()
    {
        foreach (var fuels in new[] { 0, 1, 2 })
        {
            var fixture = new VCardEffectFixture(
                [Geckos, CriticalCondition, CriticalCondition, Water, Water, Water, Water, Water, Punkalopi, Punkalopi, Water, Water, Water, Water, Erupter, Erupter, Erupter], []);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var punks = new[] { fixture.Place(fixture.Me, Punkalopi, Back(fixture.Me, 0)), fixture.Place(fixture.Me, Punkalopi, Back(fixture.Me, 1)) };
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);
            fixture.ToMain(fixture.Me); // not the first turn: the opening hands' Erupts trigger in it (open start)
            Assert.DoesNotContain(fixture.Zone(Graveyard(fixture.Me)).Concat(fixture.Hand(fixture.Me)), id => fixture.State.Cards.GetDefinition(id).Id == Erupter);
            OnTop(fixture, fixture.Me, Erupter, 3); // none drawn yet this turn
            Assert.DoesNotContain(fixture.Hand(fixture.Me), id => fixture.State.Cards.GetDefinition(id).Id == Erupter);
            foreach (var punk in punks.Take(fuels))
            {
                var ally = fixture.InHand(fixture.Me, CriticalCondition);
                AttachFromHand(fixture, ally, punk);
                Assert.True(Lock(fixture, punk).Accepted); // "Fuel: Draw 2 cards." - two Erupts
                Settle(fixture, Geckos, CriticalCondition, Erupter); // the Erupts discard a filler
            }

            Restore(fixture); // the ledger is written after it
            string Log() => string.Join("\n", fixture.Engine.ViewFor(fixture.Me).Log.TakeLast(25).Select(line => line.Length > 70 ? line[..70] : line)) + " | hand "
                + string.Join(",", fixture.Hand(fixture.Me).Select(id => fixture.State.Cards.GetDefinition(id).Id)) + " | top "
                + string.Join(",", fixture.Zone(Library(fixture.Me)).Take(3).Select(id => fixture.State.Cards.GetDefinition(id).Id));
            var before = Mine(fixture);
            ToHand(fixture, fixture.Me, Geckos);
            Assert.True(fixture.Play(fixture.Me, Geckos).Accepted);
            Settle(fixture);
            Assert.True(before + (fuels == 0 ? 0 : fuels == 1 ? 2 : 3) == Mine(fixture), $"{fuels}: {before} -> {Mine(fixture)}"); // three Erupts: +3, the cap
        }

    }

    [Fact]
    public void GeckosReadsItsMaxAsACapOnTheCountAndAMaxOnAnyOtherSentenceIsRefused()
    {
        // A deck holds three copies of a card at most: the engine test above reaches the cap, this pins it at three.
        var reading = fixture5.Rules.ReadingOf(Geckos);
        Assert.True(reading.Supported);
        Assert.Equal(3, reading.Program!.Abilities.Single().Lines.Single().Steps.Single().Count!.Max);
        var reader = new VCardEffectReader(VCardEffectTypes.Load());
        var capped = reader.Read(VCardEffectFixture.Catalogue.Require(Geckos) with { Text = "+1 PL to this VT. (Max: +3 PL)" });
        Assert.Equal((false, "(Max: +3 PL)"), (capped.Supported, capped.Sentence));
    }

    private static readonly VCardEffectFixture fixture5 = new([], []);

    [Fact]
    public void LimonFeedsTheVtsThatMovedThisTurnAndNoOther()
    {
        foreach (var swap in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(swap ? [Limon, WhiteKnight] : [Limon], []);
            var vts = new[]
            {
                fixture.Place(fixture.Me, Water, Active(fixture.Me)), fixture.Place(fixture.Me, Water, Back(fixture.Me, 0)),
                fixture.Place(fixture.Me, Water, Back(fixture.Me, 1)),
            };
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var spots = vts.Select(vt => vt.Zone).ToList();
            if (swap)
            {
                Assert.True(fixture.Play(fixture.Me, WhiteKnight).Accepted);
                Settle(fixture);
            }

            Restore(fixture);
            Assert.True(fixture.Play(fixture.Me, Limon).Accepted);
            Settle(fixture);
            var moved = vts.Where((vt, index) => fixture.Card(vt.Id).Zone != spots[index]).Select(vt => vt.Id).ToList();
            Assert.Equal(swap ? 2 : 0, moved.Count);
            foreach (var vt in vts)
                Assert.Equal(moved.Contains(vt.Id) ? 1 : 0, fixture.Card(vt.Id).CounterTotal(VCardTokens.Food));
        }
    }

    [Fact]
    public void CyanideReturnsEveryPl10OfBothBoardsOnlyAfterSoakedWasPlayedAndBothHitOnlyALoneBackstageVt()
    {
        foreach (var soakedFirst in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(soakedFirst ? [Cyanide, Soaked, HuntersMoon] : [Cyanide, HuntersMoon], [HuntersMoon]);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var mine = fixture.Place(fixture.Me, HuntersMoon, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var paired = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            var theirs = fixture.Place(fixture.Opponent, HuntersMoon, Back(fixture.Opponent, 1));
            var alone = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 3));
            fixture.ToMain(fixture.Me);
            if (soakedFirst)
            {
                Assert.True(fixture.Play(fixture.Me, Soaked).Accepted);
                Settle(fixture);
                Assert.Equal((0, -1), (fixture.PowerLevel(fixture.Card(paired.Id)), fixture.PowerLevel(fixture.Card(alone.Id))));
                Restore(fixture);
            }

            Assert.True(fixture.Play(fixture.Me, Cyanide).Accepted);
            Settle(fixture);
            Assert.Equal(soakedFirst ? -2 : -1, fixture.PowerLevel(fixture.Card(alone.Id)));
            var library = soakedFirst ? ZoneKind.Library : ZoneKind.Backstage;
            Assert.Equal((library, library), (fixture.Card(mine.Id).Zone.Kind, fixture.Card(theirs.Id).Zone.Kind));
        }
    }

    [Fact]
    public void NeapolitanPumpsOnlyVtsOfTheNewElementAfterAMascotOfADifferentElementReplacedYours()
    {
        foreach (var different in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Neapolitan, Rancid, different ? Froglodyte : PyroPup, Fire, Fire], []);
            var water = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var fires = new[] { fixture.Place(fixture.Me, Fire, Back(fixture.Me, 0)), fixture.Place(fixture.Me, Fire, Back(fixture.Me, 1)) };
            fixture.Place(fixture.Me, different ? Froglodyte : PyroPup, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, Rancid).Accepted); // Fire replaces Water (or Fire)
            Settle(fixture);
            Restore(fixture);

            Assert.True(fixture.Play(fixture.Me, Neapolitan).Accepted);
            if (different)
            {
                var asked = fixture.Question();
                Assert.Equal(fires.Select(VCardEffectFixture.Option).Order(), asked.Options.Select(option => option.Id).Order());
                fixture.Answer(asked.Options.Select(option => option.Id).ToArray());
            }

            Settle(fixture);
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(water.Id)));
            Assert.All(fires, fire => Assert.Equal(different ? 1 : 0, fixture.PowerLevel(fixture.Card(fire.Id))));
        }
    }
}
