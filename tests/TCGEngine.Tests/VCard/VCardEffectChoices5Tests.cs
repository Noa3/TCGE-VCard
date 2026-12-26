// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1223 (choices5): what is chosen, moved or counted - played on real catalogue cards in a real
/// <see cref="MatchEngine"/>, each with the case where it must not happen (condition not met, declined, no target).
/// </summary>
/// <remarks>On <see cref="VCardEffectFixture"/>: stacked libraries, rules version 9's open start, seat 0 (Me) active first.</remarks>
public sealed class VCardEffectChoices5Tests
{
    private const string Cleo = "vcard:aw-172";        // Mascot Snap: You may discard the Active World. If you do, you and your Opp. discard ...
    private const string Haze = "vcard:rs-158";        // Mascot Snap: Circuit: You and your Opp. Unlock a card.
    private const string Sashimi = "vcard:rs-132";     // Mascot Lock: Low Tide: You and your Opp. may search your deck for a Mascot ...
    private const string Gary = "vcard:aw-168";        // Mascot Snap: Reveal the top two ... Your Opp. chooses one to discard ... Burn any VT spot.
    private const string Pokatto = "vcard:aw-076";     // Mascot Snap: Jolt: If your Opp's Active VT's PL is higher ..., reveal the top 3 ...
    private const string Akumi = "vcard:rs-061";       // Fire PL8 Snap: Look at the top 2 cards of you Opp's deck, discard one, and add one ...
    private const string Rambit = "vcard:dc-064";      // Mascot Echo: If the Active World is Neutral, draw 1 card. Surge: +X PL to your Active VT.
    private const string Heavenly = "vcard:aw-053";    // Electric PL8 Snap: Surge: -X PL to a VT or draw X cards.
    private const string KokoNuts = "vcard:aw-057";    // Electric PL8 Snap: Surge: Remove X status effects from your VT's or your board spots.
    private const string LessonLearned = "vcard:dc-270"; // Boost: For each Locked Backstage VT your Opp. controls, Crit: Draw 1 card.
    private const string Arielle = "vcard:aw-181";     // Platinum PL8 Snap: Spend up to 4 Coins. For each Coin spent, Crit: +1 PL to this VT.
    private const string Sukopath = "vcard:aw-124";    // Mascot Snap: Remove 1 Decay token from an Opp's VT. -2 PL to that VT.
    private const string Tomaniac = "vcard:aw-128";    // Mascot Lock: Remove all Food from a VT. +1 PL to that VT for every two Food removed.
    private const string Perry = "vcard:fp-025";       // Mascot Echo: If the Active World is Water, -1 PL to a Backstage VT ... Undertow that VT.
    private const string Noodle = "vcard:aw-212";      // Mascot Echo: If the Active World is Platinum, choose two: Coin Pile, draw 1 card, or ...
    private const string ChaosGuardian = "vcard:dc-262"; // Boost: Choose one: Search ... Chaos VT that evolves ... OR Search ... Chaos PL8 VT.
    private const string RepARations = "vcard:fp-258"; // Boost: Choose one: Remove up to 2 status effects attached to a VT, ...
    private const string CutiePie = "vcard:fp-197";    // Mascot Lock: For each Backstage VT you control with a Buff, draw 1 card.
    private const string Electrobytes = "vcard:rs-156"; // Mascot Snap: Jolt: Return Opp's Ally to the top of their deck.
    private const string Axel = "vcard:aw-060";        // Mascot Snap: Jolt: You may search your discard pile for a Mascot, reveal it, and return ...
    private const string TitForTat = "vcard:aw-242";   // Boost: Discard an Ally attached to a VT you control. Your Opp. discards an Ally ...

