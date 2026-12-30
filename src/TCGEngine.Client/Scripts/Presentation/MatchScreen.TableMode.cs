// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Table mode: the player acts on the cards themselves instead of reading a list of everything possible.
/// </summary>
/// <remarks>
/// <para>
/// A card that can do something is lit. Clicking it opens round symbol buttons beside it, one per thing
/// the server currently offers from that card; an action that needs a target then lights the targets.
/// The side panel shrinks to the turn, a prompt and one main button.
/// </para>
/// <para>
/// <b>Same authority as the list.</b> Every button resolves to received offers, and a press runs the
/// code path the list row runs. The two exceptions are drafts the server validates as a whole: blocks
/// (the existing <see cref="BlockDeclarationPlan"/>) and attackers (<see cref="AttackDeclarationPlan"/>).
/// </para>
/// <para>
/// The classic list stays the component default, so a screen built on its own behaves as before; the
/// application turns table mode on for players, who can switch back in the options.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    private sealed record TableAim(PlayerView View, CardInstanceId Source, string Caption,
        IReadOnlySet<CardInstanceId> Cards, IReadOnlySet<PlayerId> Players,
        Action<CardInstanceId> ChooseCard, Action<PlayerId> ChoosePlayer);

    private bool _tableMode;
    private bool _tablePreferenceBound;
    private CardActionRing? _ring;
    private CanvasLayer? _tableLayer;
    private TableGlow? _glow;
    private HBoxContainer? _tableBar;
    private Button? _tableMenuButton, _tableHistoryButton, _tableChatButton;
    // The corner button that holds the keyboard only because its panel closed while nothing could be confirmed.
    private Button? _parkedCorner;
    private Panel? _tableChatBadge;
    private bool _tableChatOpen;
    private int _tableChatSeen = -1;
    private ulong _tableChatId;
    private CardInstanceId? _ringCard;
    private PlayerView? _ringView;
    private readonly List<(RingItem Item, Action Press)> _ringItems = new();
    private TableAim? _aim;
    private AttackDeclarationPlan? _attackPlan;
    private CardInstanceId? _listCard;
    private bool _tableRailCompact;
    // Container minimum sizes settle a frame or two after their content changed; lay out again then, not always.
    private int _tableRailDirty;
    private Control _tableArena = null!, _tableBoard = null!;
    private VBoxContainer _tableRailContent = null!;
    private static readonly NodePath FloatingChatPath = "PlayerChat";
    private static readonly IReadOnlySet<CardInstanceId> NoCards = new HashSet<CardInstanceId>();
    private static readonly IReadOnlySet<PlayerId> NoPlayers = new HashSet<PlayerId>();

    /// <summary>Whether actions are chosen on the cards (true) or from the side list (false).</summary>
    public bool TableMode
    {
        get => _tableMode;
        set
        {
            if (_tableMode == value) return;
            _tableMode = value;
            if (IsNodeReady()) ApplyTableMode();
        }
    }

    /// <summary>
    /// Lets the saved device preference decide the mode, now and whenever the player changes it.
    /// </summary>
    /// <remarks>Called by the application only; a screen created on its own keeps the classic list.</remarks>
    public void FollowInteractionPreference()
    {
        _tablePreferenceBound = true;
        TableMode = !ClientPreferences.Load().ClassicActionList;
    }

    public bool ActionRingOpen => _ring is { IsOpen: true };
    public IReadOnlyList<RingItem> ActionRingItems => _ring?.Items ?? Array.Empty<RingItem>();
    public bool AimingAtTarget => _aim is not null;
    public int PlannedAttackers => _attackPlan?.Count ?? 0;

    private void InitializeTableMode()
    {
        // Looked up once: the overlay reads them on every frame while a card is lit.
        _tableArena = GetNode<Control>("Arena"); _tableBoard = GetNode<Control>("BoardInput");
        _tableRailContent = GetNode<VBoxContainer>("Rail/Content");
        if (_tableMode) ApplyTableMode();
    }

    private void EnsureTableNodes()
    {
        if (_ring is not null) return;
        // The application moves the same chat on to the room after a match. What this screen folded away
        // it unfolds again, or the room would inherit a chat nobody can see or reach.
        ChildExitingTree += node => { if (node is PlayerChat chat) chat.Visible = true; };
        _tableRailContent.MinimumSizeChanged += () => _tableRailDirty = 2;
        Resized += () => _tableRailDirty = 2;
        _glow = new TableGlow { Name = "TableGlow" };
        AddChild(_glow); _glow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // Above the rendered table, below the hand: a lit permanent must not shine through held cards.
        MoveChild(_glow, _tableBoard.GetIndex() + 1);
        // A layer of their own: the reading preview moves itself to the front whenever it opens, and a
        // sibling in front takes the click no matter what is drawn on top. Buttons must never lose to it.
        _tableLayer = new CanvasLayer { Name = "TableLayer", Layer = 5, Visible = false };
        AddChild(_tableLayer);
        _ring = new CardActionRing();
        _tableLayer.AddChild(_ring);
        _ring.Chosen += OnRingChosen;
        _tableBar = new HBoxContainer { Name = "TableBar", Visible = false };
        _tableBar.AddThemeConstantOverride("separation", 8);
        _tableLayer.AddChild(_tableBar);
        _tableBar.AnchorLeft = _tableBar.AnchorRight = 1; _tableBar.AnchorTop = _tableBar.AnchorBottom = 0;
        _tableBar.GrowHorizontal = GrowDirection.Begin;
        _tableBar.OffsetRight = -14; _tableBar.OffsetLeft = -14; _tableBar.OffsetTop = 12; _tableBar.OffsetBottom = 12;
        _tableHistoryButton = MatchStyle.RoundIcon(UiActionGlyph.History, "match.history.open");
        _tableHistoryButton.Name = "TableHistory";
        _tableHistoryButton.Pressed += () => { if (CanUseTableBar(_tableHistoryButton)) OpenHistory(); };
        _tableMenuButton = MatchStyle.RoundIcon(UiActionGlyph.Menu, "match.menu.open");
        _tableMenuButton.Name = "TableMenu";
        _tableMenuButton.TooltipText = "match.menu.open_tooltip";
        _tableMenuButton.Pressed += () => { if (CanUseTableBar(_tableMenuButton)) OpenMenu(); }; BackKey.Leaves(_tableMenuButton);
        // A focus that left the button is no longer parked there, whoever moved it and wherever it returns from.
        foreach (var corner in new[] { _tableHistoryButton, _tableMenuButton })
            corner.FocusExited += () => { if (ReferenceEquals(_parkedCorner, corner)) _parkedCorner = null; };
        _tableChatButton = MatchStyle.RoundIcon(UiActionGlyph.Chat, "match.table.chat");
        _tableChatButton.Name = "TableChat"; _tableChatButton.Visible = false;
        _tableChatButton.Pressed += () => { if (CanUseTableBar(_tableChatButton)) ToggleTableChat(); };
        _tableChatBadge = new Panel { Name = "Unread", Visible = false, MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(31, 3), Size = new Vector2(12, 12) };
        using (var dot = new StyleBoxFlat { BgColor = MatchStyle.Mint, BorderColor = new Color(UiLook.Now.Plate),
                   BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2,
                   CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6 })
            _tableChatBadge.AddThemeStyleboxOverride("panel", dot);
        _tableChatButton.AddChild(_tableChatBadge);
        _tableBar.AddChild(_tableChatButton); _tableBar.AddChild(_tableHistoryButton); _tableBar.AddChild(_tableMenuButton);
    }

    /// <summary>The chat that floats over a duel; a shared table keeps its chat in the side column.</summary>
    private PlayerChat? FloatingChat() => GetNodeOrNull<PlayerChat>(FloatingChatPath);

    private void ToggleTableChat()
    {
        _tableChatOpen = !_tableChatOpen;
        SyncTableChat();
        if (_tableChatOpen && FloatingChat() is { } chat) chat.FocusInput();
    }

    /// <summary>
    /// Table mode folds the duel chat into a corner button: against a bot it is an empty box, and
    /// against a person a small mark says when there is something to read.
    /// </summary>
    private void SyncTableChat()
    {
        if (_tableChatButton is null) return;
        var chat = _tableMode ? FloatingChat() : null;
        if (_tableChatButton.Visible != (chat is not null)) _tableChatButton.Visible = chat is not null;
        if (chat is null) return;
        if (chat.GetInstanceId() != _tableChatId)
        {
            // History that was already there when the table opened is not news.
            _tableChatId = chat.GetInstanceId(); _tableChatSeen = chat.Revision;
        }
        if (chat.Visible != _tableChatOpen) chat.Visible = _tableChatOpen;
        if (_tableChatOpen) _tableChatSeen = chat.Revision;
        var unread = !_tableChatOpen && chat.Revision != _tableChatSeen;
        if (_tableChatBadge!.Visible != unread) _tableChatBadge.Visible = unread;
    }

    private bool CanUseTableBar(Button button) => IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree()
        && IsInstanceValid(button) && button.IsVisibleInTree() && !button.Disabled;

    /// <summary>
    /// Where the keyboard goes when the panel a corner button opened closes again. False when the corner
    /// buttons are not in use, so the caller keeps the classic behaviour.
    /// </summary>
    /// <remarks>
    /// Back to the main button: on the table Space belongs to it, and a corner button that kept the focus
    /// would answer the next Space by opening its panel again. Only when the main button cannot be used does
    /// the corner button take the focus, so that the keyboard is not left without a place. That focus is
    /// parked: <see cref="HandOverParkedFocus"/> moves it on once the main button has something to send.
    /// </remarks>
    private bool ReturnTableFocus(Button? corner)
    {
        if (!_tableMode || corner is null || !IsInstanceValid(corner) || !corner.IsVisibleInTree()) return false;
        if (CanUseInteractionButton(_primary)) { _parkedCorner = null; _primary.GrabFocus(); }
        else { corner.GrabFocus(); _parkedCorner = corner; }
        return true;
    }

    /// <summary>
    /// The classic rail's way back from the menu or the history: to the button that opened the panel, framed only when
    /// the panel was opened with the keyboard.
    /// </summary>
    /// <remarks>
    /// A keyboard user finds the keyboard where it was. After a pointer click the button gets the focus back without the
    /// frame, as the click had left it, so the next Space stays with the main button (<see cref="_Input"/>) instead of
    /// opening the panel again.
    /// </remarks>
    private static void ReturnRailFocus(Button opener, bool framed)
    {
        if (IsInstanceValid(opener) && opener.IsVisibleInTree()) opener.GrabFocus(!framed);
    }

    /// <summary>Whether the button that opens a panel was framed for the keyboard when it opened it.</summary>
    /// <remarks>A panel opened another way (F1, a shortcut) gives the keyboard back framed, as before.</remarks>
    private static bool OpenedFramed(Button opener) => !opener.HasFocus() || opener.HasFocus(true);

    /// <summary>
    /// Gives a parked keyboard focus to the main button as soon as it can be pressed.
    /// </summary>
    /// <remarks>
    /// Only a focus that <see cref="ReturnTableFocus"/> left on a corner button and that has not moved since is
    /// taken. A corner button the player tabbed to keeps the keyboard like any other control.
    /// </remarks>
    private void HandOverParkedFocus()
    {
        if (_parkedCorner is not { } corner) return;
        if (!_tableMode || !IsInsideTree() || !IsInstanceValid(corner) || GetViewport().GuiGetFocusOwner() != corner)
        {
            _parkedCorner = null;
            return;
        }
        if (!CanUseInteractionButton(_primary)) return;
        _parkedCorner = null;
        _primary.GrabFocus();
    }

    private void ApplyTableMode()
    {
        EnsureTableNodes();
        _glow!.Visible = _tableMode;
        if (!_tableMode)
        {
            _ring!.Close(); _hand.SetRaised(null);
            // The classic layout shows the chat itself; do not leave it folded away without its button.
            if (FloatingChat() is { } chat) chat.Visible = true;
            // Nothing is lit any more: let the overlay go idle instead of redrawing an empty frame forever.
            _glow.Begin(); _glow.Commit();
            // Table mode marked the hand its own way; the classic list expects what a fresh view gives it.
            if (_view is not null) _hand.RestoreViewHighlights(_view);
            // The crests are targets of the table only; the classic list aims through its rows.
            foreach (var parent in new[] { "Player", "Opponent" })
                foreach (var hud in GetNode<Control>(parent).GetChildren().OfType<DuelPlayerHud>())
                    hud.SetTargetCandidate(false, false);
        }
        ApplyTableChrome(_tableMode && (_view is null || !TableLayout.IsShared(_view)));
        GetNode<TurnBanner>("Rail/Content/Turn").Compact = _tableMode;
        _hand.GlowEnabled = _tableMode;
        _primary.CustomMinimumSize = new Vector2(0, _tableMode ? 54 : 42);
        _primary.AddThemeFontSizeOverride("font_size", _tableMode ? 19 : 17);
        _aim = null; _attackPlan = null; _listCard = null; EndStageChoice();
        _railAppearance = null;
        if (_view is not null) { ConfigurePresentation(_view); BuildActions(); }
        if (!_tableMode) RestoreClassicRail();
        LayoutTableRail();
    }

    /// <summary>
    /// Menu, history and chat as round buttons in the corner, or as the rail's own buttons.
    /// </summary>
    /// <remarks>
    /// Only a duel has a free corner: its prompt card sits at the bottom. A shared table's rail fills the
    /// edge up to the top, and buttons in the corner would lie on its turn banner.
    /// </remarks>
    private void ApplyTableChrome(bool corner)
    {
        if (_tableBar!.Visible != corner) _tableBar.Visible = corner;
        // The same two commands, in one place or the other; the rail keeps only what the current step needs.
        foreach (var name in new[] { "MatchMenuButton", "HistoryButton", "UtilityDivider" })
            if (_tableRailContent.GetNodeOrNull<Control>(name) is { } utility && utility.Visible == corner) utility.Visible = !corner;
    }

    private void RestoreClassicRail()
    {
        var rail = GetNode<PanelContainer>("Rail");
        var scroll = GetNode<ScrollContainer>("Rail/Content/Scroll");
        rail.AnchorTop = 0; rail.OffsetTop = 10; rail.OffsetBottom = -12;
        scroll.Visible = true; scroll.CustomMinimumSize = new Vector2(0, 48);
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        GetNode<Label>("Rail/Content/StackTitle").Visible = true;
        _tableRailCompact = false;
    }

    /// <summary>The prompt card grows with its content from the bottom corner instead of filling the edge.</summary>
    private void LayoutTableRail()
    {
        if (!_tableMode || _view is null) return;
        var rail = GetNode<PanelContainer>("Rail");
        ApplyTableChrome(!TableLayout.IsShared(_view));
        // A shared table shares this column with seats and chat; only a duel has the edge to itself.
        var compact = rail.Visible && !TableLayout.IsShared(_view);
        if (!compact)
        {
            if (_tableRailCompact) RestoreClassicRail();
            return;
        }
        _tableRailCompact = true;
        var content = _tableRailContent;
        var scroll = GetNode<ScrollContainer>("Rail/Content/Scroll");
        var rows = _actions.GetChildCount();
        if (scroll.Visible != rows > 0) scroll.Visible = rows > 0;
        if (scroll.SizeFlagsVertical != SizeFlags.Fill) scroll.SizeFlagsVertical = SizeFlags.Fill;
        var rest = 0f; var visible = 0;
        foreach (var child in content.GetChildren())
        {
            if (child is not Control { Visible: true } control || control == scroll) continue;
            rest += control.GetCombinedMinimumSize().Y; visible++;
        }
        if (rows > 0) visible++;
        rest += Math.Max(0, visible - 1) * content.GetThemeConstant("separation");
        var chrome = rail.GetThemeStylebox("panel").GetMinimumSize().Y;
        // Leave the corner buttons free; a long decision list scrolls inside the card instead.
        var limit = Math.Max(160, Size.Y - 24 - 60);
        var list = rows == 0 ? 0f : Mathf.Clamp(_actions.GetCombinedMinimumSize().Y, 44, Math.Max(44, limit - chrome - rest));
        var minimum = new Vector2(0, Mathf.Ceil(list));
        if (!scroll.CustomMinimumSize.IsEqualApprox(minimum)) scroll.CustomMinimumSize = minimum;
        var height = Math.Min(limit, chrome + rest + list);
        if (rail.AnchorTop != 1) rail.AnchorTop = 1;
        var top = -12 - Mathf.Ceil(height);
        if (!Mathf.IsEqualApprox(rail.OffsetTop, top)) rail.OffsetTop = top;
        if (!Mathf.IsEqualApprox(rail.OffsetBottom, -12)) rail.OffsetBottom = -12;
    }

    // ---------------------------------------------------------------- what a card offers

    private bool TableCanAct(PlayerView view) => IsInsideTree() && !IsQueuedForDeletion() && IsVisibleInTree()
        && !GameplayBlocked && !_sending && ReferenceEquals(view, _view) && !AltZoomActive;

    private bool IsCurrentOffer(PlayerView view, LegalAction offer) =>
        view.LegalActions.Any(current => ReferenceEquals(current, offer));

    /// <summary>Where a card is on screen, in this screen's coordinates; null when it has no clickable body.</summary>
    private Rect2? TableAnchor(CardInstanceId id)
    {
        if (_hand.TryGetFaceRect(id, out var held))
            return GetGlobalTransform().AffineInverse() * held;
        if (!_cards.TryGetValue(id, out var actor) || !actor.IsVisibleInTree()
            || _camera.IsPositionBehind(actor.GlobalPosition)) return null;
        var area = _tableArena;
        Span<Vector3> corners = stackalloc Vector3[4];
        actor.CopyHitCorners(corners);
        var low = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var high = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (var corner in corners)
        {
            var point = _camera.UnprojectPosition(actor.ToGlobal(corner)) + area.Position;
            low = low.Min(point); high = high.Max(point);
        }
        return new Rect2(low, high - low);
    }

    private Rect2 RingBounds() => RingSpace(new Rect2(new Vector2(8, 8),
        new Vector2(Math.Max(120, _tableBoard.GetRect().End.X - 16), Math.Max(120, Size.Y - 16))));

    /// <summary>From this screen's coordinates into the button layer's, which is the whole viewport canvas.</summary>
    private Rect2 RingSpace(Rect2 local) => GetGlobalTransform() * local;

    /// <summary>True while the pointer rests on a round button, so the card underneath is not hovered through it.</summary>
    private bool PointerOnRing() => _tableMode && _ring is { IsOpen: true } ring && ring.Covers(GetGlobalTransform() * Pointer);

    /// <summary>Cards with a body the player can click: the table and the viewer's own hand.</summary>
    private HashSet<CardInstanceId> AnchoredCards()
    {
        var anchored = _cards.Keys.ToHashSet();
        anchored.UnionWith(_hand.CardIds);
        return anchored;
    }

    private bool PriorityCombatDraft(PlayerView view) => false;

    private static string PlainCaption(string label) => label.TrimStart('▣', '◇', '⚔', '◆', '↻', '•', ' ');

    private RingItem Item(CardActionKind kind, CardInstanceId card, LegalAction? offer, string caption)
    {
        if (kind == CardActionKind.Mana && offer is not null && _view is not null
            && ActionSelection.ManaIconSymbol(offer, _view, _artworkGameId) is { } symbol)
        {
            if (!_hasManaActionAssets) { ManaSymbolAssets.Acquire(); _hasManaActionAssets = true; }
            if (ManaSymbolAssets.Get(symbol) is { } texture) return new(kind, caption, texture, false);
        }
        var glyph = kind switch
        {
            CardActionKind.Play => IsLandCard(card) ? UiActionGlyph.Play : UiActionGlyph.Cast,
            CardActionKind.Activate or CardActionKind.Mana => UiActionGlyph.Ability,
            CardActionKind.Attack => UiActionGlyph.Attack,
            CardActionKind.Damage => UiActionGlyph.Target,
            CardActionKind.Block => UiActionGlyph.Block,
            CardActionKind.StopAttack or CardActionKind.StopBlock => UiActionGlyph.Stop,
            CardActionKind.Set => UiActionGlyph.Set,
            CardActionKind.Summon => UiActionGlyph.Summon,
            CardActionKind.Move => UiActionGlyph.Move,
            _ => UiActionGlyph.More,
        };
        return new(kind, caption, UiActionGlyphs.Texture(glyph));
    }

    /// <summary>The round buttons for one card right now. Empty means the card has nothing to offer here.</summary>
    private List<(RingItem Item, Action Press)> BuildRingItems(CardInstanceId card)
    {
        var result = new List<(RingItem, Action)>();
        if (_view is not { } view || view.Outcome is not null) return result;
        if (view.PendingDecisions.Count != 0)
        {
            // Inside a payment window a card speaks only for the mana the server offers from it.
            foreach (var offer in ActionSelection.PaymentAbilities(view))
                if (((ActivateAbilityAction)offer.Action).Card == card)
                    result.Add((Item(CardActionKind.Mana, card, offer,
                        ActionSelection.FixedManaSymbols(offer, view, _artworkGameId) is { } symbols
                            ? UiLocalization.Text("match.table.ring.mana", symbols) : PlainCaption(ActionButtonLabel(offer))),
                        () => PressDirect(view, offer)));
            return result;
        }
        var draft = PriorityCombatDraft(view);
        // A hand card whose offers differ only by where it goes has one button; the places are on the stage.
        var stageChoice = StageChoiceFor(view, card);
        if (stageChoice is not null)
            result.Add((Item(CardActionKind.Play, card, stageChoice.Default, UiLocalization.Text("match.table.ring.play")), () => BeginStageChoice(view, stageChoice)));
        // CR 802.3: at a table where every creature may attack a player of its own, its single attacks are its own buttons.
        var splitSingles = draft ? SplitAttackSingles(view, card) : Array.Empty<LegalAction>();
        AddSplitAttackItems(view, card, splitSingles, result);
        LegalAction[]? handled = splitSingles.Length == 0 ? stageChoice?.Offers.ToArray()
            : (stageChoice?.Offers ?? Enumerable.Empty<LegalAction>()).Concat(splitSingles).ToArray();
        var entries = TableInteraction.Entries(view, card, AnchoredCards(), handled);
        foreach (var entry in entries)
        {
            switch (entry.Kind)
            {
                case CardActionKind.Attack when draft && AttackDeclarationPlan.IsSingle(view, entry.First):
                    var single = entry.First;
                    var plan = _attackPlan is { Count: > 0 } current && current.IsCurrent(view) ? current : null;
                    // One declaration names one defender. While a draft is open a button for anyone else
                    // could only do nothing, so it is not shown; this includes a second "stay home".
                    if (plan is not null && entry.Defender != plan.Defender) break;
                    var attacking = plan?.Contains(card) == true;
                    var defender = view.Players.FirstOrDefault(player => player.Id == entry.Defender)?.DisplayName;
                    var caption = attacking ? UiLocalization.Text("match.table.ring.stop_attack")
                        : view.Players.Count > 2 && defender is not null ? UiLocalization.Text("match.table.ring.attack_player", defender)
                        : UiLocalization.Text("match.table.ring.attack");
                    result.Add((Item(attacking ? CardActionKind.StopAttack : CardActionKind.Attack, card, single, caption),
                        () => ToggleAttack(view, single)));
                    break;
                // Blocks are drafted pair by pair below, including the ones no single offer can express.
                case CardActionKind.Block when draft:
                    break;
                case CardActionKind.List:
                    result.Add((Item(CardActionKind.List, card, null, UiLocalization.Text("match.table.ring.list")),
                        () => ShowCardList(view, card)));
                    break;
                default:
                    var captured = entry;
                    var label = RingCaption(view, card, entry, entries.Count(other => other.Kind == entry.Kind) == 1);
                    result.Add((Item(entry.Kind, card, entry.First, label), () => PressEntry(view, card, captured, label)));
                    break;
            }
        }
        if (draft && view.LegalActions.Any(offer => offer.Action is DeclareBlockersAction block && block.Player == view.Viewer))
        {
            if (PlannedBlockers().Contains(card))
                result.Add((Item(CardActionKind.StopBlock, card, null, UiLocalization.Text("match.table.ring.stop_block")),
                    () => UnplanBlocks(view, card)));
            var attackers = BlockTargetsFor(view, card);
            if (attackers.Count > 0)
                result.Add((Item(CardActionKind.Block, card, null, UiLocalization.Text("match.table.ring.block")),
                    () => BeginBlockAim(view, card)));
        }
        return result;
    }

    /// <summary>
    /// What a round button is called. The card is already evident from where the button sits, so the
    /// common cases get a short caption; anything with a choice of its own keeps the full one, and two
    /// buttons of one card never read the same.
    /// </summary>
    private string RingCaption(PlayerView view, CardInstanceId card, CardActionEntry entry, bool onlyOfItsKind)
    {
        switch (entry.Kind)
        {
            case CardActionKind.Block:
                return UiLocalization.Text("match.table.ring.block");
            case CardActionKind.Mana when entry.Offers.Count == 1
                && ActionSelection.FixedManaSymbols(entry.First, view, _artworkGameId) is { } symbols:
                return UiLocalization.Text("match.table.ring.mana", symbols);
            case CardActionKind.Play when onlyOfItsKind && entry.First.Action is PlayCardAction
                { ChosenModes.Count: 0, ChosenPayment.Count: 0, ChosenCostCards.Count: 0 }:
                return UiLocalization.Text("match.table.ring.play");
        }
        return entry.Offers.Count == 1 ? PlainCaption(ActionButtonLabel(entry.First))
            : PlainCaption(ActionSelection.LocalizedButtonLabel(entry.First));
    }

    /// <summary>Picture and wording only: a disclosed land gets the "play" glyph instead of "cast".</summary>
    private bool IsLandCard(CardInstanceId card) => _known.TryGetValue(card, out var known) && known.Types.Contains("Land");

    // ---------------------------------------------------------------- presses

    private void OnRingChosen(int index)
    {
        if (_view is not { } view || !ReferenceEquals(view, _ringView) || !TableCanAct(view)
            || index < 0 || index >= _ringItems.Count) return;
        _ringItems[index].Press();
    }

    /// <summary>A mana offer inside a payment window: the list row sends it at once, and so does the card.</summary>
    private void PressDirect(PlayerView view, LegalAction offer)
    {
        if (!TableCanAct(view) || !IsCurrentOffer(view, offer)) return;
        _cardFilter = null; _listCard = null;
        Submit(offer);
    }

    private void ShowCardList(PlayerView view, CardInstanceId card)
    {
        if (!TableCanAct(view)) return;
        _listCard = card; _cardFilter = card; _page = 0;
        BuildActions();
    }

    private void PressEntry(PlayerView view, CardInstanceId card, CardActionEntry entry, string caption)
    {
        if (!TableCanAct(view) || entry.Offers.Any(offer => !IsCurrentOffer(view, offer))) return;
        if (!entry.NeedsTarget)
        {
            var offer = entry.First;
            SelectAction(offer);
            // Same rule as the list row: nothing left to choose means the click was the decision.
            // On the duel table the attacker is the source of its own attack (the target is asked next, or there is none): the
            // symbol sends it, with no second button.
            if (ReferenceEquals(_pending, offer) && (!ActionSelection.HasTargets(offer.Action) || (OwnDuelTable && offer.Action is DeclareAttackersAction))
                && offer.Action is not AssignCombatDamageAction) Confirm();
            return;
        }
        var cards = TableInteraction.CardTargets(entry);
        var players = TableInteraction.PlayerTargets(entry);
        if (cards.Count + players.Count == 1)
        {
            // One possible target is not a choice; it still waits for the explicit confirmation.
            var only = cards.Count == 1 ? TableInteraction.ForCardTarget(entry, cards.First())
                : TableInteraction.ForPlayerTarget(entry, players.First());
            if (only is not null) { SelectAction(only); return; }
        }
        BeginAim(new TableAim(view, card, caption, cards, players,
            target => { if (TableInteraction.ForCardTarget(entry, target) is { } aimed) CompleteAim(view, aimed); },
            player => { if (TableInteraction.ForPlayerTarget(entry, player) is { } aimed) CompleteAim(view, aimed); }));
    }

    private void BeginAim(TableAim aim)
    {
        _aim = aim; _pending = null; _cardFilter = null; _listCard = null; _page = 0;
        BuildActions();
    }

    private void CompleteAim(PlayerView view, LegalAction offer)
    {
        if (!TableCanAct(view) || !IsCurrentOffer(view, offer)) return;
        _aim = null;
        SelectAction(offer);
    }

    private void ChooseAimPlayer(PlayerId player)
    {
        if (!_tableMode || _view is not { } view || !TableCanAct(view)) return;
        if (_aim is { } aim && ReferenceEquals(aim.View, view))
        {
            if (aim.Players.Contains(player)) aim.ChoosePlayer(player);
            return;
        }
        if (_pending is { } pending && ActionSelection.ForPlayerTarget(view, pending, player) is { } offered)
            SelectAction(offered);
    }

    private void ToggleAttack(PlayerView view, LegalAction single)
    {
        if (!TableCanAct(view) || !IsCurrentOffer(view, single)) return;
        if (_attackPlan?.IsCurrent(view) != true) _attackPlan = new AttackDeclarationPlan(view, perCreatureTargets: SplitAttackTable(view));
        var changed = _attackPlan.Toggle(view, single);
        // An empty draft is no draft: it must not keep the reset button or the draft captions alive.
        if (_attackPlan.Count == 0) _attackPlan = null;
        if (!changed) return;
        _cardFilter = null; _listCard = null; _pending = null; _attackBandPlan = null;
        // A received declaration with exactly these creatures may offer banding; its editor needs the offer.
        if (_attackPlan is { } plan && plan.TryBuild(view, out _, out var exact)
            && exact is { AttackBandingMembers.Count: > 0 }) _pending = exact;
        BuildActions();
    }

    private bool ConfirmAttackPlan()
    {
        if (!_tableMode || _attackPlan is not { Count: > 0 } plan) return false;
        if (_view is { } view && plan.TryBuild(view, out var declaration, out var exact))
        {
            var count = plan.Count;
            _attackPlan = null;
            if (exact is not null) { _pending = null; Submit(exact); return true; }
            _sending = true; _sendingAge = 0;
            LastSubmittedLabel = UiLocalization.Text("match.table.primary.attack", count);
            _pending = null;
            // A local transport can apply a new view or show a rejection at once.
            BuildActions(); _send?.Invoke(declaration!);
        }
        // A stale draft must not fall back to an empty declaration or a priority pass.
        return true;
    }

    private IReadOnlySet<CardInstanceId> PlannedBlockers()
    {
        if (_blockPlan is not { } plan) return NoCards;
        return plan.Options is not null
            ? plan.Assignments.Select(pair => pair.Blocker).ToHashSet()
            : plan.Choices.SelectMany(choice => ((DeclareBlockersAction)choice.Action).Assignments)
                .Select(pair => pair.Blocker).ToHashSet();
    }

    private int PlannedBlockCount => _blockPlan is not { } plan ? 0
        : plan.Options is not null ? plan.Assignments.Count : plan.AssignmentCount;

    /// <summary>The attackers this creature could still be assigned to in the current draft.</summary>
    private IReadOnlyList<CardInstanceId> BlockTargetsFor(PlayerView view, CardInstanceId blocker)
    {
        var plan = _blockPlan ?? new BlockDeclarationPlan(view);
        if (plan.Options is not null)
            return plan.AvailablePairs(view).Where(pair => pair.Blocker == blocker).Select(pair => pair.Attacker).Distinct().ToArray();
        return view.LegalActions.Where(offer => offer.Action is DeclareBlockersAction { Assignments.Count: 1 } block
                && block.Player == view.Viewer && block.Assignments[0].Blocker == blocker && plan.CanAdd(view, offer))
            .Select(offer => ((DeclareBlockersAction)offer.Action).Assignments[0].Attacker).Distinct().ToArray();
    }

    private void BeginBlockAim(PlayerView view, CardInstanceId blocker)
    {
        if (!TableCanAct(view)) return;
        var attackers = BlockTargetsFor(view, blocker).ToHashSet();
        if (attackers.Count == 0) return;
        var name = _known.TryGetValue(blocker, out var card) ? card.Name : UiLocalization.Text("match.action.unknown_source");
        BeginAim(new TableAim(view, blocker, UiLocalization.Text("match.table.aim.block", name), attackers, NoPlayers,
            attacker => PlanBlock(view, blocker, attacker), _ => { }));
    }

    private void PlanBlock(PlayerView view, CardInstanceId blocker, CardInstanceId attacker)
    {
        if (!TableCanAct(view)) return;
        var fresh = _blockPlan is null;
        var plan = _blockPlan ??= new BlockDeclarationPlan(view);
        bool added;
        if (plan.Options is not null) added = plan.TryAdd(view, new BlockAssignment(blocker, attacker));
        else
        {
            var offers = view.LegalActions.Where(offer => offer.Action is DeclareBlockersAction { Assignments.Count: 1 } block
                && block.Player == view.Viewer && block.Assignments[0].Blocker == blocker
                && block.Assignments[0].Attacker == attacker).Take(2).ToArray();
            // Two offers for the same pair differ in something a click cannot express.
            added = offers.Length == 1 && plan.TryAdd(view, offers[0]);
        }
        if (!added && fresh && plan.Options is null) _blockPlan = null;
        _aim = null; _pending = null; _cardFilter = null; _listCard = null;
        BuildActions();
    }

    private void UnplanBlocks(PlayerView view, CardInstanceId blocker)
    {
        if (!TableCanAct(view) || _blockPlan is not { } plan) return;
        if (plan.Options is not null)
            foreach (var pair in plan.Assignments.Where(pair => pair.Blocker == blocker).ToArray()) plan.TryRemove(view, pair);
        else
        {
            foreach (var choice in plan.Choices.Where(choice => ((DeclareBlockersAction)choice.Action).Assignments
                         .Any(pair => pair.Blocker == blocker)).ToArray()) plan.TryRemove(view, choice);
            if (plan.Choices.Count == 0) _blockPlan = null;
        }
        _cardFilter = null; _listCard = null; _pending = null;
        BuildActions();
    }

    /// <summary>
    /// A click on a card while table mode is on. True when it was handled here; false hands it to the
    /// existing rules for decisions, selected actions and their targets.
    /// </summary>
    private bool ChooseTableCard(CardInstanceId id)
    {
        if (_view is not { } view) return false;
        // A choice of place: a click on a named card sends its offer; a card dropped on a place does the same.
        if (ChooseStageChoiceCard(view, id)) return true;
        if (_aim is { } aim)
        {
            if (!ReferenceEquals(aim.View, view)) _aim = null;
            else
            {
                // A target comes first: a permanent can be a legal target of its own ability. Otherwise a
                // click on the source reopens its choices, and anything that is no target is ignored, so a
                // stray click cannot open another card's menu under a half-finished action.
                if (aim.Cards.Contains(id)) aim.ChooseCard(id);
                else if (id == aim.Source) { _aim = null; _cardFilter = id; _listCard = null; _page = 0; BuildActions(); }
                return true;
            }
        }
        if (view.PendingDecisions.FirstOrDefault() is { } decision)
        {
            if (decision.Options.Any(option => option.Enabled && option.Card == id)) return false;
            var mana = ActionSelection.PaymentAbilities(view)
                .Where(offer => ((ActivateAbilityAction)offer.Action).Card == id).ToArray();
            // One land with one way to pay: tapping it is the whole answer, as it is in the list.
            if (mana.Length == 1 && TableAnchor(id).HasValue) { PressDirect(view, mana[0]); return true; }
            return false;
        }
        // A selected action keeps the existing rules for changing its target or reopening its source:
        // they never let a stray click turn the pending confirmation into a priority pass.
        if (_pending is not null) return false;
        if (!TableAnchor(id).HasValue || BuildRingItems(id).Count == 0) return false;
        if (_cardFilter == id && ActionRingOpen)
        {
            // A second click on the same card stands for its only button; with several the player picks one. Where only the
            // symbol acts, the card may be tapped as often as the player likes: its button stays open and waits.
            if (!SymbolOnly && _ringItems.Count == 1 && ReferenceEquals(_ringView, view)) _ringItems[0].Press();
            return true;
        }
        _cardFilter = id; _listCard = null; _page = 0;
        BuildActions();
        return true;
    }

    /// <summary>
    /// Whether a card is used by its round symbol alone, never by a second tap on it or by dropping it on the table: at a
    /// stage of its own, and in every game on a phone, where a finger easily taps twice.
    /// </summary>
    private bool SymbolOnly =>
        VCardStageTable ||
        DeviceUi.IsMobile;

    /// <summary>What the rail says while a card's symbols are open.</summary>
    private string RingHint => _ringItems.Count != 1 ? "match.table.hint.card" : SymbolOnly ? "match.table.hint.card_symbol" : "match.table.hint.card_single";

    /// <summary>A click beside every card puts the open choices away; drafts and selections stay.</summary>
    private void DismissTableRing()
    {
        if (!_tableMode || !_cardFilter.HasValue || _pending is not null || PointerOnRing()) return;
        _cardFilter = null; _listCard = null;
        BuildActions();
    }

    private void ClearTableSelection()
    {
        _aim = null; _attackPlan = null; _listCard = null; EndStageChoice();
    }

    // ---------------------------------------------------------------- the list that remains

    private bool RingOwns(CardInstanceId card) => _tableMode && _ringItems.Count > 0 && _ringCard == card;

    /// <summary>Decides, before the rail is rebuilt, whether the clicked card shows round buttons.</summary>
    private void PrepareTableRing()
    {
        _ringItems.Clear(); _ringCard = null; _ringView = null;
        if (!_tableMode || _view is not { } view || _cardFilter is not { } card) return;
        if (_sending || GameplayBlocked || _aim is not null || StageChoiceOpen(view) || _pending is not null || _listCard == card
            || _inspectedZone is not null || !TableAnchor(card).HasValue) return;
        _ringItems.AddRange(BuildRingItems(card));
        if (_ringItems.Count == 0) return;
        _ringCard = card; _ringView = view;
    }

    /// <summary>The rows the side list still needs in table mode, or null for the classic list.</summary>
    private IReadOnlyList<LegalAction>? TableMenu()
    {
        if (!_tableMode || _view is not { } view) return null;
        if (_cardFilter is { } card)
            return RingOwns(card) ? Array.Empty<LegalAction>() : TableInteraction.OffersFor(view, card);
        // While a place is being chosen, its named places stay rows too: the keyboard's way and the fallback.
        if (StageChoiceOpen(view)) return StageChoiceRows();
        // While a target is being chosen nothing else may be started from the list.
        if (_aim is not null) return Array.Empty<LegalAction>();
        var anchored = AnchoredCards();
        // Whatever the main button already sends does not need a second row saying the same.
        var fallback = TableInteraction.DefaultOffer(view);
        return view.LegalActions.Where(offer => !ReferenceEquals(offer, fallback)
            && TableInteraction.NeedsList(offer, anchored)
            ).ToArray();
    }

    /// <summary>
    /// The one whole declaration the table keeps as a row: attacking with every creature that may attack.
    /// It is named for what it is, because here it stands alone instead of closing a list of single attacks.
    /// </summary>
    private string? TableRowLabel(LegalAction offer)
    {
        if (!_tableMode || _view is not { } view || !PriorityCombatDraft(view)
            || offer.Action is not DeclareAttackersAction { Attackers.Count: > 1, AttackBands: null, ChosenPayment.Count: 0 } all
            || all.Player != view.Viewer) return null;
        // "Everything" has to be literal: each of these creatures and no other may attack this defender alone.
        var singles = view.LegalActions.Where(other => AttackDeclarationPlan.IsSingle(view, other)
            && ((DeclareAttackersAction)other.Action).Defender == all.Defender)
            .Select(other => ((DeclareAttackersAction)other.Action).Attackers[0]).ToHashSet();
        if (singles.Count != all.Attackers.Count || !singles.SetEquals(all.Attackers)) return null;
        var defender = view.Players.FirstOrDefault(player => player.Id == all.Defender)?.DisplayName;
        return ActionSelection.Symbol(offer.Action) + "  " + (view.Players.Count > 2 && defender is not null
            ? UiLocalization.Text("match.table.row.attack_all_player", all.Attackers.Count, defender)
            : UiLocalization.Text("match.table.row.attack_all", all.Attackers.Count));
    }

    /// <summary>A decision option the player answers by clicking the card it names.</summary>
    private bool TableHidesOption(DecisionView decision, DecisionOption option) =>
        _tableMode && !decision.RequiresOrdering && option.Card is { } card
        && !DecisionLabels.IsLibraryPick(decision)
        && (_cards.ContainsKey(card) || _hand.CardIds.Contains(card))
        && decision.Options.Count(other => other.Card == card) == 1;

    /// <summary>
    /// A cost that can be paid in exactly one way leaves the generic-mana chooser nothing to choose. Table mode
    /// then shows the question and its rows only; with two or more ways the chooser stays.
    /// </summary>
    /// <remarks>Nothing is selected for the player: the one payment row and the refusal are both still theirs to pick.</remarks>
    private bool TableHidesManaChooser(DecisionView decision) => _tableMode && TableInteraction.HasSinglePayment(decision);

    /// <summary>A payment row the player reaches by clicking the land instead.</summary>
    private bool TableHidesPayment(CardInstanceId card) =>
        _tableMode && _listCard != card && (_cards.ContainsKey(card) || _hand.CardIds.Contains(card));

    // ---------------------------------------------------------------- captions, light, ring

    private void RefreshTableRail()
    {
        if (!_tableMode || _ring is null) return;
        RefreshTableCaptions();
        // The card a choice belongs to stays lifted for as long as that choice is open.
        _hand.SetRaised(_ringCard ?? _aim?.Source
            ?? OpenStageChoice?.Card
            ?? _listCard
            ?? (_pending?.Action is PlayCardAction selectedCast ? selectedCast.Card : null));
        SyncTableRing();
        if (_view is { } view)
            GetNode<Label>("Rail/Content/StackTitle").Visible = TableLayout.IsShared(view) || view.Stack.Count > 0
                || GetNode<Control>("Rail/Content/StackScroll").Visible;
        LayoutTableRail(); _tableRailDirty = 2;
    }

    private void SyncTableRing()
    {
        if (_ringCard is not { } card || _ringItems.Count == 0 || TableAnchor(card) is not { } anchor)
        { _ring!.Close(); return; }
        var same = _ring!.IsOpen && _ring.Items.Count == _ringItems.Count
            && _ring.Items.Select(item => (item.Kind, item.Caption)).SequenceEqual(_ringItems.Select(entry => (entry.Item.Kind, entry.Item.Caption)));
        if (same) { _ring.Follow(RingSpace(anchor), RingBounds()); return; }
        _ring.ReducedMotion = _world.ReducedMotion;
        _ring.Diameter = DeviceUi.SymbolSize(GetViewport(), _ring.Bold ? 80 : CardActionRing.ButtonSize);
        _ring.Open(RingSpace(anchor), RingBounds(), _ringItems.Select(entry => entry.Item).ToArray());
    }

    private void RefreshTableCaptions()
    {
        if (!_tableMode || _view is not { } view) return;
        var hasSelection = _pending is not null || _cardFilter.HasValue || _aim is not null || _attackPlan is not null
            || OpenStageChoice is not null
            || _blockPlan is not null || _selectedOptions.Count > 0 || _inspectedZone is not null || _manaAllocation is not null
            || _blockerPiles.Any(pile => pile.Count > 0);
        if (_presence?.WaitingForReconnect != true) _cancel.Visible = hasSelection;
        _primary.TooltipText = "";
        // Decisions, zone readers, reconnects and the combat editors write their own captions.
        if (view.Outcome is not null || view.PendingDecisions.Count != 0 || _inspectedZone is not null
            || _presence?.WaitingForReconnect == true || !_actionRailMenuActive
            || _attackBandPlan is { GroupCount: > 0 } || _bandingDamage is not null || _jointDamage is not null) return;
        var hint = GetNode<Label>("Rail/Content/Hint");
        if (RefreshStageChoiceCaptions(view, hint)) return;
        if (_aim is { } aim)
        {
            hint.Text = UiLocalization.Text("match.table.hint.aim", aim.Caption);
            _primary.Text = UiLocalization.Text("match.table.primary.target"); _primary.Disabled = true;
            return;
        }
        if (_blockPlan is { } blocks && (blocks.Options is not null || PlannedBlockCount > 0))
        {
            // The required-block score keeps its own wording; a plain draft gets the short one.
            if (blocks.Options is null) hint.Text = UiLocalization.Text("match.table.hint.block_count", PlannedBlockCount);
            _primary.Text = UiLocalization.Text("match.table.primary.block", PlannedBlockCount);
            return;
        }
        if (_attackPlan is { Count: > 0 } attack)
        {
            var defender = view.Players.FirstOrDefault(player => player.Id == attack.Defender)?.DisplayName ?? "";
            if (!SplitAttackHint(attack, hint)) hint.Text = UiLocalization.Text("match.table.hint.attack_count", attack.Count, defender);
            if (_attackBandPlan is null) _primary.Text = UiLocalization.Text("match.table.primary.attack", attack.Count);
            _primary.Disabled = _sending || !attack.TryBuild(view, out _, out _);
            return;
        }
        if (_pending is not null) return;
        var fallback = TableInteraction.DefaultOffer(view);
        if (RefreshVCardResponseCaptions(view, hint, fallback)) return;
        var attackStep = view.LegalActions.Any(offer => offer.Action is DeclareAttackersAction declare && declare.Player == view.Viewer);
        var blockStep = view.LegalActions.Any(offer => offer.Action is DeclareBlockersAction declare && declare.Player == view.Viewer);
        var damageStep = view.LegalActions.Any(offer => offer.Action is AssignCombatDamageAction or AssignCombatDamageBatchAction
            && offer.Action.Player == view.Viewer);
        _primary.Text = fallback?.Action switch
        {
            // VCard's Main Phase is ended by this button; the caption says so (the lesson tells a beginner to press it).
            PassPriorityAction when _artworkGameId == "vcard" && fallback.Label == "End the Main Phase"
                => UiLocalization.Text("match.vcard.end_main_primary"),
            PassPriorityAction => UiLocalization.Text("match.table.primary.pass"),
            DeclareAttackersAction => UiLocalization.Text("match.table.primary.no_attack"),
            DeclareBlockersAction => UiLocalization.Text("match.table.primary.no_block"),
            AssignCombatDamageAction => UiLocalization.Text("match.table.primary.damage"),
            _ => UiLocalization.Text(view.LegalActions.Any(offer => offer.Action is not ConcedeAction)
                ? "match.action.choose" : "match.table.primary.wait"),
        };
        // The short caption is a convenience; the tooltip names the exact offer the button sends.
        if (fallback is not null) _primary.TooltipText = PlainCaption(ActionButtonLabel(fallback));
        _primary.Disabled = _sending || fallback is null;
        if (!_actionRailHintActive) return;
        if (_cardFilter is { } source && RingOwns(source))
        {
            // With a single button the card itself is the shortcut: say so where the player is looking.
            hint.Text = UiLocalization.Text(RingHint,
                _known.TryGetValue(source, out var card) ? card.Name : UiLocalization.Text("match.action.unknown_source"));
            return;
        }
        if (_cardFilter.HasValue) return; // The card's list keeps its own "n actions" caption.
        if (fallback?.Action is AssignCombatDamageAction)
        {
            // The one assignment the button sends is spelled out, so the short caption hides nothing.
            hint.Text = PlainCaption(ActionButtonLabel(fallback));
            return;
        }
        var lit = TableInteraction.Actionable(view, AnchoredCards()).Count > 0;
        hint.Text = UiLocalization.Text(
            damageStep ? "match.table.hint.damage"
            : attackStep && lit ? AttackHintKey()
            : blockStep && lit ? "match.table.hint.block"
            : lit ? "match.table.hint.idle"
            : fallback is not null ? "match.table.hint.pass"
            : view.LegalActions.Any(offer => offer.Action is not ConcedeAction) ? "match.table.hint.list"
            : "match.table.hint.waiting");
    }

    /// <summary>The hint over lit attackers, in the words of the game at this table.</summary>
    private string AttackHintKey()
    {
        var key = "match.table.hint.attack";
        return key;
    }

    /// <summary>
    /// The lines of a declaration the player is still putting together: who attacks whom, who blocks whom.
    /// </summary>
    /// <remarks>
    /// A draft is usually no received offer, so the ordinary "selected offer" lines cannot show it. Without
    /// these, two blockers on two attackers would give no hint of the pairing before it is sent.
    /// </remarks>
    private IReadOnlyList<TableLink> TableDraftLinks(PlayerView view)
    {
        if (!_tableMode) return Array.Empty<TableLink>();
        if (_attackPlan is { Count: > 0 } attack && attack.TryBuild(view, out var declaration, out _))
            return TableInteraction.DraftLinks(view, declaration!);
        if (_blockPlan is { } blocks && PlannedBlockCount > 0)
        {
            var pairs = blocks.Options is not null ? blocks.Assignments.ToArray()
                : blocks.Choices.SelectMany(choice => ((DeclareBlockersAction)choice.Action).Assignments).ToArray();
            return TableInteraction.DraftLinks(view, new DeclareBlockersAction { Player = view.Viewer, Assignments = pairs });
        }
        return Array.Empty<TableLink>();
    }

    private void UpdateTableHighlights()
    {
        var view = _view!;
        var decision = view.PendingDecisions.FirstOrDefault();
        // Not "blocked": a menu, the history or a lost connection hide the light while they last (the overlay
        // and the hand check that when they draw), and it has to be there again the moment they are gone.
        var busy = _sending || view.Outcome is not null;
        var anchored = AnchoredCards();
        // While a question, a target or an unconfirmed choice is open only its own cards are lit: a card
        // that would not open its buttons right now must not promise that it does.
        var actionable = busy || _aim is not null || _pending is not null || StageChoiceOpen(view) ? NoCards
            : decision is not null ? ActionSelection.PaymentAbilities(view).Select(offer => ((ActivateAbilityAction)offer.Action).Card).ToHashSet()
            : TableInteraction.Actionable(view, anchored);
        IReadOnlyList<string> chosen = _blockerPileRequest is null ? _selectedOptions : _blockerPiles[_blockerPileIndex];
        var selected = decision?.Options.Where(option => option.Enabled && option.Card.HasValue && chosen.Contains(option.Id))
            .Select(option => option.Card!.Value).ToHashSet() ?? new HashSet<CardInstanceId>();
        var targets = new HashSet<CardInstanceId>();
        if (!busy)
        {
            // The decision editors already narrowed which cards answer the open question.
            if (decision is not null) { targets.UnionWith(_targets); targets.ExceptWith(actionable); }
            // A card in a spot a status question names answers with that spot.
            if (decision is not null && VCardSpotOccupants(view, decision) is var spotCards)
            { targets.UnionWith(spotCards.Offered); selected.UnionWith(spotCards.Chosen); }
            if (_cardFilter is { } filter && (RingOwns(filter) || _listCard == filter)) selected.Add(filter);
            if (_aim is { } aim)
            {
                // A source that may be aimed at itself has to read as a target: light means "click me".
                if (!aim.Cards.Contains(aim.Source)) selected.Add(aim.Source);
                targets.UnionWith(aim.Cards);
            }
            if (_pending is { } pending)
            {
                foreach (var source in TableInteraction.Sources(pending.Action)) selected.Add(source);
                foreach (var target in ActionSelection.Targets(pending.Action)) selected.Add(target);
            }
            else if (_previewAction is { } preview)
                targets.UnionWith(ActionSelection.Targets(preview.Action));
            if (_attackPlan is { } attack && attack.IsCurrent(view)) selected.UnionWith(attack.Attackers);
            AddStageChoiceHighlights(view, selected, targets);
            if (_blockPlan is { } blocks && PlannedBlockCount > 0)
            {
                var pairs = blocks.Options is not null ? blocks.Assignments
                    : blocks.Choices.SelectMany(choice => ((DeclareBlockersAction)choice.Action).Assignments);
                // The attacker is the far end of a drawn line. It is not lit: light means "click me".
                foreach (var pair in pairs) selected.Add(pair.Blocker);
            }
        }
        _hand.SetTableHighlights(actionable, selected, targets);
        foreach (var (id, actor) in _cards)
            actor.SetHighlight(actionable.Contains(id), selected.Contains(id), targets.Contains(id));
        RefreshVCardSpotLights(view);
        RefreshTablePlayerTargets(view);
        RefreshViewConnections();
    }

    private void RefreshTablePlayerTargets(PlayerView view)
    {
        foreach (var parent in new[] { "Player", "Opponent" })
            foreach (var hud in GetNode<Control>(parent).GetChildren().OfType<DuelPlayerHud>())
            {
                if (hud.Player is not { } player || _sending) { hud.SetTargetCandidate(false, false); continue; }
                var name = view.Players.FirstOrDefault(entry => entry.Id == player)?.DisplayName ?? "";
                var caption = UiLocalization.Text("match.table.target.player", name);
                if (_aim is { } aim && ReferenceEquals(aim.View, view))
                { hud.SetTargetCandidate(aim.Players.Contains(player), false, caption); continue; }
                var selected = _pending?.Action switch
                {
                    PlayCardAction { PlayerTargets.Count: 1 } play => play.PlayerTargets[0] == player,
                    ActivateAbilityAction { PlayerTargets.Count: 1 } ability => ability.PlayerTargets[0] == player,
                    _ => false,
                };
                var candidate = _pending is not null && view.PendingDecisions.Count == 0
                    && ActionSelection.ForPlayerTarget(view, _pending, player) is not null;
                hud.SetTargetCandidate(candidate || selected, selected, caption);
            }
    }

    /// <summary>Follows cards that move: the light and the open buttons stay on the body they belong to.</summary>
    private void UpdateTableOverlay()
    {
        if (_tableLayer is { } layer)
        {
            // A canvas layer does not inherit its parent's visibility; a hidden match must not leave buttons behind.
            var shown = _tableMode && IsVisibleInTree();
            if (layer.Visible != shown) layer.Visible = shown;
        }
        if (!_tableMode || _glow is null) return;
        _glow.ReducedMotion = _world.ReducedMotion;
        var lit = _glow.Count > 0;
        _glow.Begin();
        if (!GameplayBlocked && !AltZoomActive)
        {
            var area = _tableArena;
            Span<Vector3> corners = stackalloc Vector3[4];
            Span<Vector2> quad = stackalloc Vector2[4];
            foreach (var actor in _cards.Values)
            {
                var face = actor.FaceSurface;
                var state = face.Selected ? GlowState.Selected : face.Targetable ? GlowState.Target
                    : face.Playable ? GlowState.Actionable : GlowState.None;
                if (state == GlowState.None && _hovered == actor.CardId && actor.IsRevealed) state = GlowState.Hover;
                if (state == GlowState.None || !actor.IsVisibleInTree() || _camera.IsPositionBehind(actor.GlobalPosition)) continue;
                actor.CopyHitCorners(corners);
                for (var i = 0; i < 4; i++) quad[i] = _camera.UnprojectPosition(actor.ToGlobal(corners[i])) + area.Position;
                _glow.Add(quad, state);
            }
        }
        if (lit || _glow.Count > 0) _glow.Commit();
        if (_ring is { IsOpen: true } ring && _ringCard is { } card)
        {
            if (GameplayBlocked || !IsVisibleInTree() || TableAnchor(card) is not { } anchor) ring.Close();
            else ring.Follow(RingSpace(anchor), RingBounds());
        }
        SyncTableChat();
        if (_tableRailDirty > 0) { _tableRailDirty--; LayoutTableRail(); }
    }
}
