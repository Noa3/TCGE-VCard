// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// VCard: the one question about loading the card pictures in the background, and the options of the main menu.
/// </summary>
public partial class App
{
    // What one picture costs on the wire, measured over the publisher's files (see REPORT of the 1.1 work).
    private const double PictureMegabytes = 0.6;
    private Window? _picturesQuestion;
    private bool _picturesAsking;
    private double _deckWindowGone = 99;

    internal static VCardCatalog PictureCatalogue => VCardPictureCatalogue.Value;

    /// <summary>A lesson's cards go to the front of the background loading's queue.</summary>
    private static void PromoteLessonPictures(IEnumerable<string> cardIds)
    {
        var catalogue = PictureCatalogue;
        VCardPictureFeed.PromoteAll(cardIds.Distinct(StringComparer.Ordinal).Select(catalogue.Require)
            .Select(card => new CardImageKey(card.Name, card.SetCode, card.CollectorNumber ?? "")).ToArray());
    }

    private (string Deck, IReadOnlyList<CardImageKey> Pictures) _ownDeckPictures = ("", []);

    /// <summary>Tells the background loading what this view shows and which deck the viewer plays, so that those pictures come first.</summary>
    private void WantMatchPictures(PlayerView view)
    {
        if (!VCardPictureFeed.Enabled || _model.Room.GameId != VCardOffer.GameId) return;
        var seat = _model.MySeat;
        var deck = seat >= 0 && seat < _model.Room.Seats.Count ? _model.Room.Seats[seat].DeckId : "";
        if (_ownDeckPictures.Deck != deck)
            _ownDeckPictures = (deck, (VCardDeckCards(deck) ?? []).Distinct(StringComparer.Ordinal).Select(PictureCatalogue.Require)
                .Select(VCardPicturePlan.KeyOf).Concat(VCardVersionPictures(deck)).ToArray());
        VCardPictureFeed.MatchShows(VCardPicturePlan.Shown(view), _ownDeckPictures.Pictures);
    }

    private void StartVCardPictures() => VCardPictureFeed.Attach(this, WorkshopPath("decks"),
        () => _matchScreen is { } screen && IsInstanceValid(screen),
        () => _pictureDownload is { } dialog && IsInstanceValid(dialog) && !dialog.IsQueuedForDeletion(),
        PicturesQuestionDue, AskAboutPictures);

    /// <summary>The main menu stands, no dialog is open, and (Android) the deck folder dialog is really gone.</summary>
    private bool PicturesQuestionDue()
    {
        var folderOpen = _deckFolderWindow is { } w && IsInstanceValid(w) || _deckFolderPicking;
        _deckWindowGone = folderOpen ? 0 : _deckWindowGone + GetProcessDeltaTime();
        if (UsesAndroidDeckFolder && _deckWindowGone < 1.5) return false;
        return !_picturesAsking && MenuIsFree();
    }

    /// <summary>The main menu stands alone: no window of the app is open that the question would lie on.</summary>
    private bool MenuIsFree() => !_closing && _loginScreen is { } login && IsInstanceValid(login) && login.IsVisibleInTree()
        && (_picturesQuestion is null || !IsInstanceValid(_picturesQuestion)) && _pictureDownload is null && _optionsLayer is null
        && !GetChildren().OfType<Window>().Any(window => window.Visible);

