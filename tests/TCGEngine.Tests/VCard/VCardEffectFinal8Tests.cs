// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1226 (final8): Chibidoki (fp-158), D.A.D. (aw-188), Sweet Doughmain (aw-226), Chat (fp-157), Doki's True Form
/// (rs-031) and the Backstage total of a tie (7.3.1.3), each as the lead decided it.
/// </summary>
public sealed class VCardEffectFinal8Tests
{
    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;
    private const string Chibidoki = "vcard:fp-158";   // Vt Snap (Chaos): -1 PL to VT's adjacent to a VT of the same element. Generate(1).

    private static int Pl(VCardEffectFixture fixture, CardInstance card) => fixture.State.Cards.TryGet(card.Id) is { } now ? fixture.PowerLevel(now) : int.MinValue;

    private static int Mana(VCardEffectFixture fixture, PlayerId player) => fixture.State.Player(player).Resources[VCardTokens.Mana];

    // ------------------------------------------------------------------------------------------ Chibidoki

    /// <summary>
    /// Three Fire VTs side by side on the player's Backstage, Chibidoki played into the fourth spot (Chaos, next to Fire): the
    /// three lose 1 PL each - the middle one once, though it has two such neighbours. On the other board two Water VTs side by
    /// side lose 1 each, except the one with a Bolster (8.1: the effect is cancelled and the Bolster goes); the Fire VT next to
    /// a Water one and both Active VTs keep their level. Then Generate(1). Played from either seat.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChibidokiTakesOnePlFromEveryVtNextToOneOfItsElementOnBothBoardsOnceEachThenGenerates(bool opponentPlays)
    {
        List<string> mine = [Chibidoki, Fire, Fire, Fire, Water];
        List<string> theirs = [Water, Water, Fire, Fire];
        var fixture = opponentPlays
            ? new VCardEffectFixture(theirs, mine, seed: 5)
            : new VCardEffectFixture(mine, theirs, seed: 5);
        var player = opponentPlays ? fixture.Opponent : fixture.Me;
        var other = opponentPlays ? fixture.Me : fixture.Opponent;
        var myActive = fixture.Place(player, Water, VCardRules.ActiveSpot(player));
        var mineBack = Enumerable.Range(0, 3).Select(slot => fixture.Place(player, Fire, VCardRules.BackstageSlot(player, slot))).ToList();
        var theirActive = fixture.Place(other, Fire, VCardRules.ActiveSpot(other));
        var w0 = fixture.Place(other, Water, VCardRules.BackstageSlot(other, 0));
        var w1 = fixture.Place(other, Water, VCardRules.BackstageSlot(other, 1));
        var f2 = fixture.Place(other, Fire, VCardRules.BackstageSlot(other, 2));
        w1.Counters.Add(new Counter(VCardTokens.Bolster, 1));
        fixture.ToMain(player);

        var watched = new[] { myActive, theirActive, w0, w1, f2 }.Concat(mineBack).ToList();
        var before = watched.ToDictionary(card => card.Id, card => Pl(fixture, card));
        var mana = Mana(fixture, player);
        Assert.True(fixture.Play(player, Chibidoki).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);

        var chibidoki = fixture.Card(Assert.Single(fixture.Zone(VCardRules.BackstageSlot(player, 3))));
        Assert.Equal(Chibidoki, chibidoki.DefinitionId);
        int Delta(CardInstance card) => Pl(fixture, card) - before[card.Id];
        Assert.All(mineBack, card => Assert.Equal(-1, Delta(card)));
        Assert.Equal(0, fixture.PowerLevel(chibidoki));
        Assert.Equal(0, Delta(myActive));
        Assert.Equal(0, Delta(theirActive));
        Assert.Equal(-1, Delta(w0));
        Assert.Equal(0, Delta(w1));
        Assert.Equal(0, fixture.Card(w1.Id).CounterTotal(VCardTokens.Bolster));
        Assert.Equal(0, Delta(f2));
        Assert.Equal(mana + 1, Mana(fixture, player));
    }

    /// <summary>The card itself counts like any other: two Chibidokis side by side (both Chaos) lose 1 PL each; nothing else does.</summary>
    [Fact]
    public void ChibidokiCountsItselfNextToAnotherChaosVt()
    {
        var fixture = new VCardEffectFixture([Chibidoki, Chibidoki, Fire], [], seed: 5);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var water = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        var fire = fixture.Place(fixture.Me, Fire, VCardRules.BackstageSlot(fixture.Me, 1));
        var first = fixture.Place(fixture.Me, Chibidoki, VCardRules.BackstageSlot(fixture.Me, 2));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var before = new[] { water, fire, first }.ToDictionary(card => card.Id, card => Pl(fixture, card));

        Assert.True(fixture.Play(fixture.Me, Chibidoki).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);

        var second = fixture.Card(Assert.Single(fixture.Zone(VCardRules.BackstageSlot(fixture.Me, 3))));
        Assert.Equal(-1, fixture.PowerLevel(second));
        Assert.Equal(-1, Pl(fixture, first) - before[first.Id]);
        Assert.Equal(0, Pl(fixture, water) - before[water.Id]);
        Assert.Equal(0, Pl(fixture, fire) - before[fire.Id]);
    }

