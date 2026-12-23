using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        internal IReadOnlyList<(Transform Transform,Vector2 Cell,int Start,int Sink,int Owner)> Pillars=>scenery.pillars;
    }

    public sealed partial class IslandSession
    {
        internal Vector3 FoundingTip(Tribe tribe)
        {
            var origin=Sim.Shores.Map.Camp(Sim.Shores[tribe].Start);
            var foot=WorldPoint(origin.x,origin.z);
            var leader=Sim.LeaderOf(tribe);
            var view=tribe==Sim.Viewer ? followers[0] : null;
            if(!view)
                for(int i=0;i<Sim.OtherPeople.Count;i++)
                    if(Sim.OtherPeople[i]==leader){view=enemyViews[i];break;}
            return view && view.Founding && view.StaffPoint(view.GroundPosition,out var top) ?
                top : foot+Vector3.up*.37f;
        }
    }

    internal sealed partial class SunMagic
    {
        // A spark leaves the staff, spirals around one neutral figure and
        // dissolves into the tribe colour as the next spark reaches its mark.
        private void JoinCircle(SimUnit unit,PopulousCharacterView view)
        {
            var foot=view.GroundPosition;
            float age=now-unit.FoundingTurn;
            if(age < -7 || age>13 || !InView(foot,.09f) || unit.InterruptedOpeningRitual || !unit.IsAlive)return;
            Color hue=IslandHud.TribeInk(sim.BannerFor(unit.Tribe));
            var heart=foot+Y*.26f;
            if(age<2)
            {
                Vector3 top=game.FoundingTip(unit.Tribe);
                Vector3 side=Vector3.Cross(Y,heart-top).normalized;
                Vector3 Arc(float t)=>Vector3.Lerp(top,heart,t)+(Y*.38f+side*.23f)*Sin(PI*t);
                float travel=(age+7)/7;
                for(int j=0;j<10;j++)
                {
                    float t=travel-j*.042f;
                    if(t<=0 || t>1)continue;
                    var spark=Arc(t);
                    float k=1-j*.092f;
                    Ray(spark,Arc(Max(0,t-.048f)),.034f*k,.026f*k,j<2?Milk:hue,.92f*k,.84f*k);
                    if(j==0)
                    {
                        Glow(spark,.24f,hue,.85f);
                        Star(spark,.095f,Milk,1,now*.15f);
                    }
                }
            }
            float flash=Out((age+2)/2)*Fade(age/5);
            float mist=Out((age+3)/3)*Fade((age-2)/11);
            if(mist<=0)return;
            Shine(heart-forward*.085f,.68f,hue,.87f*mist);
            Glow(heart-forward*.13f,.325f,Milk,flash,1);
            var baseAt=foot+Y*.024f;
            Circle(baseAt,.135f+.295f*Out((age+2)/12),.026f,hue,.88f*mist);
            for(int j=0;j<18;j++)
            {
                float t=(age+2-Noise(j+347)*6)/9;
                if(t<0 || t>1)continue;
                float a=2.4f*j+t*4.67f;
                var swirl=Radial(a)*(.11f+.116f*Sin(PI*t));
                var chip=baseAt+swirl+Y*(t*.84f);
                Glow(chip,.036f,j%3==0?Milk:hue,Sin(PI*t)*1.12f,1);
            }
        }

        // Follow the actual head of the staff. Only the Shaman's part of the
        // performance stops on an order, the island still finishes waking.
        private void FoundingStaff(PopulousCharacterView view)
        {
            if(now<3 || !view.StaffPoint(view.GroundPosition,out var top) || !InView(top))return;
            float first=SmoothStep(0,1,InverseLerp(3,13,now))*Fade((now-15)/10);
            float last=SmoothStep(0,1,InverseLerp(26,37,now))*Fade((now-48)/5);
            float k=(first+last)*(.855f+.145f*Cos((now-14)*1.21f));
            float scale=Lerp(1,.637f,InverseLerp(1,3,game.Rig.ZoomScale));
            Glow(top,.364f*scale,Sun,.95f*k);
            Glow(top-forward*.012f,.074f*scale,Milk,1.34f*k,1);
            Star(top-forward*.024f,scale*(.182f+.174f*first),Milk,1.4f*k,now*.13f);
            for(int i=0;i<9;i++)
            {
                float t=Repeat(.133f*now+Noise(i+114),1);
                float a=i*2.397f+2.58f*t;
                var p=top+Radial(a)*(.185f*(1-t))+Y*((t-1)*.295f);
                float brightness=Sin(t*PI)*k;
                Glow(p,.035f*scale,Milk,.96f*brightness,1);
            }
        }

        private void LightTheCourt()
        {
            var stones=island.Pillars;
            for(int i=0;i<stones.Count;i++)
            {
                var stone=stones[i];
                float age=now-stone.Start;
                if(age>26 || (!sim.IsFourTribeMatch && age<0))continue;
                var baseAt=Ground(stone.Cell.x,stone.Cell.y);
                if(!InView(baseAt,.42f))continue;
                var hue=sim.OnShores?IslandHud.TribeInk(sim.BannerFor((Tribe)stone.Owner)):stone.Owner switch { 1=>Flame,2=>Sun,3=>Slime,_=>Ice };
                if(sim.IsFourTribeMatch)
                {
                    // The heading of the carving matches the inlaid point of
                    // the sun. Trace that path outwards with a curved spark.
                    float a=(7-i%8)*PI*.25f;
                    var d=new Vector3(Round(3*Sin(a)),0,Round(3*Cos(a)));
                    var home=Project(baseAt-d);
                    if(age<4)ToPillar(home,baseAt,stone.Start,hue);
                }
                if(age>=0 && stone.Transform.gameObject.activeSelf)
                    CrownStone(baseAt,stone.Transform.position+Y*1.081f,age,hue,i);
            }
        }


        private void ToPillar(Vector3 home,Vector3 stone,int start,Color hue)
        {
            float time=now-start;
            float u=(time+11)/12;
            if(u<=0)return;
            float bright=Out(u*6)*Fade((u-1)*4);
            var delta=stone-home;
            var cross=Vector3.Cross(Y,delta).normalized;
            Vector3 Arch(float t)
            {
                float wave=Sin(PI*t);
                Vector3 p=home+delta*t+cross*(.285f*wave);
                p.y+=.091f+.52f*wave;
                return p;
            }
            float f=Clamp01(u);
            var p=Arch(f);
            Glow(p,.204f,Sun,.824f*bright);
            Glow(p,.052f,Milk,1.1f*bright,1);
            Star(p,.181f,Milk,bright,.51f*now);
            for(int i=1;i<=9;i++)
            {
                float v=Max(0,u-i*.043f);
                if(v>=1)continue;
                var q=Arch(v);
                float k=1-i/10f;
                if((p-q).sqrMagnitude>.000001f)
                {
                    Ray(p,q,.024f*k,.022f*k,Milk,bright*k);
                    Ray(p,q,.084f*k,.072f*k,hue,bright*k*.45f);
                }
                p=q;
                if(v==0)break;
            }
        }

        private void CrownStone(Vector3 foot,Vector3 cap,float age,Color hue,int i)
        {
            float energy=Out(age/3)*Fade((age-6)/8);
            if(energy>0)
            {
                if(age>1)Dust(foot,age-1,79*i,.43f,false);
                Circle(foot,.159f+.285f*Out(age/11),.022f,Sun,.76f*energy,true,0,Tau,0,21);
                for(int j=0;j<5;j++)
                {
                    float t=(age-j*.74f)/9;
                    if(t<=0 || t>=1)continue;
                    var a=Radial(j*2.4f+i+2.7f*t);
                    var chip=foot+a*(.217f+.185f*Out(t))+Y*(.137f+t*(1.81f-t));
                    Ray(chip,chip-Y*.121f,.018f,.004f,Milk,Fade(t),0);
                }
            }
            float flash=Out((age-6)/6)*Fade((age-15)/11);
            if(flash<=0)return;
            float pulse=flash*Exp(-Pow((age-15)*.4f,2));
            Glow(cap,.42f,hue,.575f*flash);
            Glow(cap,.189f,Milk,.624f*flash);
            Star(cap,.175f+.27f*pulse,Milk,flash*.49f+pulse,.053f*age);
            if(pulse>.01f)Ray(cap,cap+Y*.526f,.053f,.014f,hue,pulse*.64f,0);
        }
    }
}
