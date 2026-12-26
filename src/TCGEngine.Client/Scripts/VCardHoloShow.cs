// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// Five real versions with their light for the presentation film and the page: a fan beside room for a title, one card
/// close up, and the fan alone as a still.
/// </summary>
/// <remarks>
/// <c>res://Scenes/VCardHoloShow.tscn --fixed-fps 30 -- --visual-check --card-view-check --vcard-holo-show=&lt;folder&gt;</c>, in a
/// rendered window of 1920x1080 with the pictures of <see cref="Shown"/> stored. Writes <c>fan/</c>, <c>close/</c> and
/// <c>still.png</c>. Only versions the catalogue lists are shown.
/// </remarks>
public partial class VCardHoloShow : Node
{
    private static readonly (string Id, string Finish)[] Shown =
    [
        ("vcard:dc-260", "version:secret-rare"), ("vcard:aw-015", "version:ultra-rare"), ("vcard:dc-187", "version:ultra-rare"),
        ("vcard:fp-209", "version:paradox"), ("vcard:fp-242", "version:world"),
    ];
    private const float Fps = 30;
    private readonly VCardCatalog _catalogue = VCardCatalog.Load();
    private readonly List<CardFace> _faces = [];
    private TextureRect _back = null!;
    private Control _page = null!;   // laid out in 1920x1080, whatever the window's own units are
    private string _folder = "";

    public override async void _Ready()
    {
        const string prefix = "--vcard-holo-show=";
        var folder = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
        if (folder is null || DisplayServer.GetName() == "headless") { GetTree().Quit(2); return; }
        _folder = folder;
        try
        {
            UiLocalization.Initialize("en");
            new ClientPreferences { VCardHolo = VCardHoloLooks.Full, Quality = 2, Vsync = false, Fps = 0 }.ApplyDevice();
            Build();
            await Frames(120);
            if (_faces.Any(face => !face.HasCachedImage || face.HoloLight is null)) throw new InvalidOperationException("A card has no stored picture or no light.");
            await Take("fan", 100, second => Fan(second, new Vector2(1335, 545), 1.72f, 205));
            await Take("close", 100, Close);
            Fan(30, new Vector2(960, 545), 1.9f, 335); Point(new Vector2(760, 300)); await Frames(60);
            using (var still = await Picture()) still.SavePng(_folder.PathJoin("still.png"));
            GD.Print("VCARD_HOLO_SHOW: PASS"); GetTree().Quit();
        }
        catch (Exception error) { GD.PrintErr("VCARD_HOLO_SHOW: FAIL " + error); GetTree().Quit(1); }
    }

    private void Build()
    {
        _page = new Control { Size = new Vector2(1920, 1080), Scale = Vector2.One * (GetViewport().GetVisibleRect().Size.X / 1920) }; AddChild(_page);
        _back = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Assets/UI/Menu/vcard/menu-backdrop.png"), Size = _page.Size, PivotOffset = _page.Size / 2,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Modulate = new Color(.62f, .64f, .72f),
        };
        _page.AddChild(_back);
        for (var i = 0; i < Shown.Length; i++)
        {
            var card = _catalogue.Require(Shown[i].Id);
            if (VCardVersions.Find(card, Shown[i].Finish) is null) throw new InvalidOperationException($"{card.Name} has no {Shown[i].Finish}.");
            var face = new CardFace { PivotOffset = CardFace.FaceSize / 2, ZIndex = 10 - Math.Abs(i - 2), Position = new Vector2(-2000, 0) };
            _page.AddChild(face); face.SetImageSource("vcard");
            face.SetCard(new CardView(new CardInstanceId(i + 1), card.Name, card.Text ?? "", [card.Kind.ToString(), card.Element ?? ""], [], [], card.PowerLevel ?? 0, card.PowerLevel ?? 0, 0, false, null, [])
                { SetCode = card.SetCode, CollectorNumber = card.CollectorNumber ?? "", Finish = Shown[i].Finish }, true);
            _faces.Add(face);
        }
    }

    /// <summary>The cards rise one after the other and then sway a little; the light runs along them.</summary>
    private void Fan(float second, Vector2 middle, float scale, float apart)
    {
        _back.Scale = Vector2.One * (1.06f + second % 10 * .012f);
        for (var i = 0; i < _faces.Count; i++)
        {
            var side = i - 2; var x = Mathf.Clamp((second - .06f * (2 - Math.Abs(side)) - .04f * i) / .62f, 0, 1);
            var up = 1 - Mathf.Pow(1 - x, 3) * (1 - 1.9f * x);
            var sway = Mathf.Sin(second * 1.5f + i * .8f);
            _faces[i].Visible = true;
            _faces[i].Scale = Vector2.One * scale * (side == 0 ? 1.1f : 1);
            _faces[i].Rotation = Mathf.DegToRad(side * 6.2f * up + sway * .9f);
            _faces[i].Position = middle + new Vector2(side * apart * Mathf.Lerp(.3f, 1, up), side * side * 21 + (1 - up) * 900 + sway * 5) - CardFace.FaceSize / 2;
        }
    }

    /// <summary>The card in the middle fills the height and turns slowly under the light.</summary>
    private void Close(float second)
    {
        _back.Scale = Vector2.One * (1.2f + second * .02f);
        for (var i = 0; i < _faces.Count; i++) _faces[i].Visible = i == 2;
        var face = _faces[2];
        face.Scale = Vector2.One * (3.3f + second * .09f);
        face.Rotation = Mathf.DegToRad(5.5f - second * 1.6f);
        face.Position = new Vector2(1330, 640 - second * 26) - CardFace.FaceSize / 2;
    }

    private async Task Take(string name, int count, Action<float> pose)
    {
        DirAccess.MakeDirRecursiveAbsolute(_folder.PathJoin(name));
        for (var i = 0; i < count; i++)
        {
            var second = i / Fps; pose(second);
            Point(new Vector2(1330 - 640 * Mathf.Cos(second * 1.9f), 500 + 280 * Mathf.Sin(second * 1.25f)));
            await Frames(1);
            using var image = await Picture();
            image.SaveJpg(_folder.PathJoin(name).PathJoin($"{i:000000}.jpg"), .95f);
        }
    }

    private void Point(Vector2 at) => GetViewport().WarpMouse(at * _page.Scale);

    private async Task Frames(int count) { for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    private async Task<Image> Picture()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture().GetImage();
    }
}
