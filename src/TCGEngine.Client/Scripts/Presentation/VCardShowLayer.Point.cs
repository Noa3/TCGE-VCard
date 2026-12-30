// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The show's point and finale: the weight of the blow (a short hold, a push towards it, a shake, sparks, the shock through
/// the water and the winner's stage in its colour), the point flying from the stage into the winner's badge, the call of a
/// match point, and the finale of the last point. The pictures are finished scenes (<c>Point.tscn</c>, <c>Finale.tscn</c>);
/// this part only moves them.
/// </summary>
/// <remarks>
/// Every value that tells the result starts with the blow or later: before it both sides look alike. A press ends all of it,
/// and the point is in the badge, the stage at rest and the camera where it was.
/// </remarks>
public partial class VCardShowLayer
{
    private const float HoldSeconds = .09f, FlyFrom = 1.30f, FlyTo = 1.90f, CallFrom = 2.10f, CallEnds = 3.05f;
    private const float LastFinaleFrom = 1.55f, FinaleSeconds = 2.8f, AloneFinaleSeconds = 2.3f;
    private const float StillPoint = 1.4f, StillCall = 2.0f, StillFinale = 2.2f;
    private static readonly Color ShadeColor = new(0.00784314f, 0.0235294f, 0.0588235f, 0.74f);

    /// <summary>The call of a match point without a combat to show (a point an effect gave, or reduced motion).</summary>
    private sealed record Call((bool Near, bool Far) Sides, string Near, string Far, bool Still) : Act { public bool Begun; }

    private Control? _point, _finale;
    private bool _finaleDressed, _shaking;
    private int _finaleWinner;

    public int PointsFlown { get; private set; }
    public int FinalesShown { get; private set; }
    public int CallsShown { get; private set; }

    /// <summary>The finale's big line and the match-point call as shown now, empty when none is, for checks.</summary>
    public string FinaleLine => _finale is { Visible: true } finale && finale.GetNode<Control>("Plate").Modulate.A > .01f
        ? finale.GetNode<Label>("Plate/Words/Line").Text : "";
    public string CallLine => _point is { Visible: true } point && point.GetNode<Control>("Band").Modulate.A > .01f
        ? point.GetNode<Label>("Band/Words/Who").Text : "";

    /// <summary>The flying point's place in this layer, or null while none flies, for checks.</summary>
    public Vector2? PointAt => _point is { Visible: true } point && point.GetNode<TextureRect>("Orb") is { SelfModulate.A: > .01f } orb
        ? orb.Position + orb.PivotOffset : null;

    /// <summary>The lowest level and phones get fewer sparks and paper and no trail.</summary>
    private bool Cheap => _table.Stage?.Invoke() is { Quality: 0 } || DeviceUi.IsMobile;

    private static float FinaleFrom(Fight fight) => LastFinaleFrom;

    private static float Ends(Fight fight) => fight.Still ? fight.MatchPoint != default ? StillCall : StillPoint
        : fight.Last is not null ? LastFinaleFrom + FinaleSeconds : fight.MatchPoint != default ? CallEnds : DuelEnds;

    /// <summary>Time stretches round the blow of the last point.</summary>
    private static float Rate(Act? act, float t) => act is Fight { Last: not null, Still: false } && t > MeetAt - .10f && t < MeetAt + .22f ? .4f : 1;

    private void DressPoint(Fight act)
    {
        _point ??= Picture("Point.tscn", "Band/Words/Title");
        _point.Visible = true;
        foreach (var name in new[] { "Flash", "Orb", "Strike" }) _point.GetNode<CanvasItem>(name).SelfModulate = Colors.Transparent;
        _point.GetNode<CanvasItem>("Band").Modulate = Colors.Transparent; _point.GetNode<CanvasItem>("Plus").Modulate = Colors.Transparent;
        var tone = act.Who.Winner == 0 ? new Color("ffd36b") : Side(act.Who.Winner > 0);
        _point.GetNode<GpuParticles2D>("Trail").Modulate = tone.Lightened(.25f);
        _point.GetNode<GpuParticles2D>("Sparks").AmountRatio = Cheap ? .5f : 1;
        if (act.MatchPoint != default) Words(act.MatchPoint, act.Who.NearOwner, act.Who.FarOwner);
        if (act.Still) { act.Met = true; _table.Met(act.Who); }
    }

