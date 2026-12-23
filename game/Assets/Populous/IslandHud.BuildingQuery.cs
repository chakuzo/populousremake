using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private readonly List<SimUnit> queryPeople=new();
        private int queryRosterTurn=-1;
        private DwellingSite queryRosterSite;

        private SimUnit lastGuardVisited;

        private bool GuardPostBox(out DwellingSite post,out Rect box)
        {
            post=game.InspectedSettlement;
            box=default;
            if (post?.IsGuardPost!=true || !game.TrySettlementRoof(post,out var roof)) return false;
            float p=1/Scale;
            box=new Rect((Mathf.Round(roof.x)-11)*p,(Mathf.Round(Screen.height-roof.y)-62)*p,21*p,28*p);
            return box.xMax>InfernoWidth && box.x<Screen.width*p && box.yMax>0 && box.y<Screen.height*p;
        }

        private void DrawGuardPost(DwellingSite post,Rect box)
        {
            if (queryRosterSite!=post || queryRosterTurn!=game.Sim.TickNumber)
            {
                if (queryRosterSite!=post) lastGuardVisited=null;
                queryPeople.Clear();
                queryPeople.AddRange(game.SettlementPeople(post,false));
                queryRosterSite=post;
                queryRosterTurn=game.Sim.TickNumber;
            }
            float p=1/Scale;
            DrawInfoTether(box,p);
            DrawAmberPanel(box,p);
            var face=queryPeople.Count==0 ? game.Art.EmptyWorshipper : game.Art.PanelTile(OccupantTile(queryPeople[0].Role));
            if (face) GUI.DrawTexture(new Rect(box.x+p,box.y+p,face.width*p,face.height*p),face);
            SetBuildingControlHint(box,858);
            if (QueryHit(box,BuildingArticle(17)) || post.Tribe!=game.Sim.Viewer || queryPeople.Count==0) return;
            if (RightPressed(box))
            {
                int next=(queryPeople.IndexOf(lastGuardVisited)+1)%queryPeople.Count;
                lastGuardVisited=queryPeople[next];
                game.FocusSettlementPerson(lastGuardVisited);
            }
            else if (GUI.Button(box,GUIContent.none,GUIStyle.none))
                game.SelectPostGuards(post);
        }

        private bool BuildingQueryContains(Vector2 point) => !WorldView && !DialogOpen &&
            (BuildingStatusContains(point) || GuardPostBox(out _,out var box) && box.Contains(point));

        private void DrawBuildingQuery()
        {
            if (GuardPostBox(out var post,out var box)) DrawGuardPost(post,box);
            else DrawBuildingStatus();
        }
    }
}
