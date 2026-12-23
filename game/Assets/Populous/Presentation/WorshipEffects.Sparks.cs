using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorshipEffects
    {
        private readonly struct Spark
        {
            internal readonly Vector2 Velocity;
            internal readonly float Start, Lifetime, Size;
            internal readonly Color Colour;

            internal Spark(System.Random random,Color colour)
            {
                float Next() => (float)random.NextDouble();
                float angle=Next()*Mathf.PI*2;
                float speed=Mathf.Sqrt(Next())*.038f;
                Velocity=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*speed;
                Start=Next()*5;
                Lifetime=8+Next()*9;
                Size=(6+Mathf.Pow(Next(),2)*42)/600f;
                Colour=colour;
            }
        }

        private static readonly Color[] SparkColours={
            new Color32(251,251,245,255),new Color32(255,55,28,255),new Color32(59,191,100,255),
            new Color32(93,97,233,255),new Color32(249,199,62,255)};
        private static readonly Spark[] DiscoveryBurst=MakeDiscoveryBurst();

        private static Spark[] MakeDiscoveryBurst()
        {
            var burst=new Spark[175];
            var random=new System.Random(4752);
            for (int i=0;i<burst.Length;i++) burst[i]=new Spark(random,SparkColours[i%SparkColours.Length]);
            return burst;
        }

        private static Texture2D CreateDiscoverySpark()
        {
            // In the software framebuffer the larger stars have a bright centre,
            // two long axial rays and two fainter diagonals. The space between rays is clear.
            const int side=33;
            var texture=new Texture2D(side,side,TextureFormat.RGBA32,false)
                {name="Discovery star",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[side*side];
            for (int y=0;y<side;y++)
            for (int x=0;x<side;x++)
            {
                float u=Mathf.Abs(x-16)/16f,v=Mathf.Abs(y-16)/16f;
                float radius=Mathf.Sqrt(u*u+v*v);
                float axis=Mathf.Exp(-Mathf.Min(u,v)*19)*Mathf.Clamp01(1-radius);
                float diagonal=Mathf.Exp(-Mathf.Abs(u-v)*23)*Mathf.Clamp01(1-radius*1.6f)*.8f;
                float core=Mathf.Exp(-radius*5.25f);
                byte alpha=(byte)(255*Mathf.Clamp01(core+Mathf.Max(axis,diagonal)));
                pixels[y*side+x]=new Color32(255,255,255,alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            return texture;
        }

        private void OnDestroy()
        {
            if (discoverySpark) Destroy(discoverySpark);
        }

        private void DrawDiscoveryBurst(WorshipSite site,float travel)
        {
            float frame=travel*30;
            if (frame>=19) return;
            var origin=FlightPoint(site,0);
            var centre=new Vector2(Screen.width*.5f,Screen.height*.5f);
            var drift=Vector2.Scale(centre-origin,new Vector2(.135f,.10f));
            foreach (var spark in DiscoveryBurst)
            {
                float age=frame-spark.Start;
                if (age<0 || age>=spark.Lifetime) continue;
                float life=age/spark.Lifetime;
                float size=Screen.height*spark.Size*Mathf.Sin(Mathf.PI*life);
                Vector2 position=origin+drift*frame+spark.Velocity*(Screen.height*age);
                GUI.color=spark.Colour;
                GUI.DrawTexture(new Rect(position.x-size*.5f,position.y-size*.5f,size,size),discoverySpark);
            }
        }

        private void DrawVaultSparks(float travel)
        {
            var spark=game.Art.LightningSparks[0]?.texture;
            if (!spark) return;
            float age=game.Sim.TickNumber+game.RenderTurnFraction-DiscoveryTurn(WorshipSite.Vault).Value;
            for (int i=0;i<38;i++)
            {
                float life=Mathf.Repeat(age/3.5f+i*.61803f,1);
                float angle=i*2.4f+Mathf.Floor(age/3.5f+i*.61803f);
                float spread=life*(.025f+i%7*.009f)*Screen.height*Enlargement(travel);
                Vector2 trail=FlightPoint(WorshipSite.Vault,Mathf.Max(0,travel-life*.17f));
                trail+=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*spread;
                float size=(1-life)*(i%6==0 ? 16 : 8)*IslandHud.Scale;
                GUI.color=SparkColours[i%SparkColours.Length];
                GUI.DrawTexture(new Rect(trail.x-size/2,trail.y-size/2,size,size),spark);
            }
        }
    }
}