    private void Words((bool Near, bool Far) sides, string near, string far)
    {
        var band = _point!.GetNode<PanelContainer>("Band");
        band.GetNode<Label>("Words/Title").Text = UiLocalization.Text("match.vcard.match_point");
        // Every key is written out: an edition's export keeps only the texts whose whole key stands in the code.
        band.GetNode<Label>("Words/Who").Text = sides switch
        {
            (true, true) => UiLocalization.Text("match.vcard.match_point_both"),
            (true, false) => UiLocalization.Text("match.vcard.match_point_you"),
            _ => UiLocalization.Text("match.vcard.match_point_them", far),
        };
        ((StyleBoxFlat)band.GetThemeStylebox("panel")).BorderColor = sides is (true, true) ? new Color("ffd36b") : Side(sides.Near);
        band.ResetSize();
    }

    /// <summary>The blow lands: sparks where the cards meet, a flash, the stage's answer and the camera shaken.</summary>
    private void Blow(Fight act)
    {
        if (act.Burst) return;
        act.Burst = true;
        var middle = new Vector2(Size.X / 2, Size.Y * .40f);
        var sparks = _point!.GetNode<GpuParticles2D>("Sparks"); sparks.Position = middle; sparks.Restart();
        if (!Cheap) { var glints = _point.GetNode<GpuParticles2D>("Glints"); glints.Position = middle; glints.Restart(); }
        _table.Stage?.Invoke()?.Strike(act.Who.Winner, act.Last is not null);
    }

    /// <summary>The push towards the blow and the shake of the table: the picture grows round it, the camera trembles.</summary>
    private void Push(Control picture, Vector2 middle, float t, Fight act)
    {
        var push = t < MeetAt ? Ease(Part(t, MeetAt - .12f, MeetAt)) : 1 - Ease(Part(t, MeetAt + HoldSeconds, MeetAt + .75f));
        picture.PivotOffset = middle; picture.Scale = Vector2.One * (1 + (act.Last is not null ? .09f : .06f) * push);
        picture.GetNode<ColorRect>("Shade").Color = ShadeColor with { A = ShadeColor.A * (1 - .6f * Part(t, MeetAt + .25f, MeetAt + .6f)) };
        var shake = t < MeetAt ? 0 : (act.Last is not null ? .16f : .10f) * (1 - Part(t, MeetAt, MeetAt + .38f));
        _table.Camera.HOffset = shake * Mathf.Sin(t * 83); _table.Camera.VOffset = shake * .7f * Mathf.Cos(t * 71);
        _shaking = shake > 0;
    }

    /// <summary>The flash of the blow, the point's flight into the badge with its strike, and the match-point call.</summary>
    private void PaintPoint(Fight act, float t)
    {
        var point = _point!; var middle = new Vector2(Size.X / 2, Size.Y * .40f);
        var flash = point.GetNode<TextureRect>("Flash");
        var burst = act.Burst ? 1 - Part(t, MeetAt, MeetAt + .40f) : 0;
        flash.Scale = Vector2.One * (Size.Y / 900) * (.7f + 1.4f * Part(t, MeetAt, MeetAt + .40f));
        flash.Position = middle - flash.PivotOffset; flash.SelfModulate = new Color(1, .95f, .85f, .95f * burst);

        if (!act.Still && act.Who.Winner != 0 && _table.Badge?.Invoke(act.Who.Winner > 0) is { } badge && IsInstanceValid(badge) && badge.IsVisibleInTree())
            Fly(act, badge, t);

        var band = point.GetNode<PanelContainer>("Band");
        if (act.MatchPoint == default) return;
        var come = act.Still ? 1 : Ease(Part(t, CallFrom, CallFrom + .22f)); var go = act.Still ? 0 : Part(t, CallEnds - .28f, CallEnds);
        PlaceBand(band, come, go);
        if (come > 0 && !act.Called) { act.Called = true; CallsShown++; }
    }

