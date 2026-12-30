// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public sealed record DeckWorkshopFormat(string GameId, string GameName, string FormatName, string DisplayName);

public partial class DeckBuilderScreen
{
    public IReadOnlyList<DeckWorkshopFormat> AvailableFormats { get; init; } = Array.Empty<DeckWorkshopFormat>();
    public Func<string, string, IDeckSource?>? SourceFactory { get; init; }
    public Func<string?>? UseUnavailableReason { get; init; }
    public string CurrentFormatName => _source.FormatName;

    private sealed record Draft(IDeckSource Source, DeckBuilder Builder, string SavedText);
    private readonly Dictionary<string, Draft> _drafts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _lastFormats = new(StringComparer.Ordinal);
    private OptionButton _gameChoice = null!, _formatChoice = null!;
    private Control _formatField = null!, _gameField = null!, _headerChoices = null!;
    private Label _workshopTitle = null!, _workshopHint = null!;
    private Button _useDeck = null!;
    private bool _changingContext;
    private string ContextKey => ArtworkGameId + "/" + _source.FormatName;

    private Control BuildWorkshopHeader()
    {
        var masthead = FrontendStyle.Surface(14, featured: true);
        var layout = FrontendStyle.Row(20); masthead.AddChild(layout);
        var heading = FrontendStyle.Column(4);
        _workshopLayout = layout; _workshopHeading = heading;
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.SizeFlagsVertical = SizeFlags.ShrinkCenter; layout.AddChild(heading);
        _workshopTitle = FrontendStyle.Heading(OneRuleSet ? UiLocalization.Text("deck_workshop.title_short") : UiLocalization.Text("deck_workshop.title", SourceFormatCaption()), 30, true);
        heading.AddChild(_workshopTitle);
        var row = FrontendStyle.Row(8);
        row.SizeFlagsVertical = SizeFlags.ShrinkCenter; layout.AddChild(row);
        _gameChoice = FrontendStyle.Choice("DeckGame");
        _formatChoice = FrontendStyle.Choice("DeckFormat");
        _gameChoice.CustomMinimumSize = new Vector2(190, 42);
        _formatChoice.CustomMinimumSize = new Vector2(290, 42);
        var game = FrontendStyle.Field("deck_workshop.game", _gameChoice); row.AddChild(game); _gameField = game; _headerChoices = row;
        // A choice of one is no choice: an edition of a single game does not ask for it.
        game.Visible = AvailableFormats.DistinctBy(f => f.GameId).Count() > 1;
        _formatField = FrontendStyle.Field("deck_workshop.format", _formatChoice); row.AddChild(_formatField);
        foreach (var offered in AvailableFormats.DistinctBy(f => f.GameId))
        {
            _gameChoice.AddItem(offered.GameName);
            _gameChoice.SetItemMetadata(_gameChoice.ItemCount - 1, offered.GameId);
            if (offered.GameId == ArtworkGameId) _gameChoice.Select(_gameChoice.ItemCount - 1);
        }
        PopulateFormats(ArtworkGameId ?? DefaultGame, _source.FormatName);
        _lastFormats[ArtworkGameId ?? DefaultGame] = _source.FormatName;
        _gameChoice.ItemSelected += _ =>
        {
            if (_changingContext) return;
            var chosen = _gameChoice.GetSelectedMetadata().AsString();
            var first = AvailableFormats.First(f => f.GameId == chosen);
            var format = _lastFormats.TryGetValue(chosen, out var last) && AvailableFormats.Any(f => f.GameId == chosen && f.FormatName == last)
                ? last : first.FormatName;
            SwitchDraft(chosen, format);
        };
        _formatChoice.ItemSelected += _ =>
        {
            if (!_changingContext) SwitchDraft(ArtworkGameId ?? DefaultGame, _formatChoice.GetSelectedMetadata().AsString());
        };
        _workshopHint = FrontendStyle.Text("deck_workshop.hint", 14, FrontendStyle.Sage, true);
        heading.AddChild(_workshopHint);
        RefreshHeaderChoices();
        return masthead;
    }

    /// <summary>The offered formats of the open game that this workshop's decks are built for.</summary>
    private IEnumerable<string> FormatsOfOpenGame() =>
        AvailableFormats.Where(f => f.GameId == (ArtworkGameId ?? DefaultGame)).Select(f => f.FormatName);

    /// <summary>
    /// Whether every format offered for the open game is built by the same deck rules, so that a format choice would
    /// only be a second name for the same deck. Decided from the formats' own data.
    /// </summary>
    internal bool OneRuleSet => DeckRulesKeys.AllShare(FormatsOfOpenGame());

    /// <summary>Whether a draft kept under another format of the game holds changes that only that format's choice reaches.</summary>
    private bool HoldsDraftOfOtherFormat() => _drafts.Any(draft => draft.Key != ContextKey && draft.Key.StartsWith((ArtworkGameId ?? DefaultGame) + "/", StringComparison.Ordinal)
        && !string.Equals(draft.Value.Builder.ToDeckFile(), draft.Value.SavedText, StringComparison.Ordinal));

