// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;

namespace TCGEngine.Client.Presentation;

/// <summary>Where the recording of a lesson's text lies. No Godot type: tests and the client name the same file.</summary>
/// <remarks>
/// The name holds the text's key and a stamp of the very words. A text that was changed after it was recorded therefore has no recording,
/// and the lesson is silent there instead of saying something else than it shows. A repository without the recordings builds and plays the same.
/// </remarks>
public static class VCardLessonVoiceLine
{
    /// <summary>In the folder of what the game may play but nobody may hand out as separate files.</summary>
    public const string Folder = "Assets/Audio/Studio/vcard/voice/";

    /// <summary>What the lesson panel says besides its pages, by key of the interface's catalogue; only sentences without a number in them.</summary>
    public static IReadOnlyList<string> PanelKeys { get; } =
        ["lesson.vcard.complete", "lesson.vcard.complete2", "lesson.vcard.complete_last", "lesson.vcard.stuck", "lesson.vcard.failed"];

    /// <summary>The first twelve digits of the words' SHA-256.</summary>
    public static string Stamp(string words) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(words)))[..12].ToLowerInvariant();

    /// <summary>The file, below the client's project folder.</summary>
    public static string File(string locale, string key, string words) => $"{Folder}{locale}/{key}.{Stamp(words)}.ogg";
}
