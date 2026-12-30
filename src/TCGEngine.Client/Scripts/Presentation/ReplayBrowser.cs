// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

using System.Text;
using System.Text.Json;
using TCGEngine.Client.Net;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The list of replays a server or this device holds, and the way into watching one.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a window and not a menu entry.</b> The replay archive is the one part of the game whose
/// content is not decided by the engine: how many are worth keeping, which one a player wants to
/// look at, and what "looking at" means. Watching plays the recording on the match screen
/// (<see cref="ReplayViewer"/>); the details show the header facts.
/// </para>
///
/// <para>
/// Existing archive routes are participant-scoped. The active connection supplies an
/// origin-bound credential; missing credentials never fall back to anonymous reads.
/// Retiring this screen cancels its outstanding reads.
/// </para>
///
/// <para>
/// <b>This device.</b> Matches started or hosted from this client are kept in its own replay folder
/// (<see cref="LocalDirectory"/>), and those are listed without any server: the quick games against a
/// bot end with the server that recorded them, so a list that needed it would never show them.
/// </para>
/// </remarks>
public partial class ReplayBrowser : PanelContainer
{
    /// <summary>Raised when the player closes the list.</summary>
    public event Action? Geschlossen;

    /// <summary>Raised with a recording's text and name when the player asks to watch it.</summary>
    public event Action<string, string>? WatchRequested;

    /// <summary>The server's base address, without a trailing slash.</summary>
    public string Basis { get; set; } = string.Empty;
    public Func<string?>? ReplayAuthorization { get; set; }

    /// <summary>Where servers started from this client keep their replays; null lists only the connected server's.</summary>
    public string? LocalDirectory { get; set; }

    /// <summary>Whether a recording file can be opened from anywhere on this device.</summary>
    public bool OffersFiles { get; set; }

    private OptionButton? _source;
    private FileDialog? _openChooser;
    private int? _deviceCount;

    /// <summary>True while the list shows this device's replays instead of the server's.</summary>
    public bool DeviceSource => _source is { } source && source.Selected == 1;
    private readonly CancellationTokenSource _requests = new();
    private int _refreshVersion;
    private int _readVersion;
    private int? _listedCount;
    private string? _observedOrigin;
    private string? _observedAuthorization;
    private bool _retired;
    private FileDialog? _saveChooser;

    private bool IsCurrentReplayContext(int version, string? authorization, string origin) =>
        !_retired && GodotObject.IsInstanceValid(this) && IsInsideTree() && !IsQueuedForDeletion()
        && IsVisibleInTree() && version == _refreshVersion && origin == Basis
        && !string.IsNullOrEmpty(authorization) && authorization == ReplayAuthorization?.Invoke();

    private void CloseSaveChooser(FileDialog? chooser)
    {
        if (ReferenceEquals(_saveChooser, chooser)) _saveChooser = null;
        if (chooser is null || !GodotObject.IsInstanceValid(chooser) || chooser.IsQueuedForDeletion()) return;
        chooser.Hide();
        chooser.QueueFree();
    }