    // ------------------------------------------------------------------------------------------ D.A.D.

    private const string Dad = "vcard:aw-188";   // Mascot Snap: Each player chooses a Backstage VT they control and take turns flipping a coin, ...
    private const string Wip = "vcard:fp-244";   // World: The first time a player fails a Crit on their turn, they may attempt that Crit again. ...

    private static string FillerOf(VCardEffectFixture fixture, PlayerId player) => player == fixture.Me ? Water : Fire;

    /// <summary>The player (Me or the opponent) in their Main Phase with D.A.D. in hand; each side gets that many Backstage VTs.</summary>
    private static (VCardEffectFixture Fixture, PlayerId Player, PlayerId Other) DadFixture(ulong seed, bool opponentPlays, int mine, int theirs, bool wip = false)
    {
        List<string> cards = wip ? [Dad, Wip] : [Dad];
        var fixture = opponentPlays ? new VCardEffectFixture([], cards, seed: seed) : new VCardEffectFixture(cards, [], seed: seed);
        var player = opponentPlays ? fixture.Opponent : fixture.Me;
        var other = opponentPlays ? fixture.Me : fixture.Opponent;
        fixture.Place(player, FillerOf(fixture, player), VCardRules.ActiveSpot(player));
        fixture.Place(other, FillerOf(fixture, other), VCardRules.ActiveSpot(other));
        for (var slot = 0; slot < mine; slot++)
            fixture.Place(player, FillerOf(fixture, player), VCardRules.BackstageSlot(player, slot));
        for (var slot = 0; slot < theirs; slot++)
            fixture.Place(other, FillerOf(fixture, other), VCardRules.BackstageSlot(other, slot));
        if (wip)
            fixture.Place(player, Wip, VCardRules.WorldSpot);
        fixture.ToMain(player);
        return (fixture, player, other);
    }

    private static bool IsDadQuestion(DecisionRequest question) =>
        question.Prompt.StartsWith("D.A.D. (Doki Amber Doge): choose a Backstage VT you control", StringComparison.Ordinal);

    private static List<string> Flips(VCardEffectFixture fixture, int from) =>
        fixture.State.EventLines.Skip(from).Where(line => line.Contains(" for D.A.D. (Doki Amber Doge)", StringComparison.Ordinal)).ToList();

    private static CardInstance Back(VCardEffectFixture fixture, PlayerId player, int slot) =>
        fixture.Card(fixture.Zone(VCardRules.BackstageSlot(player, slot)).Single());