    private const string QuinnBenet = "vcard:rs-088";  // Electric PL8, prints Positive: and Negative: (refused: a blank body) - for Circuit
    private const string Pestonini = "vcard:rs-128";   // a Mascot to search for or to reveal
    private const string Ally = "vcard:aw-245";        // Critical Condition: an Ally
    private const string WaterWorld = "vcard:aw-214";  // Crystal Cove (refused: a blank body)
    private const string PlatinumWorld = "vcard:aw-222"; // Vaulted Treasury (refused: a blank body)
    private const string ChaosPl8 = "vcard:dc-105";    // Camila (refused: a blank body)

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller; // Layna: Lock, refused - Locked and Unlocked by hand here

    private static ActivateAbilityAction LockOf(VCardEffectFixture fixture, CardInstance card) =>
        new() { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller };

    private static ZoneId Library(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static ZoneId Pile(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);

    /// <summary>Moves a library copy of a card to the top of that library - fixture setup.</summary>
    private static CardInstance OnTop(VCardEffectFixture fixture, PlayerId player, string cardId)
    {
        var library = fixture.State.Zone(Library(player));
        var id = library.Order.Last(candidate => fixture.State.Cards.GetDefinition(candidate).Id == cardId);
        library.Remove(id);
        library.InsertAtTop(id);
        return fixture.Card(id);
    }

    private static CardInstance Attach(VCardEffectFixture fixture, PlayerId player, string ally, CardInstance host, int slot)
    {
        var card = fixture.Place(player, ally, ZoneId.OfSlot(ZoneKind.AttachedSupport, player, slot));
        card.AttachedTo = host.Id;
        return card;
    }

    private static void Tokens(CardInstance card, string token, int amount) => card.Counters.Add(new Counter(token, amount));

    private static string IdOf(VCardEffectFixture fixture, CardInstanceId id) => fixture.State.Cards.GetDefinition(id).Id;

    /// <summary>The cards after ten fillers: still in the library once the opening hand is dealt (stacked libraries).</summary>
    private static List<string> Deep(string filler, params string[] cards) => Enumerable.Repeat(filler, 10).Concat(cards).ToList();

    // ------------------------------------------------------------------------------------------ each player

    [Fact]
    public void CleoDiscardsTheWorldThenBothPlayersMillAndADeclineDoesNothing()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Cleo, WaterWorld], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.Place(fixture.Me, WaterWorld, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);
            var (mine, theirs) = (fixture.Zone(Library(fixture.Me)).Count, fixture.Zone(Library(fixture.Opponent)).Count);

