// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The version of a VCard copy on its face: the picture of that version where it is stored, and its light.
/// </summary>
/// <remarks>
/// <para>
/// <b>On screen the light draws the print.</b> A layer behind the face draws edge, print and light in one pass; the live
/// level, the chips and the selection rim are drawn by the face over it, so no light ever covers them.
/// </para>
/// <para>
/// <b>On the table the face stays as it is.</b> Its picture is a texture drawn once; the card's body lays the light over it
/// in its material (CardActor3D.VCardHolo), told by <see cref="HoloChanged"/>.
/// </para>
/// </remarks>
public partial class CardFace
{
    private Control? _holoBack;
    private VCardHoloLight? _holo;
    private (VCardHoloLook Look, bool Screen, CardDisplayMode Mode, bool Turned, int Level, bool Still, Texture2D? Print) _holoState;
    private (long Id, string Name, string Number, string Finish) _holoCard;
    private (CardView? Card, bool Revealed, int Level, int Quality) _holoAsked;
    private VCardHoloLook _holoAnswer;
    private (CardView? Card, CardImageKey Usual, CardImageKey? Own) _versionPicture;

    /// <summary>The light of this face changed; for a body that draws it on the table.</summary>
    internal event Action? HoloChanged;

    /// <summary>The light the shown card has here and now; none for a back, a face-down card and an ordinary copy.</summary>
    internal VCardHoloLook HoloLook => _holoState.Look;
    internal VCardHoloLight? HoloLight => _holo is { Visible: true } ? _holo : null;

    /// <summary>Edge and print come from the layer behind this face, so the face does not draw them.</summary>
    private bool HoloDrawsPrint { get; set; }

    /// <summary>The version's name for the large card; empty for an ordinary copy.</summary>
    private string VCardVersionName => VCardHoloLooks.Name(Card?.Finish, key => UiLocalization.Text(key));

    /// <summary>Brings the light in line with the card, the settings and the picture. True when this is a VCard face.</summary>
    private bool SyncVCardHolo()
    {
        SharpenPrint(IsVCardFace && HasCachedImage);
        if (!IsVCardFace) { if (_holoState.Look != VCardHoloLook.None) SetHolo(default); return false; }
        // Asked every frame, answered from the card only when the card or a setting is another one.
        var asked = (Card, Revealed, VCardHoloSettings.Level, VCardHoloSettings.Quality);
        if (!ReferenceEquals(asked.Card, _holoAsked.Card) || asked.Revealed != _holoAsked.Revealed || asked.Level != _holoAsked.Level || asked.Quality != _holoAsked.Quality)
        { _holoAsked = asked; _holoAnswer = VCardHoloLooks.Of(Card, Revealed, asked.Level, asked.Quality); }
        var look = _holoAnswer;
        var screen = IsInsideTree() && GetViewport() is not SubViewport;
        SetHolo(look == VCardHoloLook.None ? default
            : (look, screen, DisplayMode, Turned, VCardHoloSettings.Level, VCardHoloSettings.Still, screen ? CachedImage : null));
        return true;
    }

    private bool _printSharp;

    private void SharpenPrint(bool sharp)
    {
        if (_printSharp == sharp) return;
        _printSharp = sharp; Material = sharp ? VCardHoloSettings.Print : null;
    }

    private void SetHolo((VCardHoloLook Look, bool Screen, CardDisplayMode Mode, bool Turned, int Level, bool Still, Texture2D? Print) state)
    {
        var card = Revealed && Card is { } shown ? (shown.Id.Value, shown.Name, shown.CollectorNumber, shown.Finish ?? "") : default;
        var other = card != _holoCard; _holoCard = card;
        if (state == _holoState)
        {
            if (other && state.Screen) _holo?.Glint();
            return;
        }
        var began = _holoState.Look != state.Look;
        _holoState = state;
        HoloDrawsPrint = false;
        if (state.Look != VCardHoloLook.None && state.Screen && IsInsideTree())
        {
            if (_holoBack is null)
            {
                _holoBack = new Control { Name = "VCardHolo", MouseFilter = MouseFilterEnum.Ignore };
                _holoBack.Draw += DrawHoloBack;
                _holo = new VCardHoloLight { Name = "Light" };
                _holoBack.AddChild(_holo); AddChild(_holoBack);
            }
            var whole = new Rect2(Vector2.Zero, RenderSize);
            var printed = state.Print is not null && state.Mode == CardDisplayMode.Full;
            _holoBack.ShowBehindParent = printed;
            // Without a picture the light lies over the drawn upper part of the face, above its name.
            var area = printed ? whole : state.Mode == CardDisplayMode.Full ? new Rect2(3, 44, 234, 112) : new Rect2(3, 60, 234, 92);
            HoloDrawsPrint = _holo!.Show(state.Look, area, printed ? state.Print : null,
                printed ? VCardPrintRegion(state.Print!, whole) : default, printed ? new Vector2(.095f, .70f) : new Vector2(-.1f, 1.1f)) && printed;
            _holoBack.Visible = true; _holoBack.QueueRedraw();
            if (other || began) _holo.Glint();
        }
        else if (_holoBack is not null) { _holoBack.Visible = false; _holo!.Show(VCardHoloLook.None, default, null, default, default); }
        QueueRedraw();
        HoloChanged?.Invoke();
    }

    private void DrawHoloBack()
    {
        if (!HoloDrawsPrint || _holoBack is null) return;
        _holoBack.DrawStyleBox(_edge, new Rect2(new Vector2(-3, -3), RenderSize + new Vector2(6, 10)));
        _holoBack.DrawRect(new Rect2(Vector2.Zero, RenderSize), VCardStageStyle.Navy);
    }

    /// <summary>The part of a print that fills the card: a print is a hair narrower, so a sliver of its rim goes above and below.</summary>
    internal static Rect2 VCardPrintRegion(Texture2D print, Rect2 whole)
    {
        var size = print.GetSize();
        var height = Math.Min(size.Y, size.X * whole.Size.Y / whole.Size.X);
        var width = Math.Min(size.X, size.Y * whole.Size.X / whole.Size.Y);
        return new Rect2((size.X - width) / 2, (size.Y - height) / 2, width, height);
    }

    /// <summary>
    /// The picture this copy asks for: its version's own, and the card's usual one while that is not stored.
    /// </summary>
    private CardImageKey? VCardVersionPicture(string? game, CardImageKey? key)
    {
        if (game != "vcard" || key is not { } usual || !Revealed || Card is not { Finish.Length: > 0 }) return key;
        if (!ReferenceEquals(_versionPicture.Card, Card) || _versionPicture.Usual != usual)
            _versionPicture = (Card, usual, VCardVersions.ImageNumber(usual.CollectorNumber, Card.Finish) is { } number ? usual with { CollectorNumber = number } : null);
        if (_versionPicture.Own is not { } own) return key;
        if (_artworkEntry is { HasReadResult: true, Texture: null } entry && entry.Key == own) VCardHoloSettings.NoteMissing(own);
        return VCardHoloSettings.IsMissing(own) ? key : own;
    }
}
