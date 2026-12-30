// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// Native check for the VCard table: a real VCard match on the real rules, shown through the real
/// <see cref="MatchScreen"/>, and what the board makes of it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Scope.</b> Both seats are played on the engine directly with the policy the module's playability test
/// uses (the first offer that is not a pass), and the first seat's view is applied to the screen after every
/// accepted command. The screen sends no action here: this check is about what a VCard board <em>shows</em> -
/// which table it draws, where each zone sits and whether every card on the field has a body a player can
/// see and click - not about declaring moves through it, which <c>TableModeCheck</c> covers for the module
/// it drives.
/// </para>
/// <para>
/// <b>Questions are answered on the screen.</b> Since rules version 8 card effects ask questions (a target VTuber,
/// a board spot, cards from the hand or the deck, the After Combat move-up, yes/no). Every question the first seat
/// is asked is answered through the screen by real pointer input - a click on the VTuber, the spot's frame, the
/// hand card or the side list's row, then the main button - and the answer the screen hands back is what goes
/// to the engine (<c>VCardTableCheck.Questions</c>). The card-effect state the rules report (effect badges,
/// refused markers, locked cards, token chips, spot statuses, Mana and Coins) is checked against what the
/// screen draws, and no surface may print a raw <c>vcard:</c> key.
/// </para>
/// <para>
/// <b>Why a real match and not a synthetic view.</b> The zones a VCard board has to place (Active Spot,
/// four ordered Backstage slots, the Mascot Spot, the Support attached to the active VTuber and one shared
/// World Spot) are registered by <see cref="VCardRules"/>; a hand-built view would test the layout against
/// the author's idea of those zones rather than against the module's.
/// </para>
/// <para>
/// <b>Not covered.</b> No server, socket or lobby; the room path (format chosen in a lobby, game id from the
/// room) is the same <see cref="MatchScreen.SetArtworkGame"/> and <see cref="MatchScreen.SetGameFormat"/>
/// calls the app makes, but the app itself is not started.
/// </para>
/// </remarks>
public partial class VCardTableCheck : Node
{
    private int _assertions, _failures;
    private bool _keepGoing;
    private MatchScreen _screen = null!;
    private string? _shots;

