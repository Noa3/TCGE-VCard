// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>The donation button every edition's entry menu shows beside its other small buttons.</summary>
/// <remarks>
/// It opens the project's donation page in the player's own browser. The client sends nothing, asks for nothing and does
/// not know whether anybody gave: every part of the game is the same with and without a donation.
/// </remarks>
public partial class LoginScreen
{
    /// <summary>The project's donation page.</summary>
    public const string DonationAddress = "https://paypal.me/Noa3Donation";

    private Button DonateButton()
    {
        var button = FrontendStyle.Action("frontend.menu.donate"); button.Name = "OpenDonation";
        FrontendStyle.StyleQuiet(button); UiActionGlyphs.Apply(button, UiActionGlyph.Donate);
        button.TooltipText = "frontend.menu.donate_help";
        button.Pressed += () =>
        {
            if (!IsInsideTree() || IsQueuedForDeletion() || !button.IsVisibleInTree()) return;
            GD.Print("[Donate] " + DonationAddress);
            // A scripted check presses every button; it must not open a browser on the machine it runs on.
            if (ClientPreferences.IsVisualCheck) return;
            // Without a browser the player still gets the address to type.
            if (OS.ShellOpen(DonationAddress) != Error.Ok)
                ShowNotice(Localization.UiLocalization.Text("frontend.menu.donate_address", DonationAddress), false);
        };
        return button;
    }
}
