// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Buffers.Binary;
using System.Text.Json;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Read-only, bounded cache lookup. Manifest paths are never trusted as file destinations.</summary>
internal sealed class CardArtworkFiles
{
    internal const int MaximumFileBytes = 16 * 1024 * 1024;
    private const int MaximumManifestBytes = 8 * 1024 * 1024;
    private sealed record Row(string CardName, string SetCode, string CollectorNumber)
    {
        public string Finish { get; init; } = "";
        public string? FoilTreatment { get; init; }
        public string ArtLayout { get; init; } = "";
        public bool Textless { get; init; }
        public string Artist { get; init; } = "";
    }
    internal sealed record Presentation(string Finish = "", string FoilTreatment = "", string ArtLayout = "", bool Textless = false, string Artist = "");
    private readonly Dictionary<string, (DateTime Stamp, long Length, Row[] Rows)> _manifests = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    internal static bool ShouldRefresh(CardImageKey wanted, CardImageKey saved) =>
        string.Equals(wanted.CardName, saved.CardName, StringComparison.OrdinalIgnoreCase)
        // Only completely name-only reads depend on the manifest's cross-printing uniqueness.
        && ((string.IsNullOrEmpty(wanted.SetCode) && string.IsNullOrEmpty(wanted.CollectorNumber))
            || (string.Equals(wanted.SetCode, saved.SetCode, StringComparison.OrdinalIgnoreCase)
                && string.Equals(wanted.CollectorNumber, saved.CollectorNumber, StringComparison.Ordinal)));

    internal byte[]? Read(string gameRoot, CardImageKey wanted)
    {
        try
        {
            var key = wanted;
            if (string.IsNullOrEmpty(wanted.SetCode) && string.IsNullOrEmpty(wanted.CollectorNumber))
            {
                // Legacy views or catalogue entries can lack printing metadata. Never pick arbitrarily
                // between editions; only an unambiguous local entry can supply cosmetic art.
                Row[] matches;
                lock (_gate)
                    matches = Rows(gameRoot).Where(r => string.Equals(r.CardName, wanted.CardName, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                if (matches.Length != 1) return null;
                key = new CardImageKey(matches[0].CardName, matches[0].SetCode, matches[0].CollectorNumber);
            }
            var path = Path.Combine(gameRoot, key.Key + ".png");
            if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return null;
            var bytes = ReadBounded(path, MaximumFileBytes);
            return UsablePng(bytes) ? bytes : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        { return null; }
    }

    internal string ReadFinish(string gameRoot, CardImageKey wanted) => ReadPresentation(gameRoot, wanted).Finish;

    internal Presentation ReadPresentation(string gameRoot, CardImageKey wanted)
    {
        // A name-only image fallback does not establish which printing the actual card uses.
        if (string.IsNullOrWhiteSpace(wanted.SetCode) || string.IsNullOrWhiteSpace(wanted.CollectorNumber)) return new();
        try
        {
            lock (_gate)
            {
                var matches = Rows(gameRoot).Where(r => string.Equals(r.CardName, wanted.CardName, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(r.SetCode, wanted.SetCode, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(r.CollectorNumber, wanted.CollectorNumber, StringComparison.Ordinal)).Take(2).ToArray();
                if (matches.Length != 1) return new();
                var row = matches[0];
                var finish = CardFinish.Sanitize(row.Finish);
                return new Presentation(finish, CardFoilTreatment.Sanitize(row.FoilTreatment, finish),
                    row.ArtLayout is "normal" or "full-art" or "special" ? row.ArtLayout : "", row.Textless, CardImageStore.SanitizeArtist(row.Artist));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        { return new(); }
    }

    private Row[] Rows(string root)
    {
        var path = Path.Combine(root, "manifest.json");
        var info = new FileInfo(path);
        if (!info.Exists || info.Length > MaximumManifestBytes) return Array.Empty<Row>();
        if (_manifests.TryGetValue(root, out var previous) && previous.Stamp == info.LastWriteTimeUtc && previous.Length == info.Length)
            return previous.Rows;
        var rows = JsonSerializer.Deserialize<Row[]>(ReadBounded(path, MaximumManifestBytes)) ?? Array.Empty<Row>();
        rows = rows.Where(r => r is not null && r.CardName is not null && r.SetCode is not null && r.CollectorNumber is not null).ToArray();
        _manifests[root] = (info.LastWriteTimeUtc, info.Length, rows);
        return rows;
    }

    private static byte[] ReadBounded(string path, int limit)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > limit) throw new InvalidDataException("Artwork exceeds the local read budget.");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    internal static bool UsablePng(byte[] bytes)
    {
        if (bytes.Length < 33 || !CardImage.IsPng(bytes) || bytes[12] != 'I' || bytes[13] != 'H' || bytes[14] != 'D' || bytes[15] != 'R') return false;
        var width = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20, 4));
        // Bound decompressed memory before entering the native decoder.
        return width is > 0 and <= 4096 && height is > 0 and <= 4096 && (long)width * height <= 8 * 1024 * 1024;
    }
}
