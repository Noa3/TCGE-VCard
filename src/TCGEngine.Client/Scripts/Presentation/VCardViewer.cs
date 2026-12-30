// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>One card of the deck workshop, large and in space: turned by hand, looked at from near, with its foil and its back.</summary>
/// <remarks>
/// <para>
/// <b>The scene is <c>Scenes/Frontend/VCardViewer.tscn</c>.</b> Card, lamps, camera and backdrop stand there; this class moves the
/// card (<see cref="VCardViewerPose"/>) and puts the pictures on it. The front is the player's stored print in its detailed size
/// (<see cref="CardArtworkCache"/>), or the face the client draws while there is none.
/// </para>
/// <para>
/// <b>A card that lies still costs nothing:</b> the stage is drawn again only when the pose, a picture or the window changed.
/// </para>
/// </remarks>
public partial class VCardViewer : Control
{
    private const string ScenePath = "res://Scenes/Frontend/VCardViewer.tscn";
    // The back is a drawing, so it can be as fine as the screen: 226x322 times this.
    private const float BackScale = 5f;
    private const float KeyTurn = 1.9f, WheelStep = 1.13f, ButtonStep = 1.45f;

    private static ImageTexture? _back;

    private SubViewport _stage = null!, _print = null!;
    private TextureRect _picture = null!;
    private Camera3D _eye = null!;
    private Node3D _card = null!;
    private CardFace _face = null!;
    private ShaderMaterial _front = null!, _behind = null!;
    private Button _flip = null!, _close = null!;
    private Control _words = null!, _help = null!;
    private readonly Dictionary<int, Vector2> _fingers = new();
    private VCardViewerPose _pose = null!;
    private CardView? _shown;
    private CardImageKey _key;
    private ulong _movedAt;
    private bool _draw = true;

    /// <summary>The player closed the view.</summary>
    internal event Action? Closed;

    internal VCardViewerPose Pose => _pose;
    internal bool ShowsPrint => _face.HasCachedImage;
    internal bool ShowsDetailedPrint => _face.ShowsDetail;
    internal int Drawn { get; private set; }
    internal Vector2I StageSize => _stage.Size;

    /// <summary>The view of a card, still outside the tree; null when a file of it is missing.</summary>
    internal static VCardViewer? For(CardView card, CardImageKey key)
    {
        if (!ResourceLoader.Exists(ScenePath) || GD.Load<PackedScene>(ScenePath)?.Instantiate() is not VCardViewer viewer) return null;
        viewer._shown = card; viewer._key = key;
        return viewer;
    }

    public override void _Ready()
    {
        // Over the whole window, whatever box the opener lays its children out in.
        TopLevel = true; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // That also takes it out of its parents' drawing order: a workshop that stands above the app would cover it.
        ZIndex = Math.Min(LayerOf(GetParent()) + 1, (int)RenderingServer.CanvasItemZMax);
        _stage = GetNode<SubViewport>("Stage"); _print = GetNode<SubViewport>("Print"); _picture = GetNode<TextureRect>("Picture");
        _eye = GetNode<Camera3D>("Stage/Eye"); _card = GetNode<Node3D>("Stage/Card"); _face = GetNode<CardFace>("Print/Face");
        var mesh = GetNode<MeshInstance3D>("Stage/Card/Model/CardMesh");
        _front = (ShaderMaterial)mesh.GetSurfaceOverrideMaterial(0); _behind = (ShaderMaterial)mesh.GetSurfaceOverrideMaterial(1);
        _pose = new VCardViewerPose(_eye.Position.Z * Mathf.Tan(Mathf.DegToRad(_eye.Fov) / 2), CardFoilSettings.ReducedMotion);
        _picture.Texture = _stage.GetTexture();
        BuildControls();
        _behind.SetShaderParameter("face", Back());
        _face.SurfaceChanged += Dress;
        _face.Detailed = true;
        _face.SetCard(_shown); _face.SetCatalogueImageKey(_key);
        Dress();
        Resized += SizeStage; SizeStage();
        // Reachable by keyboard at once; the frame shows only to whoever uses one.
        _flip.GrabFocus(true);
    }

