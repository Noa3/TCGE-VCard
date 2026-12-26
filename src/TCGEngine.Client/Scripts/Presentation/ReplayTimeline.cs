// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TCGEngine.Core;
using TCGEngine.Games.VCard;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>What the step that led to a frame was, named without anything its seat could not see.</summary>
public enum ReplayStepKind { Start, Passed, PlayedCard, UsedAbility, Attacked, Blocked, AssignedDamage, Answered, Conceded, Other }

/// <summary>Why a recording cannot be shown at all.</summary>
public enum ReplayRefusal { None, TooLarge, Unreadable, UnsupportedGame, NotPlayable }

/// <summary>One recorded position as the chosen seat saw it, kept compressed until it is shown.</summary>
/// <param name="Step">Recorded steps applied before this position; 0 is the dealt start.</param>
/// <param name="TurnNumber">The turn the position belongs to.</param>
/// <param name="Kind">What the step that led here was.</param>
/// <param name="Actor">The seat that took that step, or null for the start.</param>
/// <param name="View">The seat's view as the wire carries it, without offers or questions, gzip-compressed.</param>
public sealed record ReplayFrame(int Step, int TurnNumber, ReplayStepKind Kind, int? Actor, byte[] View);

/// <summary>A seat of the recorded match, counted from 0 as the rules count it.</summary>
public sealed record ReplaySeat(int Index, string DisplayName, bool IsBot);

/// <summary>
/// A recorded match played back once, with every position kept as one seat saw it.
/// </summary>
/// <remarks>
/// <para>
/// <b>The engine plays the recording, this class only watches.</b> <see cref="ReplayPlayer"/> rebuilds the match
/// from the recording's seed, decks and configuration and applies the recorded steps; this class asks for the
/// chosen seat's <see cref="PlayerView"/> after each one. A recording these rules refuse, or one that stops being
/// playable half way, is shown up to its last accepted step and says so.
/// </para>
/// <para>
/// <b>One seat's view, never the whole state.</b> Every frame is built by <see cref="MatchEngine.ViewFor"/>, the
/// same projection the server sends that seat in a live match, so the other seats' hands and libraries stay
/// hidden. The views go through the wire serializer, exactly as a received view does, and lose their offers and
/// questions: a recording can be watched, not played.
/// </para>
/// <para>
/// No Godot types, so the managed tests build and read real recordings with it.
/// </para>
/// </remarks>
public sealed class ReplayTimeline
{
    /// <summary>The longest recording text this client reads: far above any real match, far below a memory problem.</summary>
    public const int MaxRecordingChars = 32 * 1024 * 1024;

    private ReplayTimeline(MatchReplay replay, int seat, List<ReplayFrame> frames, string? stopDetail)
    {
        GameId = replay.GameId;
        Format = replay.Config.Options.TryGetValue("format", out var format) && !string.IsNullOrWhiteSpace(format) ? format : null;
        Seat = seat;
        Seats = Describe(replay);
        Frames = frames;
        RecordedSteps = replay.Entries.Count;
        StopDetail = stopDetail;
    }

    public string GameId { get; }

    /// <summary>The format the room played, or null when the recording names none.</summary>
    public string? Format { get; }

    /// <summary>The seat every frame shows.</summary>
    public int Seat { get; }

    public IReadOnlyList<ReplaySeat> Seats { get; }

    /// <summary>The dealt start and one frame per applied step, in order.</summary>
    public IReadOnlyList<ReplayFrame> Frames { get; }

    /// <summary>How many steps the recording holds.</summary>
    public int RecordedSteps { get; }

    /// <summary>True when playback stopped before the recording's end.</summary>
    public bool Stopped => Frames.Count - 1 < RecordedSteps;

    /// <summary>The engine's own words for why playback stopped early, for a tooltip or a log; null when it did not.</summary>
    public string? StopDetail { get; }

