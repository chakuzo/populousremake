using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private readonly List<SimUnit> prayingPeople=new();

        private bool heldHeadPrayer;

        private bool HeadPrayerBounds(StoneHead head,WorshipSite site,out Rect box)
        {
            box=default;
            if (head==null || head.Depleted) return false;
            var tip=game.StoneHeadScreenTip(site);
            if (tip.z<=0 || tip.x<PixelWidth || tip.x>=Screen.width || tip.y<0 || tip.y>=Screen.height) return false;
            float p=1/Scale;
            int width=10+head.RequiredWorshippers*17;
            box=new Rect(Mathf.Round(tip.x-width*.5f)*p,(Mathf.Round(Screen.height-tip.y)-62)*p,width*p,28*p);
            return true;
        }

        private bool HeadPrayerContains(Vector2 point)
        {
            if (DialogOpen || WorldView || point.x<InfernoWidth ||
                !HeadPrayerBounds(game.Sim.FirestormHead,WorshipSite.Firestorm,out var box) || !box.Contains(point)) return false;
            game.Sim.FirestormHead.GetLocalWorshippers(prayingPeople);
            return heldHeadPrayer || prayingPeople.Count>0 || game.PointedStoneHead==WorshipSite.Firestorm;
        }

        private void DrawHeadPrayer(StoneHead head,WorshipSite site)
        {
            if (!HeadPrayerBounds(head,site,out Rect box)) { heldHeadPrayer=false; return; }
            head.GetLocalWorshippers(prayingPeople);
            if (prayingPeople.Count==0 && game.PointedStoneHead!=site &&
                !(heldHeadPrayer && box.Contains(Event.current.mousePosition))) { heldHeadPrayer=false; return; }
            heldHeadPrayer=true;
            float p=1/Scale,left=PixelWidth;
            int width=Mathf.RoundToInt(box.width/p);
            box.x-=left*p;
            GUI.BeginGroup(new Rect(left*p,0,(Screen.width-left)*p,Screen.height*p));
            DrawInfoTether(box,p);
            Rect Part(int x,int y,int w,int h) => new Rect(box.x+x*p,box.y+y*p,w*p,h*p);
            var prayerGauge=Part(0,0,6,28);
            DrawAmberPanel(prayerGauge,p);
            SetBuildingControlHint(prayerGauge,866);
            DrawAmberPanel(Part(6,0,width-6,28),p);
            int progress=Mathf.FloorToInt(26*Mathf.Clamp01((float)head.Progress/head.Threshold));
            if (progress>0) Fill(Part(1,27-progress,4,progress),new Color32(255,37,0,255));
            for (int i=0;i<head.RequiredWorshippers;i++)
            {
                var person=i<prayingPeople.Count ? prayingPeople[i] : null;
                var face=person!=null ? game.Art.PanelTile(OccupantTile(person.Role)) : game.Art.EmptyWorshipper;
                if (face) GUI.DrawTexture(Part(7+i*17,1,face.width,face.height),face);
                var seat=Part(7+i*17,1,17,26);
                SetBuildingControlHint(seat,859);
                if (person==null || QueryHit(seat,PersonArticle(person.Role))) continue;
                if (RightPressed(seat)) game.FocusSettlementPerson(person);
                else if (GUI.Button(seat,GUIContent.none,GUIStyle.none))
                    game.ToggleWorshippers(prayingPeople,person,Event.current.shift || Keyboard.current?.shiftKey.isPressed==true);
            }
            GUI.EndGroup();
        }

        private static void DrawAmberPanel(Rect box,float p)
        {
            // Four separate edges keep the original translucent amber face over the world.
            var light=new Color32(255,215,159,164);
            var shadow=new Color32(132,71,41,181);
            Fill(Inset(box,p),new Color32(190,140,15,191));
            Fill(new Rect(box.x,box.y,box.width-p,p),light);
            Fill(new Rect(box.x,box.y+p,p,box.height-2*p),light);
            Fill(new Rect(box.x,box.yMax-p,box.width,p),shadow);
            Fill(new Rect(box.xMax-p,box.y,p,box.height-p),shadow);
        }
    }
}
