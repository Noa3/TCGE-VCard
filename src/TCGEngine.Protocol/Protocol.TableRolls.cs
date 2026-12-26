// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Server;

// Free table throws: a seated player types a chat command (/roll 2d6, /flip 3) and the server posts the result as a
// line every chat member sees. The result is drawn from a cryptographic random source - never from the match's
// seeded stream, so a throw can neither change nor predict the game. Throws a card or rule asks for are not this:
// the rules make those from the match's stream and every view carries them (PlayerView.RandomOutcomes).

/// <summary>What a free throw throws.</summary>
public enum TableRollKind
{
    /// <summary>Coins: each result is 1 (heads) or 2 (tails).</summary>
    Coin,

    /// <summary>Dice: each result is 1..Sides.</summary>
    Die,
}

/// <summary>The chat commands for free throws and their limits, shared by server, client and tests.</summary>
public static partial class TableRolls
{
    /// <summary>Faces a die may have (the common polyhedral set, plus d100).</summary>
    public static IReadOnlyList<int> DieSides { get; } = new[] { 4, 6, 8, 10, 12, 20, 100 };

    public const int MinCount = 1;
    public const int MaxDice = 10;
    public const int MaxCoins = 5;

    /// <summary>The commands as a player types them, for the help line.</summary>
    public const string Help = "/roll 2d6 rolls two six-sided dice (d4, d6, d8, d10, d12, d20, d100; up to 10); /flip 2 flips two coins (up to 5).";

    /// <summary>
    /// Reads a chat line as a throw command. Returns false when the line is not a command at all (it is an
    /// ordinary chat message); true with <paramref name="refusal"/> set when it is a command that breaks a limit.
    /// </summary>
    /// <remarks>Accepted: <c>/roll</c> (one d6), <c>/roll d20</c>, <c>/roll 3d8</c>, <c>/flip</c>, <c>/flip 3</c>;
    /// <c>/dice</c> is <c>/roll</c>, <c>/coin</c> is <c>/flip</c>; case-insensitive.</remarks>
    public static bool TryParseCommand(string text, out TableRollKind kind, out int sides, out int count, out string? refusal)
    {
        kind = TableRollKind.Die; sides = 6; count = 1; refusal = null;
        var match = Command().Match(text.Trim());
        if (!match.Success)
            return false;
        var verb = match.Groups["verb"].Value.ToLowerInvariant();
        var argument = match.Groups["arg"].Value.Trim();
        if (verb is "flip" or "coin")
        {
            kind = TableRollKind.Coin; sides = 2;
            if (argument.Length > 0 && !int.TryParse(argument, out count))
            {
                refusal = Help;
                return true;
            }
            if (count < MinCount || count > MaxCoins)
                refusal = $"You can flip between {MinCount} and {MaxCoins} coins at once.";
            return true;
        }
        if (argument.Length > 0)
        {
            var dice = Dice().Match(argument);
            if (!dice.Success)
            {
                refusal = Help;
                return true;
            }
            count = dice.Groups["n"].Success && dice.Groups["n"].Value.Length > 0 ? int.Parse(dice.Groups["n"].Value) : 1;
            sides = int.Parse(dice.Groups["s"].Value);
        }
        if (!DieSides.Contains(sides))
            refusal = $"A die can have {string.Join(", ", DieSides)} sides.";
        else if (count < MinCount || count > MaxDice)
            refusal = $"You can roll between {MinCount} and {MaxDice} dice at once.";
        return true;
    }

    [GeneratedRegex(@"^/(?<verb>roll|dice|flip|coin)(?:\s+(?<arg>.*))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Command();

    [GeneratedRegex(@"^(?<n>\d{0,3})[dDwW](?<s>\d{1,3})$", RegexOptions.CultureInvariant)]
    private static partial Regex Dice();
}
