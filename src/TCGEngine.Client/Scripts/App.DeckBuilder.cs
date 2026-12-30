// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

using TCGEngine.Client.Presentation;

using TCGEngine.Core;

using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// Opens the deck editor, and hands a finished deck to the same import path a file would.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a built deck goes through the import.</b> The editor produces deck text, and the import
/// is the one path already proven to take deck text from a client to a table: it validates, it
/// persists an explicitly uploaded owner-scoped copy, and answers with the deck's id. A
/// second, "built decks" message would have to do all four again, and would be the one path in the
/// game nobody had ever run.
/// </para>
///
/// <para>
/// <b>So the editor and the importer share one format.</b> What the screen writes to disk and what
/// it sends over the wire are the same bytes, produced by the same
/// <see cref="DeckBuilder.ToDeckFile"/>. A deck that saves and imports is a deck whose file and whose
/// table agree.
/// </para>
///
/// <para>
/// <b>One screen, not two.</b> Opening it twice brings the open one forward, the same as the import
/// dialog. An editor that could be opened twice would let a player build two decks in one window
/// and save the wrong one.
/// </para>
/// </remarks>
public partial class App
{
    private DeckBuilderScreen? _deckBuilder;

    /// <summary>Resolve both game and format afresh when an editor is opened.</summary>
    private IDeckSource? DeckSourceFor(string? gameId, string? formatName) => DeckSourceFor(gameId, formatName, null);

    /// <summary>
    /// The deck source of a game and format, judged by one of the player's own lists when one is given.
    /// </summary>
    /// <remarks>
    /// The list is handed to the game's own format object, so the rules module that validates a deck for a
    /// match is the one that answers the editor. A format that brings a list of its own takes no second one;
    /// the answer is then <c>null</c> and the editor says so instead of applying half of it.
    /// </remarks>
    private IDeckSource? DeckSourceFor(string? gameId, string? formatName, DeckCardList? list)
    {
        if (string.IsNullOrWhiteSpace(gameId)) gameId = ClientEdition.DefaultGameId;
        // VCard keeps no player's lists: its formats have no list of held-back cards to hand one to.
        if (string.Equals(gameId, VCardOffer.GameId, StringComparison.OrdinalIgnoreCase))
        {
            var format = string.IsNullOrWhiteSpace(formatName) ? VCardFormat.Standard : VCardFormat.ByName(formatName);
            return format is null || list is not null ? null : new VCardDeckSource(VCardPictureCatalogue.Value, format);
        }
        return null;
    }

    /// <summary>
    /// The three VCard formats in the order a lobby offers them; they share every deck rule and differ in the points
    /// a match is played to. The selector shows the lobby's own catalogue key for each, translated when drawn.
    /// </summary>
    private static IEnumerable<DeckWorkshopFormat> VCardWorkshopFormats() =>
        new[] { VCardFormat.Standard, VCardFormat.Quick, VCardFormat.Marathon }
            .Select(f => new DeckWorkshopFormat(VCardOffer.GameId, "VCard", f.Name, "deck_vcard.format." + f.Name.Replace('-', '_')));

    /// <summary>The formats the workshop's selector offers, game by game in the order this edition lists its games.</summary>
    private static DeckWorkshopFormat[] WorkshopFormats()
    {
        var formats = new List<DeckWorkshopFormat>();
        formats.AddRange(VCardWorkshopFormats());
        // The look of one game alone (the edition, or a check that asks for it) offers that game's formats only.
        if (UiLook.VCardOnly) formats.RemoveAll(format => format.GameId != VCardOffer.GameId);
        return formats.ToArray();
    }

    // Scripted runs keep their own folders, so a check never reads or changes a player's decks and lists.
    private static string WorkshopPath(string name) =>
        ProjectSettings.GlobalizePath("user://" + name + (OS.GetCmdlineUserArgs().Contains("--visual-check") ? "-check" : ""));

    /// <summary>Opens the deck editor, or brings the open one to the front.</summary>
    public void ShowDeckBuilder() => ShowDeckBuilder(VisibleRoom.GameId, VisibleRoom.GameFormat);

