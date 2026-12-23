using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        private readonly DwellingSite[] buildingGroups=new DwellingSite[InfernoJournal.GroupCount];

        internal DwellingSite GroupSite(int number)
        {
            var site=buildingGroups[number];
            if(site==null || site.Tribe!=Sim.Viewer)return null;
            for(int i=0;i<Sim.Dwellings.Count;i++)if(Sim.Dwellings[i]==site)return site;
            // Destruction retires the binding, even if someone rebuilds in
            // the same plot or the active dwelling list is compacted.
            buildingGroups[number]=null;
            return null;
        }

        // Unit numbers are nonnegative. A single complemented site index
        // refers to the dwellings after replay, at this exact saved turn.
        // During the match hold the actual object so a new house can never
        // inherit a demolished house's key.
        private int[][] SaveGroups()
        {
            var groups=(int[][])numberedGroups.Clone();
            for(int i=0;i<groups.Length;i++)
            {
                if(GroupSite(i) is not {} site)continue;
                for(int k=0;k<Sim.Dwellings.Count;k++)
                    if(Sim.Dwellings[k]==site) { groups[i]=new[]{~k};break; }
            }
            return System.Array.Exists(groups,g=>g?.Length>0)?groups:null;
        }

        private void LoadGroups(int[][] groups)
        {
            System.Array.Clear(buildingGroups,0,buildingGroups.Length);
            numberedGroups=groups==null?new int[InfernoJournal.GroupCount][]:(int[][])groups.Clone();
            for(int i=0;i<numberedGroups.Length;i++)
            {
                var slot=numberedGroups[i];
                if(slot is not {Length:1} || slot[0]>=0)continue;
                int k=~slot[0];
                if(k<Sim.Dwellings.Count && Sim.Dwellings[k].Tribe==Sim.Viewer)
                    buildingGroups[i]=Sim.Dwellings[k];
                numberedGroups[i]=null;
            }
        }

        private int tappedNumber=-1;
        private double tappedAt;
        private int lastBinding=-1;
        private float bindingTime;
        private IslandSimulation bindingIsland;

        internal void RecallCompany(int number,bool assign,bool add,bool visit)
        {
            if(!Sim.IsFourTribeMatch || number<0 || number>=numberedGroups.Length || selectionAnchor.HasValue)return;
            double now=Time.unscaledTimeAsDouble;
            if(bindingIsland!=Sim)
            {
                tappedNumber=lastBinding=-1;
                bindingIsland=Sim;
            }
            bool again=number==tappedNumber && now-tappedAt<.38 && !assign && !add;
            tappedNumber=assign||add||again ? -1 : number;
            tappedAt=now;
            if(assign)
            {
                if(InspectedSettlement is {} place)
                {
                    if(place.Tribe!=Sim.Viewer)
                    {
                        Message("Select a building in your tribe.",showInWorld:true);
                        return;
                    }
                    buildingGroups[number]=place;
                    numberedGroups[number]=null;
                    lastBinding=number;
                    bindingTime=Time.unscaledTime;
                    PlayButton(ButtonNote.On);
                    return;
                }
                if(selectedIndices.Count==0 && numberedGroups[number] is not {Length:>0} && GroupSite(number)==null)
                {
                    Message("Select people or a building to save a group.",showInWorld:true);
                    return;
                }
                buildingGroups[number]=null;
                UseNumberedGroup(number,true,false,false);
                lastBinding=number;
                bindingTime=Time.unscaledTime;
                if(numberedGroups[number].Length==0)Message($"Group {number+1} cleared",showInWorld:true);
                PlayButton(ButtonNote.On);
                return;
            }

            if(GroupSite(number) is {} site)
            {
                InspectSettlement(site);
                if(again || visit)
                {
                    StopCameraFollow();
                    Rig.Jump(site.X,site.Z);
                }
                return;
            }
            if(!CompanyStatus(number,out _,out _,out _,out _,out _))
            {
                // Accidentally hitting an empty slot must not lose a selection.
                Message($"Ctrl + {number+1} saves the current selection",showInWorld:true);
                return;
            }
            UseNumberedGroup(number,false,add,again||visit);
            if(again||visit)StopCameraFollow();
        }

        internal bool CompanyStatus(int number,out int count,out int role,out float health,out bool selected,out float glow)
        {
            var people=numberedGroups[number];
            count=role=0;
            health=glow=0;
            selected=false;
            if(GroupSite(number) is {} site)
            {
                count=1;
                selected=InspectedSettlement==site;
                health=IslandHud.Integrity(site);
                if(lastBinding==number && bindingIsland==Sim)
                    glow=Mathf.Clamp01(1-(Time.unscaledTime-bindingTime)/.56f);
                return true;
            }
            if(people==null || people.Length==0)return false;
            bool contains=true;
            float life=0,total=0;
            foreach(int i in people)
            {
                if(i<0 || i>Sim.MyPeopleCount)continue;
                var p=UnitAt(i);
                if(!p.IsAlive || p.Imprisoned || !CanControl(p.Role)) continue;
                if(count++==0)role=(int)p.Role;
                life+=p.Life;total+=p.MaxLife;
                contains &= IsSelected(i);
            }
            if(count==0)return false;
            health=life/Mathf.Max(1,total);
            selected=contains && selectedIndices.Count==count;
            if(lastBinding==number && bindingIsland==Sim)
                glow=Mathf.Clamp01(1-(Time.unscaledTime-bindingTime)/.56f);
            return true;
        }

        internal void GetSelectedRoles(int[] totals)
        {
            System.Array.Clear(totals,0,totals.Length);
            foreach(int i in selectedIndices)
            {
                var person=UnitAt(i);
                if(person.IsAlive && (uint)person.Role<totals.Length)totals[(int)person.Role]++;
            }
        }

        internal void ChooseRoleInSelection(UnitRole role,bool omit,bool visit)
        {
            if(visit)
            {
                foreach(int i in selectedIndices)
                {
                    var member=UnitAt(i);
                    if(member.Role!=role || !member.IsAlive)continue;
                    StopCameraFollow();
                    FocusUnit(member);
                    return;
                }
                return;
            }
            RememberSelection();
            for(int k=selectedIndices.Count-1;k>=0;k--)
            {
                var member=UnitAt(selectedIndices[k]);
                if(!member.IsAlive || (member.Role==role)==omit)selectedIndices.RemoveAt(k);
            }
            if(selectedIndices.Count>0)selectedIndex=selectedIndices[0];
            CloseSettlementInspection();
            inspectedBoat=null;
            SelectedBoat=SelectionCount==1?SelectedUnit.Boat:null;
            OrderCell=null;
            if(noticeForSelection)Notice=null;
            CancelTargeting();
            StopCameraFollow();
            UpdateFollowerSelection();
            if(SelectionCount>0)followers[selectedIndex].PlaySelectionVoice();
        }
    }

    internal sealed partial class IslandHud
    {
        private readonly int[] selectedRoles=new int[6];

        private Rect CompanyRect(int number) => Coastal?
            new Rect(RailEdge+5,8+number*55,53,51):new Rect(12,72+number*59,57,54);
        private bool CompaniesVisible => !game.Sim.SkirmishEnded && game.Sim.IsFourTribeMatch &&
            !WorldView && !game.ArenaView && !QueryActive;
        private bool CompanyContains(Vector2 p)
        {
            if(!CompaniesVisible || p.x>(Coastal?RailEdge+60:73))return false;
            for(int i=0;i<InfernoJournal.GroupCount;i++)
                if(CompanyRect(i).Contains(p) && game.CompanyStatus(i,out _,out _,out _,out _,out _))return true;
            return false;
        }

        private void DrawCompanies()
        {
            if(!CompaniesVisible)return;
            for(int i=0;i<InfernoJournal.GroupCount;i++)
            {
                if(!game.CompanyStatus(i,out int n,out int first,out float health,out bool active,out float flash))continue;
                var r=CompanyRect(i);
                bool hot=Hot(r);
                var key=Keyboard.current;
                if(RightPressed(r))game.RecallCompany(i,false,false,true);
                else if(Click(r))game.RecallCompany(i,key?.ctrlKey.isPressed==true,key?.shiftKey.isPressed==true,false);
                float glow=Mathf.Max(flash,Warmth(r,hot));
                var cell=In(r,-1.7f*glow);
                if(glow>0)Tint(In(cell,-25),paint.Falloff,Fade(Shine,.78f*glow));
                var site=game.GroupSite(i);
                if(site!=null)
                {
                    int slot=PlanSlot(site.PlanModel);
                    Plate(cell,active||hot);
                    Stamp(cell,Mathf.Max(0,slot)+3,cell.height*.73f,active||hot);
                }
                else paint.Art(In(cell,1.5f),paint.Faces,first,active||hot?1:.86f);
                paint.Bevel(cell,active||hot?Color.white:Silver);
                paint.Keymark(cell,(i+1).ToString());
                if(site==null)paint.Counter(new Rect(cell.xMax-25,cell.yMax-26,25,19),n,White);
                paint.Bar(new Rect(cell.x+4,cell.yMax-6,cell.width-8,4),health,health>.38f?Life:Fire);
                if(active || glow>0)
                    Tint(new Rect(cell.x,cell.y-4,cell.width,10),paint.Glint,Fade(Shine,active?1:glow));
                if(site!=null)
                    Tip(r,$"{i+1}    {site.Name}","Click to inspect. Double-tap the number to visit.","Right-click to visit    /    Ctrl + click to replace");
                else Tip(r,$"Group {i+1}     \u00b7     {n} {(n==1?"person":"people")}",
                    "Select this group. Shift + click to add it.","Right-click to visit    /    Ctrl + click to replace");
            }
        }

        private void DrawSelectedRoles(Rect wing)
        {
            int kinds=0;
            for(int i=0;i<selectedRoles.Length;i++) if(selectedRoles[i]!=0)kinds++;
            float span=Mathf.Min(kinds<=3?55:41,168f/Mathf.Max(1,kinds));
            float x=wing.center.x-span*kinds*.5f;
            for(int i=0;i<selectedRoles.Length;i++)
            {
                int n=selectedRoles[i];
                if(n==0)continue;
                var box=new Rect(x,wing.y+124,span-2,33);
                bool hot=Hot(box);
                float size=Mathf.Min(33,span-1);
                var tile=new Rect(x,box.center.y-size*.5f,size,size);
                paint.Art(In(tile,1),paint.Faces,i);
                paint.Bevel(tile,hot?Color.white:Silver);
                if(size+17<=span)
                    paint.Label(new Rect(tile.xMax,box.y,span-size-1,33),n.ToString(),15,hot?Shine:White);
                else
                    paint.Counter(new Rect(box.xMax-19,box.yMax-16,22,17),n,White);
                if(hot)Tint(new Rect(box.x,box.yMax-3,span,6),paint.Glint,Shine);
                if(RightPressed(box))game.ChooseRoleInSelection((UnitRole)i,false,true);
                else if(Click(box))game.ChooseRoleInSelection((UnitRole)i,
                    ShiftHeld,false);
                Tip(box,Roles[i]+"    \u00b7    "+n,"Keep just this role in the selection.",
                    "Shift + click to remove    /    Right-click to visit");
                x+=span;
            }
        }
    }
}
