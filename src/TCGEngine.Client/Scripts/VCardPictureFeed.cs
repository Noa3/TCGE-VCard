// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.Concurrent;
using Godot;
using TCGEngine.Client.Platform;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// Loads the VCard card pictures in the background once the player agreed, and goes on at the next start while some are
/// missing. The plan and the requests run on worker threads; this node only mirrors the preferences, the network and the
/// screen into them and tells the cards on screen when a picture arrived.
/// </summary>
/// <remarks>
/// Scripted <c>--visual-check</c> runs load nothing unless <c>--vcard-pictures-check</c> is given;
/// <c>--vcard-pictures-from=&lt;folder&gt;</c> then reads the pictures from a folder of already framed pictures
/// (named like the store's files) instead of the publisher's servers.
/// </remarks>
public partial class VCardPictureFeed : Node
{
    private static VCardPictureFeed? _current;
    private static volatile BackgroundPicturesStatus _status = BackgroundPicturesStatus.Off;

    private readonly ConcurrentQueue<CardImageKey> _saved = new();
    private Func<bool> _matchRunning = () => false, _held = () => false, _canAsk = () => false;
    private Action _ask = () => { };
    private string _decksRoot = "";
    private BackgroundPictureRunner? _runner;
    private IDisposable? _provider;
    private IReadOnlyList<CardImageKey>? _plan;
    private bool _starting, _counted;
    private readonly List<CardImageKey> _front = [];
    private double _clock, _quiet, _metrics = 99;
    private volatile bool _enabled, _allowMobile, _metered, _match, _heldNow, _paused;
    private ClientPreferences _preferences = new();

    /// <summary>What the loading does now; the options line and the main menu's bar read it.</summary>
    public static BackgroundPicturesStatus Status => _status;

    /// <summary>Whether this run may load or ask at all.</summary>
    public static bool Allowed => !ClientPreferences.IsVisualCheck || OS.GetCmdlineUserArgs().Contains("--vcard-pictures-check");

    /// <summary>Whether the pictures load in the background (so a screen needs no download dialog of its own).</summary>
    public static bool Enabled => _current?._enabled == true;

    /// <summary>Moves these pictures to the front of the queue, the first one first.</summary>
    public static void PromoteAll(IEnumerable<CardImageKey> keys) => _current?.Front(keys);

    private void Front(IEnumerable<CardImageKey> keys)
    {
        var list = keys.ToList();
        if (_runner is null) { _front.AddRange(list); return; }
        for (var i = list.Count - 1; i >= 0; i--) _runner.Promote(list[i]);
    }

    private IReadOnlyList<CardImageKey> _shown = [], _soon = [];

    /// <summary>
    /// What the running match shows this viewer now, and what the own deck may still bring: these load before everything else and
    /// without the long pause a match otherwise keeps. The feed forgets them itself when the match is over.
    /// </summary>
    public static void MatchShows(IReadOnlyList<CardImageKey> shown, IReadOnlyList<CardImageKey> soon)
    {
        if (_current is not { } feed || feed._shown.SequenceEqual(shown) && feed._soon.SequenceEqual(soon)) return;
        (feed._shown, feed._soon) = (shown, soon);
        feed._runner?.Want(shown, soon);
        if (OS.GetCmdlineUserArgs().Any(arg => arg.StartsWith("--vcard-pictures-from=", StringComparison.Ordinal)))
            GD.Print($"[Pictures] WANT {shown.Count} shown, {soon.Count} soon: {string.Join(" | ", shown.Select(key => key.Key))}");
    }

    /// <summary>Requests this session made, for scripted checks.</summary>
    public static int Requests => _current?._runner?.Requests ?? 0;

    public static void Attach(Node host, string decksRoot, Func<bool> matchRunning, Func<bool> held, Func<bool> canAsk, Action ask)
    {
        if (_current is { } existing && IsInstanceValid(existing) && existing.IsInsideTree()) return;
        _current = new VCardPictureFeed
        {
            Name = "VCardPictureFeed", _decksRoot = decksRoot, _matchRunning = matchRunning, _held = held, _canAsk = canAsk, _ask = ask,
        };
        host.AddChild(_current);
    }

    /// <summary>Reads the preferences again at once (the options just changed them).</summary>
    public static void Refresh() => _current?.ReadPreferences();

