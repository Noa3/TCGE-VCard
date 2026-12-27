// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Bots;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Net;
using TCGEngine.Client.Presentation;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// "VCard against a bot" from the entry screen: a local, private VCard room with the VCard bot, set up in one go.
/// </summary>
/// <remarks>
/// <b>The shared quick game's path, for VCard.</b> It hosts the same loopback-only server (no network, nothing saved
/// for a later rejoin), then <see cref="VCardQuickMatch"/> takes the ordinary room steps. The player chooses the
/// format - the points that win - and a deck for each side, a starter or one of the player's own; the match that starts is
/// an ordinary room match the rest of the client shows as usual.
/// </remarks>
public partial class App
{
    private static readonly BotDifficulty[] VCardBotStrengths = [BotDifficulty.Casual, BotDifficulty.Normal, BotDifficulty.Hard];

    private Window? _quickVCardWindow;
    private VCardQuickMatch? _quickVCardSetup;

    /// <summary>
    /// The four starter decks, Water first and Fire second: the defaults are the player's Water against the bot's Fire.
    /// </summary>
    /// <remarks>
    /// The choice is remembered by index (<see cref="QuickStartMemory.VCardPlayerDeck"/>). The two first lists stood at the
    /// same places (0 Water, 1 Fire), so an index saved before keeps its element and now names that element's new deck;
    /// an index this list does not have falls back to the default (<see cref="QuickStartMemory.Pick"/>).
    /// </remarks>
    private static readonly (string Deck, string Key)[] VCardStarterChoices =
        [.. VCardStarterDecks.Starters.Select(id => (id, VCardDeckLabels.Key(id)!))];

    /// <summary>Shortest first: the order a player reads as "how long will this take".</summary>
    private static readonly VCardFormat[] VCardQuickFormats = [VCardFormat.Quick, VCardFormat.Standard, VCardFormat.Marathon];

    private void ShowQuickVCardSetup() => ShowQuickVCardSetup(casual: false);