    /// <summary>Shows the format choice only where it chooses something, and the header's words follow.</summary>
    private void RefreshHeaderChoices()
    {
        if (_formatField is null) return;
        var one = OneRuleSet;
        // A draft kept under another format stays reachable: the choice comes back while it exists.
        _formatField.Visible = !one || HoldsDraftOfOtherFormat();
        _headerChoices.Visible = SourceFactory is not null && AvailableFormats.Count > 0 && (_gameField.Visible || _formatField.Visible);
        _workshopHint.Text = one ? "deck_workshop.hint_one_deck" : "deck_workshop.hint";
        if (Modern) _workshopTitle.TooltipText = _workshopHint.Text;
    }

    /// <summary>A format's name in the player's language: the catalogue's <c>deck_&lt;game&gt;.format.&lt;id&gt;</c> when
    /// it has one, otherwise the module's own display name (itself a catalogue key for some games).</summary>
    internal static string FormatCaption(DeckWorkshopFormat format)
    {
        var name = format.FormatName.Replace('-', '_');
        // Each game names its own key start, so an edition's catalogue keeps only the formats it carries.
        string? key = format.GameId switch
        {
            "vcard" => $"deck_vcard.format.{name}",
            _ => null,
        };
        var text = key is null ? null : UiLocalization.Text(key);
        return text is not null && text != key ? text : UiLocalization.Text(format.DisplayName);
    }

    // The open format's name for the title, in the player's language like the format choice.
    private string SourceFormatCaption() => FormatCaption(new DeckWorkshopFormat(GameKey, GameKey, _source.FormatName, _source.DisplayName));

    private void PopulateFormats(string game, string selected)
    {
        _changingContext = true;
        _formatChoice.Clear();
        foreach (var format in AvailableFormats.Where(f => f.GameId == game))
        {
            _formatChoice.AddItem(FormatCaption(format));
            _formatChoice.SetItemMetadata(_formatChoice.ItemCount - 1, format.FormatName);
            if (format.FormatName == selected) _formatChoice.Select(_formatChoice.ItemCount - 1);
        }
        for (var i = 0; i < _gameChoice.ItemCount; i++)
            if (_gameChoice.GetItemMetadata(i).AsString() == game) _gameChoice.Select(i);
        _changingContext = false;
    }

    // A draft of another game brings that game's look along; the controls stay.
    private UiPalette _look = UiLook.Now;

    private void SwitchDraft(string game, string format)
    {
        if (!CanAcceptDeckFileCallback() || _closeConfirmation is not null || _loadConfirmation is not null)
        { PopulateFormats(ArtworkGameId ?? DefaultGame, _source.FormatName); return; }
        var key = game + "/" + format;
        if (key == ContextKey) return;
        if (!_drafts.TryGetValue(key, out var next))
        {
            var source = SourceFactory?.Invoke(game, format);
            if (source is null) { PopulateFormats(ArtworkGameId ?? DefaultGame, _source.FormatName); return; }
            var builder = FreshDeck(source);
            next = new Draft(source, builder, builder.ToDeckFile());
        }
        _drafts[ContextKey] = new Draft(_source, _builder, _savedDeckText);
        _lastFormats[ArtworkGameId ?? DefaultGame] = _source.FormatName;
        _drafts.Remove(key);
        _source = next.Source; _builder = next.Builder; _savedDeckText = next.SavedText;
        ArtworkGameId = game;
        _look = UiLook.Change(this, _look, UiLook.Of(game, format));
        _lastFormats[game] = _source.FormatName;
        _name.Text = _builder.Name;
        _previewSelectionOwner = null; ForgetShownCard();
        PopulateFormats(game, format);
        RefreshWorkshopLanguage();
        ResetCatalogueFilters();
        NeuZeichnen();
        if (!OneRuleSet) SetzeStatus("deck_workshop.context_opened");
        RefreshHeaderChoices();
        RestoreListForContext();
    }

    private void RefreshWorkshopLanguage()
    {
        if (!CanAcceptDeckFileCallback()) return;
        _workshopTitle.Text = Modern || OneRuleSet ? UiLocalization.Text("deck_workshop.title_short")
            : UiLocalization.Text("deck_workshop.title", SourceFormatCaption());
    }

    private bool HasUnsavedDrafts() => !string.Equals(_builder.ToDeckFile(), _savedDeckText, StringComparison.Ordinal)
        || _drafts.Values.Any(d => !string.Equals(d.Builder.ToDeckFile(), d.SavedText, StringComparison.Ordinal));

    public override void _Process(double delta)
    {
        if (_searchDue != 0 && Time.GetTicksMsec() >= _searchDue && !_closing && IsVisibleInTree()) SucheZeichnen();
        RefreshImageDownloadAvailability();
        RefreshVCardStarterButton();
        PumpLibraryStatus();
        if (_useDeck is null) return;
        var reason = UseUnavailableReason?.Invoke();
        _useDeck.Disabled = _roomUploadPending || reason is not null;
        _useDeck.TooltipText = _roomUploadPending ? "deck_workshop.upload_waiting" : reason ?? "deck_workshop.upload_room_help";
    }
}
