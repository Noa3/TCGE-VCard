// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private bool _hasManaActionAssets;

    private void DecorateActionSymbol(Button button, LegalAction offer)
    {
        if (offer.Action is AssignCombatDamageAction or AssignCombatDamageBatchAction)
        {
            // Selection is local intent, not confirmation. Keep equal-valued server offers distinct.
            button.ToggleMode = true;
            button.SetPressedNoSignal(ReferenceEquals(_pending, offer));
            button.Icon = button.GetThemeIcon(button.ButtonPressed ? "radio_checked" : "radio_unchecked", "CheckBox");
            button.ExpandIcon = false;
            button.IconAlignment = HorizontalAlignment.Left;
            button.AddThemeConstantOverride("icon_max_width", 18);
            return;
        }
        var symbol = _view is null ? null : ActionSelection.ManaIconSymbol(offer, _view, _artworkGameId);
        if (symbol is null) { button.Icon = null; return; }
        if (!_hasManaActionAssets) { ManaSymbolAssets.Acquire(); _hasManaActionAssets = true; }
        button.Icon = ManaSymbolAssets.Get(symbol);
        button.ExpandIcon = true;
        button.IconAlignment = HorizontalAlignment.Left;
        button.AddThemeConstantOverride("icon_max_width", 22);
    }

    private void ReleaseManaActionAssets()
    {
        if (!_hasManaActionAssets) return;
        _hasManaActionAssets = false;
        ManaSymbolAssets.Release();
    }
}
