// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223, the final cards: each on its real card in a real <see cref="MatchEngine"/>, with the case where nothing may
/// happen, and a snapshot taken while each new question is open.
/// </summary>
public sealed class VCardEffectFinal5Tests
{
    private const string Shylily = "vcard:fp-090";    // Fire PL8: At the end of your turn, if this is your Active VT and you discarded 2 or more attached Allies this turn, +2 PL to this VT and Crit: Return an Ally ...
    private const string Shylily9 = "vcard:fp-091";   // its PL9, flavour text only
    private const string TitForTat = "vcard:aw-242";  // Boost: Discard an Ally attached to a VT you control. Your Opp. discards an Ally they have attached to one of their VT's.
    private const string Smolcci = "vcard:rs-147";    // Mascot Snap: Discard an Ally attached to one of your Opp's VT.
    private const string Tonie = "vcard:dc-016";      // Mascot: After your Opp. attaches an Ally with Lock to a VT they control, Crit: Undertow the attached Ally.
    private const string Gary = "vcard:dc-236";       // Mascot: After your Opp. discards one or more status effects from a VT or board spot they control, -1 PL to that VT ...
    private const string ChibiLayna = "vcard:rs-164"; // Mascot Snap: You may remove a status effect.
    private const string CyanideChan = "vcard:rs-181"; // Ally: +1 PL. Lock: ...
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: ...
    private const string NoLockAlly = "vcard:dc-254"; // Ally: Passive: After combat, you may discard this Ally. ... (no Lock)
    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ZoneId Pile(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    private static DecisionRequest RoundTrip(VCardEffectFixture fixture)
    {
        var question = fixture.Question();
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        var restored = fixture.Question();
        Assert.Equal(question.Id, restored.Id);
        Assert.Equal(question.Player, restored.Player);
        Assert.Equal(question.Options.Select(option => option.Id), restored.Options.Select(option => option.Id));
        return restored;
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

    private static string Legal(VCardEffectFixture fixture, PlayerId player) =>
        string.Join(" / ", fixture.Rules.GetLegalActions(fixture.State, player).Select(offer => $"{offer.Action.GetType().Name} {offer.Label}"));

    // ------------------------------------------------------------------------------------------ fp-090

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ShylilyCountsOnlyTheAttachedAlliesItsPlayerDiscardedAndPaysAtTheEndOfTheTurn(bool second, bool evolve)
    {
        var (succeeded, failed) = (false, false);
        for (ulong seed = 1; seed <= 16 && !(succeeded && failed); seed++)
        {
            var fixture = new VCardEffectFixture([Shylily, Shylily9, TitForTat, Smolcci, CyanideChan, CriticalCondition], [CyanideChan, CyanideChan, CyanideChan], seed: seed);
            var shylily = fixture.Place(fixture.Me, Shylily, VCardRules.ActiveSpot(fixture.Me));
            var mine = Attach(fixture, fixture.Me, CyanideChan, shylily);
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            Attach(fixture, fixture.Opponent, CyanideChan, theirs);
            Attach(fixture, fixture.Opponent, CyanideChan, theirs);
            var older = fixture.Place(fixture.Me, CriticalCondition, Pile(fixture.Me)); // an Ally already in the pile: a choice of two
            fixture.ToMain(fixture.Me);

            // Tit for Tat: one Ally of mine (counted), one of theirs the opponent discards - a step the opponent resolves.
            Assert.True(fixture.Play(fixture.Me, TitForTat).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(ZoneKind.Graveyard, fixture.Card(mine.Id).Zone.Kind);
            Assert.Single(fixture.Zone(Pile(fixture.Opponent)), id => fixture.State.Cards.GetDefinition(id).Id == CyanideChan);
            if (second)
            {
                Assert.True(fixture.Play(fixture.Me, Smolcci).Accepted); // my effect discards their other Ally: the second one
                VCardQuestions.AnswerAll(fixture.Engine);
                Assert.Equal(2, fixture.Zone(Pile(fixture.Opponent)).Count(id => fixture.State.Cards.GetDefinition(id).Id == CyanideChan));
            }

            var vt = shylily;
            if (evolve)
            {
                // It evolved in between: the same VTuber, its top card now the PL9 that keeps the PL8's effect.
                var evolved = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, Shylily9), Player = fixture.Me, Targets = [shylily.Id] });
                Assert.True(evolved.Accepted, evolved.Error);
                VCardQuestions.AnswerAll(fixture.Engine);
                vt = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(fixture.Me)).Single());
                Assert.Equal(Shylily9, fixture.State.Cards.GetDefinition(vt.Id).Id);
            }

