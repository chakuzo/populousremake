using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private Texture2D compass;
        private readonly Color32[] compassPixels = new Color32[25*25];
        private int compassAngle=int.MinValue;
        private DwellingSite lastFoundBuilding;

        private static Color32 ScannerInk(Tribe tribe) => tribe switch
        {
            Tribe.Blue=>new Color32(51,63,203,255), Tribe.Dakini=>new Color32(255,37,0,255),
            Tribe.Matak=>new Color32(47,171,99,255), _=>new Color32(255,211,31,255)
        };

        private void DrawScannerCompass(Rect map)
        {
            if (Event.current.type!=EventType.Repaint) return;
            if (compass==null)
                compass=new Texture2D(25,25,TextureFormat.RGBA32,false) {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            int angle=Mathf.RoundToInt(radarHeading);
            if (angle!=compassAngle)
            {
                compassAngle=angle;
                System.Array.Clear(compassPixels,0,compassPixels.Length);
                void Pixel(int x,int y,Color32 ink) { compassPixels[(12-y)*25+12+x]=ink; }
                var blue=new Color32(43,59,155,255);
                // The native centre circle is 19 pixels across at 800x600.
                for (int y=-9;y<=9;y++)
                {
                    int x=Mathf.RoundToInt(Mathf.Sqrt(81-y*y));
                    Pixel(x,y,blue); Pixel(-x,y,blue); Pixel(y,x,blue); Pixel(y,-x,blue);
                }
                float a=(45-angle)*Mathf.Deg2Rad, cs=Mathf.Cos(a), sn=Mathf.Sin(a);
                // The white north marker touches the outside of the ring.
                for (int y=-12;y<=12;y++)
                for (int x=-12;x<=12;x++)
                {
                    int u=Mathf.RoundToInt(cs*x+sn*y)+10, v=Mathf.RoundToInt(-sn*x+cs*y)+9;
                    bool north=v switch {0=>u is 0 or 1, 1=>u>=0 && u<=4, 2=>u>=1 && u<=3,
                        3=>u is 1 or 2, 4=>u==1, _=>false};
                    if (north) Pixel(x,y,Color.white);
                }
                compass.SetPixels32(compassPixels);
                compass.Apply(false);
            }
            float size=25f*map.width/124f;
            GUI.DrawTexture(new Rect(map.center.x-size*.5f,map.center.y-size*.5f,size,size),compass);
        }

        private void DrawScannerWildmen(Rect map)
        {
            if (Event.current.type!=EventType.Repaint) return;
            float size=map.width/100;
            foreach (var p in game.Sim.Wildmen)
                if (p.IsWild && MapPoint(map,p.X,p.Z,out var pos))
                    Fill(new Rect(pos.x-size*.5f,pos.y-size*.5f,size,size),new Color32(127,119,87,255));
        }

        private void DrawEnemyFlags()
        {
            for (int i=0;i<4;i++)
            {
                var tribe=(Tribe)i;
                int count=game.TribePopulation(tribe);
                if (count==0) continue;
                var flag=PanelRect(77.6f+i%2*10,113.5f+i/2*9,10,8);
                if (flag.Contains(Event.current.mousePosition))
                {
                    worldControlHint=952;
                    flagHintTribe=tribe;
                }
                if (!QueryHit(flag,69) && GUI.Button(flag,GUIContent.none,GUIStyle.none))
                    game.DisguiseSelectedSpies(tribe);
                if (Event.current.type!=EventType.Repaint) continue;
                bool flash=game.Sim.FlashTribeIcon(tribe);
                int style=879+27*i+(tribe==game.Sim.Viewer ? 18 : flash || flag.Contains(Event.current.mousePosition) ? 9 : 0);
                game.Art.DrawRuneFrame(flag,style,Scale);
            }
        }

        private void FindBuilding(int model)
        {
            var sites=game.Sim.Dwellings;
            int start=0;
            for (int i=0;i<sites.Count;i++) if (sites[i]==lastFoundBuilding) { start=i+1; break; }
            for (int i=0;i<sites.Count;i++)
            {
                var site=sites[(start+i)%sites.Count];
                if (site.Tribe!=game.Sim.Viewer || BuildingArticle(site.Model)!=BuildingArticle(model)) continue;
                VisitMapLocation(new Vector2(site.X,site.Z));
                lastFoundBuilding=site;
                return;
            }
        }

        private void DrawChargeMeter(Rect meter)
        {
            var (income,slots,optimal,_,_)=game.Sim.SpellChargeRate();
            QueryHit(meter,76);
            if (meter.Contains(Event.current.mousePosition))
                worldControlHint=966;
            if (Event.current.type!=EventType.Repaint) return;
            game.Art.DrawRuneFrame(meter,1014,Scale);
            var inside=Inset(meter,2/Scale);
            Fill(inside,new Color32(11,15,11,255));
            int segments=Mathf.Max(1,(Mathf.RoundToInt(inside.width*Scale)+1)/2);
            int white=optimal==0 ? segments : Mathf.Clamp(Mathf.RoundToInt(segments*income/(1.8f*optimal)),0,segments);
            int green=Mathf.RoundToInt(segments*.77f);
            for (int i=0;i<segments;i++)
            {
                Color32 ink=i<white ? i>=green ? new Color32(147,243,203,255) : Color.white :
                    i>=green ? new Color32(15,71,43,255) : new Color32(47,51,47,255);
                if (slots==0 && (game.Sim.TickNumber&8)==0) ink=new Color32(255,37,0,255);
                Fill(new Rect(inside.x+i*2/Scale,inside.y,1/Scale,inside.height),ink);
            }
        }
    }

    public sealed partial class IslandSession
    {
        internal SimUnit SelectedSpy()
        {
            foreach (int index in selectedIndices)
            {
                var person=UnitAt(index);
                if (person?.Role==UnitRole.Spy && person.IsAlive && !person.IsGhost) return person;
            }
            return null;
        }

        internal void DisguiseSelectedSpies(Tribe tribe)
        {
            int first = -1, count = 0;
            foreach (int index in selectedIndices)
            {
                var person = UnitAt(index);
                if (person.Role != UnitRole.Spy || !Sim.Orders.OrderDisguise(person, tribe)) continue;
                if (first < 0) first = index;
                count++;
            }
            if (first >= 0) AcknowledgeOrder(first, UnitRole.Spy, count);
        }
    }
}
