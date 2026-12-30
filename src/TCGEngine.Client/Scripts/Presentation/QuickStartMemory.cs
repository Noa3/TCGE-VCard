// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Bots;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The quick-start and hosting choices made last on this device, so the next game opens where the player left off.
/// </summary>
/// <remarks>
/// <para>
/// <b>Indexes into the dialogs' own lists, checked again when they are used.</b> A remembered index that a list no
/// longer has falls back to that list's default instead of selecting nothing; see <see cref="Pick"/>. Decks a game keeps
/// by id and the bot strength by name stay valid when the dialogs offer different ones next time. A game's own choices
/// live in its partial of this record (<see cref="LoadGames"/>, <see cref="SaveGames"/>).
/// </para>
/// <para>
/// <b>Beside the device preferences, in a section of its own.</b> <see cref="ClientPreferences.Save"/> loads the file
/// before it writes, and so does <see cref="Save"/>, so neither erases the other's keys. No match state, deck text or
/// credential is stored here.
/// </para>
/// <para>
/// Scripted <c>--visual-check</c> runs neither read nor write it: every check starts from the same defaults.
/// </para>
/// </remarks>
public sealed partial record QuickStartMemory
{
    public int VCardFormat { get; init; } = 1;
    public int VCardPlayerDeck { get; init; }
    public int VCardBotDeck { get; init; } = 1;
    /// <summary>The file of the player's own deck chosen last for a side; empty while that side plays a starter deck.</summary>
    public string VCardPlayerOwnDeck { get; init; } = "";
    public string VCardBotOwnDeck { get; init; } = "";
    public bool VCardOpeningHandAssist { get; init; }

    /// <summary>The bot strength picked last; Normal, the server's own default, until one is picked.</summary>
    public BotDifficulty BotStrength { get; init; } = BotDifficulty.Normal;

    private const string Section = "quick_start";

    public static QuickStartMemory Load()
    {
        var defaults = new QuickStartMemory();
        if (ClientPreferences.IsVisualCheck) return defaults;
        using var config = new ConfigFile();
        var error = config.Load(ClientPreferences.Path);
        if (error != Error.Ok)
        {
            if (error != Error.FileNotFound) GD.PushWarning("Quick-start choices could not be loaded: " + error);
            return defaults;
        }
        var memory = new QuickStartMemory
        {
            VCardFormat = Int(config, "vcard_format", defaults.VCardFormat),
            VCardPlayerDeck = Int(config, "vcard_player_deck", defaults.VCardPlayerDeck),
            VCardBotDeck = Int(config, "vcard_bot_deck", defaults.VCardBotDeck),
            VCardPlayerOwnDeck = Text(config, "vcard_player_own_deck", ""),
            VCardBotOwnDeck = Text(config, "vcard_bot_own_deck", ""),
            VCardOpeningHandAssist = Bool(config, "vcard_opening_hand_assist", defaults.VCardOpeningHandAssist),
            BotStrength = Strength(config, "bot_strength", defaults.BotStrength),
        };
        LoadGames(config, defaults, ref memory);
        return memory;
    }

    /// <summary>Reads a game's own remembered choices into <paramref name="memory"/>.</summary>
    static partial void LoadGames(ConfigFile config, QuickStartMemory defaults, ref QuickStartMemory memory);

    /// <summary>Writes a game's own remembered choices.</summary>
    partial void SaveGames(ConfigFile config);

    private static int Int(ConfigFile config, string key, int fallback)
    {
        using var value = config.GetValue(Section, key, fallback);
        return value.VariantType == Variant.Type.Int ? value.AsInt32() : fallback;
    }

    private static string Text(ConfigFile config, string key, string fallback)
    {
        using var value = config.GetValue(Section, key, fallback);
        return value.VariantType == Variant.Type.String ? value.AsString() : fallback;
    }

    private static BotDifficulty Strength(ConfigFile config, string key, BotDifficulty fallback)
    {
        using var value = config.GetValue(Section, key, fallback.ToString());
        return value.VariantType == Variant.Type.String && Enum.TryParse<BotDifficulty>(value.AsString(), out var strength)
            && Enum.IsDefined(strength) ? strength : fallback;
    }

    private static bool Bool(ConfigFile config, string key, bool fallback)
    {
        using var value = config.GetValue(Section, key, fallback);
        return value.VariantType == Variant.Type.Bool ? value.AsBool() : fallback;
    }

    /// <summary>Writes the choices. A failure is reported and otherwise ignored: the game starts either way.</summary>
    public void Save()
    {
        if (ClientPreferences.IsVisualCheck) return;
        using var config = new ConfigFile();
        var error = config.Load(ClientPreferences.Path);
        if (error != Error.Ok && error != Error.FileNotFound)
        {
            GD.PushWarning("Quick-start choices were not saved; the preferences file could not be read: " + error);
            return;
        }
        SaveGames(config);
        config.SetValue(Section, "vcard_format", VCardFormat);
        config.SetValue(Section, "vcard_player_deck", VCardPlayerDeck);
        config.SetValue(Section, "vcard_bot_deck", VCardBotDeck);
        config.SetValue(Section, "vcard_player_own_deck", VCardPlayerOwnDeck);
        config.SetValue(Section, "vcard_bot_own_deck", VCardBotOwnDeck);
        config.SetValue(Section, "vcard_opening_hand_assist", VCardOpeningHandAssist);
        config.SetValue(Section, "bot_strength", BotStrength.ToString());
        var saved = config.SaveWhole(ClientPreferences.Path);
        if (saved != Error.Ok) GD.PushWarning("Quick-start choices could not be saved: " + saved);
    }

    /// <summary>The remembered index while the list still has it, otherwise the list's default.</summary>
    public static int Pick(int remembered, int count, int fallback) =>
        remembered >= 0 && remembered < count ? remembered : fallback;
}