            var pl = fixture.PowerLevel(vt);
            DecisionRequest? returned = null;
            for (var guard = 0; guard < 200 && fixture.State.ActivePlayer == fixture.Me; guard++)
            {
                if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
                {
                    if (open.Prompt.Contains("Return an Ally from your discard pile to your deck", StringComparison.Ordinal))
                    {
                        returned = RoundTrip(fixture);
                        break;
                    }
                    VCardQuestions.AnswerAll(fixture.Engine);
                    continue;
                }
                Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.ActivePlayer }).Accepted);
            }

            if (!second)
            {
                // One attached Ally of mine: the other one was the opponent's own step. Nothing happens.
                Assert.Null(returned);
                Assert.Equal(pl, fixture.PowerLevel(fixture.Card(vt.Id)));
                return;
            }

            Assert.Equal(pl + 2, fixture.PowerLevel(fixture.Card(vt.Id)));
            if (returned is null)
            {
                failed = true;
                Assert.Equal(ZoneKind.Graveyard, fixture.Card(mine.Id).Zone.Kind);
                continue;
            }

            succeeded = true;
            Assert.Equal(fixture.Me, returned.Player);
            Assert.Equal(new[] { mine, older }.Select(VCardEffectFixture.Option).Order(), returned.Options.Select(option => option.Id).Order());
            fixture.Answer(VCardEffectFixture.Option(fixture.Card(mine.Id)));
            Assert.Equal(ZoneKind.Library, fixture.Card(mine.Id).Zone.Kind);
            Assert.Equal(ZoneKind.Graveyard, fixture.Card(older.Id).Zone.Kind);
        }

        Assert.True(succeeded && failed, $"succeeded {succeeded}, failed {failed}");
    }

    // ------------------------------------------------------------------------------------------ dc-016

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TonieUndertowsTheAllyWithLockTheOppAttachesWithoutItsLockEffect(bool withLock)
    {
        var (undertowed, failed) = (false, false);
        for (ulong seed = 1; seed <= 16 && !(undertowed && failed); seed++)
        {
            var ally = withLock ? CriticalCondition : NoLockAlly;
            var fixture = new VCardEffectFixture([Tonie], [ally], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Tonie, VCardRules.MascotSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);
            var lines = fixture.State.EventLines.Count;
            var played = fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Opponent, ally), Player = fixture.Opponent, Targets = [theirs.Id] });
            Assert.True(played.Accepted, $"{played.Error} - legal: {Legal(fixture, fixture.Opponent)}");
            VCardQuestions.AnswerAll(fixture.Engine);
            var attached = fixture.Card(fixture.State.Cards.All().Single(card => card.DefinitionId == ally && card.Controller == fixture.Opponent).Id);
            Assert.Equal(ZoneKind.AttachedSupport, attached.Zone.Kind);
            var added = fixture.State.EventLines.Skip(lines).ToList();
            var tosses = added.Count(line => line.Contains(" tosses for ", StringComparison.Ordinal));
            var name = fixture.State.Cards.GetDefinition(attached.Id).Name;
            if (!withLock)
            {
                Assert.Equal(0, tosses); // an Ally without Lock: no Crit, nothing happens
                Assert.False(attached.IsTapped);
                return;
            }

            Assert.Equal(1, tosses);
            if (attached.IsTapped)
            {
                undertowed = true;
                Assert.Contains(added, line => line.Contains($"Tonie Undertows Them's {name}: it is Locked without its Lock effect.", StringComparison.Ordinal));
                Assert.Empty(fixture.State.PendingDecisions); // no Lock effect asks or runs
            }
            else
            {
                failed = true;
                Assert.DoesNotContain(added, line => line.Contains("Undertows", StringComparison.Ordinal));
            }
        }

        Assert.True(undertowed && failed, $"undertowed {undertowed}, failed {failed}");
    }

    // ------------------------------------------------------------------------------------------ dc-236

    [Theory]
    [InlineData("vt")]
    [InlineData("spot")]
    [InlineData("mine")]
    public void GaryAnswersTheOppDiscardingAStatusFromTheirOwnVtOrSpotOnce(string where)
    {
        var fixture = new VCardEffectFixture([Gary], [ChibiLayna]);
        var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Gary, VCardRules.MascotSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        theirs.Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
        mine.Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
        string option;
        if (where == "vt")
        {
            theirs.Counters.Add(new Counter(VCardTokens.Decay, 1));
            option = $"status:{theirs.Id.Value}:{VCardTokens.Decay}";
        }
        else if (where == "spot")
        {
            var key = VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.State.Player(fixture.Opponent).Resources.Add(key, 1);
            option = $"spot:{fixture.Opponent.Value}:{key}";
        }
        else
        {
            mine.Counters.Add(new Counter(VCardTokens.Decay, 1));
            option = $"status:{mine.Id.Value}:{VCardTokens.Decay}";
        }

        fixture.ToMain(fixture.Opponent);
        var (theirPl, myPl) = (fixture.PowerLevel(theirs), fixture.PowerLevel(mine));
        var (library, pile) = (fixture.Zone(Library(fixture.Opponent)).Count, fixture.Zone(Pile(fixture.Opponent)).Count);
        var lines = fixture.State.EventLines.Count;
        Assert.True(fixture.Play(fixture.Opponent, ChibiLayna).Accepted, Legal(fixture, fixture.Opponent));
        for (var guard = 0; guard < 4 && fixture.State.PendingDecisions.FirstOrDefault() is { } open; guard++)
        {
            Assert.Equal(fixture.Opponent, open.Player);
            if (open.Options.Any(each => each.Id == option))
                fixture.Answer(RoundTrip(fixture).Options.Single(each => each.Id == option).Id);
            else
                fixture.Answer("yes");
        }

        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(0, where == "spot"
            ? fixture.State.Player(fixture.Opponent).Resources[VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.ActiveSpot(fixture.Opponent))]
            : fixture.Card(where == "vt" ? theirs.Id : mine.Id).CounterTotal(VCardTokens.Decay));
        Assert.Equal(myPl, fixture.PowerLevel(fixture.Card(mine.Id)));
        if (where == "mine")
        {
            // The status left a VT the Opp. does not control: nothing happens.
            Assert.Equal(theirPl, fixture.PowerLevel(fixture.Card(theirs.Id)));
            Assert.Equal((library, pile), (fixture.Zone(Library(fixture.Opponent)).Count, fixture.Zone(Pile(fixture.Opponent)).Count));
            return;
        }

        // Once for the effect: -1 PL to that VT (the one on that spot) and one card off the top of their deck.
        Assert.Equal(theirPl - 1, fixture.PowerLevel(fixture.Card(theirs.Id)));
        Assert.Equal((library - 1, pile + 1), (fixture.Zone(Library(fixture.Opponent)).Count, fixture.Zone(Pile(fixture.Opponent)).Count));
        Assert.True(fixture.State.EventLines.Count > lines);
    }

    private const string Remedy = "vcard:fp-258"; // Support: Choose one: Remove up to 2 status effects attached to a VT, ...

    [Fact]
    public void GaryAnswersAnEffectThatDiscardsTwoStatusesFromOneVtOnlyOnce()
    {
        var fixture = new VCardEffectFixture([Gary], [Remedy]);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Gary, VCardRules.MascotSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        theirs.Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
        theirs.Counters.Add(new Counter(VCardTokens.Decay, 2));
        fixture.ToMain(fixture.Opponent);
        var theirPl = fixture.PowerLevel(theirs);
        var library = fixture.Zone(Library(fixture.Opponent)).Count;
        Assert.True(fixture.Play(fixture.Opponent, Remedy).Accepted, Legal(fixture, fixture.Opponent));
        for (var guard = 0; guard < 6 && fixture.State.PendingDecisions.FirstOrDefault() is { Player: var asked } open && asked == fixture.Opponent; guard++)
        {
            var pick = open.Options.FirstOrDefault(each => each.Id == VCardEffectFixture.Option(theirs) || each.Id == "statuses:2"
                           || each.Label.Contains("Remove up to 2 status", StringComparison.Ordinal))
                       ?? open.Options.First(each => each.Enabled);
            fixture.Answer(pick.Id);
        }

        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(0, fixture.Card(theirs.Id).CounterTotal(VCardTokens.Decay)); // both went in one effect
        Assert.Equal(theirPl - 1, fixture.PowerLevel(fixture.Card(theirs.Id))); // one event: -1 PL once
        Assert.Equal(library - 1, fixture.Zone(Library(fixture.Opponent)).Count); // and one card off their deck
    }
}
