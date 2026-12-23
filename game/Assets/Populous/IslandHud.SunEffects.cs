using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        // Status is drawn in the portrait's existing caption space. Group
        // selection keeps the total and role filters. A single person gets
        // the spell art, its own timer and the matching field guide entry.
        private bool StatusIcons(Rect area,SimUnit person)
        {
            if(person==null || !person.IsAlive || !game.Sim.IsFourTribeMatch)return false;
            int end=game.Sim.HypnosisEnds(person);
            int count=(end>=0?1:0)+(person.IsInvisible?1:0)+(person.IsShielded?1:0)+
                (person.IsBloodlusted?1:0)+(person.IsGhost?1:0);
            if(count==0)return false;
            int column=0;
            bool time=area.width/count>=76;
            float advance=time?76:Mathf.Min(area.height+3,area.width/count);
            float size=Mathf.Min(advance-2,area.height);
            if(end>=0)Draw(7,end,439,"Returns to the original tribe when this expires.");
            if(person.IsShielded)Draw(19,person.ShieldEnds,1439,"Deflects enemy Blast, Swarm and Whirlwind.");
            if(person.IsInvisible)Draw(6,person.InvisibilityEnds,1439,"Hidden from enemy view until revealed.");
            if(person.IsBloodlusted)Draw(20,person.BloodlustEnds,1439,"Empowered in combat.");
            if(person.IsGhost)Draw(9,0,0,"A decoy that disappears on contact.");
            return true;

            void Draw(int spell,int expiry,int max,string hint)
            {
                var box=new Rect(area.center.x+advance*(column++-.5f*count),area.y,advance,area.height);
                var frame=Centre(new Vector2(box.x+size*.5f+1,box.center.y),size);
                QueryHit(box,SpellArticle((IslandSpell)spell));
                if(!Painting)return;
                int ticks=Mathf.Max(0,expiry-game.Sim.TickNumber);
                int secs=Mathf.CeilToInt((float)ticks/CurrentTurnsPerSecond);
                bool urgent=expiry>0 && secs<=10;
                bool hot=Hot(box);
                if(hot)Tint(In(frame,-7),paint.Falloff,Fade(Shine,.65f));
                SpellPicture(In(frame,1),spell,1);
                paint.Bevel(frame,hot?White:urgent?Fire:Shine);
                if(expiry>0)
                {
                    var bar=new Rect(frame.x+1,frame.yMax-4,frame.width-2,3);
                    Box(bar,Obsidian);
                    bar.width*=Mathf.Clamp01(ticks/(float)max);
                    Box(bar,urgent?Fire:Mana);
                }
                if(!hot && !time)return;
                string clock=expiry>0?$"{secs/60}:{secs%60:00}":"Decoy";
                if(time)paint.Label(new Rect(frame.xMax+3,box.y,box.xMax-frame.xMax-3,box.height),clock,14,urgent?Fire:White);
                if(hot)
                {
                    string help=expiry>0?clock+" remaining":"No time limit";
                    Tip(box,SpellTitle(spell),hint,help);
                }
            }
        }
    }
}
