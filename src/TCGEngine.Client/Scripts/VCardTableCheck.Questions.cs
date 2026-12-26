// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The VCard table check's second half: every question kind the VCard rules ask, answered on the stage by real
/// pointer input, and the card-effect state the rules report, checked against what the table draws.
/// </summary>
/// <remarks>
/// <para>
/// <b>Which question is which.</b> A question is classified from its received shape, never from its English prompt:
/// spot options (<c>spot:...</c>) are a board spot, <see cref="DecisionKind.YesNo"/> is yes/no, a choice of cards
/// that all stand in the asked seat's Backstage while its Active Spot is empty is the After Combat move-up
/// (7.4.1.2), other board cards are a target, cards in the own hand are a hand choice, cards nowhere on the table
/// (the deck) are answered in the side list.
/// </para>
/// <para>
/// <b>Three sources of questions.</b> The natural match (both starter decks, seed 70 707) asks for a deck search,
/// the move-up and a discard down to seven. A stacked match (<see cref="PlayQuestionScenario"/>) adds a VTuber
/// target (Silvervale, "+1 PL to a VT") and a board spot (Rawr xD, "Burn any VT spot" with more than ten cards in
/// hand), and its opponent's Spike piles Coins. No supported card asks yes/no in a reachable state (CyYu's "may"
/// needs 13 PL), so that kind is shown as one synthetic question of exactly the shape the rules send
/// (<c>VCardRules.Effects</c>: kind YesNo, options <c>yes</c>/<c>no</c>) - and said so in its assertion.
/// </para>
/// </remarks>
public partial class VCardTableCheck
{
    private readonly List<(DecisionId Id, string[] Picks)> _answers = new();
    private readonly Dictionary<string, string> _answeredKinds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pictured = new(StringComparer.Ordinal);
    private bool _lockRingSeen, _lockedSeen;
    private int _screenAnswers;

    private static readonly string[] RequiredKinds = ["target", "spot", "yes/no", "hand", "deck", "move-up", "setup"];

    // ------------------------------------------------------------------ answering

    /// <summary>Answers the open question: the first seat's on the screen, the second seat's with the first options.</summary>
    private async Task Answer(MatchEngine engine, PlayerId me, string flow)
    {
        var request = engine.State.PendingDecisions[0];
        if (request.Player != me) { AnswerFirst(engine, request); return; }
        // The on-screen budget bounds the run; a kind not answered on the screen yet is answered there all the same - since
        // the effects' second round the natural match alone asks more than 24 questions, which used to leave the stacked
        // match's spot question to the first-option shortcut.
        var unseen = engine.ViewFor(me).PendingDecisions.FirstOrDefault(asked => asked.Id == request.Id) is { } pending
            && !_answeredKinds.ContainsKey(Classify(engine.ViewFor(me), pending, me));
        if (_screenAnswers >= 24 && !unseen) { AnswerFirst(engine, request); return; }
        _screenAnswers++;
        var view = engine.ViewFor(me);
        await Show(view);
        var decision = view.PendingDecisions.FirstOrDefault();
        if (decision is null || decision.Id != request.Id)
        {
            Check(false, $"{flow}: the first seat's question reaches its view ({request.Prompt})");
            AnswerFirst(engine, request); return;
        }
        var kind = Classify(view, decision, me);
        var before = _answers.Count;
        var picks = await SelectOnScreen(view, decision, kind);
        var name = $"{flow} {kind}";
        if (picks is null) { AnswerFirst(engine, request); return; }

        if (_pictured.Add(kind)) await Shot($"q-{kind.Replace('/', '-')}-{flow}");
        var confirm = _screen.GetNode<Button>("Rail/Content/Buttons/Confirm");
        if (!ActionSelection.AnswersAtOnce(decision))
        {
            Check(_answers.Count == before && !confirm.Disabled, $"{name}: the main button can confirm once the answer is selected on the table ({string.Join(",", picks)})");
            await Click(confirm.GetGlobalRect().GetCenter());
            await Frames(4);
        }
        var sent = _answers.Count > before ? _answers[^1] : default;
        Check(_answers.Count == before + 1 && sent.Id == decision.Id && sent.Picks.ToHashSet().SetEquals(picks),
            $"{name}: the main button hands the engine exactly the answer chosen on the table ({string.Join(",", sent.Picks ?? [])} for {string.Join(",", picks)})");
        if (_answers.Count != before + 1 || sent.Id != decision.Id) { AnswerFirst(engine, request); return; }
        var result = engine.SubmitAnswer(new DecisionAnswer(sent.Id, sent.Picks ?? []));
        Check(result.Accepted, $"{name}: the rules accept the answer given on the table ({result.Error})");
        if (!result.Accepted) { AnswerFirst(engine, request); return; }
        _answeredKinds.TryAdd(kind, flow);
        await Show(engine.ViewFor(me));
    }

