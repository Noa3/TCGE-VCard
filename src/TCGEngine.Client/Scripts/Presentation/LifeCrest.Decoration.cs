// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class LifeCrest
{
    private CanvasItem _fallbackGlass = null!, _fallbackFrame = null!, _fallbackSigil = null!;

    // Swap only the backing. Score, delta and the disconnect badge stay live HUD children.
    internal void SetPhysicalBacking(bool physical)
    {
        if (_fallbackFrame.Visible == !physical) return;
        _fallbackGlass.Visible = _fallbackFrame.Visible = _fallbackSigil.Visible = !physical;
    }

    private string _dressed = "";

    /// <summary>A look with a ring of its own (<c>Assets/UI/life-crest-&lt;look&gt;.png</c>) shows it, the score in its middle.</summary>
    private void Dress()
    {
        var look = UiLook.Now.Id;
        if (_dressed == look) return;
        _dressed = look;
        var path = $"res://Assets/UI/life-crest-{look}.png"; var own = ResourceLoader.Exists(path);
        ((TextureRect)_fallbackFrame).Texture = own ? GD.Load<Texture2D>(path) : _frameTexture;
        _fallbackSigil.Modulate = own ? Colors.Transparent : Colors.White;
        _score.Position = new Vector2(25, own ? 34 : 56);
    }

    private void AddCrestSigil()
    {
        var decoration = new Control { Name = "Sigil", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(166,112) };
        _fallbackSigil = decoration; AddChild(decoration);
        decoration.Draw += () => {
            var gold = new Color("d3b67a"); var c = new Vector2(83,35);
            decoration.DrawPolyline(new[] { c+new Vector2(0,-19),c+new Vector2(10,0),c+new Vector2(0,16),c+new Vector2(-10,0),c+new Vector2(0,-19) },gold,1.25f,true);
            decoration.DrawPolyline(new[] { c+new Vector2(-18,-2),c+new Vector2(-12,12),c+new Vector2(0,20),c+new Vector2(12,12),c+new Vector2(18,-2) },gold,1.2f,true);
            decoration.DrawLine(c+new Vector2(0,-23),c+new Vector2(0,23),gold,1,true);
            // Recessed counter in the lower part of the emblem, not a second player avatar.
            decoration.DrawCircle(new Vector2(83,80),28,new Color("101a1e"));
            decoration.DrawArc(new Vector2(83,80),28,0,Mathf.Tau,64,gold.Darkened(.15f),2,true);
        };
    }
}
