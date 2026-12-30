// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Brings a deck in from a text file, and says what the server made of it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists as its own dialog.</b> A deck list is a text file the player owns. Until
/// now the only way one got into the server was a command-line argument at startup, which is an
/// operator's tool and not a player's - the server already reads files through
/// <c>DeckListLoader</c> and already answers an <c>ImportDeckMessage</c>, and no client ever sent
/// one. So the missing part was exactly this: a way to hand a file to a running server.
/// </para>
/// <para>
/// <b>Built in code, not as a scene.</b> It follows <c>CardBackDialog</c>, which does the same
/// thing: a small, self-contained panel with its own <see cref="FileDialog"/>, added on demand
/// and freed with the room. A separate scene would mean a resource file for four controls.
/// </para>
/// <para>
/// <b>What it does not do.</b> It does not parse the deck. The server parses it, through the same
/// loader a file at startup goes through, and says which cards it could not resolve - a second
/// parser in the client would be a second grammar, and the two would drift.
/// </para>
/// </remarks>
public partial class DeckImportDialog : PanelContainer
{
    /// <summary>Raised when the player sends an import, with the name and the deck text.</summary>
    /// <remarks>
    /// The dialog does not hold a connection. Sending is <c>App</c>'s job, because that is where
    /// the connection and the request ids live.
    /// </remarks>
    [Signal]
    public delegate void ImportRequestedEventHandler(string name, string text);

    /// <summary>Raised when the server answered an import.</summary>
    [Signal]
    public delegate void ImportAnsweredEventHandler(bool ok, string message);

    private LineEdit _name = null!;
    private TextEdit _text = null!;
    private Label _status = null!;
    private Button _send = null!;
    private ProgressBar _progress = null!;
    private bool _importPending;
    public bool IsBusy => _importPending || _fileReading;
    private Label _recipient = null!;
    public int? TargetSeat { get; private set; }

    /// <summary>Changes only the recipient, never the draft or an in-flight request.</summary>
    public bool TrySetTargetSeat(int? seat)
    {
        if (seat is < 0 || _importPending && seat != TargetSeat) return false;
        TargetSeat = seat;
        if (_recipient is not null)
            _recipient.Text = seat is { } index ? UiLocalization.Text("deck_import.recipient.bot", index + 1)
                : UiLocalization.Text("deck_import.recipient.personal");
        return true;
    }

    /// <summary>The room the deck goes into.</summary>
    public string LobbyId { get; set; } = string.Empty;

    public override void _Ready()
    {
        ZIndex = 100;
        AddThemeStyleboxOverride("panel", MatchStyle.Box(MatchStyle.Panel, MatchStyle.Gold.Darkened(.65f), margin: 0));

        var rahmen = new MarginContainer();
        rahmen.AddThemeConstantOverride("margin_left", 24);
        rahmen.AddThemeConstantOverride("margin_right", 24);
        rahmen.AddThemeConstantOverride("margin_top", 20);
        rahmen.AddThemeConstantOverride("margin_bottom", 20);
        AddChild(rahmen);

        var spalte = new VBoxContainer();
        spalte.AddThemeConstantOverride("separation", 12);
        rahmen.AddChild(spalte);

        spalte.AddChild(MatchStyle.Label("deck_import.title", 20, MatchStyle.Text));
        _recipient = MatchStyle.Label("deck_import.recipient.personal", 16, MatchStyle.Gold);
        _recipient.Name = "DeckImportRecipient"; spalte.AddChild(_recipient);
        TrySetTargetSeat(TargetSeat);
        spalte.AddChild(Hinweis("deck_import.description"));

        _name = new LineEdit
        {
            Name = "DeckName",
            PlaceholderText = "deck_import.name_placeholder",
            Text = UiLocalization.Text("deck_import.default_name"),
            CustomMinimumSize = new Vector2(0, 44),
        };
        _name.AddThemeFontSizeOverride("font_size", 17);
        _name.TextChanged += _ => _draftRevision++;
        spalte.AddChild(_name);

        var zeile = new HBoxContainer();
        zeile.AddThemeConstantOverride("separation", 10);

        var datei = MatchStyle.Button("deck_import.choose_file");
        datei.AddThemeFontSizeOverride("font_size", 16);
        datei.Pressed += DateiWaehlen;
        zeile.AddChild(datei);

        _send = MatchStyle.Button("deck_import.submit", primary: true);
        _send.Name = "DeckImportSubmit";
        _send.AddThemeFontSizeOverride("font_size", 16);
        _send.Pressed += Submit;
        zeile.AddChild(_send);

        var schliessen = MatchStyle.Button("common.close");
        schliessen.Name = "DeckImportClose";
        schliessen.AddThemeFontSizeOverride("font_size", 16);
        schliessen.Pressed += () => QueueFree(); BackKey.Leaves(schliessen, BackKey.Dialog);
        zeile.AddChild(schliessen);

        spalte.AddChild(zeile);

        _text = new TextEdit
        {
            Name = "DeckText",
            PlaceholderText = "deck_import.text_placeholder",
            CustomMinimumSize = new Vector2(640, 260),
            WrapMode = TextEdit.LineWrappingMode.Boundary,
        };
        _text.AddThemeFontSizeOverride("font_size", 14);
        _text.TextChanged += () => _draftRevision++;
        spalte.AddChild(_text);

        _progress = new ProgressBar { Name = "DeckImportProgress", Visible = false,
            Indeterminate = true, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 16) };
        _progress.AddThemeStyleboxOverride("background", MatchStyle.Box(MatchStyle.Ink, margin: 0));
        _progress.AddThemeStyleboxOverride("fill", MatchStyle.Box(MatchStyle.Gold, margin: 0));
        spalte.AddChild(_progress);
        _status = Hinweis("deck_import.status.no_file");
        _status.Name = "DeckImportStatus";
        spalte.AddChild(_status);

