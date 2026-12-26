// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text;

namespace TCGEngine.Client.Presentation;

/// <summary>Bounded, BOM-aware deck text IO without scene-tree work or source-file writes.</summary>
public static class DeckTextFileReader
{
    public static Task<string> ReadAsync(string path, int maxChars, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChars, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxChars, int.MaxValue - 1);
        // Opening/statting a file can block too, especially on a network share.
        return Task.Run(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
            cancellationToken.ThrowIfCancellationRequested();
            if (stream.Length > maxChars * 4L + 4)
                throw new InvalidDataException("Deck file exceeds the supported byte limit.");
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true,
                bufferSize: 4096, leaveOpen: true);
            var buffer = new char[Math.Min(4096, maxChars + 1)];
            var text = new StringBuilder(Math.Min(4096, maxChars));
            while (true)
            {
                var available = Math.Min(buffer.Length, maxChars - text.Length + 1);
                var read = await reader.ReadAsync(buffer.AsMemory(0, available), cancellationToken).ConfigureAwait(false);
                if (read == 0) return text.ToString();
                if (read > maxChars - text.Length)
                    throw new InvalidDataException("Deck text exceeds the supported character limit.");
                text.Append(buffer, 0, read);
            }
        }, cancellationToken);
    }
}
