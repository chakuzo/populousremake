using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        internal readonly Sprite[] ConvertSparkles = new Sprite[16];

        private void LoadConvertArt(OriginalSpriteBank source)
        {
            for (int i=0;i<ConvertSparkles.Length;i++)
            {
                var tile=source.GetTile(1288+i);
                ConvertSparkles[i]=MakeSprite(TilePixels(source,tile),tile.Width,tile.Height,
                    new Vector2(.5f,.5f),PixelsPerCell,"Convert sparkle "+i);
            }
        }

        internal const int RecruitFlashTicks = 5;
        internal readonly Sprite[] RecruitFlash = new Sprite[RecruitFlashTicks * 4];

        // A narrow flare opens above the shoulders, then separates into five
        // embers. Shared by both character renderers and independent of the HUD.
        private void CreateRecruitFlash()
        {
            const int size = 48;
            for (int frame=0; frame<RecruitFlash.Length; frame++)
            {
                var pixels=new Color32[size*size];
                float t=(frame+.5f)/RecruitFlash.Length;
                float light=Mathf.Clamp01(.45f+t*5) * (1-Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.16f)*1.45f)));
                float spread=1-(1-t)*(1-t);
                var flecks=new Vector2[5];
                for (int n=0;n<flecks.Length;n++)
                {
                    float a=(n-2)*.77f+.11f;
                    float length=spread*(n%2==0 ? 20 : 14);
                    flecks[n]=new Vector2(Mathf.Sin(a)*length,Mathf.Cos(a)*length+4*t-5*t*t);
                }
                for (int i=0; i<pixels.Length; i++)
                {
                    var p=new Vector2(i%size-23.5f, i/size-23.5f);
                    float x=Mathf.Abs(p.x), y=Mathf.Abs(p.y);
                    float ray=Mathf.Min(.12f*y+x,.16f*x+y);
                    float core=Mathf.Max(1-p.magnitude/7,1-ray/2.65f);
                    float glow=Mathf.Clamp01(1-p.magnitude/16);
                    float intensity=light*(Mathf.Max(0,core)*1.7f+.48f*glow*glow);
                    foreach (var fleck in flecks)
                    {
                        var d=p-fleck;
                        float spark=1-Mathf.Abs(d.x)*.52f-Mathf.Abs(d.y)*.32f;
                        intensity=Mathf.Max(intensity,spark*(1-t*t)*1.6f);
                    }
                    var colour=Color.Lerp(new Color(1,.41f,.05f),new Color(1,1,.87f),Mathf.Clamp01(intensity));
                    colour.a=Mathf.Clamp01(intensity*1.28f);
                    pixels[i]=colour;
                }
                RecruitFlash[frame]=MakeSprite(pixels,size,size,new Vector2(.5f,.5f),PixelsPerCell,"Recruitment "+frame);
            }
        }

        private void DisposeConvertArt()
        {
            foreach (var s in RecruitFlash)
                if (s!=null) DestroySprite(s);
            foreach (var s in ConvertSparkles)
                if (s!=null) DestroySprite(s);
        }
    }
}
