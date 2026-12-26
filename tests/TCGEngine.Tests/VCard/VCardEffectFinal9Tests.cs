// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;
using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1226 (final9): Artist Alley (fp-241) and the whole of Swagger's Helmet (aw-250).
/// </summary>
public sealed class VCardEffectFinal9Tests
{
    // ------------------------------------------------------------------------------------------ the fingerprint

    /// <summary>
    /// Bot matches of the four starter decks (every ordered pair, three seeds, the Normal and the Hard bot): each ends, and with
    /// <c>VCARD_FINGERPRINT_FILE</c> set the event lines of each match are hashed into that file, one line per match, so that a
    /// run before and after a change can be compared line by line (the same seeds give the same lines when nothing changed).
    /// </summary>
    [Fact]
    public void StarterDeckBotMatchesEndAndCanBeFingerprinted()
    {
        var lines = new List<string>();
        foreach (var difficulty in new[] { BotDifficulty.Normal, BotDifficulty.Hard })
        {
            foreach (var first in VCardStarterDecks.Starters)
            {
                foreach (var second in VCardStarterDecks.Starters)
                {
                    for (var seed = 1UL; seed <= 3; seed++)
                    {
                        var (ended, log) = StarterMatch(first, second, seed, difficulty);
                        Assert.True(ended, $"{difficulty} {first} vs {second}, seed {seed} did not end");
                        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", log))));
                        lines.Add($"{difficulty} {first} {second} {seed} {log.Count} {hash}");
                    }
                }
            }
        }

        Assert.Equal(96, lines.Count);
        if (Environment.GetEnvironmentVariable("VCARD_FINGERPRINT_FILE") is { Length: > 0 } file)
            File.WriteAllLines(file, lines);
    }

