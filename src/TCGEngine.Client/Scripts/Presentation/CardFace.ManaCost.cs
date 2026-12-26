// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    internal string RenderedManaCost { get; private set; } = "";
    internal Rect2 RenderedManaCostBounds { get; private set; }
    private bool _hasManaAssets;
    private string? _parsedManaCost;
    private string[] _manaSymbols = Array.Empty<string>();
    private bool HasPrintedManaCost => false;

    private float DrawManaCost(Font font, Vector2 baseline, float titleWidth)
    {
        RenderedManaCost = ""; RenderedManaCostBounds = default;
        if (!HasPrintedManaCost) return 0;
        var raw = Card!.PrintedManaCost!;
        if (_parsedManaCost != raw) { _parsedManaCost = raw; _manaSymbols = ParseCostSymbols(raw); }
        if (_manaSymbols.Length == 0) return 0;
        if (!_hasManaAssets) { ManaSymbolAssets.Acquire(); _hasManaAssets = true; }
        var preferred = DisplayMode == CardDisplayMode.Full ? 16f : 19f;
        var diameter = Math.Min(preferred, 150f / _manaSymbols.Length - 1f);
        if (diameter < 9) return 0;
        // Validate every glyph before drawing anything, so an unsupported token cannot leave half a cost.
        foreach (var symbol in _manaSymbols)
            if (ManaSymbolAssets.Get(symbol) is null && font.GetStringSize(symbol[1..^1], fontSize: 10).X > diameter - 2) return 0;
        var span = _manaSymbols.Length * (diameter + 1) - 1;
        var top = baseline.Y - preferred + 2;
        var left = baseline.X + titleWidth - span;
        var x = left;
        foreach (var symbol in _manaSymbols)
        {
            var box = new Rect2(x, top, diameter, diameter);
            DrawCircle(box.GetCenter() + new Vector2(.5f, 1), diameter / 2 + .5f, new Color(0, 0, 0, .5f));
            if (ManaSymbolAssets.Get(symbol) is { } texture) DrawTextureRect(texture, box, false);
            else
            {
                DrawCircle(box.GetCenter(), diameter / 2, new Color("c8c4bc"));
                DrawString(font, new Vector2(x + 1, top + diameter - 3), symbol[1..^1], HorizontalAlignment.Center, diameter - 2, 10, MatchStyle.Ink);
            }
            x += diameter + 1;
        }
        RenderedManaCost = raw;
        RenderedManaCostBounds = new Rect2(left, top, span, diameter);
        return span + 6;
    }

    internal static string[] ParseCostSymbols(string text)
    {
        if (text.Length > 512) return Array.Empty<string>();
        var result = new List<string>();
        for (var i = 0; i < text.Length;)
        {
            if (char.IsWhiteSpace(text[i])) { i++; continue; }
            if (text[i] != '{') return Array.Empty<string>();
            var end = text.IndexOf('}', i + 1);
            if (end < 0 || end == i + 1 || end - i > 16) return Array.Empty<string>();
            var token = text[(i + 1)..end];
            if (token.Any(c => char.IsControl(c) || c is '{' or '}')) return Array.Empty<string>();
            result.Add(text[i..(end + 1)]); i = end + 1;
        }
        return result.ToArray();
    }
}
