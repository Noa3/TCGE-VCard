// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, final round (final6): each card on its real card in a real <see cref="MatchEngine"/>, with the case where its
/// effect must not happen.
/// </summary>
public sealed class VCardEffectFinal6Tests
{
    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;
    private const string CrimsonFestival = "vcard:aw-219"; // World: Players must discard 1 card from their hand before playing a Boost.
    private const string DoubleDown = "vcard:rs-188";      // Boost: +1 PL to 2 of your VT's.

    private static ZoneId Hand(PlayerId player) => ZoneId.Of(ZoneKind.Hand, player);

    private static ZoneId Pile(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    /// <summary>Every card of the player's hand but <paramref name="keep"/> goes back to the deck.</summary>
    private static void EmptyHandBut(VCardEffectFixture fixture, PlayerId player, CardInstanceId keep)
    {
        foreach (var id in fixture.Hand(player).Where(id => id != keep).ToList())
        {
            fixture.State.Zone(Hand(player)).Remove(id);
            fixture.State.Zone(Library(player)).InsertAtTop(id);
            fixture.Card(id).Zone = Library(player);
        }
    }

    private static CardInstance Attach(VCardEffectFixture fixture, PlayerId player, string ally, CardInstance host)
    {
        var slot = host.Zone.Kind == ZoneKind.ActiveSpot ? 0 : host.Zone.Slot + 1;
        var zone = ZoneId.OfSlot(ZoneKind.AttachedSupport, player, slot);
        if (!fixture.State.TryGetZone(zone, out _))
            fixture.State.RegisterZone(zone);
        var card = fixture.Place(player, ally, zone);
        card.AttachedTo = host.Id;
        return card;
    }

    /// <summary>Answers the open questions, picking <paramref name="wanted"/> whenever it is an option.</summary>
    private static void AnswerPicking(VCardEffectFixture fixture, string wanted)
    {
        for (var guard = 0; guard < 20 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
        {
            var pick = open.Options.FirstOrDefault(option => option.Id == wanted) ?? open.Options.First(option => option.Enabled);
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [pick.Id])).Accepted);
        }
    }

    private static List<PlayCardAction> BoostOffers(VCardEffectFixture fixture, PlayerId player, CardInstanceId boost) =>
        fixture.Rules.GetLegalActions(fixture.State, player).Select(offer => offer.Action).OfType<PlayCardAction>()
            .Where(play => play.Card == boost).ToList();

    [Fact]
    public void CrimsonFestivalMakesBothPlayersDiscardAnotherCardBeforeABoostAndRefusesItWithoutOne()
    {
        var fixture = new VCardEffectFixture([DoubleDown, Water, Water, Water, Water, Water, Water, Water, Water, Water, CrimsonFestival],
            [DoubleDown, Water, Water, Water, Water, Water, Water, Water, Water, Water]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.Place(fixture.Me, CrimsonFestival, VCardRules.WorldSpot);
        fixture.ToMain(fixture.Me);
        var boost = fixture.InHand(fixture.Me, DoubleDown);
        var others = fixture.Hand(fixture.Me).Where(id => id != boost).ToList();
        Assert.NotEmpty(others);

        // One offer per other hand card, each naming it; the plain play is refused with the World's own text.
        var offers = BoostOffers(fixture, fixture.Me, boost);
        Assert.Equal(others.Select(id => VCardRules.BoostDiscardModeOf(id)).Order(StringComparer.Ordinal),
            offers.Select(play => Assert.Single(play.ChosenModes)).Order(StringComparer.Ordinal));
        var plain = fixture.Engine.Submit(new PlayCardAction { Card = boost, Player = fixture.Me });
        Assert.False(plain.Accepted);
        Assert.Contains("must name the card", plain.Error, StringComparison.Ordinal);
        var self = fixture.Engine.Submit(new PlayCardAction { Card = boost, Player = fixture.Me, ChosenModes = [VCardRules.BoostDiscardModeOf(boost)] });
        Assert.False(self.Accepted); // the Boost itself is no other card

        var discarded = others[^1];
        var lines = fixture.State.EventLines.Count;
        var played = fixture.Engine.Submit(new PlayCardAction { Card = boost, Player = fixture.Me, ChosenModes = [VCardRules.BoostDiscardModeOf(discarded)] });
        Assert.True(played.Accepted, played.Error);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Contains(discarded, fixture.Zone(Pile(fixture.Me)));
        Assert.Contains(fixture.State.EventLines.Skip(lines), line => line.Contains(" from their hand to play Double Down.", StringComparison.Ordinal));
        Assert.Equal(others.Count - 1, fixture.Hand(fixture.Me).Count);

        // The other player is bound too; without another card in hand the Boost is not offered and is refused.
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "the Opp's Main Phase");
        var theirs = fixture.InHand(fixture.Opponent, DoubleDown);
        Assert.All(BoostOffers(fixture, fixture.Opponent, theirs), play => Assert.Single(play.ChosenModes));
        Assert.NotEmpty(BoostOffers(fixture, fixture.Opponent, theirs));
        EmptyHandBut(fixture, fixture.Opponent, theirs);
        Assert.Empty(BoostOffers(fixture, fixture.Opponent, theirs));
        var alone = fixture.Engine.Submit(new PlayCardAction { Card = theirs, Player = fixture.Opponent });
        Assert.False(alone.Accepted);
        Assert.Contains("has no other card in hand to discard", alone.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutCrimsonFestivalABoostIsPlayedWithoutADiscard()
    {
        var fixture = new VCardEffectFixture([DoubleDown, Water, Water, Water, Water, Water, Water, Water, Water, Water], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var boost = fixture.InHand(fixture.Me, DoubleDown);
        var hand = fixture.Hand(fixture.Me).Count;
        Assert.All(BoostOffers(fixture, fixture.Me, boost), play => Assert.Empty(play.ChosenModes));
        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = boost, Player = fixture.Me }).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(hand - 1, fixture.Hand(fixture.Me).Count);
        Assert.DoesNotContain(fixture.Zone(Pile(fixture.Me)), id => fixture.State.Cards.GetDefinition(id).Id == Water);
    }

    private const string Catatonic = "vcard:aw-234";   // Ally: +1 PL. While attached to your Active VT, it cannot move or swap. Lock: You may discard another Ally attached to this VT, +1 PL to this VT.
    private const string CyanideChan = "vcard:rs-181"; // an Ally
    private const string WhiteKnight = "vcard:rs-185"; // Boost: Swap the position of 2 of your VT's.

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CatatonicKeepsTheActiveVtFromSwappingOnlyWhileItIsAttachedToTheActiveVt(bool onActive)
    {
        var fixture = new VCardEffectFixture([WhiteKnight, Water, Water, Water, Water, Water, Water, Water, Water, Water, Catatonic], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var backstage = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        Attach(fixture, fixture.Me, Catatonic, onActive ? active : backstage);
        fixture.ToMain(fixture.Me);

        var played = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, WhiteKnight), Player = fixture.Me });
        if (played.Accepted)
            VCardQuestions.AnswerAll(fixture.Engine);
        Assert.True(onActive || played.Accepted, played.Error);
        var expected = onActive
            ? (VCardRules.ActiveSpot(fixture.Me), VCardRules.BackstageSlot(fixture.Me, 0))
            : (VCardRules.BackstageSlot(fixture.Me, 0), VCardRules.ActiveSpot(fixture.Me));
        Assert.Equal(expected, (fixture.Card(active.Id).Zone, fixture.Card(backstage.Id).Zone));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CatatonicsLockGivesPowerOnlyWhenAnotherAllyOnItsVtIsDiscarded(bool another)
    {
        var fixture = new VCardEffectFixture([Water, Water, Water, Water, Water, Water, Water, Water, Water, Water, Catatonic, CyanideChan], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var backstage = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var catatonic = Attach(fixture, fixture.Me, Catatonic, active);
        // The other Ally sits on this VT, or on another VT (no other Ally on this one: nothing to discard).
        var cyanide = Attach(fixture, fixture.Me, CyanideChan, another ? active : backstage);
        fixture.ToMain(fixture.Me);
        var before = fixture.PowerLevel(fixture.Card(active.Id));

        var locked = fixture.Engine.Submit(new ActivateAbilityAction { Card = catatonic.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me });
        Assert.True(locked.Accepted, locked.Error);
        AnswerPicking(fixture, VCardEffectFixture.Option(cyanide));
        Assert.Equal(another, fixture.Zone(Pile(fixture.Me)).Contains(cyanide.Id));
        Assert.Equal(before + (another ? 1 : 0), fixture.PowerLevel(fixture.Card(active.Id)));
    }

    private const string Underworld = "vcard:aw-237";      // Ally: Passive: Additional Allies cannot be attached to this VT. While attached to your Active VT, +1 PL ... (Max: +3 PL)
    private const string PrettyPrivilege = "vcard:aw-238"; // Boost: Swap an attached Ally you control with a different Ally from your hand. ...
    private const string Fire8 = "vcard:rs-049";
    private const string Fire9 = "vcard:rs-050";

    private static ActionResult PlayAlly(VCardEffectFixture fixture, CardInstance host)
    {
        var ally = fixture.InHand(fixture.Me, CyanideChan);
        var play = host.Zone.Kind == ZoneKind.ActiveSpot
            ? new PlayCardAction { Card = ally, Player = fixture.Me }
            : new PlayCardAction { Card = ally, Player = fixture.Me, Targets = [host.Id] };
        var result = fixture.Engine.Submit(play);
        if (result.Accepted)
            VCardQuestions.AnswerAll(fixture.Engine);
        return result;
    }

    [Fact]
    public void UnderworldClosesItsVtToAlliesAndGivesTheActiveVtOnePlPerBackstageAllyUpToThreeThroughAnEvolution()
    {
        var fixture = new VCardEffectFixture([CyanideChan, CyanideChan, CyanideChan, CyanideChan, Fire9, Water, Water, Water, Water, Water, Fire8, Underworld], []);
        var active = fixture.Place(fixture.Me, Fire8, VCardRules.ActiveSpot(fixture.Me));
        var backstage = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var underworld = Attach(fixture, fixture.Me, Underworld, active);
        fixture.ToMain(fixture.Me);
        var before = fixture.PowerLevel(fixture.Card(active.Id));

        // Closed: no offer onto the Active VT, and the play is refused with the card's own text.
        var cyanide = fixture.InHand(fixture.Me, CyanideChan);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me).Select(offer => offer.Action).OfType<PlayCardAction>(),
            play => play.Card == cyanide && play.Targets.Count == 0);
        var refused = PlayAlly(fixture, active);
        Assert.False(refused.Accepted);
        Assert.Contains("additional Allies cannot be attached to that VTuber", refused.Error, StringComparison.Ordinal);

        Assert.True(PlayAlly(fixture, backstage).Accepted);
        Assert.True(PlayAlly(fixture, backstage).Accepted);
        Assert.Equal(before + 2, fixture.PowerLevel(fixture.Card(active.Id)));

        // It evolved in between: the bonus stays on the VTuber, the count on the card.
        fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Me && fixture.State.Phase == VCardRules.PhaseMain && fixture.State.TurnNumber > 2, "my next Main Phase");
        var evolved = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, Fire9), Player = fixture.Me });
        Assert.True(evolved.Accepted, evolved.Error);
        VCardQuestions.AnswerAll(fixture.Engine);
        var top = fixture.State.Cards.Get(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)).Single());
        Assert.Equal(Fire9, top.DefinitionId);
        var carried = fixture.PowerLevel(top);
        Assert.True(PlayAlly(fixture, backstage).Accepted);
        Assert.Equal(carried + 1, fixture.PowerLevel(top));
        Assert.True(PlayAlly(fixture, backstage).Accepted);
        Assert.Equal(carried + 1, fixture.PowerLevel(top)); // the fourth: Max +3 PL from this card
        Assert.Equal(3, fixture.State.EventLines.Count(line => line.Contains("Underworld: ", StringComparison.Ordinal) && line.Contains(" gets +1 PL.", StringComparison.Ordinal)));
        Assert.Equal(VCardRules.ActiveSpot(fixture.Me).Kind, fixture.Card(underworld.Id).AttachedTo is { } host ? fixture.Card(host).Zone.Kind : ZoneKind.Hand);
    }

    [Fact]
    public void UnderworldOnABackstageVtGivesNothingAndAnAllySwappedInFromTheHandMayNotLandNextToIt()
    {
        var fixture = new VCardEffectFixture([CyanideChan, CyanideChan, PrettyPrivilege, Water, Water, Water, Water, Water, Water, Water, Underworld, CyanideChan], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var backstage = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var underworld = Attach(fixture, fixture.Me, Underworld, backstage);
        var stays = Attach(fixture, fixture.Me, CyanideChan, backstage); // an Ally already there stays
        fixture.ToMain(fixture.Me);
        var before = fixture.PowerLevel(fixture.Card(active.Id));
        Assert.False(PlayAlly(fixture, backstage).Accepted);
        Assert.Equal(before, fixture.PowerLevel(fixture.Card(active.Id)));

        // Pretty Privilege may swap Underworld itself out, never the Ally next to it (the hand Ally would land on the closed VT).
        var played = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, PrettyPrivilege), Player = fixture.Me });
        Assert.True(played.Accepted, played.Error);
        for (var guard = 0; guard < 10 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
        {
            Assert.DoesNotContain(open.Options, option => option.Id == VCardEffectFixture.Option(stays));
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [open.Options.First(option => option.Enabled).Id])).Accepted);
        }

        Assert.Equal(backstage.Id, fixture.Card(stays.Id).AttachedTo);
        Assert.Contains(underworld.Id, fixture.Hand(fixture.Me));
    }

    private const string Tob = "vcard:dc-101";          // Water? PL8 Lock: If your Opp. targets a VT you control with a Boost next turn, it must be this VT.
    private const string Tob9 = "vcard:dc-102";         // its PL9
    private const string SplashDamage = "vcard:aw-249"; // Boost: Crit: On success, -2 PL to a Backstage VT your Opp. controls. On fail, -1 PL to a VT you control.

    /// <summary>
    /// Tob on my Backstage next to another VT; Locked (or not), evolved (or not); the Opp's Splash Damage on their next turn, over seeds
    /// until its Crit succeeds: the VTubers it may name on my side.
    /// </summary>
    private static List<CardInstanceId> SplashTargets(bool locked, bool evolve, out CardInstanceId tob)
    {
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var fixture = new VCardEffectFixture([Tob9, Water, Water, Water, Water, Water, Water, Water, Water, Water, Tob], [SplashDamage], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var body = fixture.Place(fixture.Me, Tob, VCardRules.BackstageSlot(fixture.Me, 0));
            var other = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (locked)
            {
                var lockResult = fixture.Engine.Submit(new ActivateAbilityAction { Card = body.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me });
                Assert.True(lockResult.Accepted, lockResult.Error);
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            if (evolve)
            {
                var evolved = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, Tob9), Player = fixture.Me, Targets = [body.Id] });
                Assert.True(evolved.Accepted, evolved.Error);
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            var top = fixture.State.Cards.Get(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 0)).Single());
            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "the Opp's Main Phase");
            var (tobBefore, otherBefore) = (fixture.PowerLevel(top), fixture.PowerLevel(other));
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Opponent, SplashDamage).Accepted);
            if (!fixture.State.EventLines.Skip(lines).Any(line => line.Contains("Crit: success.", StringComparison.Ordinal)))
            {
                VCardQuestions.AnswerAll(fixture.Engine);
                continue;
            }

            tob = top.Id;
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                var named = open.Options.Select(option => option.Card).OfType<CardInstanceId>().ToList();
                // A VT the question does not offer is refused as an answer.
                if (!named.Contains(other.Id))
                    Assert.False(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [VCardEffectFixture.Option(other)])).Accepted);
                VCardQuestions.AnswerAll(fixture.Engine);
                return named;
            }

            // One VTuber left to name: it took the -2 PL without a question.
            Assert.Equal(tobBefore - 2, fixture.PowerLevel(fixture.Card(top.Id)));
            Assert.Equal(otherBefore, fixture.PowerLevel(fixture.Card(other.Id)));
            return [top.Id];
        }

        throw new InvalidOperationException("Splash Damage never succeeded.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TobsLockLetsTheOppsNextBoostNameOnlyTobAmongMyVtsThroughItsEvolution(bool evolve)
    {
        var named = SplashTargets(locked: true, evolve, out var tob);
        Assert.Equal([tob], named);
    }

    [Fact]
    public void WithoutTobsLockTheOppsBoostMayNameEitherBackstageVt()
    {
        var named = SplashTargets(locked: false, evolve: false, out _);
        Assert.Equal(2, named.Count);
    }

    private const string Shylily = "vcard:dc-165";     // PL8 Passive: At the end of your turn, you may Invoke(1): Havoc: When your Opp. attempts to search their deck this turn, they must Crit: On fail, they do not search.
    private const string SinfulSearch = "vcard:dc-257"; // Boost: Search your deck for a VT of the same element as your Active VT. Your Opp. Crits: ...

    /// <summary>
    /// Shylily on my board, the Invoke paid (or not) at the end of my turn; on the Opp's turn they play Sinful Search, over seeds until both
    /// outcomes of the search Crit were seen (or, unpaid, that no Crit is asked at all).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShylilysHavocMakesTheOppCritBeforeEachSearchAndAFailFindsNothingWithoutShuffling(bool invoke)
    {
        var (passed, failed) = (false, false);
        for (ulong seed = 1; seed <= 24 && !(passed && failed); seed++)
        {
            var fixture = new VCardEffectFixture([Water, Water, Water, Water, Water, Water, Water, Water, Water, Water, Shylily],
                [SinfulSearch, Fire, Fire, Fire, Fire, Fire, Fire, Fire, Fire, Fire], seed: seed);
            fixture.Place(fixture.Me, Shylily, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set("vcard:mana", 3);
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me }).Accepted);
            for (var guard = 0; guard < 20 && fixture.State.ActivePlayer == fixture.Me; guard++)
            {
                if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
                {
                    if (open.Prompt.StartsWith("Shylily:", StringComparison.Ordinal))
                        _ = RoundTripOf(fixture);
                    var pick = open.Options.FirstOrDefault(option => option.Id == (invoke ? "yes" : "no")) ?? open.Options.First(option => option.Enabled);
                    Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, [pick.Id])).Accepted);
                    continue;
                }

                Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.ActivePlayer }).Accepted);
            }

            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "the Opp's Main Phase");
            var deck = fixture.Zone(Library(fixture.Opponent));
            var hand = fixture.Hand(fixture.Opponent).Count;
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Opponent, SinfulSearch).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var log = fixture.State.EventLines.Skip(lines).ToList();
            if (!invoke)
            {
                Assert.DoesNotContain(log, line => line.Contains("Crits before searching their deck", StringComparison.Ordinal));
                return;
            }

            if (log.Any(line => line.Contains("Them Crits before searching their deck: fail, they do not search.", StringComparison.Ordinal)))
            {
                failed = true;
                Assert.Equal(deck, fixture.Zone(Library(fixture.Opponent))); // not looked at, not shuffled: the same order
                Assert.DoesNotContain(log, line => line.Contains("reveals", StringComparison.Ordinal) && line.Contains("from their deck", StringComparison.Ordinal));
                Assert.True(fixture.Hand(fixture.Opponent).Count <= hand); // Sinful Search left the hand, nothing came in from the search
            }
            else
            {
                Assert.Contains(log, line => line.Contains("Them Crits before searching their deck: success, the search goes ahead.", StringComparison.Ordinal));
                passed = true;
            }
        }

        Assert.True(!invoke || (passed && failed), $"passed {passed}, failed {failed}");
    }

    private static DecisionRequest RoundTripOf(VCardEffectFixture fixture)
    {
        var question = fixture.State.PendingDecisions.First();
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        var restored = fixture.State.PendingDecisions.First();
        Assert.Equal(question.Id, restored.Id);
        Assert.Equal(question.Options.Select(option => option.Id), restored.Options.Select(option => option.Id));
        return restored;
    }
}
