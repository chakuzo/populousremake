using System.Collections.Generic;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private readonly ShoreActivity live=new();

        private void DrawLiveTable(Rect panel)
        {
            var sim=game.Sim;
            float x=panel.x+37,y=panel.y+128;
            string hint="People includes the Shaman. The limit affects births. Point at a symbol for progress.";
            void Label(float offset,float width,string text,Color ink,bool left=false)=>
                paint.Label(new Rect(x+offset,y,width,43),text,17,ink,left?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter);
            Label(46,123,"Tribe",Shine,true);
            Label(169,90,"Control",Shine);
            Label(264,128,"People / cap",Shine);
            Label(392,140,"Shaman",Shine);
            Label(532,192,"Build & repair",Shine);
            Label(724,158,"Training",Shine);
            Label(882,264,"Charging",Shine);
            y+=45;

            for(int i=0;i<ShoreRules.Seats;i++)
            {
                if(!Room.Rules[i].Active)continue;
                var tribe=(Tribe)i;
                live.Read(sim,tribe);
                bool gone=sim.TribeDefeated(tribe);
                Box(new Rect(x,y,1146,43),Fade(Shell,.53f));
                ClanMask(new Vector2(x+24,y+22),31,Room.Rules[i].Clan);
                Label(46,123,TribalName(tribe),ShoreInk(i),true);
                Label(169,90,sim.StewardOf(tribe).ToString(),Silver);
                Label(264,128,gone?"–":live.People+" / "+live.Capacity,
                    gone?Ash:live.People>=live.Capacity?Shine:White);
                Label(392,140,live.Shaman,gone?Ash:White);
                if(!gone)
                {
                    DrawWork(x+532,y,192,live.Projects,false,ref hint);
                    DrawWork(x+724,y,158,live.Schools,true,ref hint);
                    int n=live.Charges.Count;
                    if(n==0)Label(882,264,"–",Ash);
                    for(int j=0;j<n;j++)
                    {
                        var (model,ready,fraction)=live.Charges[j];
                        var box=LiveCell(x+882,y,264,j,n);
                        if(DrawProgress(box,CoastArt.Rune(model),fraction,false))
                            hint=SpellTitle(model)+"    ·    "+ready+" ready    ·    "+Mathf.FloorToInt(fraction*100)+"% toward the next cast";
                    }
                }
                SpectatorVisit(new Rect(x,y,1146,43),tribe);
                y+=47;
            }
            paint.Label(new Rect(x,panel.yMax-126,1146,41),hint,16,Silver,TextAnchor.MiddleLeft);
        }

        private static Rect LiveCell(float x,float y,float width,int j,int n)
        {
            float step=Mathf.Min(42,width/n);
            return new Rect(x+(width-step*n)*.5f+step*j,y,step,43);
        }

        private void DrawWork(float x,float y,float width,List<DwellingSite> sites,bool school,ref string hint)
        {
            int n=sites.Count;
            if(n==0)paint.Label(new Rect(x,y,width,43),"–",17,Ash);
            // A raid can damage every roof in a village at once.
            // Keep the symbols legible and count the remaining sites.
            int slots=Mathf.FloorToInt(width/31);
            int shown=n>slots?slots-1:n;
            for(int j=0;j<shown;j++)
            {
                var hut=sites[j];
                Rect cell=LiveCell(x,y,width,j,Mathf.Min(slots,n));
                if(school)
                {
                    int role=(int)hut.TrainingRole.Value;
                    int mana=hut.Construction.TrainingMana;
                    if(DrawProgress(cell,27+role,(float)mana/hut.TrainingCost,true))
                        hint=(role==4?"Priest":Roles[role])+"    ·    "+mana+" / "+hut.TrainingCost+" training mana";
                }
                else
                {
                    int model=hut.IsHouse?1:hut.IsBoatyard?13:hut.IsBalloonHut?15:hut.Model;
                    int needed=hut.Walls?.MaxWood??hut.Construction.RequiredWood;
                    if(DrawProgress(cell,3+PlanSlot(model),(float)hut.Wood/Mathf.Max(1,needed),false))
                        hint=hut.Name+"    ·    "+hut.Wood+" / "+needed+" wood    ·    "+hut.WorkerCount+" assigned";
                }
            }
            if(n>shown)paint.Label(LiveCell(x,y,width,shown,slots),"+"+(n-shown),16,Silver);
        }

        private static bool DrawProgress(Rect cell,int mark,float fraction,bool person)
        {
            bool hover=cell.Contains(HudPointer);
            if(hover)Box(cell,Fade(Shine,.16f));
            var icon=cell;
            icon.height-=5;
            float size=Mathf.Min(cell.width-3,32);
            if(person)CoastArt.Seal(Centre(icon.center,size),mark,Color.white);
            else Stamp(icon,mark,size,true,hover?1:.88f);
            var bar=new Rect(cell.x+3,cell.yMax-6,cell.width-6,4);
            Box(bar,Obsidian);
            bar.width*=Mathf.Clamp01(fraction);
            if(bar.width>=1)Box(bar,Shine);
            return hover;
        }
    }
}
