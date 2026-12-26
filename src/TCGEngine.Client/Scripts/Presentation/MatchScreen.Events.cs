// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private DamageOverlay _damage = null!;
    public void SuppressDamage() => _damage.Suppress();
    private MatchAudio _audio = null!;
    private MatchSoundscape _soundscape=null!;
    public void SuppressAudio()
    {
        _audio.Suppress(); _soundscape.Suppress();
        _attentionAudioSuppressed = true;
        GetNode<AudioStreamPlayer>("TurnAttentionSound").Stop();
    }
    private CardArrivalVfx3D _cardEvents = null!;
    private PublicDepartureVfx3D _publicDepartures = null!;
    internal event Action<PlayerView?, PlayerView, PublicPresentationDelta>? PublicPresentationApplied;
    private readonly Dictionary<CardInstanceId, Transform3D> _publicDeparturePositions = new();
    private CombatMotion3D _combatMotion = null!;
    private bool _eventBaselinePending
    {
        get;
        set
        {
            field = value;
            // Profile switches clear live effects before the next baseline arrives.
            if (value) _tableEffects?.Clear();
        }
    }
    private void CreateCardEvents()
    {
        _cardEvents = new CardArrivalVfx3D { Name = "CardEvents" }; _world.AddChild(_cardEvents);
        _publicDepartures = new PublicDepartureVfx3D { Name = "PublicDepartures" }; _world.AddChild(_publicDepartures);
        _combatMotion = new CombatMotion3D { Name = "CombatMotion" }; _world.AddChild(_combatMotion);
        _combatMotion.PosesChanged += UpdateConnectionGeometry;
        _tableEffects = new TableEffects3D { Name = "TableEffects" };
        _world.AddChild(_tableEffects);
        PublicPresentationApplied += ApplyTableEffects;
        _lifeGains = GetNode<LifeGainVfx>("LifeGains");
        _lifeGains.Configure(LifeGainHudAnchor);
        _playerDamage = new PlayerDamageVfx { Name = "PlayerDamage", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_playerDamage); _playerDamage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _playerDamage.Configure(player => PlayerHudAnchor(player, _playerDamage));
        _audio = new MatchAudio { Name = "MatchAudio" }; AddChild(_audio);
        _audio.SetProfile(_presentation);
        _soundscape=new MatchSoundscape{Name="MatchSoundscape"};AddChild(_soundscape);_soundscape.SetProfile(_presentation);
        _damage = new DamageOverlay { Name = "Damage" }; AddChild(_damage);
        _damageArena = GetNode<Control>("Arena");
        _damageHeader = GetNode<Control>("Header");
        _damageOverview = GetNode<Control>("Overview");
        MoveChild(_damage,_damageArena.GetIndex()+1);
        _damage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _damage.Configure(ProjectDamageCorners,
            position => _camera.UnprojectPosition(position)+_damageArena.Position,
            CollectDamageObstacles, () => _damageArena.GetRect(), CanRetainDamageAnchor);
        UpdateEventPreferences();
    }
    private Vector3? CombatEndpoint(TableEndpoint endpoint)
    {
        if (endpoint.Card is { } card && _cards.TryGetValue(card, out var actor))
            return IsInstanceValid(actor) && actor.IsInsideTree() && !actor.IsQueuedForDeletion()
                && actor.IsVisibleInTree() && actor.IsRevealed && actor.PresentedCard is not null
                ? actor.VisibleFaceCenter : null;
        if (endpoint.Player is { } player)
            foreach (var seat in _seats)
                if (seat.Player == player) return _world.ToGlobal(new Vector3(seat.X, .15f, seat.Z));
        if (EndpointRect(endpoint) is not { } rect) return null;
        var point = rect.GetCenter() - GetNode<Control>("Arena").Position;
        var origin = _camera.ProjectRayOrigin(point); var direction = _camera.ProjectRayNormal(point);
        if (Mathf.Abs(direction.Y) < .0001f) return null;
        var distance = (.1f - origin.Y) / direction.Y;
        return distance > 0 ? origin + direction * distance : null;
    }

    private void UpdateEventPreferences()
    {
        UpdateEntryMotionPreferences();
        _tableEffects.SetPreferences(_world.Quality, _world.GraphicsPreset, _world.ReducedMotion);
        _cardEvents.SetPreferences(_world.Quality, _world.ReducedMotion);
        _publicDepartures.SetPreferences(_world.Quality, _world.ReducedMotion);
        _tabletopZones.SetPulsePreferences(_world.Quality, _world.ReducedMotion);
        _combatMotion.SetPreferences(_world.Quality, _world.ReducedMotion);
        _damage.SetPreferences(_world.Quality, _world.ReducedMotion);
        _lifeGains.SetPreferences(_world.Quality, _world.ReducedMotion);
        _playerDamage.SetPreferences(_world.Quality, _world.ReducedMotion);
        UpdateOutcomePreferences();
        RefreshSpiritFigures();
        GetNode<StackDisplay>("Rail/Content/StackScroll/Stack").SetReducedMotion(_world.ReducedMotion);
    }
}