    /// <param name="casual">The lessons' last page offers the bot at Casual: the strength choice starts there.</param>
    private void ShowQuickVCardSetup(bool casual)
    {
        if (_closing || _hostStarting || _serverGestoppt || !IsInsideTree()) return;
        if (_quickVCardWindow is { } existing && IsInstanceValid(existing)) { existing.GrabFocus(); return; }
        var login = _loginScreen;
        if (login is null || !IsInstanceValid(login) || !login.IsVisibleInTree() || login.IsQueuedForDeletion()) return;
        if (_server is not null || IsConnected)
        {
            login.ShowNotice(UiLocalization.Text("quick_start.existing_host"), true);
            return;
        }
        using var look = UiLook.Within(UiPalette.VCard);
        var (window, body, actions) = FrontendStyle.SetupDialog("VCardQuickStart", "quick_vcard.title", "quick_vcard.title", 30);
        _quickVCardWindow = window; UiLook.Over(window, UiPalette.VCard); AddChild(window);
        FrontendStyle.Dim(login, window);
        body.AddChild(FrontendStyle.Text("quick_vcard.description", 16, FrontendStyle.Sage, true));
        // Someone who has not finished the first lesson is offered it, with one clear button; the match stays one click away.
        var lessons = VCardLessonProgress.Open(IsVisualCheck);
        var nextLesson = VCardLessons.All.FirstOrDefault(lesson => !lessons.IsDone(lesson.Id));
        if (nextLesson is { Number: 1 })
        {
            var offer = FrontendStyle.Surface(10, featured: true); offer.Name = "QuickVCardLessonOffer";
            var offerRow = new HBoxContainer(); offerRow.AddThemeConstantOverride("separation", 14); offer.AddChild(offerRow);
            var offerText = FrontendStyle.Text("quick_vcard.lesson_offer", 15, MatchStyle.Mint, true);
            offerText.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; offerText.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            offerRow.AddChild(offerText);
            var learn = FrontendStyle.Action("quick_vcard.lesson_start", true); learn.Name = "StartVCardLessonFromQuick";
            learn.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            offerRow.AddChild(learn);
            learn.Pressed += () =>
            {
                if (!ReferenceEquals(_quickVCardWindow, window) || !window.IsInsideTree() || window.IsQueuedForDeletion()) return;
                _quickVCardWindow = null; window.Hide(); window.QueueFree();
                ShowTutorialPicker();
                ShowVCardLesson(nextLesson.Id);
            };
            body.AddChild(offer);
        }
        var format = FrontendStyle.Choice("QuickVCardFormat");
        foreach (var known in VCardQuickFormats) format.AddItem(FormatLabels.LabelKey(known.Name) ?? known.Name);
        var memory = QuickStartMemory.Load();
        // Standard by default, the published goal; the quick duel and the marathon sit either side of it.
        format.Select(QuickStartMemory.Pick(memory.VCardFormat, VCardQuickFormats.Length, 1));
        var decks = QuickVCardDecks();
        var player = VCardDeckChoice("QuickVCardPlayerDeck", decks, memory.VCardPlayerOwnDeck, QuickStartMemory.Pick(memory.VCardPlayerDeck, VCardStarterChoices.Length, 0));
        var opponent = VCardDeckChoice("QuickVCardOpponentDeck", decks, memory.VCardBotOwnDeck, QuickStartMemory.Pick(memory.VCardBotDeck, VCardStarterChoices.Length, 1));
        QuickVCardDeck Chosen(OptionButton choice) => decks[Math.Clamp(choice.Selected, 0, decks.Count - 1)];
        var strength = BotStrengthChoice("QuickVCardBotStrength", VCardBotStrengths, casual ? BotDifficulty.Casual : memory.BotStrength);
        // Each starter deck has its own picture, rendered from the concert stage; an own deck takes its main Element's.
        string Picture(int deck) => decks[Math.Clamp(deck, 0, decks.Count - 1)].Picture;
        body.AddChild(DeckMatchup.Build("quick_vcard.your_deck", player, Picture, "quick_vcard.bot_deck", opponent, Picture).View);
        // One line under each side about how the chosen deck plays, or why an own one cannot be played.
        var plays = FrontendStyle.Row(14);
        Label Plays(OptionButton choice, string name)
        {
            var line = FrontendStyle.Text("", 14, FrontendStyle.Sage, true); line.Name = name; line.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            line.VerticalAlignment = VerticalAlignment.Top; line.SizeFlagsVertical = Control.SizeFlags.Fill;
            void Refresh()
            {
                var deck = Chosen(choice);
                line.Text = deck.Own is { } own ? VCardDeckShelf.Line(own, UiLocalization.Text) : VCardDeckLabels.PlaysKey(VCardStarterChoices[Math.Max(0, deck.Starter)].Deck) ?? "";
                line.AutoTranslateMode = deck.Own is null ? Node.AutoTranslateModeEnum.Inherit : Node.AutoTranslateModeEnum.Disabled;
                line.AddThemeColorOverride("font_color", deck.Own is { Playable: false } ? MatchStyle.Danger : FrontendStyle.Sage);
            }
            choice.ItemSelected += _ => Refresh(); Refresh();
            return line;
        }
        plays.AddChild(Plays(player, "QuickVCardPlayerPlays")); plays.AddChild(new Control { CustomMinimumSize = new Vector2(52, 0) });
        plays.AddChild(Plays(opponent, "QuickVCardOpponentPlays"));
        body.AddChild(plays);
        // The way to a deck of one's own, from where the wish comes up.
        var build = FrontendStyle.Action(decks.Any(deck => deck.Own is not null) ? "quick_vcard.edit_decks" : "quick_vcard.build_deck"); build.Name = "OpenWorkshopFromQuickVCard";
        FrontendStyle.StyleQuiet(build); UiActionGlyphs.Apply(build, UiActionGlyph.Decks); build.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        body.AddChild(build);
        build.Pressed += () =>
        {
            if (!ReferenceEquals(_quickVCardWindow, window) || !window.IsInsideTree() || window.IsQueuedForDeletion()) return;
            _quickVCardWindow = null; window.Hide(); window.QueueFree();
            _ = _curtain.RunSync("curtain.workshop", () => ShowDeckBuilder(VCardOffer.GameId, VCardFormat.Standard.Name));
        };
        body.AddChild(FrontendStyle.Field("quick_vcard.format", format));
        body.AddChild(FrontendStyle.Field("bot_strength.label", strength));
        var openingHandAssist = FrontendStyle.Toggle("QuickVCardOpeningHandAssist", "quick_vcard.opening_hand_assist");
        openingHandAssist.TooltipText = "opening_hand_assist.help.vcard";
        openingHandAssist.ButtonPressed = memory.VCardOpeningHandAssist;
        body.AddChild(openingHandAssist);
        body.AddChild(FrontendStyle.Text("quick_vcard.scope", 14, MatchStyle.Muted, true));
        var start = FrontendStyle.Action("quick_vcard.start", true); start.Name = "StartQuickVCard";
        start.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; start.CustomMinimumSize = new Vector2(0, 50);
        start.AddThemeFontSizeOverride("font_size", 19);
        UiActionGlyphs.Apply(start, UiActionGlyph.Start);
        actions.AddChild(start);
        void Judge() => start.Disabled = !(Chosen(player).Own?.Playable ?? true) || !(Chosen(opponent).Own?.Playable ?? true);
        player.ItemSelected += _ => Judge(); opponent.ItemSelected += _ => Judge(); Judge();
        var cancel = FrontendStyle.Action("common.cancel"); cancel.Name = "CancelQuickVCard";
        cancel.CustomMinimumSize = new Vector2(150, 50); actions.AddChild(cancel);
        void Close()
        {
            if (ReferenceEquals(_quickVCardWindow, window)) _quickVCardWindow = null;
            window.Hide(); window.QueueFree();
        }
        cancel.Pressed += Close; window.CloseRequested += Close;
        start.Pressed += () =>
        {
            if (_closing || _hostStarting || _serverGestoppt || _server is not null || IsConnected
                || !ReferenceEquals(_quickVCardWindow, window) || !window.IsInsideTree() || window.IsQueuedForDeletion()
                || !window.Visible || start.Disabled || !ReferenceEquals(login, _loginScreen)
                || !IsInstanceValid(login) || !login.IsInsideTree() || login.IsQueuedForDeletion()) return;
            if (format.Selected < 0 || format.Selected >= VCardQuickFormats.Length
                || player.Selected < 0 || player.Selected >= decks.Count || !decks[player.Selected].Chosen
                || opponent.Selected < 0 || opponent.Selected >= decks.Count || !decks[opponent.Selected].Chosen
                || strength.Selected < 0 || strength.Selected >= VCardBotStrengths.Length) return;
            var played = VCardQuickFormats[format.Selected]; var chosenFormat = played.Name;
            var (mine, bots) = (decks[player.Selected], decks[opponent.Selected]);
            var (ownDeck, botDeck) = (mine.For(played), bots.For(played));
            var assist = openingHandAssist.ButtonPressed;
            // A side that plays an own deck keeps its last starter, for the day that file is gone.
            var last = QuickStartMemory.Load();
            var remembered = last with
            {
                VCardFormat = format.Selected,
                VCardPlayerDeck = mine.Own is null ? mine.Starter : last.VCardPlayerDeck, VCardPlayerOwnDeck = mine.Own?.File ?? "",
                VCardBotDeck = bots.Own is null ? bots.Starter : last.VCardBotDeck, VCardBotOwnDeck = bots.Own?.File ?? "",
                VCardOpeningHandAssist = assist, BotStrength = VCardBotStrengths[strength.Selected],
            };
            var botStrength = VCardBotStrengths[strength.Selected];
            try
            {
                CancelEntryAttempt();
                PrepareHostRuntime();
                // Loopback only, like every quick game: no network hosting, no saved login, no remote assets.
                var options = HostOptions(allowNetwork: false) with { BotDifficulty = botStrength };
                if (ownDeck.Text is not null || botDeck.Text is not null) options = options with { DeckDirectory = QuickMatchDeckFolder() };
                remembered.Save();
                _hostStarting = true; Close();
                using (UiLook.Within(UiPalette.VCard)) ShowHostProgress();
                _hostingCleanupTask = null;
                _quickStartFailureKey = "quick_vcard.failed";
                _hostStartTask = HostAsync(options, () => StartQuickVCardMatchAsync(chosenFormat, ownDeck, botDeck, assist));
            }
            catch (Exception)
            {
                _hostStarting = false; HideHostProgress();
                login.ShowNotice(UiLocalization.Text("quick_vcard.failed"), true);
            }
        };
        window.PopupCentered(new Vector2I(820, (int)Math.Clamp(GetViewport().GetVisibleRect().Size.Y - 90, 600, 900)));
        format.GrabFocus();
    }

