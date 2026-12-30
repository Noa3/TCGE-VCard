// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

internal interface ICardArtworkContext
{
    string? ArtworkGameId { get; }
}

/// <summary>Scene-tree owned local artwork. Disk reads are threaded; native decode/upload stay on the main thread.</summary>
/// <remarks>
/// <para>
/// <b>Two sizes of a print.</b> The usual one is for hands, tables and lists: many at a time, each within
/// <see cref="MaximumTextureSide"/>. The detailed one is for the few places that show one card large
/// (<see cref="CardFace.Detailed"/>): the whole file, up to <see cref="MaximumDetailSide"/>, and a small file enlarged once with a
/// better filter than the graphics chip has. A face shows the usual print until the detailed one is there.
/// </para>
/// </remarks>
public partial class CardArtworkCache : Node
{
    internal sealed class Entry(string game, CardImageKey key, bool detail = false)
    {
        internal readonly string Game = game;
        internal readonly CardImageKey Key = key;
        internal readonly bool Detail = detail;
        internal readonly HashSet<CardFace> Users = new();
        internal ImageTexture? Texture;
        internal Task<(byte[]? Bytes, CardArtworkFiles.Presentation Metadata)>? Read;
        internal Task<Image?>? DetailRead;
        internal string Finish = "";
        internal string FoilTreatment = "";
        internal string ArtLayout = "";
        internal bool Textless;
        internal string Artist = "";
        internal ulong RetryAt;
        internal long Bytes;
        internal bool Invalidated;
        internal bool FailureReported;
        internal bool HasReadResult;
        internal bool IsLoading => !HasReadResult;
    }

    private const int MaximumEntries = 64;
    // Two disk workers and at most two more reads waiting for upload or a worker.
    private const int ReadWindow = 4;
    private ulong _nextWorkAt;
    // A desktop keeps a printing at the size its picture is stored in (one game 720, another 680 high). So does a phone with
    // enough memory: 443 pixels, the side the old budget left, are fewer than a large card has on its screen.
    internal static readonly long MaximumTextureBytes = (!OS.HasFeature("mobile") ? 256L : PhysicalMemory >= 5L << 30 ? 176L : 96L) * 1024 * 1024;
    private static long PhysicalMemory { get { using var memory = OS.GetMemoryInfo(); return memory.TryGetValue("physical", out var bytes) ? bytes.AsInt64() : 0; } }
    // Reserve a worst-case RGBA square for every entry so active tables cannot starve later identities.
    internal static readonly int MaximumTextureSide = (int)Math.Sqrt(MaximumTextureBytes * 3 / 4 / (4L * MaximumEntries));
    private readonly Dictionary<(string, CardImageKey), Entry> _entries = new();
    private readonly CardArtworkFiles _files = new();
    private readonly CancellationTokenSource _shutdown = new();
    private readonly SemaphoreSlim _reads = new(2);
    private readonly Func<string> _prepareRoot;
    private readonly object _rootGate = new();
    private string? _preparedRoot;
    private bool _retired;

    /// <summary>The longest side of a detailed print; the largest files are 3300 high and no screen shows a card in that size.</summary>
    internal const int MaximumDetailSide = 2048;
    /// <summary>A detailed print has at least this many lines, so that it can be looked at closely.</summary>
    internal const int MinimumDetailSide = 1440;
    // The large card, the one before it and one more: about 15 MB each at most.
    private const int MaximumDetails = 3;
    private readonly List<Entry> _details = new();

    public CardArtworkCache() : this(CardImageLoader.CaptureRootPreparation()) { }

    internal CardArtworkCache(Func<string> prepareRoot)
    { _prepareRoot = prepareRoot ?? throw new ArgumentNullException(nameof(prepareRoot)); }
    internal long TextureBytes { get; private set; }
    internal int EntryCount => _entries.Count;
    internal int CompletedReads { get; private set; }
    internal int ReportedReadFailures { get; private set; }
    internal Task? Retirement { get; private set; }
    internal bool IsAvailable => !_retired && GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion();

    private static CardArtworkCache? Current(SceneTree tree) =>
        tree.Root.HasMeta("card_artwork_cache")
        && tree.Root.GetMeta("card_artwork_cache").AsGodotObject() is CardArtworkCache cache
        && cache.IsAvailable ? cache : null;

