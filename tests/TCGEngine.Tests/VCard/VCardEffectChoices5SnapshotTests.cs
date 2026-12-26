// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223 (choices5): each new kind of question survives a snapshot and restore taken while it is asked - the effect's
/// progress (the alternative running, the picks, the effect's subject) comes back and the match finishes the effect - and
/// cards only one player looked at stay out of the other player's view and the log. Plus the guard that the choices5 reader
/// and rules name no card.
/// </summary>
public sealed class VCardEffectChoices5SnapshotTests
{
    private const string Sashimi = "vcard:rs-132";   // Lock - Low Tide: You and your Opp. may search your deck for a Mascot ...
    private const string Gary = "vcard:aw-168";      // Reveal the top two ... Your Opp. chooses one to discard and puts the other back on top.
    private const string Akumi = "vcard:rs-061";     // Look at the top 2 cards of you Opp's deck, discard one, and add one to their hand.
    private const string Noodle = "vcard:aw-212";    // If the Active World is Platinum, choose two: Coin Pile, draw 1 card, or +1 PL to a Backstage VT.
    private const string KokoNuts = "vcard:aw-057";  // Surge: Remove X status effects from your VT's or your board spots.
    private const string Trickywi = "vcard:dc-109";  // Lock: -1 PL to a different Backstage VT you control, discard a VT adjacent to that VT.
    private const string Pestonini = "vcard:rs-128";
    private const string Ally = "vcard:aw-245";
    private const string PlatinumWorld = "vcard:aw-222";
    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static List<string> Deep(string filler, params string[] cards) => Enumerable.Repeat(filler, 10).Concat(cards).ToList();

    private static CardInstance OnTop(VCardEffectFixture fixture, PlayerId player, string cardId)
    {
        var library = fixture.State.Zone(Library(player));
        var id = library.Order.Last(candidate => fixture.State.Cards.GetDefinition(candidate).Id == cardId);
        library.Remove(id);
        library.InsertAtTop(id);
        return fixture.Card(id);
    }

    /// <summary>Captures and restores the match while <paramref name="fixture"/>'s first question is open; returns that question.</summary>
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

    private static int CountOf(VCardEffectFixture fixture, PlayerId player, string cardId) =>
        fixture.Hand(player).Count(id => fixture.State.Cards.GetDefinition(id).Id == cardId);

