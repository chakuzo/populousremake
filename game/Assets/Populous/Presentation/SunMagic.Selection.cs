using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private DwellingSite markedSite;
        private Rect foundation;
        private float markedAt;
        private int markedOrientation,markedModel;
        private static readonly Color SelectionGold=new(1,.69f,.19f);
        private static readonly Color SelectionLight=new(1,.94f,.66f);

        private void SelectedFoundation()
        {
            var site=game.InspectedSettlement;
            if(site==null || game.CameraOnly)
            {
                markedSite=null;
                return;
            }
            if(markedSite!=site || markedOrientation!=site.Orientation || markedModel!=site.Model)
            {
                markedAt=Time.unscaledTime;
                markedSite=site;
                markedModel=site.Model;
                markedOrientation=site.Orientation;
                MeasureFootprint(site);
            }
            Vector3 centre=Ground(site.X,site.Z);
            if(!InView(centre,.5f))return;
            float spring=1-Out((Time.unscaledTime-markedAt)/.22f);
            float margin=.08f+spring*.18f;
            float thick=Clamp(Vector3.Distance(lens.transform.position,centre)*.0038f,.024f,.078f);
            var here=foundation;
            here.xMin-=margin;here.xMax+=margin;
            here.yMin-=margin;here.yMax+=margin;

            // Follow the terrain along each side so a stepped foundation,
            // a dock or a later landscape change does not bury the marker.
            for(int i=0;i<4;i++)
            {
                bool left=i==0 || i==3,near=i<2;
                var corner=Project(centre+new Vector3(left?here.xMin:here.xMax,0,near?here.yMin:here.yMax),.08f);
                var direction=i switch {0=>Vector3.right,1=>Vector3.forward,2=>Vector3.left,_=>Vector3.back};
                float span=(i&1)==0?here.width:here.height;
                int steps=Max(8,CeilToInt(span*6));
                var a=corner;
                for(int j=1;j<=steps;j++)
                {
                    var b=Project(corner+direction*(span*j/steps),.08f);
                    bool tip=j<=steps*.24f || j>steps*.76f;
                    float w=tip?thick:.45f*thick;
                    Ray(a,b,w*1.63f,w*1.63f,Coal,.79f,hard:true,absorb:1);
                    Ray(a,b,w,w,tip?SelectionLight:SelectionGold,tip?.99f:.68f,hard:true);
                    a=b;
                }
                Glow(corner,.135f+spring*.15f,SelectionGold,.52f+spring*.35f);
            }
        }

        private void MeasureFootprint(DwellingSite site)
        {
            float x=0,z=0,xMax=0,zMax=0;
            BuildingPlots.VisitFootprint(site.Model,site.Orientation,(u,v)=>
            {
                x=Min(x,u);xMax=Max(xMax,u);
                z=Min(z,v);zMax=Max(zMax,v);
            });
            float pad=site.Model==4?.88f:.52f;
            foundation=Rect.MinMaxRect(x-pad,z-pad,xMax+pad,zMax+pad);
        }
    }
}