    /// <summary>Asks again now instead of after the wait that follows failures, and looks at the network again.</summary>
    public static void Retry()
    {
        if (_current is not { } feed) return;
        feed._metrics = 99; feed._runner?.RetryNow();
    }

    public override void _EnterTree() => CardArtworkCache.PictureMissing += Missing;

    public override void _ExitTree()
    {
        CardArtworkCache.PictureMissing -= Missing;
        Stop();
        if (ReferenceEquals(_current, this)) _current = null;
    }

    public override void _Notification(int what)
    {
        // Android puts the app to sleep: the worker idles while it sleeps and goes on when it wakes.
        if (what == NotificationApplicationPaused) _paused = true;
        // What failed while it fell asleep, without a network, is no reason to wait now.
        else if (what == NotificationApplicationResumed) { _paused = false; Retry(); }
    }

    private void Missing(string game, CardImageKey key)
    {
        if (game == VCardOffer.GameId) _runner?.Promote(key);
    }

    private void ReadPreferences()
    {
        _preferences = ClientPreferences.Load();
        _enabled = Allowed && _preferences.PicturesAnswered && _preferences.BackgroundPictures;
        _allowMobile = _preferences.PicturesOnMobileData;
    }

    public override void _Process(double delta)
    {
        _clock += delta; _metrics += delta;
        _match = _matchRunning(); _heldNow = _held();
        if (!_match) MatchShows([], []);
        if (_clock >= 1) { _clock = 0; ReadPreferences(); }
        // A loading that waits for another network looks for it more often than one that works.
        if (_metrics >= (_status.Phase == BackgroundPicturesPhase.WaitingForWifi ? 3 : 10)) { _metrics = 0; _metered = AndroidNetwork.IsMetered(); }
        while (_saved.TryDequeue(out var key)) CardArtworkCache.Refresh(GetTree(), VCardOffer.GameId, key);

        if (!_enabled && !_counted && Allowed && _preferences.PicturesAnswered && _runner is null && !_starting) CountStored();
        if (_enabled && _runner is null && !_starting) Begin();
        else if (!_enabled && _runner is not null) Stop();
        _status = _enabled && _runner is not null ? _runner.Status : _status.Phase == BackgroundPicturesPhase.Off ? _status : _status with { Phase = BackgroundPicturesPhase.Off };

        // The question: once, when the main menu stands and nothing else asks.
        if (Allowed && !_preferences.PicturesAnswered && _canAsk()) { _quiet += delta; if (_quiet >= 1.2) { _quiet = 0; _ask(); } }
        else _quiet = 0;
    }

    /// <summary>With the loading switched off: how many pictures there are, once, so that the menu can say it and offer the switch.</summary>
    private void CountStored()
    {
        _counted = true;
        var root = CardImageLoader.CaptureRootPreparation();
        _ = Task.Run(() =>
        {
            try
            {
                var store = new CardImageStore(root(), VCardOffer.GameId); store.Load();
                var plan = VCardPicturePlan.Build(VCardPictureCatalogue());
                var stored = plan.Select(store.Find).OfType<CardImage>().Where(image => File.Exists(image.Path)).ToList();
                var counted = new BackgroundPicturesStatus(BackgroundPicturesPhase.Off, stored.Count, plan.Count, stored.Sum(image => image.Size));
                Callable.From(() => { if (_runner is null) _status = counted; }).CallDeferred();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* Nothing to say about a folder that cannot be read. */ }
        });
    }