    /// <summary>The layer a node is drawn in, counted through its parents.</summary>
    private static int LayerOf(Node? node)
    {
        var layer = 0;
        for (; node is CanvasItem item; node = item.GetParent())
        {
            layer += item.ZIndex;
            if (item.TopLevel || !item.ZAsRelative) break;
        }
        return layer;
    }

    public override void _ExitTree()
    {
        _face.SurfaceChanged -= Dress;
        _front.SetShaderParameter("face", default(Variant)); _picture.Texture = null;
    }

    private static ImageTexture Back()
    {
        if (_back is not null && IsInstanceValid(_back)) return _back;
        using var image = new Image();
        var error = image.LoadSvgFromString(VCardCardBackArt.Svg(VCardBackTone.Neutral), BackScale);
        if (error != Error.Ok || image.IsEmpty()) throw new InvalidOperationException("The VCard card back could not be drawn: " + error);
        image.GenerateMipmaps();
        return _back = ImageTexture.CreateFromImage(image);
    }

    // ---------------------------------------------------------------- the front

    private void Dress()
    {
        if (!IsInstanceValid(_front) || _shown is null) return;
        var card = VCardViewerPose.CardHalfHeight * 2;
        if (_face.CachedImage is { } print)
        {
            const float inset = .045f;
            var whole = print.GetSize();
            var part = CardFace.VCardPrintRegion(print, new Rect2(0, 0, 1 - 2 * inset, card - 2 * inset));
            _front.SetShaderParameter("face", print);
            _front.SetShaderParameter("inset", inset);
            _front.SetShaderParameter("region", new Vector4(part.Position.X / whole.X, part.Position.Y / whole.Y, part.Size.X / whole.X, part.Size.Y / whole.Y));
        }
        else
        {
            // No picture is stored: the face as the client draws it, at four times its size.
            _print.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            _front.SetShaderParameter("face", _print.GetTexture());
            _front.SetShaderParameter("inset", 0f);
            _front.SetShaderParameter("region", new Vector4(0, 0, 1, 1));
        }
        // Asked for by hand and one at a time, so the foil shows at every graphics level unless the player switched it off.
        var look = VCardHoloLooks.Of(_shown, true, VCardHoloSettings.Level, Math.Max(1, VCardHoloSettings.Quality));
        _front.SetShaderParameter("look", (int)look);
        _front.SetShaderParameter("strength", VCardHoloLooks.Strength(VCardHoloSettings.Level));
        _front.SetShaderParameter("rim", new Vector3(VCardStageStyle.Navy.R, VCardStageStyle.Navy.G, VCardStageStyle.Navy.B));
        _draw = true;
    }

    // ---------------------------------------------------------------- drawing

    private void SizeStage()
    {
        // The stage has one pixel for every pixel of the display, not of the design size the menus are laid out in.
        _scale = DeviceUi.DisplayScale(this);
        var size = new Vector2I(Math.Clamp(Mathf.RoundToInt(Size.X * _scale), 64, 7680), Math.Clamp(Mathf.RoundToInt(Size.Y * _scale), 64, 4320));
        // The design size is rounded to whole units, so the product can miss the window by a pixel, and that alone would blur it.
        var window = GetWindow().Size;
        if (Math.Abs(size.X - window.X) <= 2 && Math.Abs(size.Y - window.Y) <= 2) size = window;
        if (_stage.Size != size) _stage.Size = size;
        _draw = true;
    }

    public override void _Process(double delta)
    {
        // A window may change its scale without a new size of this control.
        if (Engine.GetProcessFrames() % 30 == 0 && !Mathf.IsEqualApprox(DeviceUi.DisplayScale(this), _scale)) SizeStage();
        _pose.Still = CardFoilSettings.ReducedMotion;
        if (!_pose.Step((float)Math.Min(delta, .1)) && !_draw) return;
        _draw = false; Drawn++;
        _card.Basis = new Basis(Vector3.Right, _pose.Pitch) * new Basis(Vector3.Up, _pose.Yaw);
        var half = Mathf.Tan(Mathf.DegToRad(_fov) / 2) / _pose.Zoom;
        _eye.Fov = Mathf.RadToDeg(2 * Mathf.Atan(half));
        _eye.Position = new Vector3(_pose.PanX, _pose.PanY, _eye.Position.Z);
        _stage.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        // Seen from near the card lies under the words, and nobody could read either.
        var words = new Color(1, 1, 1, Mathf.Clamp((1.45f - _pose.Zoom) / .3f, 0, 1));
        _words.Modulate = words; _help.Modulate = words;
    }

