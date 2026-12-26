// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Local held-key inspection. Uses the existing artwork renderer and an untruncated fallback.</summary>
public partial class CardZoomView : Control
{
    private Control _clip = null!, _faceFrame = null!;
    private VBoxContainer _content = null!;
    private CardFace _face = null!;
    private PanelContainer _details = null!;
    private Label _text = null!, _hint = null!, _privateNotice = null!;
    private float _pointerFraction, _pan;
    public CardView? Card => _face?.Card;
    public float PanOffset => _pan;
    public float Overflow => Math.Max(0, _content.Size.Y - _clip.Size.Y);

    public override void _Ready()
    {
        _hint = GetNode<Label>("Hint");
        _hint.AddThemeColorOverride("font_color", MatchStyle.Muted);
        _privateNotice = GetNode<Label>("PrivateNotice");
        _privateNotice.AddThemeColorOverride("font_color", MatchStyle.Gold);
        _clip = GetNode<Control>("Clip"); _content = GetNode<VBoxContainer>("Clip/Content");
        _faceFrame = GetNode<Control>("Clip/Content/CardFrame"); _face = GetNode<CardFace>("Clip/Content/CardFrame/Face");
        _details = GetNode<PanelContainer>("Clip/Content/FullRules"); _text = GetNode<Label>("Clip/Content/FullRules/Text");
        MatchStyle.AddBox(_details, "panel", MatchStyle.Panel, MatchStyle.Gold, 20);
        _text.AddThemeColorOverride("font_color", MatchStyle.Text);
        _face.SurfaceChanged += RefreshFallback;
        SetProcess(false);
    }

    public override void _ExitTree() => _face.SurfaceChanged -= RefreshFallback;

    public void ShowCard(CardView card, string fullDescription, bool privateInspection = false)
    {
        _face.SetCard(card); _text.Text = fullDescription; _privateNotice.Visible = privateInspection; RefreshFallback(); Visible = true; SetProcess(true);
    }

    private void RefreshFallback() => _details.Visible = !_face.HasCachedImage;
    public void SetPointer(float fraction) => _pointerFraction = Math.Clamp(fraction, 0, 1);
    public void SetDescription(string description) => _text.Text = description;
    public void Close()
    {
        SetProcess(false); Visible = false; _pan = 0;
        _face.SetCard(null); _text.Text = "";
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        // Allow both translated labels to wrap without covering the card or its reading endpoints.
        var headerBottom = _hint.GetRect().End.Y;
        if (_privateNotice.Visible)
        {
            _privateNotice.Position = new Vector2(_privateNotice.Position.X, headerBottom + 6);
            headerBottom = _privateNotice.GetRect().End.Y;
        }
        var top = Math.Max(64f, headerBottom + 12);
        _clip.Position = new Vector2(16, top); _clip.Size = new Vector2(Math.Max(1, Size.X - 32), Math.Max(1, Size.Y - top - 16));
        var width = Math.Min(_clip.Size.X, Math.Clamp(Size.X * .42f, 380, 720));
        var scale = width / CardFace.FaceSize.X;
        _face.Scale = Vector2.One * scale; _faceFrame.CustomMinimumSize = CardFace.FaceSize * scale;
        _content.Size = new Vector2(width, _content.GetCombinedMinimumSize().Y);
        // Reach both reading endpoints inside the window, not only at its unreachable outer edge.
        var readingFraction = Math.Clamp((_pointerFraction * Size.Y - _clip.Position.Y) / _clip.Size.Y, 0, 1);
        var target = Overflow * readingFraction;
        _pan = Mathf.Lerp(_pan, target, 1 - Mathf.Exp(-24 * (float)delta));
        _pan = Math.Clamp(_pan, 0, Overflow);
        _content.Position = new Vector2((_clip.Size.X - width) / 2, -_pan);
    }
}