    public override void _Process(double delta)
    {
        if (!_retired && !DeviceSource && _observedOrigin is not null
            && (Basis != _observedOrigin || ReplayAuthorization?.Invoke() != _observedAuthorization))
            Aktualisieren();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _listedCount is { } count) ShowListingStatus(count);
        if (what == NotificationTranslationChanged && _deviceCount is { } stored) ShowDeviceStatus(stored);
    }

    private void ShowListingStatus(int count)
    {
        SagStatus(count == 0 ? UiLocalization.Text("replay.access.empty") : UiLocalization.Text("replay.access.count", count), false);
        _listedCount = count;
    }

    private void ShowDeviceStatus(int count)
    {
        SagStatus(count == 0 ? UiLocalization.Text("replay.device.empty") : UiLocalization.Text("replay.device.count", count), false);
        _deviceCount = count;
    }

    public override void _ExitTree()
    {
        _retired = true;
        ++_refreshVersion;
        ++_readVersion;
        _requests.Cancel();
        _requests.Dispose();
    }

    private ReplayArchiveClient ReplayHttp() => new(Basis, () => ReplayAuthorization?.Invoke());

    private ItemList _liste = null!;
    private Label _status = null!;
    private VBoxContainer _detail = null!;

    /// <summary>What the server's list endpoint returns, as far as this window uses it.</summary>
    private sealed record ReplayDatei(string Name, long Bytes, string? WrittenAt);

    /// <inheritdoc/>
    public override void _Ready()
    {
        // The browser covers the screen it was opened from: a dimmed veil with one centred surface,
        // not a loose box in a corner that lets the lobby show through its own text.
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        using (var veil = new StyleBoxFlat { BgColor = new Color(UiLook.Now.Veil + "c4") })
            AddThemeStyleboxOverride("panel", veil);
        var rahmen = FrontendStyle.Surface(28, featured: true);
        rahmen.CustomMinimumSize = new Vector2(920, 640);
        rahmen.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        rahmen.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        var spalte = FrontendStyle.Column(12);
        rahmen.AddChild(spalte);

        var kopf = FrontendStyle.Row(12);
        spalte.AddChild(kopf);
        var titel = FrontendStyle.Heading("replay.title", 30);
        titel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        kopf.AddChild(titel);
        if (LocalDirectory is not null)
        {
            // A connected player starts with the server's list, everyone else with what this device kept.
            _source = FrontendStyle.Choice("ReplaySource");
            _source.AddItem("replay.source.server");
            _source.AddItem("replay.source.device");
            _source.TooltipText = "replay.source.help";
            _source.Select(string.IsNullOrEmpty(ReplayAuthorization?.Invoke()) ? 1 : 0);
            _source.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            _source.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            _source.CustomMinimumSize = new Vector2(260, 42);
            _source.ItemSelected += _ => Aktualisieren();
            kopf.AddChild(_source);
        }

        _status = new Label
        {
            Text = UiLocalization.Text("replay.loading"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _status.AddThemeColorOverride("font_color", MatchStyle.Muted);
        spalte.AddChild(_status);

        _liste = new ItemList { Name = "ReplayList", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        FrontendStyle.StyleList(_liste);
        spalte.AddChild(_liste);

        spalte.AddChild(FrontendStyle.Section("replay.details"));

        _detail = new VBoxContainer { CustomMinimumSize = new Vector2(0, 120) };
        spalte.AddChild(_detail);

        var auswahl = FrontendStyle.Row(8);

        var ansehen = FrontendStyle.Action("replay.watch", true);
        ansehen.Name = "WatchReplay";
        ansehen.TooltipText = "replay.watch_help";
        UiActionGlyphs.Apply(ansehen, UiActionGlyph.Start);
        ansehen.Pressed += () => _ = SieheGewaehltes();
        auswahl.AddChild(ansehen);

        var oeffnen = FrontendStyle.Action("replay.open");
        oeffnen.Pressed += () => _ = OeffneGewaehltes();
        auswahl.AddChild(oeffnen);

        var speichern = FrontendStyle.Action("replay.save");
        UiActionGlyphs.Apply(speichern, UiActionGlyph.Save);
        speichern.Pressed += () => _ = SpeichereGewaehltes();
        auswahl.AddChild(speichern);

        spalte.AddChild(auswahl);

        var knoepfe = FrontendStyle.Row(8);

        var neu = FrontendStyle.Action("replay.refresh");
        UiActionGlyphs.Apply(neu, UiActionGlyph.Refresh);
        neu.Pressed += () => Aktualisieren();
        knoepfe.AddChild(neu);

        if (OffersFiles)
        {
            var datei = FrontendStyle.Action("replay.open_file");
            datei.Name = "OpenReplayFile";
            datei.TooltipText = "replay.open_file_help";
            UiActionGlyphs.Apply(datei, UiActionGlyph.Import);
            datei.Pressed += OeffneDatei;
            knoepfe.AddChild(datei);
        }

        knoepfe.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        var schliessen = FrontendStyle.Action("common.close");
        UiActionGlyphs.Apply(schliessen, UiActionGlyph.Close);
        schliessen.Pressed += () => Geschlossen?.Invoke(); BackKey.Leaves(schliessen);
        knoepfe.AddChild(schliessen);

        spalte.AddChild(knoepfe);

        AddChild(rahmen);

        // Das Laden beginnt hier und nicht erst, wenn jemand es anstoesst. Ein Fenster, das
        // zwar gebaut wird und dann leer bleibt, ist schlimmer als keines: es sieht aus wie
        // "der Server hat nichts", und das ist eine Behauptung, die man nicht belegt hat.
        CallDeferred(nameof(Aktualisieren));
    }

    /// <summary>
    /// Fetches the list from the server and fills the window.
    /// </summary>
    /// <remarks>
    /// <b>Fetched every time.</b> Another player can finish a game between two visits, and a list
    /// that only refreshed on open would quietly be wrong. The cost is one small request per
    /// visit, which is cheaper than a stale answer.
    /// </remarks>
    public async void Aktualisieren()
    {
        if (_retired || !IsInsideTree()) return;
        var version = ++_refreshVersion;
        ++_readVersion;
        var authorization = ReplayAuthorization?.Invoke();
        _observedOrigin = Basis;
        _observedAuthorization = authorization;
        CloseSaveChooser(_saveChooser);
        _liste.Clear();
        foreach (var child in _detail.GetChildren())
        {
            _detail.RemoveChild(child);
            child.QueueFree();
        }
        if (DeviceSource)
        {
            // Nothing to watch for: the folder belongs to this device, not to a connection.
            _observedOrigin = null;
            await ListeGeraet(version);
            return;
        }
        if (string.IsNullOrWhiteSpace(Basis))
        {
            SagStatus(UiLocalization.Text("replay.no_server_address"), true);

            return;
        }

        SagStatus(UiLocalization.Text("replay.loading"), false);
        if (string.IsNullOrEmpty(authorization))
        {
            SagStatus(UiLocalization.Text("replay.access.session_required"), true);
            return;
        }

        try
        {
            using var http = ReplayHttp();
            var json = await http.ListAsync(_requests.Token);
            if (!IsInsideTree() || version != _refreshVersion || authorization != ReplayAuthorization?.Invoke()) return;

            var dateien = JsonSerializer.Deserialize<List<ReplayDatei>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            _liste.Clear();

            foreach (var datei in dateien ?? [])
            {
                var kb = datei.Bytes / 1024.0;

                // The key stands outside the interpolation, where the export's catalogue reduction reads literal keys.
                var written = datei.WrittenAt ?? UiLocalization.Text("replay.no_date");
                _liste.AddItem($"{datei.Name}  ({kb:0.#} kB, {written})");
                _liste.SetItemMetadata(_liste.ItemCount - 1, datei.Name);
            }

            ShowListingStatus((dateien ?? []).Count);
        }
        catch (Exception ex)
        {
            if (version == _refreshVersion) SagStatus(UiLocalization.Text("replay.list_failed", ex.Message), true);
        }
    }

    /// <summary>
    /// Fetches one replay and shows what it contains.
    /// </summary>
    /// <remarks>
    /// <b>Counted, not rendered.</b> What a reader shows is a decision about the game's past that
    /// nobody has made yet. It shows the header facts - the two players, how many actions, which
    /// format - and says plainly that the move list is not drawn. A reader that showed a header and
    /// nothing else would look like a broken one; one that says so does not.
    /// </remarks>
    private async Task OeffneGewaehltes()
    {
        var name = GewaehlterName();
        if (name is null)
        {
            SagStatus(UiLocalization.Text("replay.select_first"), true);

            return;
        }

        if (DeviceSource)
        {
            var version = ++_readVersion;
            var lokal = await LiesLokal(name);
            if (_retired || !IsInsideTree() || version != _readVersion || !DeviceSource) return;
            if (lokal is null) { SagStatus(UiLocalization.Text("replay.not_readable"), true); return; }
            ZeigeDetail(name, lokal);
            return;
        }

        try
        {
            var version = ++_readVersion;
            var authorization = ReplayAuthorization?.Invoke();
            using var http = ReplayHttp();
            var json = await http.DownloadAsync(name, _requests.Token);
            if (!IsInsideTree() || version != _readVersion || authorization != ReplayAuthorization?.Invoke()) return;

            ZeigeDetail(name, json);
        }
        catch (Exception ex)
        {
            SagStatus(UiLocalization.Text("replay.open_failed", ex.Message), true);
        }
    }

    /// <summary>
    /// Writes one replay to a file the player chooses.
    /// </summary>
    /// <remarks>
    /// <b>The bytes go through the same endpoint the reader uses.</b> A replay is evidence of what
    /// happened, and a player who wants to keep one has the same right to it as the server has to
    /// store it. The name is validated on the way in, and this window never assembles a path
    /// itself - the server does.
    /// </remarks>
    private async Task SpeichereGewaehltes()
    {
        if (_retired || !IsInsideTree() || !IsVisibleInTree()) return;
        var name = GewaehlterName();
        if (name is null)
        {
            SagStatus(UiLocalization.Text("replay.select_first"), true);

            return;
        }

        if (DeviceSource) { SpeichereLokal(name); return; }

        var version = _refreshVersion;
        var authorization = ReplayAuthorization?.Invoke();
        var origin = Basis;
        if (!IsCurrentReplayContext(version, authorization, origin)) { Aktualisieren(); return; }
        CloseSaveChooser(_saveChooser);
        var chooser = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = UiLocalization.Text("replay.save_dialog_title"),
            Filters = new[] { "*.json;Replay;application/json" },
            CurrentFile = name,
        };

        _saveChooser = chooser;
        AddChild(chooser);

        chooser.FileSelected += async pfad =>
        {
            try
            {
                if (!IsCurrentReplayContext(version, authorization, origin)
                    || !GodotObject.IsInstanceValid(chooser) || chooser.IsQueuedForDeletion()
                    || !ReferenceEquals(_saveChooser, chooser)) return;
                using var http = ReplayHttp();
                var inhalt = await http.DownloadAsync(name, _requests.Token);
                if (!IsCurrentReplayContext(version, authorization, origin)
                    || !ReferenceEquals(_saveChooser, chooser)) return;

                System.IO.File.WriteAllText(pfad, inhalt);

                SagStatus(UiLocalization.Text("replay.saved", pfad), false);
            }
            catch (Exception ex)
            {
                if (IsCurrentReplayContext(version, authorization, origin)) SagStatus(UiLocalization.Text("replay.save_failed", ex.Message), true);
            }
            finally
            {
                CloseSaveChooser(chooser);
            }
        };

        chooser.Canceled += () => CloseSaveChooser(chooser);
        chooser.PopupCentered(new Vector2I(820, 560));
    }

    private void ZeigeDetail(string name, string json)
    {
        foreach (var kind in _detail.GetChildren())
            kind.QueueFree();

        // Der Kopf ist JSON mit einer unbekannten genauen Form. Statt ein Schema zu raten,
        // wird gemessen und benannt, was wirklich drinsteht - und wenn es unlesbar ist, wird
        // das gesagt statt eine leere Anzeige gezeigt.
        try
        {
            using var dokument = JsonDocument.Parse(json);
            var wurzel = dokument.RootElement;

            var zeilen = 0;
            foreach (var feld in ZeilenVon(wurzel))
                _detail.AddChild(new Label { Text = $"{feld.Key}: {feld.Value}" });

            zeilen = _detail.GetChildCount();

            // Und die Zahl, auf die es ankommt: die Aktionen.
            //
            // Das Feld heisst "Entries", nicht "actions" - gemessen an einer echten Datei, die
            // der Client selbst geschrieben hat: 329 Eintraege, vom Pass in Zug 1 bis zu einem
            // Schadenseintrag. Eine Anzeige, die nach "actions" sucht, zeigt null an und
            // behauptet damit, die Partie sei leer gewesen.
            var aktionen = 0;
            if (wurzel.TryGetProperty("Entries", out var liste) && liste.ValueKind == JsonValueKind.Array)
                aktionen = liste.GetArrayLength();

            _detail.AddChild(new Label
            {
                Text = UiLocalization.Text("replay.action_count", aktionen),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });

            _detail.AddChild(new Label
            {
                Text = UiLocalization.Text("replay.moves_not_shown"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });

            SagStatus(UiLocalization.Text("replay.read_summary", name, zeilen, aktionen), false);
        }
        catch (Exception ex)
        {
            _detail.AddChild(new Label
            {
                Text = UiLocalization.Text("replay.unreadable_json", ex.Message),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });

            SagStatus(UiLocalization.Text("replay.not_readable"), true);
        }
    }

    /// <summary>The top-level fields of a replay, as label text.</summary>
    private static IEnumerable<KeyValuePair<string, string>> ZeilenVon(JsonElement wurzel)
    {
        if (wurzel.ValueKind != JsonValueKind.Object)
        {
            yield return new(UiLocalization.Text("replay.content_label"), UiLocalization.Text("replay.json_type", wurzel.ValueKind));

            yield break;
        }

        foreach (var feld in wurzel.EnumerateObject())
        {
            var wert = feld.Value.ValueKind switch
            {
                JsonValueKind.String => feld.Value.GetString() ?? "",
                JsonValueKind.Array => UiLocalization.Text("replay.array_entries", feld.Value.GetArrayLength()),
                JsonValueKind.Object => UiLocalization.Text("replay.object_placeholder"),
                _ => feld.Value.ToString(),
            };

            if (wert.Length > 90)
                wert = wert[..90] + "…";

            yield return new(feld.Name, wert);
        }
    }

    private string? GewaehlterName()
    {
        var gewaehlt = _liste.GetSelectedItems();
        if (gewaehlt.Length == 0)
            return null;

        return _liste.GetItemMetadata(gewaehlt[0]).AsString();
    }

    /// <summary>Lists this device's replay folder; the archive reads every file it names, so off the scene thread.</summary>
    private async Task ListeGeraet(int version)
    {
        SagStatus(UiLocalization.Text("replay.loading"), false);
        var verzeichnis = LocalDirectory!;
        IReadOnlyList<ReplayFileInfo> dateien;
        try
        {
            dateien = await Task.Run(() => new ReplayArchive(verzeichnis, 1).List());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (version == _refreshVersion && !_retired) SagStatus(UiLocalization.Text("replay.list_failed", ex.Message), true);
            return;
        }
        if (_retired || !IsInsideTree() || version != _refreshVersion || !DeviceSource) return;
        _liste.Clear();
        foreach (var datei in dateien)
        {
            _liste.AddItem($"{datei.Name}  ({datei.Bytes / 1024.0:0.#} kB, {datei.WrittenAt.ToLocalTime():g})");
            _liste.SetItemMetadata(_liste.ItemCount - 1, datei.Name);
        }
        ShowDeviceStatus(dateien.Count);
    }

    /// <summary>A replay of this device's folder as text, or null when it is not a readable replay.</summary>
    private async Task<string?> LiesLokal(string name)
    {
        var verzeichnis = LocalDirectory!;
        var bytes = await Task.Run(() => new ReplayArchive(verzeichnis, 1).ReadBytes(name));
        return bytes is null ? null : ReadText(bytes);
    }

    private static string ReadText(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>Fetches the chosen replay from wherever the list shows it and hands it to the viewer.</summary>
    private async Task SieheGewaehltes()
    {
        if (_retired || !IsInsideTree() || !IsVisibleInTree()) return;
        var name = GewaehlterName();
        if (name is null)
        {
            SagStatus(UiLocalization.Text("replay.select_first"), true);
            return;
        }
        var version = ++_readVersion;
        try
        {
            string? json;
            if (DeviceSource)
            {
                json = await LiesLokal(name);
                if (_retired || !IsInsideTree() || version != _readVersion || !DeviceSource) return;
            }
            else
            {
                var authorization = ReplayAuthorization?.Invoke();
                using var http = ReplayHttp();
                json = await http.DownloadAsync(name, _requests.Token);
                if (_retired || !IsInsideTree() || version != _readVersion || DeviceSource
                    || authorization != ReplayAuthorization?.Invoke()) return;
            }
            if (json is null) { SagStatus(UiLocalization.Text("replay.not_readable"), true); return; }
            WatchRequested?.Invoke(json, name);
        }
        catch (Exception ex)
        {
            if (version == _readVersion && !_retired) SagStatus(UiLocalization.Text("replay.open_failed", ex.Message), true);
        }
    }

    /// <summary>Copies a replay of this device's folder to a file the player chooses.</summary>
    private void SpeichereLokal(string name)
    {
        CloseSaveChooser(_saveChooser);
        var version = _refreshVersion;
        var chooser = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = UiLocalization.Text("replay.save_dialog_title"),
            Filters = new[] { "*.json;Replay;application/json" },
            CurrentFile = name,
        };
        _saveChooser = chooser;
        AddChild(chooser);
        chooser.FileSelected += async pfad =>
        {
            try
            {
                if (_retired || version != _refreshVersion || !DeviceSource || !ReferenceEquals(_saveChooser, chooser)) return;
                var verzeichnis = LocalDirectory!;
                var bytes = await Task.Run(() => new ReplayArchive(verzeichnis, 1).ReadBytes(name));
                if (_retired || version != _refreshVersion || !ReferenceEquals(_saveChooser, chooser)) return;
                if (bytes is null) { SagStatus(UiLocalization.Text("replay.not_readable"), true); return; }
                await System.IO.File.WriteAllBytesAsync(pfad, bytes);
                SagStatus(UiLocalization.Text("replay.saved", pfad), false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (!_retired) SagStatus(UiLocalization.Text("replay.save_failed", ex.Message), true);
            }
            finally
            {
                CloseSaveChooser(chooser);
            }
        };
        chooser.Canceled += () => CloseSaveChooser(chooser);
        chooser.PopupCentered(new Vector2I(820, 560));
    }

    /// <summary>Opens a replay file from anywhere on this device, for instance one saved from a server's list.</summary>
    private void OeffneDatei()
    {
        if (_retired || !IsInsideTree() || !IsVisibleInTree() || !OffersFiles) return;
        CloseOpenChooser(_openChooser);
        var chooser = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = UiLocalization.Text("replay.open_file_title"),
            Filters = new[] { "*.json;Replay;application/json" },
        };
        _openChooser = chooser;
        AddChild(chooser);
        chooser.FileSelected += async pfad =>
        {
            try
            {
                if (_retired || !ReferenceEquals(_openChooser, chooser)) return;
                var datei = new FileInfo(pfad);
                if (!datei.Exists || datei.Length > ReplayTimeline.MaxRecordingChars)
                {
                    SagStatus(UiLocalization.Text(datei.Exists ? "replay.viewer.too_large" : "replay.not_readable"), true);
                    return;
                }
                var bytes = await System.IO.File.ReadAllBytesAsync(pfad);
                if (_retired || !ReferenceEquals(_openChooser, chooser)) return;
                WatchRequested?.Invoke(ReadText(bytes), datei.Name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (!_retired) SagStatus(UiLocalization.Text("replay.open_failed", ex.Message), true);
            }
            finally
            {
                CloseOpenChooser(chooser);
            }
        };
        chooser.Canceled += () => CloseOpenChooser(chooser);
        chooser.PopupCentered(new Vector2I(820, 560));
    }

    private void CloseOpenChooser(FileDialog? chooser)
    {
        if (ReferenceEquals(_openChooser, chooser)) _openChooser = null;
        if (chooser is null || !GodotObject.IsInstanceValid(chooser) || chooser.IsQueuedForDeletion()) return;
        chooser.Hide();
        chooser.QueueFree();
    }

    /// <summary>
    /// What the window is currently saying, so a headless check can read it.
    /// </summary>
    /// <remarks>
    /// <b>Public for one reason.</b> A window whose text is private cannot be checked from
    /// outside, and an unchecked fetch is a fetch that might quietly fail forever. The text is
    /// already the window's whole state, so this exposes nothing new.
    /// </remarks>
    public string Statustext() => _status.Text;

    private void SagStatus(string text, bool warnung)
    {
        _listedCount = null;
        _deviceCount = null;
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree() || !GodotObject.IsInstanceValid(_status)) return;
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", warnung ? MatchStyle.Danger : MatchStyle.Muted);
    }
}
