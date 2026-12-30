// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;
using System.Text;

namespace TCGEngine.Server;

/// <summary>A word list as its file holds it: sections of one entry per line (format described in <c>blocked-words.txt</c>).</summary>
public sealed class WordList
{
    public const int MaxEntries = 20000;
    public const int MaxEntryLength = 64;
    public const int MaxBytes = 1 << 20;

    private static readonly Lazy<WordList> ShippedList = new(() =>
    {
        using var stream = typeof(WordList).Assembly.GetManifestResourceStream("blocked-words.txt")
            ?? throw new InvalidOperationException("The shipped word list is missing from the program.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(reader.ReadToEnd());
    });

    public static WordList Shipped => ShippedList.Value;

    public List<(WordLevel Level, string Raw)> Entries { get; } = new();
    public List<string> Allow { get; } = new();
    /// <summary>Words that make a name look like staff.</summary>
    public List<string> Reserved { get; } = new();

    /// <summary>Reads a list. A bad file is refused whole with a <see cref="FormatException"/> that names line numbers only.</summary>
    public static WordList Parse(string text)
    {
        if (Encoding.UTF8.GetByteCount(text) > MaxBytes) throw new FormatException("The file is longer than 1 MiB.");
        var list = new WordList();
        var problems = new List<string>();
        var section = WordLevel.Block;
        var allow = false; var reserved = false;
        var number = 0;
        foreach (var line in text.Split('\n'))
        {
            number++;
            var entry = line.Trim().TrimStart('\uFEFF').Trim();
            if (entry.Length == 0 || entry[0] == '#') continue;
            if (entry[0] == '[')
            {
                allow = reserved = false;
                switch (entry.ToLowerInvariant())
                {
                    case "[block]": section = WordLevel.Block; break;
                    case "[mask]": section = WordLevel.Mask; break;
                    case "[name]": section = WordLevel.Name; break;
                    case "[reserved]": reserved = true; break;
                    case "[allow]": allow = true; break;
                    default: problems.Add($"line {number}: unknown section"); break;
                }
                continue;
            }
            if (entry.Length > MaxEntryLength) { problems.Add($"line {number}: longer than {MaxEntryLength} characters"); continue; }
            if (entry.Any(char.IsControl)) { problems.Add($"line {number}: control character"); continue; }
            if (Folding.Fold(entry.Trim('*'), false).Count == 0) { problems.Add($"line {number}: no letters"); continue; }
            if (allow) list.Allow.Add(entry);
            else if (reserved) list.Reserved.Add(entry);
            else list.Entries.Add((section, entry));
            if (list.Entries.Count + list.Allow.Count + list.Reserved.Count > MaxEntries)
                throw new FormatException($"More than {MaxEntries} entries.");
        }
        if (problems.Count > 0)
            throw new FormatException(string.Join("; ", problems.Take(5)) + (problems.Count > 5 ? $"; and {problems.Count - 5} more" : ""));
        return list;
    }
}

/// <summary>
/// The operator's own word list as a file that is read again when it changes, so a word can be added while the server runs.
/// </summary>
/// <remarks>
/// The same pattern as <see cref="CertificateFiles"/>: the file is looked at most once a minute, a file that is broken (cannot be
/// read, has an unknown section, is far too large) leaves the last good list in use, and that is told once, not on every look. What
/// is told never holds a word from the file, only line numbers.
/// </remarks>
public sealed class WordListFiles
{
    public static readonly TimeSpan Rest = TimeSpan.FromMinutes(1);

    private readonly string? _file;
    private readonly TimeProvider _time;
    private readonly Action<string> _tell;
    private readonly object _looking = new();
    private volatile TextPolicy _current;
    private byte[] _seen = Array.Empty<byte>();
    private string? _toldFailure;
    private DateTimeOffset _next;

    /// <param name="file">The operator's list, or null for the shipped one alone.</param>
    /// <exception cref="IOException">The file cannot be read at the start.</exception>
    /// <exception cref="FormatException">The file is not a word list.</exception>
    public WordListFiles(string? file, Action<string>? tell = null, TimeProvider? time = null)
    {
        _file = file; _tell = tell ?? (_ => { }); _time = time ?? TimeProvider.System;
        if (file is null) _current = TextPolicy.Shipped;
        else
        {
            var bytes = File.ReadAllBytes(file);
            _seen = SHA256.HashData(bytes);
            _current = Build(bytes);
        }
        _next = _time.GetUtcNow() + Rest;
    }

    /// <summary>The list for the next message. Cheap: the file is only looked at once the rest is over.</summary>
    public TextPolicy Current { get { Look(); return _current; } }

    /// <summary>Makes this the list that <see cref="TextPolicy.Active"/> answers with.</summary>
    public void Install() => TextPolicy.Use(this);

    private static TextPolicy Build(byte[] bytes) =>
        TextPolicy.Parse(WordList.Parse(new UTF8Encoding(false, true).GetString(bytes)));

    private void Look()
    {
        if (_file is null || _time.GetUtcNow() < _next || !Monitor.TryEnter(_looking)) return;
        try
        {
            if (_time.GetUtcNow() < _next) return;
            _next = _time.GetUtcNow() + Rest;
            byte[] bytes;
            try { bytes = File.ReadAllBytes(_file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Complain("it cannot be read"); return; }
            var mark = SHA256.HashData(bytes);
            if (mark.AsSpan().SequenceEqual(_seen)) { _toldFailure = null; return; }
            try { _current = Build(bytes); }
            catch (Exception ex) when (ex is FormatException or DecoderFallbackException or ArgumentException)
            {
                // The mark is kept as seen only for a good file: a broken one is looked at again after the rest, and told once.
                Complain(ex is FormatException ? ex.Message : "it is not valid UTF-8", Convert.ToHexString(mark));
                return;
            }
            _seen = mark; _toldFailure = null;
            _tell($"The list of blocked words was read again and is in use ({_current.EntryCount} entries).");
        }
        finally { Monitor.Exit(_looking); }
    }

    private void Complain(string detail, string? mark = null)
    {
        var key = mark ?? detail;
        if (_toldFailure == key) return;
        _toldFailure = key;
        _tell($"The list of blocked words could not be used ({detail}); the server goes on with the one it has.");
    }
}
