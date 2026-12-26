// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Behind the entry menu's buttons: an edition's own scene of particles (<see cref="EditionLook.AmbienceScene"/>). The scene holds all the looks;
/// this class only places it, runs it, and stops it while it could not be seen or the player asked for stillness.
/// </summary>
/// <remarks>Every particle node is spread over the whole screen: a piece appears where it is born, fades in, falls, and fades out, so the sky is full from the first frame. It never takes input.</remarks>
public partial class MenuAmbience : Control
{
    private const double Tick = .5;
    private readonly List<GpuAmount> _systems = [];
    private double _wait;
    private bool _running, _background;
    private Vector2 _placedFor;

    private readonly record struct GpuAmount(GpuParticles2D Node, ParticleProcessMaterial? Material, Vector3 Extents);

    /// <summary>Whether the pieces are in the air now.</summary>
    public bool Running => _running;

    /// <summary>Graphics preset of the device: at 0 the scene shows half its pieces and no glints.</summary>
    private static int Quality
    {
        get
        {
            return VCardHoloSettings.Quality;
        }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; ProcessMode = ProcessModeEnum.Always;
        foreach (var child in GetChildren())
        {
            if (child is not GpuParticles2D node) continue;
            var material = node.ProcessMaterial as ParticleProcessMaterial;
            _systems.Add(new GpuAmount(node, material, material?.EmissionBoxExtents ?? Vector3.Zero));
        }
        VisibilityChanged += Refresh; Resized += () => Place(true);
        Place(true); Refresh();
    }

    public override void _Notification(int what)
    {
        switch ((long)what)
        {
            case NotificationApplicationPaused or NotificationApplicationFocusOut or NotificationWMWindowFocusOut: _background = true; Refresh(); break;
            case NotificationApplicationResumed or NotificationApplicationFocusIn or NotificationWMWindowFocusIn: _background = false; Refresh(); break;
        }
    }

    public override void _Process(double delta)
    {
        _wait -= delta;
        if (_wait > 0) return;
        _wait = Tick; Refresh();
    }

    private void Refresh()
    {
        if (_systems.Count == 0) return;
        var on = IsVisibleInTree() && !UiMotion.Reduced && !_background;
        var quality = Quality;
        foreach (var system in _systems)
        {
            var glint = system.Node.Name.ToString().StartsWith("Glints", StringComparison.Ordinal);
            var show = on && !(glint && quality <= 0);
            system.Node.AmountRatio = quality <= 0 ? .5f : 1f;
            // Paused, not restarted: a restart would not run the scene's preprocess again and the sky would begin empty.
            if (show && system.Node.SpeedScale == 0) { Place(true); system.Node.SpeedScale = 1; system.Node.Visible = true; }
            else if (!show && system.Node.SpeedScale > 0) { system.Node.SpeedScale = 0; system.Node.Visible = false; }
        }
        _running = on;
    }

    private void Place(bool force)
    {
        var size = Size;
        if (size.X < 8 || (!force && size == _placedFor)) return;
        _placedFor = size;
        foreach (var system in _systems)
        {
            system.Node.Position = size / 2;
            if (system.Material is not null) system.Material.EmissionBoxExtents = new Vector3(size.X / 2, size.Y / 2, 1);
        }
    }
}
