// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Localization;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>VCard in the lobby: its three formats differ only in the points that win, so the form calls them match lengths.</summary>
public partial class LobbyScreen
{
    partial void MatchLengthName(string format, ref string name)
    {
        if (format == VCardFormat.Standard.Name) name = UiLocalization.Text("deck_vcard.format.vcard_standard");
        else if (format == VCardFormat.Quick.Name) name = UiLocalization.Text("deck_vcard.format.vcard_quick");
        else if (format == VCardFormat.Marathon.Name) name = UiLocalization.Text("deck_vcard.format.vcard_marathon");
    }
}
