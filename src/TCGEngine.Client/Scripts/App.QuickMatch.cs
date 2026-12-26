// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Bots;
using TCGEngine.Client.Net;
using TCGEngine.Client.Presentation;

namespace TCGEngine.Client;

/// <summary>What every game's quick match against the bot and the hosted server share.</summary>
public partial class App
{
    /// <summary>The running quick setup's lifetime; the host's cleanup cancels whichever quick setup is running.</summary>
    private CancellationTokenSource? _quickMatchLifetime;
    /// <summary>The text a failed quick start shows; null for the host's own failure text.</summary>
    private string? _quickStartFailureKey;

    /// <summary>The connection of a quick match that lives only as long as its match: no rejoin ticket, no return.</summary>
    private ServerConnection? _ephemeralConnection;
    private bool IsEphemeralConnection => _ephemeralConnection is not null
        && ReferenceEquals(_connection, _ephemeralConnection);


    /// <summary>
    /// A hosted server applies one strength to the bots of every game, so it offers what all of them play: not every
    /// game's bot has a Hard that was measured stronger than its Normal.
    /// </summary>
    private static readonly BotDifficulty[] HostedBotStrengths = [BotDifficulty.Casual, BotDifficulty.Normal];

    private static OptionButton BotStrengthChoice(string name, BotDifficulty[] strengths, BotDifficulty remembered)
    {
        var choice = FrontendStyle.Choice(name);
        foreach (var strength in strengths)
            choice.AddItem(strength switch
            {
                BotDifficulty.Casual => "bot_strength.relaxed",
                BotDifficulty.Hard => "bot_strength.hard",
                BotDifficulty.Ultra => "bot_strength.ultra",
                _ => "bot_strength.normal",
            });
        // A strength this list does not offer (Hard remembered from another game) falls back to Normal.
        var index = Array.IndexOf(strengths, remembered);
        choice.Select(index >= 0 ? index : Array.IndexOf(strengths, BotDifficulty.Normal));
        choice.TooltipText = strengths.Contains(BotDifficulty.Ultra) ? "bot_strength.help_ultra"
            : strengths.Contains(BotDifficulty.Hard) ? "bot_strength.help_hard" : "bot_strength.help";
        return choice;
    }
}