    private void PlaceBand(PanelContainer band, float come, float go)
    {
        band.Size = band.GetCombinedMinimumSize();
        var fit = Math.Min(1, (Size.X - 48) / band.Size.X);
        band.PivotOffset = band.Size / 2; band.Scale = Vector2.One * fit * (1.06f - .06f * come);
        band.Position = new Vector2((Size.X - band.Size.X) / 2, Size.Y * .40f - band.Size.Y / 2);
        band.Modulate = new Color(1, 1, 1, come * (1 - go));
    }

    private void Fly(Fight act, VCardSeatBadge badge, float t)
    {
        var point = _point!; var orb = point.GetNode<TextureRect>("Orb"); var trail = point.GetNode<GpuParticles2D>("Trail");
        var face = act.Who.Winner > 0 ? _nearFace! : _farFace!;
        var from = face.Position + face.PivotOffset; var to = GetGlobalTransform().AffineInverse() * badge.RingOnCanvas;
        var u = Part(t, FlyFrom, FlyTo); var eased = u * u * (3 - 2 * u);
        // The path bows towards the middle of the screen, so a badge at an edge is reached from inside the picture.
        var across = to - from; var bow = new Vector2(-across.Y, across.X).Normalized();
        if (bow.Dot(Size / 2 - (from + to) / 2) < 0) bow = -bow;
        var at = from + across * eased + bow * (across.Length() * .22f * Mathf.Sin(Mathf.Pi * u));
        at = at.Clamp(Vector2.One * 30, Size - Vector2.One * 30);
        var flying = t >= FlyFrom - .10f && u < 1;
        var size = Mathf.Clamp(Size.Y / 5.5f, 110, 220) * (1.15f - .55f * eased) * (t < FlyFrom ? Ease(Part(t, FlyFrom - .10f, FlyFrom)) : 1);
        orb.Size = Vector2.One * size; orb.PivotOffset = orb.Size / 2; orb.Position = at - orb.PivotOffset;
        orb.SelfModulate = Side(act.Who.Winner > 0).Lightened(.6f) with { A = flying ? 1 : 0 };
        // The light carries its meaning: the point, in figures, rides on it into the badge.
        var plus = point.GetNode<Label>("Plus");
        plus.Position = at - plus.PivotOffset; plus.Scale = Vector2.One * Mathf.Clamp(size / 180f, .6f, 1.2f);
        plus.Modulate = new Color(1, 1, 1, flying ? Ease(Part(t, FlyFrom - .10f, FlyFrom + .05f)) : 0);
        trail.Position = at; trail.Emitting = flying && !Cheap && t >= FlyFrom;
        if (u >= 1 && !act.Landed) { Land(act, sound: true); PointsFlown++; }
        var strike = point.GetNode<TextureRect>("Strike"); var hit = Part(t, FlyTo, FlyTo + .5f);
        strike.Position = to - strike.PivotOffset; strike.Rotation = t * .9f;
        strike.Scale = Vector2.One * (.35f + .85f * hit); strike.SelfModulate = Side(act.Who.Winner > 0).Lightened(.3f) with { A = u >= 1 ? .95f * (1 - hit) : 0 };
    }

    /// <summary>The point is in the badge: the badge strikes, and with the picture of it its sound.</summary>
    private void Land(Fight act, bool sound = false)
    {
        if (act.Landed) return;
        act.Landed = true;
        if (act.Held) _table.Badge?.Invoke(act.Who.Winner > 0)?.Strike();
        if (sound) _table.PointLanded?.Invoke(act.Who.Winner > 0);
    }

