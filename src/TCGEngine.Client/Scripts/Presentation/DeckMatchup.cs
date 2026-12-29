// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Two deck choices facing each other, each below the picture of what it plays.</summary>
internal static class DeckMatchup
{
    /// <param name="ownPicture">The file name in <c>Assets/UI/Menu</c> for an entry of the player's choice.</param>
    /// <param name="otherPicture">The same for the opponent's choice.</param>
    /// <returns>The row, and what to call after an entry was selected in code: that raises no signal.</returns>
    public static (Control View, Action Refresh) Build(string ownTitle, OptionButton own, Func<int, string> ownPicture,
        string otherTitle, OptionButton other, Func<int, string> otherPicture, float pictureHeight = 176)
    {
        var row = FrontendStyle.Row(14);
        var (left, refreshLeft) = Side(ownTitle, own, ownPicture, pictureHeight); row.AddChild(left);
        var versus = FrontendStyle.Text("VS", 30, FrontendStyle.Brass); FrontendStyle.Inscribe(versus, 700);
        versus.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        versus.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(versus);
        var (right, refreshRight) = Side(otherTitle, other, otherPicture, pictureHeight); row.AddChild(right);
        return (row, () => { refreshLeft(); refreshRight(); });
    }

    private static (Control, Action) Side(string title, OptionButton choice, Func<int, string> pictureOf, float pictureHeight)
    {
        var column = FrontendStyle.Column(8); column.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        column.SizeFlagsStretchRatio = 1;
        var frame = new Control { CustomMinimumSize = new Vector2(0, pictureHeight), ClipContents = true, MouseFilter = Control.MouseFilterEnum.Pass,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        column.AddChild(frame);
        var picture = FrontendStyle.Picture(pictureOf(Math.Max(0, choice.Selected)));
        foreach (var layer in new Control[] { picture, FrontendStyle.PictureRim("picture") })
        { frame.AddChild(layer); layer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); }
        // The picture is the choice's larger half: a click on it opens the same list.
        frame.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && !choice.Disabled) choice.ShowPopup();
        };
        void Refresh()
        {
            if (choice.Selected >= 0) picture.Texture = FrontendStyle.MenuArt(pictureOf(choice.Selected));
        }
        choice.ItemSelected += _ => Refresh();
        column.AddChild(FrontendStyle.Field(title, choice));
        return (column, Refresh);
    }
}
