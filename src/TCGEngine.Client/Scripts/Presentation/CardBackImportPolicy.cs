// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Buffers.Binary;

namespace TCGEngine.Client.Presentation;

/// <summary>Bound the local decoder and discard metadata before loading explicitly selected artwork.</summary>
public static class CardBackImportPolicy
{
    public const int MaxPngBytes = 4 * 1024 * 1024;
    public const int MaxDimension = 2048;
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

    public static byte[] SanitizePng(byte[] png)
    {
        if (png.Length < 45 || png.Length > MaxPngBytes || !png.AsSpan(0, 8).SequenceEqual(Signature))
            throw new InvalidDataException("card_back_import.not_png");
        using var clean = new MemoryStream();
        clean.Write(Signature);
        var pos = 8;
        var hasData = false;
        while (pos <= png.Length - 12)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(pos, 4));
            if (length > png.Length - pos - 12) throw new InvalidDataException("card_back_import.incomplete");
            var type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            var size = checked((int)length + 12);
            if (pos == 8)
            {
                if (type != "IHDR" || length != 13) throw new InvalidDataException("card_back_import.header_missing");
                var width = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(pos + 8, 4));
                var height = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(pos + 12, 4));
                if (width is < 16 or > MaxDimension || height is < 16 or > MaxDimension)
                    throw new InvalidDataException("card_back_import.bad_dimensions");
                if (png[pos + 16] != 8)
                    throw new InvalidDataException("card_back_import.bad_bit_depth");
                clean.Write(png, pos, size);
            }
            else if (type == "IHDR" || type is "acTL" or "fcTL" or "fdAT")
                throw new InvalidDataException("card_back_import.animation_or_duplicate_header");
            else if (type is "PLTE" or "tRNS" or "IDAT" or "IEND")
                clean.Write(png, pos, size);
            else if (type.Length != 4 || type[0] is >= 'A' and <= 'Z')
                throw new InvalidDataException("card_back_import.unsupported_structure");
            if (type == "IDAT") hasData = true;
            pos += size;
            if (type == "IEND")
            {
                if (!hasData || length != 0 || pos != png.Length)
                    throw new InvalidDataException("card_back_import.invalid_end");
                return clean.ToArray();
            }
        }
        throw new InvalidDataException("card_back_import.missing_end");
    }
}
