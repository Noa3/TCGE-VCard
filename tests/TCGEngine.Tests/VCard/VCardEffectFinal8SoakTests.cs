// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;
using TCGEngine.Bots;
using Xunit.Abstractions;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Round r1226 (final8): whole bot matches with decks that hold three copies of each of the five new cards (Chibidoki, D.A.D.,
/// Sweet Doughmain, Chat, Doki's True Form) at the front of the deck - 12 seeds per card and bot strength, 60 matches a strength.
/// Every match must end, no action or answer may be refused, and every card must reach the board in at least one match.
/// </summary>
public sealed class VCardEffectFinal8SoakTests(ITestOutputHelper output)
{
    private static readonly string[] Cards = ["vcard:fp-158", "vcard:aw-188", "vcard:aw-226", "vcard:fp-157", "vcard:rs-031"];
    private const int Seeds = 12;

    public static IEnumerable<object[]> Strengths() => Enum.GetValues<BotDifficulty>().Select(strength => new object[] { strength });

    [Theory]
    [MemberData(nameof(Strengths))]
    public void EveryNewCardPlaysInWholeBotMatchesThatAllEnd(BotDifficulty strength)
    {
        var report = new StringBuilder();
        report.AppendLine($"| Card | Strength | Matches | Ended | Onto the board | Locks | Failures |");
        report.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | --- |");
        var failures = new List<string>();
        var (matches, ended) = (0, 0);
        foreach (var card in Cards)
        {
            var (played, locked, done) = (0, 0, 0);
            var failed = new List<string>();
            for (var seed = 1UL; seed <= Seeds; seed++)
            {
                var run = VCardEffectChoices5SoakTests.Play(card, seed, strength);
                matches++;
                played += run.Played;
                locked += run.Locked;
                if (run.Ended && run.Failure is null)
                    done++;
                else
                    failed.Add(run.Failure ?? $"seed {seed}: the match did not end");
            }

            ended += done;
            report.AppendLine($"| {card} | {strength} | {Seeds} | {done} | {played} | {locked} | {string.Join("; ", failed)} |");
            failures.AddRange(failed.Select(failure => $"{card}: {failure}"));
            if (played == 0)
                failures.Add($"{card}: never reached the board in {Seeds} matches");
        }

        report.AppendLine();
        report.AppendLine($"{ended} of {matches} matches ended ({strength}).");
        output.WriteLine(report.ToString());
        if (Environment.GetEnvironmentVariable("VCARD_SOAK_DIR") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, $"vcard-final8-soak-{strength.ToString().ToLowerInvariant()}.md"), report.ToString());
        }

        Assert.Equal(Cards.Length * Seeds, matches);
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
