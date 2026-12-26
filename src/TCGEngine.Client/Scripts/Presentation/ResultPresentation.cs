// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public enum ResultKind { Victory, Defeat, Draw, Finished }
public sealed record ResultStanding(PlayerId Id,string Name,string Score,bool IsViewer,bool IsWinner)
{
    public bool HasLost { get; init; }
    public string CaptionKey => IsViewer
        ? IsWinner?"result.standing.viewer_winner":HasLost?"result.standing.viewer_eliminated":"result.standing.viewer_participant"
        : IsWinner?"result.standing.winner":HasLost?"result.standing.eliminated":"result.standing.participant";
}

/// <summary>Presentation of supplied conclusions, never a calculation of the game outcome.</summary>
public sealed record ResultPresentation(ResultKind Kind,IReadOnlyList<ResultStanding> Standings)
{
    public string Heading => HeadingFor(Kind);
    public static string HeadingFor(ResultKind kind) => kind switch
    { ResultKind.Victory=>"result.heading.victory",ResultKind.Defeat=>"result.heading.defeat",ResultKind.Draw=>"result.heading.draw",_=>"result.heading.finished" };
    public static string? ScoreCaptionKey(string scoreId) => scoreId switch
    {
            "core.life" => "result.score.life",
        "vcard.points" => "result.score.points",
        // The other modules' own score names (their English is the module's DisplayName word for word).
        _ => null,
    };

    public static ResultPresentation Create(PlayerView view,IReadOnlyList<string>? winners,bool participant)
    {
        var announced=winners ?? Array.Empty<string>();
        var viewers=view.Players.Where(p=>p.Id==view.Viewer).ToArray();
        var hasViewer=participant && viewers.Length==1;
        // The wire conclusion names winners, but names are not unique player identifiers.
        bool UniqueWinner(string name) => announced.Count(w=>string.Equals(w,name,StringComparison.Ordinal))==1 &&
            view.Players.Count(p=>string.Equals(p.DisplayName,name,StringComparison.Ordinal))==1;
        var standings=view.Players.Select(p=>new ResultStanding(p.Id,p.DisplayName,
            p.ScoreIsPublic || (hasViewer && p.Id==view.Viewer) ? p.Score.ToString(CultureInfo.InvariantCulture) : "?",
            hasViewer && p.Id==view.Viewer,UniqueWinner(p.DisplayName)) {HasLost=p.HasLost}).ToArray();
        var kind=announced.Count==0 && view.Outcome==MatchOutcome.Draw ? ResultKind.Draw : ResultKind.Finished;
        if (announced.Count>0 && hasViewer)
        {
            var own=standings.Single(p=>p.IsViewer);
            if (own.IsWinner) kind=ResultKind.Victory;
            else if (view.Players.Count(p=>string.Equals(p.DisplayName,own.Name,StringComparison.Ordinal))==1 &&
                announced.All(UniqueWinner)) kind=ResultKind.Defeat;
        }
        return new(kind,standings);
    }
}
