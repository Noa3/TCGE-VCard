// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client;

/// <summary>
/// The edition this client was built as: its application name, the folder its own data lives in, and
/// the one place at start-up where an edition prepares its look. Each edition supplies the values in
/// its own file (Scripts/FullEdition/ or the edition's own folder), so two editions installed side by side
/// never read or write each other's data.
/// </summary>
public static partial class ClientEdition
{
    /// <summary>Called once, first thing in <c>App._Ready</c>, before any screen is built.</summary>
    public static void ApplyAtStart()
    {
        // Android gives an app no home folder, and .NET then takes /data, where no app may write: the server inside the game
        // could not open its deck, account and replay folders, so no match started on a phone. The app's own folder is its home.
        if (Godot.OS.GetName() == "Android") Environment.SetEnvironmentVariable("HOME", Godot.OS.GetUserDataDir());
        ApplyLook();
    }

    /// <summary>
    /// The language a start asks for with <c>--language=&lt;code&gt;</c> (en, de, es, ja, zh_CN), or null. App hands it to the
    /// catalogues before the first control is built, so screenshots and recordings in every language need no saved
    /// preference; the player's own choice is not changed by it.
    /// </summary>
    public static string? CommandLineLanguage { get; } = ReadCommandLineLanguage();

    private static string? ReadCommandLineLanguage()
    {
        const string prefix = "--language=";
        var argument = Godot.OS.GetCmdlineUserArgs().Concat(Godot.OS.GetCmdlineArgs())
            .FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal));
        var code = argument?[prefix.Length..].Trim();
        return string.IsNullOrEmpty(code) ? null : code;
    }

    static partial void ApplyLook();

    /// <summary>The display name of a player who has not chosen one, in the reader's language.</summary>
    public static string DefaultPlayerName => Localization.UiLocalization.Text("player.default_name");
}
