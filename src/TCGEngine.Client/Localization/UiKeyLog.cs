// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Localization;

/// <summary>
/// A UI catalogue that writes down every message the client asks for, when <c>TCG_UI_KEY_LOG</c> names a file.
/// </summary>
/// <remarks>
/// Controls translate their own captions and tooltips inside Godot, so a list of the keys a real run uses can only be
/// read where Godot asks the catalogue. An edition check runs the client with the variable set and compares the file
/// (one "locale TAB message" line per first request) with the keys the edition's catalogue carries. Without the
/// variable the client registers plain <see cref="Translation"/> objects and this class is never made.
/// </remarks>
public partial class UiKeyLog : Translation
{
    private static readonly object Gate = new();
    private static readonly HashSet<string> Seen = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _messages = new(StringComparer.Ordinal);

    /// <summary>The file the requests go to, or null when nobody asked for the list.</summary>
    public static string? Path { get; } = System.Environment.GetEnvironmentVariable("TCG_UI_KEY_LOG") is { Length: > 0 } path ? path : null;

    public void Put(string key, string text) => _messages[key] = text;

    public override StringName _GetMessage(StringName srcMessage, StringName context)
    {
        var key = srcMessage.ToString();
        if (Path is { } file && key.Length is > 0 and <= 200)
        {
            lock (Gate)
            {
                if (Seen.Add(Locale + "\t" + key))
                {
                    try { System.IO.File.AppendAllText(file, Locale + "\t" + key.Replace('\n', ' ') + "\n"); }
                    catch (System.IO.IOException) { }
                }
            }
        }
        return _messages.TryGetValue(key, out var text) ? new StringName(text) : new StringName();
    }
}
