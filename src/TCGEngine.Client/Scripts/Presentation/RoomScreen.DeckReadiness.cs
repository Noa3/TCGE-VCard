// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class RoomScreen
{
    private Label _deckReadiness = null!;
    private bool StartReady => _room.ReadyToStart && HasAssignedDecks;

    private void RefreshDeckReadiness()
    {
        var occupied = _room.Seats.Where(seat => seat.Occupied).ToArray();
        var missing = occupied.Where(seat => string.IsNullOrWhiteSpace(seat.DeckId)).ToArray();
        _deckReadiness.Visible = BeforeMatch && _room.RequiresDeckAssignments && occupied.Length > 0;
        if (!_deckReadiness.Visible)
        {
            _deckReadiness.Text = "";
            _deckReadiness.TooltipText = "";
            return;
        }
        var assigned = UiLocalization.Text("room.decks.assigned", occupied.Length - missing.Length, occupied.Length);
        GameDeckPiles(ref assigned);
        if (missing.Length == 0)
        {
            _deckReadiness.Text = assigned;
            _deckReadiness.TooltipText = UiLocalization.Text("room.decks.recheck_help");
            _deckReadiness.Modulate = MatchStyle.Muted;
            return;
        }
        var names = missing.Select(seat => string.IsNullOrWhiteSpace(seat.DisplayName)
            ? UiLocalization.Text("room.seat.fallback_name", seat.Index + 1) : seat.DisplayName).ToArray();
        // Bound the visible caption; the complete public list remains available without expanding layout.
        var captionNames = string.Join(", ", names.Take(2).Select(ShortReadinessName));
        var detail = names.Length > 2 ? UiLocalization.Text("room.decks.missing_more", captionNames, names.Length - 2)
            : UiLocalization.Text("room.decks.missing_names", captionNames);
        _deckReadiness.Text = assigned + "\n" + detail;
        _deckReadiness.TooltipText = assigned + "\n" + UiLocalization.Text("room.decks.missing_names", string.Join(", ", names));
        _deckReadiness.Modulate = MatchStyle.Gold;
    }

    /// <summary>A game whose deck has parts of its own names their sizes beside the assignment line.</summary>
    partial void GameDeckPiles(ref string line);

    private static string ShortReadinessName(string name)
    {
        var characters = System.Globalization.StringInfo.ParseCombiningCharacters(name);
        return characters.Length <= 24 ? name : name[..characters[24]] + "…";
    }
}
