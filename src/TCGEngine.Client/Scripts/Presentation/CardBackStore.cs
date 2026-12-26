// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Server;
using IOFile = System.IO.File;

namespace TCGEngine.Client.Presentation;

public static class CardBackStore
{
    private static string SavePath => ProjectSettings.GlobalizePath(OS.GetCmdlineUserArgs().Any(a => a is "--visual-check" or "--card-view-check" or "--card-back-check")
        ? "user://card-back-check.rgb" : "user://card-back.rgb");

    public static byte[]? Load()
    {
        if (!IOFile.Exists(SavePath)) return null;
        using var file = IOFile.OpenRead(SavePath);
        if (file.Length != CardBackPixels.ByteCount)
            throw new InvalidDataException("card_back_store.corrupted");
        var bytes = new byte[CardBackPixels.ByteCount];
        file.ReadExactly(bytes);
        return bytes;
    }

    public static void Save(byte[]? rgb)
    {
        if (rgb is not null && !CardBackPixels.IsValid(rgb)) throw new InvalidDataException("card_back_store.invalid_pixels");
        var path = SavePath;
        if (rgb is null) { if (IOFile.Exists(path)) IOFile.Delete(path); return; }
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None))
            {
                stream.Write(rgb);
                stream.Flush(true);
            }
            IOFile.Move(temporary, path, true);
        }
        finally { if (IOFile.Exists(temporary)) IOFile.Delete(temporary); }
    }

    public static byte[] ImportPng(string path)
    {
        using var file = IOFile.OpenRead(path);
        if (file.Length > CardBackImportPolicy.MaxPngBytes) throw new InvalidDataException("card_back_store.too_large");
        var bytes = new byte[checked((int)file.Length)];
        file.ReadExactly(bytes);
        using var image = new Image();
        var error = image.LoadPngFromBuffer(CardBackImportPolicy.SanitizePng(bytes));
        if (error != Error.Ok || image.IsEmpty()) throw new InvalidDataException("card_back_store.unreadable");
        image.Convert(Image.Format.Rgba8);
        var scale = Math.Min((double)CardBackPixels.Width / image.GetWidth(), (double)CardBackPixels.Height / image.GetHeight());
        image.Resize(Math.Max(1, (int)Math.Round(image.GetWidth() * scale)),
            Math.Max(1, (int)Math.Round(image.GetHeight() * scale)), Image.Interpolation.Lanczos);
        using var canvas = Image.CreateEmpty(CardBackPixels.Width, CardBackPixels.Height, false, Image.Format.Rgba8);
        canvas.Fill(new Color("111b2a"));
        canvas.BlendRect(image, new Rect2I(0, 0, image.GetWidth(), image.GetHeight()),
            new Vector2I((CardBackPixels.Width - image.GetWidth()) / 2, (CardBackPixels.Height - image.GetHeight()) / 2));
        canvas.Convert(Image.Format.Rgb8);
        return canvas.GetData();
    }

    public static ImageTexture Texture(byte[] rgb)
    {
        if (!CardBackPixels.IsValid(rgb)) throw new InvalidDataException("card_back_store.invalid_pixels");
        using var image = Image.CreateFromData(CardBackPixels.Width, CardBackPixels.Height, false, Image.Format.Rgb8, rgb);
        return ImageTexture.CreateFromImage(image);
    }
}