    /// <summary>
    /// Whether the engine's words say the recording was made with other rules, card data or game than these.
    /// </summary>
    /// <remarks>Read from <see cref="ReplayPlayer"/>'s fixed sentences, so the player is told "another version" instead of
    /// an engine message.</remarks>
    public static bool IsVersionMismatch(string? detail) => detail is not null
        && (detail.Contains("does not match the current", StringComparison.Ordinal)
            || detail.Contains("predates the replay repair", StringComparison.Ordinal));

    /// <summary>The seats of a recording, by index.</summary>
    public static IReadOnlyList<ReplaySeat> Describe(MatchReplay replay) =>
        replay.Config.Players.Select((player, index) => new ReplaySeat(index, player.DisplayName, player.IsBot)).ToArray();

    /// <summary>Reads a recording, or says why it cannot be read.</summary>
    public static MatchReplay? Read(string json, out ReplayRefusal refusal)
    {
        refusal = ReplayRefusal.None;
        if (json.Length > MaxRecordingChars) { refusal = ReplayRefusal.TooLarge; return null; }
        try
        {
            var replay = ReplayJson.Deserialize(json);
            if (replay?.Config?.Players is { Count: > 0 } && replay.Entries is not null && replay.Decks is not null
                && !string.IsNullOrWhiteSpace(replay.GameId))
                return replay;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException
            or ArgumentException or FormatException)
        {
        }
        refusal = ReplayRefusal.Unreadable;
        return null;
    }

    /// <summary>Whether this client has the rules to play a recording of the game back.</summary>
    public static bool Supports(string gameId) => gameId switch
    {
        VCardOffer.GameId => true,
        _ => false,
    };


    private static readonly SemaphoreSlim PlaybackGate = new(1, 1);



    /// <summary>
    /// Rules for one playback of a game, or null when this client cannot play that game back.
    /// </summary>
    /// <remarks>
    /// Built the way a server started from this client builds them: a game with a bundled catalogue over its starter
    /// cards and that catalogue, every other game through its own module registration. A recording made on a server with another
    /// card catalogue names cards these rules do not have, and its playback is refused rather than guessed.
    /// </remarks>
    /// <param name="freshPool">
    /// True to read a card pool of its own instead of the shared one: the retry when the shared pool already holds a
    /// deck of the same name with other cards, which the engine refuses.
    /// </param>
    public static IGameRules? CreateRules(string gameId, bool freshPool = false)
    {
        var registry = new SpielRegistry();
        string? error = null;
        var registered = gameId switch
        {
            VCardOffer.GameId => VCardOffer.RegisterIn(registry, out error),
            _ => false,
        };
        return registered && error is null ? registry.RegelnFuer(gameId) : null;
    }

    /// <summary>
    /// Plays a recording back and keeps every position as <paramref name="seat"/> saw it.
    /// </summary>
    /// <param name="progress">Called with the number of steps applied so far.</param>
    /// <returns>
    /// The timeline, or null with <paramref name="refusal"/> set when not even the dealt start could be shown;
    /// <paramref name="detail"/> then holds the engine's own words.
    /// </returns>
    public static ReplayTimeline? Build(MatchReplay replay, IGameRules rules, int seat, out ReplayRefusal refusal,
        out string? detail, Action<int>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(replay);
        ArgumentNullException.ThrowIfNull(rules);
        refusal = ReplayRefusal.None;
        detail = null;
        if (seat < 0 || seat >= replay.Config.Players.Count) throw new ArgumentOutOfRangeException(nameof(seat));
        var frames = new List<ReplayFrame>(replay.Entries.Count + 1);
        var next = (Kind: ReplayStepKind.Start, Actor: (int?)null);
        string? stop = null;
        PlaybackGate.Wait(cancellation);
        try
        {
            var player = new ReplayPlayer(replay, rules)
            {
                KeepAllStates = false,
                StepApplied = (step, engine) =>
                {
                    cancellation.ThrowIfCancellationRequested();
                    frames.Add(new ReplayFrame(step, engine.State.TurnNumber, next.Kind, next.Actor,
                        Compress(WithoutOffers(WireProtocol.Serialize(engine.ViewFor(new PlayerId(seat)))))));
                    if (step < replay.Entries.Count) next = Classify(replay.Entries[step], engine.State);
                    progress?.Invoke(step);
                },
            };
            var outcome = player.Run();
            stop = outcome.Divergence?.Reason;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // A recording these rules cannot follow is shown up to its last accepted position, never guessed past it.
            stop = exception.GetType().Name + ": " + exception.Message;
        }
        finally
        {
            PlaybackGate.Release();
        }
        if (frames.Count == 0)
        {
            refusal = ReplayRefusal.NotPlayable;
            detail = stop;
            return null;
        }
        return new ReplayTimeline(replay, seat, frames, frames.Count - 1 < replay.Entries.Count ? stop ?? "stopped" : null);
    }