    private async Task StartQuickVCardMatchAsync(string format, VCardQuickMatch.Deck playerDeck, VCardQuickMatch.Deck botDeck, bool openingHandAssist)
    {
        var connection = _connection ?? throw new InvalidOperationException("No hosted connection.");
        var generation = _connectionGeneration;
        using var lifetime = new CancellationTokenSource();
        _quickMatchLifetime = lifetime; // The host's cleanup cancels whichever quick setup is running.
        var setup = new VCardQuickMatch(async (command, token) =>
        {
            if (_closing || !IsInsideTree() || generation != _connectionGeneration || !ReferenceEquals(connection, _connection))
                throw new OperationCanceledException();
            if (IsVisualCheck) VisualCommandStarted?.Invoke(command);
            await connection.SendAsync(command, token);
        });
        _quickVCardSetup = setup;
        try
        {
            await setup.StartAsync(_model.SessionId, UiLocalization.Text("quick_vcard.room"), format, playerDeck, botDeck,
                openingHandAssist, lifetime.Token);
            if (_closing || !IsInsideTree() || generation != _connectionGeneration || !ReferenceEquals(connection, _connection)) return;
            if (_model.Game is null || _model.Room.GameId != VCardOffer.GameId)
                throw new InvalidOperationException("The confirmed VCard view was not applied.");
            HideHostProgress();
        }
        finally
        {
            if (ReferenceEquals(_quickVCardSetup, setup)) _quickVCardSetup = null;
            if (ReferenceEquals(_quickMatchLifetime, lifetime)) _quickMatchLifetime = null;
        }
    }
}