    internal static CardArtworkCache For(SceneTree tree)
    {
        var root = tree.Root;
        if (Current(tree) is { } existing)
            return existing;
        var cache = new CardArtworkCache { Name = "CardArtworkCache", ProcessMode = ProcessModeEnum.Always };
        root.SetMeta("card_artwork_cache", cache);
        root.CallDeferred(Node.MethodName.AddChild, cache);
        return cache;
    }

    internal Entry? Acquire(CardFace user, string game, CardImageKey key)
    {
        if (!IsAvailable) return null;
        var address = (game, key);
        if (!_entries.TryGetValue(address, out var entry))
        {
            if (_entries.Count >= MaximumEntries)
            {
                var idle = _entries.Values.Where(e => e.Users.Count == 0 && e.Read is null).OrderBy(e => e.RetryAt).FirstOrDefault();
                if (idle is null) return null;
                Remove(idle);
            }
            entry = new Entry(game, key);
            _entries.Add(address, entry);
        }
        entry.Users.Add(user);
        if (entry.Texture is null) _nextWorkAt = 0;
        return entry;
    }

    internal void Release(CardFace user, Entry entry) => entry.Users.Remove(user);

    /// <summary>The detailed print of a card whose usual print is shown; null while all places are taken by faces in sight.</summary>
    internal Entry? AcquireDetail(CardFace user, string game, CardImageKey key)
    {
        if (!IsAvailable) return null;
        var entry = _details.FirstOrDefault(e => e.Game == game && e.Key == key);
        if (entry is null)
        {
            if (_details.Count >= MaximumDetails)
            {
                var idle = _details.FirstOrDefault(e => e.Users.Count == 0 && e.DetailRead is null);
                if (idle is null) return null;
                DropTexture(idle); _details.Remove(idle);
            }
            entry = new Entry(game, key, detail: true);
        }
        // The one asked for last stands at the end, so the oldest idle one makes way first.
        _details.Remove(entry); _details.Add(entry);
        entry.Users.Add(user);
        if (entry.Texture is null && entry.DetailRead is null) entry.DetailRead = ReadDetailAsync(entry, _shutdown.Token);
        return entry;
    }

    /// <summary>The size a detailed print is kept in: the file's own, a small one enlarged, a huge one reduced.</summary>
    internal static Vector2I DetailSize(Vector2I file)
    {
        var longest = Math.Max(file.X, file.Y);
        // Twice is the most the filter was measured to improve; a tiny picture stays a small one.
        var side = Math.Min(MaximumDetailSide, Math.Max(longest, Math.Min(MinimumDetailSide, longest * 2)));
        return side == longest ? file : new Vector2I(Math.Max(1, (int)((long)file.X * side / longest)), Math.Max(1, (int)((long)file.Y * side / longest)));
    }