    /// <summary>
    /// Both choices come first, the active player's, then the other one's; only then one coin each, the active player's first, and
    /// a heads gives that player's chosen VT +1 PL - the other Backstage VTs get nothing. From either seat; the scan sees both faces.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DadAsksBothPlayersForABackstageVtFirstThenEachFlipsOneCoinAndHeadsGivesThatVtOnePl(bool opponentPlays)
    {
        var faces = new HashSet<bool>();
        for (ulong seed = 1; seed <= 40 && faces.Count < 2; seed++)
        {
            var (fixture, player, other) = DadFixture(seed, opponentPlays, 2, 2);
            var (mine, theirs) = (Back(fixture, player, 1), Back(fixture, other, 0));
            var (mineIdle, theirsIdle) = (Back(fixture, player, 0), Back(fixture, other, 1));
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(player, Dad).Accepted);

            var first = fixture.Question();
            Assert.True(IsDadQuestion(first), first.Prompt);
            Assert.Equal(player, first.Player);
            Assert.Equal(2, first.Options.Count);
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(first.Id, [VCardEffectFixture.Option(mine)])).Accepted);
            Assert.Empty(Flips(fixture, lines)); // no coin before both have chosen

            var second = fixture.Question();
            Assert.True(IsDadQuestion(second), second.Prompt);
            Assert.Equal(other, second.Player);
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(second.Id, [VCardEffectFixture.Option(theirs)])).Accepted);
            VCardQuestions.AnswerAll(fixture.Engine);

            var flips = Flips(fixture, lines);
            Assert.Equal(2, flips.Count);
            Assert.Contains(fixture.State.Player(player).DisplayName + " flipped", flips[0]);
            Assert.Contains(fixture.State.Player(other).DisplayName + " flipped", flips[1]);
            Assert.Equal(flips[0].Contains("heads", StringComparison.Ordinal) ? 1 : 0, fixture.PowerLevel(fixture.Card(mine.Id)));
            Assert.Equal(flips[1].Contains("heads", StringComparison.Ordinal) ? 1 : 0, fixture.PowerLevel(fixture.Card(theirs.Id)));
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(mineIdle.Id)));
            Assert.Equal(0, fixture.PowerLevel(fixture.Card(theirsIdle.Id)));
            faces.Add(flips[0].Contains("heads", StringComparison.Ordinal));
            faces.Add(flips[1].Contains("heads", StringComparison.Ordinal));
        }

        Assert.Equal(2, faces.Count);
    }

    /// <summary>A player without a Backstage VT chooses nothing and does not flip; one Backstage VT needs no question.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DadSkipsAPlayerWithoutABackstageVtAndAsksNobodyWithOnlyOneChoice(bool opponentPlays)
    {
        var (fixture, player, other) = DadFixture(3, opponentPlays, 1, 0);
        var mine = Back(fixture, player, 0);
        var lines = fixture.State.EventLines.Count;
        Assert.True(fixture.Play(player, Dad).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        var flips = Flips(fixture, lines);
        var flip = Assert.Single(flips);
        Assert.Contains(fixture.State.Player(player).DisplayName + " flipped", flip);
        Assert.Equal(flip.Contains("heads", StringComparison.Ordinal) ? 1 : 0, fixture.PowerLevel(fixture.Card(mine.Id)));

        var (none, _, _) = DadFixture(3, opponentPlays, 0, 0);
        lines = none.State.EventLines.Count;
        Assert.True(none.Play(opponentPlays ? none.Opponent : none.Me, Dad).Accepted);
        Assert.Empty(none.State.PendingDecisions);
        Assert.Empty(Flips(none, lines));
    }

    /// <summary>Both questions survive a snapshot and restore; the stock bot answers them on every strength.</summary>
    [Fact]
    public void DadsQuestionsSurviveASnapshotAndTheBotAnswersThem()
    {
        var (fixture, player, other) = DadFixture(4, false, 2, 2);
        var lines = fixture.State.EventLines.Count;
        Assert.True(fixture.Play(player, Dad).Accepted);
        foreach (var expected in new[] { player, other })
        {
            var question = fixture.Question();
            Assert.True(IsDadQuestion(question), question.Prompt);
            var snapshot = MatchSnapshotter.Capture(fixture.Engine);
            Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
            var restored = fixture.Question();
            Assert.Equal(question.Id, restored.Id);
            Assert.Equal(expected, restored.Player);
            Assert.Equal(question.Options.Select(option => option.Id), restored.Options.Select(option => option.Id));
            var answer = new VCardBot(seed: 7).DecideDecision(fixture.Engine.ViewFor(restored.Player), restored.Id);
            Assert.NotNull(answer);
            Assert.True(fixture.Engine.SubmitAnswer(answer!).Accepted);
        }

        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(2, Flips(fixture, lines).Count);
    }

    /// <summary>The flips are no Crit: with WIP as the Active World a tails asks no retry question and flips nothing again.</summary>
    [Fact]
    public void DadsTailsIsNoFailedCritForWip()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var (fixture, player, _) = DadFixture(seed, false, 1, 0, wip: true);
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(player, Dad).Accepted);
            var flip = Assert.Single(Flips(fixture, lines));
            if (flip.Contains("heads", StringComparison.Ordinal))
                continue;
            Assert.Empty(fixture.State.PendingDecisions);
            return;
        }

        Assert.Fail("No seed flipped tails.");
    }

    // ------------------------------------------------------------------------------------------ Sweet Doughmain

    private const string Doughmain = "vcard:aw-226";   // World: When a player evolves a VT, instead of drawing, +1 PL to a different VT for every card they would have drawn.
    private const string Monarch8 = "vcard:rs-001";    // Vt PL8
    private const string Monarch9 = "vcard:rs-002";    // Vt PL9, evolves from rs-001
    private const string Monarch10 = "vcard:rs-003";   // Vt PL10, evolves from rs-002

    /// <summary>The player in their Main Phase with the evolution in hand, its lower form Active, Sweet Doughmain the Active World.</summary>
    private static (VCardEffectFixture Fixture, PlayerId Player, PlayerId Other, CardInstance Lower) DoughFixture(ulong seed, bool opponentPlays,
        string lower = Monarch8, string evolution = Monarch9, bool world = true)
    {
        List<string> cards = [evolution, lower, Doughmain];
        var fixture = opponentPlays ? new VCardEffectFixture([], cards, seed: seed) : new VCardEffectFixture(cards, [], seed: seed);
        var player = opponentPlays ? fixture.Opponent : fixture.Me;
        var other = opponentPlays ? fixture.Me : fixture.Opponent;
        var active = fixture.Place(player, lower, VCardRules.ActiveSpot(player));
        fixture.Place(other, FillerOf(fixture, other), VCardRules.ActiveSpot(other));
        fixture.ToMain(player);
        if (world)
            fixture.Place(player, Doughmain, VCardRules.WorldSpot);
        return (fixture, player, other, active);
    }

    private static bool IsDoughQuestion(DecisionRequest question) =>
        question.Prompt.StartsWith("Sweet Doughmain: instead of drawing for the evolution, choose a different VT", StringComparison.Ordinal);

    /// <summary>
    /// An evolution draws nothing; the evolving player chooses one other VT on either board (the evolved one is not offered) and it
    /// gets +1 PL per card that would have been drawn. From either seat; the chosen VT may be the other player's.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SweetDoughmainReplacesTheEvolutionsDrawWithPlOnOneOtherVtOfEitherBoard(bool opponentPlays)
    {
        var (fixture, player, other, lower) = DoughFixture(6, opponentPlays);
        var mineBack = fixture.Place(player, FillerOf(fixture, player), VCardRules.BackstageSlot(player, 0));
        var theirs = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(other)).Single());
        var (hand, library) = (fixture.Hand(player).Count, fixture.Zone(ZoneId.Of(ZoneKind.Library, player)).Count);
        Assert.True(fixture.Play(player, Monarch9).Accepted);

        var question = fixture.Question();
        Assert.True(IsDoughQuestion(question), question.Prompt);
        Assert.Equal(player, question.Player);
        Assert.Contains("+1 PL", question.Prompt);
        var evolved = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(player)).Single());
        Assert.Equal(Monarch9, evolved.DefinitionId);
        Assert.Equal(new[] { VCardEffectFixture.Option(mineBack), VCardEffectFixture.Option(theirs) }.Order(), question.Options.Select(option => option.Id).Order());
        Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(question.Id, [VCardEffectFixture.Option(theirs)])).Accepted);
        VCardQuestions.AnswerAll(fixture.Engine);

        Assert.Equal(hand - 1, fixture.Hand(player).Count);
        Assert.Equal(library, fixture.Zone(ZoneId.Of(ZoneKind.Library, player)).Count);
        Assert.Equal(1, fixture.PowerLevel(fixture.Card(theirs.Id)));
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(mineBack.Id)));
        Assert.Equal(0, fixture.PowerLevel(evolved));
    }

    /// <summary>PL9 to PL10 would draw two: the one other VT gets +2, with no question (it is the only one).</summary>
    [Fact]
    public void SweetDoughmainGivesTwoForAnEvolutionToPl10()
    {
        var (fixture, player, other, _) = DoughFixture(6, false, Monarch9, Monarch10);
        var theirs = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(other)).Single());
        var hand = fixture.Hand(player).Count;
        Assert.True(fixture.Play(player, Monarch10).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(hand - 1, fixture.Hand(player).Count);
        Assert.Equal(2, fixture.PowerLevel(fixture.Card(theirs.Id)));
    }

    /// <summary>Havoc's "draws 1 extra card when evolving" is part of what would have been drawn; a draw cap cuts it to what it still allows.</summary>
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void SweetDoughmainCountsTheExtraCardAndTheDrawCap(bool capped, int expected)
    {
        var (fixture, player, other, _) = DoughFixture(6, false);
        var theirs = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(other)).Single());
        fixture.State.PhaseContext ??= new VCardEffectContext();
        var turn = ((VCardEffectContext)fixture.State.PhaseContext).Turn;
        turn[$"{player.Value}:{VCardRestrictions.EvolveExtraDraw}"] = 1;
        if (capped)
        {
            turn[$"{player.Value}:{VCardRestrictions.DrawCap}"] = 2;
            turn[$"{player.Value}:drawn"] = 1;
        }

        Assert.True(fixture.Play(player, Monarch9).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(expected, fixture.PowerLevel(fixture.Card(theirs.Id)));
    }

    /// <summary>No other VT: nothing happens, and still nothing is drawn. Without the World the evolution draws as before.</summary>
    [Fact]
    public void SweetDoughmainWithNoOtherVtGivesNothingAndDrawsNothing()
    {
        var (fixture, player, other, _) = DoughFixture(6, false);
        var theirs = fixture.Zone(VCardRules.ActiveSpot(other)).Single();
        fixture.Engine.Runtime.MoveCard(theirs, ZoneId.Of(ZoneKind.Graveyard, other));
        var hand = fixture.Hand(player).Count;
        Assert.True(fixture.Play(player, Monarch9).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(hand - 1, fixture.Hand(player).Count);
        Assert.Equal(0, fixture.PowerLevel(fixture.Card(fixture.Zone(VCardRules.ActiveSpot(player)).Single())));

        var (plain, me, _, _) = DoughFixture(6, false, world: false);
        hand = plain.Hand(me).Count;
        Assert.True(plain.Play(me, Monarch9).Accepted);
        VCardQuestions.AnswerAll(plain.Engine);
        Assert.Equal(hand, plain.Hand(me).Count); // played one, drew one
    }

    /// <summary>The question survives a snapshot and restore, and the stock bot answers it.</summary>
    [Fact]
    public void SweetDoughmainsQuestionSurvivesASnapshotAndTheBotAnswersIt()
    {
        var (fixture, player, _, _) = DoughFixture(6, false);
        fixture.Place(player, FillerOf(fixture, player), VCardRules.BackstageSlot(player, 0));
        Assert.True(fixture.Play(player, Monarch9).Accepted);
        var question = fixture.Question();
        Assert.True(IsDoughQuestion(question), question.Prompt);
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        var restored = fixture.Question();
        Assert.Equal(question.Id, restored.Id);
        Assert.Equal(question.Options.Select(option => option.Id), restored.Options.Select(option => option.Id));
        var answer = new VCardBot(seed: 7).DecideDecision(fixture.Engine.ViewFor(restored.Player), restored.Id);
        Assert.NotNull(answer);
        Assert.True(fixture.Engine.SubmitAnswer(answer!).Accepted);
        Assert.Empty(fixture.State.PendingDecisions);
    }

    // ------------------------------------------------------------------------------------------ Chat

    private const string Chat = "vcard:fp-157";        // Mascot Passive (Chaos, Paired with Chibidoki): When this Mascot changes which VT it is Paired with, +1 PL to a VT you control.
    private const string Buffpup = "vcard:dc-129";     // Vt Snap: If your Mascot is Paired with your Active VT, +1 PL to this VT. This VT Corrupts your Mascot.
    private const string Apricot = "vcard:fp-162";     // Vt Snap: Reveal the top 2 cards of your Opp's deck. ... A VT you control Corrupts your Mascot.

    private static bool IsChatQuestion(DecisionRequest question) => question.Prompt.StartsWith("Chat:", StringComparison.Ordinal);

    /// <summary>The player in their Main Phase: an Active VT (Chibidoki, Chat's Pairing, or a filler), Chat as Active Mascot unless it is in hand.</summary>
    private static (VCardEffectFixture Fixture, PlayerId Player) ChatFixture(bool opponentPlays, bool paired, string[] hand, bool chatInHand = false)
    {
        List<string> cards = [.. hand, Chat, Chibidoki, Buffpup];
        var fixture = opponentPlays ? new VCardEffectFixture([], cards, seed: 8) : new VCardEffectFixture(cards, [], seed: 8);
        var player = opponentPlays ? fixture.Opponent : fixture.Me;
        var other = opponentPlays ? fixture.Me : fixture.Opponent;
        fixture.Place(player, paired ? Chibidoki : FillerOf(fixture, player), VCardRules.ActiveSpot(player));
        fixture.Place(other, FillerOf(fixture, other), VCardRules.ActiveSpot(other));
        if (!chatInHand)
            fixture.Place(player, Chat, VCardRules.MascotSpot(player));
        fixture.ToMain(player);
        return (fixture, player);
    }

    /// <summary>Answers every question with the stock bot; returns the prompts asked, in order. <paramref name="pick"/> may answer one itself.</summary>
    private static List<DecisionRequest> AnswerWithBot(VCardEffectFixture fixture, Func<DecisionRequest, string?>? pick = null)
    {
        var asked = new List<DecisionRequest>();
        for (var guard = 0; guard < 40 && fixture.State.PendingDecisions.Count > 0; guard++)
        {
            var question = fixture.State.PendingDecisions[0];
            asked.Add(question);
            var answer = pick?.Invoke(question) is { } option
                ? new DecisionAnswer(question.Id, [option])
                : new VCardBot(seed: 3).DecideDecision(fixture.Engine.ViewFor(question.Player), question.Id)!;
            Assert.True(fixture.Engine.SubmitAnswer(answer).Accepted);
        }

        Assert.Empty(fixture.State.PendingDecisions);
        return asked;
    }

    /// <summary>Plays Evil Buffpup (a Lock VT) onto Backstage Spot 1 and Locks it: it Corrupts the Mascot. Returns it and the questions its Lock asked.</summary>
    private static (CardInstance Buffpup, List<DecisionRequest> Asked) CorruptWithBuffpup(VCardEffectFixture fixture, PlayerId player)
    {
        Assert.True(fixture.Play(player, Buffpup).Accepted);
        AnswerWithBot(fixture);
        var buffpup = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(player, 0)).Single());
        var result = fixture.Engine.Submit(new ActivateAbilityAction { Card = buffpup.Id, AbilityId = VCardRules.LockAbilityId, Player = player });
        Assert.True(result.Accepted, result.Error);
        return (fixture.Card(buffpup.Id), AnswerWithBot(fixture));
    }

    private static int PlTotal(VCardEffectFixture fixture, PlayerId player) =>
        new[] { VCardRules.ActiveSpot(player) }.Concat(Enumerable.Range(0, VCardRules.BackstageSlots).Select(slot => VCardRules.BackstageSlot(player, slot)))
            .SelectMany(zone => fixture.Zone(zone)).Sum(id => fixture.PowerLevel(fixture.Card(id)));

    /// <summary>
    /// A Corrupt token moves Chat's Pairing to a VT it was not Paired with - from its own VT, or from none - and Chat gives +1 PL to a
    /// VT its controller chooses (asked, with two VTs). From either seat.
    /// </summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void ChatTriggersWhenACorruptTokenMovesItsPairingToAnotherVt(bool opponentPlays, bool paired)
    {
        var (fixture, player) = ChatFixture(opponentPlays, paired, []);
        Assert.True(fixture.Play(player, Buffpup).Accepted);
        AnswerWithBot(fixture);
        var buffpup = fixture.Card(fixture.Zone(VCardRules.BackstageSlot(player, 0)).Single());
        var before = PlTotal(fixture, player);
        var result = fixture.Engine.Submit(new ActivateAbilityAction { Card = buffpup.Id, AbilityId = VCardRules.LockAbilityId, Player = player });
        Assert.True(result.Accepted, result.Error);
        var chat = Assert.Single(AnswerWithBot(fixture), IsChatQuestion);
        Assert.Equal(1, fixture.Card(buffpup.Id).CounterTotal(VCardTokens.Corrupt));
        Assert.Equal(player, chat.Player);
        Assert.Equal(before + 1 + (paired ? 1 : 0), PlTotal(fixture, player)); // Chat's +1, and Buffpup's own +1 while its Active VT is Paired
    }

    /// <summary>Corrupting the VT Chat is already Paired with changes nothing (8.1: that VT gets +1 PL instead); no Chat question.</summary>
    [Fact]
    public void ChatDoesNotTriggerWhenTheCorruptedVtIsTheOneItIsPairedWith()
    {
        var (fixture, player) = ChatFixture(false, true, [Apricot]);
        var chibidoki = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(player)).Single());
        Assert.True(fixture.Play(player, Apricot).Accepted);
        var asked = AnswerWithBot(fixture, question => question.Prompt.Contains("Corrupts", StringComparison.Ordinal)
            && question.Options.Any(option => option.Id == VCardEffectFixture.Option(chibidoki)) ? VCardEffectFixture.Option(chibidoki) : null);
        Assert.Contains(asked, question => question.Prompt.Contains("Corrupts", StringComparison.Ordinal));
        Assert.Equal(1, fixture.Card(chibidoki.Id).CounterTotal(VCardTokens.Corrupt));
        Assert.DoesNotContain(asked, IsChatQuestion);
    }

    /// <summary>From one Corrupted VT to another: Apricot's Corrupt on a different VT moves the token, Chat triggers.</summary>
    [Fact]
    public void ChatTriggersWhenTheCorruptTokenMovesFromOneVtToAnother()
    {
        var (fixture, player) = ChatFixture(false, false, [Apricot]);
        var active = fixture.Card(fixture.Zone(VCardRules.ActiveSpot(player)).Single());
        Assert.Contains(CorruptWithBuffpup(fixture, player).Asked, IsChatQuestion);
        Assert.True(fixture.Play(player, Apricot).Accepted);
        var asked = AnswerWithBot(fixture, question => question.Prompt.Contains("Corrupts", StringComparison.Ordinal)
            ? VCardEffectFixture.Option(active) : null);
        Assert.Equal(1, fixture.Card(active.Id).CounterTotal(VCardTokens.Corrupt));
        Assert.Contains(asked, IsChatQuestion);
    }

    /// <summary>
    /// The Corrupted VT leaves: the Pairing goes back to Chibidoki, which is there - Chat triggers; with no matching VT the Pairing
    /// ends with no VT left - it does not.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ChatTriggersWhenTheTokenGoesAndItsOwnVtIsThereButNotWhenNoVtIsLeft(bool paired, bool triggers)
    {
        var (fixture, player) = ChatFixture(false, paired, []);
        fixture.Place(player, Water, VCardRules.BackstageSlot(player, 1)); // a second VT: Chat's "+1 PL to a VT you control" asks
        var buffpup = CorruptWithBuffpup(fixture, player).Buffpup.Id;
        fixture.Engine.Runtime.MoveCard(buffpup, ZoneId.Of(ZoneKind.Graveyard, player)); // the Corrupted VT is discarded
        var result = fixture.Engine.Submit(new PassPriorityAction { Player = player });
        Assert.True(result.Accepted, result.Error);
        Assert.Equal(triggers, fixture.State.PendingDecisions.Any(IsChatQuestion));
    }

    /// <summary>Playing Chat while a VT is Corrupted, and playing a matching VT, are no change of Pairing.</summary>
    [Fact]
    public void PlayingChatOrAMatchingVtDoesNotTriggerChat()
    {
        var (fixture, player) = ChatFixture(false, false, [], chatInHand: true);
        fixture.Place(player, Buffpup, VCardRules.BackstageSlot(player, 0)).Counters.Add(new Counter(VCardTokens.Corrupt, 1));
        Assert.True(fixture.Play(player, Chat).Accepted);
        Assert.DoesNotContain(AnswerWithBot(fixture), IsChatQuestion);

        var (second, me) = ChatFixture(false, false, []);
        Assert.True(second.Play(me, Chibidoki).Accepted);
        Assert.DoesNotContain(AnswerWithBot(second), IsChatQuestion);
    }

    /// <summary>Chat's question survives a snapshot and restore; the bot answers it.</summary>
    [Fact]
    public void ChatsQuestionSurvivesASnapshot()
    {
        var (fixture, player) = ChatFixture(false, true, []);
        Assert.True(fixture.Play(player, Buffpup).Accepted);
        AnswerWithBot(fixture);
        var played = fixture.Zone(VCardRules.BackstageSlot(player, 0)).Single();
        Assert.True(fixture.Engine.Submit(new ActivateAbilityAction { Card = played, AbilityId = VCardRules.LockAbilityId, Player = player }).Accepted);
        for (var guard = 0; guard < 20 && fixture.State.PendingDecisions.FirstOrDefault() is { } question && !IsChatQuestion(question); guard++)
            Assert.True(fixture.Engine.SubmitAnswer(new VCardBot(seed: 3).DecideDecision(fixture.Engine.ViewFor(question.Player), question.Id)!).Accepted);
        var chat = fixture.Question();
        Assert.True(IsChatQuestion(chat), chat.Prompt);
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        Assert.Equal(chat.Id, fixture.Question().Id);
        AnswerWithBot(fixture);
    }

    // ------------------------------------------------------------------------------------------ Doki's True Form

    private const string Doki = "vcard:rs-031";      // Vt Lock: Feed a VT. When this Food is discarded, +1 PL to a VT or draw 1 card.
    private const string FoodEater = "vcard:aw-128"; // Mascot Lock: Remove all Food from a VT. +1 PL to that VT for every two Food removed.

    private static bool IsDokiQuestion(DecisionRequest question) => question.Prompt.StartsWith("Doki's True Form:", StringComparison.Ordinal);

    private static ActionResult LockCard(VCardEffectFixture fixture, CardInstance card, PlayerId player) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = player });

    /// <summary>The player in their Main Phase: an Active filler VT, Doki's True Form (copies) on Backstage, fillers in hand to make actions with.</summary>
    private static (VCardEffectFixture Fixture, PlayerId Player, CardInstance Active, List<CardInstance> Dokis) DokiFixture(bool opponentPlays, int dokis = 1, bool mascot = false)
    {
        List<string> cards = [.. Enumerable.Repeat(Doki, dokis), FoodEater];
        var fixture = opponentPlays ? new VCardEffectFixture([], cards, seed: 9) : new VCardEffectFixture(cards, [], seed: 9);
        var player = opponentPlays ? fixture.Opponent : fixture.Me;
        var other = opponentPlays ? fixture.Me : fixture.Opponent;
        var active = fixture.Place(player, FillerOf(fixture, player), VCardRules.ActiveSpot(player));
        var placed = Enumerable.Range(0, dokis).Select(slot => fixture.Place(player, Doki, VCardRules.BackstageSlot(player, slot))).ToList();
        fixture.Place(other, FillerOf(fixture, other), VCardRules.ActiveSpot(other));
        if (mascot)
            fixture.Place(player, FoodEater, VCardRules.MascotSpot(player));
        fixture.ToMain(player);
        return (fixture, player, active, placed);
    }

    /// <summary>Plays a filler VT from hand: an action after which the rules compare what changed.</summary>
    private static void PlayFiller(VCardEffectFixture fixture, PlayerId player)
    {
        var filler = fixture.Hand(player).First(id => fixture.State.Cards.GetDefinition(id).Id == FillerOf(fixture, player));
        var result = fixture.Engine.Submit(new PlayCardAction { Card = filler, Player = player });
        Assert.True(result.Accepted, result.Error);
    }

    private static string? Choose(DecisionRequest question, string word) =>
        IsDokiChoice(question) ? question.Options.First(option => option.Label.Contains(word, StringComparison.OrdinalIgnoreCase)).Id : null;

    /// <summary>Doki's question between its two effects (the "+1 PL to a VT" effect then asks for its VT in a second question).</summary>
    private static bool IsDokiChoice(DecisionRequest question) =>
        IsDokiQuestion(question) && question.Options.Any(option => option.Label.Contains("draw", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Locking Doki's True Form Feeds a VT (not itself); when that Food is discarded - here with its VT - its controller chooses
    /// between +1 PL to a VT and drawing 1 card. Either choice, from either seat.
    /// </summary>
    [Theory]
    [InlineData(false, "draw")]
    [InlineData(false, "PL")]
    [InlineData(true, "draw")]
    public void DokisFoodDiscardedWithItsVtGivesItsControllerTheChoice(bool opponentPlays, string pick)
    {
        var (fixture, player, active, dokis) = DokiFixture(opponentPlays);
        Assert.True(LockCard(fixture, dokis[0], player).Accepted);
        AnswerWithBot(fixture);
        Assert.Equal(1, fixture.Card(active.Id).CounterTotal(VCardTokens.Food));
        Assert.Equal(0, fixture.Card(dokis[0].Id).CounterTotal(VCardTokens.Food));

        fixture.Engine.Runtime.MoveCard(active.Id, ZoneId.Of(ZoneKind.Graveyard, player)); // the fed VT is discarded, its Food with it
        var (hand, pl) = (fixture.Hand(player).Count, fixture.PowerLevel(fixture.Card(dokis[0].Id)));
        PlayFiller(fixture, player);
        var asked = AnswerWithBot(fixture, question => IsDokiQuestion(question) ? Choose(question, pick) : null);
        var doki = Assert.Single(asked, IsDokiChoice);
        Assert.Equal(player, doki.Player);
        if (pick == "draw")
            Assert.Equal(hand - 1 + 1, fixture.Hand(player).Count);
        else
            Assert.Equal(hand - 1, fixture.Hand(player).Count);
    }

    /// <summary>Food spent by an effect ("Remove all Food from a VT") is discarded too; ordinary Food on the same VT goes first.</summary>
    [Fact]
    public void DokisFoodSpentByAnEffectTriggersAndOrdinaryFoodGoesFirst()
    {
        var (fixture, player, active, dokis) = DokiFixture(false, mascot: true);
        Assert.True(LockCard(fixture, dokis[0], player).Accepted);
        AnswerWithBot(fixture);
        var fed = fixture.Card(active.Id);
        fed.Counters.First(counter => counter.Type == VCardTokens.Food).Add(1); // one ordinary Food beside the marked one
        fed.Counters.First(counter => counter.Type == VCardTokens.Food).Add(-1); // one Food goes: the ordinary one
        PlayFiller(fixture, player);
        Assert.DoesNotContain(AnswerWithBot(fixture), IsDokiQuestion);
        Assert.Equal(1, fed.CounterTotal(VCardTokens.Food));

        var mascot = fixture.Card(fixture.Zone(VCardRules.MascotSpot(player)).Single());
        Assert.True(LockCard(fixture, mascot, player).Accepted); // Remove all Food from a VT
        var asked = AnswerWithBot(fixture);
        Assert.Equal(0, fixture.Card(active.Id).CounterTotal(VCardTokens.Food));
        Assert.Single(asked, IsDokiChoice);
    }

    /// <summary>Once per such Food: two Dokis feed the same VT, its two Food go with it - two questions. Doki itself may have left the board.</summary>
    [Fact]
    public void DokiTriggersOncePerMarkedFoodAlsoAfterItLeftTheBoard()
    {
        var (fixture, player, active, dokis) = DokiFixture(false, dokis: 2);
        Assert.True(LockCard(fixture, dokis[0], player).Accepted);
        AnswerWithBot(fixture);
        Assert.True(LockCard(fixture, dokis[1], player).Accepted);
        AnswerWithBot(fixture);
        Assert.Equal(2, fixture.Card(active.Id).CounterTotal(VCardTokens.Food));
        fixture.Engine.Runtime.MoveCard(dokis[0].Id, ZoneId.Of(ZoneKind.Graveyard, player));
        fixture.Engine.Runtime.MoveCard(active.Id, ZoneId.Of(ZoneKind.Graveyard, player));
        PlayFiller(fixture, player);
        Assert.Equal(2, AnswerWithBot(fixture).Count(IsDokiChoice));
    }

    /// <summary>Food is discarded at the end of the After Combat Phase (8.1 Feed): the Food of Doki triggers then, whoever won.</summary>
    [Fact]
    public void DokisFoodDiscardedAtTheEndOfTheAfterCombatPhaseTriggers()
    {
        var (fixture, player, _, dokis) = DokiFixture(false);
        Assert.True(LockCard(fixture, dokis[0], player).Accepted);
        AnswerWithBot(fixture);
        var seen = false;
        for (var guard = 0; guard < 300 && !seen && fixture.Engine.Outcome is null; guard++)
        {
            if (fixture.State.PendingDecisions.FirstOrDefault() is { } question)
            {
                seen = IsDokiQuestion(question);
                if (!seen)
                    Assert.True(fixture.Engine.SubmitAnswer(new VCardBot(seed: 3).DecideDecision(fixture.Engine.ViewFor(question.Player), question.Id)!).Accepted);
                continue;
            }

            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
        }

        Assert.True(seen, "Doki's question never came after combat.");
        Assert.Equal(player, fixture.Question().Player);
    }

    /// <summary>The question survives a snapshot and restore, and the bot answers it; the marks survive a snapshot too.</summary>
    [Fact]
    public void DokisMarkAndQuestionSurviveASnapshot()
    {
        var (fixture, player, active, dokis) = DokiFixture(false);
        Assert.True(LockCard(fixture, dokis[0], player).Accepted);
        AnswerWithBot(fixture);
        var snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
        fixture.Engine.Runtime.MoveCard(active.Id, ZoneId.Of(ZoneKind.Graveyard, player));
        PlayFiller(fixture, player);
        var question = fixture.Question();
        Assert.True(IsDokiQuestion(question), question.Prompt);
        snapshot = MatchSnapshotter.Capture(fixture.Engine);
        Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out error), error);
        Assert.Equal(question.Id, fixture.Question().Id);
        AnswerWithBot(fixture);
    }

    // ------------------------------------------------------------------------------------------ Tie total (7.3.1.3)

    private const string HappinessChan = "vcard:rs-182"; // Support Ally: +1 PL. Lock: If Cyanide-Chan is attached to this VT, draw 1 card.

    /// <summary>
    /// 7.3.1.3: Backstage VTs that join a tie count their Power Level "in the same way" as the Active one, so an Ally's +1 PL on a
    /// Backstage VT is part of the tie's total: equal Active VTs, equal Backstage VTs, the Ally breaks the tie and its player scores.
    /// </summary>
    [Fact]
    public void AnAllysPlOnABackstageVtCountsInTheTiesBackstageTotal()
    {
        var fixture = new VCardEffectFixture([HappinessChan], [Water, Water, Water, Water], seed: 12);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var mine = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Water, VCardRules.ActiveSpot(fixture.Opponent));
        var theirs = fixture.Place(fixture.Opponent, Water, VCardRules.BackstageSlot(fixture.Opponent, 0));
        var attached = ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, 1); // Backstage Spot 1's attachments (4.1.3.5a)
        if (!fixture.State.TryGetZone(attached, out _))
            fixture.State.RegisterZone(attached);
        var ally = fixture.Place(fixture.Me, HappinessChan, attached);
        ally.AttachedTo = mine.Id;

        Assert.Equal(9, fixture.Rules.GetCardStatsForView(fixture.State, fixture.Card(mine.Id))!.Value.Power);
        Assert.Equal(8, fixture.Rules.GetCardStatsForView(fixture.State, fixture.Card(theirs.Id))!.Value.Power);
        int Score(PlayerId player) => fixture.Rules.ScoreSystem.ScoreOf(fixture.State, player);
        fixture.PassUntil(() => Score(fixture.Me) + Score(fixture.Opponent) > 0, "a point from the first combat", max: 200);
        Assert.Equal(1, Score(fixture.Me));
        Assert.Equal(0, Score(fixture.Opponent));
    }
}
