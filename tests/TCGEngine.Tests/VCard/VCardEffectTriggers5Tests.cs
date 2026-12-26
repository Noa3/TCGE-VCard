// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1 (round r1223): WHEN and WHETHER an effect happens - the turn ledger ("on your Opp's last turn", "the previous
/// combat", "this VT was not played this turn"), standing effects ("can only play one Support their next turn", "may not be
/// Locked the turn it is played"), watched events (an Unlock, the end of the opponent's turn, a Lock answered by a Reinforcement)
/// and the optional Crit - each played on a real card in a <see cref="MatchEngine"/>, each with a case where it does not happen.
/// </summary>
/// <remarks>On <see cref="VCardEffectFixture"/>: stacked libraries, rules version 9's open start, seat 0 (Me) active first.</remarks>
public sealed class VCardEffectTriggers5Tests
{
    // Partners (texts in the comments are the printed ones).
    private const string DoubleDown = "vcard:rs-188";       // Boost: +1 PL to 2 of your VT's.
    private const string WhiteKnight = "vcard:rs-185";      // Boost: Swap the position of 2 of your VT's.
    private const string MidnightSnack = "vcard:fp-247";    // Reinforcement: When your Opp. plays a Boost, search your deck for an Ally.
    private const string CriticalCondition = "vcard:aw-245"; // Ally: +1 PL. Lock: If you have less Points than your Opp., +1 PL to a Backstage VT.
    private const string BatsardCat = "vcard:rs-141";       // Mascot Snap: Decay 1 Opp's VT by 1.
    private const string Pestonini = "vcard:rs-128";        // Water Mascot (Lock)
    private const string DreamerCosmate = "vcard:dc-188";   // Mascot Lock with Unity(2)
    private const string Monarch = "vcard:rs-001";          // Water PL8 Snap
    private const string MonarchNine = "vcard:rs-002";      // its PL9
    private const string MonarchTen = "vcard:rs-003";       // its PL10
    private const string ShimmeringDepths = "vcard:aw-213"; // Water World
    private const string CrystalCove = "vcard:aw-214";      // Water World (its own text refused)
    private const string CyYu = "vcard:aw-005";             // Water PL8 Lock: If this VT has at least 13 PL, you may Undertow 1. Crit: Undertow 1.

    // The cards admitted.
    private const string Chabbit = "vcard:rs-146";          // Mascot Snap: If you played a Reinforcement on your Opp's last turn, draw 1 card and +1 PL to a VT.
    private const string Sykkcat = "vcard:fp-021";          // Mascot Passive: At the start of your turn, if your Opp. Unlocked a card or triggered a Snap on their last turn, -2 PL to a VT.
    private const string Purin = "vcard:fp-005";            // Mascot Passive: At the end of your Opp's turn, if your Opp. did not play a Mascot that turn, -1 PL to their Active VT.
    private const string Obkatiekat = "vcard:aw-061";       // Electric PL8 Passive: If this is your Active VT and has at least 16 PL, draw 1 card when you play a Mascot.
    private const string ProjektMelody = "vcard:fp-030";    // Water PL8 Passive: While this VT is the same element as the Active World, when a VT you control evolves, +1 PL to that VT.
    private const string CyFy = "vcard:dc-181";             // Divine PL8 Lock: Unity(2): +1 PL to this VT if you have triggered an Invoke this turn. ... if this VT was not played this turn.
    private const string Jared = "vcard:dc-140";            // Mascot Lock: +1 PL to a Backstage VT you control for each Boost you have played this turn.
    private const string Gwub = "vcard:fp-069";             // Mascot Snap: If you replaced the Active World with one of a different element this turn, Burn any VT spot.
    private const string CosplayCloset = "vcard:fp-243";    // Neutral World: After a VT Unlocks, -2 PL to that VT.
    private const string Froglodyte = "vcard:rs-131";       // Mascot Snap: Your Opp. can only play one Support their next turn.
    private const string MetalBradley = "vcard:aw-196";     // Mascot Snap: Your Opp. cannot swap the positions of their VT's next turn.
    private const string Woodchat = "vcard:fp-085";         // Mascot Snap: Discard your Opp's Mascot. You may not play a Mascot next turn.
    private const string Astro = "vcard:dc-212";            // Mascot Snap: Generate(1). -1 PL to your Active VT. Your Opp. may not play Supports of the same subtype next turn.
    private const string BloodHands = "vcard:fp-077";       // Mascot Lock: This Mascot may not be Locked the turn it is played. ...
    private const string GoonCave = "vcard:dc-249";         // Chaos World: At the start of a player's turn, that player Crits: On success, ... On fail, they can only play 1 Support this turn.
    private const string EnlightenedMimi = "vcard:fp-217";  // Mascot Passive: At the start of your turn, you may Revive a VT you control. If you do, you may only play 1 Support this turn.
    private const string BaoTheWhale = "vcard:dc-069";      // Electric PL8 Lock: Positive: If you lost the previous combat, -1 PL to your Opp's Active VT and draw 1 card. ...
    private const string AmaLee = "vcard:dc-173";           // Divine PL8 Snap: +1 PL to your Opp's Active VT. Generate(1). At the start of your next turn, Generate(1).
    private const string LordAethelstan = "vcard:fp-174";   // Chaos PL8 Passive: After you play a Boost, you may Crit: On success, +1 PL to this VT. On fail, discard the top card of your Opp's deck.
    private const string HenNeko = "vcard:fp-165";          // Mascot Passive: At the end of your turn, if you played less than 2 Supports this turn, you may Crit: ...
    private const string ArtBlock = "vcard:fp-239";         // Chaos World: At the start of a player's turn, their Opp. may Crit: Both players draw 1 card.
    private const string ButchersBlade = "vcard:rs-186";    // Reinforcement: After your Opp. Locks a VT or Ally, -2 PL to that VT.
    private const string SpaceInvaderJuniper = "vcard:dc-097"; // Platinum PL8 Passive: If your Opp. evolved a VT to a PL10 VT last turn, at the start of your turn, you may Greed(2): ...

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;

