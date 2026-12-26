// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Engineer V1 (round r1223): every card V1 admitted is played from a hand at least once in a bot-vs-bot match that ends, with no
/// action or answer refused. Each card gets decks of its Element (built like <see cref="VCardEffectSoakTests"/>) holding its
/// copies, over seeds until such a match is found.
/// </summary>
public sealed class VCardEffectTriggers5SoakTests
{
    // The printed catalogue (fp-078 and rs-010 are idle only in the effect fixture's copy): the soak plays the real cards.
    private static readonly VCardCatalog Catalogue = VCardCatalog.Load();
    private const int ActionCap = 5000;
    private const int MaxSeeds = 40;
    private static readonly string[] Elements = ["Fire", "Water", "Grass", "Platinum", "Electric", "Divine", "Chaos"];

    /// <summary>The cards V1 admitted (281 to 329, then 389 to 435; no card admitted before was lost).</summary>
    internal static readonly string[] Admitted =
    [
        "vcard:aw-061", "vcard:aw-121", "vcard:aw-173", "vcard:aw-196", "vcard:aw-220", "vcard:aw-227", "vcard:dc-069", "vcard:dc-097", "vcard:dc-104", "vcard:dc-105", "vcard:dc-140", "vcard:dc-173",
        "vcard:dc-181", "vcard:dc-212", "vcard:dc-216", "vcard:dc-233", "vcard:dc-241", "vcard:dc-242", "vcard:dc-243", "vcard:dc-244", "vcard:dc-249", "vcard:dc-251", "vcard:fp-005", "vcard:fp-006", "vcard:fp-021",
        "vcard:fp-030", "vcard:fp-050", "vcard:fp-057", "vcard:fp-069", "vcard:fp-070", "vcard:fp-077", "vcard:fp-085", "vcard:fp-165", "vcard:fp-174",
        "vcard:fp-182", "vcard:fp-193", "vcard:fp-217", "vcard:fp-222", "vcard:fp-232", "vcard:fp-234", "vcard:fp-235", "vcard:fp-236", "vcard:fp-239", "vcard:fp-243", "vcard:rs-076", "vcard:rs-131",
        "vcard:rs-146", "vcard:rs-186",
        // Round 3 (from 389, round3-start):
        "vcard:aw-140", "vcard:aw-152", "vcard:aw-214", "vcard:aw-215", "vcard:aw-222", "vcard:aw-223", "vcard:aw-240", "vcard:dc-040", "vcard:dc-057", "vcard:dc-117",
        "vcard:dc-121", "vcard:dc-153", "vcard:dc-160", "vcard:dc-200", "vcard:dc-220", "vcard:dc-225", "vcard:dc-247", "vcard:dc-254", "vcard:fp-022", "vcard:fp-073",
        "vcard:fp-076", "vcard:fp-125", "vcard:fp-129", "vcard:fp-186", "vcard:fp-210", "vcard:fp-240", "vcard:fp-242", "vcard:fp-246", "vcard:fp-249", "vcard:fp-250",
        "vcard:fp-261",
        // Round 5 (from 452, round5-start):
        "vcard:aw-232", "vcard:aw-233", "vcard:dc-266", "vcard:fp-093", "vcard:fp-218", "vcard:rs-138",
        // Round 6 (from 472, round6-start):
        "vcard:aw-164", "vcard:aw-208", "vcard:aw-218", "vcard:dc-113", "vcard:dc-204", "vcard:dc-245", "vcard:fp-109", "vcard:fp-154", "vcard:fp-230", "vcard:rs-161",
        // Round 7 (from 496, round7-start):
        "vcard:dc-032", "vcard:dc-085", "vcard:fp-078", "vcard:fp-097", "vcard:fp-101", "vcard:fp-170", "vcard:fp-189",
        // Round 8 (from 508, round8-start):
        "vcard:aw-088", "vcard:dc-128", "vcard:dc-228", "vcard:fp-231",
        // Round 9 (from 525, round9-start):
        "vcard:aw-096", "vcard:dc-201", "vcard:dc-209", "vcard:fp-065", "vcard:fp-225",
    ];

    private static List<string>? DeckWith(VCardRules rules, Random random, VCardCard card, string[] elements, VCardFormat format)
    {
        for (var copies = format.MaxCopiesFor(card.Kind); copies >= 1; copies--)
        {
            var deck = VCardEffectSoakTests.BuildDeck(rules, random, elements, format);
            deck.RemoveAll(id => id == card.Id);
            while (deck.Count + copies > format.DeckSize)
            {
                var filler = deck.FindLastIndex(id => Catalogue.Require(id) is { Kind: VCardCardKind.Vt, PowerLevel: 8 } && deck.Count(other => other == id) > 1);
                deck.RemoveAt(filler >= 0 ? filler : deck.Count - 1);
            }

            deck.AddRange(Enumerable.Repeat(card.Id, copies));
            if (VCardDeckValidator.Validate(format, deck.Select(Catalogue.Require).ToList()) is null)
                return deck;
        }

        return null;
    }

