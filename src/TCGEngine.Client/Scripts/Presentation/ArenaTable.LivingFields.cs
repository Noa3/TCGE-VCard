// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private readonly record struct Parcel(EnvironmentWeights Colour, float Life, int Seed, int ReadyLand, int Land, int Motifs, DistrictSignals District);
    private readonly Parcel[] _parcels = new Parcel[6];
    private readonly Vector4[] _habitatInk = new Vector4[6], _habitatClimate = new Vector4[6];
    private readonly float[] _habitatMotif = new float[6];
    private readonly Vector4[] _districtFinish = new Vector4[6];
    private readonly Vector4[] _habitatGeology = new Vector4[6];
    private readonly Vector2[] _countryAxis = new Vector2[6];
    private readonly MeshInstance3D[] _patches = new MeshInstance3D[6];
    private readonly DistrictWeather[] _weather = new DistrictWeather[6];
    // Separate from Parcel: a changed public card name can reveal a city without changing its biome.
    private readonly (TableSeat Seat, bool Forest, bool City, bool Swimmers)[] _scenery = new (TableSeat, bool, bool, bool)[6];
    private readonly SeatGrove3D?[] _groves = new SeatGrove3D?[6];
    private readonly TideWindow3D?[] _tides = new TideWindow3D?[6];
    private Node3D? _habitats;
    private StandardMaterial3D? _leafStone;
    private int _habitatSeats;

    // Anonymous swept footprints include face-down cards. Rebuild on layout, not per frame or per pixel.
    internal readonly record struct CourtPath(Vector2 From, Vector2 To, float Radius);
    private readonly List<CourtPath> _courtPaths = [];
    internal void BeginCourtLayout() => _courtPaths.Clear();
    internal void ReserveCourtPath(Vector2 from, Vector2 to, float radius) => _courtPaths.Add(new(from,to,radius));
    internal void RefreshCourtClearings() {
        foreach (var grove in _groves) if (grove?.IsVisibleInTree() == true) grove.FitClearings(_courtPaths);
    }


    private void ApplyLivingFields(PlayerView view, IReadOnlyList<TableSeat> seats, IReadOnlyDictionary<PlayerId,EnvironmentWeights> palette, IReadOnlyList<CardView> publicCards)
    {
        bool shared = seats.Count != 0;
        bool night = DistrictSignals.DisclosedNight(publicCards);
        // Only the shared match generation, never per-viewer damage cues or event sequence.
        uint generation = 2166136261u;
        if (view.CardDamage?.Epoch is { Length: 32 } epoch && Guid.TryParseExact(epoch,"N",out _))
            foreach(char c in epoch) generation=unchecked((generation^c)*16777619u);
        int count = view.Outcome is null && _confluencePresentation && view.Players.Any(p=>p.Id == view.Viewer)
            ? (shared ? seats.Count : view.Players.Count == 2 ? 2 : 0) : 0;
        bool changed = _habitatSeats != count;
        _habitatSeats = count;
        if (count > 0 && _habitats is null)
        {
            _habitats = new Node3D { Name="LivingLandmarks" }; AddChild(_habitats);
            _leafStone = new StandardMaterial3D { VertexColorUseAsAlbedo=true, Roughness=.82f };
            for (int i=0; i<_patches.Length; i++)
            {
                _patches[i]=new MeshInstance3D { Name=$"Patch{i}", MaterialOverride=_leafStone, Visible=false };
                _habitats.AddChild(_patches[i]);
                _weather[i]=new DistrictWeather { Name="Weather" }; _patches[i].AddChild(_weather[i]);
            }
        }
        for (int i=0; i<_parcels.Length; i++)
        {
            Parcel next=default;
            _scenery[i] = default;
            if (i<count)
            {
                var id = shared ? seats[i].Player : i == 0 ? view.Viewer : view.Players.First(p=>p.Id != view.Viewer).Id;
                var player=view.Players.First(p=>p.Id==id);
                var life = player.ScoreIsPublic && !player.HasLost && LifeScores.IsLife(view.Score.Id) && view.Score.StartingValue>0
                    ? (float)Math.Clamp(((double)player.Score-view.Score.StartingValue) / view.Score.StartingValue, -1d, 1d) : 0f;
                var w = palette[id]; int ready=0,lands=0,motifs=0; bool forest=false;
                foreach (var card in publicCards)
                {
                    if (card.Controller != id) continue;
                    if (card.Types.Contains("Land",StringComparer.OrdinalIgnoreCase)) {
                        lands++; if (!card.IsTapped) ready++;
                    }
                    AddFigureMotif(card, ref motifs);
                }
                uint key = unchecked((generation ^ (uint)id.Value) * 16777619u);
                key ^= key >> 16; key = unchecked(key * 0x7feb352du); key ^= key >> 15;
                var district=DistrictSignals.Read(publicCards,id,w,night);
                next=new(w, life, (int)(key % 65521), Math.Min(ready,8), Math.Min(lands,8), motifs,district);
                var patch=_patches[i];
                float yaw=shared ? seats[i].Yaw : i==0 ? 0 : MathF.PI;
                _countryAxis[i]=new(MathF.Sin(yaw),MathF.Cos(yaw));
                if (shared)
                {
                    var (city, swimmers) = TideWindowSignals.Read(publicCards, id);
                    _scenery[i] = (seats[i], forest, city, swimmers);
                    // Along the stone between adjacent fields, not on a card or a council number.
                    var a=MathF.PI/count; var r=new Vector2(seats[i].X,seats[i].Z).Length();
                    var p=TableGeometry.FromSeatLocal(new(seats[i].X,seats[i].Z),new(r*MathF.Tan(a)-.38f/MathF.Cos(a),0),seats[i].Yaw);
                    patch.Position=new(p.X,.024f,p.Y); patch.Rotation=new(0,seats[i].Yaw + a - MathF.PI/2,0);
                    patch.Scale=new(1.13f,.78f,.66f);
                }
                else
                {
                    patch.Position=new(-4.8f,.045f,i==0?4.63f:-4.63f); patch.Rotation=new(0,i==0?0:MathF.PI,0); patch.Scale=Vector3.One;
                }
            }
            if (next==_parcels[i]) continue;
            changed=true; _parcels[i]=next;
            var c=next.Colour; float sum=c.Total, inv=sum>0 ? 1f/sum : 0;
            _habitatInk[i]=new Vector4(c.White,c.Blue,c.Black,c.Red)*inv;
            // Public coloured permanents set identity; untapped lands express readiness, not spendable mana.
            var style=next.District;
            int mask=(c.White>0?1:0) | (c.Blue>0?2:0) | (c.Black>0?4:0) | (c.Red>0?8:0) | (c.Green>0?16:0);
            float quartz=style.ColourlessLands==0 ? 0 : Math.Min(1f,.55f+.15f*style.ColourlessLands);
            _habitatGeology[i]=new(mask,System.Numerics.BitOperations.PopCount((uint)mask),quartz,0);
            float expression=Math.Max(sum, Math.Max(style.Mix,style.Snow));
            float power=expression<=0 ? 0 : Math.Clamp(.32f + .43f*expression + .018f*next.Land + .027f*next.ReadyLand,0,1);
            _habitatClimate[i]=new(c.Green*inv,next.Life,next.Seed/77f,power);
            _districtFinish[i]=new(style.Kind,style.Mix,style.Snow,style.Night ? 1f : 0f);
            _habitatMotif[i]=next.Motifs;
            if (_habitats is null) continue;
            var node=_patches[i]; var old=node.Mesh;
            var k=power*inv;
            Vector3? mouth=null;
            node.Mesh=style.Kind!=0 ? DistrictLandmark.Build(style.Kind,next.Seed,next.Life,power,style.Snow,style.Night)
                : sum>0 ? BiomeLandmark.Build(new(c.White*k,c.Blue*k,c.Black*k,c.Red*k,c.Green*k), next.Life, next.Seed,out mouth) : null;
            _weather[i].Vent=style.Snow==0 ? mouth : null;
            node.Visible=node.Mesh is not null || style.Snow>0; old?.Dispose();
        }
        if (changed)
        {
            _surface.SetShaderParameter("habitat_ink",_habitatInk); _surface.SetShaderParameter("habitat_climate",_habitatClimate);
            _surface.SetShaderParameter("habitat_motifs",_habitatMotif);
            _surface.SetShaderParameter("habitat_district",_districtFinish);
            _surface.SetShaderParameter("habitat_geology",_habitatGeology);
            _surround.SetShaderParameter("country_axis",_countryAxis);
            _surround.SetShaderParameter("country_ink",_habitatInk);
            _surround.SetShaderParameter("country_climate",_habitatClimate);
            _surround.SetShaderParameter("country_district",_districtFinish);
            _surround.SetShaderParameter("country_geology",_habitatGeology);
            _surround.SetShaderParameter("country_rim",count>2 ? TableGeometry.Apothem(count) : 7.4f);
        }
        ApplyMonuments(view,seats,count);
        SetLivingVisibility();
    }

    private void SetLivingVisibility()
    {
        if (_habitats is null) return;
        bool show=_confluencePresentation && (_habitatSeats>2)==_sharedPresentation && _habitatSeats>=2;
        // The stitched duel has a dedicated pile dock. Keep game-state monuments and offices,
        // but not the scenic reef, rock shelves or weather that resemble extra playable tokens.
        bool landscape = show && !TailoredDuel;
        _surround.SetShaderParameter("country_count",landscape ? _habitatSeats : 0);
        _surround.SetShaderParameter("country_detail",Quality>0 ? 1f : 0f);
        _surround.SetShaderParameter("country_motion",Quality>0 && !ReducedMotion ? 1f : 0f);
        if (_monuments!=null) _monuments.Visible=show;
        _habitats.Visible=landscape && Quality>0; _surface.SetShaderParameter("habitat_count",landscape?_habitatSeats:0);
        for(int i=0;i<_weather.Length;i++) {
            var parcel=_parcels[i];
            _weather[i].Configure(parcel.District.Slivers,parcel.District.Snow,parcel.Seed,landscape && i<_habitatSeats?Quality:0,ReducedMotion);
            var s = _scenery[i];
            int tier = show && _sharedPresentation && i < _habitatSeats ? Quality : 0;
            if (tier > 0 && s.Forest && _groves[i] is null) {
                _groves[i] = new SeatGrove3D { Name=$"Grove{i}", Visible=false }; _habitats.AddChild(_groves[i]);
            }
            if (tier > 0 && (s.City || s.Swimmers) && _tides[i] is null) {
                _tides[i] = new TideWindow3D { Name=$"Tide{i}", Visible=false }; _habitats.AddChild(_tides[i]);
            }
            _groves[i]?.Configure(s.Seat, _habitatSeats, parcel.Seed, s.Forest, tier, ReducedMotion);
            _tides[i]?.Configure(s.Seat, _habitatSeats, parcel.Seed, s.City, s.Swimmers, tier, ReducedMotion);
        }
        SetElementCoasts(landscape);
        RefreshCourtClearings();
    }

    private void ReleaseLivingFields()
    {
        foreach(var node in _patches)
            if(IsInstanceValid(node)) { var mesh=node.Mesh; node.Mesh=null; node.MaterialOverride=null; mesh?.Dispose(); }
        _leafStone?.Dispose();
    }
}
