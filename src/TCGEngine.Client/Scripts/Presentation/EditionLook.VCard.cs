// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

public sealed partial record EditionLook
{
    /// <summary>VCard's own look: its palette, frames and menu pictures, its name plate and icon, its entry menu.</summary>
    public static readonly EditionLook VCard = new("vcard", UiPalette.VCard, "res://Assets/VCardEdition/")
    {
        EntryMenu = "vcard",
        AmbienceScene = "res://Scenes/Frontend/VCardConfetti.tscn",
        DefaultTable = "vcard",
    };

    static partial void AddKnown(List<EditionLook> looks) => looks.Add(VCard);
}

public static partial class UiLook
{
    /// <summary>The whole application wears the VCard look: the VCard edition, or a check that asks for it.</summary>
    public static bool VCardOnly
    {
        get => ReferenceEquals(Edition, EditionLook.VCard);
        set => Edition = value ? EditionLook.VCard : ReferenceEquals(Edition, EditionLook.VCard) ? null : Edition;
    }
}