    // ------------------------------------------------------------------ the finale

    private bool Step(Ending act)
    {
        if (!act.Begun) { act.Begun = true; DressFinale(act.Who); }
        var length = act.Still ? StillFinale : AloneFinaleSeconds;
        PaintFinale(act.Who, act.Still ? 1.2f : _age, length, act.Still);
        return _age < length;
    }

    private bool Step(Call act)
    {
        if (!act.Begun)
        {
            act.Begun = true; CallsShown++;
            _point ??= Picture("Point.tscn", "Band/Words/Title"); _point.Visible = true;
            foreach (var name in new[] { "Flash", "Orb", "Strike" }) _point.GetNode<CanvasItem>(name).SelfModulate = Colors.Transparent;
            Words(act.Sides, act.Near, act.Far);
        }
        var length = act.Still ? StillCall : 1.5f;
        PlaceBand(_point!.GetNode<PanelContainer>("Band"), act.Still ? 1 : Ease(Part(_age, 0, .22f)), act.Still ? 0 : Part(_age, length - .28f, length));
        return _age < length;
    }

    /// <summary>The last point's finale, after its blow.</summary>
    private void Finale(Fight act, float t)
    {
        if (act.Last is not { } last || t < LastFinaleFrom) return;
        if (!_finaleDressed) DressFinale(last);
        PaintFinale(last, t - LastFinaleFrom, FinaleSeconds, false);
    }

    private void DressFinale(VCardFinale who)
    {
        _finaleDressed = true; FinalesShown++; _finaleWinner = who.Winner;
        _finale ??= Picture("Finale.tscn", "Plate/Words/Line");
        _finale.Visible = true;
        var (line, sub, ink) = who.Winner switch
        {
            > 0 => (UiLocalization.Text("match.vcard.finale.victory"), UiLocalization.Text("match.vcard.finale.victory_line"), new Color("ffd36b")),
            < 0 => (UiLocalization.Text("match.vcard.finale.defeat"), UiLocalization.Text("match.vcard.finale.defeat_line", who.WinnerName), new Color("dfe8f2")),
            _ => (UiLocalization.Text("match.vcard.finale.draw"), UiLocalization.Text("match.vcard.finale.draw_line"), Colors.White),
        };
        _finale.GetNode<Label>("Plate/Words/Line").Text = line; _finale.GetNode<Label>("Plate/Words/Sub").Text = sub;
        _finale.GetNode<Label>("Plate/Words/Line").AddThemeColorOverride("font_color", ink);
        var plate = _finale.GetNode<PanelContainer>("Plate");
        ((StyleBoxFlat)plate.GetThemeStylebox("panel")).BorderColor = who.Winner == 0 ? new Color("ffd36b") : Side(who.Winner > 0);
        plate.Modulate = Colors.Transparent; plate.ResetSize();
        foreach (var name in new[] { "Dark", "Rays" }) _finale.GetNode<CanvasItem>(name).SelfModulate = Colors.Transparent;
        _confettiThrown = false;
    }

    private bool _confettiThrown;

