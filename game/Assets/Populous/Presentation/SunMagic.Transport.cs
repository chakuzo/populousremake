using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private void DrawTransport()
        {
            for(int i=0;i<sim.Angels.Count;i++)
                Dragon(sim.Angels[i]);
            for(int i=0;i<sim.Boats.Count;i++)
            {
                var hull=sim.Boats[i];
                if(hull.Gone) continue;
                float t=game.RenderTurnFraction;
                float x=hull.PreviousX+GridRoutes.Delta(hull.PreviousX,hull.X,game.Map.Size)*t;
                float z=hull.PreviousZ+GridRoutes.Delta(hull.PreviousZ,hull.Z,game.Map.Size)*t;
                Vector3 p=Ground(x,z);
                if(!InView(p,.27f))continue;
                if(hull.IsBalloon)
                {
                    var flame=p+Y*(Lerp(hull.PreviousAirHeight,hull.AirHeight,t)*WorldMap.HeightScale+1.124f);
                    Glow(flame,.54f,Flame,.71f+.19f*Sin(now*1.12f));
                    Tile(p+Y*.073f,Vector3.right*.86f,Vector3.forward*.76f,new Color(.024f,.038f,.056f),.39f,4,1);
                }
                else if(!hull.Stranded && !hull.IsThrown)
                {
                    var f=new Vector3(hull.FacingX,0,hull.FacingZ).normalized;
                    var side=Vector3.Cross(f,Y);
                    bool moving=hull.Route!=null;
                    for(int j=-1;j<=1;j+=2)
                    {
                        Vector3 prev=default;
                        for(int k=0;k<=22;k++)
                        {
                            float a=k/22f,b=Repeat(a-now*.069f,1);
                            var q=Project(p+side*j*(.18f+(.61f+(moving?.53f:0))*a+.052f*Sin(17*b))+
                                f*(1.19f-a*(moving?3.71f:2.36f)),.075f);
                            float strength=(moving?.76f:.23f)*Sin(PI*a);
                            if(k>0) Ray(prev,q,.079f,.087f,Salt,strength);
                            if(k%3==0) Glow(q+Y*(b*.067f),.127f,Salt,strength*Fade(b),4);
                            prev=q;
                        }
                    }
                }
            }
        }
    }
}