        datei.GrabFocus();
    }

    /// <summary>
    /// Puts a deck into the editor, the way reading a file does.
    /// </summary>
    /// <remarks>
    /// A headless check cannot open a native file dialog, and it should not have to: the part
    /// worth checking is what happens after the text is in the box. This is the same entry the
    /// file path uses once it has read the bytes, so a check drives the real code.
    /// </remarks>
    public void SetDeck(string name, string text)
    {
        if (!string.IsNullOrWhiteSpace(name))
            _name.Text = name;

        _text.Text = text;
        SetzeStatus(UiLocalization.Text("deck_import.status.loaded", text.Length));
    }

    private static Label Hinweis(string text)
    {
        var label = MatchStyle.Label(text, 15, MatchStyle.Muted);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        return label;
    }

    /// <summary>
    /// Reads a deck list off disk and puts it in the editor.
    /// </summary>
    /// <remarks>
    /// The file is read here rather than by the server: the server is a remote process and may
    /// have no access to the player's disk at all. Reading it into the text field is also what
    /// lets the player see and correct the list before sending it - an import that goes straight
    /// from disk to server cannot be checked by the person who owns the deck.
    /// </remarks>
    private void DateiWaehlen()
    {
        var chooser = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = UiLocalization.Text("deck_import.file_title"),
            Filters = new[] { "*.txt;" + UiLocalization.Text("deck_import.file_filter") + ";text/plain",
                "*.text;" + UiLocalization.Text("deck_import.file_filter") + ";text/plain",
                "*.deck;" + UiLocalization.Text("deck_import.file_filter") + ";text/plain" },
        };

        AddChild(chooser);

        chooser.FileSelected += async pfad =>
        {
            chooser.QueueFree();
            await LoadDeckFileAsync(pfad);
        };

        chooser.Canceled += chooser.QueueFree;
        chooser.PopupCentered(new Vector2I(900, 620));
    }

    /// <summary>Uses the same validation and pending-state gate as the import button.</summary>
    public void Submit()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion()) return;
        Senden();
    }

    private void Senden()
    {
        if (_importPending || _fileReading) return;
        if (_text.Text.Length > TCGEngine.Server.UserDeckStore.MaxDeckChars)
        {
            SetzeStatus(UiLocalization.Text("deck_import.status.too_large", TCGEngine.Server.UserDeckStore.MaxDeckChars), true);
            return;
        }
        if (string.IsNullOrWhiteSpace(_text.Text))
        {
            SetzeStatus(UiLocalization.Text("deck_import.status.empty"), true);

            return;
        }

        if (string.IsNullOrWhiteSpace(LobbyId))
        {
            SetzeStatus(UiLocalization.Text("deck_import.status.no_room"), true);

            return;
        }

        // Signal handlers can refuse or reenter at once. Publish pending state first.
        _importPending = true;
        SetzeStatus(UiLocalization.Text("deck_import.status.sending"));
        UpdateImportBusy();
        EmitSignal(SignalName.ImportRequested, _name.Text.Trim(), _text.Text);
    }

    /// <summary>
    /// Shows the server's answer and re-enables sending.
    /// </summary>
    /// <remarks>
    /// Re-enabled even on failure: a deck list that names cards this server does not have is
    /// something the player can fix, and a dialog that stays dead after one rejection is a
    /// dialog they have to reopen for every attempt.
    /// </remarks>
    public void Antworte(bool ok, string nachricht)
    {
        _importPending = false;
        UpdateImportBusy();
        SetzeStatus(nachricht, !ok);

        EmitSignal(SignalName.ImportAnswered, ok, nachricht);
    }

    private void SetzeStatus(string text, bool fehler = false)
    {
        _status.Text = text;
        _status.AddThemeColorOverride(
            "font_color", fehler ? MatchStyle.Danger : MatchStyle.Muted);
    }
}
