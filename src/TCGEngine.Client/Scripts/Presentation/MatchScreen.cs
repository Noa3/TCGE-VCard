// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>Presentation only: every submitted command is an unmodified item from the latest view.</summary>
public partial class MatchScreen : Control, ICardArtworkContext
{
    private string? _artworkGameId;
    string? ICardArtworkContext.ArtworkGameId => _artworkGameId;
    public void SetArtworkGame(string? gameId)
    {
        if (_artworkGameId == gameId) return;
        _artworkGameId = gameId;
        foreach (var face in FindChildren("*", "", true, false).OfType<CardFace>()) face.RefreshArtworkContext();
        if (IsNodeReady()) RefreshActionLanguage();
        if (IsNodeReady()) RefreshSpiritFigures();
        // The app names the format before the game; a game that changes the table has to be heard as well.
        if (_gameFormatKnown) ApplyPresentationProfile();
    }
    private PlayerView? _view;
    private Action<GameAction>? _send;
    private Action<DecisionId, IReadOnlyList<string>>? _answer;
    private Action? _undo;
    private string? _undoDescription;
    private readonly Dictionary<CardInstanceId, CardActor3D> _cards = new();
    private readonly List<KeyValuePair<CardInstanceId, CardActor3D>> _boardPickEntries = new();
    private readonly Dictionary<CardInstanceId, CardView> _known = new();
    private ulong _previewShownFrame;
    private readonly List<string> _selectedOptions = new();
    private readonly List<Button> _stackInspectionButtons = new();
    private ArenaTable _world = null!;
    private HandController _hand = null!;
    private Camera3D _camera = null!;
    private PackedScene _actorScene = null!;
    private CardFace _preview = null!;
    private PanelContainer _previewPanel = null!;
    private CardDisplayMode _cardMode;
    public CardDisplayMode CardMode => _cardMode;
    private Control _targeting = null!;
    private Label _previewText = null!;
    private VBoxContainer _actions = null!;
    private readonly List<(Button Button, LegalAction Offer)> _actionLabelButtons = new();
    private Button _primary = null!, _cancel = null!, _undoButton = null!;
    private LegalAction? _pending;
    private CardInstanceId? _cardFilter, _hovered;
    private bool _boardPreview;
    private Vector2? _pointer;
    private ulong _routedEscapeEvent;
    private CardInstanceId? _quietHover;
    private Vector2 Pointer => _pointer ?? GetLocalMousePosition();
    private int _page;
    private double _remaining = -1;
    private int _limit;
    private bool _clockEligible;
    private bool _sending;
    private DecisionId? _submittedDecision;
    private TakeSpecialAction? _submittedChannel;
    private double _sendingAge;
    private readonly HashSet<CardInstanceId> _targets = new();
    public PlayerView? CurrentView => _view;
    public bool AwaitingServerResponse => _sending;
    internal bool AwaitingDecisionAnswer(DecisionId id) => _sending && _submittedDecision == id;
    internal bool AwaitingChannelAction(TakeSpecialAction action) => _sending && _submittedChannel == action;
    public int ActorCount => _cards.Count;
    public int HandCount => _hand.CardCount;
    public int AppliedViews { get; private set; }
    /// <summary>How often the local choice was put away (Esc, right click, the menu opening); for checks.</summary>
    public int Cancellations { get; private set; }
    public string? LastSubmittedLabel { get; private set; }