    // Decoded, enlarged and reduced away from the scene's thread: a print of this size would cost several frames there.
    private Task<Image?> ReadDetailAsync(Entry entry, CancellationToken cancellation) => Task.Run(() =>
    {
        cancellation.ThrowIfCancellationRequested();
        string basis;
        lock (_rootGate) basis = _preparedRoot ??= _prepareRoot();
        if (_files.Read(System.IO.Path.Combine(basis, entry.Game), entry.Key) is not { } bytes) return null;
        var image = new Image();
        if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.IsEmpty()) { image.Dispose(); return null; }
        var size = DetailSize(image.GetSize());
        if (size != image.GetSize()) image.Resize(size.X, size.Y, Image.Interpolation.Lanczos);
        image.Convert(Image.Format.Rgba8);
        image.GenerateMipmaps();
        return (Image?)image;
    }, cancellation);

    private void FinishDetails()
    {
        for (var i = _details.Count - 1; i >= 0; i--)
        {
            var entry = _details[i];
            if (entry.DetailRead is not { IsCompleted: true } read) continue;
            entry.DetailRead = null;
            using var image = read.Status == TaskStatus.RanToCompletion ? read.Result : null;
            _ = read.Exception;
            // Without a detailed print the usual one stays; the next face that asks reads again.
            if (image is null || entry.Invalidated || entry.Users.Count == 0) { _details.RemoveAt(i); continue; }
            entry.Texture = ImageTexture.CreateFromImage(image);
            Notify(entry);
        }
    }

    /// <summary>A print of this game was stored or replaced; for views that keep small copies of their own.</summary>
    internal static event Action<string>? PrintsChanged;

    /// <summary>A shown card has no local picture (raised once per face's first read, on the scene thread).</summary>
    internal static event Action<string, CardImageKey>? PictureMissing;

    internal static void Refresh(SceneTree tree, string game, CardImageKey? saved = null)
    {
        PrintsChanged?.Invoke(game);
        // A same-frame replacement can be auto-renamed while the old native node still exists.
        var cache = Current(tree);
        if (cache is null) return;
        cache._nextWorkAt = 0;
        foreach (var detail in cache._details.Where(e => e.Game == game && (saved is null || CardArtworkFiles.ShouldRefresh(e.Key, saved.Value))).ToArray())
        {
            // Its faces fall back to the usual print and ask again once that one is read anew.
            detail.Invalidated = true; cache._details.Remove(detail); cache.DropTexture(detail); Notify(detail);
            // A read that is still under way belongs to nobody any more.
            detail.DetailRead?.ContinueWith(static finished => { _ = finished.Exception; if (finished.Status == TaskStatus.RanToCompletion) finished.Result?.Dispose(); }, TaskScheduler.Default);
        }
        foreach (var entry in cache._entries.Values.Where(e => e.Game == game &&
            (saved is null || CardArtworkFiles.ShouldRefresh(e.Key, saved.Value))).ToArray())
        {
            entry.Invalidated = true;
            entry.HasReadResult = false;
            entry.RetryAt = 0;
            cache.DropTexture(entry);
            Notify(entry);
        }
    }

    public override void _Process(double delta)
    {
        if (!IsAvailable) return;
        if (_details.Count > 0) FinishDetails();
        var now = Time.GetTicksMsec();
        if (now < _nextWorkAt) return;
        // One upload per frame bounds the burst when an entire hand becomes visible.
        Entry? completed = null;
        foreach (var candidate in _entries.Values)
            if (candidate.Read?.IsCompleted == true) { completed = candidate; break; }
        if (completed is not null)
        {
            var firstResult = !completed.HasReadResult;
            var read = completed.Read!; completed.Read = null; CompletedReads++;
            if (read.IsFaulted)
            {
                var error = read.Exception; // Observe every completed fault, including revoked/obsolete leases.
                if (!completed.Invalidated && completed.Users.Count > 0 && !completed.FailureReported)
                {
                    completed.FailureReported = true; ReportedReadFailures++;
                    // Exception messages/paths can contain card identities or credentials. Only publish the type.
                    GD.Print($"[Artwork] Local artwork read failed ({error?.GetBaseException().GetType().Name ?? "Unknown"}); keeping placeholder and retrying.");
                }
            }
            if (!completed.Invalidated && completed.Users.Count > 0 && read.Status == TaskStatus.RanToCompletion && read.Result.Bytes is { } bytes)
            {
                using var image = new Image();
                if (image.LoadPngFromBuffer(bytes) == Error.Ok && !image.IsEmpty())
                {
                    var longest = Math.Max(image.GetWidth(), image.GetHeight());
                    if (longest > MaximumTextureSide)
                        image.Resize(Math.Max(1, image.GetWidth() * MaximumTextureSide / longest), Math.Max(1, image.GetHeight() * MaximumTextureSide / longest), Image.Interpolation.Lanczos);
                    image.Convert(Image.Format.Rgba8);
                    // A hand card shows a print at a third of its size: without the smaller steps its text falls apart.
                    image.GenerateMipmaps();
                    var size = (long)image.GetDataSize();
                    foreach (var idle in _entries.Values.Where(e => e.Users.Count == 0 && e.Texture is not null).ToArray())
                        if (TextureBytes + size > MaximumTextureBytes) DropTexture(idle);
                    if (TextureBytes + size <= MaximumTextureBytes)
                    {
                        completed.Texture = ImageTexture.CreateFromImage(image);
                        completed.FailureReported = false;
                        completed.Finish = read.Result.Metadata.Finish;
                        completed.FoilTreatment = read.Result.Metadata.FoilTreatment;
                        completed.ArtLayout = read.Result.Metadata.ArtLayout;
                        completed.Textless = read.Result.Metadata.Textless;
                        completed.Artist = read.Result.Metadata.Artist;
                        completed.Bytes = size; TextureBytes += size;
                    }
                }
            }
            // If the last face went away, no pixels were installed. Reopening the
            // card should read immediately, not spend five seconds showing a miss.
            var discarded = completed.Invalidated || completed.Users.Count == 0;
            completed.HasReadResult = !discarded;
            completed.RetryAt = discarded ? 0 : now + 5000;
            completed.Invalidated = false;
            // Retrying an unchanged miss/fault is internal work, not a visible loading transition.
            if (completed.Texture is not null || firstResult && completed.HasReadResult) Notify(completed);
            // A face that found no local picture: a game that loads pictures as they are first seen may ask for it.
            if (completed.Texture is null && firstResult && completed.HasReadResult) PictureMissing?.Invoke(completed.Game, completed.Key);
        }
        if (!IsAvailable) return;
        // Do not enqueue an entire gallery behind two readers. Reconsider live leases
        // after each upload, before spending spare capacity on old misses.
        var inFlight = 0;
        _nextWorkAt = ulong.MaxValue;
        foreach (var entry in _entries.Values)
        {
            if (entry.Read is not null) inFlight++;
            else if (entry.Users.Count > 0 && entry.Texture is null)
                _nextWorkAt = Math.Min(_nextWorkAt, entry.RetryAt);
        }
        if (_nextWorkAt <= now)
        {
            for (var pass = 0; pass < 2 && inFlight < ReadWindow; pass++)
            {
                foreach (var entry in _entries.Values)
                {
                    if (entry.Users.Count == 0 || entry.Texture is not null || entry.Read is not null
                        || now < entry.RetryAt || entry.HasReadResult != (pass == 1)) continue;
                    entry.Invalidated = false;
                    entry.Read = ReadAsync(entry, _shutdown.Token);
                    if (++inFlight == ReadWindow) break;
                }
            }
        }
        if (inFlight > 0) _nextWorkAt = 0;
    }

    private Task<(byte[]? Bytes, CardArtworkFiles.Presentation Metadata)> ReadAsync(Entry entry, CancellationToken cancellation) => Task.Run(async () =>
    {
        try
        {
            await _reads.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                cancellation.ThrowIfCancellationRequested();
                string basis;
                lock (_rootGate) basis = _preparedRoot ??= _prepareRoot();
                var root = System.IO.Path.Combine(basis, entry.Game);
                // Root probing blocks and may return after this scene has already retired.
                cancellation.ThrowIfCancellationRequested();
                var bytes = _files.Read(root, entry.Key);
                return (bytes, new CardArtworkFiles.Presentation());
            }
            finally { _reads.Release(); }
        }
        catch (OperationCanceledException) { return ((byte[]?)null, new CardArtworkFiles.Presentation()); }
    });

    private static void Notify(Entry entry)
    {
        foreach (var face in entry.Users.ToArray())
            if (GodotObject.IsInstanceValid(face) && face.IsInsideTree()) face.OnArtworkChanged(entry);
            else entry.Users.Remove(face);
    }

    private void DropTexture(Entry entry)
    {
        // Invalidate users before releasing the shared native wrapper.
        var texture = entry.Texture; entry.Texture = null;
        entry.Finish = "";
        entry.FoilTreatment = ""; entry.ArtLayout = ""; entry.Textless = false;
        entry.Artist = "";
        TextureBytes -= entry.Bytes; entry.Bytes = 0;
        texture?.Dispose();
    }

    private void Remove(Entry entry)
    { DropTexture(entry); _entries.Remove((entry.Game, entry.Key)); }

    public override void _ExitTree()
    {
        if (_retired) return;
        _retired = true;
        var root = GetTree().Root;
        if (root.HasMeta("card_artwork_cache")
            && ReferenceEquals(root.GetMeta("card_artwork_cache").AsGodotObject(), this))
            root.RemoveMeta("card_artwork_cache");
        _shutdown.Cancel();
        var pending = _entries.Values.Where(e => e.Read is not null).Select(e => (Task)e.Read!)
            .Concat(_details.Where(e => e.DetailRead is not null).Select(e => (Task)e.DetailRead!.ContinueWith(
                static finished => { _ = finished.Exception; if (finished.Status == TaskStatus.RanToCompletion) finished.Result?.Dispose(); }, TaskScheduler.Default))).ToArray();
        foreach (var entry in _entries.Values.Concat(_details)) { entry.Users.Clear(); DropTexture(entry); }
        _entries.Clear(); _details.Clear();
        // No Godot callbacks escape tree exit; dispose the lock only after all readers release it.
        Retirement = Task.WhenAll(pending).ContinueWith(finished => {
            // Faults arriving after native retirement have no scene consumer; still observe their aggregate.
            _ = finished.Exception;
            _reads.Dispose(); _shutdown.Dispose();
        }, TaskScheduler.Default);
    }
}
