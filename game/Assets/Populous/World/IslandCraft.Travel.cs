using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        internal Mesh Vessel(bool balloon,int tribe)
        {
            workshop=true;
            dye=Clan(tribe); braid=ClanShadow(tribe);
            dye.a=braid.a=231;
            if(balloon) SkyBoat(); else Canoe();
            return Build((balloon?"Silk balloon ":"Carved canoe ")+tribe);
        }

        private void Canoe()
        {
            for (int s=-1;s<=1;s+=2)
            {
                Vector3 Rail(float t,int layer)
                {
                    float u=Abs(t),w=.439f*(1-.883f*Pow(u,2.88f));
                    return new Vector3(s*w*(layer switch { 0=>.046f,1=>.86f,2=>.99f,_=>1 }),
                        (layer switch {0=>-.225f,1=>.123f,2=>.241f,_=>.328f})+.371f*Pow(u,5),t*1.39f);
                }
                for(int j=0;j<14;j++)
                {
                    float a=j/7f-1,b=(j+1)/7f-1;
                    Quad(Rail(a,0),Rail(b,0),Rail(b,1),Rail(a,1),Rosewood,Tone(Cedar,Rand(.87f,1.09f)));
                    Quad(Rail(a,1),Rail(b,1),Rail(b,2),Rail(a,2),Tone(Cedar,.91f),Tone(Oak,Rand(.89f,1.11f)));
                    Quad(Rail(a,2),Rail(b,2),Rail(b,3),Rail(a,3),braid,dye);
                    Beam(Rail(a,3),Rail(b,3),.025f,.025f,Brass,5,.093f,false);
                    Tri(Rail(a,3)+East*s*.012f,Rail(b,3)+East*s*.012f,
                        Rail((a+b)*.5f,2)+East*s*.014f,Gold);
                    var p=Rail(a,1)+Up*.049f;var q=Rail(b,1)+Up*.049f;
                    Quad(p,q,new Vector3(0,q.y,q.z),new Vector3(0,p.y,p.z),Tone(Oak,.94f));
                }
                var stem=North*(1.342f*s);
                Post(stem-Up*.068f,stem+Up*.785f+North*(.179f*s),.087f,Cedar);
                var tip=stem+Up*.713f+North*(.166f*s);
                Beam(tip,tip+Up*.217f+North*(.163f*s),.086f,.019f,Gold,6);
                // The gilded curl at each end is picked out against the water.
                for(int j=0;j<3;j++)
                {
                    float k=j*.069f;
                    var band=stem+Up*(.535f+k)+North*((.13f+.20f*k)*s);
                    Beam(band,band+Up*.024f+North*(.005f*s),.093f,.093f,j==1?dye:Brass,8);
                }
            }
            for(int i=-2;i<=2;i++)
            {
                var p=North*(i*VesselMotion.Spacing)+Up*(VesselMotion.Thwart-.021f);
                float width=.42f-Abs(i*i)*.017f;
                Box(p,East*width,Up*.021f,North*.093f,Oak);
                Box(p-Up*.047f,East*width,Up*.054f,North*.035f,Cedar);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var tie=p+East*((width-.059f)*sign);
                    Box(tie,East*.015f,Up*.025f,North*.099f,Brass);
                    Box(tie-East*(.024f*sign),East*.011f,Up*.024f,North*.096f,braid);
                }
            }
            Standard(-North*1.193f+Up*.282f,.833f,.491f);
        }

        private void SkyBoat()
        {
            Block(Up*.093f,.423f,.128f,.417f,.087f,Cedar);
            for(int i=0;i<4;i++)
            {
                float a=(i+.5f)*Tau/4;
                var n=Around(a);var u=Around(a+PI*.5f);
                var v=n*.523f;var w=u*.523f;
                Post(v+Up*.039f,v+Up*.601f,.049f,Cedar);
                for(int j=0;j<3;j++)
                {
                    var y=Up*(.199f+j*.096f);
                    var h=Up*.048f;
                    Quad(v+y,w+y,w+y+h*1.91f,v+y+h*1.91f,Tone(Oak,.78f),j==1?dye:Oak);
                }
                Strut(v+Up*.491f,w+Up*.491f,.043f,Brass);
                var end=n*.714f+Up*1.713f;
                Beam(v+Up*.389f,end,.019f,.018f,Gold,5);
                Beam(v+Up*.542f,v+Up*.69f,.047f,.033f,Brass,5);
            }
            var globe=Up*2.198f;
            SailBulb(globe,.909f,20);
            Beam(Up*1.147f,Up*1.298f,.222f,.28f,Brass,11);
            Beam(Up*1.049f,Up*1.156f,.151f,.182f,Window,9);
            Beam(globe+Up*.981f,globe+Up*1.121f,.153f,.056f,Gold,8);
        }
    }

}
