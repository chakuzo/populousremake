using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        // Occupied towers carry a pale plume. Keep it distinct from a
        // damaged roof's heavy black smoke and extinguish it with the hearth.
        private void VillageLife()
        {
            var sites=sim.Dwellings;
            for(int i=0;i<sites.Count;i++)
            {
                var site=sites[i];
                if(site.Renewing(sim.TickNumber))
                {
                    RenewalDust(site,i);
                    if(site.TrimTurn<0 || now-site.TrimTurn<15)continue;
                }
                int model=island.DisplayModel(site);
                if(model is not (2 or 3 or 4 or 5 or 8 or 17) || site.Stage!=4 || site.Walls==null ||
                    site.Dismantling || now-site.Walls.BurnStartTurn<140)continue;
                if(model==4 && site.Garrison==null || site.IsHouse && site.ResidentCount==0)continue;
                var frame=island.VillageFrame(i,site.Construction);
                if(!frame)continue;
                var pivot=frame.position;
                if(!InView(pivot+Y*1.25f,.37f))continue;
                int seed=site.X*13+site.Z*41;
                switch(model)
                {
                    case 5:
                        var chimney=frame.TransformPoint(IslandCraft.TempleVent);
                        if(!Sightline.AboveCut(pivot,chimney))HearthSmoke(chimney,false,seed+13);
                        for(int side=-1;side<=1;side+=2)
                        {
                            Vector3 bowl=frame.TransformPoint(IslandCraft.TempleFire(side));
                            if(!Sightline.AboveCut(pivot,bowl))Brazier(bowl,.383f,seed+side);
                        }
                        break;
                    case 8:
                        for(int side=-1;side<=1;side+=2)
                        {
                            var fire=frame.TransformPoint(IslandCraft.GateFire(side));
                            if(Sightline.AboveCut(pivot,fire))continue;
                            Brazier(fire,.455f,seed+side);
                            FireTrail(fire,seed+side);
                        }
                        break;
                    case 17:
                        Brazier(pivot+Y*.211f,.323f,seed);
                        break;
                    default:
                        bool tower=model==4;
                        var p=frame.TransformPoint(tower?IslandCraft.TowerFlue:IslandCraft.HomeFlue(model));
                        if(!Sightline.AboveCut(pivot,p))HearthSmoke(p,tower,seed);
                        break;
                }
            }
        }

        private void RenewalDust(DwellingSite site,int index)
        {
            var frame=island.VillageFrame(index,site.Construction);
            if(!frame || !InView(frame.position+Y,.42f))return;
            float lift=now-site.RenewalTurn;
            float thatch=site.ThatchTurn<0?-100:now-site.ThatchTurn;
            if(lift>17 && (thatch<4 || thatch>20))return;
            int seed=site.X+site.Z*137;
            for(int i=0;i<6;i++)
            {
                float beat=(lift<18?lift-2:thatch-5)-Noise(seed+i)*6.3f;
                if(beat<=0 || beat>8)continue;
                var r=Radial(i*1.0472f+.29f);
                var edge=frame.TransformPoint(new Vector3(r.x*.887f,.804f,r.z*.786f+.203f));
                if(!Sightline.AboveCut(frame.position,edge))
                    Dust(edge,beat,seed+37*i,lift<18?.245f:.146f,false);
            }
        }

        private void FireTrail(Vector3 source,int seed)
        {
            Glow(source+Y*.143f,.641f,Flame,.464f+.132f*Sin(now*.68f),0,.16f);
            for(int j=0;j<9;j++)
            {
                float t=Repeat(now*.039f+seed*.49f+j/9f,1);
                var p=source+Y*(.17f+t*1.18f)+Vector3.right*(t*t*.31f)+Radial(17*t+seed)*.035f;
                Glow(p,.117f+t*.321f,new Color(.185f,.124f,.122f),Sin(PI*t)*.206f,4,.9f);
                Glow(p+Radial(j*2.41f+now*.15f)*.146f,.011f,Sun,Fade(t)*1.2f,1);
            }
        }

        private void HearthSmoke(Vector3 source,bool tower,int seed)
        {
            float scale=tower?1.09f:.79f;
            var tint=tower?new Color(1,.973f,.857f):new Color(.77f,.739f,.695f);
            var drift=new Vector3(.515f,.024f,.213f);
            for(int i=0;i<7;i++)
            {
                float phase=Repeat(now*.026f+Noise(seed)+i/7f,1);
                float w=scale*(.079f+.227f*phase);
                var p=source+scale*(Y*(.058f+.936f*phase)+drift*(phase*phase)+
                    right*(.087f*phase*Sin(now*.149f+phase*6.6f+seed)));
                float power=Sin(PI*Sqrt(phase))*(tower?.817f:.396f);
                var colour=Color.Lerp(new Color(.329f,.287f,.325f),tint,SmoothStep(0,1,phase*2.7f));
                Tile(p,right*w,up*(w*1.285f),colour,power,9+.547f*Noise(seed+i),1);
            }
        }

        private void Brazier(Vector3 p,float size,int seed)
        {
            float heat=.68f+.16f*Sin(.74f*now+seed)+.1f*Sin(.921f*now+seed*.41f);
            Glow(p+Y*(size*.217f),size*1.168f,new Color(1,.241f,.016f),heat*.69f);
            // Low opaque coals sit in the bowl. Taller transparent tongues
            // curl independently above them, without adding particle systems.
            for(int i=-1;i<=1;i++)
            {
                float beat=now*.741f+seed*.517f+i*2.31f;
                var centre=p-forward*(size*.209f)+right*(size*i*.181f);
                var rise=Y*(size*((i==0?.748f:.51f)+.097f*Sin(beat)));
                rise+=right*(size*(.085f*Cos(beat*.583f)-i*.102f));
                Tile(centre+rise*.692f,right*(size*(i==0?.304f:.214f)),rise,
                    Flame,i==0?.92f:.689f,8.03f+.687f*Noise(i+seed),.66f);
            }
            Glow(p+Y*(.251f*size)-forward*(size*.312f),size*.493f,Sun,heat*.996f);
            for(int i=0;i<5;i++)
            {
                float t=Repeat(now*(.036f+.027f*Noise(i+seed))+.2f*i+Noise(seed),1);
                var centre=p+size*(Radial(i*2.555f+seed)*(.45f+.316f*t)+
                    Y*(.14f+t*1.127f)+right*(.229f*t*Sin(.32f*now+i*2.71f)));
                Ray(centre,centre+Y*(.076f*size),.018f*size,.004f*size,Sun,Sin(PI*t)*1.15f,0);
            }
        }
    }
}
