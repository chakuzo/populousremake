using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private void DrawSunSettings(float x,float y)
        {
            bool showArt=!AtTitle && Room==null;
            bool full=AtTitle || game.Sim.IsFourTribeMatch;
            float pointerRow=full?showArt?542:498:454;
            var r=SunWindow(x,y,559,pointerRow+165,"Settings");
            ShortcutButton(r);
            int Adjust(int level,float top,string key,int min=0,int max=100)
            {
                paint.Label(new Rect(r.x+36,top,141,40),key,17,White,TextAnchor.MiddleLeft);
                if(SunKey(new Rect(r.x+173,top,40,40),"\u2212",false,level>min,21))level=Mathf.Max(min,level-10);
                if(SunKey(new Rect(r.xMax-132,top,40,40),"+",false,level<max,21))level=Mathf.Min(max,level+10);
                var slider=new Rect(r.x+231,top+3,r.width-381,34);
                level=Mathf.RoundToInt(GUI.HorizontalSlider(slider,level,min,max,GUIStyle.none,GUIStyle.none));
                float t=Mathf.InverseLerp(min,max,level);
                var bar=new Rect(slider.x,slider.center.y-3,slider.width,6);
                Box(bar,Shell);
                Box(new Rect(bar.x,bar.y,bar.width*t,6),Gilt);
                paint.Jewel(new Vector2(bar.x+t*bar.width,bar.center.y),16,Hot(slider)?White:Shine);
                paint.Label(new Rect(r.xMax-88,top,56,40),level+"%",16,Silver,TextAnchor.MiddleRight);
                return level;
            }
            bool Toggle(float offset,string title,bool active)
            {
                float top=r.y+offset;
                paint.Label(new Rect(r.x+36,top,300,42),title,17,White,TextAnchor.MiddleLeft);
                return SunKey(new Rect(r.xMax-149,top,117,42),active?"On":"Off",active,true,17);
            }
            int master=Adjust(game.MasterVolume,r.y+91,"Master volume");
            int music=Adjust(game.MusicVolume,r.y+138,"Music volume");
            int effects=Adjust(game.EffectsVolume,r.y+185,"Sound effects");
            if(master!=game.MasterVolume)game.SetMasterVolume(master);
            if(music!=game.MusicVolume)game.SetMusicVolume(music);
            if(effects!=game.EffectsVolume)game.SetEffectsVolume(effects);
            if(Toggle(231,"Play music",game.MusicEnabled))game.SetMusicEnabled(!game.MusicEnabled);
            SunDivider(x,r.y+291,222);
            var camera=game.Rig;
            bool edges=camera?.EdgeScrolling??IslandCamera.SavedEdgeScroll;
            if(Toggle(311,"Scroll at screen edges",edges))edges=!edges;
            int speed=Adjust(camera?.ScrollSpeed??IslandCamera.SavedSpeed,r.y+360,"Camera speed",40,200);
            IslandCamera.ConfigureScroll(camera,edges,speed);
            if(full)
                IslandCamera.ConfigureShake(camera,Adjust(camera?.ShakeStrength??IslandCamera.SavedShake,r.y+409,"Camera shake"));
            if(full && Toggle(457,"Cast when in range",game.AutoCastSpells))
                game.ToggleAutoCastSpells();
            if(showArt && Toggle(full?504:409,"3D characters    [F6]",game.ModelledSkirmish))game.ToggleSkirmishArt();
            paint.Label(new Rect(r.x+36,r.y+pointerRow+9,102,51),"Pointer",17,White,TextAnchor.MiddleLeft);
            for(int slot=0;slot<IslandPointer.Designs.Length;slot++)
            {
                int i=(slot+IslandPointer.Designs.Length-1)%IslandPointer.Designs.Length;
                var choice=new Rect(r.x+115+slot*82,r.y+pointerRow,80,66);
                bool selected=IslandPointer.Design==i;
                Box(choice,selected?Tone(0x633b1c):Shell);
                Rim(choice,selected||Hot(choice)?Shine:Metal,selected?2:1);
                IslandPointer.Preview(new Rect(choice.x+18,choice.y+1,44,44),i);
                paint.Label(new Rect(choice.x,choice.y+43,choice.width,19),IslandPointer.Designs[i],13,selected?Shine:White);
                if(Click(choice))IslandPointer.SetDesign(i);
            }
            if(SunKey(new Rect(r.x+30,r.yMax-80,143,48),"Back",false,true,18))BackFromSystemMenu();
            if(SunKey(new Rect(r.x+185,r.yMax-80,162,48),"Display",false,game.Video!=null,18))
                systemPage=SystemPage.Display;
            if(SunKey(new Rect(r.xMax-200,r.yMax-80,170,48),"Controls",true,true,18))
            {
                ShowControls=true;
                systemPage=SystemPage.Controls;
            }
        }

        private void DrawSunControls(float x,float y)
        {
            var r=SunWindow(x,y,626,695,"Controls");
            ShortcutButton(r);
            bool full=AtTitle || game.Sim.IsFourTribeMatch;
            int n=0;
            void Row(string action,string control)
            {
                float top=r.y+89+n*(full?29:30);
                if((n++&1)==0) Box(new Rect(r.x+27,top,r.width-54,30),Tone(0x263450,.39f));
                paint.Label(new Rect(r.x+40,top,307,32),action,16,White,TextAnchor.MiddleLeft);
                paint.Label(new Rect(r.xMax-293,top,253,32),control,16,Shine,TextAnchor.MiddleRight);
            }
            Row("Select people","Left-click or drag");
            Row("Same role / edit selection","Double-click  /  Shift + click or drag");
            Row(full?"Order now or queue next":"Move, work, worship or attack",full?"Right-click   /   Shift + right-click":"Right-click");
            if(full)Row("Attack move","A, then right-click");
            Row(full?"Stop  /  hold position":"Stop selected people",full?"S  /  H":"S");
            Row("Move camera  /  zoom","Screen edges  /  wheel");
            Row("Rotate and tilt","Arrow keys  /  Q, E to turn");
            Row("Rotate  /  drag the land","Middle-drag  /  Shift + middle");
            Row("Choose a plan and rotate it","B  /  Space");
            if(full)
            {
                Row("Group people or a building","Ctrl + 1–6   /   double-tap to jump");
                Row("Activate or focus mana charging","Right-click  /  Ctrl + right-click");
                Row("World view, guide, statistics","Enter   /   F1   /   F5");
                if(AtTitle || Room!=null)Row("Save a solo or hosted match","Esc, then Save match");
                else Row("Quicksave and quickload","F9  /  F8");
            }
            else
            {
                Row("Centre and follow","Space");
                Row("Find a person","Tab  /  R");
                Row("Land Bridge / Lightning",(Binding(12)??"Unbound")+"   /   "+(Binding(3)??"Unbound"));
                Row("Inspect route","Hold T");
            }
            Row("Roster, pause or menu","R   /   P   /   Esc");
            Row("Camera only / borderless","F10  /  F11");
            SunDivider(x,r.y+534,244);
            if(AtTitle)
                paint.Label(new Rect(r.x+31,r.y+548,r.width-62,54),"Use Spell keys to change casting shortcuts.",17,Silver);
            else paint.Label(new Rect(r.x+35,r.y+554,180,41),"Camera bookmarks",17,White,TextAnchor.MiddleLeft);
            for(int i=0;!AtTitle && i<CameraViewKeys.Length;i++)
            {
                float left=r.x+210+i*128;
                if(SunKey(new Rect(left,r.y+554,120,41),"Set  "+CameraViewKeys[i],false,true,16))
                {
                    game.SaveCameraView(i);
                    CloseDialogs();
                    return;
                }
                bool stored=game.HasCameraView(i);
                if(SunKey(new Rect(left,r.y+610,120,45),stored?"Go  "+CameraViewKeys[i]:"Empty",stored,stored,16)
                    && game.RecallCameraView(i))
                {
                    CloseDialogs();
                    return;
                }
            }
            if(SunKey(new Rect(r.x+35,r.y+610,153,46),"Back",false,true,18))
            {
                if(!BackFromSystemMenu())ShowControls=false;
            }
        }
    }
}
