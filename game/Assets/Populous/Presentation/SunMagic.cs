using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // One transient mesh per island. Use sim time throughout, including trails and
    // random variation. Pausing or orbiting never re-rolls the shape of a strike.
    [DefaultExecutionOrder(80)]
    internal sealed partial class SunMagic : MonoBehaviour
    {
        private IslandSession game;
        private IslandSimulation sim;
        private Camera lens;
        private float now;
        private Vector3 right, up, forward;
        private Mesh mesh;
        private MeshRenderer surface;
        private Material ink;
        private readonly List<Vector3> vertices = new(8192);
        private readonly List<Color> colours = new(8192);
        private readonly List<Vector4> channels = new(8192);
        private readonly List<int> faces = new(12288);
        private readonly List<BlastShot> flares = new();
        private readonly List<LightningStrike> bolts = new();
        private const float Tau = PI * 2f;
        private static readonly Vector3 Y = Vector3.up;
        private static readonly Color Sun = new(1.0f,.55f,.045f);
        private static readonly Color Flame = new(1.0f,.071f,.003f);
        private static readonly Color Milk = new(1.0f,.91f,.64f);
        private static readonly Color Ice = new(.28f,.81f,1.0f);
        private static readonly Color Spark = new(.14f,.37f,1.0f);
        private static readonly Color Salt = new(.84f,.98f,1.0f);

        internal void Initialize(IslandSession session)
        {
            game = session;
            sim = session.Sim;
            lens = game.Rig.Camera;
            var ribbons = new GameObject("Spell light and particles");
            ribbons.transform.SetParent(transform, false);
            mesh = new Mesh { name="Spell light", indexFormat=IndexFormat.UInt32 };
            mesh.MarkDynamic();
            ribbons.AddComponent<MeshFilter>().sharedMesh=mesh;
            ink = new Material(Resources.Load<Shader>("SunFire")) { name="Living fire" };
            surface = ribbons.AddComponent<MeshRenderer>();
            surface.sharedMaterial=ink;
            surface.shadowCastingMode=ShadowCastingMode.Off;
            surface.receiveShadows=false;
            surface.lightProbeUsage=LightProbeUsage.Off;
            surface.enabled=false;
            sim.BlastStarted += flares.Add;
            sim.LightningStarted += bolts.Add;
            MoreSpells(true);
            ListenForFights(true);
            VillageEvents(true);
        }

        partial void MoreSpells(bool subscribe);
        partial void DrawSpells();
        partial void DrawFights();

        private void OnDestroy()
        {
            if (sim!=null)
            {
                sim.BlastStarted -= flares.Add;
                sim.LightningStarted -= bolts.Add;
                MoreSpells(false);
                ListenForFights(false);
                VillageEvents(false);
            }
            if (mesh) Destroy(mesh);
            if (ink) Destroy(ink);
        }

        private void LateUpdate()
        {
            if (!game || game.Sim!=sim || !lens || !IslandHud.Modern)
            {
                if (surface) surface.enabled=false;
                Shader.SetGlobalInteger(CountId,0);
                return;
            }
            now=sim.TickNumber+game.RenderTurnFraction;
            var eye=lens.transform;
            right=eye.right; up=eye.up; forward=eye.forward;
            vertices.Clear(); colours.Clear(); channels.Clear(); faces.Clear();
            lights=0;
            Settlement();
            if(sim.IsFourTribeMatch)SelectedFoundation();
            if(game.ModelledSkirmish)Scoop();
            DrawSpells();
            if(sim.ArmageddonActive)Eclipse();
            else DrawShrines();
            DrawFights();
            for (int i=flares.Count-1;i>=0;i--)
            {
                var shot=flares[i];
                float age=now-shot.ImpactTurn;
                if (age<16) Fireball(shot,age);
                else flares.RemoveAt(i);
            }
            for (int i=bolts.Count-1;i>=0;i--)
            {
                var bolt=bolts[i];
                float age=now-bolt.ImpactTurn;
                if (age<14) Lightning(bolt,age);
                else bolts.RemoveAt(i);
            }
            PublishLights();
            surface.enabled=vertices.Count!=0;
            if (!surface.enabled) return;
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0,channels);
            mesh.SetTriangles(faces,0,true);
        }

        // Palms dip at the waterline and trail a few droplets back into the
        // surf as the islander lifts the water. Use the actual hand positions.
        private void Scoop()
        {
            foreach(var view in game.Islanders)
            {
                var drinker=view.Drinking;
                if(drinker==null)continue;
                float t=drinker.DrinkPhase;
                if(t>.63f)continue;
                var actor=drinker.transform;
                var origin=Project(actor.position+actor.forward*.239f,.024f);
                if(!InView(origin,.025f))continue;
                float splash=Repeat(t+.042f,1)/.377f;
                if(splash<1)
                {
                    Circle(origin,.031f+.183f*Out(splash),.016f,Ice,.57f*Sin(splash*PI),true,
                        start:t*4,length:Tau*.821f,steps:20,lift:.024f);
                }
                if(t<.135f)continue;
                var palms=drinker.CuppedHands+actor.forward*.016f;
                Glow(palms,.045f,Ice,.44f*Sin(Clamp01((t-.135f)*2.15f)*PI),1,.37f);
                for(int i=0;i<8;i++)
                {
                    float u=(t-.136f-i*.046f)*7.64f;
                    if(u<=0 || u>=1)continue;
                    var p=Vector3.Lerp(palms,origin,u*u)+actor.right*((.012f+.066f*u)*Sin(i*7.19f));
                    Ray(p,p-Y*(.025f+.057f*u),.006f,.015f,Ice,.38f,.85f,true,.3f);
                    Glow(p,.012f,Salt,.61f,1);
                }
            }
        }

        private static float Noise(int i)
        {
            uint n=unchecked((uint)i*2654435761u+0x1639a9bu);
            n=(n^(n>>16))*0x7feb352du;
            n=(n^(n>>15))*0x846ca68bu;
            return ((n^(n>>16)) & 65535) / 65535f;
        }

        private static float Fade(float t) => 1-Clamp01(t);
        private static float Out(float t) => 1-Fade(t)*Fade(t);
        private static Vector3 Radial(float t) => new(Cos(t),0,Sin(t));
        private Vector3 Ground(float x,float z) => game.WorldPoint(x,z);
        private Vector3 Project(Vector3 p,float height=.053f) => Ground(p.x,p.z)+Y*height;
        private Vector3 High(float x,float z,float altitude)
        {
            var p=Ground(x,z);
            p.y+=altitude*WorldMap.HeightScale-game.Map.SurfaceHeight(x,z);
            return p;
        }

        private bool InView(Vector3 p,float margin=.24f)
        {
            var v=lens.WorldToViewportPoint(p);
            return v.z>0 && v.x>=-margin && v.x<=1+margin && v.y>=-margin && v.y<=1+margin;
        }

        private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color hue,float alpha,float end,float k,float absorb)
        {
            if (alpha<=.001f && end<=.001f) return;
            int n=vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            hue.a=alpha; colours.Add(hue); colours.Add(hue);
            hue.a=end; colours.Add(hue); colours.Add(hue);
            channels.Add(new Vector4(-1,-1,k,absorb)); channels.Add(new Vector4(-1,1,k,absorb));
            channels.Add(new Vector4(1,1,k,absorb)); channels.Add(new Vector4(1,-1,k,absorb));
            faces.Add(n); faces.Add(n+1); faces.Add(n+2);
            faces.Add(n); faces.Add(n+2); faces.Add(n+3);
        }

        private void Glow(Vector3 p,float size,Color hue,float alpha,float k=0,float absorb=0)
        {
            if(k==0 && size>.395f)Shine(p,size,hue,alpha);
            Tile(k==0 ? p-forward*(size*.38f) : p,right*size,up*size,hue,alpha,k,absorb);
        }

        private void Tile(Vector3 p,Vector3 u,Vector3 v,Color hue,float alpha,float k,float absorb=0)
            => Quad(p-u-v,p-u+v,p+u+v,p+u-v,hue,alpha,alpha,k,absorb);

        private void Star(Vector3 p,float size,Color hue,float alpha,float spin=0)
        {
            Vector3 u=right*Cos(spin)+up*Sin(spin), v=up*Cos(spin)-right*Sin(spin);
            Tile(p,u*size,v*(size*.116f),hue,alpha,6);
            Tile(p,v*(size*.73f),u*(size*.115f),hue,alpha,6);
        }

        private void Ray(Vector3 a,Vector3 b,float w,float w2,Color hue,float alpha,float end=-1,bool hard=false,float absorb=0)
        {
            var side=Vector3.Cross(forward,b-a).normalized;
            var u=side*w; var v=side*w2;
            Quad(a-u,a+u,b+v,b-v,hue,alpha,end<0?alpha:end,hard?3:2,absorb);
        }

        // Ground rings sample the current curved terrain at every join so expanding
        // waves break over hills, shorelines and the freshly altered surface.
        private void Circle(Vector3 p,float radius,float width,Color hue,float alpha,bool terrain=true,
            float start=0,float length=Tau,float rise=0,int steps=36,float lift=.055f)
        {
            if (radius<.015f || alpha<=.003f) return;
            Vector3 a=default,b=default;
            for (int i=0;i<=steps;i++)
            {
                float t=i/(float)steps;
                Vector3 d=Radial(start+length*t), c=p+d*radius+Y*rise*t;
                if (terrain) c=Project(c,lift);
                Vector3 inner=c-d*width, outer=c+d*width;
                if (i>0)
                {
                    float s=length==Tau ? 1 : Sin(PI*t);
                    float prev=length==Tau ? 1 : Sin(PI*(t-1f/steps));
                    Quad(a,b,outer,inner,hue,prev*alpha,s*alpha,2,0);
                }
                a=inner; b=outer;
            }
        }

        private void Burst(Vector3 p,float age,int seed,Color glow,Color hot,float radius=1f,int count=28,float gravity=1)
        {
            if (age<0 || age>14) return;
            for (int i=0;i<count;i++)
            {
                int k=seed+i*23;
                float time=age/(5.25f+8*Noise(k+9));
                if (time>1) continue;
                float speed=radius*(.45f+Noise(k+5)*1.35f);
                Vector3 d=Radial(Noise(k+4)*Tau);
                Vector3 v=d*speed+Y*(radius*(Noise(k+6)*2.8f+.58f));
                Vector3 q=p+v*time-Y*(time*time*2.48f*radius*gravity);
                float l=Max(0,time-.075f);
                Vector3 trail=p+v*l-Y*(l*l*2.48f*radius*gravity);
                float r=radius*(.02f+.045f*Noise(k+3))*Fade(time*.87f);
                Ray(trail,q,.006f,r,glow,.035f,Fade(time)*1.72f,true);
                Glow(q,r*1.5f,hot,Fade(time)*1.46f,1);
                if (i%3==0) Glow(q,r*6,glow,.6f*Fade(time));
            }
        }
    }
}
