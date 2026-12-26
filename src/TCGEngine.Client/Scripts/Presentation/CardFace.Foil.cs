// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private CardFoilOverlay? _foilOverlay;
    private (string Finish, bool Animated, CardDisplayMode Mode, Rect2 ProtectedImage) _foilState;
    private (string SetCode, string Number, string Finish, string Drawn, string Named) _chosen = ("\0", "", "", "", "");

    /// <summary>
    /// The name of the foil this face shows: a chosen copy's treatment where the table names it, otherwise the finish
    /// itself ("Foil", "Etched foil") - never a treatment the printing does not have (a rainbow or neon-ink foil is
    /// drawn in the plain foil look, but not called a traditional foil).
    /// </summary>
    internal string FoilLabel => !Revealed || Card is null ? ""
        : IsVCardFace ? VCardVersionName
        : Card.Finish is { } chosen ? ChosenLabel(Card, chosen)
        : TreatmentName(_artworkEntry?.FoilTreatment);

    /// <summary>A treatment's name in the player's language (<see cref="CardFoilLabels"/>).</summary>
    internal static string TreatmentName(string? treatment) => CardFoilLabels.Name(treatment, key => UiLocalization.Text(key));

    private string ChosenLabel(CardView card, string chosen)
    {
        var finish = CardFinish.Sanitize(chosen);
        if (finish.Length == 0) return "";
        var named = Chosen(card, finish).Named;
        return named.Length > 0 ? TreatmentName(named) : UiLocalization.Text(DeckBuilderScreen.FinishKey(finish));
    }

    /// <summary>
    /// The foil treatment this face draws, or empty for none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The copy, where the view says which copy this is.</b> A server that knows finishes sends each disclosed
    /// card's finish (<see cref="CardView.Finish"/>): empty for an ordinary copy, foil or etched where the seat that
    /// owns it picked one for its deck. Every player sees the same, and the treatment is the one that printing's
    /// foil has (the game module's finish table).
    /// </para>
    /// <para>
    /// <b>The picture, where it does not.</b> A view without a finish (an older server, a module's own projection,
    /// the earlier workshop arrangement) keeps what this face always did: the treatment the card picture's record
    /// gives the printing, and only when that picture is on disk.
    /// </para>
    /// </remarks>
    private string FoilTreatmentShown()
    {
        if (Card is not { } card) return "";
        if (card.Finish is { } chosen)
            return chosen.Length == 0 ? "" : Chosen(card, chosen).Drawn;
        return "";
    }

    /// <summary>
    /// The treatment a copy with this finish is drawn with, and the one the table names for it (empty where it names
    /// none). Remembered for the face's printing and finish: <see cref="SyncFoil"/> asks every frame.
    /// </summary>
    private (string Drawn, string Named) Chosen(CardView card, string finish)
    {
        if (_chosen.SetCode != card.SetCode || _chosen.Number != card.CollectorNumber || _chosen.Finish != finish)
        {
            var printing = new CardDefinition { Id = card.Name, Name = card.Name, SetCode = card.SetCode, CollectorNumber = card.CollectorNumber };
            var named = "";
            // A special foil the table has no name for, or a printing this client's table does not know although the
            // server sent a finish: drawn in the plain look of that finish rather than not at all.
            var drawn = named.Length > 0 ? named : CardFinish.Sanitize(finish) switch
            {
                CardFinish.Etched => CardFoilTreatment.FoilEtched,
                CardFinish.Foil => CardFoilTreatment.Traditional,
                _ => "",
            };
            _chosen = (card.SetCode, card.CollectorNumber, finish, drawn, named);
        }
        return (_chosen.Drawn, _chosen.Named);
    }

    private void SyncFoil()
    {
        if (SyncVCardHolo()) return;
        var finish = CardFoilSettings.Enabled && Revealed ? FoilTreatmentShown() : "";
        var mode = finish switch {
            "traditional" => 1, "foil-etched" => 2, "pre-modern" => 3, "from-the-vault" => 4,
            "surge" => 5, "galaxy" => 6, "textured" => 7, "confetti" => 8, "fracture" => 9, _ => 0,
        };
        if (mode == 0) finish = "";
        // Battlefield faces are UPDATE_ONCE textures: retain a static treatment rather than
        // forcing hundreds of card viewports to render continuously. Hand/inspector shimmer is GPU-only.
        var animated = finish.Length > 0 && !CardFoilSettings.ReducedMotion && GetViewport() is not SubViewport;
        var protectedImage = DisplayMode == CardDisplayMode.Compact ? new Rect2(11, 36, 218, 155)
            : PreservesPrintedLayout ? PrintedBitmapBounds.Grow(1) : new Rect2(9, 9, RenderSize.X - 18, RenderSize.Y - 18);
        var state = (finish, animated, DisplayMode, protectedImage);
        if (state == _foilState) return;
        _foilState = state;
        if (_foilOverlay is null && finish.Length > 0 && IsInsideTree())
        {
            _foilOverlay = GD.Load<PackedScene>("res://Scenes/Match/CardFoilOverlay.tscn").Instantiate<CardFoilOverlay>();
            AddChild(_foilOverlay);
        }
        var area = DisplayMode == CardDisplayMode.Compact ? new Rect2(2, 38, RenderSize.X - 4, 151)
            : new Rect2(2, 42, RenderSize.X - 4, 248);
        _foilOverlay?.Configure(finish.Length > 0, animated, mode, area, protectedImage);
        SurfaceChanged?.Invoke();
    }
}