    private static ZoneId Active(PlayerId player) => VCardRules.ActiveSpot(player);

    private static ZoneId Back(PlayerId player, int slot) => VCardRules.BackstageSlot(player, slot);

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = card.Controller });

    private static bool Logged(VCardEffectFixture fixture, string text) =>
        fixture.State.EventLines.Any(line => line.Contains(text, StringComparison.Ordinal));

    private static int Mana(VCardEffectFixture fixture, PlayerId player) => fixture.State.Player(player).Resources[VCardTokens.Mana];

    private static int DeckCount(VCardEffectFixture fixture, PlayerId player) => fixture.Zone(ZoneId.Of(ZoneKind.Library, player)).Count;

    /// <summary>Answers every question with its first options until one whose prompt names <paramref name="fragment"/> is open.</summary>
    private static DecisionRequest AnswerUntil(VCardEffectFixture fixture, string fragment)
    {
        for (var guard = 0; guard < 200; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } open)
            {
                if (open.Prompt.Contains(fragment, StringComparison.Ordinal))
                    return open;
                var count = Math.Max(open.MinSelections, Math.Min(1, open.MaxSelections));
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(open.Id, open.Options.Where(option => option.Enabled).Take(count)
                    .Select(option => option.Id).ToList())).Accepted);
                continue;
            }

            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.ActivePlayer }).Accepted);
        }

        Assert.Fail($"No question naming '{fragment}' was asked.");
        return null!;
    }

    /// <summary>Plays a Support from hand, answering what it asks; the result of the play itself.</summary>
    private static ActionResult PlaySupport(VCardEffectFixture fixture, PlayerId player, string cardId)
    {
        var result = fixture.Play(player, cardId);
        if (result.Accepted)
            PassQueue(fixture);
        return result;
    }

    /// <summary>Answers the open questions and passes an open Queue until the active player may act again.</summary>
    private static void PassQueue(VCardEffectFixture fixture)
    {
        for (var guard = 0; guard < 20; guard++)
        {
            VCardQuestions.AnswerAll(fixture.Engine);
            if (fixture.State.PriorityPlayer == fixture.State.ActivePlayer)
                return;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }
    }

    private static void Restore(VCardEffectFixture fixture)
    {
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
    }

    private static void ToCombat(VCardEffectFixture fixture)
    {
        var target = 1 + 2 * VCardFormat.Standard.TurnsPerRound;
        for (var guard = 0; guard < 400 && fixture.State.TurnNumber < target; guard++)
        {
            if (VCardQuestions.AnswerAll(fixture.Engine) > 0)
                continue;
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.ActivePlayer }).Accepted);
        }

        VCardQuestions.AnswerAll(fixture.Engine);
    }

    // ------------------------------------------------------------------ the reader: programs and the guard

    [Fact]
    public void TheTriggers5VocabularyNamesNoCard()
    {
        // Generic readers only: no card name or id in this engineer's reader or rules files.
        var source = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "TCGEngine.Games.VCard");
        foreach (var file in new[] { "VCardEffectReader.Triggers5.cs", "VCardRules.Effects.Triggers5.cs" })
        {
            var text = File.ReadAllText(Path.Combine(source, file));
            Assert.DoesNotContain("vcard:", text.Replace("\"vcard:standing\"", string.Empty, StringComparison.Ordinal).Replace("\"vcard:world-ability\"", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
            foreach (var name in new[] { "Chabbit", "Purin", "Froglodyte", "Butcher", "Cosplay", "Goon Cave", "Art Block", "Aethelstan" })
                Assert.DoesNotContain(name, text, StringComparison.Ordinal);
        }
    }

    // ------------------------------------------------------------------ the ledger: the opponent's last turn

    [Fact]
    public void ChabbitDrawsOnlyAfterItsControllerPlayedAReinforcementOnTheOpponentsLastTurn()
    {
        foreach (var responded in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(responded ? [MidnightSnack, Chabbit] : [Chabbit], [DoubleDown]);
            var mine = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));

            // The opponent's turn: a Boost, answered by Midnight Snack (a Reinforcement played on the opponent's turn) or not.
            fixture.ToMain(fixture.Opponent);
            Assert.True(fixture.Play(fixture.Opponent, DoubleDown).Accepted);
            if (responded)
            {
                Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
                Assert.True(fixture.Play(fixture.Me, MidnightSnack).Accepted);
            }

            PassQueue(fixture);

            // The ledger survives a snapshot after the turn changed. (Not one in the middle of the opponent's turn: Core's restore
            // resets the turn order's position - MatchEngine.RestoreState sets NextTurnPlayerIndex before SetTurnOrder zeroes it -
            // so the restored opponent would take the next turn again. Reported; the mid-turn case is pinned on Me's turn below.)
            fixture.ToMain(fixture.Me);
            Restore(fixture);

            // Me's turn: "If you played a Reinforcement on your Opp's last turn, draw 1 card and +1 PL to a VT."
            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Play(fixture.Me, Chabbit).Accepted);
            if (responded)
                fixture.Answer(VCardEffectFixture.Option(mine));
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 1 + (responded ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(responded ? 1 : 0, fixture.PowerLevel(fixture.Card(mine.Id)));
        }
    }

    [Fact]
    public void SykkcatHitsAVtOnlyWhenTheOpponentTriggeredASnapOnTheirLastTurn()
    {
        foreach (var snap in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([Sykkcat], snap ? [BatsardCat] : []);
            fixture.Place(fixture.Me, Sykkcat, VCardRules.MascotSpot(fixture.Me));
            var mine = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);
            if (snap)
            {
                Assert.True(fixture.Play(fixture.Opponent, BatsardCat).Accepted); // a Snap: "Decay 1 Opp's VT by 1"
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            // At the start of Me's turn: "-2 PL to a VT" (Me chooses; the first option is answered).
            fixture.ToMain(fixture.Me);
            Assert.Equal(snap ? -2 : 0, fixture.PowerLevel(fixture.Card(mine.Id)) + fixture.PowerLevel(fixture.Card(theirs.Id)));
        }
    }

    [Fact]
    public void SpaceInvaderJuniperGreedsOnlyAfterTheOpponentEvolvedToAPl10OnTheirLastTurn()
    {
        foreach (var evolved in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([SpaceInvaderJuniper, Fire, Fire, Fire, Fire], evolved ? [MonarchNine, MonarchTen] : [MonarchNine]);
            fixture.Place(fixture.Me, SpaceInvaderJuniper, Active(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, MonarchNine, Active(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);
            if (evolved)
            {
                Assert.True(fixture.Play(fixture.Opponent, MonarchTen).Accepted); // PL9 to PL10 on their turn
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            if (!evolved)
            {
                fixture.ToMain(fixture.Me);
                Assert.Equal(0, fixture.PowerLevel(fixture.Card(back.Id)));
                continue;
            }

            // "you may Greed(2): +1 PL to a Backstage VT you control" - two cards discarded trigger it once.
            var greed = AnswerUntil(fixture, "Greed(2)");
            Assert.Equal(fixture.Me, greed.Player);
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(greed.Id, greed.Options.Take(2).Select(option => option.Id).ToList())).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(1, fixture.PowerLevel(fixture.Card(back.Id)));
        }
    }

    // ------------------------------------------------------------------ the ledger: this turn and the previous combat

    [Fact]
    public void CyFyCountsNotPlayedThisTurnOnlyForAVtThatWasAlreadyOnTheBoardAndNeedsUnity2()
    {
        int Gain(bool placed, bool unity)
        {
            var fixture = new VCardEffectFixture(unity ? [CyFy, DreamerCosmate] : [CyFy], []);
            if (unity)
                fixture.Place(fixture.Me, DreamerCosmate, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            CardInstance cyfy;
            if (placed)
            {
                cyfy = fixture.Place(fixture.Me, CyFy, Active(fixture.Me));
                fixture.ToMain(fixture.Me);
            }
            else
            {
                fixture.ToMain(fixture.Me);
                var id = fixture.InHand(fixture.Me, CyFy);
                Assert.True(fixture.Play(fixture.Me, CyFy).Accepted);
                VCardQuestions.AnswerAll(fixture.Engine);
                cyfy = fixture.Card(id);
            }

            Assert.True(Lock(fixture, cyfy).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            return fixture.PowerLevel(fixture.Card(cyfy.Id));
        }

        Assert.Equal(1, Gain(placed: true, unity: true) - Gain(placed: false, unity: true));
        Assert.Equal(0, Gain(placed: true, unity: false)); // Unity(2): CyFy alone is one card with Unity
    }

    [Fact]
    public void JaredCountsTheBoostsPlayedThisTurn()
    {
        foreach (var boosts in new[] { 1, 0 })
        {
            var fixture = new VCardEffectFixture([Jared, DoubleDown], []);
            var jared = fixture.Place(fixture.Me, Jared, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.ToMain(fixture.Me);
            if (boosts == 1)
                Assert.True(PlaySupport(fixture, fixture.Me, DoubleDown).Accepted); // +1 PL to both VTs
            Restore(fixture); // "this turn" survives a snapshot in the middle of the turn

            Assert.True(Lock(fixture, jared).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(2 * boosts, fixture.PowerLevel(fixture.Card(back.Id)));
        }
    }

    [Fact]
    public void GwubBurnsOnlyAfterTheActiveWorldWasReplacedByOneOfADifferentElement()
    {
        foreach (var different in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ShimmeringDepths, different ? CosplayCloset : CrystalCove, Gwub], []);
            fixture.Place(fixture.Me, ShimmeringDepths, VCardRules.WorldSpot); // Water
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, different ? CosplayCloset : CrystalCove).Accepted); // Neutral, or Water again
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.True(fixture.Play(fixture.Me, Gwub).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            var burns = fixture.State.Players.Sum(player => new[] { Active(player.Id) }.Concat(Enumerable.Range(0, 4).Select(slot => Back(player.Id, slot)))
                .Sum(spot => player.Resources[VCardTokens.SpotKey(VCardTokens.Burn, spot)]));
            Assert.Equal(different ? 1 : 0, burns);
        }
    }

    [Fact]
    public void BaoTheWhaleHitsAfterALostCombatAndCosplayClosetHitsTheVtThatUnlockedAfterCombat()
    {
        foreach (var lose in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([CosplayCloset, BaoTheWhale], []);
            fixture.Place(fixture.Me, CosplayCloset, VCardRules.WorldSpot);
            var mine = fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var bao = fixture.Place(fixture.Me, BaoTheWhale, Back(fixture.Me, 0));
            var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var theirBack = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            (lose ? theirs : mine).Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
            fixture.ToMain(fixture.Me);

            // Locked through combat (its Negative does nothing: nothing evolved); 7.4.1.3 Unlocks it - "After a VT Unlocks, -2 PL".
            Assert.True(Lock(fixture, bao).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            ToCombat(fixture);
            Assert.Equal(lose ? 0 : 1, fixture.Rules.ScoreSystem.ScoreOf(fixture.State, fixture.Me));
            Assert.Equal(Active(fixture.Me), fixture.Card(bao.Id).Zone); // the only Backstage VT moved up (7.4.1.2)
            Assert.False(fixture.Card(bao.Id).IsTapped);
            Assert.Equal(-2, fixture.PowerLevel(fixture.Card(bao.Id)));
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(theirBack.Id))); // never Locked: it did not Unlock

            // Positive: "If you lost the previous combat, -1 PL to your Opp's Active VT and draw 1 card."
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;
            var before = fixture.PowerLevel(fixture.Card(theirBack.Id));
            Assert.True(Lock(fixture, fixture.Card(bao.Id)).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand + (lose ? 1 : 0), fixture.Hand(fixture.Me).Count);
            Assert.Equal(before - (lose ? 1 : 0), fixture.PowerLevel(fixture.Card(theirBack.Id)));
        }
    }

    // ------------------------------------------------------------------ standing effects

    [Fact]
    public void FroglodyteLetsTheOpponentPlayOnlyOneSupportOnTheirNextTurnAndItSurvivesASnapshot()
    {
        foreach (var froglodyte in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(froglodyte ? [Froglodyte] : [], [DoubleDown, DoubleDown]);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            if (froglodyte)
            {
                Assert.True(fixture.Play(fixture.Me, Froglodyte).Accepted);
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            fixture.ToMain(fixture.Opponent);
            var snapshot = MatchSnapshotter.Capture(fixture.Engine);
            Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);

            Assert.True(PlaySupport(fixture, fixture.Opponent, DoubleDown).Accepted);
            var second = fixture.Play(fixture.Opponent, DoubleDown);
            Assert.Equal(!froglodyte, second.Accepted);
            if (froglodyte)
                Assert.Equal("An effect lets this player play only one Support this turn.", second.Error);
        }
    }

    [Fact]
    public void FroglodyteBindsOnlyTheOpponentsNextTurnNotTheTurnItWasPlayed()
    {
        var fixture = new VCardEffectFixture([Froglodyte, DoubleDown, DoubleDown], [DoubleDown, DoubleDown]);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Froglodyte).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.True(PlaySupport(fixture, fixture.Me, DoubleDown).Accepted);
        Assert.True(PlaySupport(fixture, fixture.Me, DoubleDown).Accepted);

        // Their next turn binds; the one after it does not.
        fixture.ToMain(fixture.Opponent);
        Assert.True(PlaySupport(fixture, fixture.Opponent, DoubleDown).Accepted);
        Assert.False(fixture.Play(fixture.Opponent, DoubleDown).Accepted);
        fixture.ToMain(fixture.Me);
        fixture.ToMain(fixture.Opponent);
        Assert.True(PlaySupport(fixture, fixture.Opponent, DoubleDown).Accepted);
    }

    [Fact]
    public void MetalBradleyStopsTheOpponentsSwapOnTheirNextTurn()
    {
        foreach (var bradley in new[] { true, false })
        {
            var fixture = new VCardEffectFixture(bradley ? [MetalBradley] : [], [WhiteKnight]);
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var theirActive = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            var theirBack = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            if (bradley)
            {
                Assert.True(fixture.Play(fixture.Me, MetalBradley).Accepted);
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            fixture.ToMain(fixture.Opponent);
            Assert.True(PlaySupport(fixture, fixture.Opponent, WhiteKnight).Accepted); // "Swap the position of 2 of your VT's."
            Assert.Equal(bradley ? Active(fixture.Opponent) : Back(fixture.Opponent, 0), fixture.Card(theirActive.Id).Zone);
            Assert.Equal(bradley ? Back(fixture.Opponent, 0) : Active(fixture.Opponent), fixture.Card(theirBack.Id).Zone);
        }
    }

    [Fact]
    public void WoodchatBarsItsControllersMascotOnTheirNextTurnOnly()
    {
        var fixture = new VCardEffectFixture([Woodchat, Pestonini, Pestonini], [BatsardCat]);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.Place(fixture.Opponent, BatsardCat, VCardRules.MascotSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Woodchat).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Empty(fixture.Zone(VCardRules.MascotSpot(fixture.Opponent))); // "Discard your Opp's Mascot."

        fixture.ToMain(fixture.Opponent);
        fixture.ToMain(fixture.Me);
        var barred = fixture.Play(fixture.Me, Pestonini);
        Assert.False(barred.Accepted);
        Assert.Equal("An effect stops this player from playing a Mascot this turn.", barred.Error);
        fixture.ToMain(fixture.Opponent);
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Pestonini).Accepted);
    }

    [Fact]
    public void AstroStopsASecondSupportOfTheSameSubtypeButNotAnotherSubtype()
    {
        var fixture = new VCardEffectFixture([Astro], [DoubleDown, DoubleDown, CriticalCondition]);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, Astro).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);

        fixture.ToMain(fixture.Opponent);
        Assert.True(PlaySupport(fixture, fixture.Opponent, DoubleDown).Accepted);
        var again = fixture.Play(fixture.Opponent, DoubleDown);
        Assert.False(again.Accepted);
        Assert.Equal("An effect stops this player from playing a second Support of the same subtype this turn.", again.Error);
        Assert.True(PlaySupport(fixture, fixture.Opponent, CriticalCondition).Accepted); // an Ally: another subtype
    }

    [Fact]
    public void BloodHandsCannotBeLockedTheTurnItIsPlayedButOnALaterTurn()
    {
        var fixture = new VCardEffectFixture([BloodHands], []);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var hands = fixture.InHand(fixture.Me, BloodHands);
        Assert.True(fixture.Play(fixture.Me, BloodHands).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.DoesNotContain(fixture.Rules.GetLegalActions(fixture.State, fixture.Me), offer => offer.Action is ActivateAbilityAction lockIt && lockIt.Card == hands);
        Assert.False(Lock(fixture, fixture.Card(hands)).Accepted);

        fixture.ToMain(fixture.Opponent);
        fixture.ToMain(fixture.Me);
        Assert.True(Lock(fixture, fixture.Card(hands)).Accepted);
        Assert.True(fixture.Card(hands).IsTapped);
    }

    [Fact]
    public void GoonCaveGivesTheActivePlayerEitherPlOrAOneSupportLimitByItsCoinOnBothSeats()
    {
        var fixture = new VCardEffectFixture([GoonCave, DoubleDown, DoubleDown], [DoubleDown, DoubleDown]);
        fixture.Place(fixture.Me, GoonCave, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        var myBack = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        var back = fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));

        // "that player Crits: On success, +1 PL to a Backstage VT they control. On fail, they can only play 1 Support this turn."
        foreach (var (seat, vt) in new[] { (fixture.Opponent, back), (fixture.Me, myBack) })
        {
            var other = seat == fixture.Me ? back : myBack;
            var otherLevel = fixture.PowerLevel(fixture.Card(other.Id));
            fixture.ToMain(seat);
            var success = fixture.PowerLevel(fixture.Card(vt.Id)) == 1;
            Assert.Equal(success ? 1 : 0, fixture.PowerLevel(fixture.Card(vt.Id)));
            Assert.Equal(otherLevel, fixture.PowerLevel(fixture.Card(other.Id))); // the player whose turn it is, only
            var level = fixture.PowerLevel(fixture.Card(vt.Id));
            Assert.True(PlaySupport(fixture, seat, DoubleDown).Accepted);
            Assert.Equal(success, fixture.Play(seat, DoubleDown).Accepted);
            if (success)
                PassQueue(fixture);
            Assert.True(fixture.PowerLevel(fixture.Card(vt.Id)) >= level);
        }
    }

    [Fact]
    public void EnlightenedMimiLimitsSupportsOnlyWhenItsControllerRevived()
    {
        foreach (var revive in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([EnlightenedMimi, DoubleDown, DoubleDown, DoubleDown], []);
            fixture.Place(fixture.Me, EnlightenedMimi, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var back = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Me, Water, Back(fixture.Me, 1));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Opponent);

            var question = AnswerUntil(fixture, "Revive a VT you control");
            Assert.Equal(fixture.Me, question.Player);
            fixture.Answer(revive ? "yes" : "no");
            if (revive)
                fixture.Answer(VCardEffectFixture.Option(back));
            fixture.ToMain(fixture.Me);
            Assert.Equal(revive ? ZoneKind.Library : ZoneKind.Backstage, fixture.Card(back.Id).Zone.Kind);
            Assert.True(PlaySupport(fixture, fixture.Me, DoubleDown).Accepted);
            Assert.Equal(!revive, fixture.Play(fixture.Me, DoubleDown).Accepted);
        }
    }

    // ------------------------------------------------------------------ watched events and heads

    [Fact]
    public void PurinHitsTheOpponentsActiveVtAtTheEndOfTheirTurnUnlessTheyPlayedAMascot()
    {
        foreach (var mascot in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([Purin], mascot ? [BatsardCat] : []);
            fixture.Place(fixture.Me, Purin, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            var theirs = fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));

            // The end of Me's own turn is not the opponent's.
            fixture.ToMain(fixture.Opponent);
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(theirs.Id)));
            if (mascot)
            {
                Assert.True(fixture.Play(fixture.Opponent, BatsardCat).Accepted);
                VCardQuestions.AnswerAll(fixture.Engine);
            }

            fixture.ToMain(fixture.Me);
            Assert.Equal(mascot ? 0 : -1, fixture.PowerLevel(fixture.Card(theirs.Id)));
        }
    }

    [Fact]
    public void ObkatiekatDrawsBeforeTheMascotsSnapOnlyAsAnActiveVtWithAtLeast16Pl()
    {
        // "draw 1 card when you play a Mascot": 4.6.6.2, a "When" effect happens before the condition has finished triggering, so
        // the card is drawn before Batsard Cat's Snap asks which of the opponent's two VTs it Decays.
        foreach (var counters in new[] { 8, 4 })
        {
            var fixture = new VCardEffectFixture([Obkatiekat, BatsardCat], []);
            var kat = fixture.Place(fixture.Me, Obkatiekat, Active(fixture.Me));
            kat.Counters.Add(new Counter(VCardTokens.PowerLevel, counters));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.Place(fixture.Opponent, Fire, Back(fixture.Opponent, 0));
            fixture.ToMain(fixture.Me);
            var hand = fixture.Hand(fixture.Me).Count;
            Assert.True(fixture.Play(fixture.Me, BatsardCat).Accepted);
            var target = Assert.Single(fixture.State.PendingDecisions);
            Assert.Equal(fixture.Me, target.Player);
            Assert.Equal(hand - 1 + (counters == 8 ? 1 : 0), fixture.Hand(fixture.Me).Count);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(hand - 1 + (counters == 8 ? 1 : 0), fixture.Hand(fixture.Me).Count);
        }
    }

    [Fact]
    public void ProjektMelodyPumpsAnEvolvingVtOnlyWhileItMatchesTheActiveWorld()
    {
        foreach (var world in new[] { true, false })
        {
            var fixture = new VCardEffectFixture([ShimmeringDepths, ProjektMelody, Monarch, MonarchNine], []);
            if (world)
                fixture.Place(fixture.Me, ShimmeringDepths, VCardRules.WorldSpot); // Water, like Projekt Melody
            fixture.Place(fixture.Me, ProjektMelody, Active(fixture.Me));
            fixture.Place(fixture.Me, Monarch, Back(fixture.Me, 0));
            fixture.ToMain(fixture.Me);
            var nine = fixture.InHand(fixture.Me, MonarchNine);
            Assert.True(fixture.Play(fixture.Me, MonarchNine).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Equal(world ? 1 : 0, fixture.PowerLevel(fixture.Card(nine)));
        }
    }

    [Fact]
    public void ButchersBladeHitsTheLockedVtOrTheVtTheLockedAllyIsAttachedToAfterTheLockEffect()
    {
        // Lead decision (r1223): after an Ally is Locked, "that VT" is the VTuber it is attached to; an "After" Reinforcement
        // resolves after the Lock effect (clarification). CyYu's Lock asks its "may" first, then the Blade hits.
        var fixture = new VCardEffectFixture([CyYu, CriticalCondition], [ButchersBlade, ButchersBlade]);
        var cyyu = fixture.Place(fixture.Me, CyYu, Active(fixture.Me));
        cyyu.Counters.Add(new Counter(VCardTokens.PowerLevel, 5));
        var back = fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        Assert.True(Lock(fixture, cyyu).Accepted);
        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer);
        Assert.True(fixture.Play(fixture.Opponent, ButchersBlade).Accepted);
        PassQueue(fixture);
        Assert.Equal(3, fixture.PowerLevel(fixture.Card(cyyu.Id)));

        // An Ally Locked: its host is "that VT".
        var ally = fixture.InHand(fixture.Me, CriticalCondition);
        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = ally, Player = fixture.Me }).Accepted); // onto the Active CyYu
        PassQueue(fixture);
        Assert.True(Lock(fixture, fixture.Card(ally)).Accepted);
        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer);
        Assert.True(fixture.Play(fixture.Opponent, ButchersBlade).Accepted);
        PassQueue(fixture);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(cyyu.Id)));
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(back.Id)));
    }

    [Fact]
    public void AmaLeeGeneratesNowAndAgainAtTheStartOfItsControllersNextTurn()
    {
        var fixture = new VCardEffectFixture([AmaLee], []);
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        Assert.True(fixture.Play(fixture.Me, AmaLee).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(1, Mana(fixture, fixture.Me));
        fixture.ToMain(fixture.Opponent);
        Assert.Equal(0, Mana(fixture, fixture.Me)); // 8.3.14.3: lost at the end of the turn
        fixture.ToMain(fixture.Me);
        Assert.Equal(1, Mana(fixture, fixture.Me));
        fixture.ToMain(fixture.Opponent);
        fixture.ToMain(fixture.Me);
        Assert.Equal(0, Mana(fixture, fixture.Me));
    }

    // ------------------------------------------------------------------ the optional Crit

    [Fact]
    public void LordAethelstanAsksBeforeItFlipsAndADeclineDoesNothing()
    {
        foreach (var flip in new[] { false, true })
        {
            var fixture = new VCardEffectFixture([LordAethelstan, DoubleDown], []);
            var lord = fixture.Place(fixture.Me, LordAethelstan, Active(fixture.Me));
            fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, DoubleDown).Accepted);
            var question = AnswerUntil(fixture, "do you want to Crit");
            Assert.Equal((DecisionKind.YesNo, fixture.Me), (question.Kind, question.Player));
            var deck = DeckCount(fixture, fixture.Opponent);
            var level = fixture.PowerLevel(fixture.Card(lord.Id));
            fixture.Answer(flip ? "yes" : "no");
            VCardQuestions.AnswerAll(fixture.Engine);
            var gained = fixture.PowerLevel(fixture.Card(lord.Id)) - level;
            var milled = deck - DeckCount(fixture, fixture.Opponent);
            Assert.Equal(flip ? 1 : 0, gained + milled); // a success pumps, a fail mills; declined, neither
        }
    }

    [Fact]
    public void HenNekoAsksAtTheEndOfTheTurnOnlyAfterFewerThanTwoSupports()
    {
        foreach (var supports in new[] { 0, 2 })
        {
            var fixture = new VCardEffectFixture([HenNeko, DoubleDown, DoubleDown], []);
            fixture.Place(fixture.Me, HenNeko, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, Active(fixture.Me));
            fixture.Place(fixture.Me, Water, Back(fixture.Me, 0));
            fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            for (var i = 0; i < supports; i++)
                Assert.True(PlaySupport(fixture, fixture.Me, DoubleDown).Accepted);
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me }).Accepted); // to the End of Turn Phase
            var asked = fixture.State.PendingDecisions.Any(open => open.Prompt.Contains("do you want to Crit", StringComparison.Ordinal));
            Assert.Equal(supports < 2, asked);
        }
    }

    [Fact]
    public void ArtBlockAsksTheActivePlayersOpponentOnBothSeatsAndBothDrawOnASuccess()
    {
        var fixture = new VCardEffectFixture([ArtBlock], []);
        fixture.Place(fixture.Me, ArtBlock, VCardRules.WorldSpot);
        fixture.Place(fixture.Me, Water, Active(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, Active(fixture.Opponent));
        fixture.ToMain(fixture.Me);

        // The opponent's turn starts: "their Opp." is Me, who declines; nobody draws.
        Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Me }).Accepted);
        var question = AnswerUntil(fixture, "do you want to Crit");
        Assert.Equal((fixture.Opponent, fixture.Me), (fixture.State.ActivePlayer, question.Player));
        var hands = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count);
        fixture.Answer("no");
        Assert.Equal(hands, (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count));

        // Me's turn starts: the opponent is asked and flips; on a success both players draw 1 card, on a fail neither.
        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.Opponent }).Accepted);
        question = AnswerUntil(fixture, "do you want to Crit");
        Assert.Equal((fixture.Me, fixture.Opponent), (fixture.State.ActivePlayer, question.Player));
        hands = (fixture.Hand(fixture.Me).Count, fixture.Hand(fixture.Opponent).Count);
        fixture.Answer("yes");
        var drawn = (fixture.Hand(fixture.Me).Count - hands.Item1, fixture.Hand(fixture.Opponent).Count - hands.Item2);
        Assert.True(drawn is (1, 1) or (0, 0), drawn.ToString());
    }
}
