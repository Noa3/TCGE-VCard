// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the deck workshop keeps between two visits: which of the player's lists each draft is built by, and the
/// display choices of a game's own workshop panels.
/// </summary>
/// <remarks>
/// A convenience and nothing more. The file names a list by its file name; whether that list still exists and
/// what it says is read from the list folder when the workshop opens. A file that cannot be read is treated as
/// empty, and the next choice replaces it.
/// </remarks>
public sealed class DeckWorkshopMemory
{
    private readonly string? _path;
    private readonly Dictionary<string, string> _lists = new(StringComparer.Ordinal);


    /// <param name="path">Where to keep the choices; <c>null</c> keeps them for this visit only.</param>
    public DeckWorkshopMemory(string? path)
    {
        _path = string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);
        if (_path is null || !File.Exists(_path)) return;
        try
        {
            if (new FileInfo(_path).Length > 1 << 20) return;
            using var document = JsonDocument.Parse(File.ReadAllText(_path));
            if (document.RootElement.ValueKind != JsonValueKind.Object) return;
            if (!document.RootElement.TryGetProperty("lists", out var lists) || lists.ValueKind != JsonValueKind.Object) return;
            foreach (var entry in lists.EnumerateObject())
                if (entry.Value.ValueKind == JsonValueKind.String && entry.Value.GetString() is { Length: > 0 } file)
                    _lists[entry.Name] = file;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            _lists.Clear();
        }
    }

    /// <summary>The file name of the list chosen for a game and format, or <c>null</c>.</summary>
    public string? ListFor(string context) => _lists.GetValueOrDefault(context);

    /// <summary>Remembers the list chosen for a game and format; <c>null</c> forgets it.</summary>
    /// <returns>False when the choice could not be written; it still holds for this visit.</returns>
    public bool SetList(string context, string? fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(context);
        if (string.IsNullOrEmpty(fileName))
        {
            if (!_lists.Remove(context)) return true;
        }
        else
        {
            if (_lists.GetValueOrDefault(context) == fileName) return true;
            _lists[context] = fileName;
        }
        return Write();
    }


    private bool Write()
    {
        if (_path is null) return true;
        try
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                writer.WriteStartObject();
                writer.WriteStartObject("lists");
                foreach (var (key, file) in _lists.OrderBy(entry => entry.Key, StringComparer.Ordinal)) writer.WriteString(key, file);
                writer.WriteEndObject();
                writer.WriteEndObject();
            }
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            DeckFileWriter.Write(_path, Encoding.UTF8.GetString(stream.ToArray()) + "\n");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
