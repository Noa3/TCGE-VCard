// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TCGEngine.Server;

/// <summary>Bounded ephemeral text, separate from rules, replays and operational logs.</summary>
public sealed class ChatChannel
{
    private readonly object _gate = new();
    private readonly Queue<ChatEntry> _history = new();
    private readonly Dictionary<string, (string Text, ChatEntry Entry, string? Notice)> _accepted = new();
    private readonly Queue<string> _requests = new();
    private long _sequence;
    public const int Capacity = 50;
    // Literal policy entries only: never compile administrator-supplied regex.
    // Preserve token boundaries; do not match innocent substrings such as "class".
    private static readonly Regex Words = new(
        @"(?<![\p{L}\p{N}_])(?:" + string.Join("|",
            new[] { "fuck", "shit", "asshole", "ficken", "scheisse", "scheiße", "arschloch" }
                .Select(word => string.Join(@"[\p{Z}\p{P}\p{S}]*", word.Select(c => Regex.Escape(c.ToString())))))
        + @")(?![\p{L}\p{N}_])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(50));

    private static readonly Regex SevereWords = new(
        @"(?<![\p{L}\p{N}_])h[\p{Z}\p{P}\p{S}]*e[\p{Z}\p{P}\p{S}]*i[\p{Z}\p{P}\p{S}]*l[\p{Z}\p{P}\p{S}]*h[\p{Z}\p{P}\p{S}]*i[\p{Z}\p{P}\p{S}]*t[\p{Z}\p{P}\p{S}]*l[\p{Z}\p{P}\p{S}]*e[\p{Z}\p{P}\p{S}]*r(?![\p{L}\p{N}_])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));

    public static string PublicName(string? text, string fallback) =>
        TryText(text, out var filtered) ? filtered : fallback;

    public static bool TryText(string? text, out string canonical) => TryModerate(text, out canonical, out _);

    private static bool TryModerate(string? text, out string canonical, out bool severe)
    {
        severe = false;
        canonical = string.Empty;
        if (text is null || text.Length > 500) return false;
        try
        {
            foreach (var rune in text.EnumerateRunes())
            {
                var category = Rune.GetUnicodeCategory(rune);
                if (category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate
                    or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator) return false;
            }
            // In invariant-globalization builds .NET normalization may be a no-op.
            // Fold the ASCII compatibility range explicitly before applying the word policy.
            var folded = new StringBuilder(text.Length);
            foreach (var c in text)
                folded.Append(c is >= '\uFF01' and <= '\uFF5E' ? (char)(c - 0xFEE0) : c == '\u3000' ? ' ' : c);
            canonical = folded.ToString().Normalize(NormalizationForm.FormKC).Trim();
            if (canonical.Length is 0 or > 500 || Encoding.UTF8.GetByteCount(canonical) > 2000) return false;
            severe = SevereWords.IsMatch(canonical);
            canonical = SevereWords.Replace(canonical, m => new string('*', m.Length));
            canonical = Words.Replace(canonical, m => new string('*', m.Length));
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (RegexMatchTimeoutException) { return false; }
    }

    public IReadOnlyList<ChatEntry> Read()
    {
        lock (_gate) return _history.ToArray();
    }

    // Authorization and delivery are owned by the caller's membership lock.
    public bool TrySend(Session sender, string requestId, string? text, out ChatEntry? entry, out bool added, out string? error)
    {
        lock (_gate)
        {
            entry = null; added = false; error = null;
            if (string.IsNullOrEmpty(requestId) || requestId.Length > 64 || !requestId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            { error = "Invalid chat request id."; return false; }
            if (!TryModerate(text, out var canonical, out var severe))
            { error = "Chat requires 1–500 plain-text characters without control characters."; return false; }
            var key = sender.Id + ":" + requestId;
            if (_accepted.TryGetValue(key, out var old))
            {
                if (old.Text != canonical) { error = "Chat request id conflict."; return false; }
                entry = old.Entry; error = old.Notice; return true;
            }
            if (!sender.Moderation.TrySend(false, out error)) return false;
            if (!sender.ChatQuota.TryTake()) { error = "Chat rate limit: please wait."; return false; }
            if (!sender.Moderation.TrySend(severe, out error)) return false;
            // Display names are untrusted text too; control characters must not spoof transcript rows.
            if (!TryText(sender.DisplayName, out var name)) name = "Player";
            entry = new ChatEntry(++_sequence, name[..Math.Min(64, name.Length)], canonical, DateTimeOffset.UtcNow);
            _history.Enqueue(entry);
            while (_history.Count > Capacity) _history.Dequeue();
            _accepted.Add(key, (canonical, entry, error)); _requests.Enqueue(key);
            while (_requests.Count > 256) _accepted.Remove(_requests.Dequeue());
            added = true; return true;
        }
    }

    /// <summary>
    /// Appends a server-authored line - no sender session, no moderation quota.
    /// </summary>
    /// <remarks>
    /// <b>Why this bypasses TrySend.</b> A system line is not a player's message: there is no
    /// session to charge a quota to, and running the word filter over text the server wrote itself
    /// would only ever mangle its own message. The text is still bounded and control characters are
    /// still refused, so a caller cannot use this to smuggle a line break into a transcript row.
    /// </remarks>
    public bool TrySystem(string? text, out bool added)
    {
        added = false;
        if (text is null || text.Length is 0 or > 300)
            return false;

        foreach (var rune in text.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
                return false;
        }

        lock (_gate)
        {
            var entry = new ChatEntry(++_sequence, "System", text, DateTimeOffset.UtcNow)
            {
                Kind = ChatKinds.Status,
            };
            _history.Enqueue(entry);
            while (_history.Count > Capacity) _history.Dequeue();
            added = true;
            return true;
        }
    }
}

/// <summary>Shared between channels for this server-issued session; reconnect preserves its quota.</summary>
public sealed class ChatQuota
{
    private readonly object _gate = new();
    private readonly int _capacity;
    private readonly double _refillSeconds;
    private double _tokens;
    public ChatQuota(int capacity = 4, double refillSeconds = 2)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        if (!double.IsFinite(refillSeconds) || refillSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(refillSeconds));
        _capacity = capacity; _tokens = capacity; _refillSeconds = refillSeconds;
    }
    private long _last = System.Diagnostics.Stopwatch.GetTimestamp();
    public bool TryTake()
    {
        lock (_gate)
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            _tokens = Math.Min(_capacity, _tokens + System.Diagnostics.Stopwatch.GetElapsedTime(_last, now).TotalSeconds / _refillSeconds);
            _last = now;
            if (_tokens < 1) return false;
            _tokens--; return true;
        }
    }
}
