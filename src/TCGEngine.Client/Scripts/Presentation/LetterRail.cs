// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The alphabet beside a long list of cards: a press on a letter, or a finger drawn along them, brings the list to the first
/// card of that letter. The letter under the pointer is shown large beside the rail, where a thumb does not hide it.
/// </summary>
internal sealed partial class LetterRail : Control
{
    private IReadOnlyList<(string Letter, int First)> _letters = Array.Empty<(string, int)>();
    private int _current, _held = -1;

    /// <summary>The first card of the letter that was chosen.</summary>
    internal event Action<int>? Chosen;

    public LetterRail()
    {
        CustomMinimumSize = new Vector2(DeviceUi.IsMobile ? 40 : 26, 0);
        MouseDefaultCursorShape = CursorShape.PointingHand; ZIndex = 4;
    }

    /// <summary>The marks of the list that is shown. A list of one or two letters is short enough without a rail.</summary>
    internal void Show(IReadOnlyList<(string Letter, int First)> letters)
    {
        _letters = letters; _held = -1; _current = 0;
        Visible = letters.Count > 2; QueueRedraw();
    }

    /// <summary>The first card in sight; its letter is marked.</summary>
    internal void Follow(int card)
    {
        var mark = CardListLetters.MarkOf(_letters, card);
        if (mark == _current) return;
        _current = mark; QueueRedraw();
    }

    private float Pitch => _letters.Count == 0 ? 0 : (Size.Y - 8) / _letters.Count;

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
                if (press.Pressed) Choose(press.Position.Y); else { _held = -1; QueueRedraw(); }
                AcceptEvent(); break;
            case InputEventMouseMotion motion when _held >= 0:
                if ((motion.ButtonMask & MouseButtonMask.Left) == 0) { _held = -1; QueueRedraw(); }
                else Choose(motion.Position.Y);
                AcceptEvent(); break;
        }
    }

    private void Choose(float y)
    {
        if (_letters.Count == 0) return;
        var mark = Math.Clamp((int)((y - 4) / Pitch), 0, _letters.Count - 1);
        if (mark == _held) return;
        _held = _current = mark; QueueRedraw();
        Chosen?.Invoke(_letters[mark].First);
    }

    public override void _Draw()
    {
        if (_letters.Count == 0) return;
        var font = GetThemeFont("font");
        DrawRect(new Rect2(Vector2.Zero, Size), UiLook.Colors.Recess with { A = .55f });
        // On a low window not every letter has room: the ones left out are a dot, and still answer.
        var size = Math.Clamp((int)(Pitch * .82f), 10, DeviceUi.IsMobile ? 18 : 14);
        var every = Math.Max(1, (int)MathF.Ceiling((size + 1) / Pitch));
        for (var i = 0; i < _letters.Count; i++)
        {
            var middle = 4 + (i + .5f) * Pitch;
            var tone = i == _current ? MatchStyle.Gold : MatchStyle.Text with { A = .78f };
            if (i != _current && (i % every != 0 || Math.Abs(i - _current) < every)) DrawCircle(new Vector2(Size.X / 2, middle), 1.5f, tone with { A = .6f });
            else DrawString(font, new Vector2(0, middle + size * .36f), _letters[i].Letter, HorizontalAlignment.Center, Size.X, size, tone);
        }
        if (_held < 0) return;
        const float bubble = 76;
        var box = new Rect2(-bubble - 18, Math.Clamp(4 + (_held + .5f) * Pitch - bubble / 2, 0, Math.Max(0, Size.Y - bubble)), bubble, bubble);
        var frame = new StyleBoxFlat { BgColor = UiLook.Colors.Recess, BorderColor = MatchStyle.Gold };
        frame.SetBorderWidthAll(3); frame.SetCornerRadiusAll(14);
        DrawStyleBox(frame, box);
        DrawString(DeckCardPaint.Bold(this), box.Position + new Vector2(0, bubble * .7f), _letters[_held].Letter, HorizontalAlignment.Center, bubble, 46, MatchStyle.Text);
    }
}