    [Fact]
    public void TheOpponentsEachPlayerQuestionSurvivesASnapshotAfterTheFirstPlayerAnswered()
    {
        var fixture = new VCardEffectFixture([Sashimi, .. Deep(Water, Pestonini)], Deep(Fire, Pestonini));
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var sashimi = fixture.Place(fixture.Me, Sashimi, VCardRules.MascotSpot(fixture.Me));
        var (mine, theirs) = (CountOf(fixture, fixture.Me, Pestonini), CountOf(fixture, fixture.Opponent, Pestonini));

        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = sashimi.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);
        fixture.Answer("yes");
        Assert.Equal(fixture.Opponent, RoundTrip(fixture).Player);
        fixture.Answer("yes");
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(mine + 1, CountOf(fixture, fixture.Me, Pestonini)); // not searched again after the restore
        Assert.Equal(theirs + 1, CountOf(fixture, fixture.Opponent, Pestonini));
        Assert.Empty(fixture.State.PendingDecisions);
    }

    [Fact]
    public void TheOpponentsPlacementOfRevealedCardsSurvivesASnapshot()
    {
        var fixture = new VCardEffectFixture([Gary, .. Deep(Water, Ally)], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var support = OnTop(fixture, fixture.Me, Ally);
        var vt = OnTop(fixture, fixture.Me, Water);

        Assert.True(fixture.Play(fixture.Me, Gary).Accepted);
        Assert.Equal(fixture.Opponent, RoundTrip(fixture).Player);
        fixture.Answer(VCardEffectFixture.Option(vt));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(ZoneId.Of(ZoneKind.Graveyard, fixture.Me), fixture.Card(vt.Id).Zone);
        Assert.Equal(support.Id, fixture.State.Zone(Library(fixture.Me)).Top());
    }

    [Fact]
    public void CardsOnlyTheLookingPlayerSawStayHiddenAcrossASnapshot()
    {
        var fixture = new VCardEffectFixture([Akumi], Deep(Fire, Pestonini));
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var mascot = OnTop(fixture, fixture.Opponent, Pestonini);
        var vt = OnTop(fixture, fixture.Opponent, Fire);
        var lines = fixture.State.EventLines.Count;

        Assert.True(fixture.Play(fixture.Me, Akumi).Accepted);
        Assert.Equal(fixture.Me, RoundTrip(fixture).Player);

        var theirView = fixture.Engine.ViewFor(fixture.Opponent);
        Assert.Empty(theirView.PendingDecisions);
        Assert.DoesNotContain(theirView.AllKnownCards, card => (card.Id == mascot.Id || card.Id == vt.Id) && card.Types.Count > 0);
        Assert.DoesNotContain(fixture.State.EventLines.Skip(lines), line => line.Contains("Pestonini", StringComparison.Ordinal));

        fixture.Answer(VCardEffectFixture.Option(vt));
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(ZoneId.Of(ZoneKind.Graveyard, fixture.Opponent), fixture.Card(vt.Id).Zone);
        Assert.Equal(ZoneId.Of(ZoneKind.Hand, fixture.Opponent), fixture.Card(mascot.Id).Zone);
    }

    [Fact]
    public void ChooseTwoKeepsItsPicksAcrossASnapshotAtTheSecondPicksTarget()
    {
        var fixture = new VCardEffectFixture([Noodle, PlatinumWorld], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var first = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.Place(fixture.Me, PlatinumWorld, VCardRules.WorldSpot);
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;

        Assert.True(fixture.Play(fixture.Me, Noodle).Accepted);
        Assert.Equal(DecisionKind.ChooseMode, RoundTrip(fixture).Kind);
        fixture.Answer("choice:1", "choice:2"); // draw 1 card, +1 PL to a Backstage VT
        Assert.Contains(RoundTrip(fixture).Options, option => option.Id == VCardEffectFixture.Option(first));
        fixture.Answer(VCardEffectFixture.Option(first));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(hand - 1 + 1, fixture.Hand(fixture.Me).Count); // drawn once, not again after the restore
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(first.Id)));
        Assert.Equal(0, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
    }

    [Fact]
    public void WhichStatusEffectToRemoveSurvivesASnapshot()
    {
        var fixture = new VCardEffectFixture([KokoNuts], []);
        var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        active.Counters.Add(new Counter(VCardTokens.Decay, 1));
        var burn = VCardTokens.SpotKey(VCardTokens.Burn, VCardRules.ActiveSpot(fixture.Me));
        fixture.State.Player(fixture.Me).Resources.Set(burn, 1);
        fixture.State.Player(fixture.Opponent).Life = 1;

        Assert.True(fixture.Play(fixture.Me, KokoNuts).Accepted);
        var question = RoundTrip(fixture);
        var spot = question.Options.Single(option => option.Id.StartsWith("spot:", StringComparison.Ordinal));
        fixture.Answer(spot.Id);
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(0, fixture.State.Player(fixture.Me).Resources[burn]);
        Assert.Equal(1, fixture.Card(active.Id).CounterTotal(VCardTokens.Decay)); // X = 1: only one removed
    }

    [Fact]
    public void TheSubjectOfAnAdjacentDiscardSurvivesASnapshot()
    {
        var fixture = new VCardEffectFixture([Trickywi], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var trickywi = fixture.Place(fixture.Me, Trickywi, VCardRules.BackstageSlot(fixture.Me, 0));
        var hit = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
        var far = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 2));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = trickywi.Id, AbilityId = VCardRules.LockAbilityId, Player = fixture.Me }).Accepted);
        fixture.Answer(VCardEffectFixture.Option(hit));
        var discard = RoundTrip(fixture);
        Assert.Equal(new[] { VCardEffectFixture.Option(trickywi), VCardEffectFixture.Option(far) }.Order(), discard.Options.Select(option => option.Id).Order());
        fixture.Answer(VCardEffectFixture.Option(far));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(-1, fixture.PowerLevel(fixture.Card(hit.Id)));
        Assert.Equal(ZoneId.Of(ZoneKind.Graveyard, fixture.Me), fixture.Card(far.Id).Zone);
    }

    [Fact]
    public void TheChoices5ReaderAndRulesNameNoCard()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "TCGEngine.Games.VCard")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        var names = VCardCatalog.Load().Cards.Select(card => card.Name).Where(name => name.Length >= 4).ToHashSet(StringComparer.Ordinal);
        foreach (var file in new[] { "VCardEffectReader.Choices5.cs", "VCardRules.Effects.Choices5.cs" })
        {
            var text = File.ReadAllText(Path.Combine(directory!.FullName, "src", "TCGEngine.Games.VCard", file));
            Assert.DoesNotMatch(new Regex(@"\b(?:rs|aw|dc|fp)-\d{3}\b"), text);
            var named = names.Where(name => Regex.IsMatch(text, $@"(?<![\w']){Regex.Escape(name)}(?![\w'])")).ToList();
            Assert.True(named.Count == 0, $"{file} names {string.Join(", ", named)}");
        }
    }
}
