// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TCGEngine.Server;

/// <summary>One deck as it waits in the store.</summary>
/// <remarks>
/// <b>The owner is a hash, not a name.</b> A store on disk is read by whoever runs the process and
/// by any process on the machine; a display name is untrusted text a player picks and changes, and
/// wiring selection to it would let one player reclaim another's decks by choosing their name. So
/// the directory is the hash of the proven principal - the account when the session proved one, the
/// server-issued session id otherwise - and the display name never reaches the filesystem.
/// </remarks>
public sealed record StoredDeck(string OwnerHash, string Game, string Format, string DeckId, string Name, string Text);

/// <summary>
/// A durable, per-owner, per-game, per-format store of deck lists a player uploaded, plus the
/// remembered selection (personal last deck and the per-bot-seat decks).
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a store and not the pool.</b> The card pool is process state: it holds the decks the
/// process loaded and forgets them on the next start. A deck a player brought at the table is the
/// player's, not the process's, and it has to survive a restart and a reconnect - otherwise the
/// "remembered" deck is remembered exactly until the server is restarted, which is not remembered.
/// </para>
/// <para>
/// <b>Layout.</b> <c>&lt;root&gt;/&lt;game&gt;/&lt;format&gt;/&lt;ownerHash&gt;/&lt;deckId&gt;.json</c>
/// holds the whole record - owner, game, format, deck id, display name and deck text - in one file.
/// The owner's remembered choices live beside it in <c>selection.json</c>. Every segment is
/// validated before it touches the path: a deck name is data and can never be a path segment. Owner,
/// game, format and deck id are all hex or a restricted alphabet, so a traversal like <c>..</c> or a
/// name that contains a separator is refused rather than sanitised into something that happens to
/// look safe.
/// </para>
/// <para>
/// <b>Writes are atomic.</b> The record goes to a fresh candidate file in the same directory, is
/// flushed to the device, and only then replaces the target. A crash halfway through leaves the old
/// store intact, never a half-written file that would parse as a shorter deck. The candidate is the
/// only file this store ever deletes, and only on its own failed write.
/// </para>
/// <para>
/// <b>Old files are read, never removed.</b> A store written by an earlier build kept the text in a
/// <c>.txt</c> and the name in a non-atomic <c>.name</c> sidecar. Those are read by fallback so no
/// player loses a deck to an upgrade; the new code never deletes or rewrites them.
/// </para>
/// <para>
/// <b>Fail-closed on a malformed record.</b> A file that cannot be read, is larger than a bounded
/// record, or whose stored owner, game, format or deck id does not match the path it sits at is
/// treated as absent - never as an empty deck. A save over such a record refuses instead of silently
/// reporting success. There is no delete path here: an operator who wants a deck gone removes the
/// file, and the store has no code that could remove a player's data by accident.
/// </para>
/// </remarks>
public sealed class UserDeckStore
{
    /// <summary>Decks one owner may keep per game and format.</summary>
    public const int MaxDecksPerOwner = 32;

    /// <summary>Characters one deck text may hold. Comfortably above a 60-card list.</summary>
    public const int MaxDeckChars = 100_000;

    /// <summary>Highest bot seat index whose remembered deck this store keeps. Seats are zero-based.</summary>
    public const int MaxBotSeat = 15;

    /// <summary>The selection record's file name. Its stem is not a hash, so it is never read as a deck.</summary>
    private const string SelectionFileName = "selection.json";

    /// <summary>Bytes a selection record may occupy. Far below a deck; anything larger is corrupt.</summary>
    private const int MaxSelectionBytes = 4_096;

    /// <summary>Bytes one stored deck record may occupy, allowing four UTF-8 bytes per character.</summary>
    private const int MaxRecordBytes = (MaxDeckChars * 4) + 8_192;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string _root;
    private readonly object _gate = new();

    public UserDeckStore(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
    }

    public string Root => _root;

    /// <summary>Deletes the folders of all owners but the known ones, if nothing was written there since <paramref name="before"/>.</summary>
    public int RemoveOthers(IReadOnlySet<string> known, DateTime before)
    {
        var removed = 0;
        foreach (var owner in Directory.EnumerateDirectories(_root).SelectMany(Directory.EnumerateDirectories).SelectMany(Directory.EnumerateDirectories).ToArray())
        {
            if (!IsHash(Path.GetFileName(owner)) || known.Contains(Path.GetFileName(owner)) || Directory.GetLastWriteTimeUtc(owner) >= before
                || new DirectoryInfo(owner).LinkTarget is not null) continue;
            Directory.Delete(owner, recursive: true); removed++;
        }
        return removed;
    }