    private static (bool Ended, List<string> Log) StarterMatch(string first, string second, ulong seed, BotDifficulty difficulty)
    {
        var lists = VCardOffer.DeckLists();
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["a"] = lists[first], ["b"] = lists[second] };
        var config = new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "A", DeckListId = "a" },
                new PlayerConfig { DisplayName = "B", DeckListId = "b" },
            ],
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = VCardFormat.Standard.Name },
            RulesVersion = VCardRules.Version,
        };
        var engine = new MatchEngine(config, new VCardRules(VCardCatalog.Load(), decks), decks, seed: seed);
        var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(difficulty, seed: (int)seed + player.Id.Value));
        for (var actions = 0; actions < 5000 && engine.Outcome is null; actions++)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var answer = bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id);
                Assert.NotNull(answer);
                Assert.True(engine.SubmitAnswer(answer!).Accepted, request.Prompt);
                continue;
            }

            var seat = engine.State.PriorityPlayer;
            var view = engine.ViewFor(seat);
            var chosen = bots[seat].DecideAction(view) ?? view.LegalActions.FirstOrDefault(offer => offer.Action is PassPriorityAction)?.Action;
            Assert.NotNull(chosen);
            var result = engine.Submit(chosen!);
            Assert.True(result.Accepted, result.Error);
        }

        return (engine.Outcome is not null, engine.State.EventLines.ToList());
    }

    // ------------------------------------------------------------------------------------------ Artist Alley

    private const string Water = VCardEffectFixture.WaterFiller;
    private const string Fire = VCardEffectFixture.FireFiller;
    private const string Alley = "vcard:fp-241";       // World: The first time each turn a player discards a card from their hand or deck, ...
    private const string Helmet = "vcard:aw-250";      // Reinforcement: After your Opp. Crits, they must attempt that Crit again.
    private const string Wip = "vcard:fp-244";         // World: The first time a player fails a Crit on their turn, they may attempt it again ...
    private const string Cimp = "vcard:rs-160";        // Mascot Lock: Discard a card from your hand. Coin Pile.
    private const string Goro = "vcard:rs-133";        // Mascot Snap: Discard a card from your hand. Undertow 1. (here: the card discarded)
    private const string RageQuit = "vcard:fp-249";    // Boost: Discard the top card of your deck. Target a VT or Mascot your Opp. controls, ...
    private const string Bikini = "vcard:dc-005";      // Snap: Low Tide: For each VT you control with at least 1 attached Ally, Crit: +1 PL to that VT.
    private const string Droid = "vcard:fp-149";       // Mascot Passive: When you play an Ally, Coin Pile or Crit: Draw 1 card.
    private const string Ally = "vcard:rs-181";        // Support Ally
    private const string Shylily = "vcard:dc-165";     // Passive: At the end of your turn, you may Invoke(1): Havoc: ... they must Crit (before a search)
    private const string SinfulSearch = "vcard:dc-257"; // Boost: Search your deck for a VT ...

    private static ZoneId Pile(PlayerId player) => ZoneId.Of(ZoneKind.Graveyard, player);
    private static ZoneId Deck(PlayerId player) => ZoneId.Of(ZoneKind.Library, player);

    private static bool IsAlley(DecisionRequest question) => question.Prompt.StartsWith("Artist Alley: Crit to return", StringComparison.Ordinal);

    private static int Coins(IEnumerable<string> log) => log.Count(line =>
        line.EndsWith(": heads.", StringComparison.Ordinal) || line.EndsWith(": tails.", StringComparison.Ordinal));

    private static List<string> LogSince(VCardEffectFixture fixture, int lines) => fixture.State.EventLines.Skip(lines).ToList();

    /// <summary>Me: a Water body Active, Cimp on my Mascot Spot, Artist Alley the Active World, Goro in my hand; my Main Phase.</summary>
    private static (VCardEffectFixture Fixture, CardInstance Cimp, CardInstanceId Goro) CimpBoard(ulong seed, IReadOnlyList<string>? theirs = null,
        bool world = true)
    {
        var fixture = new VCardEffectFixture([Cimp, Goro, Alley, RageQuit], theirs ?? [], seed: seed);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        var cimp = fixture.Place(fixture.Me, Cimp, VCardRules.MascotSpot(fixture.Me));
        if (world)
            fixture.Place(fixture.Me, Alley, VCardRules.WorldSpot);
        fixture.ToMain(fixture.Me);
        return (fixture, cimp, fixture.InHand(fixture.Me, Goro));
    }

    private static ActionResult Lock(VCardEffectFixture fixture, CardInstance card, PlayerId player) =>
        fixture.Engine.Submit(new ActivateAbilityAction { Card = card.Id, AbilityId = VCardRules.LockAbilityId, Player = player });

    /// <summary>Locks Cimp and chooses Goro as the card to discard; the next question is Artist Alley's when the World asks.</summary>
    private static void DiscardGoro(VCardEffectFixture fixture, CardInstance cimp, CardInstanceId goro)
    {
        Assert.True(Lock(fixture, cimp, fixture.Me).Accepted);
        var choose = fixture.Question();
        Assert.Contains($"card:{goro.Value}", choose.Options.Select(option => option.Id));
        fixture.Answer($"card:{goro.Value}");
    }

    [Fact]
    public void ArtistAlleyIsReadWhole()
    {
        var reading = new VCardRules(VCardCatalog.Load()).ReadingOf(Alley);
        Assert.True(reading.Supported, reading.Reason + " " + reading.Sentence);
    }

    [Fact]
    public void AHandDiscardIsAskedFirstAndASuccessfulCritReturnsTheCardToTheDeckUnseen()
    {
        var outcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 40 && outcomes.Count < 2; seed++)
        {
            var (fixture, cimp, goro) = CimpBoard(seed);
            var (pile, deck, hand) = (fixture.Zone(Pile(fixture.Me)).Count, fixture.Zone(Deck(fixture.Me)).Count, fixture.Hand(fixture.Me).Count);
            var coins = fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins];
            var lines = fixture.State.EventLines.Count;
            DiscardGoro(fixture, cimp, goro);

            var question = fixture.Question();
            Assert.True(IsAlley(question), question.Prompt);
            Assert.Equal(fixture.Me, question.Player);
            Assert.Contains("Goro", question.Prompt, StringComparison.Ordinal);
            Assert.Empty(fixture.Engine.ViewFor(fixture.Opponent).PendingDecisions); // the opponent is not shown the question
            Assert.Equal(ZoneKind.Hand, fixture.Card(goro).Zone.Kind); // not discarded yet
            Assert.Equal(pile, fixture.Zone(Pile(fixture.Me)).Count);
            fixture.Answer("yes");
            VCardQuestions.AnswerAll(fixture.Engine);

            var log = LogSince(fixture, lines);
            Assert.Equal(1, Coins(log));
            var success = log.Any(line => line.Contains("Crit: success.", StringComparison.Ordinal));
            Assert.Equal(hand - 1, fixture.Hand(fixture.Me).Count); // gone from the hand either way
            Assert.Equal(coins + 1, fixture.State.Player(fixture.Me).Resources[VCardTokens.Coins]); // the rest of the effect runs either way
            if (success)
            {
                Assert.Equal(ZoneKind.Library, fixture.Card(goro).Zone.Kind);
                Assert.Equal(deck + 1, fixture.Zone(Deck(fixture.Me)).Count);
                Assert.Equal(pile, fixture.Zone(Pile(fixture.Me)).Count);
                Assert.Contains(log, line => line.Contains("Me returns the card to their deck instead of discarding it.", StringComparison.Ordinal));
                Assert.DoesNotContain(fixture.Engine.ViewFor(fixture.Opponent).Log, line => line.Contains("Goro", StringComparison.Ordinal)); // never named to the opponent
            }
            else
            {
                Assert.Equal(ZoneKind.Graveyard, fixture.Card(goro).Zone.Kind);
                Assert.Equal(pile + 1, fixture.Zone(Pile(fixture.Me)).Count);
            }

            outcomes.Add(success);
        }

        Assert.Equal(2, outcomes.Count);
    }

    [Fact]
    public void NoIsADiscardAsAlwaysAndTheSecondDiscardOfTheTurnIsNotAsked()
    {
        var (fixture, cimp, goro) = CimpBoard(3);
        var lines = fixture.State.EventLines.Count;
        DiscardGoro(fixture, cimp, goro);
        Assert.True(IsAlley(fixture.Question()));
        fixture.Answer("no");
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(goro).Zone.Kind);
        Assert.Equal(0, Coins(LogSince(fixture, lines)));

        // Rage Quit discards the top card of my deck: my second discard this turn, not asked.
        var top = fixture.Zone(Deck(fixture.Me))[0];
        Assert.True(fixture.Play(fixture.Me, RageQuit).Accepted);
        Assert.DoesNotContain(fixture.State.PendingDecisions, IsAlley);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(top).Zone.Kind);
    }

    /// <summary>"The first time each turn" looks at the whole turn: a discard made before the World came was the first.</summary>
    [Fact]
    public void ADiscardBeforeTheWorldCameWasTheFirstOfTheTurn()
    {
        var (fixture, cimp, goro) = CimpBoard(5, world: false);
        Assert.True(fixture.Play(fixture.Me, RageQuit).Accepted); // the top card of my deck goes, no World yet
        VCardQuestions.AnswerAll(fixture.Engine);
        fixture.Place(fixture.Me, Alley, VCardRules.WorldSpot);
        DiscardGoro(fixture, cimp, goro);
        Assert.Empty(fixture.State.PendingDecisions);
        Assert.Equal(ZoneKind.Graveyard, fixture.Card(goro).Zone.Kind);
    }

    /// <summary>A discard from the deck: the top card is asked about; returned, it stays in the deck (shuffled), only the Boost is in the pile.</summary>
    [Fact]
    public void ADeckDiscardIsAskedAboutTheTopCardAndASuccessKeepsItInTheDeck()
    {
        var outcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 40 && outcomes.Count < 2; seed++)
        {
            var (fixture, _, _) = CimpBoard(seed);
            var top = fixture.Zone(Deck(fixture.Me))[0];
            var (pile, deck) = (fixture.Zone(Pile(fixture.Me)).Count, fixture.Zone(Deck(fixture.Me)).Count);
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Me, RageQuit).Accepted);
            var question = fixture.State.PendingDecisions.First(IsAlley);
            Assert.Contains("from your deck", question.Prompt, StringComparison.Ordinal);
            Assert.Equal(ZoneKind.Library, fixture.Card(top).Zone.Kind);
            fixture.Answer("yes");
            VCardQuestions.AnswerAll(fixture.Engine);
            var success = LogSince(fixture, lines).Any(line => line.Contains("Crit: success.", StringComparison.Ordinal));
            if (success)
            {
                Assert.Equal(ZoneKind.Library, fixture.Card(top).Zone.Kind);
                Assert.Equal(deck, fixture.Zone(Deck(fixture.Me)).Count);
                Assert.Equal(pile + 1, fixture.Zone(Pile(fixture.Me)).Count); // Rage Quit itself
            }
            else
            {
                Assert.Equal(ZoneKind.Graveyard, fixture.Card(top).Zone.Kind);
                Assert.Equal(pile + 2, fixture.Zone(Pile(fixture.Me)).Count);
            }

            outcomes.Add(success);
        }

        Assert.Equal(2, outcomes.Count);
    }

    /// <summary>Either player, on anybody's turn: the opponent's own discard on their turn asks the opponent.</summary>
    [Fact]
    public void TheOpponentIsAskedAboutTheirOwnDiscard()
    {
        var fixture = new VCardEffectFixture([Alley], [RageQuit], seed: 7);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.Place(fixture.Me, Alley, VCardRules.WorldSpot);
        fixture.ToMain(fixture.Opponent);
        Assert.True(fixture.Play(fixture.Opponent, RageQuit).Accepted);
        var question = fixture.State.PendingDecisions.First(IsAlley);
        Assert.Equal(fixture.Opponent, question.Player);
        Assert.Empty(fixture.Engine.ViewFor(fixture.Me).PendingDecisions);
        VCardQuestions.AnswerAll(fixture.Engine);
        Assert.Empty(fixture.State.PendingDecisions);
    }

    [Fact]
    public void TheQuestionSurvivesASnapshotAndBotsAnswerIt()
    {
        foreach (var difficulty in new[] { BotDifficulty.Casual, BotDifficulty.Normal, BotDifficulty.Hard, BotDifficulty.Ultra })
        {
            var (fixture, cimp, goro) = CimpBoard(9);
            DiscardGoro(fixture, cimp, goro);
            var question = fixture.Question();
            Assert.True(IsAlley(question), question.Prompt);
            var snapshot = MatchSnapshotter.Capture(fixture.Engine);
            Assert.True(MatchSnapshotter.TryRestore(fixture.Engine, snapshot, out var error), error);
            var restored = fixture.Question();
            Assert.Equal(question.Id, restored.Id);
            Assert.Equal(ZoneKind.Hand, fixture.Card(goro).Zone.Kind);

            var bot = new VCardBot(difficulty, seed: 3);
            var answer = Assert.IsAssignableFrom<DecisionAnswer>(bot.DecideDecision(fixture.Engine.ViewFor(fixture.Me), restored.Id));
            Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(restored.Id, answer.SelectedOptionIds.ToList())).Accepted);
            while (fixture.State.PendingDecisions.FirstOrDefault() is { } next)
            {
                var more = Assert.IsAssignableFrom<DecisionAnswer>(bot.DecideDecision(fixture.Engine.ViewFor(next.Player), next.Id));
                Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(next.Id, more.SelectedOptionIds.ToList())).Accepted);
            }

            Assert.NotEqual(ZoneKind.Hand, fixture.Card(goro).Zone.Kind);
            Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
        }
    }

    /// <summary>A real Crit: Swagger's Helmet answers Artist Alley's Crit, and the second flip is the one that counts.</summary>
    [Fact]
    public void SwaggersHelmetAnswersArtistAlleysCrit()
    {
        var (fixture, cimp, goro) = CimpBoard(11, theirs: [Helmet]);
        var lines = fixture.State.EventLines.Count;
        DiscardGoro(fixture, cimp, goro);
        fixture.Answer("yes");
        Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer); // the window after the Crit
        Assert.Equal(ZoneKind.Hand, fixture.Card(goro).Zone.Kind);    // nothing moved yet
        Respond(fixture, fixture.Opponent, Helmet);
        VCardQuestions.AnswerAll(fixture.Engine);
        var log = LogSince(fixture, lines);
        Assert.Contains(log, line => line.Contains("Me attempts the Crit again.", StringComparison.Ordinal));
        Assert.Equal(2, Coins(log));
        var last = log.Last(line => line.Contains("|Message=Crit: ", StringComparison.Ordinal));
        Assert.Equal(last.EndsWith("Crit: success.", StringComparison.Ordinal) ? ZoneKind.Library : ZoneKind.Graveyard, fixture.Card(goro).Zone.Kind);
    }

    // ------------------------------------------------------------------------------------------ Swagger's Helmet inside instructions

    /// <summary>The player plays the offered Reinforcement; every player who still holds priority passes, so it resolves.</summary>
    private static void Respond(VCardEffectFixture fixture, PlayerId player, string reinforcement)
    {
        Assert.Equal(player, fixture.State.PriorityPlayer);
        var offer = fixture.Rules.GetLegalActions(fixture.State, player)
            .First(offer => offer.Action is PlayCardAction play && fixture.State.Cards.GetDefinition(play.Card).Id == reinforcement);
        Assert.True(fixture.Engine.Submit(offer.Action).Accepted);
        for (var guard = 0; guard < 8 && fixture.State.PendingDecisions.Count == 0
                            && fixture.Rules.GetLegalActions(fixture.State, fixture.State.PriorityPlayer) is { Count: > 0 } offers
                            && offers.All(candidate => candidate.Action is PassPriorityAction or PlayCardAction)
                            && offers.Any(candidate => candidate.Label == "Pass"); guard++)
            Assert.True(fixture.Engine.Submit(new PassPriorityAction { Player = fixture.State.PriorityPlayer }).Accepted);
    }

    private static void AttachAlly(VCardEffectFixture fixture, CardInstance host, string ally = Ally)
    {
        var zone = ZoneId.OfSlot(ZoneKind.AttachedSupport, fixture.Me, host.Zone.Kind == ZoneKind.ActiveSpot ? 0 : host.Zone.Slot + 1);
        if (!fixture.State.TryGetZone(zone, out _))
            fixture.State.RegisterZone(zone);
        fixture.Place(fixture.Me, ally, zone).AttachedTo = host.Id;
    }

    /// <summary>"For each VT ..., Crit": the window opens after the first VTuber's coin; the Helmet flips that one again, the others once.</summary>
    [Fact]
    public void TheHelmetAnswersACritPerVt()
    {
        var fixture = new VCardEffectFixture([Bikini, Ally, Ally], [Helmet], seed: 4);
        var allied = new[]
        {
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me)),
            fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0)),
        };
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        foreach (var host in allied)
            AttachAlly(fixture, host);
        fixture.ToMain(fixture.Me); // Low Tide
        var lines = fixture.State.EventLines.Count;
        Assert.True(fixture.Play(fixture.Me, Bikini).Accepted);
        Assert.Equal(1, Coins(LogSince(fixture, lines)));
        Respond(fixture, fixture.Opponent, Helmet);
        VCardQuestions.AnswerAll(fixture.Engine);
        var log = LogSince(fixture, lines);
        Assert.Contains(log, line => line.Contains("Me attempts the Crit again.", StringComparison.Ordinal));
        Assert.Equal(3, Coins(log)); // two VTs, one second attempt
        var heads = log.Count(line => line.EndsWith(": heads.", StringComparison.Ordinal));
        var firstHeads = log.First(line => line.EndsWith(": heads.", StringComparison.Ordinal) || line.EndsWith(": tails.", StringComparison.Ordinal))
            .EndsWith(": heads.", StringComparison.Ordinal);
        Assert.Equal(heads - (firstHeads ? 1 : 0), allied.Sum(vt => fixture.PowerLevel(fixture.Card(vt.Id)))); // the first flip does not count
        Assert.Equal(fixture.Me, fixture.State.PriorityPlayer);
    }

    /// <summary>The Crit option of "Coin Pile or Crit".</summary>
    [Fact]
    public void TheHelmetAnswersTheCritOptionOfAChoice()
    {
        var fixture = new VCardEffectFixture([Droid, Ally], [Helmet], seed: 2);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        fixture.Place(fixture.Me, Droid, VCardRules.MascotSpot(fixture.Me));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var hand = fixture.Hand(fixture.Me).Count;
        var lines = fixture.State.EventLines.Count;
        Assert.True(fixture.Engine.Submit(new PlayCardAction { Card = fixture.InHand(fixture.Me, Ally), Player = fixture.Me }).Accepted);
        var choose = fixture.State.PendingDecisions.First(q => q.Prompt.Contains("Coin Pile or Crit", StringComparison.Ordinal));
        Assert.True(fixture.Engine.SubmitAnswer(new DecisionAnswer(choose.Id, ["crit"])).Accepted);
        Respond(fixture, fixture.Opponent, Helmet);
        VCardQuestions.AnswerAll(fixture.Engine);
        var log = LogSince(fixture, lines);
        Assert.Contains(log, line => line.Contains("Me attempts the Crit again.", StringComparison.Ordinal));
        Assert.Equal(2, Coins(log));
        var lastHeads = log.Last(line => line.EndsWith(": heads.", StringComparison.Ordinal) || line.EndsWith(": tails.", StringComparison.Ordinal))
            .EndsWith(": heads.", StringComparison.Ordinal);
        Assert.Equal(hand - 1 + (lastHeads ? 1 : 0), fixture.Hand(fixture.Me).Count); // the Ally left the hand; a success draws 1
    }

    /// <summary>The Crit a Havoc makes the searching player do before a search: the other player holds the Helmet.</summary>
    [Fact]
    public void TheHelmetAnswersTheCritBeforeASearch()
    {
        var seen = false;
        for (ulong seed = 1; seed <= 20 && !seen; seed++)
        {
            var fixture = new VCardEffectFixture([Helmet, Water, Water, Water, Water, Water, Water, Water, Water, Water, Shylily],
                [SinfulSearch, Fire, Fire, Fire, Fire, Fire, Fire, Fire, Fire, Fire], seed: seed);
            fixture.Place(fixture.Me, Shylily, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            fixture.State.Player(fixture.Me).Resources.Set(VCardTokens.Mana, 3);
            fixture.PassUntil(() => fixture.State.ActivePlayer == fixture.Opponent && fixture.State.Phase == VCardRules.PhaseMain, "the Opp's Main Phase");
            if (!fixture.Hand(fixture.Me).Any(id => fixture.State.Cards.GetDefinition(id).Id == Helmet))
                continue;
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Opponent, SinfulSearch).Accepted);
            if (Coins(LogSince(fixture, lines)) != 1 || fixture.State.PriorityPlayer != fixture.Me || fixture.State.PendingDecisions.Count > 0)
                continue; // no search Crit here (the Havoc was not taken)
            Respond(fixture, fixture.Me, Helmet);
            var log = LogSince(fixture, lines);
            Assert.True(log.Any(line => line.Contains("Them attempts the Crit again.", StringComparison.Ordinal)), string.Join("\n", log));
            Assert.True(log.Count(line => line.Contains("they must Crit: On fail", StringComparison.Ordinal)) == 2, string.Join("\n", log));
            VCardQuestions.AnswerAll(fixture.Engine);
            seen = true;
        }

        Assert.True(seen, "No seed reached the search Crit with the Helmet in hand.");
    }

    /// <summary>
    /// WIP and the Helmet on one failed Crit: WIP's retry comes first (the retried flip is that same Crit attempted again, so the Crit
    /// is finished only when the retry is settled), then the window after the Crit.
    /// </summary>
    [Fact]
    public void WipsRetryComesBeforeTheHelmetsWindow()
    {
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var fixture = new VCardEffectFixture([Bikini, Wip, Ally], [Helmet], seed: seed);
            var vt = fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Wip, VCardRules.WorldSpot);
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            AttachAlly(fixture, vt);
            fixture.ToMain(fixture.Me);
            Assert.True(fixture.Play(fixture.Me, Bikini).Accepted);
            if (fixture.State.PendingDecisions.FirstOrDefault() is not { } retry)
                continue; // the Crit succeeded: the window came at once
            Assert.StartsWith("WIP:", retry.Prompt, StringComparison.Ordinal);
            fixture.Answer("no");
            Assert.Empty(fixture.State.PendingDecisions);
            Assert.Equal(fixture.Opponent, fixture.State.PriorityPlayer); // now the window
            Respond(fixture, fixture.Opponent, Helmet);
            VCardQuestions.AnswerAll(fixture.Engine);
            Assert.Contains(fixture.State.EventLines, line => line.Contains("Me attempts the Crit again.", StringComparison.Ordinal));
            return;
        }

        Assert.Fail("No seed failed the first Crit.");
    }

    // ------------------------------------------------------------------------------------------ the soak

    private static int Unasked(VCardRules rules) =>
        typeof(VCardRules).GetProperty("UnaskedDiscards9", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.GetValue(rules) is int count ? count : 0;

    /// <summary>
    /// 64 finished bot matches (Normal and Hard) whose decks hold Artist Alley, Swagger's Helmet, WIP and cards that discard from the
    /// hand and the deck: no refused action or answer, every match ends, the World asked, and no discard went past its question.
    /// </summary>
    [Fact]
    public void BotMatchesWithArtistAlleyAndTheHelmetEnd()
    {
        var catalogue = VCardCatalog.Load();
        var (asked, helmets, matches) = (0, 0, 0);
        for (var seed = 1UL; seed <= 64; seed++)
        {
            var format = VCardFormat.Standard;
            var random = new Random((int)seed * 7919);
            var rules = new VCardRules(catalogue);
            List<string> DeckFor()
            {
                var deck = VCardEffectSoakTests.BuildDeck(rules, random, ["Divine", "Platinum"], format);
                var extra = new[] { Alley, Alley, Alley, Helmet, Helmet, Helmet, RageQuit, RageQuit, RageQuit, Cimp, Cimp, Wip };
                deck.RemoveAll(extra.Contains);
                for (var index = deck.Count - 1; index >= 0 && deck.Count + extra.Length > format.DeckSize; index--)
                {
                    if (catalogue.Require(deck[index]).Kind != VCardCardKind.Vt || deck.Count(id => id == deck[index]) > 1)
                        deck.RemoveAt(index);
                }

                var built = extra.Concat(deck).ToList();
                Assert.Null(VCardDeckValidator.Validate(format, built.Select(catalogue.Require).ToList()));
                return built;
            }

            var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["a"] = DeckFor(), ["b"] = DeckFor() };
            var config = new MatchConfig
            {
                Players = [new PlayerConfig { DisplayName = "A", DeckListId = "a" }, new PlayerConfig { DisplayName = "B", DeckListId = "b" }],
                Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = format.Name, [VCardRules.StackedLibraryKey] = "true" },
                RulesVersion = VCardRules.Version,
            };
            var matchRules = new VCardRules(catalogue, decks);
            var engine = new MatchEngine(config, matchRules, decks, seed: seed);
            var difficulty = seed % 2 == 0 ? BotDifficulty.Hard : BotDifficulty.Normal;
            var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(difficulty, seed: (int)seed + player.Id.Value));
            for (var actions = 0; actions < 5000 && engine.Outcome is null; actions++)
            {
                if (engine.State.PendingDecisions.Count > 0)
                {
                    var request = engine.State.PendingDecisions[0];
                    if (IsAlley(request))
                        asked++;
                    var answer = bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id);
                    Assert.NotNull(answer);
                    var answered = engine.SubmitAnswer(answer!);
                    Assert.True(answered.Accepted, $"seed {seed}: '{request.Prompt}': {answered.Error}");
                    continue;
                }

                var seat = engine.State.PriorityPlayer;
                var view = engine.ViewFor(seat);
                Assert.Null(VCardQuestions.OneSidedLogLine(view));
                var chosen = bots[seat].DecideAction(view) ?? view.LegalActions.FirstOrDefault(offer => offer.Action is PassPriorityAction)?.Action;
                Assert.True(chosen is not null, $"seed {seed}: {seat} holds priority with nothing to do, phase {engine.State.Phase}");
                if (chosen is PlayCardAction play && engine.State.Cards.TryGet(play.Card)?.DefinitionId == Helmet)
                    helmets++;
                var result = engine.Submit(chosen!);
                Assert.True(result.Accepted, $"seed {seed}: {result.Error}");
            }

            Assert.True(engine.Outcome is not null, $"seed {seed} did not end");
            Assert.Equal(0, Unasked(matchRules));
            matches++;
        }

        Assert.Equal(64, matches);
        Assert.True(asked > 0, "Artist Alley never asked.");
        Assert.True(helmets > 0, "No Helmet was played.");
    }

    // ------------------------------------------------------------------------------------------ the audit (item 3)

    private const string BatsardCat = "vcard:dc-104";  // Mascot: The first time you Crit successfully each turn, +1 PL to a Backstage VT you control.
    private const string PlusOneAlly = "vcard:aw-245"; // Ally: +1 PL. Lock: ...

    private const string Alluux = "vcard:dc-021"; // Target all VT's you control. For each VT you targeted this way, you may Crit: ...

    /// <summary>
    /// A Crit per VT inside an instruction is a Crit: its success is a "Crit successfully" (Batsard Cat). Before the audit the coins of
    /// a Crit inside an instruction (per VT, the Crit option of a choice) raised no success and ignored "fail their next Crit" (Cutie Pie);
    /// a line's own Crit gate (Bikini) always did.
    /// </summary>
    [Fact]
    public void ASuccessfulCritPerVtIsSeenByBatsardCat()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var fixture = new VCardEffectFixture([Alluux, BatsardCat], [], seed: seed);
            fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
            fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 1));
            fixture.Place(fixture.Me, BatsardCat, VCardRules.MascotSpot(fixture.Me));
            fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
            fixture.ToMain(fixture.Me);
            var lines = fixture.State.EventLines.Count;
            Assert.True(fixture.Play(fixture.Me, Alluux).Accepted);
            while (fixture.State.PendingDecisions.FirstOrDefault() is { } question)
                fixture.Answer(question.Options.Any(option => option.Id == "yes") ? "yes" : question.Options[0].Id);
            var log = LogSince(fixture, lines);
            Assert.True(Coins(log) >= 2, string.Join("\n", log)); // a Crit per VT
            if (!log.Any(line => line.EndsWith(": heads.", StringComparison.Ordinal)))
                continue;
            var counters = Enumerable.Range(0, 4).Select(slot => VCardRules.BackstageSlot(fixture.Me, slot)).Append(VCardRules.ActiveSpot(fixture.Me))
                .SelectMany(fixture.Zone).Sum(id => fixture.PowerLevel(fixture.Card(id)));
            Assert.Equal(1, counters); // Batsard Cat's +1 to a Backstage VT, once (Feed is Food, not a PL counter)
            return;
        }

        Assert.Fail("No seed flipped heads.");
    }

    /// <summary>
    /// The audit's check of the one rules gap the checkpoint still names: an Ally's printed bonus on a Backstage VTuber counts in the
    /// Power Level a tie adds (7.3.1.3, "in the same way" as the Active one) - it already did (StaticBonus is summed whole).
    /// </summary>
    [Fact]
    public void AnAllysBonusOnABackstageVtCountsInItsTiePowerLevel()
    {
        var fixture = new VCardEffectFixture([PlusOneAlly], []);
        fixture.Place(fixture.Me, Water, VCardRules.ActiveSpot(fixture.Me));
        var back = fixture.Place(fixture.Me, Water, VCardRules.BackstageSlot(fixture.Me, 0));
        fixture.Place(fixture.Opponent, Fire, VCardRules.ActiveSpot(fixture.Opponent));
        fixture.ToMain(fixture.Me);
        var before = fixture.Rules.GetCardStatsForView(fixture.State, fixture.Card(back.Id))!.Value.Power;
        AttachAlly(fixture, back, PlusOneAlly);
        Assert.Equal(before + 1, fixture.Rules.GetCardStatsForView(fixture.State, fixture.Card(back.Id))!.Value.Power);
    }
}