    private void Begin()
    {
        _starting = true;
        var root = CardImageLoader.CaptureRootPreparation();
        var decks = _decksRoot;
        var check = ClientPreferences.IsVisualCheck || OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--play-check=", StringComparison.Ordinal));
        var scripted = check
            ? OS.GetCmdlineUserArgs().Select(a => a.StartsWith("--vcard-pictures-from=", StringComparison.Ordinal) ? a["--vcard-pictures-from=".Length..] : null).FirstOrDefault(a => a is not null)
            : null;
        // Scripted runs only: a shorter pause between two requests, to see the end of a long plan.
        int? scriptedPause = check ? OS.GetCmdlineUserArgs()
            .Select(a => a.StartsWith("--vcard-pictures-pause=", StringComparison.Ordinal) && int.TryParse(a["--vcard-pictures-pause=".Length..], out var ms) ? ms : (int?)null)
            .FirstOrDefault(v => v is not null) : null;
        _ = Task.Run(() =>
        {
            try
            {
                var catalogue = VCardPictureCatalogue();
                if (_plan is null) { var (own, versions) = OwnDecks(decks, catalogue); _plan = VCardPicturePlan.Build(catalogue, own, versions); }
                var plan = _plan;
                var store = new CardImageStore(root(), VCardOffer.GameId);
                store.Load();
                ICardImageProvider provider;
                IDisposable? owned = null;
                if (scripted is not null) provider = new StoreFolderProvider(scripted);
                else
                {
                    var remote = new VCardCardImageProvider(new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler { AllowAutoRedirect = false })
                        { Timeout = TimeSpan.FromSeconds(20) }, catalogue, VCardArtworkFraming.Prepare, ownsClient: true);
                    provider = remote; owned = remote;
                }
                GD.Print($"[Pictures] START plan {plan.Count}, stored {plan.Count(k => store.Find(k) is not null)}");
                var runner = new BackgroundPictureRunner(store, provider, plan, new BackgroundPictureOptions
                {
                    Pause = TimeSpan.FromMilliseconds(scriptedPause ?? 800),
                    Enabled = () => _enabled, Metered = () => _metered, AllowMetered = () => _allowMobile,
                    MatchRunning = () => _match, Held = () => _heldNow || _paused,
                });
                Callable.From(() => Adopt(runner, owned)).CallDeferred();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
            {
                GD.Print($"[Pictures] The picture folder is not usable ({ex.GetType().Name}); nothing is loaded in the background.");
                Callable.From(() => _starting = false).CallDeferred();
            }
        });
    }

    private void Adopt(BackgroundPictureRunner runner, IDisposable? provider)
    {
        _starting = false;
        if (!_enabled || !IsInsideTree()) { runner.Dispose(); provider?.Dispose(); return; }
        _runner = runner; _provider = provider;
        runner.Saved += key => _saved.Enqueue(key);
        for (var i = _front.Count - 1; i >= 0; i--) runner.Promote(_front[i]);
        _front.Clear();
        runner.Want(_shown, _soon);
        runner.Start();
    }

    private void Stop()
    {
        _runner?.Dispose(); _runner = null;
        _provider?.Dispose(); _provider = null;
    }

    private static VCardCatalog VCardPictureCatalogue() => App.PictureCatalogue;

    /// <summary>The cards of the decks the player made and the pictures of their versions (best effort: a deck that cannot be read is skipped).</summary>
    private static (List<IReadOnlyList<string>> Cards, List<CardImageKey> Versions) OwnDecks(string root, VCardCatalog catalogue)
    {
        var decks = new List<IReadOnlyList<string>>(); var versions = new List<CardImageKey>();
        try
        {
            var library = new DeckLibrary(root);
            foreach (var entry in library.Entries().Take(80))
            {
                try
                {
                    if (entry.Problem is not null || VCardFormat.ByName(entry.FormatName) is not { } format) continue;
                    var builder = DeckFileLoadPolicy.Read(new VCardDeckSource(catalogue, format), library.Read(entry));
                    decks.Add(builder.Cards.ToArray());
                    versions.AddRange(builder.Cards.Distinct(StringComparer.Ordinal).SelectMany(id => builder.FinishCopies(id)
                        .Select(copy => VCardVersions.OwnPicture(catalogue.Require(id), copy.Finish))).OfType<CardImageKey>());
                }
                catch (Exception) { }
            }
        }
        catch (Exception) { }
        return (decks, versions);
    }

    /// <summary>Pictures from a folder of ready store files, for scripted runs without the publisher's servers.</summary>
    private sealed class StoreFolderProvider(string folder) : ICardImageProvider
    {
        public string Name => "Local picture folder";
        public async Task<CardImageFetch?> FetchAsync(CardImageKey key, CancellationToken cancellation = default)
        {
            var file = System.IO.Path.Combine(folder, key.Key + ".png");
            GD.Print("[Pictures] FETCH " + key.Key);
            if (!File.Exists(file)) return null;
            var bytes = await File.ReadAllBytesAsync(file, cancellation).ConfigureAwait(false);
            return new CardImageFetch(bytes, "file", CardImage.Compute(bytes));
        }
    }
}
