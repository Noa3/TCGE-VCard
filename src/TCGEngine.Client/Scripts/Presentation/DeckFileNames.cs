// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// File names for what a player names freely: a deck, a card list.
/// </summary>
/// <remarks>
/// The name a player gives stays inside the file. The file name is only where it is kept, so it is reduced to
/// characters every file system takes, never starts with a dot, never names a device and never leaves the
/// folder it is made for.
/// </remarks>
internal static class DeckFileNames
{
    private const int MaxStem = 60;

    private static readonly string[] Devices =
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>A file name without extension for <paramref name="name"/>, or <paramref name="fallback"/> when nothing usable is left.</summary>
    public static string Stem(string? name, string fallback)
    {
        var builder = new StringBuilder();
        foreach (var character in name ?? string.Empty)
        {
            var kept = char.IsLetterOrDigit(character) || character is ' ' or '-' or '_' or '(' or ')' or '+' or ',' or '\'' or '&' or '!' or '.';
            var next = kept ? character : '_';
            if (next == '_' && builder.Length > 0 && builder[^1] == '_') continue;
            builder.Append(next);
        }
        var stem = builder.ToString().Trim(' ', '.', '_');
        if (stem.Length > MaxStem) stem = stem[..MaxStem].Trim(' ', '.', '_');
        if (stem.Length == 0) stem = fallback;
        return Devices.Contains(stem.Split('.')[0].Trim(), StringComparer.OrdinalIgnoreCase) ? "_" + stem : stem;
    }

    /// <summary>A path in <paramref name="directory"/> that nothing occupies yet: the stem, or the stem with a number.</summary>
    public static string Free(string directory, string stem, string extension)
    {
        var path = Path.Combine(directory, stem + extension);
        for (var number = 2; File.Exists(path) || Directory.Exists(path); number++)
            path = Path.Combine(directory, $"{stem} ({number}){extension}");
        return path;
    }

    /// <summary>Whether <paramref name="path"/> is a file directly in <paramref name="directory"/> with this extension.</summary>
    public static bool IsFileIn(string directory, string path, string extension)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var full = Path.GetFullPath(path);
        return string.Equals(Path.GetDirectoryName(full), Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)), comparison)
            && string.Equals(Path.GetExtension(full), extension, StringComparison.OrdinalIgnoreCase);
    }
}