    private static void AnswerFirst(MatchEngine engine, DecisionRequest request)
    {
        // The second seat's Board Setup (rules version 11 asks one Backstage VTuber at a time) places no Backstage VTuber,
        // so its Backstage stays open for the scenario's spot question (an empty spot is answered on its frame).
        var setupBackstage = request.Prompt.StartsWith("Board Setup: choose a Power Level 8 VTuber to place face down on your Backstage", StringComparison.Ordinal);
        var count = setupBackstage ? 0 : Math.Max(request.MinSelections, Math.Min(1, request.MaxSelections));
        var picks = request.Options.Where(option => option.Enabled).Take(count).Select(option => option.Id).ToArray();
        var result = engine.SubmitAnswer(new DecisionAnswer(request.Id, picks));
        if (!result.Accepted) throw new InvalidOperationException($"The rules refused the answer to '{request.Prompt}': {result.Error}");
    }

    private static string Classify(PlayerView view, DecisionView decision, PlayerId me)
    {
        if (decision.Kind == DecisionKind.YesNo) return "yes/no";
        // Rules version 10's Board Setup (6.1.1.5a): Power Level 8 VTubers from the hand, answered like a hand question; and
        // (rules version 11) the Backstage Spot for one of them, an own spot answered from the side list by its label.
        if (decision.Prompt.StartsWith("Board Setup:", StringComparison.Ordinal))
            return decision.Options.Any(option => option.Card.HasValue) ? "setup" : "setup-spot";
        if (decision.Options.Any(option => option.Id.StartsWith(VCardEffectPresentation.SpotOptionPrefix, StringComparison.Ordinal))) return "spot";
        var cards = decision.Options.Where(option => option.Card.HasValue).Select(option => option.Card!.Value).ToArray();
        ZoneId? ZoneOf(CardInstanceId card) => view.Zones.FirstOrDefault(zone => zone.Cards.Any(reference => reference.Id == card))?.Zone;
        var zones = cards.Select(ZoneOf).ToArray();
        if (zones.Length > 0 && zones.All(zone => zone is { Kind: ZoneKind.Hand } hand && hand.Owner == me)) return "hand";
        if (zones.Length > 0 && zones.All(zone => zone is { Kind: ZoneKind.Backstage } spot && spot.Owner == me)
            && !Occupied(view, me, ZoneKind.ActiveSpot)) return "move-up";
        if (zones.Length > 0 && zones.All(zone => zone is { } known && VCardStageLayout.IsStageZone(known.Kind))) return "target";
        return zones.All(zone => zone is null or { Kind: ZoneKind.Library }) ? "deck" : "other";
    }

