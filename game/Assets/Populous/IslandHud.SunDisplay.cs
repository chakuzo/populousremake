using UnityEngine;
using static PopulousRemake.SunPaint;
using Option = PopulousRemake.SunDisplay.Option;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private void DrawSunDisplay(float x,float y)
        {
            var video=game.Video;
            int width=Screen.width,height=Screen.height;
            var r=SunWindow(x,y,568,667,"Display",width+" \u00d7 "+height+"     \u00b7     "+
                Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value)+" Hz");
            void Set(Option option,int delta=1) =>
                video.Set(option,delta,game.Rig,IslandSession.BackgroundFrameRate);
            void Name(float top,string label) =>
                paint.Label(new Rect(r.x+37,r.y+top,209,45),label,18,White,TextAnchor.MiddleLeft);
            void Choice(float offset,string label,string text,Option option,bool active=true)
            {
                Name(offset,label);
                float left=r.xMax-307,top=r.y+offset;
                if(SunKey(new Rect(left,top,44,45),"\u2039",false,active,27))Set(option,-1);
                var row=new Rect(left+48,top,178,45);
                if(Hot(row) && active) Tint(row,paint.Glint,Fade(Gilt,.16f));
                paint.Label(row,text,18,active?Shine:Ash);
                if(Click(row,active) || SunKey(new Rect(left+230,top,44,45),"\u203a",false,active,27))Set(option);
            }
            Name(133,"Window mode    [F11]");
            if(SunKey(new Rect(r.xMax-307,r.y+133,274,45),Screen.fullScreen?"Borderless":"Windowed",
                Screen.fullScreen,video.CanResize,18))video.Resize();
            Choice(191,"Frame limit",video.Timing,Option.FrameRate);
            SunDivider(x,r.y+257,242);
            Choice(278,"3D resolution",video.Scale+"%",Option.Resolution,video.CanScale);
            Choice(334,"Anti-aliasing",video.Filter,Option.Smoothing);
            Choice(390,"Shadows",video.Quality,Option.Shadows);
            Name(446,"Light bloom");
            if(SunKey(new Rect(r.xMax-175,r.y+446,142,45),video.Bloom?"On":"Off",video.Bloom,true,18))
                Set(Option.Glow);
            var help=new Rect(r.x+29,r.y+511,r.width-58,49);
            paint.Label(help,"Lower the 3D resolution for smoother play.\nThe interface stays at full resolution.",16,Silver);
            if(SunKey(new Rect(r.x+32,r.yMax-80,190,48),"Back",false,true,18))BackFromSystemMenu();
            if(SunKey(new Rect(r.xMax-286,r.yMax-80,254,48),"Reset graphics",false,true,18))Set(Option.Reset);
        }
    }
}