            Assert.True(fixture.Play(fixture.Me, Cleo).Accepted);
            Assert.Equal(fixture.Me, fixture.Question().Player);
            fixture.Answer(accept ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.Equal(accept ? 0 : 1, fixture.State.Zone(VCardRules.WorldSpot).Count);
            Assert.Equal(mine - (accept ? 1 : 0), fixture.Zone(Library(fixture.Me)).Count);
            Assert.Equal(theirs - (accept ? 1 : 0), fixture.Zone(Library(fixture.Opponent)).Count);
        }
    }

    [Fact]
    public void HazeUnlocksACardOfEachPlayerAndTheOpponentStillUnlocksWhenYouHaveNone()
    {
        foreach (var ownLocked in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Haze, QuinnBenet, QuinnBenet, Fire], []);
            fixture.Place(fixture.Me, QuinnBenet, VCardRules.ActiveSpot(fixture.Me));          // Positive:
            fixture.Place(fixture.Me, QuinnBenet, VCardRules.BackstageSlot(fixture.Me, 0));    // Negative: - Circuit holds
            var mine = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 1));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            mine.IsTapped = ownLocked;
            theirs.IsTapped = true;

            Assert.True(fixture.Play(fixture.Me, Haze).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.False(fixture.Card(theirs.Id).IsTapped); // Haze's clarification: the other player Unlocks anyway
            Assert.False(fixture.Card(mine.Id).IsTapped);
        }
    }

    [Fact]
    public void SashimiLetsEachPlayerSearchForAMascotAndTheOpponentMayDecline()
    {
        var fixture = new VCardEffectFixture([Sashimi, .. Deep(Water, Pestonini)], Deep(Fire, Pestonini));
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var sashimi = fixture.Place(fixture.Me, Sashimi, VCardRules.MascotSpot(fixture.Me));
        OnTop(fixture, fixture.Me, Pestonini);
        var mine = fixture.Hand(fixture.Me).Count(id => IdOf(fixture, id) == Pestonini);
        var theirs = fixture.Hand(fixture.Opponent).Count(id => IdOf(fixture, id) == Pestonini);

        // Low Tide (the first turn of the round): Me is asked first, then the opponent, each about their own deck.
        Assert.True(fixture.Engine.Submit(LockOf(fixture, sashimi)).Accepted);
        Assert.Equal(fixture.Me, fixture.Question().Player);
        fixture.Answer("yes"); // one Mascot in the deck: taken without a further question
        var asked = fixture.Question();
        Assert.Equal(fixture.Opponent, asked.Player);
        Assert.Equal(DecisionKind.YesNo, asked.Kind);
        fixture.Answer("no");
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(mine + 1, fixture.Hand(fixture.Me).Count(id => IdOf(fixture, id) == Pestonini));
        Assert.Equal(theirs, fixture.Hand(fixture.Opponent).Count(id => IdOf(fixture, id) == Pestonini));
    }

    // ------------------------------------------------------------------------------------------ revealed cards

    [Fact]
    public void GaryLetsTheOpponentChooseWhichRevealedCardIsDiscardedAndTheOtherStaysOnTop()
    {
        var fixture = new VCardEffectFixture([Gary, .. Deep(Water, Ally)], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var support = OnTop(fixture, fixture.Me, Ally);
        var vt = OnTop(fixture, fixture.Me, Water); // top: the VTuber, then the Ally

        Assert.True(fixture.Play(fixture.Me, Gary).Accepted);
        var question = fixture.Question();
        Assert.Equal(fixture.Opponent, question.Player);
        Assert.Equal(VCardEffectFixture.Option(vt), question.Options[0].Id); // best-first for them: the VTuber
        fixture.Answer(VCardEffectFixture.Option(support));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(Pile(fixture.Me), fixture.Card(support.Id).Zone);
        Assert.Equal(vt.Id, fixture.State.Zone(Library(fixture.Me)).Top());
        var spots = new[] { VCardRules.ActiveSpot(fixture.Opponent) }
            .Concat(Enumerable.Range(0, 4).Select(slot => VCardRules.BackstageSlot(fixture.Opponent, slot)));
        Assert.Equal(1, spots.Sum(spot => fixture.State.Player(fixture.Opponent).Resources[VCardTokens.SpotKey(VCardTokens.Burn, spot)]));
    }

    [Fact]
    public void PokattoRevealsNothingWhenTheOpponentsActiveVtIsNotHigher()
    {
        var fixture = new VCardEffectFixture([Pokatto], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var library = fixture.Zone(Library(fixture.Me));

        Assert.True(fixture.Play(fixture.Me, Pokatto).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(library, fixture.Zone(Library(fixture.Me)));
    }

    [Fact]
    public void AkumiLooksAtTheOpponentsTopCardsAloneDiscardsOneAndTheOtherGoesToTheirHand()
    {
        var fixture = new VCardEffectFixture([Akumi], Deep(Fire, Pestonini));
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var mascot = OnTop(fixture, fixture.Opponent, Pestonini);
        var vt = OnTop(fixture, fixture.Opponent, Fire);
        var hand = fixture.Hand(fixture.Opponent).Count;

        Assert.True(fixture.Play(fixture.Me, Akumi).Accepted);
        var question = fixture.Question();
        Assert.Equal(fixture.Me, question.Player);
        Assert.Empty(fixture.Engine.ViewFor(fixture.Opponent).PendingDecisions); // only the looking player sees them
        Assert.DoesNotContain(fixture.State.EventLines, line => line.Contains("Pestonini", StringComparison.Ordinal));
        fixture.Answer(VCardEffectFixture.Option(mascot));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(Pile(fixture.Opponent), fixture.Card(mascot.Id).Zone);
        Assert.Equal(ZoneId.Of(ZoneKind.Hand, fixture.Opponent), fixture.Card(vt.Id).Zone);
        Assert.Equal(hand + 1, fixture.Hand(fixture.Opponent).Count);
    }

    // ------------------------------------------------------------------------------------------ Surge (8.1)

    [Fact]
    public void RambitsSurgeAddsTheOpponentsPointsOnceAndNothingAtZeroPoints()
    {
        foreach (var points in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([Rambit], []);
            var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Opponent).Life = points;

            Assert.True(fixture.Play(fixture.Me, Rambit).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(points, fixture.PowerLevel(fixture.Card(active.Id)));
        }
    }

    [Fact]
    public void HeavenlysSurgeChoiceDrawsXOrTakesXFromOneVt()
    {
        foreach (var draw in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Heavenly], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Opponent).Life = 2;
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Heavenly).Accepted);
            Assert.Equal(DecisionKind.ChooseOne, fixture.Question().Kind);
            fixture.Answer(draw ? "choice:1" : "choice:0");
            if (!draw && fixture.State.PendingDecisions.Count > 0)
                fixture.Answer(VCardEffectFixture.Option(theirs));
            VCardQuestions.AnswerAll(fixture.Engine);

            Assert.Equal(hand - 1 + (draw ? 2 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(draw ? 0 : -2, fixture.PowerLevel(fixture.Card(theirs.Id)));
        }
    }

    [Fact]
    public void KokoNutsRemovesXOfYourOwnStatusEffectsAndNoneAtZeroPoints()
    {
        foreach (var points in new[] { 1, 0 })
        {
            var fixture = new VCardEffectFixture([KokoNuts], []);
            var active = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Tokens(active, VCardTokens.Decay, 2);
            fixture.State.Player(fixture.Opponent).Life = points;

            Assert.True(fixture.Play(fixture.Me, KokoNuts).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(2 - points, fixture.Card(active.Id).CounterTotal(VCardTokens.Decay));
        }
    }

    // ------------------------------------------------------------------------------------------ counted Crit

    private static int Successes(VCardEffectFixture fixture)
    {
        var line = fixture.State.EventLines.Last(text => text.Contains("Crit: ", StringComparison.Ordinal) || text.Contains("Crit(", StringComparison.Ordinal));
        if (line.Contains("Crit: ", StringComparison.Ordinal))
            return line.Contains("Crit: success.", StringComparison.Ordinal) ? 1 : 0;
        var match = System.Text.RegularExpressions.Regex.Match(line, @"Crit\((?<n>\d+)\): (?<s>\d+) success");
        return int.Parse(match.Groups["s"].Value);
    }

    [Fact]
    public void LessonLearnedFlipsOneCoinPerLockedOpponentBackstageVtAndNoneWithoutOne()
    {
        foreach (var locked in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([LessonLearned], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var first = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            var second = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 1));
            fixture.ToMain(fixture.Me);
            first.IsTapped = second.IsTapped = locked;
            var hand = fixture.Hand(fixture.Me).Count;
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, LessonLearned).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var flipped = fixture.State.EventLines.Skip(lines).Any(line => line.Contains("Crit(", StringComparison.Ordinal) || line.Contains("Crit: ", StringComparison.Ordinal));
            Assert.Equal(locked, flipped);
            Assert.Equal(hand - 1 + (locked ? Successes(fixture) : 0), fixture.Hand(fixture.Me).Count);
            if (locked)
                Assert.Contains(fixture.State.EventLines.Skip(lines), line => line.Contains("Crit(2)", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void ArielleFlipsOneCoinPerCoinSpentAndNoneWhenNoneIsSpent()
    {
        foreach (var coins in new[] { 3, 0 })
        {
            var fixture = new VCardEffectFixture([Arielle], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Coins, coins);
            var lines = fixture.State.EventLines.Count;

            Assert.True(fixture.Play(fixture.Me, Arielle).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine); // the stock answer spends every Coin
            var arielle = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 0)).Single());
            Assert.Equal(0, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
            Assert.Equal(coins > 0 ? Successes(fixture) : 0, fixture.PowerLevel(arielle));
            Assert.Equal(coins > 0, fixture.State.EventLines.Skip(lines).Any(line => line.Contains("Crit(3)", StringComparison.Ordinal)));
        }
    }

    // ------------------------------------------------------------------------------------------ tokens and statuses

    [Fact]
    public void SukopathRemovesOneDecayAndHitsThatVtAndWithoutDecayNothingIsHit()
    {
        foreach (var decayed in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Sukopath], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            if (decayed)
                Tokens(theirs, VCardTokens.Decay, 2);

            Assert.True(fixture.Play(fixture.Me, Sukopath).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(decayed ? 1 : 0, fixture.Card(theirs.Id).CounterTotal(VCardTokens.Decay));
            Assert.Equal(decayed ? -2 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
        }
    }

    [Fact]
    public void TomaniacRemovesAllFoodFromTheChosenVtAndPaysOnePerTwo()
    {
        var fixture = new VCardEffectFixture([Tomaniac], []);
        var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var tomaniac = fixture.Place(fixture.Me, Tomaniac, VCardRules.MascotSpot(fixture.Me));
        Tokens(mine, VCardTokens.Food, 5);
        Tokens(theirs, VCardTokens.Food, 2);

        Assert.True(fixture.Engine.Submit(LockOf(fixture, tomaniac)).Accepted);
        var question = fixture.Question();
        Assert.Equal(VCardEffectFixture.Option(theirs), question.Options[0].Id); // the opponent's Food first
        fixture.Answer(VCardEffectFixture.Option(mine));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(0, fixture.Card(mine.Id).CounterTotal(VCardTokens.Food));
        Assert.Equal(2, fixture.PowerLevel(fixture.Card(mine.Id)));
        Assert.Equal(2, fixture.Card(theirs.Id).CounterTotal(VCardTokens.Food));
    }

    [Fact]
    public void RepARationsRemovesUpToTwoStatusEffectsFromTheChosenVt()
    {
        foreach (var removed in new[] { 2, 0 })
        {
            var fixture = new VCardEffectFixture([RepARations], []);
            var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Tokens(mine, VCardTokens.Decay, 3);

            Assert.True(fixture.Play(fixture.Me, RepARations).Accepted);
            fixture.Answer("choice:0");
            var amount = fixture.Question();
            var snapshot = MatchSnapshotter.Capture(fixture.Engine); // in the middle of the ChooseAmount question
            Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
            Assert.Equal(amount.Id, fixture.Question().Id);
            Assert.Equal(DecisionKind.ChooseAmount, amount.Kind);
            Assert.Equal("statuses:2", amount.Options[0].Id); // the player's own VTuber: the most first
            fixture.Answer($"statuses:{removed}");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(3 - removed, fixture.Card(mine.Id).CounterTotal(VCardTokens.Decay));
        }
    }

    // ------------------------------------------------------------------------------------------ Undertow, choices, counts, moves

    [Fact]
    public void PerryUndertowsTheVtItHitAndNothingWithoutAWaterWorld()
    {
        foreach (var water in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Perry, WaterWorld], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var back = fixture.Place(fixture.Opponent, Fire, VCardRules.BackstageSlot(fixture.Opponent, 0));
            if (water)
                fixture.Place(fixture.Me, WaterWorld, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Perry).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(water ? -1 : 0, fixture.PowerLevel(fixture.Card(back.Id)));
            Assert.Equal(water, fixture.Card(back.Id).IsTapped);
        }
    }

    [Fact]
    public void NoodleChoosesTwoDifferentAlternativesAndNothingWithoutAPlatinumWorld()
    {
        foreach (var platinum in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Noodle, PlatinumWorld], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            if (platinum)
                fixture.Place(fixture.Me, PlatinumWorld, VCardRules.WorldSpot);
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;

            Assert.True(fixture.Play(fixture.Me, Noodle).Accepted);
            if (platinum)
            {
                var question = fixture.Question();
                Assert.Equal(DecisionKind.ChooseMode, question.Kind);
                Assert.Equal(2, question.MinSelections);
                Assert.Equal(2, question.MaxSelections);
                fixture.Answer("choice:0", "choice:1");
            }

            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(platinum ? 1 : 0, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]);
            Assert.Equal(hand - 1 + (platinum ? 1 : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void ChaosGuardianSearchesTheChosenAlternativeOnly()
    {
        foreach (var pl8 in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ChaosGuardian, .. Deep(Water, ChaosPl8)], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);

            // "Choose one: ... a Chaos VT that evolves from one on your Backstage. OR ... a Chaos PL8 VT.": the second finds
            // Camila; the first finds nothing (no Chaos VTuber on the Backstage to evolve from).
            Assert.True(fixture.Play(fixture.Me, ChaosGuardian).Accepted);
            var question = fixture.Question();
            Assert.Equal(DecisionKind.ChooseOne, question.Kind);
            Assert.Equal(2, question.Options.Count);
            fixture.Answer(pl8 ? "choice:1" : "choice:0");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(pl8 ? 1 : 0, fixture.Hand(fixture.Me).Count(id => IdOf(fixture, id) == ChaosPl8));
        }
    }

    [Fact]
    public void CutiePieDrawsOneCardPerBuffedBackstageVt()
    {
        foreach (var buffed in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([CutiePie], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var first = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
            var second = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var cutie = fixture.Place(fixture.Me, CutiePie, VCardRules.MascotSpot(fixture.Me));
            if (buffed)
            {
                Tokens(first, VCardTokens.Bless, 1);
                Tokens(second, VCardTokens.Food, 1);
            }

            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Engine.Submit(LockOf(fixture, cutie)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand + (buffed ? 2 : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void ElectrobytesReturnsAnOpponentsAllyToTheTopOfTheirDeckAndAsksNothingWithoutOne()
    {
        foreach (var attached in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Electrobytes], [Ally]);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var ally = attached ? Attach(fixture, fixture.Opponent, Ally, theirs, 0) : null;
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Electrobytes).Accepted);
            Assert.Empty(fixture.State.PendingDecisions);
            if (ally is not null)
                Assert.Equal(ally.Id, fixture.State.Zone(Library(fixture.Opponent)).Top());
        }
    }

    [Fact]
    public void AxelPutsAMascotFromTheDiscardPileOnTopOfTheDeckAndADeclineLeavesIt()
    {
        foreach (var accept in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Axel, Pestonini], []);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            var mascot = fixture.Place(fixture.Me, Pestonini, Pile(fixture.Me));
            fixture.ToMain(fixture.Me);

            Assert.True(fixture.Play(fixture.Me, Axel).Accepted);
            fixture.Answer(accept ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(accept ? Library(fixture.Me) : Pile(fixture.Me), fixture.Card(mascot.Id).Zone);
            if (accept)
                Assert.Equal(mascot.Id, fixture.State.Zone(Library(fixture.Me)).Top());
        }
    }

    [Fact]
    public void TitForTatDiscardsAnAllyOfEachSideAndTheOpponentChoosesTheirs()
    {
        var fixture = new VCardEffectFixture([TitForTat, Ally], [Ally, Ally]);
        var mine = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var theirs = fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var myAlly = Attach(fixture, fixture.Me, Ally, mine, 0);
        var first = Attach(fixture, fixture.Opponent, Ally, theirs, 0);
        var second = Attach(fixture, fixture.Opponent, Ally, theirs, 0);
        fixture.ToMain(fixture.Me);

        Assert.True(fixture.Play(fixture.Me, TitForTat).Accepted);
        var question = fixture.Question();
        Assert.Equal(fixture.Opponent, question.Player);
        fixture.Answer(VCardEffectFixture.Option(second));
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(Pile(fixture.Me), fixture.Card(myAlly.Id).Zone);
        Assert.Equal(Pile(fixture.Opponent), fixture.Card(second.Id).Zone);
        Assert.Equal(ZoneKind.AttachedSupport, fixture.Card(first.Id).Zone.Kind);
    }
}