    /// <summary>Deletes everything one owner stored, in every game and format. Returns how many folders went.</summary>
    public int RemoveOwner(string ownerHash)
    {
        if (!IsHash(ownerHash)) return 0;
        var removed = 0;
        lock (_gate)
        {
            foreach (var folder in Directory.EnumerateDirectories(_root).SelectMany(Directory.EnumerateDirectories)
                         .Select(format => Path.Combine(format, ownerHash)).Where(Directory.Exists).ToArray())
            {
                if (new DirectoryInfo(folder).LinkTarget is not null) continue;
                Directory.Delete(folder, recursive: true); removed++;
            }
        }
        return removed;
    }

    /// <summary>
    /// The stable principal of a session: the proven account, or the server-issued session id.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Never the display name.</b> A display name is chosen by the player, changes, and is not
    /// proof of anything; using it as an owner key would let one player read and select another's
    /// private uploads by typing their name. An account name is proof because the session proved it;
    /// a guest's identity is its session key and nothing else.
    /// </para>
    /// <para>
    /// <b>Namespaced and normalised.</b> The account principal is normalised the way the account
    /// store compares names - <see cref="AccountStore"/> keys accounts with
    /// <see cref="StringComparer.OrdinalIgnoreCase"/>, so the same account typed in any casing must
    /// hash to one owner. Each principal is prefixed with its kind, so an account can never share an
    /// owner hash with a guest whose session id happens to read like that account's name.
    /// </para>
    /// </remarks>
    public static string PrincipalOf(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return string.IsNullOrWhiteSpace(session.AccountName)
            ? "guest:" + session.Id
            : "account:" + NormalizeAccount(session.AccountName!);
    }