    private void PaintFinale(VCardFinale who, float u, float length, bool still)
    {
        var finale = _finale!;
        var leave = still ? 0 : Part(u, length - .30f, length);
        var dark = (still ? 1 : Ease(Part(u, 0, .45f))) * (1 - leave);
        _table.Stage?.Invoke()?.Finale(who.Winner, dark, dark);
        if (!still && !_confettiThrown && u >= .30f && who.Winner != 0) Throw(who.Winner);

        // The house goes dark round the winner's stage; a draw keeps the middle.
        var at = _table.Place(new Vector3(0, 0, who.Winner * VCardStageLayout.ActiveDepth));
        var reach = Size.Length() * 1.05f;
        var shade = finale.GetNode<TextureRect>("Dark");
        shade.Size = Vector2.One * reach * 2; shade.Position = at - shade.Size / 2; shade.SelfModulate = new Color(1, 1, 1, .92f * dark);

        var plate = finale.GetNode<PanelContainer>("Plate"); plate.Size = plate.GetCombinedMinimumSize();
        var come = still ? 1 : Ease(Part(u, .30f, .62f));
        var fit = Math.Min(1, (Size.X - 60) / plate.Size.X);
        plate.PivotOffset = plate.Size / 2; plate.Scale = Vector2.One * fit * (1.22f - .22f * come);
        plate.Position = new Vector2((Size.X - plate.Size.X) / 2, Size.Y * .42f - plate.Size.Y / 2);
        plate.Modulate = new Color(1, 1, 1, come * (1 - leave));

        // A victory shines; a defeat and a draw stand calm.
        var rays = finale.GetNode<TextureRect>("Rays");
        rays.Size = Vector2.One * Math.Max(Size.X, Size.Y) * 1.1f; rays.PivotOffset = rays.Size / 2;
        rays.Position = plate.Position + plate.PivotOffset - rays.PivotOffset; rays.Rotation = still ? 0 : u * .12f;
        rays.SelfModulate = Side(true).Lerp(new Color("ffd36b"), .55f) with { A = who.Winner > 0 ? .30f * come * (1 - leave) : 0 };
    }

    /// <summary>
    /// Paper falls in the winner's colour over the whole picture; a victory adds the two cannons at the bottom corners. A
    /// defeat sees the other side's rain, thinner, and no cannons.
    /// </summary>
    private void Throw(int winner)
    {
        _confettiThrown = true;
        var finale = _finale!; var tone = Side(winner > 0).Lightened(.25f); var share = (Cheap ? .4f : 1) * (winner < 0 ? .45f : 1);
        foreach (var name in new[] { "Rain", "Stars", "CannonLeft", "CannonRight" })
        {
            var paper = finale.GetNode<GpuParticles2D>(name);
            var cannon = name.StartsWith("Cannon", StringComparison.Ordinal);
            if (cannon && winner < 0) continue;
            paper.Position = name switch { "CannonLeft" => new Vector2(30, Size.Y + 30), "CannonRight" => new Vector2(Size.X - 30, Size.Y + 30), _ => new Vector2(Size.X / 2, -40) };
            var process = (ParticleProcessMaterial)paper.ProcessMaterial;
            if (!cannon) process.EmissionBoxExtents = new Vector3(Size.X / 2, 10, 1);
            paper.Modulate = name == "Stars" ? Colors.White : tone;
            paper.AmountRatio = share;
            paper.Restart();
        }
    }

    /// <summary>A moment of the point or the finale has ended: everything it moved stands where it was.</summary>
    private void EndPoint()
    {
        if (_shaking || _table.Camera.HOffset != 0 || _table.Camera.VOffset != 0) { _table.Camera.HOffset = 0; _table.Camera.VOffset = 0; _shaking = false; }
        if (_duel is not null) { _duel.Scale = Vector2.One; _duel.GetNode<ColorRect>("Shade").Color = ShadeColor; }
        if (_point is not null)
        {
            _point.Visible = false; _point.GetNode<GpuParticles2D>("Trail").Emitting = false;
            foreach (var name in new[] { "Sparks", "Glints" }) _point.GetNode<GpuParticles2D>(name).Emitting = false;
        }
        if (_finaleDressed) { _finaleDressed = false; _table.Stage?.Invoke()?.Finale(_finaleWinner, 0, 0); }
        if (_finale is not null)
        {
            _finale.Visible = false;
            foreach (var name in new[] { "Rain", "Stars", "CannonLeft", "CannonRight" }) _finale.GetNode<GpuParticles2D>(name).Emitting = false;
        }
    }

    private void ClosePoint() => EndPoint();
}
