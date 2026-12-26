// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private Node3D? _monuments;
    private readonly Node3D?[] _monumentSeats = new Node3D?[6];
    private readonly PlayerMonuments.Mark[]?[] _installedMarks = new PlayerMonuments.Mark[]?[6];

    private void ApplyMonuments(PlayerView view, IReadOnlyList<TableSeat> seats, int count)
    {
        for (int i=0; i<_monumentSeats.Length; i++) {
            var seat = _monumentSeats[i];
            if (i>=count) { seat?.Hide(); continue; }
            bool duel = count==2;
            var owner = duel ? (i==0 ? view.Viewer : view.Players.First(p=>p.Id!=view.Viewer).Id) : seats[i].Player;
            var marks = PlayerMonuments.Read(view.Players.First(p=>p.Id==owner),includeOffices:false);
            if (marks.Length==0) { seat?.Hide(); continue; }
            if (_monuments is null) { _monuments=new Node3D { Name="SeatMonuments" }; AddChild(_monuments); }
            if (seat is null) { seat=new Node3D {Name=$"Seat{i}"}; _monuments.AddChild(seat); _monumentSeats[i]=seat; }
            float yaw=duel ? (i==0 ? 0 : MathF.PI) : seats[i].Yaw;
            var pt=TableGeometry.FromSeatLocal(default,new(duel ? 2.65f : 0,duel ? 5.25f : TableGeometry.Apothem(count)-1.19f),yaw);
            seat.Position=new(pt.X,.09f,pt.Y); seat.Rotation=new(0,yaw,0); seat.Show();
            if (_installedMarks[i] is {} installed && installed.SequenceEqual(marks)) continue;
            _installedMarks[i]=marks;
            foreach (var child in seat.GetChildren()) { seat.RemoveChild(child); child.QueueFree(); }
            int shown=Math.Min(marks.Length,3), emblem=0;
            for (int j=0; j<shown; j++) {
                var mark=marks[j]; var model=EmblemMonumentArt.Build(mark.Motif);
                model.Name=mark.Motif=="city" ? "City" : $"Emblem{emblem++}";
                model.Position=new((j-(shown-1)*.5f)*1.46f,0,0); model.Scale=Vector3.One*.88f; seat.AddChild(model);
                if (mark.Count>1 || (j==shown-1 && marks.Length>shown)) {
                    var text=mark.Count>1 ? $"×{mark.Count}" : "";
                    if(j==shown-1 && marks.Length>shown) text+=(text.Length>0 ? "  " : "")+$"+{marks.Length-shown}";
                    model.AddChild(new Label3D{Name="Count",Text=text,Position=new(0,1.17f,0),Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,
                        FontSize=40,OutlineSize=8,PixelSize=.008f,Modulate=new Color("fff0c5")});
                }
            }
        }
        if (_monuments!=null) _monuments.Visible=count>=2 && _confluencePresentation;
    }
}
