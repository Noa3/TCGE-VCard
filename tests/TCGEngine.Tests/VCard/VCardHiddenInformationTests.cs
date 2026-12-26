// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// What a VCard player's view may carry about cards they should not see: the opponent's hand (3.2.0.1) and every deck.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists.</b> The module's <see cref="VCardRules.CanSeeCard"/> answered "visible" for every card, meant for
/// the board ("nothing on a VCard board is hidden once it is played") but applied to every zone: each seat's view
/// named the opponent's whole hand and both decks in order. A table never drew them face up, but a client over a
/// server received them, and so did a bot reading its view.
/// </para>
/// <para>
/// The board, the discard piles and the shared World stay public; a deck search or a reveal shows its cards only in
/// the question the effect asks (an option names its card) and in the log line the rules write.
/// </para>
/// </remarks>
public sealed class VCardHiddenInformationTests
{
    private const ulong Seed = 20_260_207UL;

    private static List<string> Expand(IReadOnlyList<(string Id, int Count)> list) =>
        list.SelectMany(entry => Enumerable.Repeat(entry.Id, entry.Count)).ToList();

    private static MatchEngine CreateMatch(ulong seed = Seed)
    {
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [VCardStarterDecks.WaterId] = Expand(VCardStarterDecks.Water()),
            [VCardStarterDecks.FireId] = Expand(VCardStarterDecks.Fire()),
        };
        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Noa", DeckListId = VCardStarterDecks.WaterId },
                new PlayerConfig { DisplayName = "Guest", DeckListId = VCardStarterDecks.FireId },
            ],
            RulesVersion = VCardRules.Version,
        };
        return new MatchEngine(config, new VCardRules(VCardCatalog.Load(), decks), decks, seed: seed);
    }

    [Fact]
    public void AViewNamesItsOwnHandButNotTheOpponentsHandOrAnyDeck()
    {
        var engine = CreateMatch();
        var (me, foe) = (engine.State.Players[0].Id, engine.State.Players[1].Id);
        foreach (var (viewer, other) in new[] { (me, foe), (foe, me) })
        {
            var view = engine.ViewFor(viewer);
            var ownHand = engine.State.Zone(ZoneId.Of(ZoneKind.Hand, viewer)).Order.ToHashSet();
            var otherHand = engine.State.Zone(ZoneId.Of(ZoneKind.Hand, other)).Order.ToHashSet();
            var decks = new[] { viewer, other }.SelectMany(player => engine.State.Zone(ZoneId.Of(ZoneKind.Library, player)).Order).ToHashSet();
            Assert.NotEmpty(ownHand);
            Assert.NotEmpty(otherHand);
            Assert.NotEmpty(decks);

            var known = view.AllKnownCards.Select(card => card.Id).ToHashSet();
            Assert.True(ownHand.IsSubsetOf(known), "the viewer's own hand is named");
            Assert.Empty(known.Intersect(otherHand));
            Assert.Empty(known.Intersect(decks));

            // The zone lists keep the counts, not the names.
            var otherHandZone = view.Zones.Single(zone => zone.Zone == ZoneId.Of(ZoneKind.Hand, other));
            Assert.Equal(otherHand.Count, otherHandZone.Count);
            Assert.All(otherHandZone.Cards, card => Assert.False(card.Revealed));
            foreach (var deck in view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Library))
                Assert.All(deck.Cards, card => Assert.False(card.Revealed));
        }
    }

    [Fact]
    public void ACardPlayedToTheBoardIsNamedToBothSeats()
    {
        var engine = CreateMatch();
        var (me, foe) = (engine.State.Players[0].Id, engine.State.Players[1].Id);

        // Rules version 10: the Board Setup puts both Active VTubers face down (6.1.1.5a); each is named to both seats once
        // its owner's Reveal Phase turned it face up (6.1.1.6b) - the Starting Player's at once, the other's on their first
        // turn. Passing (and answering) until the second player's Reveal Phase is over gets there.
        var second = engine.State.TurnOrder.Last();
        for (var step = 0; step < 40 && !(engine.State.ActivePlayer == second && engine.State.Phase == VCardRules.PhaseDraw); step++)
        {
            VCardQuestions.AnswerAll(engine);
            var actor = engine.State.PriorityPlayer;
            var offers = engine.Rules.GetLegalActions(engine.State, actor);
            var chosen = offers.First(offer => offer.Action is PassPriorityAction);
            Assert.True(VCardQuestions.Submit(engine, chosen.Action).Accepted, chosen.Label);
        }

        Assert.Equal(VCardRules.PhaseDraw, engine.State.Phase);
        var board = new[] { me, foe }.SelectMany(player => engine.State.Zone(ZoneId.Of(ZoneKind.ActiveSpot, player)).Order).ToArray();
        Assert.Equal(2, board.Length);
        Assert.All(board, card => Assert.False(engine.State.Cards.Get(card).IsFaceDown));
        foreach (var viewer in new[] { me, foe })
        {
            var known = engine.ViewFor(viewer).AllKnownCards.Select(card => card.Id).ToHashSet();
            Assert.All(board, card => Assert.Contains(card, known));
        }
    }

    /// <summary>
    /// The face-down contract (6.1.1.5a, client contract of round 4): a face-down VTuber lies in its board spot; its owner's
    /// view names it and carries the keyword <see cref="VCardRules.FaceDownTag"/>; the opponent's view holds a reference
    /// with <c>Revealed=false</c> and no name, and neither the known cards nor the log name it.
    /// </summary>
    [Fact]
    public void ABoardSetupVtuberIsFaceDownToTheOpponentAndKnownToItsOwnerUntilItsRevealPhase()
    {
        var engine = CreateMatch();
        Assert.Equal(VCardRules.PhaseSetup, engine.State.Phase);
        VCardQuestions.AnswerAll(engine);

        // The Starting Player's Reveal Phase ran at the end of the setup (6.1.1.5b, 6.1.1.6a); the other player's
        // VTubers stay face down until their own first turn.
        var starter = engine.State.ActivePlayer;
        var other = engine.State.TurnOrder.Single(player => player != starter);
        Assert.Equal(VCardRules.PhaseReveal, engine.State.Phase);
        var hidden = engine.State.Zone(VCardRules.ActiveSpot(other)).Order.Single();
        Assert.True(engine.State.Cards.Get(hidden).IsFaceDown);
        var shown = engine.State.Zone(VCardRules.ActiveSpot(starter)).Order.Single();
        Assert.False(engine.State.Cards.Get(shown).IsFaceDown);
        var name = engine.State.Cards.GetDefinition(hidden).Name;

        // The owner: named, with the face-down keyword.
        var own = engine.ViewFor(other);
        var mine = Assert.Single(own.AllKnownCards, card => card.Id == hidden);
        Assert.Contains(VCardRules.FaceDownTag, mine.Keywords);
        Assert.Contains(own.Zones.Single(zone => zone.Zone == VCardRules.ActiveSpot(other)).Cards, card => card.Id == hidden && card.Revealed);

        // The opponent: a reference without a name, not a known card.
        var theirs = engine.ViewFor(starter);
        Assert.DoesNotContain(theirs.AllKnownCards, card => card.Id == hidden);
        var opaque = Assert.Single(theirs.Zones.Single(zone => zone.Zone == VCardRules.ActiveSpot(other)).Cards);
        Assert.Equal(hidden, opaque.Id);
        Assert.False(opaque.Revealed);
        Assert.Null(opaque.Name);
        Assert.Contains(theirs.AllKnownCards, card => card.Id == shown);

        // The other player's first turn begins with their Reveal Phase: face up, named to both seats.
        for (var step = 0; step < 20 && engine.State.ActivePlayer != other; step++)
        {
            VCardQuestions.AnswerAll(engine);
            Assert.True(VCardQuestions.Submit(engine, new PassPriorityAction { Player = engine.State.PriorityPlayer }).Accepted);
        }

        VCardQuestions.AnswerAll(engine);
        Assert.Equal(VCardRules.PhaseReveal, engine.State.Phase);
        Assert.False(engine.State.Cards.Get(hidden).IsFaceDown);
        Assert.Contains(engine.ViewFor(starter).AllKnownCards, card => card.Id == hidden);
        Assert.DoesNotContain(VCardRules.FaceDownTag, engine.ViewFor(other).AllKnownCards.Single(card => card.Id == hidden).Keywords);
        Assert.Contains(engine.ViewFor(starter).Log, line => line.Contains(name, StringComparison.Ordinal) && line.Contains("reveals", StringComparison.Ordinal));
    }

    /// <summary>
    /// A deck search shows its cards, not only their names - to the player it asks, while it asks, and nobody else anything.
    /// </summary>
    [Fact]
    public void OnlyTheAskedPlayerReadsTheHiddenCardsAQuestionNames()
    {
        var searches = 0;
        for (var seed = Seed; seed < Seed + 6; seed++)
        {
            var engine = CreateMatch(seed);
            var seats = engine.State.Players.Select(player => player.Id).ToArray();
            var bots = seats.ToDictionary(seat => seat, seat => new VCardBot(seed: 5));
            for (var step = 0; step < 400 && engine.Outcome is null; step++)
            {
                var question = engine.State.PendingDecisions.FirstOrDefault();
                foreach (var seat in seats)
                {
                    var view = engine.ViewFor(seat);
                    var open = view.AllKnownCards.Select(card => card.Id).ToHashSet();
                    var named = question?.Player != seat ? [] : question.Options
                        .Where(option => option.Card is { } card && !open.Contains(card) && option.Label == engine.State.Cards.GetDefinition(card).Name)
                        .Select(option => option.Card!.Value).ToHashSet();
                    Assert.Equal(named, view.InspectableCards.Select(card => card.Id).ToHashSet());
                    // The stages of an evolution line share a name: a VTuber offered from the deck says its printed level.
                    foreach (var card in view.InspectableCards.Where(card => card.Types.Contains("Vt")))
                        Assert.Equal((engine.State.Cards.GetDefinition(card.Id).Stats.Extra[VCardDefinitions.PowerLevelKey],
                            engine.State.Cards.GetDefinition(card.Id).Stats.Extra[VCardDefinitions.PowerLevelKey]), (card.PrintedPower, card.PrintedToughness));
                    searches += named.Any(card => engine.State.Cards.Get(card).Zone.Kind == ZoneKind.Library) ? 1 : 0;
                }
                if (question is not null)
                {
                    Assert.True(engine.SubmitAnswer(bots[question.Player].DecideDecision(engine.ViewFor(question.Player), question.Id)!).Accepted);
                    continue;
                }
                var acting = engine.State.PriorityPlayer;
                Assert.True(engine.Submit(bots[acting].DecideAction(engine.ViewFor(acting))!).Accepted);
            }
        }
        Assert.True(searches > 0, "no match asked for a card from a deck, so the test showed nothing");
    }
}