    private void AskAboutPictures()
    {
        _picturesAsking = true;
        var root = CardImageLoader.CaptureRootPreparation();
        var decks = WorkshopPath("decks");
        _ = Task.Run(() =>
        {
            int missing = 0, total = 0;
            try
            {
                var plan = VCardPicturePlan.Build(PictureCatalogue);
                var store = new CardImageStore(root(), VCardOffer.GameId); store.Load();
                total = plan.Count;
                missing = plan.Count(key => store.Find(key) is not { } image || !File.Exists(image.Path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { missing = 0; }
            _ = decks;
            Callable.From(() => ShowPicturesQuestion(total, missing)).CallDeferred();
        });
    }

    private void ShowPicturesQuestion(int total, int missing)
    {
        _picturesAsking = false;
        // Nothing missing: nothing to ask, and nothing is contacted.
        if (missing == 0 || _closing || !IsInsideTree()) return;
        // Counting took a moment, and the player may have opened something meanwhile: the question waits for the next free moment.
        if (!MenuIsFree()) return;
        var size = new Vector2I(700, 470);
        var (window, body) = FrontendStyle.Dialog("VCardPicturesQuestion", "pictures.ask.title", size, 12);
        _picturesQuestion = window;
        AddChild(window);
        DimBehind(window);
        body.AddChild(FrontendStyle.Heading("pictures.ask.heading", 26, true));
        var megabytes = Math.Max(10, (int)(Math.Round(missing * PictureMegabytes / 10) * 10));
        var text = FrontendStyle.Text(UiLocalization.Text("pictures.ask.body", missing, megabytes,
            string.Join(", ", VCardCardImageProvider.AllowedHosts.Order(StringComparer.Ordinal))), 16, FrontendStyle.Sage, true);
        text.Name = "PicturesQuestionText"; text.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        body.AddChild(text);
        body.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        var actions = FrontendStyle.Row(8); body.AddChild(actions);
        var yes = FrontendStyle.Action("pictures.ask.yes", true); yes.Name = "PicturesQuestionYes";
        yes.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; yes.CustomMinimumSize = new Vector2(0, 56);
        actions.AddChild(yes);
        var no = FrontendStyle.Action("pictures.ask.no"); no.Name = "PicturesQuestionNo"; no.CustomMinimumSize = new Vector2(200, 56);
        actions.AddChild(no);
        var answered = false;
        void Answer(bool load)
        {
            if (answered) return;
            answered = true;
            var error = (ClientPreferences.Load() with { PicturesAnswered = true, BackgroundPictures = load }).Save();
            if (error != Error.Ok) GD.PushWarning("[Pictures] The answer could not be saved: " + error);
            VCardPictureFeed.Refresh();
            if (ReferenceEquals(_picturesQuestion, window)) _picturesQuestion = null;
            if (IsInstanceValid(window)) { window.Hide(); window.QueueFree(); }
        }
        // Closing the dialog is an answer too: "Not now", and it is not asked again.
        window.CloseRequested += () => Answer(false);
        yes.Pressed += () => Answer(true);
        no.Pressed += () => Answer(false);
        window.PopupCentered(size);
        yes.GrabFocus();
        _ = total;
    }

    private Window? _pictureLoading;

    /// <summary>The window about the card pictures, from the main menu's line: how far they are, why the loading waits, and the switch.</summary>
    private void OpenPictureLoading()
    {
        if (_pictureLoading is { } open && IsInstanceValid(open) && !open.IsQueuedForDeletion()) { open.GrabFocus(); return; }
        if (!MenuIsFree()) return;
        // Whoever looks at a loading that waits after failures wants it to go on: it tries again now.
        VCardPictureFeed.Retry();
        var size = new Vector2I(700, 520);
        var (window, body) = FrontendStyle.Dialog("VCardPicturesWindow", "pictures.ask.title", size, 12);
        _pictureLoading = window;
        void Close()
        {
            if (ReferenceEquals(_pictureLoading, window)) _pictureLoading = null;
            if (IsInstanceValid(window)) { window.Hide(); window.QueueFree(); }
        }
        body.AddChild(new VCardPicturesPanel(Close));
        window.CloseRequested += Close;
        window.WindowInput += input => { if (input.IsActionPressed("ui_cancel")) Close(); };
        AddChild(window);
        DimBehind(window);
        window.PopupCentered(size);
    }

    private CanvasLayer? _optionsLayer;

    /// <summary>The options of the device (visuals, sound, display) outside a match, from the main menu.</summary>
    private void OpenMainMenuOptions()
    {
        if (_optionsLayer is not null && IsInstanceValid(_optionsLayer)) return;
        var layer = new CanvasLayer { Layer = 20, Name = "MainMenuOptions" };
        var menu = new MatchMenu { Name = "MainMenuOptionsMenu", OutsideMatch = true };
        layer.AddChild(menu); BackKey.Leaves(menu);
        AddChild(layer);
        _optionsLayer = layer;
        menu.PreferencesChanged += _ => VCardPictureFeed.Refresh();
        menu.OpenChanged += open =>
        {
            if (open) return;
            VCardPictureFeed.Refresh();
            _optionsLayer = null;
            Callable.From(() => { if (IsInstanceValid(layer)) layer.QueueFree(); }).CallDeferred();
        };
        menu.Open(ClientPreferences.Load(), CardDisplayMode.Compact, false);
    }
}