    /// <summary>Selects an answer by pointer and returns the option ids the screen should now hold; null when it could not.</summary>
    private async Task<string[]?> SelectOnScreen(PlayerView view, DecisionView decision, string kind)
    {
        var count = Math.Max(decision.MinSelections, Math.Min(1, decision.MaxSelections));
        var enabled = decision.Options.Where(option => option.Enabled).ToArray();
        switch (kind)
        {
            case "target" or "move-up" or "hand" or "setup":
            {
                var bodies = _screen.TableCardsOnScreen().ToDictionary(entry => entry["id"].AsInt64(), entry => entry);
                // The last options first where there is a choice: the rules order them best-first, and an answer that
                // differs from the default proves the click, not the order, decided it.
                var chosen = enabled.Where(option => option.Card is { } card && bodies.ContainsKey(card.Value)).Reverse().Take(count).ToArray();
                if (chosen.Length < count)
                {
                    Check(false, $"{kind}: every card the question offers has a body to click ({chosen.Length} of {count})");
                    return null;
                }
                foreach (var option in chosen)
                {
                    if (bodies[option.Card!.Value.Value]["hand"].AsBool())
                    {
                        // A hand card is fanned and turned, and its right neighbour covers its right part: aim at a point
                        // of its own face on the left, hover first (the card lifts), then aim again and click.
                        await Move(HandPoint(option.Card.Value) ?? bodies[option.Card.Value.Value]["rect"].AsRect2().GetCenter());
                        await Frames(8);
                        await Click(HandPoint(option.Card.Value) ?? bodies[option.Card.Value.Value]["rect"].AsRect2().GetCenter());
                    }
                    else await Click(bodies[option.Card.Value.Value]["rect"].AsRect2().GetCenter());
                    // Re-read the bodies: a selected hand card can lift and the hand re-fan.
                    bodies = _screen.TableCardsOnScreen().ToDictionary(entry => entry["id"].AsInt64(), entry => entry);
                }
                var lit = chosen.All(option => _screen.LightOf(option.Card!.Value) == GlowState.Selected);
                Check(lit, $"{kind}: a click on {(kind is "hand" or "setup" ? "the hand card" : "the VTuber on the stage")} selects it as the answer ({string.Join(", ", chosen.Select(option => option.Label))})");
                var others = enabled.Except(chosen).Where(option => option.Card is { } card && bodies.ContainsKey(card.Value)).ToArray();
                Check(others.All(option => _screen.LightOf(option.Card!.Value) == GlowState.Target),
                    $"{kind}: the other cards the question offers stay lit as targets ({others.Length})");
                return chosen.Select(option => option.Id).ToArray();
            }
            case "spot":
            {
                var outlines = _screen.VCardSpotsOnScreen();
                var offered = VCardEffectPresentation.SpotOptions(view, decision);
                Check(offered.Count == enabled.Length && offered.Keys.All(spot => _screen.VCardSpotLights.TryGetValue(spot, out var light) && light == SpotLight.Target),
                    $"spot: every spot the question offers is lit on the stage ({offered.Count} of {enabled.Length})");
                // An occupied spot is answered through its VTuber: click it first...
                var occupied = offered.Where(pair => Occupied(view, pair.Key)).Select(pair => (KeyValuePair<ZoneId, string>?)pair).FirstOrDefault();
                if (occupied is { } held)
                {
                    var occupant = view.Zones.First(zone => zone.Zone == held.Key).Cards[0].Id;
                    var body = _screen.TableCardsOnScreen().FirstOrDefault(entry => entry["id"].AsInt64() == occupant.Value);
                    Check(body is not null && _screen.LightOf(occupant) == GlowState.Target, $"spot: the VTuber in an offered spot is lit as a target ({held.Key.Kind} {held.Key.Slot})");
                    if (body is not null) await Click(body["rect"].AsRect2().GetCenter());
                    Check(_screen.VCardSpotLights.TryGetValue(held.Key, out var heldLight) && heldLight == SpotLight.Chosen,
                        $"spot: a click on the VTuber in {held.Key.Kind} {held.Key.Slot} selects its spot ({held.Value})");
                    if (_pictured.Add("spot-vtuber")) await Shot("q-spot-vtuber-scenario");
                }
                // ...then an empty spot, whose frame is the only thing to click; one answer replaces the other.
                var pick = offered.Where(pair => !Occupied(view, pair.Key)).Select(pair => (KeyValuePair<ZoneId, string>?)pair).FirstOrDefault();
                Check(pick is not null, $"spot: the question offers an empty spot to answer on its frame ({offered.Count} spots)");
                if (pick is null && occupied is { } only) return [only.Value];
                if (pick is not { } spot || !outlines.TryGetValue(spot.Key, out var outline))
                {
                    Check(false, "spot: an offered spot has a frame on the screen");
                    return null;
                }
                var centre = outline.Aggregate(Vector2.Zero, (sum, point) => sum + point) / outline.Length;
                await Click(centre);
                Check(_screen.VCardSpotLights.TryGetValue(spot.Key, out var chosenLight) && chosenLight == SpotLight.Chosen,
                    $"spot: a click on the frame of {spot.Key.Kind} {spot.Key.Slot} selects that spot ({spot.Value})");
                return [spot.Value];
            }
            case "yes/no" or "deck" or "other" or "setup-spot":
            {
                // Rows in the side list: the ones whose cards are nowhere on the table, and yes/no.
                var chosen = (kind == "yes/no" ? enabled.Where(option => option.Id == "yes") : enabled.AsEnumerable().Reverse()).Take(count).ToArray();
                if (kind == "deck" && enabled.Length > 0 && enabled.All(option => option.Card is not null))
                    Check(_screen.CardShelf is not null, "deck: cards of the deck are offered as card faces on the shelf");
                if (kind is "deck" or "other" && _screen.CardShelf is { } shelf)
                    return await SelectOnShelf(decision, enabled, chosen, shelf, kind);
                foreach (var option in chosen)
                {
                    var label = DecisionLabels.Option(decision, option, UiLocalization.Text);
                    var row = _screen.GetNode<Control>("Rail/Content/Scroll/Actions").GetChildren().OfType<Button>()
                        .FirstOrDefault(button => button.Visible && (button.Text == label || button.Text == "✓ " + label));
                    if (row is null) { Check(false, $"{kind}: the side list has a row for '{label}'"); return null; }
                    await ScrollIntoView(row);
                    await Click(row.GetGlobalRect().GetCenter());
                }
                if (ActionSelection.AnswersAtOnce(decision)) { await Frames(4); return chosen.Select(option => option.Id).ToArray(); }
                var rows = _screen.GetNode<Control>("Rail/Content/Scroll/Actions").GetChildren().OfType<Button>().Where(button => button.Text.StartsWith("✓ ", StringComparison.Ordinal)).ToArray();
                Check(rows.Length == chosen.Length, $"{kind}: the chosen rows are marked in the side list ({rows.Length} of {chosen.Length})");
                return chosen.Select(option => option.Id).ToArray();
            }
        }
        Check(false, $"A question of a shape this check does not know: {decision.Kind} {decision.Prompt}");
        return null;
    }

