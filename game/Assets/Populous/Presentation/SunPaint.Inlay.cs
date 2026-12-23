using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class SunPaint
    {
        internal readonly Texture2D Aurum,Dais;
        private static readonly Rect GoldTile=new(15,632,587,573), GoldRing=new(1,0,623,630),
            Tablet=new(632,22,603,575), Crest=new(603,631,649,589);
        private static void Place(Texture2D t,Rect area,Rect pixels,float w,float h,Color tint)
        {
            if(!Painting || !t || area.width<=0 || area.height<=0)return;
            var previous=GUI.color;
            GUI.color=tint;
            // Round shared slice boundaries once in target pixel space. Otherwise a
            // half-pixel panel position can leave a line of sky between slices.
            float scale=GUI.matrix.m00;
            if(scale>.1f)area=Rect.MinMaxRect(Mathf.Round(area.xMin*scale)/scale,Mathf.Round(area.yMin*scale)/scale,
                Mathf.Round(area.xMax*scale)/scale,Mathf.Round(area.yMax*scale)/scale);
            GUI.DrawTextureWithTexCoords(area,t,new Rect(pixels.x/w,1-pixels.yMax/h,pixels.width/w,pixels.height/h));
            GUI.color=previous;
        }
        private void Relic(Rect r,Rect cell,Color tint) => Place(Aurum,r,cell,1254,1254,tint);
        internal void Setting(Rect r,Color tint) => Relic(r,GoldTile,tint);
        internal void Dial(Rect r) => Relic(r,GoldRing,Color.white);
        internal void Emblem(Rect r) => Relic(r,Crest,Color.white);
        internal void Enamel(Rect r,Color tint) => Relic(r,new Rect(714,113,432,372),tint);

        internal void Plaque(Rect r,float corner=22,bool selected=false,bool muted=false)
        {
            if(!Painting) return;
            var a=Tablet;
            float bevel=Mathf.Min(corner,Mathf.Min(r.width,r.height)*.47f);
            var hue=selected?Color.white:muted?new Color(.53f,.62f,.7f):new Color(.84f,.84f,.88f);
            for(int i=0;i<3;i++)for(int j=0;j<3;j++)
            {
                float fromX=i==0?a.x:i==1?a.x+71:a.xMax-71;
                float fromY=j==0?a.y:j==1?a.y+71:a.yMax-71;
                var src=new Rect(fromX,fromY,i==1?a.width-142:71,j==1?a.height-142:71);
                float x=i==0?r.x:i==1?r.x+bevel:r.xMax-bevel;
                float y=j==0?r.y:j==1?r.y+bevel:r.yMax-bevel;
                var dst=new Rect(x,y,i==1?r.width-2*bevel:bevel,j==1?r.height-2*bevel:bevel);
                Relic(dst,src,hue);
            }
            if(selected) Tint(new Rect(r.x+4,r.yMax-7,r.width-8,8),Glint,Shine);
        }

        internal void Frieze(Rect r,Color? tint=null)
        {
            float edge=Mathf.Min(r.height*1.09f,r.width*.31f);
            var c=tint??Color.white;
            Place(Dais,new Rect(r.x,r.y,edge,r.height),new Rect(4,226,252,241),2172,724,c);
            Place(Dais,new Rect(r.x+edge,r.y,r.width-2*edge,r.height),new Rect(256,226,1660,241),2172,724,c);
            Place(Dais,new Rect(r.xMax-edge,r.y,edge,r.height),new Rect(1916,226,252,241),2172,724,c);
        }

        internal void Court(Rect deck)
        {
            var frame=new Rect(deck.center.x-606,deck.y-43,1212,233);
            Place(Dais,frame,new Rect(2,225,2168,241),2172,724,Color.white);
            for (int i=-1;i<=1;i+=2)
            {
                var x=deck.center.x+i*(deck.width*.5f+4f);
                var line=new Rect(x-.8f,deck.y+26,1.6f,deck.height-53);
                Box(line,Fade(Gilt,.63f));
                Jewel(new Vector2(x,line.y),6,Gilt);
                Jewel(new Vector2(x,line.yMax),6,Gilt);
            }
            Tint(new Rect(deck.x-23,deck.y,deck.width+46,13),Glint,Fade(Shine,.75f));
        }

        internal void CrestIcon(Rect r,int index,float brightness,bool ready=false)
        {
            Art(In(r,.105f*r.width),Faces,index,brightness);
            Setting(r,ready ? Color.white : new Color(.72f,.74f,.79f));
        }
        internal void Orb(Vector2 point,float size,Color hue)
        {
            Tint(Centre(point,size+6),Falloff,Fade(hue,.74f));
            Tint(Centre(point,size+3),Disk,Obsidian);
            Tint(Centre(point,size),Disk,hue);
            Tint(Centre(point-new Vector2(size*.135f,size*.183f),size*.32f),Disk,Fade(White,.83f));
            Tint(Centre(point,size+1),Edge,Gilt);
        }
    }
}
