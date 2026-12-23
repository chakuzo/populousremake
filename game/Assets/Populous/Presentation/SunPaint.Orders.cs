using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal enum OrderIcon { Find,Advance,Stop,Guard,Dismiss,Exit,Guide,Rally,Patrol }

    internal sealed partial class SunPaint
    {
        private readonly Texture2D orders=Resources.Load<Texture2D>("SunEdicts");

        internal void OrderSeal(Rect r,OrderIcon icon,string label,string shortcut,float heat,bool pressed,
            bool enabled,bool selected)
        {
            if(!Painting)return;
            Plate(r,heat,pressed,!enabled,selected);
            var center=r.center;
            center.y-=10;
            if(pressed)center.y+=1.75f;
            float light=selected?1:enabled?.43f+.49f*heat:0;
            var aura=icon switch
            {
                OrderIcon.Find=>Tone(0x22986b),
                OrderIcon.Stop=>Tone(0xc34321),
                OrderIcon.Guard=>Tone(0x307df7),
                _=>Tone(0x167fbe)
            };
            Tint(Centre(center,62),Falloff,Fade(aura,light*.82f));
            float size=pressed?40:44+heat*3.5f;
            int i=(int)icon;
            var image=new Rect(i%3*418+3,i/3*418+3,412,412);
            var dst=Centre(center,size);
            var shade=dst;
            shade.y+=2;
            Place(orders,shade,image,1254,1254,Tone(0x00040b,.83f));
            var colour=enabled?Color.Lerp(Tone(0xf9f2e2),Color.white,heat):Tone(0x99a6b5,.78f);
            Place(orders,dst,image,1254,1254,colour);
            if(!string.IsNullOrEmpty(shortcut))
            {
                var cap=new Rect(r.x+2,r.y+2,15,16);
                Tint(cap,keycap,enabled?Color.white:Ash);
                Label(cap,shortcut,12,enabled?White:Ash);
            }
            var name=new Rect(r.x,center.y+17,r.width,23);
            Label(name,label,15,enabled?selected||heat>.45f?Shine:White:Ash);
        }
    }
}
