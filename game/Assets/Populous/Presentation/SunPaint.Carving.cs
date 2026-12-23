using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunPaint
    {
        // A broad cut catches the light on the upper left. A second, narrow
        // bevel faces into the glass. These are reusable masks, not a separate
        // texture or a material instance per ability.
        private Texture2D socket, button, crown, keycap, lozenge, marker, refusal, padlock;
        private readonly Texture2D[] arrows=new Texture2D[4];
        private Texture2D Carve(int w, int h, System.Func<float,float,Color> sample)
        {
            var t=new Texture2D(w,h,TextureFormat.RGBA32,true)
            {
                name="Carved brass",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            var p=new Color32[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
                p[(h-y-1)*w+x]=sample((x+.5f)/w,(y+.5f)/h);
            t.SetPixels32(p);
            t.Apply(true,true);
            owned.Add(t);
            return t;
        }

        private static float Notch(float x,float y,float cut)
            => Min(Min(x,y),(x+y-cut)*.707107f);

        private void CarveControls()
        {
            var black=Tone(0x03060c);
            var edge=Tone(0x281b13);
            var cream=Tone(0xfff4ce);
            var dark=Tone(0x503728);
            var metal=Tone(0xc68c48);
            var warm=Tone(0xffd77f);
            padlock=Carve(88,88,(u,v)=>
            {
                float x=Abs(u-.5f),y=v-.36f;
                float arch=Abs(Sqrt(x*x+Min(y,0)*Min(y,0))-.231f)-.067f;
                if(y>=.14f)arch=1;
                float plate=Notch(.389f-x,.241f-Abs(v-.663f),.082f);
                if(plate>=0)
                {
                    if(x*x+(v-.614f)*(v-.614f)<.009f || x<.047f && v>.61f && v<.792f)return black;
                    if(plate<.039f)return v<.54f?cream:metal;
                    return Color.Lerp(cream,metal,v-.226f);
                }
                if(arch<0)return Color.Lerp(cream,metal,v);
                if(arch<.057f || plate>-.059f)return black;
                return Color.clear;
            });
            socket=Carve(128,128,(u,v)=>
            {
                float x=Min(u,1-u)*50,y=Min(v,1-v)*50;
                float d=Notch(x,y,4.5f);
                bool corner=x+y<7;
                float incidence=corner ? (v<.5f?.9f:.5f) :
                    x<y ? (u<.5f?.72f:.24f):(v<.5f?.94f:.34f);
                float sparkle=Pow(Abs(Sin((u+v)*4.9f+.3f)),15)*.55f;
                float illum=Clamp01(incidence+sparkle*.4f);
                var c=Color.Lerp(Color.Lerp(dark,metal,Min(1,illum*1.7f)),cream,Clamp01(illum*1.7f-.65f));
                if(d<.48f)return black;
                if(d<1.72f)return c;
                if(d<2.38f)return edge;
                if(d<2.99f)return Color.Lerp(dark,warm,(1-incidence)*.8f);
                // Small repoussee corners, fading into the artwork.
                if(x+y<9.4f)return Color.Lerp(edge,cream,Clamp01(.92f-(x+y-7.85f)*.7f));
                return Fade(black,.63f*Pow(Clamp01(1-(d-3)*.17f),2));
            });
            button=Carve(236,88,(u,v)=>
            {
                float x=Min(u,1-u)*118,y=Min(v,1-v)*44;
                float d=Notch(x,y,7);
                float light=x+y<12 ? (v<.5f?.8f:.38f) : x<y ? (u<.5f?.58f:.35f) : v<.5f?.89f:.41f;
                light+=.09f*Cos(16*u-1.2f)+.04f*Sin(34*v);
                if(d<.25f)return Fade(black,Clamp01((d+3)/3));
                if(d<.96f)return black;
                if(d<2.43f)return Color.Lerp(Color.Lerp(dark,warm,light),cream,Pow(Clamp01(light),6));
                if(d<3.5f)return black;
                if(d<4.45f)return Color.Lerp(dark,metal,.68f*(1-light));
                float ripple=.023f*Sin(52*u+7*v)*Sin(19*u-39*v);
                float t=Clamp01(.9f-v+ripple - .16f*Abs(2*u-1));
                var c=Color.Lerp(Tone(0x0c111b),Tone(0x29405c),t);
                if(d<6)c=Color.Lerp(c,White,.23f*light);
                return c;
            });
            crown=Carve(120,58,(u,v)=>
            {
                float x=Min(u,1-u)*60, y=Min(v,1-v)*29;
                float d=Notch(x,y,4.1f);
                if(d<.1f)return Color.clear;
                if(d<.75f)return Fade(Shine,.7f);
                if(d<1.7f)return Fade(black,.98f);
                return Color.Lerp(Tone(0x233245),black,v);
            });
            keycap=Carve(64,64,(u,v)=>
            {
                float d=Notch(1-u,1-v,.26f);
                if(d<=0)return Color.clear;
                if(d<.062f)return Fade(Gilt,.84f);
                return Fade(black,.89f);
            });
            lozenge=Carve(80,80,(u,v)=>
            {
                float x=(u-.5f)*23, y=(v-.5f)*23;
                float d=Sqrt(x*x+y*y);
                if(d>11)return Fade(black,Clamp01((11.5f-d)*2));
                if(d>9.67f)return Color.Lerp(metal,cream,.48f+.47f*Sin(Atan2(y,x)*3));
                return Color.Lerp(Tone(0x2d251f),black,v);
            });
            for(int quadrant=0;quadrant<4;quadrant++)
            {
                int side=quadrant;
                arrows[quadrant]=Carve(88,88,(u,v)=>
                {
                    float x=(u-.5f)*24,y=(v-.5f)*24;
                    float back=side switch {0=>x,1=>y,2=>-x,_=>-y};
                    float span=Abs((side&1)==0?y:x);
                    float height=back+5.5f-.77f*span;
                    float d=Max(Max(-height,height-(6.6f-.29f*span)),span-8.15f);
                    if(d>0)return Fade(black,Clamp01(2.25f-d));
                    float highlight=Pow(Clamp01(1-height*.27f),2);
                    var body=Color.Lerp(Tone(0x98c99b),Color.white,.92f-.082f*span);
                    if(height>3.7f-.15f*span)body*=.81f;
                    body.a=1;
                    return Color.Lerp(body,Color.white,highlight);
                });
            }
            refusal=Carve(128,128,(u,v)=>
            {
                float x=Abs(u-.5f)*32,y=Abs(v-.5f)*32;
                float d=Max(Abs(x-y)*.7071f-2.35f,(x+y-19)*.7071f);
                if(d>0)return Fade(black,Clamp01(2.2f-d));
                return Color.Lerp(Tone(0xbbb5ac),Color.white,Clamp01(-d));
            });
            marker=Carve(128,64,(u,v)=>
            {
                var x=Abs(u-.5f)*36;
                float d=Abs(11*v-8.4f+x*.57f);
                var c=d<.9f ? cream:d<2.1f ? metal:black;
                c.a=Clamp01((3-d)*1.5f)*Clamp01((14-x-6*v)*.85f);
                return c;
            });
        }

        internal void Bevel(Rect area, Color tint)
        {
            if(Painting) Tint(area,socket,tint);
        }

        internal void Plate(Rect r, float warmth, bool pressed, bool muted, bool lit)
        {
            if(!Painting)return;
            var tint=muted ? new Color(.59f,.65f,.73f) : Color.Lerp(new Color(.84f,.85f,.89f),Color.white,warmth);
            float cap=Min(r.width*.48f,r.height*.46f);
            Place(button,new Rect(r.x,r.y,cap,r.height),new Rect(0,0,40,88),236,88,tint);
            Place(button,new Rect(r.x+cap,r.y,r.width-2*cap,r.height),new Rect(40,0,156,88),236,88,tint);
            Place(button,new Rect(r.xMax-cap,r.y,cap,r.height),new Rect(196,0,40,88),236,88,tint);
            if(muted)return;
            var inside=In(r,Max(3,r.height*.112f));
            if(lit || warmth>.01f)
            {
                var glow=lit ? Tone(0xd6892b,.57f+warmth*.21f):Tone(0x368ca5,.67f*warmth);
                Tint(inside,Shade,glow);
                Tint(new Rect(r.x,r.y-1,r.width,5),Glint,Fade(White,.3f+warmth*.65f));
                Tint(new Rect(r.x,r.yMax-5,r.width,6),Glint,Fade(lit?Shine:Mana,lit?.98f:warmth));
            }
            if(pressed) Box(inside,Tone(0x070b15,.46f));
        }

        internal void LockAbility(Rect r,bool hot)
        {
            var point=new Vector2(r.xMax-11,r.yMax-11);
            Tint(Centre(point,24),lozenge,White);
            Tint(Centre(point,18),padlock,hot?White:Tone(0xd3d7dc));
        }

        private readonly System.Collections.Generic.Dictionary<string,(string modifier,string letter)> keyLines=new();
        internal void Keymark(Rect r, string key)
        {
            bool chord=key.Length>1;
            if(chord && GUI.matrix.m00<.73f)
            {
                // Stack the two keys at the smallest scale so they don't
                // compete with the cast count for the same line of pixels.
                var cap=new Rect(r.x+.5f,r.y+1,26,30);
                Tint(cap,keycap,Color.white);
                if(!keyLines.TryGetValue(key,out var lines))
                {
                    lines=(key.Substring(0,key.Length-2),key.Substring(key.Length-1));
                    keyLines.Add(key,lines);
                }
                Label(new Rect(cap.x,cap.y-1,26,17),lines.modifier,10,White);
                Label(new Rect(cap.x,cap.y+12,24,17),lines.letter,12,White);
                return;
            }
            var corner=new Rect(r.x+1,r.y+1,chord?key.Length>6?32:29:16,17);
            Tint(corner,keycap,Color.white);
            Label(new Rect(corner.x-.5f,corner.y-.85f,corner.width-.6f,16),key,chord?key.Length>6?9:10:12,White);
        }
        internal void Stock(Vector2 p,int value,float size=21)
        {
            Tint(Centre(p,size),lozenge,Color.white);
            Label(Centre(p,size-1),value.ToString(),value>9?12:14,White);
        }
        internal void Counter(Rect r,int value,Color ink)
        {
            Tint(r,crown,Color.white);
            Label(r,value.ToString(),14,ink);
        }
        internal void Arrow(Vector2 p,int side,float size,Color tint)
            => Tint(new Rect(p.x-size*.5f,p.y-size*.38f,size,size*.76f),arrows[side],tint);
        internal void Refused(Vector2 p,float size,Color tint)
            => Tint(Centre(p,size),refusal,tint);
        internal void Chevron(Vector2 p,float width,Color tint)
            => Tint(new Rect(p.x-width/2,p.y-width*.25f,width,width*.5f),marker,tint);
    }
}
