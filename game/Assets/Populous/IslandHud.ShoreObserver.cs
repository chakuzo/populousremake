using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private enum ReportPage { Battle, Training, Spells, Spies, Live }
        private ReportPage reportPage;
        private static readonly string[] reportTabs={"Battle","Training","Spells","Spies","Live"};
        private static readonly string[] trainingColumns={
            "Wild", "Warriors", "Fire Warriors", "Priests", "Spies", "Converted", "First raid", "Raids"
        };
        private static readonly string[] spyColumns={
            "Visits", "Challenged", "Missed", "Spies trained", "Torches", "Fires"
        };

        // Only an observer has access to a live breakdown of every tribe.
        // Keep it inside the existing statistics view, clear of the battlefield.
        private void DrawReportTabs(Rect panel)
        {
            float x=panel.x+37,y=panel.yMax-77;
            for(int i=0;i<reportTabs.Length;i++)
                if(SunKey(new Rect(x+153*i,y,143,46),reportTabs[i],(int)reportPage==i,true,17))
                    reportPage=(ReportPage)i;
            if(SunKey(new Rect(panel.xMax-245,y,210,46),"Close   [F5]",true,true,17))ShowLevelStatus=false;
        }

        private void DrawObservationTable(Rect panel)
        {
            if(reportPage==ReportPage.Live){DrawLiveTable(panel);return;}
            var sim=game.Sim;
            bool magic=reportPage==ReportPage.Spells,training=reportPage==ReportPage.Training;
            var titles=training?trainingColumns:spyColumns;
            float x=panel.x+37,y=panel.y+128;
            const float start=264;
            int columns=magic?CoastRunes.Length+1:titles.Length;
            float step=(1146-start)/columns;
            var point=HudPointer;
            string hint=magic?"Casts spent since the opening. Point at a column to identify the spell.":
                training?"Wild counts wild recruits. Training counts graduates. Converted counts new followers gained by preaching.":
                "Visits and challenges show the watch at home and on patrol. Torches and fires show the work of each tribe’s own Spies.";

            void Label(float offset,float width,string word,Color ink,bool left=false)=>
                paint.Label(new Rect(x+offset,y,width,43),word,17,ink,left?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter);
            Label(46,123,"Tribe",Shine,true);
            Label(169,90,"Control",Shine);
            int Spell(int j)=>j==CoastRunes.Length?9:CoastRunes[j];
            int hover=magic && point.y>=y && point.y<y+421 ? Mathf.FloorToInt((point.x-x-start)/step):-1;
            for(int j=0;j<columns;j++)
            {
                float left=start+j*step;
                if(!magic){Label(left,step,titles[j],Shine);continue;}
                if(j==hover)
                {
                    Box(new Rect(x+left,y,step,421),Fade(Shine,.12f));
                    hint=SpellTitle(Spell(j))+"    ·    Casts spent by each tribe since the opening.";
                }
                Stamp(new Rect(x+left,y,step,43),CoastArt.Rune(Spell(j)),31,true,j==hover?1:.82f);
            }
            y+=45;
            for(int i=0;i<ShoreRules.Seats;i++)
            {
                if(!Room.Rules[i].Active)continue;
                var tribe=(Tribe)i;
                var record=Room.Observations[i];
                Box(new Rect(x,y,1146,43),Fade(Shell,.53f));
                ClanMask(new Vector2(x+24,y+22),31,Room.Rules[i].Clan);
                Label(46,123,TribalName(tribe),ShoreInk(i),true);
                Label(169,90,sim.StewardOf(tribe).ToString(),Silver);
                void Count(int j,int value,bool highlight=false)=>
                    Label(start+step*j,step,value==0?"–":value.ToString(),value==0?Ash:highlight?Shine:White);
                if(magic)
                {
                    for(int j=0;j<columns;j++)Count(j,record.Paid[Spell(j)],j==hover);
                }
                else if(training)
                {
                    Count(0,record.Wild);
                    for(int j=1;j<=4;j++)Count(j,record.Trained[j+1]);
                    int converts=0;
                    foreach(int n in record.Preached)converts+=n;
                    Count(5,converts);
                    var raid=sim.StrategyOf(tribe);
                    Label(start+step*6,step,raid.started>0?ClockTime(raid.started):"–",raid.started>0?Shine:Ash);
                    Count(7,raid.attacks);
                }
                else
                {
                    Count(0,record.Inspected);
                    Count(1,record.Challenged);
                    Count(2,record.Inspected-record.Challenged);
                    Count(3,record.Trained[(int)UnitRole.Spy]);
                    Count(4,record.Torches);
                    Count(5,record.Ignitions,true);
                }
                SpectatorVisit(new Rect(x,y,1146,43),tribe);
                y+=47;
            }
            paint.Label(new Rect(x,panel.yMax-126,1146,41),hint,16,Silver,TextAnchor.MiddleLeft);
        }
    }
}
