// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The VCard table check's third half: the flow of the rules version 11 table played through the screen by real pointer
/// input - the Board Setup answered by clicks on hand cards and Backstage frames, the Reveal Phase's flips, a choice of
/// spot and a choice of VTuber made on the stage, a response window in the opponent's turn answered by a click and one
/// passed with the main button, and discarding three to draw two from its own rail entry.
/// </summary>
/// <remarks>
/// <para>
/// <b>The screen sends, the check forwards.</b> Unlike the halves before it, this match is bound to the screen's send and
/// answer callbacks: every command of the flow seat's moments is what the screen hands back after the clicks, compared
/// with the received offer the click had to choose (by reference) before it goes to the engine. Moves that are no moment
/// of the flow (passing a phase, the opponent's plays, an effect's target) go to the engine directly, as in the halves
/// before; <see cref="VCardFlowScenario"/> decides them, and <c>VCardTableFlowTests</c> plays the same choices on the
/// engine alone to prove every moment is reachable.
/// </para>
/// <para>
/// <b>The match.</b> <see cref="VCardTableScenario.FlowDecks"/>: the flow seat (first, the agreed Starting Player) opens
/// with three Power Level 8 VTubers, two Pyro Baddie and Brick by Brick; the opponent with one VTuber and three Boosts it
/// plays into the windows.
/// </para>
/// </remarks>
public partial class VCardTableCheck
{
    private readonly List<GameAction> _sent = new();
    private bool _revealQuestionHeld;

    private static bool FlowEnglish => TranslationServer.GetLocale().StartsWith("en", StringComparison.Ordinal);

    private async Task PlayFlow()
    {
        var (mine, theirs) = VCardTableScenario.FlowDecks();
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["flow-mine"] = mine, ["flow-theirs"] = theirs };
        var engine = new MatchEngine(new MatchConfig
        {
            Players = [new PlayerConfig { DisplayName = UiLocalization.Text("frontend.lesson.player_you"), DeckListId = "flow-mine" }, new PlayerConfig { DisplayName = UiLocalization.Text("frontend.lesson.player_opponent"), DeckListId = "flow-theirs" }],
            Options = new Dictionary<string, string>
            {
                ["format"] = VCardFormat.Standard.Name, [VCardRules.StackedLibraryKey] = "true", [VCardRules.StartingPlayerKey] = "0",
            },
        }, new VCardRules(VCardCatalog.Load(), decks), decks, seed: VCardTableScenario.Seed);
        var me = engine.State.Players[0].Id;
        _screen.SetGameFormat(VCardFormat.Standard.Name);
        _screen.SetArtworkGame(VCardOffer.GameId);
        _screen.TableMode = true;
        // The flips and the reveal's hold need motion (the halves before run with reduced motion).
        _screen.OnMotionToggled(false);
        // From here on the screen's commands are collected and forwarded by the flow after comparing them.
        _screen.Bind(action => _sent.Add(action), (id, picks) => _answers.Add((id, picks.ToArray())));

