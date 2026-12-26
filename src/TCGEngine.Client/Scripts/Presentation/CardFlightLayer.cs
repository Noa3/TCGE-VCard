// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Cards on their way between two places of the match screen: from the deck to the hand, from the hand to the table,
/// from the table to a pile. Paint only - it takes no input, and the card is already where it belongs in the view.
/// </summary>
/// <remarks>
/// The end of a flight is asked for every frame, because the place moves: the hand closes up, the stack list grows,
/// the camera settles. A flight whose end disappears (the next view took the card away) simply ends.
/// </remarks>
public partial class CardFlightLayer : Control
{
    /// <summary>One card in the air.</summary>
    /// <param name="Card">Painted face; null paints the back for the whole way.</param>
    /// <param name="Seen">Where the card was painted last, when the player saw it there; else <paramref name="Origin"/> is asked at take-off.</param>
    /// <param name="Target">Where the card belongs now, in this layer's coordinates; null when it has no such place any more.</param>
    /// <param name="Landed">Runs exactly once, also when the flight is cut short.</param>
    public sealed record Flight(CardView? Card, bool FaceUpAtStart, bool FaceUpAtEnd, Rect2? Seen, Func<Rect2?> Origin, Func<Rect2?> Target,
        float Delay, float Seconds, bool Dissolve, Action? Landed);

    private sealed class Body
    {
        public CardFace Face = null!;
        public Flight? Flight;
        public float Age;
        public bool ShowsFace;
        public Rect2? Start;
        public Rect2 Last;
    }

    private readonly List<Body> _bodies = new();
    private MatchPresentationProfile _profile = MatchPresentationProfile.Default;
    public int ActiveCount => _bodies.Count(body => body.Flight is not null);
    public int TotalStarted { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        SetProcess(false);
    }

    public void SetProfile(MatchPresentationProfile profile) => _profile = profile;

    public void Launch(Flight flight)
    {
        var body = _bodies.FirstOrDefault(candidate => candidate.Flight is null);
        if (body is null)
        {
            if (_bodies.Count >= CardTravels.Limit * 2) { flight.Landed?.Invoke(); return; }
            var face = new CardFace { MouseFilter = MouseFilterEnum.Ignore, PivotOffset = CardFace.FaceSize / 2, Visible = false };
            AddChild(face); body = new Body { Face = face }; _bodies.Add(body);
        }

        body.Flight = flight; body.Age = -flight.Delay; body.Start = flight.Seen;
        body.Face.SetBackPresentation(_profile);
        Turn(body, flight.FaceUpAtStart && flight.Card is not null);
        TotalStarted++;
        body.Face.MoveToFront(); body.Face.Visible = false;
        // A card the player was just looking at must not blink; one from a pile starts when the table is laid out.
        if (flight.Seen is { } seen) { body.Last = flight.Target() ?? seen; Paint(body, 0); body.Face.Visible = true; }
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        // A hitch while a view is built must not swallow the flight that the same view started.
        var step = Math.Min((float)delta, 1 / 30f);
        foreach (var body in _bodies)
        {
            if (body.Flight is not { } flight) continue;
            body.Age += step;
            if (body.Age < 0) continue;
            if (flight.Target() is not { } target || body.Age >= flight.Seconds) { End(body); continue; }
            if ((body.Start ??= flight.Origin()) is null) { End(body); continue; }
            body.Last = target; body.Face.Visible = true;
            Paint(body, body.Age / flight.Seconds);
        }

        if (ActiveCount == 0) SetProcess(false);
    }

    private static void Turn(Body body, bool faceUp)
    {
        body.ShowsFace = faceUp;
        body.Face.SetCard(faceUp ? body.Flight!.Card : null, faceUp);
    }

    private void Paint(Body body, float progress)
    {
        var flight = body.Flight!;
        // Quick off the mark, soft landing.
        var travelled = 1 - Mathf.Pow(1 - progress, 3);
        var start = body.Start!.Value;
        var from = start.GetCenter(); var to = body.Last.GetCenter();
        var distance = from.DistanceTo(to);
        var center = from.Lerp(to, travelled) + Vector2.Up * Mathf.Sin(Mathf.Pi * travelled) * Math.Min(90, distance * .16f);
        var height = Mathf.Lerp(Math.Max(24, start.Size.Y), Math.Max(24, body.Last.Size.Y), travelled);
        var scale = height / CardFace.FaceSize.Y * (1 + .10f * Mathf.Sin(Mathf.Pi * travelled));

        var width = 1f;
        var end = flight.FaceUpAtEnd && flight.Card is not null;
        if (end != (flight.FaceUpAtStart && flight.Card is not null))
        {
            // Turned over in the middle of the way: narrow to an edge, change the side, open again.
            var turn = Mathf.Clamp((progress - .18f) / .42f, 0, 1);
            width = Math.Max(.04f, Math.Abs(Mathf.Cos(Mathf.Pi * turn)));
            if (turn >= .5f && body.ShowsFace != end) Turn(body, end);
        }

        body.Face.Scale = new Vector2(scale * width, scale);
        body.Face.Position = center - CardFace.FaceSize / 2;
        body.Face.Rotation = Mathf.Clamp((to.X - from.X) / 2400, -.22f, .22f) * Mathf.Sin(Mathf.Pi * travelled);
        body.Face.Modulate = new Color(1, 1, 1, flight.Dissolve ? 1 - Mathf.Clamp((progress - .72f) / .28f, 0, 1) : 1);
    }

    private static void End(Body body)
    {
        var flight = body.Flight; body.Flight = null; body.Face.Visible = false;
        // No face of a card stays behind in a node nobody looks at.
        body.Face.SetCard(null, false);
        flight?.Landed?.Invoke();
    }

    /// <summary>Lands everything at once: another table, a result, motion switched off.</summary>
    public void Finish()
    {
        foreach (var body in _bodies) if (body.Flight is not null) End(body);
        SetProcess(false);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !IsVisibleInTree()) Finish();
    }

    public override void _ExitTree() => Finish();
}