    private float _fov = 31, _scale = 1;

    // ---------------------------------------------------------------- hand

    /// <summary>A place in this control as the pose counts it: from the middle, in halves of the height, y up.</summary>
    private Vector2 At(Vector2 point) => (point - Size / 2) * new Vector2(2, -2) / Math.Max(1, Size.Y);
    private Vector2 Way(Vector2 by) => by * new Vector2(2, -2) / Math.Max(1, Size.Y);

    private float SinceMoved()
    {
        var now = Time.GetTicksUsec(); var since = (now - _movedAt) / 1_000_000f; _movedAt = now;
        return Math.Clamp(since, .001f, .1f);
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventScreenTouch touch:
                if (touch.Pressed) { _fingers[touch.Index] = touch.Position; _pose.Grab(); _movedAt = Time.GetTicksUsec(); if (touch.DoubleTap && _fingers.Count == 1) _pose.Reset(); }
                else { _fingers.Remove(touch.Index); if (_fingers.Count == 0) _pose.LetGo(); }
                break;
            case InputEventScreenDrag drag when _fingers.ContainsKey(drag.Index):
                Slide(drag); break;
            // A touch screen sends every touch as a mouse as well.
            case InputEventMouse { Device: (int)InputEvent.DeviceIdEmulation }: break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                if (!button.Pressed) { _pose.LetGo(); break; }
                if (button.DoubleClick) { _pose.Reset(); break; }
                _pose.Grab(); _movedAt = Time.GetTicksUsec(); break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                Zoom(wheel.ButtonIndex == MouseButton.WheelUp ? WheelStep : 1 / WheelStep, At(wheel.Position)); break;
            case InputEventMouseMotion motion when (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0:
                var shift = Way(motion.Relative); _pose.Shift(shift.X, shift.Y); break;
            case InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Left) != 0:
                var turn = Way(motion.Relative); _pose.Turn(turn.X, turn.Y, SinceMoved()); break;
            case InputEventMagnifyGesture pinch: Zoom(pinch.Factor, At(pinch.Position)); break;
            default: return;
        }
        AcceptEvent();
    }

    // One finger turns the card; two hold it, so that their distance zooms and their middle moves it.
    private void Slide(InputEventScreenDrag drag)
    {
        if (_fingers.Count == 1)
        {
            var turn = Way(drag.Position - _fingers[drag.Index]); _fingers[drag.Index] = drag.Position;
            _pose.Turn(turn.X, turn.Y, SinceMoved()); return;
        }
        var other = _fingers.First(finger => finger.Key != drag.Index).Value; var before = _fingers[drag.Index];
        _fingers[drag.Index] = drag.Position;
        var apart = before.DistanceTo(other);
        var shift = Way((drag.Position - before) / 2); _pose.Shift(shift.X, shift.Y);
        if (apart > 8) Zoom(drag.Position.DistanceTo(other) / apart, At((drag.Position + other) / 2));
    }

    private void Zoom(float factor, Vector2 at) => _pose.ZoomAt(factor, at.X, at.Y);

    /// <summary>Keys work wherever the focus is; only confirming belongs to the focused button.</summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } key || !IsVisibleInTree()) return;
        if (key.IsActionPressed("ui_cancel")) { GetViewport().SetInputAsHandled(); Close(); return; }
        const float step = .055f;
        switch (key.Keycode)
        {
            case Key.Left: Nudge(-step * KeyTurn, 0); break;
            case Key.Right: Nudge(step * KeyTurn, 0); break;
            case Key.Up: Nudge(0, step * KeyTurn); break;
            case Key.Down: Nudge(0, -step * KeyTurn); break;
            case Key.Plus or Key.KpAdd or Key.Equal or Key.Pageup: Zoom(WheelStep, Vector2.Zero); break;
            case Key.Minus or Key.KpSubtract or Key.Pagedown: Zoom(1 / WheelStep, Vector2.Zero); break;
            case Key.Home or Key.Key0 or Key.Kp0: _pose.Reset(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
        void Nudge(float x, float y) { _pose.Grab(); _pose.Turn(x, y, 0); _pose.LetGo(); }
    }

    // ---------------------------------------------------------------- controls

    private void BuildControls()
    {
        _fov = _eye.Fov;
        // A finger needs more room than a pointer, and a phone is read from further away than its pixels suggest.
        var touch = DeviceUi.Touch; var height = touch ? 76 : 46; var letters = touch ? 23 : 0;
        var head = FrontendStyle.Row(16); head.MouseFilter = MouseFilterEnum.Ignore; GetNode("Head").AddChild(head);
        var words = FrontendStyle.Column(2); _words = words; words.MouseFilter = MouseFilterEnum.Ignore; words.SizeFlagsHorizontal = SizeFlags.ExpandFill; head.AddChild(words);
        var name = FrontendStyle.Heading(_shown?.Name ?? "", touch ? 36 : 28); name.Name = "ViewerName"; name.AutoTranslateMode = AutoTranslateModeEnum.Disabled; words.AddChild(name);
        var about = FrontendStyle.Text(About(), touch ? 23 : 16, FrontendStyle.Sage); about.Name = "ViewerAbout"; about.AutoTranslateMode = AutoTranslateModeEnum.Disabled; words.AddChild(about);
        _close = FrontendStyle.Action("common.close"); _close.Name = "ViewerClose"; _close.CustomMinimumSize = new Vector2(touch ? 200 : 140, height); Letters(_close);
        _close.SizeFlagsVertical = SizeFlags.ShrinkBegin; _close.Pressed += Close; BackKey.Leaves(_close, BackKey.Viewer); head.AddChild(_close);

        var foot = FrontendStyle.Row(10); foot.MouseFilter = MouseFilterEnum.Ignore; foot.SizeFlagsVertical = SizeFlags.ShrinkEnd; GetNode("Foot").AddChild(foot);
        var help = FrontendStyle.Text(touch ? "vcard_viewer.help_touch" : "vcard_viewer.help", touch ? 22 : 15, MatchStyle.Muted, true); _help = help; help.Name = "ViewerHelp";
        help.SizeFlagsHorizontal = SizeFlags.ExpandFill; help.VerticalAlignment = VerticalAlignment.Bottom; foot.AddChild(help);
        _flip = Add("vcard_viewer.flip", "ViewerFlip", 150, () => _pose.Flip(), primary: true);
        Add("−", "ViewerFurther", 52, () => Zoom(1 / ButtonStep, Vector2.Zero)).TooltipText = "vcard_viewer.further";
        Add("+", "ViewerNearer", 52, () => Zoom(ButtonStep, Vector2.Zero)).TooltipText = "vcard_viewer.nearer";
        Add("vcard_viewer.reset", "ViewerReset", 150, () => _pose.Reset());

        Button Add(string text, string node, int width, Action does, bool primary = false)
        {
            var button = FrontendStyle.Action(text, primary); button.Name = node; button.CustomMinimumSize = new Vector2(touch ? width * 1.45f : width, height); Letters(button);
            button.SizeFlagsVertical = SizeFlags.ShrinkEnd; button.Pressed += does; foot.AddChild(button);
            return button;
        }

        void Letters(Button button) { if (letters > 0) button.AddThemeFontSizeOverride("font_size", letters); }
    }

    /// <summary>The copy's version and who drew the card.</summary>
    private string About()
    {
        var version = VCardHoloLooks.Name(_shown?.Finish, key => UiLocalization.Text(key));
        var artist = VCardCatalog.Shared.Cards.FirstOrDefault(card => card.SetCode == _key.SetCode && card.CollectorNumber == _key.CollectorNumber)?.Artist;
        return string.Join("  ·  ", new[] { version, string.IsNullOrWhiteSpace(artist) ? "" : UiLocalization.Text("vcard_viewer.artist", artist) }.Where(part => part.Length > 0));
    }

    internal void Close()
    {
        if (IsQueuedForDeletion()) return;
        Closed?.Invoke(); QueueFree();
    }
}
