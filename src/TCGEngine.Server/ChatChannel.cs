// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text;

namespace TCGEngine.Server;

/// <summary>Bounded ephemeral text, separate from rules, replays and operational logs.</summary>
public sealed class ChatChannel
{
    private readonly object _gate = new();
    private readonly Queue<ChatEntry> _history = new();
    private readonly Dictionary<string, (string Text, ChatEntry Entry, string? Notice)> _accepted = new();
    // A refused message is remembered by its request id like an accepted one, so a retry after a lost answer is not a second strike.
    private readonly Dictionary<string, (string Text, string? Error)> _refused = new();
    private readonly Queue<string> _requests = new();
    private long _sequence;
    public const int Capacity = 50;
    /// <summary>The refusal a chat message gets when it holds a blocked word. The text is never repeated back.</summary>
    public const string BlockedMessage = "That message is not allowed.";

    /// <summary>The same, one strike before a suspension.</summary>
    public const string BlockedMessageWarning = "That message is not allowed. Another one suspends your chat for 60 minutes.";

    /// <summary>A name the policy refuses, in a refusal that does not repeat it.</summary>
    public const string NameNotAllowed = "That name is not allowed.";

    /// <summary>A name or room title as everybody else may read it: the fallback when it holds a blocked word or poses as staff.</summary>
    public static string PublicName(string? text, string fallback) =>
        TryCanonical(text, out var canonical) && TextPolicy.Active.Judge(canonical) == NameVerdict.Ok ? canonical : fallback;

    public static bool TryText(string? text, out string canonical) => TryModerate(text, out canonical, out _);

    private static bool TryCanonical(string? text, out string canonical)
    {
        canonical = string.Empty;
        if (text is null || text.Length > 500) return false;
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
        try { canonical = folded.ToString().Normalize(NormalizationForm.FormKC).Trim(); }
        catch (ArgumentException) { return false; }
        return canonical.Length is not (0 or > 500) && Encoding.UTF8.GetByteCount(canonical) <= 2000;
    }

    private static bool TryModerate(string? text, out string canonical, out bool blocked)
    {
        blocked = false;
        if (!TryCanonical(text, out canonical)) { canonical = string.Empty; return false; }
        canonical = TextPolicy.Active.Moderate(canonical, out blocked);
        return true;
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
            if (!TryModerate(text, out var canonical, out var blocked))
            { error = "Chat requires 1–500 plain-text characters without control characters."; return false; }
            var key = sender.Id + ":" + requestId;
            if (_accepted.TryGetValue(key, out var old))
            {
                if (old.Text != canonical) { error = "Chat request id conflict."; return false; }
                entry = old.Entry; error = old.Notice; return true;
            }
            if (_refused.TryGetValue(key, out var refusedBefore))
            {
                error = refusedBefore.Text == canonical ? refusedBefore.Error : "Chat request id conflict.";
                return false;
            }
            if (!sender.Moderation.TrySend(false, out error)) return false;
            if (!sender.ChatQuota.TryTake()) { error = "Chat rate limit: please wait."; return false; }
            if (blocked)
            {
                // Refused outright: nobody reads it, and it is a strike like a severe word always was.
                if (!sender.Moderation.TrySend(true, out error)) return false;
                // Literals, not the constants: the client's server-text catalogue is read from the sentences written at this point.
                if (error is null) error = "That message is not allowed.";
                else error = "That message is not allowed. Another one suspends your chat for 60 minutes.";
                _refused[key] = (canonical, error); _requests.Enqueue(key);
                while (_requests.Count > 256) { var gone = _requests.Dequeue(); _accepted.Remove(gone); _refused.Remove(gone); }
                return false;
            }
            // Display names are untrusted text too; control characters must not spoof transcript rows.
            if (!TryText(sender.DisplayName, out var name)) name = "Player";
            entry = new ChatEntry(++_sequence, name[..Math.Min(64, name.Length)], canonical, DateTimeOffset.UtcNow)
            {
                Role = sender.IsOperator ? ChatRoles.Operator : null,
            };
            _history.Enqueue(entry);
            while (_history.Count > Capacity) _history.Dequeue();
            _accepted.Add(key, (canonical, entry, error)); _requests.Enqueue(key);
            while (_requests.Count > 256) { var gone = _requests.Dequeue(); _accepted.Remove(gone); _refused.Remove(gone); }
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
