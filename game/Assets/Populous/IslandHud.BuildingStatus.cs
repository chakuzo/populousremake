using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private DwellingSite heldStatusSite;

        private static bool RaisedFoundation(DwellingSite site) =>
            site!=null && !site.IsGuardPost && !site.Construction.Complete && site.Stage>=0;

        private static int StatusSeats(DwellingSite site) =>
            RaisedFoundation(site) ? site.BuilderCapacity : site.Beds;

        private static bool HasBuildingStatus(DwellingSite site) =>
            site!=null && !site.IsGuardPost && (site.Construction.Complete || RaisedFoundation(site)) &&
            site.AssaultTarget?.Destroyed!=true && site.Walls?.Destroyed!=true;

        private bool StatusBounds(DwellingSite site,out Rect box)
        {
            box=default;
            if (!HasBuildingStatus(site) || !game.TrySettlementRoof(site,out var roof)) return false;
            bool local=site.Tribe==game.Sim.Viewer,builders=RaisedFoundation(site);
            int meters=local && !builders && site.IsHouse ? (site.Model==3 ? 1 : 2) : 0;
            int width=6*meters+4+17*StatusSeats(site)+(local ? 27 : 0);
            int height=34+(local && site.Construction.Trainee!=null ? 6 : 0)+
                (local && (builders || site.IsBoatyard || site.IsBalloonHut) ? 20 : 0);
            float scale=Scale,x=Mathf.Round(roof.x)-Mathf.Floor(width*.5f),y=Mathf.Round(Screen.height-roof.y)-34-height;
            if (x+width<=PixelWidth || x>=Screen.width || y+height<=0 || y>=Screen.height) return false;
            box=new Rect(x/scale,y/scale,width/scale,height/scale);
            return true;
        }

        private DwellingSite CurrentStatusSite => game.InspectedSettlement ??
            (RaisedFoundation(game.PointedBuildingInfo) ? null : game.PointedBuildingInfo);

        private bool BuildingStatusContains(Vector2 point)
        {
            var site=CurrentStatusSite ?? heldStatusSite;
            return StatusBounds(site,out var box) && box.Contains(point);
        }

        private bool DrawBuildingStatus()
        {
            var site=CurrentStatusSite;
            if (site==null && game.WorldScreenPointer is Vector2 pointer)
            {
                var guiPoint=new Vector2(pointer.x,Screen.height-pointer.y)/Scale;
                if (StatusBounds(heldStatusSite,out var held) && held.Contains(guiPoint)) site=heldStatusSite;
            }
            if (!StatusBounds(site,out var box)) { heldStatusSite=null; return false; }
            heldStatusSite=site;
            float p=1/Scale;
            Rect Part(int x,int y,int w,int h) => new Rect(box.x+x*p,box.y+y*p,w*p,h*p);
            int width=Mathf.RoundToInt(box.width/p),top=0,left=0;
            bool local=site.Tribe==game.Sim.Viewer,builders=RaisedFoundation(site);
            var walls=site.Walls ?? site.AssaultTarget;
            DrawInfoTether(box,p);
            if (local && site.Construction.Trainee!=null)
            {
                var progress=Part(0,top,width,6);
                DrawInfoGauge(progress,(float)site.Construction.TrainingMana/site.TrainingCost,ChargeBlue,p);
                SetBuildingControlHint(progress,863);
                top+=6;
            }
            // The native frame is at full condition as soon as the first timber arrives.
            int capacity=walls==null ? 0 : builders ? walls.MaxDurability*(walls.Wood/100)/(walls.MaxWood/100) : walls.MaxDurability;
            DrawInfoGauge(Part(0,top,width,6),capacity==0 ? 1 : (float)walls.Durability/capacity,
                new Color32(47,171,99,255),p);
            top+=6;
            if (local && !builders && site.IsHouse)
            {
                int limit=DwellingSite.BirthCounterLimit(site.Model,game.Sim.TribePopulation(site.Tribe));
                DrawHouseGauge(Part(left,top,6,28),(float)site.Growth/limit,new Color32(255,37,0,255),862,p);
                left+=6;
                if (site.Model<3)
                {
                    DrawHouseGauge(Part(left,top,6,28),site.UpgradeCount/2400f,ChargeBlue,865,p);
                    left+=6;
                }
            }
            int seats=StatusSeats(site);
            int peopleWidth=4+17*seats;
            DrawAmberPanel(Part(left,top,peopleWidth,28),p);
            if (queryRosterSite!=site || queryRosterTurn!=game.Sim.TickNumber)
            {
                queryPeople.Clear();
                queryPeople.AddRange(game.SettlementPeople(site,builders));
                queryRosterSite=site;
                queryRosterTurn=game.Sim.TickNumber;
            }
            for (int i=0;i<seats;i++)
            {
                var person=i<queryPeople.Count ? queryPeople[i] : null;
                var face=person!=null ? game.Art.PanelTile(OccupantTile(person.Role)) : game.Art.EmptyWorshipper;
                if (face) GUI.DrawTexture(Part(left+1+i*17,top+1,face.width,face.height),face);
                var seat=Part(left+1+i*17,top+1,17,26);
                SetBuildingControlHint(seat,builders ? 856 : site.Model==4 ? 858 : 857);
                if (person==null) continue;
                if (QueryHit(seat,PersonArticle(person.Role)) || !local) continue;
                if (GUI.Button(seat,GUIContent.none,GUIStyle.none))
                    game.SelectSettlementPeople(site,person,builders,Event.current.shift || Keyboard.current?.shiftKey.isPressed==true);
                if (!QueryActive && RightPressed(seat) && !game.ReleaseFromSeat(person)) game.FocusSettlementPerson(person);
            }
            if (local)
            {
                var action=Part(left+peopleWidth,top,27,28);
                DrawAmberPanel(action,p);
                int tile=site.Dismantling ? 46 : 49;
                if (action.Contains(Event.current.mousePosition)) tile+=GUIUtility.hotControl!=0 ? 2 : 1;
                var icon=game.Art.PanelTile(tile);
                if (icon) GUI.DrawTexture(Part(left+peopleWidth+3,top+3,23,23),icon);
                SetBuildingControlHint(action,860);
                if (!QueryHit(action,BuildingArticle(site.Model)) && GUI.Button(action,GUIContent.none,GUIStyle.none))
                    game.ToggleSettlementDismantling(site);
                if (builders || site.IsBoatyard || site.IsBalloonHut)
                {
                    int amount=(builders ? site.Construction.RequiredWood : site.HullCost)/100;
                    int stocked=(builders ? site.Wood : site.HullWood)/100;
                    var stock=Part(0,top+28,width,20);
                    DrawAmberPanel(stock,p);
                    int x=Mathf.Max(1,(peopleWidth-17*amount)/2+(builders ? 0 : 1));
                    for (int i=0;i<amount;i++)
                    {
                        var log=i<stocked ? game.Art.PanelTile(40) : game.Art.EmptyTimber;
                        if (log) GUI.DrawTexture(Part(x+17*i,top+(builders ? 30 : 31),log.width,log.height),log);
                    }
                    SetBuildingControlHint(stock,builders ? 855 : 864);
                }
            }
            return true;
        }

        private void DrawHouseGauge(Rect box,float fraction,Color32 color,int tip,float p)
        {
            DrawAmberPanel(box,p);
            int fill=Mathf.FloorToInt(26*Mathf.Clamp01(fraction));
            if (fill>0) Fill(new Rect(box.x+p,box.yMax-(fill+1)*p,4*p,fill*p),color);
            SetBuildingControlHint(box,tip);
        }

        private void SetBuildingControlHint(Rect area,int record)
        {
            if (area.Contains(Event.current.mousePosition)) worldControlHint=record;
        }
    }
}
