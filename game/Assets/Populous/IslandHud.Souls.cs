using UnityEngine;
using static UnityEngine.Mathf;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private void DrawSoulTransfers(float w)
        {
            if(!Painting || DialogOpen || game.CameraOnly)return;
            float now=game.Sim.TickNumber+game.RenderTurnFraction;
            var viewer=game.Sim.Viewer;
            ReportRow featured=null;
            foreach(var row in reports)
            {
                if(now-row.Item.Turn>=25)break;
                if(row.Item.Kind!=IslandEvent.Shaman)continue;
                if(row.Item.Owner==viewer){featured=row;break;}
                if(row.Item.Victor==viewer && featured==null)featured=row;
            }

            float s=RailScale;
            var centre=new Vector2((w+RailEdge)*.5f,125*s);
            if(featured!=null)
            {
                var item=featured.Item;
                float age=now-item.Turn;
                bool own=item.Owner==viewer;
                var hue=ChartInk(item.Owner);
                var flare=own?Fire:Shine;
                float bloom=SmoothStep(0,1,age/3)*Clamp01(1-(age-14)/7);
                float flash=Max(Clamp01(1-Abs(age-2)/4),Clamp01(1-Abs(age-13)/4));
                Tint(Centre(centre,428*s),paint.Falloff,Fade(Obsidian,.84f*bloom));
                Tint(new Rect(centre.x-294*s,centre.y-57*s,588*s,114*s),paint.Glint,Fade(hue,.68f*bloom));
                Tint(new Rect(centre.x-387*s,centre.y-3*s,774*s,6*s),paint.Glint,Fade(flare,.96f*flash));
                paint.BrokenSeal(Centre(centre,229*s),game.Sim.BannerFor(item.Owner),hue,age,own);
                for(int i=0;i<46;i++)
                {
                    float scatter=Repeat(i*.618f,1);
                    float u=(age-1-9*scatter)/(8+6*scatter);
                    if(u<=0 || u>=1)continue;
                    float phase=i*2.39996f+u*(.16f+.33f*scatter);
                    float span=(59+71*u*(1.58f-scatter))*s;
                    var d=new Vector2(Cos(phase)*1.19f,Sin(phase));
                    var p=centre+d*span;
                    float a=Sin(PI*u);
                    Line(p-d*s*(4+12*scatter),p,Fade(hue,a),s*1.8f);
                    Tint(Centre(p,s*(3+6*scatter)),paint.Gem,Fade(i%3==0?flare:White,a));
                }
            }

            foreach(var row in reports)
            {
                var item=row.Item;
                float age=now-item.Turn;
                if(age>=51)break;
                if(item.Kind!=IslandEvent.Shaman || age<0)continue;
                ColourFlight(item,age,centre,item.Owner==viewer || item.Victor==viewer);
            }
        }

        private void SoulPulse(Vector2 p,Color hue,float u,float scale)
        {
            if(u<0 || u>=1)return;
            float power=1-u;
            Tint(Centre(p,scale*(22+78*u)),paint.Circle,Fade(hue,power));
            Tint(Centre(p,99*scale),paint.Falloff,Fade(hue,power));
            Tint(Centre(p,30*scale),paint.Falloff,Fade(White,power));
            Tint(new Rect(p.x-61*scale,p.y-3*scale,122*scale,6*scale),paint.Glint,Fade(White,power));
        }

        private void ColourFlight(IslandReport item,float age,Vector2 centre,bool personal)
        {
            float s=RailScale;
            var from=ReportFlag(item.Owner).center;
            var colour=ChartInk(item.Owner);
            SoulPulse(from,colour,age/13,s*(personal?1:.68f));
            if(personal)
            {
                SoulArc(from,centre,colour,colour,new Vector2(-66,-104)*s,age,10,26,1);
                if(!item.Victor.HasValue)
                {
                    // Accidents disperse. Never suggest a transfer to a rival.
                    if(age>11 && age<30)
                    {
                        for(int i=0;i<42;i++)
                        {
                            float t=(age-11-Repeat(i*.46f,1)*7)/12;
                            if(t<=0 || t>=1)continue;
                            float phase=i*2.39996f+.35f*t;
                            Vector2 spark=centre+new Vector2(Cos(phase)*(28+111*t),Sin(phase)*(30+43*t)-71*t)*s;
                            Tint(Centre(spark,14*s),paint.Falloff,Fade(colour,1-t));
                            Tint(Centre(spark,6*s),paint.Gem,Fade(White,Sin(t*PI)));
                        }
                    }
                    return;
                }
            }
            if(item.Victor is not Tribe victor)return;
            var to=ReportFlag(victor).center;
            var target=ChartInk(victor);
            if(!personal)
            {
                // Adjacent flags still need a distinct start and destination.
                SoulArc(from,to,colour,target,new Vector2(129,57)*s,age-1,14,24,.68f);
                SoulPulse(to,target,(age-15)/14,s*.7f);
                return;
            }
            SoulArc(centre,to,colour,target,new Vector2(49,134)*s,age-11,17,73,1.32f);
            SoulPulse(to,target,(age-28)/14,s);
            if(victor==game.Sim.Viewer && item.Mana>0 && !Spectating)
            {
                // Land on the pending award jewel. The bar itself only
                // lights on turns when an actual installment is used.
                var jewel=Rail(182,297,0,0).center;
                SoulArc(to,jewel,target,Mana,new Vector2(66,6)*s,age-30,9,27,.68f);
                SoulPulse(jewel,Mana,(age-39)/12,s);
            }
        }

        private void SoulArc(Vector2 from,Vector2 to,Color hue,Color target,Vector2 lift,
            float elapsed,float travel,int count,float strength)
        {
            if(elapsed<=0 || elapsed>travel*1.62f)return;
            float s=RailScale;
            for(int i=0;i<count;i++)
            {
                float onset=Repeat(i*.618034f,1);
                float drift=Repeat(i*.41421f,1);
                float t=(elapsed/travel-.48f*onset)/(.91f+drift*.21f);
                if(t<=0 || t>=1)continue;
                float u=Lerp(t,SmoothStep(0,1,t),.3f);
                float arch=Sin(PI*u);
                var tangent=(to-from)+lift*(PI*Cos(PI*u));
                var p=Vector2.Lerp(from,to,u)+lift*arch;
                float twist=i*2.39996f+8.75f*t;
                p+=new Vector2(Cos(twist),Sin(twist))*((6+drift*25)*s*arch*strength);
                var ink=Color.Lerp(hue,target,SmoothStep(0,1,(t-.65f)/.35f));
                float f=Clamp01(arch*4);
                float size=(4+4*drift)*s*strength;
                Line(p-tangent*(.037f*f),p,Fade(ink,.75f*f),size*.32f);
                Tint(Centre(p,size*3.8f),paint.Falloff,Fade(ink,.83f*f));
                Tint(Centre(p,size),paint.Gem,Fade(Color.Lerp(ink,White,.24f+drift*.65f),f));
                if((i&7)==0)
                {
                    Tint(new Rect(p.x-16*s,p.y-1.5f*s,32*s,3*s),paint.Glint,Fade(White,f));
                    Tint(Centre(p,4*s),paint.Disk,Fade(White,f));
                }
            }
        }
    }
}