    public override void _Ready()
    {
        UiLook.DressScene(this); // the scene file is written in the shared look
        // Earlier window notifications cannot initialize a newly attached match screen.
        _seatPanWindowFocused = GetWindow().HasFocus();
        _world = GetNode<ArenaTable>("Arena/Viewport/World");
        _camera = _world.GetNode<Camera3D>("Camera");
        _hand = GetNode<HandController>("Hand");
        // Own the template wrapper; its external mesh/texture dependencies still use Godot's cache.
        _actorScene = ResourceLoader.Load<PackedScene>("res://Scenes/Match/CardActor3D.tscn", cacheMode:ResourceLoader.CacheMode.Ignore);
        _actions = GetNode<VBoxContainer>("Rail/Content/Scroll/Actions");
        _decisionSelectionSummary = GetNode<Label>("Rail/Content/DecisionSelectionSummary");
        _decisionSelectionSummary.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _decisionSelectionProgress = GetNode<Label>("Rail/Content/DecisionSelectionProgress");
        _decisionSelectionProgress.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _targeting = GetNode<Control>("Targeting");
        CreateConnections();
        GetNode<PanelContainer>("Rail").AddThemeStyleboxOverride("panel", MatchStyle.Box(MatchStyle.Panel));
        _showCustomBacks = CardBackVisibility.Load();
        _world.GetNode<OpponentHands3D>("OpponentHands").SetShowCustomBacks(_showCustomBacks);
        _primary = MatchStyle.Button("match.table.primary.wait", true);
        _primary.Name = "Confirm"; _primary.Pressed += Confirm;
        _cancel = MatchStyle.Button(UiLocalization.Text("match.action.reset")); _cancel.Name = "ResetSelection";
        _cancel.Pressed += () => { if (CanUseInteractionButton(_cancel)) Cancel(); };
        _undoButton = MatchStyle.Button(UiLocalization.Text("match.undo.caption", UiLocalization.Text("match.undo.previous_state")));
        _undoButton.Name = "UndoAction";
        _undoButton.Pressed += () => { if (CanUseInteractionButton(_undoButton)) _undo?.Invoke(); };
        var buttons = GetNode<VBoxContainer>("Rail/Content/Buttons");
        buttons.AddChild(_primary); buttons.AddChild(_cancel); buttons.AddChild(_undoButton);
        _previewPanel = GetNode<PanelContainer>("CardPreview");
        _previewHome = _previewPanel.Position;
        _previewHomeSize = _previewPanel.Size;
        _previewPanel.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) _previewPanel.MoveToFront();
        };
        _previewPin = _previewPanel.GetNode<CheckButton>("Content/Details/Pin");

        StylePreviewPanel();
        _preview = _previewPanel.GetNode<CardFace>("Content/Face"); _preview.Detailed = true;
        _previewText = _previewPanel.GetNode<Label>("Content/Details/Scroll/Text");
        _preview.SurfaceChanged += UpdatePreviewArtworkNotice;
        _cardMode = CardDisplaySettings.Load();
        _hand.Chosen += ChooseCard; _hand.Preview += PreviewHand;
        _stackTargets = GetNode<StackDisplay>("Rail/Content/StackScroll/Stack");
        _stackTargets.TargetChosen += ChooseStackTarget;
        CreateTabletopZones();
        CreatePresentation();
        CreateCardEvents();
        CreateMenu();
        InitializePreviewReadingSize();
        InitializePreviewReadingLayout();
        InitializeAltZoom();
        CreateHistory();
        InitializeTableMode();
        InitializeRandomOutcomes();
        InitializeCardTravel();
        Resized += ResizeArena;
        ResizeArena();
    }

    public void SetCardBacks(IReadOnlyDictionary<PlayerId, TCGEngine.Server.CardBackView> backs) =>
        _world.GetNode<OpponentHands3D>("OpponentHands").SetCardBacks(backs);

    public void Bind(Action<GameAction> send, Action<DecisionId, IReadOnlyList<string>> answer) { _send = send; _answer = answer; }

    public void Apply(PlayerView view, int seconds = -1, int limit = 0, bool canUndo = false, string? undoText = null, Action? undo = null, bool clockEligible = true)
    {
        _remaining = seconds; _limit = limit; _undo = undo; _undoDescription = undoText;
        _clockEligible = clockEligible;
        _undoButton.Visible = canUndo; RefreshUndoLanguage();
        // A repeated reference means an unchanged snapshot; a real packet is always a new instance.
        if (ReferenceEquals(_view, view)) return;
        var previous = _view;
        var retainedInspection = CapturePinnedPublicInspection(view);
        var oldDecision = previous?.PendingDecisions.FirstOrDefault();
        var newDecision = view.PendingDecisions.FirstOrDefault();
        if (previous?.Viewer != view.Viewer || oldDecision is null || newDecision is null
            || oldDecision.Id != newDecision.Id || oldDecision.Kind != newDecision.Kind
            || oldDecision.MinSelections != newDecision.MinSelections || oldDecision.MaxSelections != newDecision.MaxSelections
            || !oldDecision.Options.SequenceEqual(newDecision.Options))
            _decisionPage = 0;
        var previousDisclosed = previous is null || _cards.Count == 0 ? null : CardDamageTracker.DisclosedCards(previous);
        var damagePositions = _cards.Where(c => c.Value.IsRevealed && previousDisclosed is not null && previousDisclosed.Contains(c.Key)).ToDictionary(c=>c.Key,c=>c.Value.ToGlobal(c.Value.CombatPose.Origin));
        // Submitted choices are not unanswered intent: a refreshed offer must not re-arm them.
        var retainedOptions = ActionSelection.OpeningDecisionOptions(previous, view, _sending ? Array.Empty<string>() : _selectedOptions);
        var manaFocus = CaptureManaAllocationSnapshotFocus();
        var keepPileSubmission = ApplyBlockerPileView(previous, view);
        // A new packet is not an acknowledgement while it still asks exactly the same question.
        var keepDecisionSubmission = _sending && _submittedDecision is { } submitted
            && previous?.Viewer == view.Viewer && view.Outcome is null
            && oldDecision is not null && newDecision is not null && oldDecision.Id == submitted
            && newDecision.Id == submitted && newDecision.Kind != DecisionKind.ChooseBlockerPiles
            && oldDecision.Kind == newDecision.Kind && oldDecision.Prompt == newDecision.Prompt
            && oldDecision.RequiresOrdering == newDecision.RequiresOrdering
            && oldDecision.MinSelections == newDecision.MinSelections && oldDecision.MaxSelections == newDecision.MaxSelections
            && oldDecision.Options.SequenceEqual(newDecision.Options);
        var keepChannelSubmission = _sending && _submittedChannel is { } channel && previous is not null
            && previous.Viewer == view.Viewer && view.Outcome is null && previous.TurnNumber == view.TurnNumber
            && previous.Phase == view.Phase && previous.PhaseStep == view.PhaseStep
            && previous.PriorityPlayer == view.PriorityPlayer && oldDecision?.Id == newDecision?.Id
            && oldDecision?.Kind == newDecision?.Kind && view.LegalActions.Any(o => o.Action == channel)
            // An accepted Channel use always spends one life. An equivalent payment menu may
            // arrive even after acceptance, so confirm progress from the payer's received score.
            && previous.Players.FirstOrDefault(p => p.Id == view.Viewer)?.Score
                == view.Players.FirstOrDefault(p => p.Id == view.Viewer)?.Score;
        _view = view; AppliedViews++;
        _manaAllocation = !_sending && !GameplayBlocked && _presentation.PriorityTable
            && ReferenceEquals(_manaAllocation?.View, previous)
                ? null : null;
        var retainedManaAllocation = _manaAllocation;
        _historyPanel.Apply(view);
        ObserveRandomOutcomes(previous, view);
        _blockPlan = null;
        _attackBandPlan = null;
        _bandingDamage = null;
        _jointDamage = null;
        _sending = keepPileSubmission || keepDecisionSubmission || keepChannelSubmission;
        if (!_sending) _submittedDecision = null;
        if (!keepChannelSubmission) _submittedChannel = null;
        _pending = null; _previewAction = null; _cardFilter = null; _page = 0; _selectedOptions.Clear(); _targets.Clear();
        ClearTableSelection();
        _selectedOptions.AddRange(retainedOptions);
        _known.Clear();
        // Contradictory disclosure cannot authorize any renderer/hover path through retained metadata.
        // Keep the authoritative view untouched; discard only ambiguous local presentation details.
        var conflictingBoardIds = TableLayout.ConflictingBoardIdentities(view);
        foreach (var card in view.AllKnownCards)
            if (!conflictingBoardIds.Contains(card.Id)) _known[card.Id] = card;
        // Release the actor before discarding its ID; otherwise later pointer departure cannot lower it.
        if (_hovered is { } hovered && _cards.TryGetValue(hovered, out var hoverActor)) hoverActor.SetHovered(false);
        // A formerly visible face may have become hidden: never leave its preview on screen.
        Preview(null); _hovered = null;
        CaptureTravelStarts();
        ConfigureTable(view);
        ApplyBoard(view, previous is null);
        _hand.Apply(view);
        if (_eventBaselinePending) _world.ResetMoorBanks();
        _world.Apply(view);
        _world.GetNode<OpponentHands3D>("OpponentHands").Apply(view);
        var baselinePending = _eventBaselinePending;
        var changes = PublicPresentationChanges.Between(_eventBaselinePending ? null : previous, view);
        BuildPlayers(view, previous, changes.IsBaseline);
        GetNode<TurnBanner>("Rail/Content/Turn").Apply(view, _presentation);
        ApplyTabletopZones();
        _eventBaselinePending = false;
        ApplyEntryMotion(changes);
        _cardEvents.Apply(changes, _cards, _presentation);
        _publicDepartures.Apply(changes, _publicDeparturePositions, _cards, _presentation);
        _publicDeparturePositions.Clear();
        _tabletopZones.ApplyPileEvents(changes);
        RefreshSpiritFigures();
        _combatMotion.Apply(changes, _cards, _presentation, CombatEndpoint);
        _soundscape.SetActive(view.Outcome is null);
        ApplyVCardParty(previous, view, baselinePending);
        _damage.Apply(view, changes.IsBaseline, damagePositions, _presentation);
        BuildStack(view, changes); BuildActions();
        if (manaFocus is not null && retainedManaAllocation is not null)
            RestoreManaAllocationSnapshotFocus(retainedManaAllocation, manaFocus);
        RestorePinnedPublicInspection(retainedInspection);
        RefreshAltZoom();
        ApplyLifeGains(view, changes.IsBaseline);
        ApplyPlayerDamage(view, changes.IsBaseline);
        CueTableLens(previous is null, changes);
        ReadStageLandings(previous, view, changes.IsBaseline);
        QueueVCardShow(previous, view, baselinePending);
        ObserveBotMove(previous, view);
        ReadArrivals(changes);
        ApplyCardTravel(previous, view, changes.IsBaseline);
        PlayCardSounds(view, changes);
        LandUncarriedCards();
        NotifyOwnTurn(previous, view, _preferences);
        ApplyOwnDuelEvents(previous, view, changes);
        PublicPresentationApplied?.Invoke(previous, view, changes);
    }

    private void ApplyBoard(PlayerView view, bool first)
    {
        RefreshTappedCaptionCards(view);
        // One definition of "on the board" (TableLayout.IsBoard): this list used to repeat it inline, and a
        // zone added there - a game's stage - would have had bodies created and freed again on every view.
        var refs = view.Zones.Where(z => TableLayout.IsBoard(z.Zone.Kind))
            .SelectMany(z => z.Cards).DistinctBy(r => r.Id).ToArray();
        var ids = refs.Select(r => r.Id).ToHashSet();
        var actionable = ActionSelection.ForCards(view, ids);
        _publicDeparturePositions.Clear();
        foreach (var id in _cards.Keys.Where(id => !ids.Contains(id)).ToArray())
        {
            if (_publicDepartures.Limit > 0 && PublicDepartureVfx3D.Capture(_cards[id]) is { } pose)
                _publicDeparturePositions[id] = pose;
            // Do not retain faces outside the current authorized board while animating.
            _cards[id].QueueFree(); _cards.Remove(id);
        }
        BeginDuelRows(first); // the duel rows below record themselves; other tables leave the list empty
        if (ApplySlottedBoard(view, first, actionable)) return;
        if (TableLayout.IsShared(view)) { ApplySharedBoard(view, first, actionable); return; }
        var controllers = view.Zones.Where(z => TableLayout.IsBoard(z.Zone.Kind))
            .SelectMany(z => z.Cards.Select(r => (r.Id, Controller: TableLayout.VisibleController(z, r, _known))))
            .DistinctBy(e => e.Id).ToDictionary(e => e.Id, e => e.Controller);
        var near = refs.Where(r => controllers[r.Id] == view.Viewer).ToArray();
        var far = refs.Where(r => controllers[r.Id].HasValue && controllers[r.Id] != view.Viewer).ToArray();
        var unknown = refs.Where(r => !controllers[r.Id].HasValue).ToArray();
        Place(near, 1); Place(far, -1); Place(unknown, 0);
        ReserveBoardBesidePlaques();
        void Place(CardRefView[] items, int side)
        {
            // Fit distinct known-controller bodies while reserving the foreground and anonymous hand strips.
            var packing = DuelBattlefieldPacking.Build(items.Length, farSide: side == -1);
            if (side == 0)
            {
                // No controller is available: preserve the anonymous neutral-row routing rather than infer ownership.
                var legacyColumns = Math.Min(6, Math.Max(1, items.Length));
                var legacyRows = (items.Length + legacyColumns - 1) / legacyColumns;
                packing = new BattlefieldGrid(legacyColumns, legacyRows,
                    Math.Min(1.45f, Math.Min(13.5f / (legacyColumns * 1.9f), 4.5f / Math.Max(2.1f, legacyRows * 2.1f))));
            }
            var columns = packing.Columns;
            var scale = packing.Scale;
            var rowStart = side == 1 ? Math.Max(.5f, 1.05f * scale) : 1.8f;
            // Open the compass aisle only while one row fits. Keep full-size faces
            // between the projected stone mouldings and clear of the foreground hand.
            for (var i = 0; i < items.Length; i++)
            {
                var reference = items[i];
                var fresh = !_cards.TryGetValue(reference.Id, out var actor);
                if (fresh)
                {
                    actor = _actorScene.Instantiate<CardActor3D>();
                    _world.GetNode<Node3D>("Cards").AddChild(actor); _cards.Add(reference.Id, actor);
                    actor.Position = new Vector3(side == 1 ? 7 : -7, .25f, side * 6.7f);
                    actor.SetDisplayMode(_cardMode);
                }
                _known.TryGetValue(reference.Id, out var card);
                actor!.SetCard(reference, card, _presentation);
                actor.Scale = Vector3.One * scale;
                var x = ((i % columns) - (columns - 1) / 2f) * 1.9f * scale - .45f;
                var z = side == 0 ? 0 : side * (rowStart + (i / columns) * DuelBattlefieldPacking.RowPitch * scale);
                var yaw = reference.IsTapped ? -Mathf.Pi / 2 : 0;
                actor.MoveTo(DuelRowTarget(side, actor!, new Vector3(x, .1f, z), yaw), yaw, first || _world.ReducedMotion);
                actor.SetHighlight(actionable.Contains(reference.Id), false, false);
            }
        }
    }

    private void BuildPlayers(PlayerView view, PlayerView? previous, bool baseline = false)
    {
        // A profile refresh also has no previous presentation; restored scores are not new changes.
        baseline |= previous is null;
        var near = GetNode<VBoxContainer>("Player"); var far = GetNode<VBoxContainer>("Opponent");
        if (TableLayout.IsShared(view))
        {
            _seatScoreChanges.Observe(previous, view, baseline);
            Empty(near); Empty(far); BuildSeats(view); return;
        }
        _seatScoreChanges.Clear();
        if (!view.Players.Any(p => p.Id == view.Viewer)) Empty(near);
        if (!view.Players.Any(p => p.Id != view.Viewer)) Empty(far);
        foreach (var player in view.Players)
            BuildDuelHud(player.Id == view.Viewer ? near : far, player, view, baseline);
    }

    private static int Count(PlayerView view, PlayerId player, ZoneKind kind) => view.Zones.Where(z => z.Zone.Kind == kind && z.Zone.Owner == player).Sum(z => z.Count);

    private void BuildStack(PlayerView view, PublicPresentationDelta? changes = null)
    {
        // These controls belong to MatchScreen, not StackDisplay's persistent public entries.
        foreach (var button in _stackInspectionButtons)
        {
            button.GetParent().RemoveChild(button);
            button.QueueFree();
        }
        _stackInspectionButtons.Clear();
        RefreshStackTitle();
        GetNode<ScrollContainer>("Rail/Content/StackScroll").CustomMinimumSize = new Vector2(0, view.Stack.Count == 0 ? 58 : view.Stack.Count == 1 ? 118 : 236);
        GetNode<StackDisplay>("Rail/Content/StackScroll/Stack").Apply(view, _presentation, changes?.AddedStack, changes?.IsBaseline ?? true);
        foreach (var inspection in view.InspectableCards.Where(card => card.Zone.Kind == ZoneKind.Stack))
        {
            var id = inspection.Id;
            var button = MatchStyle.Button("match.stack.hidden_inspection");
            button.Name = "HiddenInspection" + id.Value;
            button.Pressed += () => PreviewInspection(id);
            GetNode<StackDisplay>("Rail/Content/StackScroll/Stack").AddChild(button);
            _stackInspectionButtons.Add(button);
        }
        // The count header describes an empty stack; reserve rows only for real entries
        // or explicitly authorized private inspection controls, never for empty filler.
        GetNode<ScrollContainer>("Rail/Content/StackScroll").Visible = view.Stack.Count > 0 || _stackInspectionButtons.Count > 0;
    }

    /// <summary>The stack caption of the table's profile and the entry count, in the current language.</summary>
    private void RefreshStackTitle()
    {
        if (_view is null) return;
        GetNode<Label>("Rail/Content/StackTitle").Text = UiLocalization.Text("match.stack.title",
            UiLocalization.Text(_presentation.StackLabelKey), _view.Stack.Count);
    }

    /// <summary>Clicking a card opens its authorized symbol options; it never auto-submits an action.</summary>
    public void ChooseCard(CardInstanceId id)
    {
        if (AltZoomActive) return;
        if (GameplayBlocked || _view is null) return;
        PreviewInspection(id);
        if (_sending) return;
        _inspectedZone = null;
        if (_tableMode && ChooseTableCard(id)) return;
        if (_view.PendingDecisions.FirstOrDefault() is { } decision)
        {
            var options = decision.Options.Where(o => o.Enabled && o.Card == id).ToArray();
            // A single payment option is a local selection step, not a command; never submit it implicitly.
            if (options.Length == 1) ToggleOption(decision, options[0].Id);
            // A VTuber standing in a spot the open question names answers with that spot.
            else if (options.Length == 0 && VCardEffectPresentation.SpotOptionForCard(_view, decision, id) is { } spot) ToggleOption(decision, spot);
            else if (options.Length > 1) { _cardFilter = id; BuildActions(); }
            else
            {
                var mana = ActionSelection.PaymentAbilities(_view)
                    .Where(a => a.Action is ActivateAbilityAction ability && ability.Card == id).ToArray();
                if (mana.Length > 0) { _cardFilter = id; BuildActions(); }
            }
            return;
        }
        if (_pending?.Action is DeclareBlockersAction { Assignments.Count: > 1 } groupedBlock)
        {
            // Source navigation must not replace the selected whole declaration with a single block.
            if (groupedBlock.Assignments.Any(pair => pair.Blocker == id))
            { _cardFilter = id; _page = 0; BuildActions(); FocusInteraction(); return; }
            if (!ActionSelection.ForCard(_view, id).Any(offer => offer.Action is DeclareBlockersAction block && block.Player == _view.Viewer)) return;
        }
        if (_pending is { Action: DeclareBlockersAction { Assignments.Count: 1 } } blockPending)
        {
            var source = ((DeclareBlockersAction)blockPending.Action).Assignments[0].Blocker;
            if (source == id) { _cardFilter = id; _page = 0; BuildActions(); FocusInteraction(); return; }
            if (ActionSelection.ForBlockTarget(_view, blockPending, id) is { } targeted) { SelectAction(targeted); return; }
            // Other received blocker menus remain navigable; unmatched attacker clicks preserve the selection.
            if (!ActionSelection.ForCard(_view, id).Any(offer => offer.Action is DeclareBlockersAction block && block.Player == _view.Viewer)) return;
        }
        if (_pending is { } pending
            && pending.Action is ActivateAbilityAction { Targets.Count: 1, StackTargets.Count: 0 } activation)
        {
            if (activation.Card == id)
            {
                // Reopening the source menu must not turn confirmation into the default priority pass.
                _cardFilter = id; _page = 0; BuildActions(); FocusInteraction();
            }
            else if (ActionSelection.ForActivationTarget(_view, pending, id) is { } targeted)
                SelectAction(targeted);
            return;
        }
        if (_pending is { Action: PlayCardAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } } playerCast
            && ActionSelection.ForBattlefieldSpellTarget(_view, playerCast, id) is { } physicalTarget)
        {
            SelectAction(physicalTarget); return;
        }
        if (_pending is { Action: PlayCardAction { Targets.Count: 1 or 2, StackTargets.Count: 0, PlayerTargets.Count: 0 } battlefieldSpell } battlefieldCast
            && ActionSelection.ForBattlefieldSpellTarget(_view, battlefieldCast, battlefieldSpell.Targets[0]) is not null)
        {
            if (battlefieldSpell.Card == id)
            {
                // Reopening the source retains cast intent rather than falling back to priority.
                _cardFilter = id; _page = 0; BuildActions(); FocusInteraction();
            }
            else if (SelectedBattlefieldSpellTarget(_view, battlefieldCast, id) is { } targeted)
                SelectAction(targeted);
            // Target navigation must not open the target's own mana/ability menu. Cancel explicitly changes source.
            return;
        }
        if (_pending is { Action: PlayCardAction { Targets.Count: 1, StackTargets.Count: 0, PlayerTargets.Count: 0 } graveyardSpell } pendingCast
            && graveyardSpell.Card == id
            && ActionSelection.ForGraveyardSpellTarget(_view, pendingCast, graveyardSpell.Targets[0]) is not null)
        {
            // Source navigation preserves the selected physical graveyard object until explicit cancellation or refresh.
            _cardFilter = id; _page = 0; BuildActions(); FocusInteraction(); return;
        }
        var nonCardTargetSource = _pending?.Action switch
        {
            PlayCardAction { Targets.Count: 0, StackTargets.Count: 1, PlayerTargets.Count: 0 } play => (CardInstanceId?)play.Card,
            ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 1, PlayerTargets.Count: 0 } ability => ability.Card,
            PlayCardAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } play => play.Card,
            ActivateAbilityAction { Targets.Count: 0, StackTargets.Count: 0, PlayerTargets.Count: 1 } ability => ability.Card,
            _ => null,
        };
        if (nonCardTargetSource.HasValue)
        {
            if (nonCardTargetSource.Value == id) { _cardFilter = id; _page = 0; BuildActions(); FocusInteraction(); }
            return;
        }
        if (_pending?.Action is AssignCombatDamageAction damage && damage.Attacker == id)
        {
            // Reopening this source is UI navigation, not a new damage choice.
            _cardFilter = id; _page = 0; BuildActions(); FocusInteraction(); return;
        }
        if (_jointDamage is { } joint && joint.IsCurrent(_view, _pending) && joint.Sources.Any(source => source.Source == id))
        {
            _cardFilter = id; _page = 0; BuildActions(); FocusInteraction(); return;
        }
        if (_attackBandPlan is { } bands && bands.IsCurrent(_view, _pending) && bands.Attackers.Contains(id))
        {
            _cardFilter = id; _page = 0; BuildActions(); FocusInteraction(); return;
        }
        var offered = ActionSelection.ForCard(_view, id);
        if (offered.Count == 0) return;
        // The card click only reveals its symbol options; acting on them stays a separate click.
        _cardFilter = id; _pending = null; _page = 0; BuildActions(); FocusInteraction();
    }

    private void RefreshActionLanguage()
    {
        RefreshUndoLanguage();
        if (_view is null) return;
        foreach (var (button, offer) in _actionLabelButtons)
        {
            if (!IsInstanceValid(button) || !button.IsInsideTree() || button.IsQueuedForDeletion()) continue;
            button.Text = ActionButtonLabel(offer);
            DecorateActionSymbol(button, offer);
            button.TooltipText = ActionTooltip(offer, button.Text);
        }
        RefreshStackTargetChoices();
        RefreshDecisionLanguage();
        RefreshCombatDamageHint();
        RefreshPlayCardHint();
        RefreshPlayerTargetHint();
        RefreshPlayerTargetChoices();
        RefreshBattlefieldTargetSlots();
        RefreshActionRailLanguage();
        RefreshBlockPlanLanguage();
        RefreshAttackBandLanguage();
        RefreshBandingDamageLanguage();
        RefreshJointDamageLanguage();
        RefreshTableCaptions();
        RefreshSubmissionCaption();
    }

    private void RefreshUndoLanguage()
    {
        if (_undoButton is null) return;
        var caption = UiLocalization.Text("match.undo.caption", _undoDescription ?? UiLocalization.Text("match.undo.previous_state"));
        _undoButton.Text = caption; _undoButton.TooltipText = caption;
    }

    private void RefreshCombatDamageHint()
    {
        if (_view is null || _view.PendingDecisions.Count != 0
            || _pending?.Action is not (AssignCombatDamageAction or DeclareBlockersAction { Assignments.Count: > 1 })) return;
        GetNode<Label>("Rail/Content/Hint").Text = UiLocalization.Text("match.action.confirm_hint",
            ActionSelection.ButtonLabel(_pending, _view, UiLocalization.Text));
    }

    private void RefreshPlayerTargetHint()
    {
        if (_view is null || _pending is null || _view.PendingDecisions.Count != 0) return;
        if (_pending.Action is PlayCardAction { PlayerTargets.Count: > 0 } or ActivateAbilityAction { PlayerTargets.Count: > 0 })
            GetNode<Label>("Rail/Content/Hint").Text = UiLocalization.Text("match.action.confirm_hint",
                ActionSelection.ButtonLabel(_pending, _view, UiLocalization.Text));
    }

    private void RefreshPlayCardHint()
    {
        if (_view is null || _pending is null || _view.PendingDecisions.Count != 0
            || _pending.Action is not PlayCardAction) return;
        GetNode<Label>("Rail/Content/Hint").Text = UiLocalization.Text("match.action.confirm_hint",
            ActionSelection.ButtonLabel(_pending, _view, UiLocalization.Text, _artworkGameId));
    }

    private string ActionTooltip(LegalAction offer, string label) => UiLocalization.Text(
        (offer.Action is TakeSpecialAction && _view?.PendingDecisions is [{ Kind: DecisionKind.PayMana }])
        || (_cardFilter.HasValue && !ActionSelection.HasTargets(offer.Action) && offer.Action is not AssignCombatDamageAction)
            ? "match.action.direct_hint" : "match.action.confirm_hint", label);

    private string ActionButtonLabel(LegalAction offer)
    {
        if (TableRowLabel(offer) is { } shortcut) return shortcut;
        var label = ActionSelection.ButtonLabel(offer, _view!, UiLocalization.Text, _artworkGameId);
        if (ActionSelection.FixedManaSymbols(offer, _view!, _artworkGameId) is not null) return label;
        if (_view!.PendingDecisions.Count != 1 || _view.PendingDecisions[0].Kind != DecisionKind.PayMana
            || offer.Action is not ActivateAbilityAction activation) return label;
        var source = _known.TryGetValue(activation.Card, out var card) ? card.Name : offer.CardName;
        return UiLocalization.Text("match.action.payment_mana", source ?? string.Empty, label);
    }

    private void BuildActions()
    {
        if (_replayMode) { BuildReplayRail(); return; }
        var manaFocus = CaptureManaAllocationSnapshotFocus();
        var selection = _manaAllocation;
        PrepareTableRing();
        BuildActionControls();
        RefreshTableRail();
        RefreshSubmissionCaption();
        if (manaFocus is not null && selection is not null)
            RestoreManaAllocationSnapshotFocus(selection, manaFocus);
        HandOverParkedFocus();
    }

    private void BuildActionControls()
    {
        _publicZoneCaptions.Clear();
        _blockerPileLabels.Clear();
        _blockerPileButtons.Clear();
        _blockPlanButtons.Clear();
        _blockPlanLabels.Clear();
        _attackBandButtons.Clear();
        _bandingDamageRows.Clear();
        _jointDamageHeadings.Clear();
        _jointDamageRows.Clear();
        _actionRailMenuActive = false; _actionRailHintActive = false; _actionRailNextPage = null;
        _actionLabelButtons.Clear();
        _decisionLabelButtons.Clear();
        _libraryNavigationButtons.Clear();
        RefreshDecisionSelectionSummary();
        // The card shelf closes with its question in every edition. This line once stood inside one game's guard, so in
        // an edition without that game the shelf of an answered question stayed open over the table for the rest of the duel.
        if (_view is null || _view.PendingDecisions.Count == 0 || _presence?.WaitingForReconnect == true
            || VCardRevealHoldActive
            ) _shelf?.Close();
        if (_view is null) return;
        RefreshStackTargetChoices();
        _cancel.Visible = true;
        RefreshPlayerTargetChoices();
        RefreshBattlefieldTargetSlots();
        _previewAction = null;
        if (_pending is null && _view.PendingDecisions.Count == 0) _targets.Clear();
        if (_presence?.WaitingForReconnect == true)
        {
            // Catalogue keys: Godot words both captions in the current language and rewords them on a switch.
            Empty(_actions); _primary.Disabled=true; _primary.Text="match.presence.waiting";
            GetNode<Label>("Rail/Content/Hint").Text="match.presence.server_waiting"; UpdateHighlights(); return;
        }
        if (!_sending && _view.PendingDecisions.Count == 0 && BuildZoneInspector()) { UpdateHighlights(); return; }
        Empty(_actions);

        var hint = GetNode<Label>("Rail/Content/Hint");
        if (_view.PendingDecisions.FirstOrDefault() is { Kind: DecisionKind.ChooseBlockerPiles } pileDecision)
            BuildBlockerPileControls(pileDecision);
        else if (_view.PendingDecisions.Count > 0 && VCardRevealHoldActive)
        {
            // A VCard reveal is still turning its cards: the question their effects ask comes once they lie face up.
            hint.Text = UiLocalization.Text("match.vcard.revealing");
            _primary.Text = UiLocalization.Text("match.decision.confirm"); _primary.Disabled = true;
            ScheduleRevealRebuild();
        }
        else if (_view.PendingDecisions.FirstOrDefault() is { } decision)
        {
            hint.Text = QuestionText(decision);
            if (TableHidesManaChooser(decision)) _manaAllocation = null; else AddManaAllocationPicker();
            var shelved = RefreshCardShelf(decision);
            if (!shelved) AddDecisionPager(decision);
            AddLibraryDecisionNavigation(decision);
            if (!shelved || !ShelfShowsWholeLibrary(decision)) AddPrivateLibraryInspection(decision);
            var decisionMenu = LibraryDecisionMenu(decision);
            AddLibraryDecisionReturn(decision, decisionMenu);
            foreach (var option in shelved ? decisionMenu : decisionMenu.Skip(_decisionPage * DecisionPageSize).Take(DecisionPageSize))
            {
                // Table mode answers a card option on the card itself; its light and frame carry the state.
                if (TableHidesOption(decision, option) || shelved && option.Card is not null) continue;
                var button = MatchStyle.Button(DecisionOptionButtonText(decision, option));
                button.TooltipText = decision.RequiresOrdering ? button.Text : DecisionLabels.Option(decision, option, UiLocalization.Text);
                _decisionLabelButtons.Add((button, decision, option));
                Fit(button); button.Disabled = !option.Enabled || _sending;
                button.MouseEntered += () => PreviewDecisionOption(decision, option);
                button.FocusEntered += () => PreviewDecisionOption(decision, option);
                button.Pressed += () => { if (CanUseInteractionButton(button)) ToggleOption(decision, option.Id); };
                _actions.AddChild(button);
            }
            _targets.Clear(); foreach (var option in decision.Options.Where(o => o.Enabled && o.Card.HasValue)) _targets.Add(option.Card!.Value);
            var manaAbilities = ActionSelection.PaymentAbilities(_view);
            foreach (var offered in manaAbilities)
            {
                var ability = (ActivateAbilityAction)offered.Action;
                _targets.Add(ability.Card);
                if (_cardFilter.HasValue && _cardFilter.Value != ability.Card) continue;
                if (TableHidesPayment(ability.Card)) continue;
                var button = MatchStyle.Button(ActionButtonLabel(offered));
                DecorateActionSymbol(button, offered);
                button.TooltipText = ActionTooltip(offered, button.Text);
                _actionLabelButtons.Add((button, offered));
                button.Name = $"PaymentMana{ability.Card.Value}_{_actions.GetChildCount()}";
                Fit(button); button.Disabled = _sending;
                button.Pressed += () => { if (CanUseActionButton(button, offered)) Submit(offered); };
                _actions.AddChild(button);
            }
            foreach (var offered in ActionSelection.PaymentSpecialActions(_view))
            {
                var button = MatchStyle.Button(ActionButtonLabel(offered));
                button.TooltipText = ActionTooltip(offered, button.Text);
                _actionLabelButtons.Add((button, offered));
                Fit(button); button.Disabled = _sending;
                button.Pressed += () => { if (!AltZoomActive && CanUseActionButton(button, offered)) Submit(offered); };
                _actions.AddChild(button);
            }
            _primary.Text = UiLocalization.Text(DecisionPrimaryKey(decision));
            _primary.Disabled = _sending || !ActionSelection.CanConfirm(decision, _selectedOptions);
        }
        else if (_blockPlan is not { Options: not null })
        {
            var menu = TableMenu() ?? (_cardFilter.HasValue ? ActionSelection.ForCard(_view, _cardFilter.Value) : _view.LegalActions);
            _actionRailMenuActive = true; _actionRailHintActive = true; _actionRailMenuCount = menu.Count;
            const int pageSize = 40;
            var fromCard = _cardFilter.HasValue;
            // The existing primary button already submits this exact offer. Keep decision, inspection, selection and
            // multi-offer lists intact; this list never passes on its own (the one automatic pass is the player's
            // combat-step setting, MatchScreen.CombatAutoPass).
            var primaryOnly = HasPriorityOverlay
                && !fromCard && _pending is null && _view.Outcome is null && _view.PriorityPlayer == _view.Viewer
                && menu is [{ Action: PassPriorityAction passAction }] && passAction.Player == _view.Viewer;
            if (primaryOnly) _cancel.Visible = false; // Nothing is selected or being edited.
            foreach (var offered in menu.Skip(_page * pageSize).Take(primaryOnly ? 0 : pageSize))
            {
                var button = MatchStyle.Button(ActionButtonLabel(offered)); Fit(button); button.Disabled = _sending;
                DecorateActionSymbol(button, offered);
                _actionLabelButtons.Add((button, offered));
                button.TooltipText = ActionTooltip(offered, button.Text);
                // Clicking a card's own symbol performs that action when it needs no further target.
                button.Pressed += () =>
                {
                    if (!CanUseActionButton(button, offered)) return;
                    SelectAction(offered);
                    if (fromCard && !ActionSelection.HasTargets(offered.Action)
                        && offered.Action is not AssignCombatDamageAction) Confirm();
                };
                button.MouseEntered += () => PreviewAction(offered);
                button.MouseExited += () => PreviewAction(null);

                _actions.AddChild(button);
            }
            if (menu.Count > pageSize)
            {
                var next = MatchStyle.Button(UiLocalization.Text("match.action.next_page", _page + 1, 1 + (menu.Count - 1) / pageSize));
                next.Name = "ActionNextPage"; next.Disabled = _sending;
                _actionRailNextPage = next;
                next.Pressed += () => {
                    if (!CanUseInteractionButton(next) || !ReferenceEquals(next, _actionRailNextPage)) return;
                    _page = (_page + 1) % ((menu.Count + pageSize - 1) / pageSize); BuildActions();
                };
                _actions.AddChild(next);
            }
            var pass = _view.LegalActions.FirstOrDefault(a => a.Action is PassPriorityAction);
            _primary.Disabled = _sending || (_pending is null && pass is null);
            RefreshActionRailLanguage();
        }
        _cancel.Disabled = _sending;
        BuildBlockPlanControls();
        BuildAttackBandControls();
        BuildBandingDamageControls();
        BuildJointDamageControls();
        UpdateHighlights();
    }

    private bool CanUseInteractionButton(Button button) =>
        IsInstanceValid(this) && IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree()
        && IsInstanceValid(button) && button.IsInsideTree() && !button.IsQueuedForDeletion()
        && button.IsVisibleInTree() && !button.Disabled
        && !GameplayBlocked && !_sending && _view is not null;

    private bool CanUseActionButton(Button button, LegalAction offered) =>
        CanUseInteractionButton(button) && _view is { } view
        && view.LegalActions.Any(current => ReferenceEquals(current, offered));

    private static void Fit(Button button)
    {
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.Alignment = HorizontalAlignment.Left;
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public void SelectAction(LegalAction offered)
    {
        if (AltZoomActive) return;
        if (GameplayBlocked || _view is null || _sending || !_view.LegalActions.Any(a => ReferenceEquals(a, offered))) return;
        if (offered.Action is not DeclareBlockersAction { Assignments.Count: > 0 }) _blockPlan = null;
        // Table mode has no "add to plan" step: an offer chosen from the list replaces whatever was drafted
        // on the cards, or the main button would send the older draft while the row looks selected.
        if (_tableMode) { _attackPlan = null; _blockPlan = null; EndStageChoice(); }
        if (!ReferenceEquals(_pending, offered)) _attackBandPlan = null;
        _pending = offered; Highlight(ActionSelection.Targets(offered.Action)); BuildActions();
        FocusInteraction();
    }

    public void ChooseDecisionOption(string id)
    {
        if (_view?.PendingDecisions.FirstOrDefault() is { } decision && decision.Options.Any(o => o.Id == id && o.Enabled))
            ToggleOption(decision, id);
    }

    private void ToggleOption(DecisionView decision, string id)
    {
        if (_sending || GameplayBlocked
            || VCardRevealHoldActive
            || !ReferenceEquals(decision, _view?.PendingDecisions.FirstOrDefault())
            || !decision.Options.Any(o => o.Id == id && o.Enabled)) return;
        if (decision.Kind == DecisionKind.ChooseBlockerPiles)
        {
            if (AltZoomActive || _blockerPileRequest is null || id == BlockerPileChoice.EndPile) return;
            ToggleBlockerPileCreature(id); BuildActions(); return;
        }
        if (_selectedOptions.Contains(id)) _selectedOptions.Remove(id);
        else if (decision.MaxSelections == 1)
        {
            _selectedOptions.Clear(); _selectedOptions.Add(id);
        }
        else if (_selectedOptions.Count < decision.MaxSelections) _selectedOptions.Add(id);
        _manaAllocation?.SelectOption(_selectedOptions.Count == 1 ? _selectedOptions[0] : null);
        BuildActions();
        if (_selectedOptions.Count == 1 && OneClickAnswer(decision)) Confirm();
    }

    public void Confirm()
    {
        // The persistent confirmation control can outlive the screen's active presentation.
        if (!CanUseInteractionButton(_primary) || _view is null || AltZoomActive) return;
        _inspectedZone = null;
        if (_view.PendingDecisions.FirstOrDefault() is { } decision)
        {
            if (decision.Kind == DecisionKind.ChooseBlockerPiles) { ConfirmBlockerPiles(decision); return; }
            if (!ActionSelection.CanConfirm(decision, _selectedOptions) || _answer is not { } send) return;
            var selected = _selectedOptions.ToArray();
            BeginDecisionSubmission(decision.Id);
            send(decision.Id, selected); return;
        }
        if (ConfirmBlockPlan()) return;
        if (ConfirmAttackBandPlan()) return;
        if (ConfirmBandingDamage()) return;
        if (ConfirmJointDamage()) return;
        if (ConfirmAttackPlan()) return;
        // The plain offer of a choice of place.
        if (_tableMode && ConfirmStageChoice()) return;
        // A target that has not been chosen yet must not turn the main button into a priority pass.
        if (_tableMode && _aim is not null) return;
        var offered = _pending ?? (_tableMode ? TableInteraction.DefaultOffer(_view)
            : _view.LegalActions.FirstOrDefault(a => a.Action is PassPriorityAction));
        if (offered is not null) Submit(offered);
    }

    private const double SlowReplySeconds = 1.5;

    private void RefreshSubmissionCaption()
    {
        if (!_sending || _view is not { Outcome: null } || _presence?.WaitingForReconnect == true) return;
        // Leave the question and board intact. Only a server view can confirm the action.
        _primary.Disabled = true;
        _primary.Text = UiLocalization.Text(_sendingAge < SlowReplySeconds
            ? "match.action.sending" : "match.action.waiting_reply");
    }

    private void Submit(LegalAction offered)
    {
        if (_sending || _view is null || !_view.LegalActions.Any(a => ReferenceEquals(a, offered))) return;
        _sending = true; _sendingAge = 0; LastSubmittedLabel = offered.Label;
        BuildActions(); _send?.Invoke(offered.Action);
    }

    private void BeginDecisionSubmission(DecisionId id)
    {
        _submittedDecision = id;
        _sending = true; _sendingAge = 0;
        BuildActions(); // A local transport can apply a new view or show a rejection at once.
    }

    public void Reject(string reason)
    {
        _submittedDecision = null;
        _submittedChannel = null;
        ClearTableSelection();
        _sending = false; _pending = null; _blockPlan = null; _attackBandPlan = null; _bandingDamage = null; _jointDamage = null; BuildActions();
        _actionRailHintActive = false;
        GetNode<Label>("Rail/Content/Hint").Text = reason;
    }

    public void Cancel()
    {
        Cancellations++;
        CloseAltZoom();
        _inspectedZone = null;
        _pending = null; _previewAction = null; _cardFilter = null; _selectedOptions.Clear(); _targets.Clear(); _page = 0;
        if (!_sending)
        {
            foreach (var pile in _blockerPiles) pile.Clear();
            _blockerPileIndex = _blockerPilePage = 0;
        }
        _blockPlan = null;
        _attackBandPlan = null;
        _bandingDamage = null;
        _jointDamage = null;
        _manaAllocation?.Clear();
        ClearTableSelection();
        BuildActions(); Preview(null); RestoreTableOverview();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()) return;
        // F1 shows the controls over anything the match has open; the open menu handles F1 itself.
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 } && !MenuOpen && _menu is not null)
        {
            OpenControls(); GetViewport().SetInputAsHandled(); return;
        }
        if (GameplayBlocked) return;
        if (HandlePreviewReadingShortcut(@event))
        {
            GetViewport().SetInputAsHandled(); return;
        }
        if (_routedEscapeEvent == @event.GetInstanceId())
        {
            _routedEscapeEvent = 0;
            GetViewport().SetInputAsHandled(); return;
        }
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space } && !_primary.Disabled)
        {
            // A button of the match framed for the keyboard - one the player tabbed to, or the main button itself -
            // takes Space alone: Godot presses it when the key is released. Pressing the main button here as well
            // answered one key twice. (A button a pointer click left the focus on never gets here: _Input.)
            if (GetViewport().GuiGetFocusOwner() is BaseButton { Disabled: false } framed && IsAncestorOf(framed)
                && framed.HasFocus(true)) return;
            Confirm(); GetViewport().SetInputAsHandled(); return;
        }
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } ||
            @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) Cancel();
    }

    private void ShowPublicZones()
    {
        // Keep the mandatory draft and the command it can send visible together.
        if (_view is null || _view.PendingDecisions.FirstOrDefault()?.Kind == DecisionKind.ChooseBlockerPiles) return;
        _actionRailMenuActive = false; _actionRailHintActive = false;
        Empty(_actions); _publicZoneCaptions.Clear();
        GetNode<Label>("Rail/Content/Hint").Text = "match.public_zones.hint";
        foreach (var zone in _view.Zones.Where(z => z.Zone.Kind is ZoneKind.Graveyard or ZoneKind.Exile or ZoneKind.CommandZone or ZoneKind.Banished or ZoneKind.ExtraDeck))
        {
            var caption = MatchStyle.Label(PublicZoneCaption(zone), 15, MatchStyle.Gold);
            caption.AutoTranslateMode = AutoTranslateModeEnum.Disabled; // the caption holds a player's name
            _publicZoneCaptions.Add((caption, zone)); _actions.AddChild(caption);
            foreach (var r in zone.Cards.Where(r => r.Revealed))
            {
                var button = MatchStyle.Button(r.Name ?? UiLocalization.Text("match.action.unknown_source")); Fit(button);
                BindPublicCardPreview(button, r.Id);
                _actions.AddChild(button);
            }
        }
    }

    private readonly List<(Label Caption, ZoneView Zone)> _publicZoneCaptions = new();

    /// <summary>"Friedhof · Bob · 3": the zone in the current language, its owner as supplied, the public count.</summary>
    private string PublicZoneCaption(ZoneView zone)
    {
        var name = zone.Zone.Kind switch
        {
            ZoneKind.Graveyard => UiLocalization.Text("pile.graveyard"), ZoneKind.Exile => UiLocalization.Text("pile.exile"),
            ZoneKind.CommandZone => UiLocalization.Text("pile.command"), ZoneKind.Banished => UiLocalization.Text("pile.banished"),
            _ => zone.Zone.Kind.ToString(),
        };
        var owner = zone.Zone.Owner is { } id
            ? _view?.Players.FirstOrDefault(player => player.Id == id)?.DisplayName ?? UiLocalization.Text("match.stack.player", id.Value)
            : "—";
        return UiLocalization.Text("match.public_zones.zone", name, owner, zone.Count);
    }

    private void RefreshPublicZoneCaptions()
    {
        foreach (var (caption, zone) in _publicZoneCaptions)
            if (IsInstanceValid(caption) && caption.IsInsideTree() && !caption.IsQueuedForDeletion()) caption.Text = PublicZoneCaption(zone);
    }

    private void Preview(CardView? card)
    {
        _previewPanel.GetNode<Control>("Content/Details/TextSize").Visible = false;
        _handPreview = false;
        var notice = _previewPanel.GetNode<Label>("Content/Details/InspectionNotice");
        notice.Visible = false;
        notice.Text = "";
        _boardPreview = false;
        _previewPin.ButtonPressed = false;
        _previewPin.Visible = false;
        _previewPanel.Position = _previewHome;
        _previewPanel.Size = PreviewReadingEnvelope();
        PreparePreviewTextLayout();
        // Every view hides and shows the preview again within one frame; only one that was really gone fades in.
        if (_previewPanel.Visible) _previewShownFrame = Engine.GetProcessFrames();
        if (card is not null && !_previewPanel.Visible && Engine.GetProcessFrames() > _previewShownFrame + 1)
        { _previewPanel.Visible = true; UiMotion.Reveal(_previewPanel, UiMotion.Quick, 1); }
        _previewPanel.Visible = card is not null;
        RefreshAttachmentNavigation(card?.Id);
        RefreshViewConnections();
        if (card is null) RefreshCardsUnder(null);
        if (card is null) { _preview.SetCard(null); _previewText.Text = ""; UpdatePreviewArtworkNotice(); return; }
        _previewPanel.MoveToFront();
        _preview.SetCard(card);
        UpdatePreviewArtworkNotice();
        _previewPanel.GetNode<Label>("Content/Details/Heading").Text = card.Name;
        _previewPanel.GetNode<ScrollContainer>("Content/Details/Scroll").ScrollVertical = 0;
        UpdatePreviewDescription(card);
        RefreshCardsUnder(card);
        if (!TouchReading) return;
        PrepareTouchReading();
        _previewPanel.Size = PreviewReadingEnvelope();
    }

    private void UpdatePreviewDescription(CardView card)
    {
        if (TouchReading && _artworkGameId == "vcard") { DescribeForTouch(card); return; }
        if (_effectHelp is not null) { ShowEffectHelp([]); ShowEffectType(""); }
        _previewText.Text = DescribePreview(card);
    }

    private string DescribePreview(CardView card) =>
        (card.IsToken ? UiLocalization.Text("match.inspection.token") + " · " : "")
            + ((_artworkGameId == "vcard" ? VCardEffectPresentation.TypeLine(card, UiLocalization.Text) : null) ?? CardTypeWords.Line(_artworkGameId, card.Types))
            // Table mode leaves the line out for a card without any cost: "printed mana cost: none" on every land is noise.
            + "\n\n" + (_artworkGameId == "vcard" ? VCardCardText.Words(card.OracleText, CardTextLocale, UiLocalization.Text) : card.OracleText) +
            (card.Keywords.Count > 0 ? "\n\n" + CardKeywordLabels.Describe(card, TCGEngine.Client.Localization.UiLocalization.Text) : "") +
            // A game's tokens by their printed names with their meaning; a counter key this client has no words for is left out.
            (card.Counters.Count > 0 ? "\n\n" + UiLocalization.Text("match.inspection.counters") + "\n" + string.Join("\n", card.Counters
                .Select(c => VCardEffectPresentation.CounterLine(c, UiLocalization.Text)).OfType<string>()) : "") +
            (card.Damage > 0 ? "\n\n" + UiLocalization.Text("match.inspection.marked_damage", card.Damage) : "") +
            (_view is null ? "" : AttachmentPresentation.Describe(_view, card.Id, TCGEngine.Client.Localization.UiLocalization.Text));

    public override void _Input(InputEvent @event)
    {
        if (!IsInsideTree()) return;
        if (IsQueuedForDeletion() || !IsVisibleInTree())
        {
            _pointer = null;
            CloseAltZoom(IsQueuedForDeletion() ? AltZoomCloseReason.Cancelled : AltZoomCloseReason.MatchHidden);
            return;
        }
        if (@event is InputEventMouse positionEvent)
        {
            _pointer = GetGlobalTransformWithCanvas().AffineInverse() * positionEvent.Position;
            NoteStagePointer(positionEvent);
        }
        ReleaseUnderOnTap(@event);
        if (HandleAltZoomInput(@event)) { GetViewport().SetInputAsHandled(); return; }
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: false }
            || @event is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Middle) == 0)
            _seatPanDragging = false;
        _routedEscapeEvent = 0;
        // Space belongs to the main button. A button of the match that a pointer click left holding the focus - hidden,
        // without the keyboard frame - must not take it too: Godot would press that button when the key is released,
        // after the main button had answered the press (a page turned again, a panel opened again). A button framed
        // for the keyboard keeps Space (_UnhandledInput). A replay has no main button: its viewer plays and pauses.
        if (@event is InputEventKey { Keycode: Key.Space } space && !GameplayBlocked && !_replayMode
            && GetViewport().GuiGetFocusOwner() is BaseButton clicked && IsAncestorOf(clicked) && !clicked.HasFocus(true))
        {
            if (space.Pressed && !space.Echo) Confirm();
            GetViewport().SetInputAsHandled(); return;
        }
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }
            && FocusedPlayer is not null && IsVisibleInTree() && !GameplayBlocked)
        {
            var owner = GetViewport().GuiGetFocusOwner();
            // Keep GUI-owned cancellation from falling through to our later global handler.
            _routedEscapeEvent = @event.GetInstanceId();
            if (!GetViewport().GuiIsDragging() && owner is not LineEdit and not TextEdit
                && (owner is null || IsAncestorOf(owner)))
            {
                // Godot consumes ui_cancel while dismissing a tooltip, before _UnhandledInput.
                // Cancel our local selection first, but let GUI routing dismiss the tooltip too.
                Cancel();
            }
            return;
        }
        // Use the actual event position, not the OS cursor (which diverges for emulated input).
        if (@event is InputEventMouse mouse)
        {
            _pointer = GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position;
            // Move a board-owned peek before GUI hit testing when it covers another board target.
            // Empty preview space remains interactive for reading and scrolling.
            if (mouse is InputEventMouseMotion && _boardPreview && !PreviewPinned
                && !_previewPin.GetGlobalRect().HasPoint(GetGlobalTransform() * Pointer)
                && _previewPanel.GetRect().HasPoint(Pointer)
                && (PickBoard(ignorePreview: true).HasValue || OverTabletopZone(Pointer)))
                PositionBoardPreview(Pointer);
        }
    }

    public void OnBoardInput(InputEvent @event)
    {
        if (AltZoomActive) return;
        if (HandleSeatPan(@event)) return;
        if (@event is InputEventMouseButton { Pressed: true } wheel
            && wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown
            && AdjustFocusedZoom(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1))
        {
            GetViewport().SetInputAsHandled(); return;
        }
        // A right click puts the choice away, as Esc does. The screen itself stops mouse buttons, so a right click over
        // the table never reached the unhandled-input path that cancels everywhere else.
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } && !GameplayBlocked)
        {
            Cancel(); GetViewport().SetInputAsHandled(); return;
        }
        if (@event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        if (PickBoard() is { } id)
        {
            // A click that plays or attacks closes the reading panel and keeps it closed until the pointer is over another card:
            // it would otherwise lie over half the field the player is acting on.
            if (OwnDuelTable) { _quietHover = id; if (_boardPreview && !PreviewPinned) Preview(null); }
            ChooseCard(id);
        }
        // A status question is answered on a board spot, which may be empty.
        else if (!ChooseStageChoiceSpotAtPointer() && !ChooseVCardSpotAtPointer()) DismissTableRing();
    }

    private CardInstanceId? PickBoard(bool ignorePreview = false)
    {
        if (GameplayBlocked) return null;
        var container = GetNode<SubViewportContainer>("Arena");
        var point = Pointer - container.Position;
        if (OverTabletopZone(Pointer)) return null;
        // A round button belongs to the card it was opened for, not to whatever card lies beneath it.
        if (PointerOnRing()) return null;
        if (CardShelf is { } shelf && shelf.PanelRect.HasPoint(Pointer)) return null;
        if (!ignorePreview && _previewPanel.Visible && _previewPanel.GetRect().HasPoint(Pointer)) return null;
        if (!GetNode<Control>("BoardInput").GetRect().HasPoint(Pointer)) return null;
        if (_view is not null && TableLayout.IsShared(_view))
        {
            var seats = GetNode<Control>("Seats");
            var seatCount = seats.GetChildCount();
            for (var index = 0; index < seatCount; index++)
                if (seats.GetChild(index) is Control seat && seat.Visible && seat.GetRect().HasPoint(Pointer)) return null;
        }
        // A stage reaches under the seat panels' column: only the panels themselves are not the table there.
        else if (!HasStageOverlay && !OwnDuelTable && (point.Y < 65 || point.X < 195)) return null;
        else if ((_stoneHudInset > 0 || HasStageOverlay || OwnDuelTable) && (GetNode<Control>("Player").GetRect().HasPoint(Pointer) ||
                                       GetNode<Control>("Opponent").GetRect().HasPoint(Pointer))) return null;
        Span<Vector3> corners = stackalloc Vector3[4];
        Span<Vector2> polygon = stackalloc Vector2[4];
        try
        {
            // Rebuild from the live dictionary: preserve Reverse's ordering without its per-hover array.
            foreach (var pair in _cards) _boardPickEntries.Add(pair);
            // On a stage a card may be tucked under another, and the first body found used
            // to be the Support's even where the VTuber covers it. Where bodies overlap there, a lit one (it can act, or
            // it answers the open question) wins over an unlit one, and between equals the one on top - the card the
            // player sees. Every other table keeps the first body found.
            var stage = _presentation.IsStage;
            CardInstanceId? best = null; var bestScore = (Lit: false, Height: float.NegativeInfinity);
            for (var index = _boardPickEntries.Count - 1; index >= 0; index--)
            {
                var pair = _boardPickEntries[index];
                pair.Value.CopyHitCorners(corners);
                for (var i = 0; i < corners.Length; i++)
                    polygon[i] = _camera.UnprojectPosition(pair.Value.ToGlobal(corners[i]));
                if (!Geometry2D.IsPointInPolygon(point, polygon)) continue;
                if (!stage) return pair.Key;
                var face = pair.Value.FaceSurface;
                var score = (Lit: face.Playable || face.Targetable || face.Selected, Height: pair.Value.GlobalPosition.Y);
                if (best is null || score.Lit && !bestScore.Lit || score.Lit == bestScore.Lit && score.Height > bestScore.Height + .001f)
                { best = pair.Key; bestScore = score; }
            }
            return best;
        }
        finally { _boardPickEntries.Clear(); }
    }

    private void Highlight(IEnumerable<CardInstanceId> ids) { _targets.Clear(); foreach (var id in ids) _targets.Add(id); UpdateHighlights(); }
    private void UpdateHighlights()
    {
        if (_view is null) return;
        if (_tableMode) { UpdateTableHighlights(); return; }
        var actionable = ActionSelection.ForCards(_view, _cards.Keys);
        // Decision selection is local intent over the current received options, not a card rule.
        // Keep the existing source-menu highlight while distinguishing the chosen physical copy.
        IReadOnlyList<string> selected = _blockerPileRequest is null ? _selectedOptions : _blockerPiles[_blockerPileIndex];
        var selectedDecisionCards = _view.PendingDecisions.FirstOrDefault()?.Options
            .Where(option => option.Enabled && option.Card.HasValue && selected.Contains(option.Id))
            .Select(option => option.Card!.Value).ToHashSet();
        _hand.SetDecisionSelection(selectedDecisionCards);
        var spotCards = VCardSpotOccupants(_view, _view.PendingDecisions.FirstOrDefault());
        foreach (var (id, actor) in _cards)
            actor.SetHighlight(actionable.Contains(id), _cardFilter == id || selectedDecisionCards?.Contains(id) == true || spotCards.Chosen.Contains(id),
                _targets.Contains(id) || spotCards.Offered.Contains(id));
        RefreshVCardSpotLights(_view);
        RefreshViewConnections();
    }

    public override void _Process(double delta)
    {
        if (_view is null) return;
        if (_seatScoreChanges.Advance(delta) && TableLayout.IsShared(_view)) BuildSeats(_view);
        _previewPanel.GetNode<Control>("Content/Details/TextSize").Visible = PreviewPinned;
        // Only a preview that can be pinned can be reached with the pointer; a hand card's goes when the pointer leaves the card.
        _previewPanel.GetNode<Control>("Content/Details/CompactReading").Visible = _previewPin.Visible;
        if (AltZoomActive && (GameplayBlocked || !IsVisibleInTree()))
            CloseAltZoom(GameplayBlocked ? AltZoomCloseReason.GameplayBlocked : AltZoomCloseReason.MatchHidden);
        AdvanceTableLens((float)delta);
        UpdateSharedCamera(delta);
        ClampHandPreview();
        ClampBoardPreview();
        UpdateTableOverlay();
        PositionZoneLabels();
        PositionFieldLabels();
        PositionVCardSpotStatuses();
        PointAtStage();
        PositionStoneSeats();
        // Children finish their body/pose animation before the cached caption projection runs.
        _repositionTappedCaptions.CallDeferred();
        if (_sending)
        {
            var previousAge = _sendingAge;
            _sendingAge += delta;
            if (_sendingAge > 8) Reject("match.action.no_response");
            else if (previousAge < SlowReplySeconds && _sendingAge >= SlowReplySeconds) RefreshSubmissionCaption();
        }
        TickPresence(delta);
        if (_remaining >= 0 && _clockEligible && _presence?.WaitingForReconnect != true) _remaining = Math.Max(0, _remaining - delta);
        GetNode<TurnBanner>("Rail/Content/Turn").SetClock(_remaining, _limit);
        if (AltZoomActive) return;
        // An open shelf is what the player reads now; a peek at the table behind it would lie on top of its faces. A hand card
        // carried over the table stays the card being read: the cards under it would take its place and, on a phone, keep it.
        var hover = PreviewPinned ? _hovered : _seatPanDragging || _hand.HasActiveGesture || CardShelf is { Folded: false } ? null : PickBoard();
        if (hover.HasValue && _quietHover.HasValue && hover != _quietHover) _quietHover = null;
        if (hover != _hovered)
        {
            if (_hovered is { } old && _cards.TryGetValue(old, out var previous)) previous.SetHovered(false);
            _hovered = hover;
            if (hover.HasValue && _cards.TryGetValue(hover.Value, out var current))
            {
                current.SetHovered(!_world.ReducedMotion);
                if (hover == _quietHover) { }
                else if (current.IsRevealed) Preview(current.PresentedCard);
                else if (current.OwnerReadable is { } ownCard) Preview(ownCard);
                else if (!PreviewInspection(current.CardId) && !PreviewOwnFaceDown(current.CardId)) Preview(null);
                _boardPreview = _previewPanel.Visible;
                _previewPin.Visible = _boardPreview && !TouchReading;
                HoldUnderOnTouch();
                if (_boardPreview) PositionBoardPreview(Pointer);
            }
            else if (Pointer.Y < _hand.Position.Y && !_previewPanel.GetRect().HasPoint(Pointer)) Preview(null);
        }
        // Entering the preview already clears _hovered. Leaving it must still
        // dismiss this board-owned preview without stealing hand or zone previews.
        if (!PreviewPinned && _boardPreview && !hover.HasValue && Pointer.Y < _hand.Position.Y && !_previewPanel.GetRect().HasPoint(Pointer)) Preview(null);
        if (_links.Count > 0 && _combatMotion.ActiveCount == 0) UpdateConnectionGeometry();
    }

    public void OnCardDisplaySelected(long index)
    {
        if (index is < 0 or > 1) return;
        _cardMode = (CardDisplayMode)index;
        if (!OwnDuelTable) foreach (var actor in _cards.Values) actor.SetDisplayMode(_cardMode);
        KeepWholeStageCards();
        _menu.SetCardModeSaveResult(CardDisplaySettings.Save(_cardMode));
    }

    public void OnQualitySelected(long index)
    {
        _world.SetQuality((int)index, _world.ReducedMotion);
        AdvanceTableLens(0);
        ApplyHudMotionPreference();
        UpdateEventPreferences(); RefreshConnections();
    }
    public void OnMotionToggled(bool enabled)
    {
        CardFoilSettings.Apply(_preferences.FoilEffects, enabled);
        _world.SetQuality(_world.GraphicsPreset, enabled);
        AdvanceTableLens(0);
        _hand.ReducedMotion = enabled; ApplyHudMotionPreference();
        UpdateEventPreferences(); RefreshConnections();
    }

    private void ResizeArena()
    {
        _lensDuration = 0; // Layout takes ownership of the lens, including on a profile switch.
        ClampBoardPreview();
        var container = GetNode<SubViewportContainer>("Arena");
        var input = GetNode<Control>("BoardInput");
        AlignStoneHud(input.OffsetRight);
        if (_view is not null && TableLayout.IsShared(_view)) { ResizeSharedTable(); return; }
        if (HasStageOverlay) { ResizeStageOverlay(); return; }
        if (OwnDuelTable) { ResizeOwnDuelTable(); return; }
        var overlay = HasDuelOverlay && GetNode<Control>("Rail").Visible;
        var playHeight = Math.Max(1, container.Size.Y - (overlay ? 70f : 0f));
        var aspect = Math.Max(.8f, (overlay ? input.Size.X : container.Size.X) / playHeight);
        // Keep enough horizontal table in a narrow window; ultrawide reveals margins, not larger cards.
        var halfAngle = Math.Max(Mathf.Tan(Mathf.DegToRad(_presentation.MinimumFov) / 2), 12f / (20.4f * aspect));
        _camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(halfAngle * container.Size.Y / playHeight));
        if (overlay)
        {
            // Expand the lens around the *play* rectangle. At the table centre this
            // preserves the original card scale and aim without a second 3D render.
            var unitsPerPixel = 2 * PriorityDuelEye.Length() * halfAngle / playHeight;
            _camera.Position = PriorityDuelEye + (_camera.Basis.X * (container.Size.X - input.Size.X)
                - _camera.Basis.Y * (container.Size.Y - playHeight)) * (.5f * unitsPerPixel);
        }
        else if (HasDuelOverlay) _camera.Position = PriorityDuelEye;
        ReserveBoardBesidePlaques(); // a new lens projects the rows elsewhere
    }

    internal void ExpandResultBackdrop()
    {
        GetNode<Control>("Arena").OffsetRight = 0;
        if (HasPriorityOverlay || HasStageOverlay || OwnDuelTable) ResizeArena(); // With no rail the result backdrop is centred again.
    }


    private static void Empty(Node node)
    {
        foreach (var child in node.GetChildren()) { node.RemoveChild(child); child.QueueFree(); }
    }
}