    /// <summary>
    /// Cards that lie nowhere on the table are chosen from the shelf: every offered card is there once with its count, the
    /// pointer brings its reading card without covering it, the table behind can be looked at, and a click selects.
    /// </summary>
    private async Task<string[]?> SelectOnShelf(DecisionView decision, DecisionOption[] enabled, DecisionOption[] chosen, DecisionCardShelf shelf, string kind)
    {
        var entries = Enumerable.Range(0, shelf.FaceCount).Select(shelf.EntryAt).ToArray();
        Check(entries.SelectMany(entry => entry.Options).Order().SequenceEqual(decision.Options.Select(option => option.Id).Order()),
            $"{kind}: the shelf shows every offered card and no other ({entries.Sum(entry => entry.Options.Count)} in {entries.Length} faces of {decision.Options.Count})");
        Check(_screen.GetNode<Control>("Rail/Content/Scroll/Actions").GetChildren().OfType<Button>().All(button => !button.Visible || enabled.All(option => option.Label != button.Text)),
            $"{kind}: the side list does not repeat the shelf's cards");
        await Click(shelf.GetNode<Button>("Panel/Content/Head/LookAtTable").GetGlobalRect().GetCenter()); await Frames(3);
        Check(shelf.Folded && !shelf.GetNode<Control>("Panel").Visible, $"{kind}: the player can put the shelf aside to look at the table");
        await Click(shelf.GetNode<Button>("BackToCards").GetGlobalRect().GetCenter()); await Frames(3);
        Check(!shelf.Folded && shelf.GetNode<Control>("Panel").Visible, $"{kind}: and take it back");
        foreach (var option in chosen)
        {
            var index = Array.FindIndex(entries, entry => entry.Options.Contains(option.Id));
            await ScrollIntoView(shelf.FaceButton(index));
            var centre = shelf.FaceButton(index).GetGlobalRect().GetCenter();
            await Move(centre); await Frames(4);
            var reading = _screen.GetNode<Control>("CardPreview");
            Check(shelf.ReadsByItself ? !reading.Visible : reading.Visible && !reading.GetGlobalRect().HasPoint(centre),
                $"{kind}: a small face brings the reading card beside it, a large one is read as it is (large {shelf.ReadsByItself}, reading {reading.Visible})");
            await Click(centre); await Frames(3);
            Check(shelf.FaceButton(index).GetNode<CardFace>("Face").Selected, $"{kind}: a click on the shelf selects the card ({option.Label})");
        }
        // Equal copies share a face, so the screen may hold another copy's id than the one looked for here.
        return chosen.Select(option => entries.First(entry => entry.Options.Contains(option.Id)))
            .GroupBy(entry => entry).SelectMany(group => group.Key.Options.Take(group.Count())).ToArray();
    }

    /// <summary>A point on the left part of a hand card's own face, which its right neighbour does not cover.</summary>
    private Vector2? HandPoint(CardInstanceId card)
    {
        var hand = _screen.FindChildren("*", "", true, false).OfType<HandController>().FirstOrDefault();
        var face = Faces().FirstOrDefault(entry => entry.Card?.Id == card && hand is not null && hand.IsAncestorOf(entry));
        return face is null ? null : face.GetGlobalTransform() * new Vector2(face.Size.X * .2f, face.Size.Y * .4f);
    }

    private async Task ScrollIntoView(Control control)
    {
        for (var parent = control.GetParent(); parent is not null; parent = parent.GetParent())
            if (parent is ScrollContainer scroll) { scroll.EnsureControlVisible(control); break; }
        await Frames(4);
    }

    // ------------------------------------------------------------------ the stacked match