    public override async void _Ready()
    {
        var arguments = OS.GetCmdlineUserArgs();
        if (!arguments.Contains("--vcard-table-check") || DisplayServer.GetName() == "headless") { GetTree().Quit(2); return; }
        try
        {
            _keepGoing = arguments.Contains("--vcard-keep-going");
            const string prefix = "--vcard-shots=";
            _shots = arguments.FirstOrDefault(argument => argument.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
            if (_shots is not null) System.IO.Directory.CreateDirectory(_shots);
            const string language = "--vcard-language=";
            UiLocalization.Initialize(arguments.FirstOrDefault(argument => argument.StartsWith(language, StringComparison.Ordinal))?[language.Length..] ?? "de");
            const string fit = "--vcard-fit-models=";
            var fitted = arguments.FirstOrDefault(argument => argument.StartsWith(fit, StringComparison.Ordinal))?[fit.Length..];
            if (fitted is not null) VCardStage3D.Collect = true;
            _screen = GetNode<MatchScreen>("Match");
            _screen.OnMotionToggled(true);
            // The order the app uses (App.cs): the room's format first, then its game.
            _screen.SetGameFormat(VCardFormat.Standard.Name);
            _screen.SetArtworkGame(VCardOffer.GameId);
            // Actions are submitted by the check on the engine; an answer comes from the screen (Questions).
            _screen.Bind(_ => { }, (id, picks) => _answers.Add((id, picks.ToArray())));
            _screen.TableMode = true;
            // Optional and networked: fetch the starter decks' prints from the publisher through the same
            // provider and framing the picture dialog uses, so the table is pictured with real card art.
            if (arguments.Contains("--vcard-fetch-art")) await FetchStarterArt();
            if (arguments.Contains("--vcard-world-check"))
            {
                await CheckWorldLooks(); // VCardTableCheck.WorldLooks: the stage wears the World in play
                if (_failures > 0) throw new InvalidOperationException($"{_failures} assertion(s) failed, {_assertions} passed");
                GD.Print($"VCARD_WORLD: PASS {_assertions} assertions");
                GetTree().Quit(0);
                return;
            }
            const string show = "--vcard-stage-show=";
            if (arguments.FirstOrDefault(argument => argument.StartsWith(show, StringComparison.Ordinal)) is { } stageShow)
            {
                await StageShow(stageShow[show.Length..]); // VCardTableCheck.Show: picture series and costs of the stage's show
                if (_failures > 0) throw new InvalidOperationException($"{_failures} assertion(s) failed, {_assertions} passed");
                GD.Print($"STAGE_SHOW: PASS {_assertions} assertions");
                GetTree().Quit(0);
                return;
            }
            await PlayAndLook();
            await CheckHudVerdicts(); // VCardTableCheck.Hud: the seat badges over the match and the result badge.
            await PlayQuestionScenario();
            CheckEveryQuestionKindAnswered();
            await CheckStage(); // VCardTableCheck.Stage: the live-stage set, the VCard back, face-down VTubers
            // Its rings are those of views without movement: a carried or entering card sends its own when it lands.
            if (!UiMotion.Enabled) await CheckFloor(); // VCardTableCheck.Floor: rings from landed cards, the pointer's light, the beat
            await PlayFlow(); // VCardTableCheck.Flow: setup, reveal, places on the stage, response windows, discard three
            await PlayWorldAbility(); // VCardTableCheck.Worlds: a World's own ability, a question for two alternatives
            if (fitted is not null)
            {
                // The whole match was played, so every frame and pad of the stage was built at least once.
                var saved = VCardStage3D.WriteFitted(fitted);
                GD.Print($"VCARD_FIT: {saved}, {VCardStage3D.Collecting!.Value.Meshes.Count} models, {VCardStage3D.Collecting.Value.Halves.Count} sizes");
                GetTree().Quit(saved == Error.Ok ? 0 : 1); return;
            }
            CheckModelsReady();
            if (_failures > 0) throw new InvalidOperationException($"{_failures} assertion(s) failed, {_assertions} passed");
            GD.Print($"VCARD_TABLE: PASS {_assertions} assertions; a real VCard match on the real rules shown through the real MatchScreen; no server or socket claim");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr("VCARD_TABLE: FAIL " + error.Message);
            GD.PrintErr(error.StackTrace);
            try { await Shot("failure"); } catch (Exception) { /* The verdict above is what matters. */ }
            GetTree().Quit(1);
        }
    }

    /// <summary>Models, layout and the file made from both belong together: a table that measures again opens slowly on every phone.</summary>
    private void CheckModelsReady()
    {
        Check(VCardStage3D.FoundReady > 0 && VCardStage3D.Measured.Count == 0,
            $"the stage finds its models ready made ({VCardStage3D.FoundReady} times; --vcard-fit-models writes them); measured: {string.Join(", ", VCardStage3D.Measured)}");
    }

    private async Task PlayAndLook()
    {
        var decks = VCardOffer.DeckLists();
        var engine = new MatchEngine(new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = UiLocalization.Text("frontend.lesson.player_you"), DeckListId = VCardStarterDecks.WaterId },
                new PlayerConfig { DisplayName = UiLocalization.Text("frontend.lesson.player_opponent"), DeckListId = VCardStarterDecks.FireId },
            ],
            Options = new Dictionary<string, string> { ["format"] = VCardFormat.Standard.Name },
        }, new VCardRules(VCardCatalog.Load(), decks), decks, seed: 70_707UL);
        var me = engine.State.Players[0].Id; var foe = engine.State.Players[1].Id;

        await Show(engine.ViewFor(me));
        await Shot("01-opening");
        Check(_screen.Presentation.Id == "vcard",
            $"A VCard room draws the VCard table (profile '{_screen.Presentation.Id}', format '{VCardFormat.Standard.Name}')");

        // The moments a player would look at, in the order a match reaches them; each is pictured once.
        var moments = new (string Name, Func<PlayerView, bool> Reached)[]
        {
            ("02-first-stage", view => Occupied(view, me, ZoneKind.ActiveSpot) && Occupied(view, foe, ZoneKind.ActiveSpot)),
            ("03-busy-stage", view => BackstageCount(view, me) >= 3 && BackstageCount(view, foe) >= 3 && Occupied(view, me, ZoneKind.MascotSlot)),
            ("04-attached", view => Occupied(view, me, ZoneKind.AttachedSupport) || Occupied(view, foe, ZoneKind.AttachedSupport)),
            ("05-point", view => view.Players.Any(player => player.Score > 0)),
        };
        var looked = new HashSet<string>();
        for (var step = 0; step < 900 && engine.Outcome is null; step++)
        {
            // A question an effect asked comes first: the rules refuse every action while it is open (4.6.4.7).
            if (engine.State.PendingDecisions.Count > 0)
            {
                await Answer(engine, me, "natural");
                continue;
            }
            // The seat with priority acts: the active player, or the opponent while the Queue waits for a response (4.6.5).
            var actor = engine.State.PriorityPlayer;
            var offers = engine.Rules.GetLegalActions(engine.State, actor);
            if (offers.Count == 0) throw new InvalidOperationException($"Nobody can act: turn {engine.State.TurnNumber}, phase {engine.State.Phase}");
            var chosen = offers.FirstOrDefault(offer => offer.Action is not PassPriorityAction and not ConcedeAction) ?? offers[0];
            if (actor == me && chosen.Action is ActivateAbilityAction { AbilityId: VCardRules.LockAbilityId } && !_lockRingSeen)
                await LookAtLockRing(engine, me, chosen);
            var result = engine.Submit(chosen.Action);
            if (!result.Accepted) throw new InvalidOperationException($"The rules refused '{chosen.Label}': {result.Error}");
            if (chosen.Action is ActivateAbilityAction { AbilityId: VCardRules.LockAbilityId } lockAction && !_lockedSeen
                && engine.State.PendingDecisions.Count == 0)
                await LookAtLockedCard(engine, me, lockAction.Card);

            var view = engine.ViewFor(me);
            if (looked.Count >= moments.Length || !moments[looked.Count].Reached(view)) continue;
            var moment = moments[looked.Count].Name;
            looked.Add(moment);
            await Show(view);
            await Shot(moment);
            CheckField(view, me, FieldCards(view), moment);
            CheckNoRawKeys(view, moment);
        }

        var last = engine.ViewFor(me);
        await Show(last);
        await Shot("06-end");
        CheckNoRawKeys(last, "06-end");
        CheckEffectBadges(last, "06-end");
        Check(looked.Contains("03-busy-stage"),
            $"The match filled both stages far enough to judge the layout (moments: {string.Join(", ", looked.OrderBy(name => name))})");
    }

    /// <summary>What a player has to be able to see of the field in a given moment.</summary>
    private void CheckField(PlayerView view, PlayerId me, IReadOnlyList<(CardInstanceId Id, ZoneId Zone)> field, string moment)
    {
        var bodies = _screen.TableCardsOnScreen().Where(entry => !entry["hand"].AsBool())
            .ToDictionary(entry => new CardInstanceId((int)entry["id"].AsInt64()), entry => entry["rect"].AsRect2());
        var missing = field.Where(card => !bodies.ContainsKey(card.Id)).Select(card => $"{card.Id.Value}@{card.Zone.Kind}").ToArray();
        Check(missing.Length == 0,
            $"{moment}: every card on the VCard field has a body on the table ({field.Count} cards; without one: {string.Join(", ", missing)})");

        var area = _screen.GetNode<Control>("Arena").GetGlobalRect();
        var outside = bodies.Where(pair => !area.Encloses(pair.Value)).Select(pair => pair.Key.Value).ToArray();
        Check(outside.Length == 0, $"{moment}: every field card lies inside the table area ({string.Join(", ", outside)})");

        // Own cards on the near half, the opponent's on the far half: who owns a VTuber is read off its place.
        var middle = area.GetCenter().Y;
        var wrongHalf = field.Where(card => bodies.ContainsKey(card.Id) && card.Zone.Owner is { } owner
                && (owner == me ? bodies[card.Id].GetCenter().Y < middle : bodies[card.Id].GetCenter().Y > middle))
            .Select(card => $"{card.Id.Value}@{card.Zone.Kind}").ToArray();
        Check(wrongHalf.Length == 0, $"{moment}: own field cards sit on the near half and the opponent's on the far half ({string.Join(", ", wrongHalf)})");

        // Two different zones never cover each other; an attached Support is meant to tuck under its VTuber.
        var overlaps = new List<string>();
        foreach (var a in field)
        foreach (var b in field)
        {
            if (a.Id.Value >= b.Id.Value || a.Zone == b.Zone || !bodies.TryGetValue(a.Id, out var ra) || !bodies.TryGetValue(b.Id, out var rb)) continue;
            if (IsAttachedPair(a.Zone, b.Zone)) continue;
            var shared = ra.Intersection(rb);
            if (shared.Area > .12f * Mathf.Min(ra.Area, rb.Area)) overlaps.Add($"{a.Id.Value}@{a.Zone.Kind}{a.Zone.Slot}/{b.Id.Value}@{b.Zone.Kind}{b.Zone.Slot}");
        }
        Check(overlaps.Count == 0, $"{moment}: cards of different zones do not cover each other ({string.Join(", ", overlaps)})");

        // The Backstage is ordered (left to right, adjacency matters): slot order must read left to right
        // from the owner's seat, which for the opponent is mirrored on screen.
        foreach (var owner in view.Players.Select(player => player.Id))
        {
            var row = field.Where(card => card.Zone.Kind == ZoneKind.Backstage && card.Zone.Owner == owner && bodies.ContainsKey(card.Id))
                .OrderBy(card => card.Zone.Slot).Select(card => bodies[card.Id].GetCenter().X).ToArray();
            var ordered = owner == me ? row.Zip(row.Skip(1)).All(pair => pair.First < pair.Second) : row.Zip(row.Skip(1)).All(pair => pair.First > pair.Second);
            Check(ordered, $"{moment}: seat {owner.Value}'s Backstage reads slot 1 to 4 from its owner's left to right ({string.Join(" ", row.Select(x => x.ToString("0")))})");
        }
    }

    /// <summary>
    /// Downloads every card of both starter decks into the player's VCard picture folder, exactly as the
    /// picture dialog would after a player confirmed it, and checks what landed there.
    /// </summary>
    private async Task FetchStarterArt()
    {
        var catalogue = VCardCatalog.Load();
        // The player's VCard picture folder, read first as the picture dialog reads it: the manifest written
        // below must keep every picture already listed there, not only the thirty this check adds. The table
        // shows art from this folder, so the check cannot use a folder of its own; run it with isolated XDG
        // directories (render-run.sh) and it never touches a player's library.
        var store = new CardImageStore(CardImageLoader.CaptureRootPreparation()(), VCardOffer.GameId);
        store.Load();
        var listedBefore = store.Count;
        var wanted = VCardOffer.DeckLists().Values.SelectMany(list => list).Distinct(StringComparer.Ordinal)
            .Select(catalogue.Require).Select(card => new CardImageKey(card.Name, card.SetCode, card.CollectorNumber ?? "")).ToArray();
        using var provider = new VCardCardImageProvider(
            new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) },
            catalogue, VCardArtworkFraming.Prepare, ownsClient: true);
        var results = await new CardImageDownloader(store, provider).RunAsync(wanted, wanted.Length, TimeSpan.FromMilliseconds(300));
        store.SaveManifest();
        var reread = new CardImageStore(CardImageLoader.CaptureRootPreparation()(), VCardOffer.GameId);
        reread.Load();
        Check(reread.Count >= listedBefore + results.Count(result => result.Added),
            $"The saved picture list keeps what was listed before ({listedBefore} before, {reread.Count} after)");
        foreach (var failed in results.Where(result => result.Outcome is not (CardImageOutcome.Saved or CardImageOutcome.AlreadyPresent)))
            GD.PrintErr($"VCARD_TABLE: art {failed.Key.Key}: {failed.Outcome} {failed.Detail}");
        Check(results.Count(result => result.Outcome is CardImageOutcome.Saved or CardImageOutcome.AlreadyPresent) == wanted.Length,
            $"Every starter-deck print was fetched from the publisher and stored ({results.Count(r => r.Added)} new of {wanted.Length})");

        // The surround is gone: a stored print is narrower and shorter than the 588x800 file it came from.
        using var sample = Image.LoadFromFile(store.Find(wanted[0])!.Path);
        Check(sample.GetWidth() is > 470 and < 520 && sample.GetHeight() is > 690 and < 740,
            $"A stored print is the card without the navy surround ({sample.GetWidth()}x{sample.GetHeight()})");
    }

    // An Ally tucks under its VTuber: the live one's in slot 0, a Backstage one's in slot 1 + k under Backstage Spot k (rules 11).
    private static bool IsAttachedPair(ZoneId a, ZoneId b) =>
        a.Owner == b.Owner && (IsHostOf(a, b) || IsHostOf(b, a));

    private static bool IsHostOf(ZoneId host, ZoneId attached) => attached.Kind == ZoneKind.AttachedSupport
        && (attached.Slot == 0 ? host.Kind == ZoneKind.ActiveSpot : host.Kind == ZoneKind.Backstage && host.Slot == attached.Slot - 1);

    private static readonly ZoneKind[] FieldKinds =
        [ZoneKind.ActiveSpot, ZoneKind.Backstage, ZoneKind.MascotSlot, ZoneKind.AttachedSupport, ZoneKind.WorldZone];

    private static IReadOnlyList<(CardInstanceId Id, ZoneId Zone)> FieldCards(PlayerView view) =>
        view.Zones.Where(zone => FieldKinds.Contains(zone.Zone.Kind))
            .SelectMany(zone => zone.Cards.Select(card => (card.Id, zone.Zone))).ToArray();

    private static bool Occupied(PlayerView view, PlayerId owner, ZoneKind kind) =>
        view.Zones.Any(zone => zone.Zone.Kind == kind && zone.Zone.Owner == owner && zone.Cards.Count > 0);

    private static int BackstageCount(PlayerView view, PlayerId owner) =>
        view.Zones.Count(zone => zone.Zone.Kind == ZoneKind.Backstage && zone.Zone.Owner == owner && zone.Cards.Count > 0);

    private async Task Show(PlayerView view)
    {
        _screen.Apply(view);
        using (var motion = new InputEventMouseMotion { Position = new Vector2(6, 6), GlobalPosition = new Vector2(6, 6) })
            GetViewport().PushInput(motion, true);
        await Frames(30);
        await LookAtHud(view); // VCardTableCheck.Hud: what the seat badges show for this view.
    }

    private async Task Shot(string name)
    {
        if (_shots is null) return;
        await Frames(4);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        if (image.SavePng(System.IO.Path.Combine(_shots, name + ".png")) != Error.Ok) throw new IOException("Capture failed: " + name);
        GD.Print("VCARD_TABLE: shot " + name);
    }

    private void Check(bool pass, string name)
    {
        if (!pass && _keepGoing) { _failures++; GD.PrintErr("VCARD_TABLE: FAILED " + name); return; }
        if (!pass) throw new InvalidOperationException(name);
        _assertions++; GD.Print("VCARD_TABLE: OK " + name);
    }

    private async Task Frames(int count) { for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
}