    /// <summary>Plays one bot match with the card in both decks; whether it ended and the card was played from a hand after the setup.</summary>
    private static (bool Ended, bool Played, string? Refused) Play(VCardCard card, int seed, BotDifficulty difficulty = BotDifficulty.Normal)
    {
        var format = VCardFormat.Standard;
        var random = new Random(seed * 7919 + card.Id.Sum(character => character));
        var rules = new VCardRules(Catalogue);
        var own = card.Element is { } element && Elements.Contains(element) ? element : Elements[random.Next(Elements.Length)];
        string[] Pair() => [own, Elements.Where(other => other != own).OrderBy(_ => random.Next()).First()];
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var id in new[] { "a", "b" })
        {
            if (DeckWith(rules, random, card, Pair(), format) is not { } deck)
                return (false, false, $"no legal deck with {card.Id}");
            decks[id] = deck;
        }

        var config = new MatchConfig
        {
            Players = [new PlayerConfig { DisplayName = "A", DeckListId = "a" }, new PlayerConfig { DisplayName = "B", DeckListId = "b" }],
            Options = new Dictionary<string, string>(StringComparer.Ordinal) { ["format"] = format.Name },
            RulesVersion = VCardRules.Version,
        };
        var engine = new MatchEngine(config, new VCardRules(Catalogue, decks), decks, seed: (ulong)seed);
        var bots = engine.State.Players.ToDictionary(player => player.Id, player => new VCardBot(difficulty, seed: seed + player.Id.Value));
        var copies = engine.State.Cards.All().Where(instance => instance.DefinitionId == card.Id).Select(instance => $"Card=C{instance.Id.Value}|").ToList();
        var setupEnd = -1;
        for (var actions = 0; actions < ActionCap && engine.Outcome is null; actions++)
        {
            if (setupEnd < 0 && engine.State.Phase != VCardRules.PhaseSetup)
                setupEnd = engine.State.EventLines.Count;
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var answer = bots[request.Player].DecideDecision(engine.ViewFor(request.Player), request.Id);
                if (answer is null || engine.SubmitAnswer(answer) is { Accepted: false })
                    return (false, false, $"seed {seed}: '{request.Prompt}' was not answered");
                continue;
            }

            var seat = engine.State.PriorityPlayer;
            var view = engine.ViewFor(seat);
            if (VCardQuestions.OneSidedLogLine(view) is { } oneSided)
                return (false, false, $"seed {seed}: one-sided log line '{oneSided}'");
            var chosen = bots[seat].DecideAction(view) ?? view.LegalActions.First(offer => offer.Action is PassPriorityAction).Action;
            if (engine.Submit(chosen) is { Accepted: false } refused)
                return (false, false, $"seed {seed}: {refused.Error}");
        }

        var played = engine.State.EventLines.Skip(Math.Max(0, setupEnd)).Any(line => line.Contains("ZoneChangedEvent:", StringComparison.Ordinal)
            && copies.Any(copy => line.Contains(copy, StringComparison.Ordinal)) && line.Contains("|From=Hand:", StringComparison.Ordinal)
            && !line.Contains("|To=Graveyard", StringComparison.Ordinal) && !line.Contains("|To=Library", StringComparison.Ordinal)
            && !line.Contains("|To=Hand", StringComparison.Ordinal));
        return (engine.Outcome is not null, played, null);
    }

    [Theory]
    [InlineData(BotDifficulty.Normal)]
    [InlineData(BotDifficulty.Hard)]
    public void EveryCardV1AdmittedIsPlayedInAFinishedBotMatchWithoutARefusal(BotDifficulty difficulty)
    {
        var rules = new VCardRules(Catalogue);
        Assert.All(Admitted, id => Assert.True(rules.ReadingOf(id).Supported, id));
        var missing = new List<string>();
        foreach (var id in Admitted)
        {
            var card = Catalogue.Require(id);
            var found = false;
            for (var seed = 1; seed <= MaxSeeds && !found; seed++)
            {
                var (ended, played, refused) = Play(card, seed, difficulty);
                Assert.True(refused is null, $"{difficulty} {id}: {refused}");
                found = ended && played;
            }

            if (!found)
                missing.Add(id);
        }

        Assert.True(missing.Count == 0, "never played in a finished match: " + string.Join(", ", missing));
    }
}
