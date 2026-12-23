using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        internal void CloseVesselInspection()
        {
            var group=SelectedFleet;
            if(group.Count>0)dismissedFleet=group[0];
            inspectedBoat=null;
            SelectedBoat=null;
        }
        internal void InspectTraining(DwellingSite site) => InspectSettlement(site);
        internal bool IsInspectedPerson(int index,SimUnit person) =>
            index>=0 && index<=Sim.MyPeopleCount && UnitAt(index)==person && person.IsAlive;
    }

    internal sealed partial class IslandHud
    {
        private Rect SurveyCard(float w,float h) => new(w*.5f-349,Coastal?h-149:h-327,698,137);
        private SimBoat CurrentVessel => game.InspectedBoat ?? game.SelectedBoat ??
            (game.SelectedFleet is {Count:>0} group ? group[0] : null);
        private bool CanInspect => !game.Targeting && !game.PlacingHut && !game.ChoosingRallyPoint &&
            !game.SelectionBox.HasValue && !WorldView && !DialogOpen && !game.Sim.SkirmishEnded;

        internal bool InspectionOpen => game.InspectedSettlement!=null || CurrentVessel!=null || inspectedPerson!=null;
        internal void ForgetInspectedPerson() {inspectedPerson=rival=null;inspectedPersonIndex=-1;}
        internal void CloseInspection()
        {
            ForgetInspectedPerson();
            game.CloseSettlementInspection();
            game.CloseVesselInspection();
        }

        private bool InspectionContains(Vector2 p,float width,float height)
        {
            if(!CanInspect)return false;
            if(InspectionOpen && SurveyCard(width,height).Contains(p))return true;
            if(game.Sim.OnShores)
            {
                if(PrayerSpots(out var a,WorshipSite.Angel) && a.Contains(p) ||
                    PrayerSpots(out var b,WorshipSite.Volcano) && b.Contains(p))return true;
            }
            else if(PrayerSpots(out var site) && site.Contains(p))return true;
            foreach(var dwelling in game.Sim.Dwellings)
                if(ActivePupil(dwelling,out var cell) && cell.Contains(p))return true;
            return false;
        }

        private bool ActivePupil(DwellingSite site,out Rect cell)
        {
            cell=default;
            if(site.Tribe!=game.Sim.Viewer || site.Construction.Trainee==null || site==game.InspectedSettlement ||
                !game.TrySettlementRoof(site,out var roof))return false;
            var p=GuiPixel(roof,Scale);
            cell=new Rect(p.x-36,p.y-59,72,50);
            return cell.y>=53 && cell.yMax<Screen.height/Scale-185 && cell.x>=0 && cell.xMax<Screen.width/Scale;
        }

        private float prayerSeenUntil;
        private WorshipSite lastPrayerSite;
        private bool PrayerSpots(out Rect cell,WorshipSite site=WorshipSite.Firestorm)
        {
            cell=default;
            var head=game.Sim.StoneAt(site);
            if(head==null || head.Depleted || head.RewardPending)return false;
            // Rival prayer on the far shore can project back onto the screen
            // through the curved island. Only local occupants keep this tray open.
            if((!heldHeadPrayer || site!=lastPrayerSite) && game.PointedStoneHead!=site)
            {
                if(head.Worshippers==0)return false;
                head.GetLocalWorshippers(prayingPeople,game.Sim.Viewer);
                if(prayingPeople.Count==0)return false;
            }
            float dx=WorldMap.Near(head.X,game.Rig.Focus.x)-game.Rig.Focus.x;
            float dz=WorldMap.Near(head.Z,game.Rig.Focus.y)-game.Rig.Focus.y;
            if(dx*dx+dz*dz>34*34)return false;
            var pos=game.StoneHeadScreenTip(site);
            var p=GuiPixel(pos,Scale);
            float width=Mathf.Max(185,head.PrayerSeats*29+22);
            cell=new Rect(p.x-width*.5f,p.y-94,width,89);
            return pos.z>0 && cell.y>=48 && cell.yMax<Screen.height/Scale-(Coastal?25:170) && cell.x>=(Coastal?RailEdge:0) && cell.xMax<Screen.width/Scale;
        }

        private void DrawSunInspections(float w,float h)
        {
            if(!CanInspect)return;
            if(inspectedPerson!=null && (!game.IsInspectedPerson(inspectedPersonIndex,inspectedPerson) ||
               game.InspectedSettlement!=null || CurrentVessel!=null || game.SelectionCount>0 && !game.IsSelected(inspectedPersonIndex)))
                inspectedPerson=null;
            if(game.PointedStoneHead is {} hover)
            {
                lastPrayerSite=hover;
                prayerSeenUntil=Time.unscaledTime+.26f;
            }
            bool ShowTray(WorshipSite site)
            {
                if(!PrayerSpots(out var prayer,site))return false;
                var head=game.Sim.StoneAt(site);
                head.GetLocalWorshippers(prayingPeople,game.Sim.Viewer);
                if(prayingPeople.Count==0 && !(lastPrayerSite==site && (Time.unscaledTime<=prayerSeenUntil || Hot(prayer))))return false;
                DrawSunPrayer(prayer,site);
                return true;
            }
            heldHeadPrayer=game.Sim.OnShores ? ShowTray(WorshipSite.Angel) | ShowTray(WorshipSite.Volcano) : ShowTray(WorshipSite.Firestorm);
            foreach(var site in game.Sim.Dwellings)
            {
                if(!ActivePupil(site,out var pupil))continue;
                paint.Plaque(pupil,12,Hot(pupil));
                paint.Art(new Rect(pupil.x+22,pupil.y+5,28,28),paint.Faces,(int)site.Construction.Trainee.Role);
                paint.Bar(new Rect(pupil.x+7,pupil.y+36,pupil.width-14,6),site.Construction.TrainingMana/(float)site.TrainingCost,Mana);
                if(QueryHit(pupil,BuildingArticle(site.Model)))continue;
                if(RightPressed(pupil))game.ReleaseFromSeat(site.Construction.Trainee);
                else if(Click(pupil))game.InspectTraining(site);
            }
            var card=SurveyCard(w,h);
            if(!InspectionOpen)return;
            paint.Plaque(card,23,true);
            if(SunKey(new Rect(card.xMax-43,card.y+10,32,31),"\u00d7",false,true,18))
            {
                CloseInspection();
                return;
            }
            if(CurrentVessel is SimBoat boat)
            {
                var group=game.SelectedFleet;
                if(group.Count>1)DrawFleet(card,group);
                else DrawSunPassengers(card,boat);
            }
            else if(game.InspectedSettlement is DwellingSite building)DrawSunBuilding(card,building);
            else if(inspectedPerson!=null)DrawSunPerson(card);
        }

        internal static float Integrity(DwellingSite site)
        {
            var walls=site.Walls??site.AssaultTarget;
            if(walls==null)return 1;
            int limit=walls.MaxDurability;
            if(RaisedFoundation(site))limit=limit*(walls.Wood/100)/Mathf.Max(1,walls.MaxWood/100);
            return Mathf.Clamp01(walls.Durability/(float)Mathf.Max(1,limit));
        }

        private static bool NeedsRepairs(DwellingSite site) =>
            site!=null && !site.Complete && !site.Dismantling && (site.Walls!=null || site.RepairDelay>0);

        private static string SiteCaption(DwellingSite site) => site.Name+
            (site.Dismantling?"  ·  Dismantling":NeedsRepairs(site)?"  ·  Damaged":site.Complete?"":" plan");

        private string RepairStatus(DwellingSite site)
        {
            if(site.Tribe!=game.Sim.Viewer)return "Damaged";
            if(site.WorkerCount==0)return "Needs a Brave";
            if(site.RepairDelay<=0)return "Repairing";
            // A staffed site counts down once each turn and once more
            // in sixteen. A new hit can restart the wait.
            int sec=Mathf.CeilToInt(site.RepairDelay*16f/(17*CurrentTurnsPerSecond));
            return $"Repairs in ~{sec/60}:{sec%60:00}";
        }

        private void DrawSunPrayer(Rect box,WorshipSite site)
        {
            var head=game.Sim.StoneAt(site);
            head.GetPrayerSide(prayingPeople,game.Sim);
            paint.Plaque(box,16);
            int seats=head.PrayerSeats;
            string title=head.Competitive?TotemReward(IslandSimulation.StoneReward(site)):"Firestorm";
            string label=head.Contested?"Contested":title+"    "+prayingPeople.Count+" / "+seats;
            paint.Label(new Rect(box.x+6,box.y+4,box.width-12,28),label,16,head.Contested?Fire:Shine);
            int n=0;
            for(int i=0;i<seats;i++)
            {
                var tile=new Rect(box.center.x-seats*14.5f+29*i,box.y+34,26,26);
                if(n>=prayingPeople.Count){EmptySeat(tile);continue;}
                var person=prayingPeople[n++];
                paint.Face(tile,person,game.Sim);
                bool mine=person.Tribe==game.Sim.Viewer;
                Rim(tile,mine && Hot(tile)?Shine:Metal);
                if(head.Competitive)Box(new Rect(tile.x+1,tile.yMax-4,tile.width-2,3),ChartInk(person.Tribe));
                if(!mine || QueryHit(tile,PersonArticle(person.Role)))continue;
                if(RightPressed(tile))game.Sim.Orders.OrderStop(person);
                else if(Click(tile))game.ToggleWorshippers(prayingPeople,person,ShiftHeld);
            }
            Color lead=head.Competitive && (uint)head.PrayerLeader<8?ChartInk(head.PrayerLeader):Mana;
            paint.Bar(new Rect(box.x+12,box.y+68,box.width-24,7),head.Progress/(float)head.Threshold,lead);
        }

        private void EmptySeat(Rect cell)
        {
            Box(cell,Tone(0x080e19,.9f));Rim(cell,Fade(Metal,.69f));
            Tint(Centre(cell.center,9),paint.Gem,Fade(Gilt,.55f));
        }

        private void SurveyTitle(Rect r,string name,string subtitle,Color ink)
        {
            var title=new Rect(r.x+112,r.y+10,321,33);
            paint.Label(title,name,21,ink,TextAnchor.MiddleLeft,true);
            paint.Label(new Rect(r.x+112,r.y+40,303,25),subtitle,15,Silver,TextAnchor.MiddleLeft);
        }

        private void SurveyMeter(Rect r,int i,string text,float value,Color c)
        {
            float y=r.y+65+27*i;
            paint.Label(new Rect(r.x+112,y,102,27),text,14,Silver,TextAnchor.MiddleLeft);
            paint.Bar(new Rect(r.x+216,y+11,129,6),value,c);
            paint.Label(new Rect(r.x+346,y,61,27),Mathf.RoundToInt(100*Mathf.Clamp01(value))+"%",14,White,TextAnchor.MiddleRight);
        }


        private void DrawSunBuilding(Rect r,DwellingSite site)
        {
            bool local=site.Tribe==game.Sim.Viewer,project=!site.Complete && !site.IsGuardPost;
            var face=new Rect(r.x+17,r.y+15,84,84);
            int index=Mathf.Max(0,PlanSlot(site.PlanModel));
            if(Coastal)
            {
                Plate(face,false);
                Stamp(face,3+index,face.height*.74f,false);
            }
            else paint.Art(In(face,7),paint.Shrines,index);
            paint.Setting(face,Hot(face)?Color.white:White);
            if(!QueryHit(face,BuildingArticle(site.Model)) && Click(face))VisitMapLocation(new Vector2(site.X,site.Z));
            float condition=Integrity(site);
            paint.Bar(new Rect(r.x+20,r.y+107,78,7),condition,condition<.3f?Fire:Life);
            string owner=local?"Your tribe":TribalName(site.Tribe);
            Tip(face,site.Name,owner+"    /    Condition "+Mathf.RoundToInt(condition*100)+"%","Click to centre the camera.");
            if(queryRosterSite!=site || queryRosterTurn!=game.Sim.TickNumber)
            {
                queryPeople.Clear();
                queryPeople.AddRange(game.SettlementPeople(site,project));
                queryRosterSite=site;
                queryRosterTurn=game.Sim.TickNumber;
            }
            string who=site.IsGuardPost?"Guards":project?"Workers":"Inside";
            int cap=site.IsGuardPost?queryPeople.Count:project?site.BuilderCapacity:site.Beds;
            string occupancy=site.IsGuardPost?$"{who}   {queryPeople.Count}":$"{who}   {queryPeople.Count} / {cap}";
            string label=site.Dismantling?"Dismantling":NeedsRepairs(site)?RepairStatus(site):
                project?site.Stage<0?"Planned":"Building":owner;
            SurveyTitle(r,site.Name,label+"    \u00b7    "+occupancy,local?Shine:ChartInk(site.Tribe));
            if(project)
            {
                int timber=site.Construction.RequiredWood;
                SurveyMeter(r,0,"Timber",site.Wood/(float)Mathf.Max(1,timber),Shine);
                paint.Label(new Rect(r.x+112,r.y+91,285,28),$"{site.Wood/100} of {timber/100} loads delivered",14,Silver,TextAnchor.MiddleLeft);
            }
            else if(local && site.IsHouse)
            {
                int limit=DwellingSite.BirthCounterLimit(site.Model,game.Sim.TribePopulation(site.Tribe));
                SurveyMeter(r,0,"Growth",site.Growth/(float)Mathf.Max(1,limit),Life);
                if(site.Model<3)SurveyMeter(r,1,"Upgrade",site.UpgradeCount/2400f,Mana);
            }
            else
            {
                SurveyMeter(r,0,"Condition",condition,Life);
                if(local && (site.IsBalloonHut || site.IsBoatyard))
                    SurveyMeter(r,1,"Timber",site.HullWood/(float)site.HullCost,Shine);
                else if(local && site.Construction.Trainee!=null)
                    SurveyMeter(r,1,"Training",site.Construction.TrainingMana/(float)site.TrainingCost,Mana);
            }
            // Small households keep the large portrait row. A busy site
            // can take twenty people. Show each actual worker, including
            // those who are behind the wall from the current camera angle.
            bool twoRows=project && queryPeople.Count>7;
            int shown=twoRows?queryPeople.Count:Mathf.Clamp(Mathf.Max(queryPeople.Count,cap),1,7);
            int columns=twoRows?(shown+1)/2:shown;
            float stride=Mathf.Min(twoRows?30:42,215f/columns);
            for(int i=0;i<shown;i++)
            {
                float y=twoRows?45-stride+(i/columns)*stride:45-stride*.5f;
                var cell=new Rect(r.x+428+(i%columns)*stride,r.y+y,stride-3,stride-3);
                if(i>=queryPeople.Count){EmptySeat(cell);continue;}
                SimUnit p=queryPeople[i];
                paint.Face(cell,p,game.Sim);
                Rim(cell,Hot(cell)?Shine:Metal);
                bool release=local && Coastal && !site.IsGuardPost && !project && p.IsInsideHut;
                Tip(cell,p.DisplayRole(game.Sim.Viewer).ToString(),release?"Click to send out. Shift + click for everyone.":
                    local?"Click to select. Shift + click for everyone.":owner,local && !release?"Right-click to find on the island.":null);
                if(!local || QueryHit(cell,PersonArticle(p.Role)))continue;
                if(RightPressed(cell))
                {
                    if(release || p.InGuardTower){game.ReleaseFromSeat(p);queryRosterSite=null;}
                    else game.FocusSettlementPerson(p);
                }
                else if(Click(cell))
                {
                    bool all=ShiftHeld;
                    if(site.IsGuardPost)game.SelectPostGuards(site);
                    else
                    {
                        // Select while still sheltered. Each accepted exit
                        // records the specific resident in the replay.
                        if(game.SelectSettlementPeople(site,p,project,all) && release)
                        {
                            foreach(var resident in queryPeople)
                                if(all || p==resident)game.ReleaseSettlementOccupant(site,resident);
                            queryRosterSite=null;
                            if(!game.SelectionBox.HasValue)game.CloseSettlementInspection();
                            break;
                        }
                    }
                }
            }
            if(!local)return;
            var task=new Rect(r.x+427,r.y+80,115,39);
            var second=new Rect(task.x+121,task.y,127,39);
            if(site.IsGuardPost)
            {
                if(SunKey(task,"Select guards",false,queryPeople.Count>0))game.SelectPostGuards(site);
                if(SunKey(second,"Find guard",false,queryPeople.Count>0))
                {
                    int next=(queryPeople.IndexOf(lastGuardVisited)+1)%queryPeople.Count;
                    lastGuardVisited=queryPeople[next];
                    game.FocusSettlementPerson(lastGuardVisited);
                }
                return;
            }
            if(project)
            {
                if(SunKey(task,"Select crew",false,queryPeople.Count>0))
                    game.SelectSettlementPeople(site,queryPeople[0],true,true);
            }
            else if(SunKey(task,"Send out",false,queryPeople.Count>0))
                game.ReleaseSettlementOccupant(site);
            if(site.Stage<0)
            {
                if(SunKey(second,"Cancel plan") && game.Sim.Orders.CancelSettlementPlan(site))game.CloseSettlementInspection();
            }
            else if(SunKey(second,site.Dismantling?"Stop removal":"Dismantle",site.Dismantling))
                game.ToggleSettlementDismantling(site);
        }

        private void DrawPilotOrders(Rect r)
        {
            if(!game.Sim.OnShores)
            {
                paint.Label(new Rect(r.x+112,r.y+91,289,29),"Right-click a destination to travel.",15,Silver,TextAnchor.MiddleLeft);
                return;
            }
            var move=new Rect(r.x+112,r.y+85,153,34);
            if(SunKey(move,"Attack move   A",game.AimingAdvance,game.CanAdvance,14))game.ToggleAdvance();
            Tip(move,"Attack move","Land together, then fight on the way to the destination.");
        }

        private int fleetPage;
        private SimBoat fleetLead;

        private void DrawFleet(Rect r,System.Collections.Generic.IReadOnlyList<SimBoat> vessels)
        {
            var first=vessels[0];
            if(first!=fleetLead){fleetLead=first;fleetPage=0;}
            int seats=0,riders=0;
            bool available=false;
            foreach(var vessel in vessels)
            {
                seats+=vessel.Capacity;
                riders+=vessel.Passengers.Count;
                available|=game.Sim.CanReleaseCrew(vessel);
            }
            var badge=new Rect(r.x+17,r.y+22,87,87);
            paint.Art(In(badge,6),paint.Shrines,first.IsBalloon?7:6);
            paint.Setting(badge,White);
            if(Click(badge))VisitMapLocation(new Vector2(first.X,first.Z));
            SurveyTitle(r,$"Fleet   ×{vessels.Count}",$"Passengers    {riders} / {seats}",Shine);
            SurveyMeter(r,0,"Seats",riders/(float)seats,Mana);
            DrawPilotOrders(r);
            int pages=(vessels.Count+3)/4;
            fleetPage=Mathf.Min(pages-1,fleetPage);
            if(pages>1 && SunKey(new Rect(r.x+282,r.y+85,106,34),$"{fleetPage+1} / {pages}   ›"))
                fleetPage=(fleetPage+1)%pages;
            for(int j=0;j<4 && j+4*fleetPage<vessels.Count;j++)
            {
                var ship=vessels[j+4*fleetPage];
                var cell=new Rect(r.x+424+j*54,r.y+18,47,51);
                paint.Art(new Rect(cell.x+5,cell.y,37,37),paint.Shrines,ship.IsBalloon?7:6);
                paint.Label(new Rect(cell.x,cell.yMax-17,cell.width,16),$"{ship.Passengers.Count}/{ship.Capacity}",13,White);
                Rim(cell,Hot(cell)?Shine:Metal);
                Tip(cell,ship.IsBalloon?"Balloon":"Boat","Click to inspect this crew.","Right-click to disembark this crew.");
                if(RightPressed(cell))game.Sim.Orders.OrderReleaseCrew(ship,true);
                else if(Click(cell)){game.InspectBoat(ship);return;}
            }
            var leave=new Rect(r.x+424,r.y+77,209,40);
            if(SunKey(leave,"Disembark All",false,available,16))
                foreach(var ship in vessels)
                    if(game.Sim.CanReleaseCrew(ship))game.Sim.Orders.OrderReleaseCrew(ship,true);
            Tip(leave,"Disembark All","Take each crew to the nearest safe landing.");
        }

        private void DrawSunPassengers(Rect r,SimBoat boat)
        {
            var picture=new Rect(r.x+17,r.y+22,87,87);
            paint.Art(In(picture,6),paint.Shrines,boat.IsBalloon?7:6);
            paint.Setting(picture,White);
            if(!QueryHit(picture,boat.IsBalloon?11:10) && Click(picture))VisitMapLocation(new Vector2(boat.X,boat.Z));
            SurveyTitle(r,boat.IsBalloon?"Balloon":"Boat",$"Passengers    {boat.Passengers.Count} / {boat.Capacity}",Shine);
            SurveyMeter(r,0,"Condition",boat.Life/5000f,Life);
            DrawPilotOrders(r);
            int next=0;
            for(int i=0;i<boat.Capacity;i++)
            {
                var cell=new Rect(r.x+424+i*43,r.y+25,39,39);
                if(next>=boat.Passengers.Count || boat.Passengers[next].VehicleSeat!=i){EmptySeat(cell);continue;}
                var p=boat.Passengers[next++];
                paint.Art(cell,paint.Faces,(int)p.Role);
                Rim(cell,Hot(cell)?Shine:Metal);
                Tip(cell,p.Role.ToString(),"Click to select this passenger.","Right-click to disembark.");
                if(QueryHit(cell,PersonArticle(p.Role)))continue;
                if(RightPressed(cell))game.ReleaseFromSeat(p);
                else if(Click(cell))game.SelectPassenger(p);
            }
            bool canLeave=game.Sim.CanReleaseCrew(boat);
            var leave=new Rect(r.x+424,r.y+77,209,40);
            if(SunKey(leave,"Disembark All",false,canLeave,16))game.Sim.Orders.OrderReleaseCrew(boat,true);
            Tip(leave,"Disembark All",canLeave?"Take everyone to the nearest safe landing.":"No passengers ready to leave.");
        }

        private void DrawSunPerson(Rect r)
        {
            var p=inspectedPerson;
            var portrait=new Rect(r.x+17,r.y+24,87,87);
            paint.CrestIcon(portrait,(int)p.Role,1,true);
            if(!QueryHit(portrait,PersonArticle(p.Role)) && Click(portrait))
            {
                game.VisitRosterFollower(inspectedPersonIndex);
                return;
            }
            SurveyTitle(r,p.Role.ToString(),game.FollowerActivity(inspectedPersonIndex),Shine);
            SurveyMeter(r,0,"Health",game.HealthOf(p).Life/(float)Mathf.Max(p.MaxLife,1),Life);
            paint.Label(new Rect(r.x+112,r.y+89,105,31),HealthText(p),15,Silver,TextAnchor.MiddleLeft);
            StatusIcons(new Rect(r.x+223,r.y+92,177,28),p);
            var list=p.CommandList;
            int count=list==null?1:list.Steps.Length-list.Index;
            for(int i=0;i<count;i++)
            {
                var order=list==null?PersonCommand(p):QueuedCommand(list.Steps[list.Index+i]);
                var dest=order.target;
                string verb=order.tile switch
                {
                    25=>p.Role==UnitRole.Preacher?"Preach":"Move",26=>"Attack",27=>"Enter",28=>"Gather",29=>"Spy",
                    30=>"Work",31 or 32=>"Board",34=>"Pray",36=>"Guard",_=>"Idle"
                };
                var cell=new Rect(r.x+411+58*(i%4),r.y+21+47*(i/4),55,43);
                if(SunKey(cell,verb,i==0,dest.HasValue) || RightPressed(cell))
                {
                    if(dest is Vector2 goal)VisitMapLocation(goal);
                }
                if(dest.HasValue)Tip(cell,"Order "+(i+1),"Click to visit the destination.");
            }
        }
    }
}
