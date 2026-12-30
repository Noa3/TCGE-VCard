// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Import is local; the explicit publish action is the consent to show artwork to room members.</summary>
public partial class CardBackDialog : Control
{
    public Action<byte[]?>? Publish { get; set; }
    private byte[]? _draft;
    private ImageTexture? _texture;
    private TextureRect _preview = null!;
    private CardFace _default = null!;
    private Label _status = null!;
    private Button _share = null!;
    private Button _import = null!, _reset = null!;
    private bool _busy;

    public override void _Ready()
    {
        Name = "CardBackDialog";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(0, 0, 0, .82f), MouseFilter = MouseFilterEnum.Stop };
        AddChild(shade); shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer(); AddChild(center); center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(670, 0) };
        panel.AddThemeStyleboxOverride("panel", MatchStyle.Box(MatchStyle.Panel, MatchStyle.Gold, 24));
        center.AddChild(panel);
        var content = new VBoxContainer(); content.AddThemeConstantOverride("separation", 16); panel.AddChild(content);
        content.AddChild(MatchStyle.Label("card_back_dialog.title", 27, MatchStyle.Gold));
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 24); content.AddChild(row);
        var previewBox = new Control { CustomMinimumSize = new Vector2(160, 224) }; row.AddChild(previewBox);
        _default = new CardFace(); previewBox.AddChild(_default); _default.SetCard(null, false); _default.Scale = Vector2.One * (160f / 240f);
        _preview = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        previewBox.AddChild(_preview); _preview.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var details = new VBoxContainer { CustomMinimumSize = new Vector2(400, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        details.AddThemeConstantOverride("separation", 12); row.AddChild(details);
        AddCopy(details, "card_back_dialog.hand_visibility", 18);
        AddCopy(details, "card_back_dialog.format_spec", 15);
        AddCopy(details, "card_back_dialog.privacy_note", 14);
        var actions = new HBoxContainer(); actions.AddThemeConstantOverride("separation", 12); content.AddChild(actions);
        _import = MatchStyle.Button("card_back_dialog.import_button"); _import.Name = "Import";
        _reset = MatchStyle.Button("card_back_dialog.default_button"); _reset.Name = "Default";
        _import.Pressed += SelectPng; _reset.Pressed += () => SetDraft(null);
        actions.AddChild(_import); actions.AddChild(_reset);
        var example = MatchStyle.Button("card_back_dialog.example_button"); example.Name = "Example";
        example.Pressed += SaveExample; actions.AddChild(example);
        _status = MatchStyle.Label("", 14, MatchStyle.Muted); _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _status.CustomMinimumSize = new Vector2(0, 46); content.AddChild(_status);
        var footer = new HBoxContainer(); footer.AddThemeConstantOverride("separation", 12); content.AddChild(footer);
        _share = MatchStyle.Button("card_back_dialog.share_button", true); _share.Name = "Share";
        _share.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _share.Pressed += () =>
        {
            try { CardBackStore.Save(_draft); Publish?.Invoke(_draft?.ToArray()); }
            catch (Exception ex) { SetStatus(Localization.UiLocalization.Text("card_back_dialog.save_failed", ex.Message), true); }
        };
        var close = MatchStyle.Button("card_back_dialog.close_button"); close.Name = "Close"; close.Pressed += QueueFree; BackKey.Leaves(close, BackKey.Dialog);
        footer.AddChild(_share); footer.AddChild(close);
        try { SetDraft(CardBackStore.Load()); }
        catch (Exception ex) { SetDraft(null); SetStatus(ex.Message, true); }
        _import.GrabFocus();
    }

    private static void AddCopy(VBoxContainer parent, string text, int size)
    {
        var label = MatchStyle.Label(text, size, MatchStyle.Muted);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        parent.AddChild(label);
    }

    private void SaveExample()
    {
        var chooser = new FileDialog { FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true,
            Title = Localization.UiLocalization.Text("card_back_dialog.save_example_dialog_title"), CurrentFile = "tcgengine-card-back.png",
            Filters = new[] { "*.png;PNG-Bild;image/png" } };
        AddChild(chooser);
        chooser.FileSelected += path =>
        {
            try
            {
                using var image = GD.Load<Texture2D>("res://Assets/Cards/card-back-example.svg").GetImage();
                var error = image.SavePng(path);
                SetStatus(error == Error.Ok ? Localization.UiLocalization.Text("card_back_dialog.saved_edit_hint")
                    : Localization.UiLocalization.Text("card_back_dialog.example_save_failed", error), error != Error.Ok);
            }
            catch (Exception ex) { SetStatus(Localization.UiLocalization.Text("card_back_dialog.export_failed", ex.Message), true); }
            finally { chooser.QueueFree(); }
        };
        chooser.Canceled += chooser.QueueFree;
        chooser.PopupCentered(new Vector2I(900, 620));
    }

    private void SelectPng()
    {
        var chooser = new FileDialog { FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true,
            Title = Localization.UiLocalization.Text("card_back_dialog.choose_file_dialog_title"), Filters = new[] { "*.png;PNG-Bild;image/png" } };
        AddChild(chooser);
        chooser.FileSelected += path => { ImportPng(path); chooser.QueueFree(); };
        chooser.Canceled += chooser.QueueFree;
        chooser.PopupCentered(new Vector2I(900, 620));
    }

    public bool ImportPng(string path)
    {
        if (_busy) return false;
        try { SetDraft(CardBackStore.ImportPng(path)); return true; }
        catch (Exception ex) { SetStatus(Localization.UiLocalization.Text("card_back_dialog.import_failed", Localization.UiLocalization.Text(ex.Message)), true); return false; }
    }

    private void SetDraft(byte[]? rgb)
    {
        var next = rgb is null ? null : CardBackStore.Texture(rgb);
        _preview.Texture = next; _texture?.Dispose(); _texture = next; _draft = rgb;
        _preview.Visible = rgb is not null; _default.Visible = rgb is null;
        SetStatus("card_back_dialog.preview_not_shared_yet");
    }

    public void SetStatus(string text, bool error = false, bool busy = false)
    {
        _status.Text = text; _status.AddThemeColorOverride("font_color", error ? MatchStyle.Danger : MatchStyle.Muted);
        _busy = busy; _share.Disabled = busy; _import.Disabled = busy; _reset.Disabled = busy;
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (!input.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled(); QueueFree();
    }

    public override void _ExitTree() { _texture?.Dispose(); }
}