        var reached = new HashSet<string>(StringComparer.Ordinal);
        var ownTurns = 0; var lastTurn = -1;
        PlayerView? last = null;
        for (var step = 0; step < 700 && engine.Outcome is null && !VCardFlowScenario.Moments.All(reached.Contains); step++)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var view = engine.ViewFor(me);
                if (request.Player == me && view.PendingDecisions.FirstOrDefault() is { } asked
                    && VCardFlowScenario.ScreenAnswer(view, asked, engine.State.Phase) is { } answer)
                {
                    if (await AnswerFlowOnScreen(engine, view, asked, answer.Picks, answer.Moment)) reached.Add(answer.Moment);
                }
                else Submit(engine, request, VCardFlowScenario.ShortcutAnswer(request));
            }
            else
            {
                var actor = engine.State.PriorityPlayer;
                if (actor == me && engine.State.ActivePlayer == me && engine.State.TurnNumber != lastTurn) { lastTurn = engine.State.TurnNumber; ownTurns++; }
                if (actor != me) Submit(engine, VCardFlowScenario.OpponentMove(engine.Rules.GetLegalActions(engine.State, actor)).Action);
                else
                {
                    var view = engine.ViewFor(me);
                    var (offer, moment, place) = VCardFlowScenario.NextOwnMove(view, reached, ownTurns);
                    if (moment is null) Submit(engine, offer.Action);
                    else if (await PlayFlowMoveOnScreen(engine, view, offer, moment, place)) reached.Add(moment);
                    else Submit(engine, offer.Action);
                }
            }
            var now = engine.ViewFor(me);
            var reveals = VCardFlowScenario.Reveals(last, now).Where(reveal => !reached.Contains(reveal)).ToArray();
            if (reveals.Length > 0)
            {
                await LookAtReveal(now, reveals);
                // The question is a moment only once the screen showed it held back behind the flip.
                foreach (var reveal in reveals) if (reveal != "reveal-question" || _revealQuestionHeld) reached.Add(reveal);
            }
            last = now;
        }
        var missing = VCardFlowScenario.Moments.Where(moment => !reached.Contains(moment)).ToArray();
        Check(missing.Length == 0, $"flow: every moment of the table flow was played through the screen (missing: {string.Join(", ", missing)})");
        _screen.Bind(_ => { }, (id, picks) => _answers.Add((id, picks.ToArray())));
        _screen.OnMotionToggled(true);
    }

    private static void Submit(MatchEngine engine, GameAction action)
    {
        var result = engine.Submit(action);
        if (!result.Accepted) throw new InvalidOperationException($"Flow: the rules refused {action.GetType().Name}: {result.Error}");
    }

    private static void Submit(MatchEngine engine, DecisionRequest request, string[] picks)
    {
        var result = engine.SubmitAnswer(new DecisionAnswer(request.Id, picks));
        if (!result.Accepted) throw new InvalidOperationException($"Flow: the rules refused the answer to '{request.Prompt}': {result.Error}");
    }

    /// <summary>Applies a view to the screen and waits until it settled and no reveal holds the question back.</summary>
    private async Task ShowFlow(PlayerView view)
    {
        _screen.Apply(view);
        await Move(new Vector2(6, 6));
        await Frames(30);
        await ShowOver();
        for (var wait = 0; wait < 240 && _screen.VCardRevealHoldActive; wait++) await Frames(1);
        await Frames(8); // the rail is rebuilt by a timer once the hold is over
    }

    /// <summary>With <c>--motion</c> an entrance or a combat is shown first; a click during it would only end it.</summary>
    private async Task ShowOver() { for (var wait = 0; wait < 3000 && _screen.VCardShowPlaying; wait++) await Frames(1); }

    // ------------------------------------------------------------------ the flow seat's questions

    private async Task<bool> AnswerFlowOnScreen(MatchEngine engine, PlayerView view, DecisionView decision, string[] picks, string moment)
    {
        await ShowFlow(view);
        var hint = _screen.GetNode<Label>("Rail/Content/Hint").Text;
        var prompt = VCardEffectPresentation.Question(DecisionLabels.Prompt(decision, UiLocalization.Text)); // the log keeps the paragraph
        // The first VTuber goes down before anybody has had a turn: the rail also says when it turns up.
        if (VCardEffectPresentation.PlacesTheFirstFaceDown(decision.Prompt)) prompt += "\n" + UiLocalization.Text("match.vcard.setup_reveal");
        Check(hint == prompt && (FlowEnglish || !hint.StartsWith("Board Setup", StringComparison.Ordinal) && !hint.StartsWith("Choose three", StringComparison.Ordinal)),
            $"flow {moment}: the rail asks the question in the player's language ('{hint}')");
        if (moment.StartsWith("setup", StringComparison.Ordinal))
        {
            var phase = _screen.GetNode<TurnBanner>("Rail/Content/Turn").PhaseCaption;
            Check(phase.Contains(UiLocalization.Text("match.turn.phase.vcard_setup"), StringComparison.Ordinal),
                $"flow {moment}: the turn panel reads Board Setup ('{phase}')");
        }
        var before = _answers.Count;
        switch (moment)
        {
            case "setup-active" or "setup-backstage" or "discard-three-cards":
                foreach (var id in picks)
                {
                    var card = decision.Options.First(option => option.Id == id).Card!.Value;
                    var point = HandPoint(card);
                    Check(point is not null, $"flow {moment}: the offered card {card.Value} is in the hand to click");
                    if (point is null) return false;
                    await Move(point.Value); await Frames(8);
                    await Click(HandPoint(card) ?? point.Value);
                }
                var chosen = picks.Select(id => decision.Options.First(option => option.Id == id).Card!.Value).ToArray();
                Check(chosen.All(card => _screen.LightOf(card) == GlowState.Selected),
                    $"flow {moment}: a click on each hand card selects it ({string.Join(", ", chosen.Select(card => card.Value))})");
                if (moment == "setup-active") await Shot("flow-01-setup-active");
                if (moment == "discard-three-cards") await Shot("flow-10-discard-three-cards");
                break;
            case "setup-spot":
            {
                var spots = VCardStageChoices.QuestionSpots(view, decision);
                Check(spots.Count == decision.Options.Count(option => option.Enabled) && spots.Keys.All(spot => spot.Owner == view.Viewer
                        && _screen.VCardSpotLights.TryGetValue(spot, out var light) && light == SpotLight.Target),
                    $"flow setup-spot: every own Backstage Spot the question offers is lit on the stage ({spots.Count})");
                var target = spots.First(pair => pair.Value == picks[0]).Key;
                if (!_screen.VCardSpotsOnScreen().TryGetValue(target, out var outline)) { Check(false, $"flow setup-spot: Backstage {target.Slot + 1} has a frame on the screen"); return false; }
                await Click(outline.Aggregate(Vector2.Zero, (sum, corner) => sum + corner) / outline.Length);
                Check(_screen.VCardSpotLights.TryGetValue(target, out var chosenLight) && chosenLight == SpotLight.Chosen,
                    $"flow setup-spot: a click on the frame of Backstage {target.Slot + 1} selects that spot ({picks[0]})");
                await Shot("flow-02-setup-spot");
                break;
            }
            case "setup-finish":
                Check(_screen.GetNode<Button>("Rail/Content/Buttons/Confirm").Text == UiLocalization.Text("match.vcard.setup_done"),
                    $"flow setup-finish: with no Backstage VTuber chosen the main button finishes the setup ('{_screen.GetNode<Button>("Rail/Content/Buttons/Confirm").Text}')");
                break;
        }
        var confirm = _screen.GetNode<Button>("Rail/Content/Buttons/Confirm");
        Check(!confirm.Disabled, $"flow {moment}: the main button can confirm the answer chosen on the table");
        await Click(confirm.GetGlobalRect().GetCenter());
        await Frames(4);
        var sent = _answers.Count > before ? _answers[^1] : default;
        Check(_answers.Count == before + 1 && sent.Id == decision.Id && sent.Picks.ToHashSet().SetEquals(picks),
            $"flow {moment}: the screen hands the engine exactly the answer chosen on the table ({string.Join(",", sent.Picks ?? [])} for {string.Join(",", picks)})");
        if (_answers.Count != before + 1 || sent.Id != decision.Id) { Submit(engine, engine.State.PendingDecisions[0], picks); return false; }
        Submit(engine, engine.State.PendingDecisions[0], sent.Picks);
        if (moment == "setup-spot")
        {
            // The VTuber lies face down on the spot that was clicked, at once.
            var placed = engine.ViewFor(view.Viewer);
            await ShowFlow(placed);
            var spot = VCardStageChoices.QuestionSpots(view, decision).First(pair => pair.Value == picks[0]).Key;
            var lying = placed.Zones.Single(zone => zone.Zone == spot).Cards.FirstOrDefault();
            Check(lying is not null && _screen.VCardFaceDown.TryGetValue(lying.Id, out var own) && own,
                $"flow setup-spot: the VTuber lies face down on Backstage {spot.Slot + 1} at once (the owner's own back)");
            await Shot("flow-03-setup-placed");
        }
        return true;
    }

    // ------------------------------------------------------------------ the flow seat's moves

    private async Task<bool> PlayFlowMoveOnScreen(MatchEngine engine, PlayerView view, LegalAction offer, string moment, VCardStagePlace? place)
    {
        await ShowFlow(view);
        var before = _sent.Count;
        switch (moment)
        {
            case "spot-choice" or "target-choice":
            {
                var card = ((PlayCardAction)offer.Action).Card;
                if (!await OpenStageChoice(card, moment)) return false;
                if (moment == "target-choice")
                {
                    // Escape puts the choice away and sends nothing; the card's button opens it again.
                    await Press(Key.Escape);
                    Check(_screen.OpenStageChoice is null && _sent.Count == before, "flow target-choice: Escape puts the choice of VTuber away and sends nothing");
                    if (!await OpenStageChoice(card, moment)) return false;
                }
                var choice = _screen.OpenStageChoice!;
                var hint = _screen.GetNode<Label>("Rail/Content/Hint").Text;
                var name = choice.Default.CardName ?? "";
                Check(hint == UiLocalization.Text(moment == "spot-choice" ? "match.vcard.place.hint_spot" : "match.vcard.place.hint_vtuber", name),
                    $"flow {moment}: the rail says to choose the place on the stage ('{hint}')");
                var primary = _screen.GetNode<Button>("Rail/Content/Buttons/Confirm");
                Check(!primary.Disabled && (choice.DefaultPlace is null || primary.Text != UiLocalization.Text("match.table.primary.target")),
                    $"flow {moment}: the main button sends the plain offer and says where ('{primary.Text}')");
                // The keyboard's way and the fallback: every named place is also a row, captioned in the player's language.
                var rows = _screen.GetNode<Control>("Rail/Content/Scroll/Actions").GetChildren().OfType<Button>().Where(button => button.Visible).Select(button => button.Text).ToArray();
                var named = choice.Places.Count(entry => !entry.IsDefault);
                Check(rows.Length == named && (FlowEnglish || rows.All(row => !row.Contains("onto Backstage Spot", StringComparison.Ordinal))),
                    $"flow {moment}: each named place is a row of the rail as well ({rows.Length} of {named}: {string.Join(" | ", rows)})");
                if (moment == "spot-choice")
                {
                    var spots = choice.Places.Where(entry => entry.Spot.HasValue).Select(entry => entry.Spot!.Value).ToHashSet();
                    var lit = _screen.VCardSpotLights.Where(pair => pair.Value == SpotLight.Target).Select(pair => pair.Key).ToHashSet();
                    Check(lit.SetEquals(spots), $"flow spot-choice: exactly the free spots the offers name are lit ({spots.Count}; lit {lit.Count})");
                    await Shot("flow-05-spot-choice");
                    if (!_screen.VCardSpotsOnScreen().TryGetValue(place!.Spot!.Value, out var outline)) { Check(false, "flow spot-choice: the chosen spot has a frame"); return false; }
                    await Click(outline.Aggregate(Vector2.Zero, (sum, corner) => sum + corner) / outline.Length);
                }
                else
                {
                    var vtubers = choice.Places.Where(entry => entry.Vtuber.HasValue).Select(entry => entry.Vtuber!.Value).ToArray();
                    Check(vtubers.All(vtuber => _screen.LightOf(vtuber) == GlowState.Target),
                        $"flow target-choice: every VTuber the offers name is lit as a target ({vtubers.Length})");
                    await Shot("flow-06-target-choice");
                    var body = _screen.TableCardsOnScreen().FirstOrDefault(entry => entry["id"].AsInt64() == place!.Vtuber!.Value.Value);
                    if (body is null) { Check(false, "flow target-choice: the chosen VTuber has a body"); return false; }
                    await Click(body["rect"].AsRect2().GetCenter());
                }
                await Frames(4);
                Check(_sent.Count == before + 1 && ReferenceEquals(_sent[^1], offer.Action),
                    $"flow {moment}: one click on the place sends exactly the received offer that names it ({offer.Label})");
                if (_sent.Count != before + 1) return false;
                Submit(engine, _sent[^1]);
                var after = engine.ViewFor(view.Viewer);
                await ShowFlow(after);
                var landed = after.Zones.FirstOrDefault(zone => zone.Cards.Any(reference => reference.Id == card))?.Zone;
                Check(place!.Spot is { } spot ? landed == spot : landed is { } zone && (zone.Kind == ZoneKind.AttachedSupport || zone.Kind is ZoneKind.Backstage or ZoneKind.ActiveSpot),
                    $"flow {moment}: the card lands on the chosen place ({landed})");
                await Shot(moment == "spot-choice" ? "flow-05b-spot-placed" : "flow-06b-target-attached");
                return true;
            }
            case "response-answered" or "response-passed":
            {
                var window = _screen.VCardResponse;
                Check(window is not null, $"flow {moment}: the screen reads the response window from the view");
                if (window is null) return false;
                var hint = _screen.GetNode<Label>("Rail/Content/Hint").Text;
                var primary = _screen.GetNode<Button>("Rail/Content/Buttons/Confirm");
                Check(hint.Contains(window.CardNames[0], StringComparison.Ordinal) && hint == UiLocalization.Text(window.CardNames.Count == 1
                        ? "match.vcard.response.hint_one" : "match.vcard.response.hint_many", string.Join(", ", window.CardNames)),
                    $"flow {moment}: the rail asks whether to respond and names the card that can ('{hint}')");
                Check(primary.Text == UiLocalization.Text("match.vcard.response.pass") && !primary.Disabled,
                    $"flow {moment}: the main button passes ('{primary.Text}')");
                Check(window.Cards.All(card => _screen.LightOf(card) == GlowState.Actionable),
                    $"flow {moment}: the answering Reinforcements are lit in the hand ({window.Cards.Count})");
                var mine = _screen.GetNodeOrNull<VCardSeatBadge>($"Player/PlayerHud_{view.Viewer.Value}/Crest");
                var theirs = _screen.GetNodeOrNull<VCardSeatBadge>($"Opponent/PlayerHud_{view.ActivePlayer.Value}/Crest");
                Check(mine is { IsAnswering: true, IsLive: false } && mine.AnsweringText.Contains(UiLocalization.Text("match.vcard.answering"), StringComparison.Ordinal)
                        && theirs is { IsLive: true, IsAnswering: false },
                    $"flow {moment}: the badge keeps LIVE on the active seat and marks the answering seat ('{mine?.AnsweringText}')");
                await Shot(moment == "response-answered" ? "flow-07-response-window" : "flow-08-response-pass");
                if (moment == "response-passed")
                {
                    await Click(primary.GetGlobalRect().GetCenter());
                    await Frames(4);
                }
                else
                {
                    var card = ((PlayCardAction)offer.Action).Card;
                    await Move(HandPoint(card) ?? Vector2.Zero); await Frames(8);
                    await Click(HandPoint(card) ?? Vector2.Zero);
                    await Frames(12);
                    var buttons = _screen.GetNode<CardActionRing>("TableLayer/ActionRing").Buttons;
                    Check(buttons.Count >= 1, $"flow response-answered: a click on the Reinforcement opens its round button ({buttons.Count})");
                    var cardHint = _screen.GetNode<Label>("Rail/Content/Hint").Text;
                    Check(cardHint == UiLocalization.Text(buttons.Count == 1 ? "match.table.hint.card_symbol" : "match.table.hint.card", window.CardNames[0]),
                        $"flow response-answered: the rail then speaks about the clicked card ('{cardHint}')");
                    if (buttons.Count == 0) return false;
                    await Move(buttons[0].GetGlobalRect().GetCenter()); await Frames(6);
                    await Shot("flow-07b-response-ring");
                    await Click(buttons[0].GetGlobalRect().GetCenter());
                    await Frames(4);
                }
                Check(_sent.Count == before + 1 && ReferenceEquals(_sent[^1], offer.Action),
                    $"flow {moment}: the screen sends exactly the received {(moment == "response-passed" ? "pass" : "play")} ({offer.Label})");
                if (_sent.Count != before + 1) return false;
                Submit(engine, _sent[^1]);
                return true;
            }
            case "discard-three":
            {
                var caption = ActionSelection.ButtonLabel(offer, view, UiLocalization.Text, "vcard");
                var row = _screen.GetNode<Control>("Rail/Content/Scroll/Actions").GetChildren().OfType<Button>()
                    .FirstOrDefault(button => button.Visible && button.Text == caption);
                Check(row is not null && (FlowEnglish || !caption.Contains("Discard three", StringComparison.Ordinal)),
                    $"flow discard-three: the rail has its own entry in the player's language ('{caption}')");
                Check(_screen.ActionRingItems.Count == 0, "flow discard-three: no card ring stands for it");
                if (row is null) return false;
                await ScrollIntoView(row);
                await Shot("flow-09-discard-three");
                await Click(row.GetGlobalRect().GetCenter());
                var primary = _screen.GetNode<Button>("Rail/Content/Buttons/Confirm");
                if (_sent.Count == before) { await Click(primary.GetGlobalRect().GetCenter()); await Frames(4); }
                Check(_sent.Count == before + 1 && ReferenceEquals(_sent[^1], offer.Action),
                    $"flow discard-three: the entry sends exactly the received special action ({offer.Label})");
                if (_sent.Count != before + 1) return false;
                Submit(engine, _sent[^1]);
                return true;
            }
        }
        return false;
    }

    /// <summary>Clicks a hand card, checks it has exactly one Play button, presses it: the choice of place opens.</summary>
    private async Task<bool> OpenStageChoice(CardInstanceId card, string moment)
    {
        var point = HandPoint(card);
        Check(point is not null, $"flow {moment}: the card is in the hand to click");
        if (point is null) return false;
        await Move(point.Value); await Frames(8);
        await Click(HandPoint(card) ?? point.Value);
        await Frames(12);
        var captions = _screen.ActionRingCaptions();
        var play = UiLocalization.Text("match.table.ring.play");
        Check(captions.Count(caption => caption == play) == 1 && captions.All(caption => !caption.Contains("Backstage", StringComparison.Ordinal)),
            $"flow {moment}: the card's ring has one Play button, not one per place ({string.Join(" | ", captions)})");
        var index = Array.IndexOf(captions, play);
        if (index < 0) return false;
        var button = _screen.GetNode<CardActionRing>("TableLayer/ActionRing").Buttons[index];
        await Move(button.GetGlobalRect().GetCenter()); await Frames(6);
        if (moment == "spot-choice") await Shot("flow-04-one-play-button");
        await Click(button.GetGlobalRect().GetCenter());
        await Frames(8);
        Check(_screen.OpenStageChoice is { } open && open.Card == card, $"flow {moment}: the Play button opens the choice of place on the stage");
        return _screen.OpenStageChoice is not null;
    }

    // ------------------------------------------------------------------ the reveal

    private async Task LookAtReveal(PlayerView view, string[] reveals)
    {
        var flips = _screen.VCardFlips;
        var down = _screen.VCardFaceDown.ToDictionary(pair => pair.Key, pair => pair.Value);
        _screen.Apply(view);
        var holding = _screen.VCardRevealHoldActive;
        var rail = _screen.GetNode<Label>("Rail/Content/Hint").Text;
        await Frames(5);
        await Shot(reveals.Contains("reveal-own") ? "flow-04a-reveal-own" : "flow-03b-reveal-opponent");
        await ShowOver();
        await Frames(50);
        var order = _screen.LastRevealOrder;
        var turned = down.Keys.Where(id => !_screen.VCardFaceDown.ContainsKey(id)).ToArray();
        Check(_screen.VCardFlips - flips == turned.Length && turned.Length > 0 && order.ToHashSet().SetEquals(turned),
            $"flow {string.Join("+", reveals)}: every VTuber the Reveal Phase turns face up flips on the stage ({_screen.VCardFlips - flips} flips, {turned.Length} turned)");
        var zones = order.Select(id => view.Zones.First(zone => zone.Cards.Any(card => card.Id == id)).Zone).ToArray();
        Check(zones.Zip(zones.Skip(1)).All(pair => pair.First.Owner != pair.Second.Owner || pair.First.Kind == ZoneKind.ActiveSpot || pair.First.Slot < pair.Second.Slot),
            $"flow {string.Join("+", reveals)}: the cards flip one after the other, the Active Spot first, then the Backstage left to right ({string.Join(" ", zones.Select(zone => $"{zone.Kind}{zone.Slot}"))})");
        if (view.PendingDecisions.Count > 0)
        {
            _revealQuestionHeld = holding && rail == UiLocalization.Text("match.vcard.revealing");
            Check(_revealQuestionHeld, $"flow {string.Join("+", reveals)}: the revealed card's question waits until the flip is over ('{rail}')");
            await ShowFlow(view);
            var asked = _screen.GetNode<Label>("Rail/Content/Hint").Text;
            Check(asked == DecisionLabels.Prompt(view.PendingDecisions[0], UiLocalization.Text) && !_screen.VCardRevealHoldActive,
                $"flow {string.Join("+", reveals)}: once the cards lie face up the rail asks the question ('{asked}')");
            await Shot("flow-04b-reveal-question");
        }
        await ShowFlow(view);
    }
}