    /// <summary>The frame's view, as a received view reads.</summary>
    public PlayerView View(int frame)
    {
        using var input = new GZipStream(new MemoryStream(Frames[frame].View), CompressionMode.Decompress);
        using var reader = new StreamReader(input, Encoding.UTF8);
        return WireProtocol.Deserialize<PlayerView>(reader.ReadToEnd())
            ?? throw new InvalidDataException("A replay frame held no view.");
    }

    /// <summary>The first frame of the next turn, or the last frame when there is none.</summary>
    public int NextTurn(int frame)
    {
        var turn = Frames[Math.Clamp(frame, 0, Frames.Count - 1)].TurnNumber;
        for (var index = frame + 1; index < Frames.Count; index++)
            if (Frames[index].TurnNumber != turn) return index;
        return Frames.Count - 1;
    }

    /// <summary>The first frame of this turn, or of the turn before when the frame already is that first frame.</summary>
    public int PreviousTurn(int frame)
    {
        frame = Math.Clamp(frame, 0, Frames.Count - 1);
        var start = TurnStart(frame);
        return start < frame || start == 0 ? start : TurnStart(start - 1);
    }

    private int TurnStart(int frame)
    {
        var turn = Frames[frame].TurnNumber;
        while (frame > 0 && Frames[frame - 1].TurnNumber == turn) frame--;
        return frame;
    }

    /// <summary>What a recorded entry is and who takes it, read from public facts only.</summary>
    private static (ReplayStepKind Kind, int? Actor) Classify(ReplayEntry entry, MatchState state)
    {
        if (entry.Answer is { } answer)
        {
            // Who has to answer is public (the view's required-action seat); the answer itself is not read here.
            var asked = state.PendingDecisions.FirstOrDefault(decision => decision.Id == answer.Id);
            return (ReplayStepKind.Answered, asked is null ? null : (int)asked.Player.Value);
        }
        if (entry.Action is not { } action) return (ReplayStepKind.Other, null);
        var kind = action switch
        {
            PassPriorityAction => ReplayStepKind.Passed,
            PlayCardAction or SetCardAction or SonderbeschoerungAction => ReplayStepKind.PlayedCard,
            ActivateAbilityAction or AktiviereFahigkeitAction or TakeSpecialAction => ReplayStepKind.UsedAbility,
            DeclareAttackersAction or DeclareAttackAction or DeclarePalAttackAction => ReplayStepKind.Attacked,
            DeclareBlockersAction => ReplayStepKind.Blocked,
            AssignCombatDamageAction or AssignCombatDamageBatchAction => ReplayStepKind.AssignedDamage,
            ApplyDecisionAction => ReplayStepKind.Answered,
            ConcedeAction => ReplayStepKind.Conceded,
            _ => ReplayStepKind.Other,
        };
        return (kind, (int)action.Player.Value);
    }

    /// <summary>The view without what would make it look playable: no offered actions and no open questions.</summary>
    private static string WithoutOffers(string json)
    {
        var node = JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException("A view is not a JSON object.");
        node["legalActions"] = new JsonArray();
        node["pendingDecisions"] = new JsonArray();
        return node.ToJsonString();
    }

    private static byte[] Compress(string json)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            gzip.Write(bytes, 0, bytes.Length);
        }
        return output.ToArray();
    }
}
