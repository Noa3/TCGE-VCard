// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;
using TCGEngine.Client.Localization;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// How one chat entry reads in the transcript: "Name: text" for a player, server prose in the reader's language for a
/// line the server wrote, and a free throw (<c>/roll</c>, <c>/flip</c>) with a die or coin mark instead of "System:".
/// </summary>
/// <remarks>
/// The server posts a throw as an ordinary server line (sender <see cref="SystemSender"/>, the thrower named inside
/// the sentence: "Noa rolled 2d6: 3 + 5 = 8."). The mark is chosen from the English sentence as sent, before it is
/// worded for the reader; an unrecognized server line keeps the plain "System:" form, so a changed server sentence
/// costs the mark, never the line.
/// </remarks>
public static partial class ChatTranscript
{
    public const string SystemSender = "System";

    /// <summary>The mark before a die roll line (U+2685 die face six).</summary>
    public const string DieMark = "⚅";

    /// <summary>The mark before a coin flip line (U+25CE bullseye: a coin seen from above).</summary>
    public const string CoinMark = "◎";

    /// <summary>The mark before a private line (U+2709 envelope), as lobby chats commonly show whispers in yellow.</summary>
    public const string WhisperMark = "✉";

    /// <summary>The mark before a server answer that only this player sees (U+2139 information source).</summary>
    public const string InfoMark = "ℹ";

    public static string Line(ChatEntry entry)
    {
        // A whisper is a private line in one of two directions. A bridged server sends WHISPER_FROM at the
        // recipient and WHISPER_TO at the sender, and the username field names the other person in
        // both, so the direction has to come from the kind or the two read identically.
        if (entry.Kind == ChatKinds.WhisperFrom)
            return $"{WhisperMark}  {entry.SenderName} → you: {entry.Text}";
        if (entry.Kind == ChatKinds.WhisperTo)
            return $"{WhisperMark}  you → {entry.SenderName}: {entry.Text}";
        if (entry.Kind == ChatKinds.Info)
            return $"{InfoMark}  {entry.Text}";
        if (entry.Kind == ChatKinds.Status || entry.SenderName == SystemSender)
        {
            var text = ServerTextLocalization.Localize(entry.Text);
            return ThrowMark(entry.Text) is { } mark ? $"{mark}  {text}" : $"{entry.SenderName}: {text}";
        }

        return $"{entry.SenderName}: {entry.Text}";
    }

    /// <summary>
    /// The sender's name when the line is an operator's own talk (role from the server, an ordinary talk line), else null. The
    /// badge is added by the caller from this alone, so no text a player writes can produce it.
    /// </summary>
    public static string? OperatorHead(ChatEntry entry) =>
        OperatorColour.IsOperator(entry.Role) && entry.Kind == ChatKinds.Talk && entry.SenderName != SystemSender
            && Line(entry).StartsWith(entry.SenderName, StringComparison.Ordinal) ? entry.SenderName : null;

    /// <summary>The plain text of one line with the operator's badge in front of the name.</summary>
    public static string Marked(ChatEntry entry, string badge) =>
        OperatorHead(entry) is { } head ? OperatorColour.Marked(head, badge) + Line(entry)[head.Length..] : Line(entry);

    /// <summary>
    /// Whether a typed line asks how to throw (<c>/help</c>, <c>/?</c>). The chat answers it in place with the server's
    /// own help sentence (<see cref="TableRolls.Help"/>) instead of posting it to everybody: the server's command grammar
    /// does not know <c>/help</c>, so sent it would be an ordinary message.
    /// </summary>
    public static bool IsHelpCommand(string text) => text.Trim() is var line
        && (line.Equals("/help", StringComparison.OrdinalIgnoreCase) || line == "/?");

    /// <summary>The mark for a server-written throw line, or null for any other line.</summary>
    public static string? ThrowMark(string english) =>
        Roll().IsMatch(english) ? DieMark : Flip().IsMatch(english) ? CoinMark : null;

    [GeneratedRegex(@"^.{1,80} rolled (?:a d\d{1,3}|\d{1,2}d\d{1,3}): [0-9 +=]{1,80}\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex Roll();

    [GeneratedRegex(@"^.{1,80} flipped (?:a coin: (?:heads|tails)|\d{1,2} coins: \d{1,2} × heads, \d{1,2} × tails)\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex Flip();
}