    /// <summary>
    /// A stacked match whose first seat reveals Silvervale in its first turn (a VTuber target; rules version 10: it is the
    /// one PL8 VTuber of the opening hand, so the Board Setup puts it in the Active Spot) and plays Rawr xD on its sixth
    /// (a board spot with more than ten cards in hand), and whose opponent opens with Spike (Coins, a PL counter) and then
    /// plays a refused Lock card (a refused effect): Tricky with a sentence no card prints, from the scenario's own
    /// catalogue copy (<see cref="VCardTableScenario.LoadCatalogue"/>).
    /// </summary>
    private async Task PlayQuestionScenario()
    {
        var scenario = VCardTableScenario.Build();
        var refusedName = scenario.RefusedLock.Name;
        Check(!new VCardRules(scenario.Catalogue).ReadingOf(scenario.RefusedLock.Id).Supported, $"scenario: the stacked deck carries a Lock card the rules refuse ({refusedName}, {scenario.RefusedLock.Id})");
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["check-questions"] = scenario.Mine, ["check-coins"] = scenario.Theirs };
        var engine = new MatchEngine(new MatchConfig
        {
            Players =
            [
                new PlayerConfig { DisplayName = "Du", DeckListId = "check-questions" },
                new PlayerConfig { DisplayName = "Gegner", DeckListId = "check-coins" },
            ],
            // "Du" is the agreed Starting Player (6.1.1.2), so the scenario's turns stay the ones it counts.
            Options = new Dictionary<string, string>
            {
                ["format"] = VCardFormat.Standard.Name, [VCardRules.StackedLibraryKey] = "true", [VCardRules.StartingPlayerKey] = "0",
            },
        }, new VCardRules(scenario.Catalogue, decks), decks, seed: VCardTableScenario.Seed);
        var me = engine.State.Players[0].Id;
        var myTurns = 0; var lastTurn = -1; var theirTurns = 0; var theirLast = -1; var theirPlays = 0; var burnSeen = false; var chipsSeen = false; var coinsSeen = false;
        var refusedSeen = false;
        for (var step = 0; step < 400 && engine.Outcome is null && myTurns <= 7; step++)
        {
            if (engine.State.PendingDecisions.Count > 0) { await Answer(engine, me, "scenario"); continue; }
            var active = engine.State.ActivePlayer;
            if (active == me && engine.State.TurnNumber != lastTurn) { lastTurn = engine.State.TurnNumber; myTurns++; }
            if (active != me && engine.State.TurnNumber != theirLast) { theirLast = engine.State.TurnNumber; theirTurns++; }
            var actor = engine.State.PriorityPlayer; // the active player, or the opponent while the Queue waits (4.6.5)
            var offers = engine.Rules.GetLegalActions(engine.State, actor);
            if (offers.Count == 0) throw new InvalidOperationException($"Scenario: nobody can act on turn {engine.State.TurnNumber}");
            LegalAction chosen;
            // The opponent plays one card on each of its first two turns only, so its Backstage stays empty for the spot
            // question: an empty spot is answered on its frame, an occupied one (its Active VTuber) through its VTuber.
            // The opponent plays a VTuber on its first turn, Spike ("-1 PL to a VT you control. Coin Pile twice.") on its
            // second and the refused Lock card on its third, then only passes.
            if (actor != me) chosen = (theirPlays < theirTurns && theirTurns <= 3 ? offers.FirstOrDefault(offer => offer.Action is PlayCardAction
                    && theirTurns switch { 1 => offer.CardName != "Spike" && offer.CardName != refusedName, 2 => offer.CardName == "Spike", _ => offer.CardName == refusedName }) : null)
                ?? offers.FirstOrDefault(offer => offer.Action is PassPriorityAction) ?? offers[0];
            else
            {
                var wanted = myTurns == 2 ? "Silvervale" : myTurns == 6 ? "Rawr" : null;
                chosen = offers.FirstOrDefault(offer => wanted is not null && offer.Action is PlayCardAction && offer.CardName?.Contains(wanted, StringComparison.Ordinal) == true)
                    ?? offers.First(offer => offer.Action is PassPriorityAction);
            }
            if (actor != me && chosen.Action is PlayCardAction) theirPlays++;
            var result = engine.Submit(chosen.Action);
            if (!result.Accepted) throw new InvalidOperationException($"Scenario: the rules refused '{chosen.Label}': {result.Error}");
            if (engine.State.PendingDecisions.Count > 0) continue;

            var view = engine.ViewFor(me);
            if (!chipsSeen && view.AllKnownCards.Any(card => card.Counters.Any(counter => counter.Type == VCardTokens.PowerLevel && counter.Amount != 0)))
            {
                chipsSeen = true;
                await Show(view);
                await LookAtChips(view);
            }
            if (!refusedSeen && view.Zones.Any(zone => VCardStageLayout.IsStageZone(zone.Zone.Kind) && zone.Zone.Owner != me
                    && zone.Cards.Any(card => card.Revealed && card.Name == refusedName)))
            {
                // The opponent's refused Lock card on its stage (a Mascot on its Mascot Spot): its refused effect is marked on
                // the face in the player's language.
                refusedSeen = true;
                await Show(view);
                await Frames(10);
                CheckEffectBadges(view, "scenario-refused", refusedOnStage: true);
                await Shot("scenario-refused");
            }
            if (!coinsSeen && view.Players.Any(player => player.Resources.TryGetValue(VCardTokens.Coins, out var coins) && coins > 0))
            {
                coinsSeen = true;
                await Show(view);
                var hudText = string.Join(" | ", HudTexts());
                var owner = view.Players.First(player => player.Resources.TryGetValue(VCardTokens.Coins, out var coins) && coins > 0);
                Check(hudText.Contains(UiLocalization.Text("match.hud.vcard_coins", owner.Resources[VCardTokens.Coins]), StringComparison.Ordinal),
                    $"scenario: the seat panel shows the Coins the rules report in words ({owner.Resources[VCardTokens.Coins]}; panels: {hudText})");
                await Shot("scenario-coins");
                CheckNoRawKeys(view, "scenario-coins");
            }
            if (!burnSeen && view.Players.Any(player => VCardEffectPresentation.SpotStatuses(player.Id, player.Resources).Count > 0))
            {
                burnSeen = true;
                await Show(view);
                await Frames(10);
                var statuses = view.Players.SelectMany(player => VCardEffectPresentation.SpotStatuses(player.Id, player.Resources)).ToArray();
                var chips = _screen.SpotStatusChips;
                Check(statuses.All(status => chips.Any(chip => chip.Spot == status.Spot && chip.Visible && chip.Text.StartsWith(VCardEffectPresentation.TokenName(status.Token)!.ToUpperInvariant(), StringComparison.Ordinal))),
                    $"scenario: every spot status the rules report has a chip on its spot ({string.Join(", ", statuses.Select(status => $"{status.Token}@{status.Spot.Kind}{status.Spot.Slot}"))}; chips {string.Join(", ", chips.Select(chip => $"{chip.Text}@{chip.Spot.Kind}{chip.Spot.Slot}:{chip.Visible}"))})");
                await Shot("scenario-burn");
                CheckNoRawKeys(view, "scenario-burn");
                // One synthetic question of the shape the rules send for "may" (no reachable card asks it, see remarks).
                await AnswerSyntheticYesNo(view);
                await AnswerSyntheticOrder(view);
            }
        }
        Check(chipsSeen && burnSeen && coinsSeen && refusedSeen, $"scenario: the stacked match reached a PL counter, a Burned spot, Coins and a refused effect on the stage (chips {chipsSeen}, burn {burnSeen}, coins {coinsSeen}, refused {refusedSeen}: {refusedName})");
    }

    /// <summary>A yes/no question of exactly the shape VCardRules sends for "may", applied to a real view.</summary>
    private async Task AnswerSyntheticYesNo(PlayerView real)
    {
        var decision = new DecisionView(new DecisionId(990_001), DecisionKind.YesNo, "CyYu (Shark Mode): you may \"Undertow 1\".",
            [new DecisionOption("yes", "Yes"), new DecisionOption("no", "No")], 1, 1);
        var view = WithQuestion(real, decision);
        await Show(view);
        await Shot("q-yes-no-synthetic");
        var before = _answers.Count;
        if (await SelectOnScreen(view, decision, "yes/no") is null) return;
        Check(_answers.Count == before + 1 && _answers[^1].Id == decision.Id && _answers[^1].Picks.SequenceEqual(["yes"]),
            "yes/no (synthetic question of the rules' shape, no supported card reaches it): one click on its row answers \"yes\"");
        if (_answers.Count == before + 1) _answeredKinds.TryAdd("yes/no", "synthetic");
        await Show(real);
    }

    /// <summary>
    /// An ordering question of exactly the shape VCardRules sends for "put the rest back on top in any order" (Freakbot,
    /// aw-056: kind OrderCards, every option once, cards that lie in the deck and so nowhere on the table). It is answered
    /// in another order than the listed one, so the numbers and the answer prove the clicks and not the list.
    /// </summary>
    private async Task AnswerSyntheticOrder(PlayerView real)
    {
        var decision = new DecisionView(new DecisionId(990_002), DecisionKind.OrderCards,
            "Freakbot: put the cards back on top of the deck in any order, the first one on top.",
            [new DecisionOption("card:990101", "Cyanide-Chan", new CardInstanceId(990_101)), new DecisionOption("card:990102", "Silvervale", new CardInstanceId(990_102)),
             new DecisionOption("card:990103", "Rawr xD", new CardInstanceId(990_103))], 3, 3) { RequiresOrdering = true };
        await Show(WithQuestion(real, decision));
        var confirm = _screen.GetNode<Button>("Rail/Content/Buttons/Confirm");
        var wanted = new[] { decision.Options[2], decision.Options[0], decision.Options[1] };
        var before = _answers.Count;
        for (var index = 0; index < wanted.Length; index++)
        {
            Check(confirm.Disabled, $"order: {index} of {wanted.Length} cards placed cannot be confirmed yet");
            var label = DecisionLabels.Option(decision, wanted[index], UiLocalization.Text);
            Button? Row(string text) => _screen.GetNode<Control>("Rail/Content/Scroll/Actions").GetChildren().OfType<Button>()
                .FirstOrDefault(button => button.Visible && button.Text == text);
            if (Row(label) is not { } row) { Check(false, $"order: the side list has a row for '{label}'"); return; }
            await ScrollIntoView(row);
            await Click(row.GetGlobalRect().GetCenter());
            await Frames(4);
            var numbered = UiLocalization.Text("match.decision.order_item", index + 1, label);
            Check(Row(numbered) is not null, $"order: the clicked row carries its place in the order ('{numbered}')");
        }
        await Shot("q-order-synthetic");
        CheckNoRawKeys(real, "q-order-synthetic");
        Check(!confirm.Disabled, "order: the complete order can be confirmed");
        await Click(confirm.GetGlobalRect().GetCenter());
        await Frames(4);
        Check(_answers.Count == before + 1 && _answers[^1].Id == decision.Id && _answers[^1].Picks.SequenceEqual(wanted.Select(option => option.Id)),
            "order (synthetic question of the rules' shape for Freakbot): the answer carries the cards in the clicked order");
        await Show(real);
    }

    private static PlayerView WithQuestion(PlayerView view, DecisionView decision)
    {
        var copy = (PlayerView)RuntimeHelpers.GetUninitializedObject(typeof(PlayerView));
        foreach (var field in typeof(PlayerView).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            field.SetValue(copy, field.GetValue(view));
        typeof(PlayerView).GetProperty(nameof(PlayerView.PendingDecisions))!.SetValue(copy, new[] { decision });
        typeof(PlayerView).GetProperty(nameof(PlayerView.LegalActions))!.SetValue(copy, Array.Empty<LegalAction>());
        return copy;
    }

    private void CheckEveryQuestionKindAnswered()
    {
        var missing = RequiredKinds.Where(kind => !_answeredKinds.ContainsKey(kind)).ToArray();
        Check(missing.Length == 0, $"Every question kind the VCard rules ask was answered on the screen ({string.Join(", ", _answeredKinds.Select(pair => $"{pair.Key}:{pair.Value}"))}; missing: {string.Join(", ", missing)})");
    }

    // ------------------------------------------------------------------ Lock, locked cards, chips

    private async Task LookAtLockRing(MatchEngine engine, PlayerId me, LegalAction lockOffer)
    {
        _lockRingSeen = true;
        var view = engine.ViewFor(me);
        var offer = view.LegalActions.FirstOrDefault(candidate => candidate.Action is ActivateAbilityAction { AbilityId: VCardRules.LockAbilityId } action
            && action.Card == ((ActivateAbilityAction)lockOffer.Action).Card);
        if (offer is null) { Check(false, "Lock: the first seat's view carries the Lock offer"); return; }
        var card = ((ActivateAbilityAction)offer.Action).Card;
        var name = offer.CardName ?? "";
        var expected = UiLocalization.Text(offer.Label.EndsWith("(its effect is not supported yet)", StringComparison.Ordinal) ? "match.vcard.lock_unsupported" : "match.vcard.lock", name);
        await Show(view);
        var body = _screen.TableCardsOnScreen().FirstOrDefault(entry => entry["id"].AsInt64() == card.Value);
        if (body is null) { Check(false, $"Lock: {name} has a body to click"); return; }
        var rect = body["rect"].AsRect2();
        await Click(rect.GetCenter());
        await Frames(12);
        var captions = _screen.ActionRingCaptions();
        Check(captions.Any(caption => caption.Contains(expected, StringComparison.Ordinal)) && captions.All(caption => !caption.Contains("Lock " + name, StringComparison.Ordinal) || expected.Contains("Lock " + name, StringComparison.Ordinal)),
            $"Lock: the card's round button is captioned in the player's language ('{expected}'; ring: {string.Join(" | ", captions)})");
        // Hover the round button so the ring shows the caption beside it in the picture.
        var buttons = _screen.GetNode<CardActionRing>("TableLayer/ActionRing").Buttons;
        var index = Array.FindIndex(captions, caption => caption.Contains(expected, StringComparison.Ordinal));
        if (index >= 0 && index < buttons.Count) await Move(buttons[index].GetGlobalRect().GetCenter());
        await Frames(6);
        await Shot("07-lock-ring");
        await Press(Key.Escape);
        await Show(view);
    }

    private async Task LookAtLockedCard(MatchEngine engine, PlayerId me, CardInstanceId card)
    {
        var view = engine.ViewFor(me);
        if (!view.AllKnownCards.Any(known => known.Id == card && known.IsTapped && known.Keywords.Contains(VCardRules.LockedTag))) return;
        _lockedSeen = true;
        await Show(view);
        await Frames(20); // the turn animation
        var bodies = _screen.TableCardsOnScreen().Where(entry => !entry["hand"].AsBool()).ToDictionary(entry => entry["id"].AsInt64(), entry => entry["rect"].AsRect2());
        Check(bodies.TryGetValue(card.Value, out var locked) && locked.Size.X > locked.Size.Y,
            $"Locked: the card lies sideways on the stage (4.4.2.3; {locked.Size.X:0}x{locked.Size.Y:0})");
        var face = Faces().FirstOrDefault(entry => entry.Card?.Id == card && entry.RenderedVCardChips.Count > 0);
        Check(face is not null && face.RenderedVCardChips.Contains(UiLocalization.Text("match.vcard.locked")),
            $"Locked: its face says so in the player's language ({string.Join(" · ", face?.RenderedVCardChips ?? [])})");
        await Shot("08-locked");
        CheckNoRawKeys(view, "08-locked");
    }

    private async Task LookAtChips(PlayerView view)
    {
        await Frames(10);
        var counted = view.AllKnownCards.Where(card => card.Counters.Any(counter => counter.Type == VCardTokens.PowerLevel && counter.Amount != 0)).ToArray();
        foreach (var card in counted)
        {
            var expected = VCardEffectPresentation.Chips(card.Counters).Select(chip => chip.Text).ToArray();
            var face = Faces().FirstOrDefault(entry => entry.Card?.Id == card.Id && entry.RenderedVCardTokens.Count > 0);
            Check(face is not null && expected.All(face.RenderedVCardTokens.Contains),
                $"scenario: {card.Name}'s tokens are chips on its face ({string.Join(", ", expected)}; drawn {string.Join(", ", face?.RenderedVCardTokens ?? [])})");
        }
        // Open the large card display over the first counted VTuber: its inspector lists the token in words.
        var body = _screen.TableCardsOnScreen().FirstOrDefault(entry => counted.Any(card => card.Id.Value == entry["id"].AsInt64()) && !entry["hand"].AsBool());
        if (body is not null) { await Move(body["rect"].AsRect2().GetCenter()); await Frames(12); }
        await Shot("scenario-chips");
        CheckNoRawKeys(view, "scenario-chips");
        await Move(new Vector2(6, 6));
    }

    // ------------------------------------------------------------------ what the surfaces say

    private IEnumerable<CardFace> Faces() =>
        _screen.FindChildren("*", "", true, false).OfType<CardFace>().Where(face => face.IsInsideTree());

    private IEnumerable<string> HudTexts() =>
        new[] { "Player", "Opponent" }.SelectMany(parent => _screen.GetNode<Control>(parent).FindChildren("*", "Label", true, false))
            .OfType<Label>().Where(label => label.IsVisibleInTree()).Select(label => label.Text);

    /// <summary>No visible text on the screen and nothing a card face drew prints a raw <c>vcard:</c> key.</summary>
    private void CheckNoRawKeys(PlayerView view, string moment)
    {
        var texts = _screen.FindChildren("*", "", true, false).Select(node => node switch
            {
                Label label when label.IsVisibleInTree() => label.Text + " " + label.TooltipText,
                Button button when button.IsVisibleInTree() => button.Text + " " + button.TooltipText,
                RichTextLabel rich when rich.IsVisibleInTree() => rich.GetParsedText(),
                _ => null,
            }).OfType<string>()
            .Concat(Faces().SelectMany(face => face.RenderedFullKeywordLines.Concat(face.RenderedVCardChips).Concat(face.RenderedVCardTokens)))
            // What the cards' surfaces would say, drawn or not yet drawn.
            .Concat(view.AllKnownCards.Select(card => CardKeywordLabels.Names(card, UiLocalization.Text) + " " + CardKeywordLabels.Describe(card, UiLocalization.Text)))
            .ToArray();
        var raw = texts.Where(text => text.Contains(VCardEffectPresentation.Prefix, StringComparison.Ordinal)).Take(3).ToArray();
        Check(raw.Length == 0, $"{moment}: no surface prints a raw vcard: key ({texts.Length} texts; found: {string.Join(" | ", raw.Select(text => text.Length > 80 ? text[..80] : text))})");
    }

    /// <summary>The faces drawn so far show the effect badges and refused markers the rules report.</summary>
    private void CheckEffectBadges(PlayerView view, string moment, bool refusedOnStage = false)
    {
        var drawn = Faces().Where(face => face.Card is not null && face.RenderedVCardChips.Count > 0).ToArray();
        var marker = "⚠ " + VCardEffectPresentation.RefusedMarker(UiLocalization.Text);
        var wrong = drawn.Where(face => VCardEffectPresentation.Read(face.Card) is { } state
            && (VCardEffectPresentation.Badge(state) is { } badge && face.RenderedVCardChips.Contains(badge) == face.ShowsVCardPrint // the print has its own
                || state.Refused != face.RenderedVCardChips.Contains(marker))).Select(face => face.Card!.Name).ToArray();
        Check(drawn.Length > 0 && wrong.Length == 0, $"{moment}: every drawn VCard face shows its effect badge once (printed or drawn) and, when refused, the marker ({drawn.Length} faces; wrong: {string.Join(", ", wrong)})");
        if (refusedOnStage)
            Check(drawn.Any(face => face.RenderedVCardChips.Contains(marker)), $"{moment}: a refused effect is marked on a face in the player's language ('{marker}')");
    }

    // ------------------------------------------------------------------ pointer

    private async Task Move(Vector2 point)
    {
        using var motion = new InputEventMouseMotion { Position = point, GlobalPosition = point };
        GetViewport().PushInput(motion, true);
        await Frames(1);
    }

    private async Task Click(Vector2 point)
    {
        await Move(point);
        await Frames(8);
        using (var press = new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
                   ButtonMask = MouseButtonMask.Left, Pressed = true })
            GetViewport().PushInput(press, true);
        await Frames(1);
        using (var release = new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false })
            GetViewport().PushInput(release, true);
        await Frames(6);
    }

    private async Task Press(Key key)
    {
        using (var down = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true })
            GetViewport().PushInput(down, true);
        await Frames(1);
        using (var up = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false })
            GetViewport().PushInput(up, true);
        await Frames(6);
    }

    private static bool Occupied(PlayerView view, ZoneId spot) =>
        view.Zones.Any(zone => zone.Zone == spot && zone.Cards.Count > 0);
}