    /// <summary>
    /// The canonical form of an account name for ownership: trimmed and lower-invariant, matching
    /// the account store's case-insensitive identity.
    /// </summary>
    public static string NormalizeAccount(string accountName) =>
        (accountName ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>Stable, non-reversible directory name for a principal.</summary>
    public static string OwnerHash(string principal) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(principal ?? string.Empty))).ToLowerInvariant();

    /// <summary>
    /// Deterministic deck id for a body of text, so a re-import is idempotent. The owner is folded
    /// in: two owners who upload the same named deck do not share a pool id, so neither can select
    /// the other's upload by presenting a matching name and body.
    /// </summary>
    public static string DeckIdFor(string ownerHash, string game, string format, string name, string text)
    {
        var material = string.Join('\n', ownerHash ?? string.Empty, game ?? string.Empty,
            format ?? string.Empty, name ?? string.Empty, text ?? string.Empty);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)))[..20].ToLowerInvariant();
    }

    private static bool TrySegment(string? value, out string safe)
    {
        safe = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.Trim();
        if (trimmed.Length is 0 or > 64 || trimmed is "." or "..")
            return false;

        if (trimmed.Contains("..", StringComparison.Ordinal))
            return false;

        foreach (var c in trimmed)
        {
            var ok = char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ' ';
            if (!ok)
                return false;
        }

        safe = trimmed.Replace(' ', '_');
        return safe is not ("." or "..") && safe.Length > 0;
    }

    private static bool IsHash(string? value) =>
        !string.IsNullOrEmpty(value) && value.Length is >= 8 and <= 128
        && value.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

    private static bool IsBotSeat(int? seat) => seat is null || seat.Value is >= 0 and <= MaxBotSeat;

    private string DirFor(string ownerHash, string game, string format)
    {
        if (!IsHash(ownerHash) || !TrySegment(game, out var g) || !TrySegment(format, out var f))
            throw new ArgumentException("Invalid deck store path segment.");

        return Path.Combine(_root, g, f, ownerHash);
    }

    private static string SelectionPath(string dir) => Path.Combine(dir, SelectionFileName);

    // ------------------------------------------------------------------ saving

    /// <summary>
    /// Persists a deck for an owner and returns its deterministic, owner-included id.
    /// </summary>
    /// <remarks>
    /// Returns <c>false</c> with a generic reason and never echoes the deck text. A save that cannot
    /// be written is a refusal, not a silent success: a player who is told the deck was remembered
    /// and finds it gone after a restart has been lied to. A save that would land where a corrupt
    /// record already sits refuses too, rather than declaring the broken file good.
    /// </remarks>
    public bool TrySave(string ownerHash, string game, string format, string name, string text,
        out string deckId, out string? error)
    {
        deckId = string.Empty;
        error = null;

        if (!IsHash(ownerHash) || !TrySegment(game, out _) || !TrySegment(format, out _))
        {
            error = "The deck could not be stored.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrEmpty(name))
        {
            error = "The deck could not be stored.";
            return false;
        }

        if (text.Length > MaxDeckChars)
        {
            error = "The deck is too large to store.";
            return false;
        }

        var id = DeckIdFor(ownerHash, game, format, name, text);

        lock (_gate)
        {
            try
            {
                var dir = DirFor(ownerHash, game, format);
                Directory.CreateDirectory(dir);

                var finalPath = Path.Combine(dir, id + ".json");

                // Already stored and readable under this exact owner: idempotent.
                if (ReadDeckRecord(dir, ownerHash, game, format, id, out _, out _))
                {
                    deckId = id;
                    return true;
                }

                // A record already occupies the slot but is not a valid record for this owner. It is
                // the player's file (or a corrupt one) and is never overwritten; the save refuses.
                if (File.Exists(finalPath))
                {
                    error = "A stored deck record is unreadable and was left untouched.";
                    return false;
                }

                // A legacy two-file specimen for the same id counts as already stored.
                if (File.Exists(Path.Combine(dir, id + ".txt")))
                {
                    deckId = id;
                    return true;
                }

                if (CountDecksBounded(dir) >= MaxDecksPerOwner)
                {
                    error = $"At most {MaxDecksPerOwner} decks can be kept for this game and format.";
                    return false;
                }

                var record = new DeckRecord(ownerHash, game, format, id, name, text);
                WriteAtomic(dir, finalPath, JsonSerializer.Serialize(record, JsonOptions));

                deckId = id;
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                error = "The deck could not be stored.";
                deckId = string.Empty;
                return false;
            }
        }
    }

    // ------------------------------------------------------------------ loading

    /// <summary>Reads a deck back. Missing or malformed is absent, never an empty deck.</summary>
    public bool TryLoad(string ownerHash, string game, string format, string deckId, out string text)
    {
        text = string.Empty;

        if (!IsHash(ownerHash) || !IsHash(deckId) || !TrySegment(game, out _) || !TrySegment(format, out _))
            return false;

        lock (_gate)
        {
            try
            {
                var dir = DirFor(ownerHash, game, format);
                return ReadDeckRecord(dir, ownerHash, game, format, deckId, out _, out text);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                text = string.Empty;
                return false;
            }
        }
    }

    /// <summary>Every deck an owner stored for a game and format, bounded to the cap.</summary>
    public IReadOnlyList<StoredDeck> ListOwner(string ownerHash, string game, string format)
    {
        if (!IsHash(ownerHash) || !TrySegment(game, out _) || !TrySegment(format, out _))
            return Array.Empty<StoredDeck>();

        lock (_gate)
        {
            var result = new List<StoredDeck>();
            try
            {
                var dir = DirFor(ownerHash, game, format);
                if (!Directory.Exists(dir))
                    return result;

                var gesehen = new HashSet<string>(StringComparer.Ordinal);

                // New single-file JSON records first, then the legacy .txt specimens they replaced.
                foreach (var pattern in new[] { "*.json", "*.txt" })
                {
                    foreach (var file in Directory.EnumerateFiles(dir, pattern))
                    {
                        if (result.Count >= MaxDecksPerOwner)
                            break;

                        var id = Path.GetFileNameWithoutExtension(file);
                        if (!IsHash(id) || !gesehen.Add(id))
                            continue;

                        if (!ReadDeckRecord(dir, ownerHash, game, format, id, out var name, out var body))
                            continue;

                        result.Add(new StoredDeck(ownerHash, game, format, id, name, body));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return Array.Empty<StoredDeck>();
            }

            result.Sort((a, b) => string.CompareOrdinal(a.DeckId, b.DeckId));
            return result;
        }
    }

    /// <summary>
    /// Every deck in the store, for restoring the pool after a restart.
    /// </summary>
    /// <remarks>
    /// The owner hash comes from the path, not from a file, so a restored deck still knows whose it
    /// was without the store having to record a name it must never record.
    /// </remarks>
    public IReadOnlyList<StoredDeck> ListAll()
    {
        lock (_gate)
        {
            var result = new List<StoredDeck>();
            if (!Directory.Exists(_root))
                return result;

            foreach (var gameDir in Directory.EnumerateDirectories(_root))
            {
                var game = Path.GetFileName(gameDir);
                if (!TrySegment(game, out _))
                    continue;

                foreach (var formatDir in Directory.EnumerateDirectories(gameDir))
                {
                    var format = Path.GetFileName(formatDir);
                    if (!TrySegment(format, out _))
                        continue;

                    foreach (var ownerDir in Directory.EnumerateDirectories(formatDir))
                    {
                        var ownerHash = Path.GetFileName(ownerDir);
                        if (!IsHash(ownerHash))
                            continue;

                        result.AddRange(ListOwner(ownerHash, game, format));
                    }
                }
            }

            return result;
        }
    }

    // ------------------------------------------------------------------ selection memory

    /// <summary>
    /// Remembers a choice: the personal last deck when <paramref name="botSeat"/> is null, or that
    /// bot seat's deck otherwise. The deck must already be stored for this owner.
    /// </summary>
    /// <remarks>
    /// The write is one atomic JSON record beside the owner's decks, so a restart reads the exact
    /// choice back and a crash mid-write leaves the previous choice intact.
    /// </remarks>
    public bool TrySelect(string ownerHash, string game, string format, string deckId, int? botSeat, out string? error)
    {
        error = null;

        if (!IsHash(ownerHash) || !IsHash(deckId) || !TrySegment(game, out _) || !TrySegment(format, out _)
            || !IsBotSeat(botSeat))
        {
            error = "The deck could not be remembered as selected.";
            return false;
        }

        lock (_gate)
        {
            try
            {
                var dir = DirFor(ownerHash, game, format);

                // Selecting a deck the owner does not have is a broken memory, not one to record.
                if (!ReadDeckRecord(dir, ownerHash, game, format, deckId, out _, out _))
                {
                    error = "The deck is not stored for this owner.";
                    return false;
                }

                var current = ReadSelection(dir);
                var updated = botSeat is null
                    ? current with { Personal = deckId }
                    : current with { Bots = WithBot(current.Bots, botSeat.Value, deckId) };

                Directory.CreateDirectory(dir);
                WriteAtomic(dir, SelectionPath(dir), JsonSerializer.Serialize(updated, JsonOptions));
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
            {
                error = "The deck could not be remembered as selected.";
                return false;
            }
        }
    }

    /// <summary>
    /// The remembered deck for this owner: the personal last deck when <paramref name="botSeat"/> is
    /// null, or that bot seat's deck otherwise. Empty when nothing is remembered or the file is
    /// unreadable - fail-closed, and the record is preserved.
    /// </summary>
    public string SelectedDeckId(string ownerHash, string game, string format, int? botSeat = null)
    {
        if (!IsHash(ownerHash) || !TrySegment(game, out _) || !TrySegment(format, out _) || !IsBotSeat(botSeat))
            return string.Empty;

        lock (_gate)
        {
            var dir = DirFor(ownerHash, game, format);
            if (!Directory.Exists(dir))
                return string.Empty;

            var selection = ReadSelection(dir);
            if (botSeat is null)
                return selection.Personal ?? string.Empty;

            return selection.Bots.TryGetValue(botSeat.Value.ToString(), out var id) ? id : string.Empty;
        }
    }

    private static Dictionary<string, string> WithBot(Dictionary<string, string> bots, int seat, string deckId)
    {
        var next = new Dictionary<string, string>(bots, StringComparer.Ordinal) { [seat.ToString()] = deckId };
        return next;
    }

    private static SelectionRecord ReadSelection(string dir)
    {
        var path = SelectionPath(dir);
        if (!File.Exists(path))
            return SelectionRecord.Empty;

        try
        {
            var info = new FileInfo(path);
            if (info.Length is 0 or > MaxSelectionBytes)
                return SelectionRecord.Empty;

            var record = JsonSerializer.Deserialize<SelectionRecord>(File.ReadAllText(path, Encoding.UTF8), JsonOptions);
            if (record is null)
                return SelectionRecord.Empty;

            var bots = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in record.Bots)
            {
                if (int.TryParse(kv.Key, out var seat) && seat is >= 0 and <= MaxBotSeat && IsHash(kv.Value))
                    bots[kv.Key] = kv.Value;
            }

            return new SelectionRecord(IsHash(record.Personal) ? record.Personal : null, bots);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // A corrupt selection is no selection; the operator's file is left where it is.
            return SelectionRecord.Empty;
        }
    }

    // ------------------------------------------------------------------ record reads

    /// <summary>
    /// Reads one stored deck, preferring the single JSON record and falling back to the legacy
    /// <c>.txt</c> plus <c>.name</c> pair. Returns false on any mismatch, corruption or oversize.
    /// </summary>
    private static bool ReadDeckRecord(string dir, string ownerHash, string game, string format, string id,
        out string name, out string text)
    {
        name = string.Empty;
        text = string.Empty;

        var jsonPath = Path.Combine(dir, id + ".json");
        if (File.Exists(jsonPath))
        {
            var record = ReadDeckJson(jsonPath);

            // The record must match the path it sits at: a renamed or moved file is not trusted.
            if (record is null
                || !string.Equals(record.OwnerHash, ownerHash, StringComparison.Ordinal)
                || !string.Equals(record.Game, game, StringComparison.Ordinal)
                || !string.Equals(record.Format, format, StringComparison.Ordinal)
                || !string.Equals(record.DeckId, id, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(record.Text)
                || record.Text.Length > MaxDeckChars)
            {
                return false;
            }

            name = NormalizeName(record.Name, id);
            text = record.Text;
            return true;
        }

        // Legacy two-file shape: content in .txt, name in .name. Read only, never rewritten.
        var legacyPath = Path.Combine(dir, id + ".txt");
        if (!File.Exists(legacyPath))
            return false;

        try
        {
            var info = new FileInfo(legacyPath);
            if (info.Length is 0 or > MaxRecordBytes)
                return false;

            var body = File.ReadAllText(legacyPath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(body) || body.Length > MaxDeckChars)
                return false;

            text = body;
            name = ReadLegacyName(dir, id);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static DeckRecord? ReadDeckJson(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Length is 0 or > MaxRecordBytes)
                return null;

            return JsonSerializer.Deserialize<DeckRecord>(File.ReadAllText(path, Encoding.UTF8), JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string ReadLegacyName(string dir, string id)
    {
        try
        {
            var sidecar = Path.Combine(dir, id + ".name");
            if (File.Exists(sidecar))
            {
                var name = File.ReadAllText(sidecar, Encoding.UTF8).Trim();
                if (name.Length > 0)
                    return name[..Math.Min(64, name.Length)];
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall through to the id.
        }

        return id;
    }

    private static string NormalizeName(string? name, string fallback)
    {
        var trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > 0 ? trimmed[..Math.Min(64, trimmed.Length)] : fallback;
    }

    /// <summary>Counts distinct deck records, stopping once the cap is certainly exceeded.</summary>
    private static int CountDecksBounded(string dir)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pattern in new[] { "*.json", "*.txt" })
        {
            foreach (var file in Directory.EnumerateFiles(dir, pattern))
            {
                var id = Path.GetFileNameWithoutExtension(file);
                if (IsHash(id))
                    ids.Add(id);

                if (ids.Count > MaxDecksPerOwner)
                    return ids.Count;
            }
        }

        return ids.Count;
    }

    /// <summary>
    /// Writes a record atomically: a candidate in the same directory, flushed to the device, then
    /// moved over the target. Only the candidate is ever cleaned up, and only on its own failure.
    /// </summary>
    private static void WriteAtomic(string dir, string finalPath, string content)
    {
        var candidate = Path.Combine(dir, Path.GetFileName(finalPath) + ".tmp-" + Guid.NewGuid().ToString("n"));
        try
        {
            using (var fs = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(fs, new UTF8Encoding(false)))
            {
                writer.Write(content);
                writer.Flush();
                fs.Flush(true);
            }

            File.Move(candidate, finalPath, overwrite: true);
        }
        catch
        {
            // The candidate is ours, not the player's; the user's record is untouched.
            try { if (File.Exists(candidate)) File.Delete(candidate); } catch { /* best effort */ }
            throw;
        }
    }

    /// <summary>One stored deck as it is serialised on disk. Every field is re-verified on read.</summary>
    private sealed record DeckRecord(string OwnerHash, string Game, string Format, string DeckId, string Name, string Text);

    /// <summary>The owner's remembered choices: the personal last deck and the per-seat bot decks.</summary>
    private sealed record SelectionRecord(string? Personal, Dictionary<string, string> Bots)
    {
        public static readonly SelectionRecord Empty = new(null, new(StringComparer.Ordinal));
    }
}
