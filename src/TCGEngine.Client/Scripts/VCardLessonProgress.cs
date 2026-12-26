// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;

namespace TCGEngine.Client;

/// <summary>
/// Which VCard lessons this player has finished: a small JSON list of lesson ids in one file of the player's own data.
/// </summary>
/// <remarks>
/// <b>A file of its own per run kind.</b> A scripted <c>--visual-check</c> run reads and writes another file than a player's
/// start, so a check that plays the lessons through never ticks the lessons of the person who owns the folder.
/// Godot-free so a test can hold it; every failure to read counts as "nothing finished yet" and never throws into the menu.
/// </remarks>
public sealed partial class VCardLessonProgress
{
    /// <summary>The player's file name below <c>user://</c>.</summary>
    public const string FileName = "vcard-lessons.json";

    /// <summary>The scripted runs' file name below <c>user://</c>.</summary>
    public const string CheckFileName = "vcard-lessons-check.json";

    private readonly string _path;
    private readonly HashSet<string> _done = new(StringComparer.Ordinal);

    public VCardLessonProgress(string path)
    {
        _path = path;
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<string[]>(File.ReadAllText(path)) is { } ids)
                _done.UnionWith(ids.Where(id => !string.IsNullOrWhiteSpace(id)));
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            _done.Clear();
        }
    }

    /// <summary>True once the lesson was played to its last page.</summary>
    public bool IsDone(string lessonId) => _done.Contains(lessonId);

    /// <summary>Remembers a finished lesson; returns whether it was new.</summary>
    public bool MarkDone(string lessonId)
    {
        if (!_done.Add(lessonId)) return false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            File.WriteAllText(_path, JsonSerializer.Serialize(_done.Order(StringComparer.Ordinal).ToArray()));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The tick of this session still shows; the next start simply has none.
        }
        return true;
    }
}