    /// <summary>The same for one game's format, wherever the player is.</summary>
    private void ShowDeckBuilder(string? gameId, string? gameFormat)
    {
        if (_deckBuilder is not null && GodotObject.IsInstanceValid(_deckBuilder)
            && _deckBuilder.IsInsideTree() && !_deckBuilder.IsQueuedForDeletion())
        {
            _deckBuilder.Visible = true;

            return;
        }

        var source = DeckSourceFor(gameId, gameFormat);
        if (source is null)
        {
            Zeile(UiLocalization.Text("deck_workshop.unavailable_for_format"), MatchStyle.Danger);
            return;
        }

        var shown = UiLook.Of(gameId, gameFormat);
        using var look = UiLook.Within(shown);
        _deckBuilder = new DeckBuilderScreen(source)
        {
            ZIndex = 100,
            ArtworkGameId = string.IsNullOrWhiteSpace(gameId) ? ClientEdition.DefaultGameId : gameId,
            AvailableFormats = WorkshopFormats(),
            SourceFactory = DeckSourceFor,
            UseUnavailableReason = DeckWorkshopUseUnavailableReason,
            // Scripted --visual-check runs keep the arrangement their check scenes were written for.
            Modern = !IsVisualCheck || OS.GetCmdlineUserArgs().Contains("--workshop-modern"),
            ListSourceFactory = DeckSourceFor,
            ListStore = new DeckCardListStore(WorkshopPath("card-lists")),
            Library = WorkshopLibrary(),
            // Android: the deck list offers to change the folder the player granted.
            ChangeLibraryFolder = UsesAndroidDeckFolder ? () => ShowDeckFolderPrompt() : null,
            Memory = new DeckWorkshopMemory(WorkshopPath("deck-workshop") + ".json"),
            RoomContext = () => _connection is { IsConnected: true } && !string.IsNullOrWhiteSpace(_model.Room.LobbyId)
                ? (_model.Room.GameId, _model.Room.GameFormat) : null,
        };

        // Keep the full destination in local editor feedback, never in process logs.
        _deckBuilder.Gespeichert += _ =>
            GD.Print("[Deck] Saved locally.");

        // "Im Spiel verwenden": derselbe Weg wie eine importierte Datei.
        _deckBuilder.DeckVerwendet += DeckGebautVerwenden;
        _deckBuilder.PicturesRequested += OpenDraftPictures;
        _deckBuilder.Geschlossen += () =>
        {
            if (_deckBuilder is not null && GodotObject.IsInstanceValid(_deckBuilder))
                _deckBuilder.QueueFree();

            _deckBuilder = null;
        };

        // Keep a local draft alive across login/room screen changes and disconnects.
        _deckBuilder.Theme = UiLook.ControlTheme; UiLook.Over(_deckBuilder, shown);
        AddChild(_deckBuilder);
        _deckBuilder.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <summary>
    /// Sends a deck the player just built, exactly as if it had come in from a file.
    /// </summary>
    /// <remarks>
    /// The name goes with it, because a deck built on screen has never been on a server and the
    /// server would otherwise fall back to a placeholder name. The response is answered in the same
    /// place as an import's, so a player who builds a deck and a player who imports one learn the
    /// same things about why it was refused.
    /// </remarks>
    private void DeckGebautVerwenden(string name, string text)
    {
        if (DeckWorkshopUseUnavailableReason() is { } unavailable)
        {
            Zeile(unavailable, MatchStyle.Danger);
            return;
        }
        var lobbyId = _model.Room.LobbyId;

        if (string.IsNullOrWhiteSpace(lobbyId))
        {
            // Kein Raum, kein Import. Das wird im Fenster gesagt, in dem der Knopf gedrueckt
            // wurde - der Bildschirm selbst hat keinen Weg, zurueck zu melden, ohne einen
            // zweiten Kanal zu erfinden.
            Zeile(UiLocalization.Text("deck_workshop.no_room_use_deck"), MatchStyle.Danger);

            return;
        }

        // SendeDeckImport ist selbst "async void" - es wartet auf die Antwort im Dispatch.
        // Hier noch ein async zu ergaenzen hiesse, auf etwas zu warten, das nicht wartet.
        SendeDeckImport(name, text, _deckBuilder);
    }

    private string? DeckWorkshopUseUnavailableReason()
    {
        if (IsLiveDeckImport(_deckImport) && _deckImport!.IsBusy)
            return UiLocalization.Text("deck_workshop.upload_busy");
        if (_connection is null || !_connection.IsConnected || string.IsNullOrWhiteSpace(_model.Room.LobbyId))
            return UiLocalization.Text("deck_workshop.offline_edit_hint");
        // A deck built for a format that takes the same decks as the room's is a deck for the room (its format line is set on the way in).
        if (_deckBuilder is not null && GodotObject.IsInstanceValid(_deckBuilder)
            && (!string.Equals(_deckBuilder.ArtworkGameId, _model.Room.GameId, StringComparison.OrdinalIgnoreCase)
                || !DeckRulesKeys.Share(_deckBuilder.CurrentFormatName, _model.Room.GameFormat)))
            return UiLocalization.Text("deck_workshop.draft_format_mismatch");
        return null;
    }
}
