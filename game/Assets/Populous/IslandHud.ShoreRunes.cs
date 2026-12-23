using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private static string TotemReward(int model)=>model==EightShores.Angel ? "Death Angel" : "Volcano";

        internal void VisitTotem(int model)
        {
            var head=game.Sim.Shrine(model);
            if(head==null || head.Depleted)return;
            game.StopCameraFollow();
            game.CancelTargeting();
            game.Rig.VisitLocation(new Vector2Int(head.X,head.Z));
        }

        private void DrawShoreRune(Rect r,int id)
        {
            var sim=game.Sim;
            var head=sim.Shrine(id);
            if(head==null)return;
            bool yours=sim.Claimed(sim.Viewer,id);
            bool held=sim.SpellShots(id)>0;
            bool armed=game.Targeting && game.ArmedSpell==(IslandSpell)id;
            bool available=!head.Depleted && !head.RewardPending;
            bool selectable=!sim.SkirmishEnded && (held?sim.MyShaman.IsAlive:available);
            if(!QueryHit(r,SpellArticle((IslandSpell)id)) && Click(r,selectable,armed?ButtonNote.Off:ButtonNote.On))
            {
                if(held)game.ChooseSpell((IslandSpell)id,false);
                else VisitTotem(id);
            }
            if(!Painting)return;
            float side=Mathf.Min(r.width,r.height);
            var ink=held?White:available?Bone:Ash;
            CoastArt.Seal(r,armed?50:51,yours?Tone(0xbfcbd1):Color.white);
            var face=In(r,side*.087f);
            if(yours)
            {
                Box(face,held?Tone(0x69747c,.88f):Tone(0x28323a,.83f));
                CoastArt.Seal(Centre(r.center,side*.62f),CoastArt.Rune(id),held?White:Fade(Ash,.62f));
                CoastArt.Seal(Centre(new Vector2(r.center.x,r.y+side*.15f),side*.123f),held?52:55,Color.white);
            }
            else
            {
                Box(face,Tone(0x251a16,available?.23f:.65f));
                paint.Label(face,"?",side*.61f,ink,TextAnchor.MiddleCenter,true);
                var p=new Vector2(r.center.x,r.yMax-side*.16f);
                if(available)paint.Jewel(p,side*.13f,id==EightShores.Angel?Mana:Fire);
            }
            if(armed || Hot(r))Rim(In(r,2),held?White:Shine,1.7f);
            ReadyFlash(r,id,held?1:0);
            if(!Hot(r))return;
            string reward=TotemReward(id);
            int seconds=Mathf.CeilToInt((head.ReturnTurn-sim.TickNumber)/(float)CurrentTurnsPerSecond);
            string returnTime=seconds>0?$"Totem returns in {seconds/60}:{seconds%60:00}.":"";
            if(held)Tip(r,reward+"    ·    One use",SpellTips[id],
                available?"Spend this cast before praying again.":returnTime);
            else if(available)
            {
                seconds=Mathf.CeilToInt(IslandSimulation.TotemPulses(id)*4f/CurrentTurnsPerSecond);
                Tip(r,reward+" totem",$"One cast. At least three voices. Six take {seconds/60}:{seconds%60:00}.",
                    sim.Shores.Map.BoatTotems?"Boat landings only. Allies can help.":"Allies can help. Enemies interrupt prayer.");
            }
            else if(head.RewardPending)Tip(r,reward,"The totem is releasing its power.");
            else if(yours)Tip(r,reward+"    ·    Spent",returnTime);
            else Tip(r,reward+"    ·    Claimed",TribalName(head.RewardOwner)+" took this cast.",returnTime);
        }
    }
}
