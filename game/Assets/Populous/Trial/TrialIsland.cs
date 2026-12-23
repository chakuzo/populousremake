using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Clip = PopulousRemake.TrialMovement.Clip;

namespace PopulousRemake
{
    // Everything outside the walkable disc is scenery. Keep one level floor
    // for comparing gait, planted feet and the height of the jump.
    internal sealed partial class TrialIsland : IDisposable
    {
        private readonly Camera view;
        private readonly GameObject root = new GameObject("Sun court");
        private readonly List<Object> owned = new List<Object>();
        private readonly System.Random dice = new System.Random(36128);
        private readonly Material previousSky, shade, sparks, amber;
        private readonly Light sun;
        private readonly Quaternion previousAngle;
        private readonly LightShadows previousShadows;
        private readonly Transform[] contacts;
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<int> indices = new List<int>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly Mesh quad;
        private readonly List<Renderer> pool = new List<Renderer>();
        private int drawn;
        private static readonly int StudyTime = Shader.PropertyToID("_StudyTime");
        private static readonly int StudySpan = Shader.PropertyToID("_StudySpan");
        private static readonly int StudyDistance = Shader.PropertyToID("_StudyDistance");

        internal TrialIsland(Camera camera,int people)
        {
            contacts=new Transform[people];
            view=camera;
            previousSky=RenderSettings.skybox;
            RenderSettings.skybox=Ink("TrialSky");
            sun=RenderSettings.sun ? RenderSettings.sun : Object.FindAnyObjectByType<Light>();
            if (sun)
            {
                previousAngle=sun.transform.rotation;
                previousShadows=sun.shadows;
                sun.transform.rotation=Quaternion.LookRotation(new Vector3(.51f,-.76f,.40f));
                sun.shadows=LightShadows.Soft;
            }
            Shore();
            Paving();
            Garden();
            quad=new Mesh
            {
                name="Light patch",
                vertices=new Vector3[]{new(-.5f,-.5f,0),new(.5f,-.5f,0),new(.5f,.5f,0),new(-.5f,.5f,0)},
                uv=new Vector2[]{new(0,0),new(1,0),new(1,1),new(0,1)},
                triangles=new[]{0,1,2,2,3,0}
            };
            owned.Add(quad);
            shade=Accent(new Color(.054f,.047f,.082f,.7f),false);
            sparks=Accent(new Color(.69f,1,.96f,.96f),true);
            amber=Accent(new Color(1,.78f,.29f,.98f),true);
            for (int i=0;i<contacts.Length;i++)
            {
                var contact=Display("Foot shadow",quad,shade,false).transform;
                contact.localRotation=Quaternion.Euler(90,0,0);
                contacts[i]=contact;
            }
        }

        private Material Ink(string name)
        {
            var material=new Material(Resources.Load<Shader>(name)) { name=name };
            owned.Add(material);
            return material;
        }

        private Material Accent(Color tint, bool glow)
        {
            var material=Ink("TrialAccent");
            material.SetColor("_Ink",tint);
            material.SetFloat("_Flare",glow ? 1 : 0);
            return material;
        }

        private Renderer Display(string title,Mesh mesh,Material material,bool cast)
        {
            var item=new GameObject(title);
            item.transform.SetParent(root.transform,false);
            item.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=item.AddComponent<MeshRenderer>();
            draw.sharedMaterial=material;
            draw.shadowCastingMode=cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
            draw.lightProbeUsage=LightProbeUsage.Off;
            draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return draw;
        }

        private void Bake(string title,int surface,bool cast=false)
        {
            var mesh=new Mesh { name=title, indexFormat=points.Count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            owned.Add(mesh);
            var material=Ink("TrialIsland");
            material.SetFloat("_Mode",surface);
            Display(title,mesh,material,cast);
            points.Clear(); indices.Clear(); colors.Clear();
        }

        private void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 ink)
        {
            int start=points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            colors.Add(ink); colors.Add(ink); colors.Add(ink);
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
        }

        private void Panel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 ink)
        {
            Tri(a,b,c,ink);
            Tri(c,d,a,ink);
        }

        private static Color32 Paint(uint rgb,float value=1,byte alpha=255) =>
            new Color32((byte)Mathf.Min(255,((rgb>>16)&255)*value),
                        (byte)Mathf.Min(255,((rgb>>8)&255)*value),
                        (byte)Mathf.Min(255,(rgb&255)*value),alpha);

        private float Pick(float min,float max) => Mathf.Lerp(min,max,(float)dice.NextDouble());
        private static Vector3 Radial(float degrees,float radius=1,float height=0)
        {
            float a=degrees*Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a)*radius,height,Mathf.Cos(a)*radius);
        }

        private void Shore()
        {
            const int n=96;
            Vector3 Bank(int i) => Radial(i*360f/n,11.7f+.33f*Mathf.Sin(i*6*Mathf.PI/n)
                +.25f*Mathf.Sin(i*18*Mathf.PI/n),-.39f);
            for (int i=0;i<n;i++)
            {
                var a=Radial(i*360f/n,9.4f,-.012f);
                var b=Radial((i+1)*360f/n,9.4f,-.012f);
                Tri(Vector3.down*.012f,a,b,Color.white);
                Panel(a,Bank(i),Bank(i+1),b,Color.white);
            }
            Bake("Shore",1);
            Panel(new(-132,-.30f,-132),new(-132,-.30f,132),new(132,-.30f,132),new(132,-.30f,-132),Color.white);
            Bake("Lagoon",2);
        }

        private void Paving()
        {
            void Ring(float inner,float outer,float y,int count,float phase,uint hue,float variation,float seam=.014f)
            {
                for (int i=0;i<count;i++)
                {
                    float a=i*360f/count+phase;
                    var pigment=Paint(hue,Pick(1-variation,1+variation));
                    float sweep=360f/count,margin=seam*28.65f/outer;
                    int cuts=Mathf.CeilToInt(sweep/4);
                    for (int j=0;j<cuts;j++)
                    {
                        float start=a+margin+(sweep-2*margin)*j/cuts;
                        float end=a+margin+(sweep-2*margin)*(j+1)/cuts;
                        Panel(Radial(start,inner,y),Radial(start,outer,y),Radial(end,outer,y),Radial(end,inner,y),pigment);
                    }
                }
            }
            Ring(0,4.31f,-.008f,1,0,0x444646,0,0);
            Ring(0,.87f,-.003f,1,0,0x80817a,0,0);
            Ring(.89f,1.005f,-.003f,16,2,0x70685b,.06f);
            Ring(.96f,.982f,-.001f,16,2,0xb39351,.09f);
            Ring(1.023f,1.86f,-.003f,12,5,0x7a7d78,.079f);
            Ring(1.878f,2.75f,-.003f,16,12,0x747a76,.067f);
            Ring(2.77f,3.21f,-.003f,24,0,0x585e5e,.082f);
            Ring(2.802f,2.831f,-.001f,24,0,0xb69456,.07f);
            Ring(3.145f,3.17f,-.001f,24,0,0xb69456,.08f);
            for (int i=0;i<24;i++)
            {
                float a=i*15+7.5f;
                var dark=Paint(0x9e8150,Pick(.82f,1.06f));
                var glint=Paint(0xc09950,Pick(.88f,1.04f));
                Tri(Radial(a,2.84f),Radial(a-5.8f,3),Radial(a+5.8f,3),dark);
                Tri(Radial(a,3.13f),Radial(a-5.8f,3),Radial(a+5.8f,3),glint);
                Panel(Radial(a,2.95f,.001f),Radial(a-1.65f,3,.001f),
                      Radial(a,3.05f,.001f),Radial(a+1.65f,3,.001f),Paint(0x646154));
            }
            Ring(3.23f,4.28f,-.003f,24,7.5f,0x707873,.09f);
            Bake("Sun court inlay",0);
        }

        internal void HideShadow(int i) => contacts[i].gameObject.SetActive(false);

        private void Glimmer(Vector3 p,float size,float angle,Material material)
        {
            if (size<=.001f) return;
            if (drawn>=pool.Count) pool.Add(Display("Mote",quad,material,false));
            var mote=pool[drawn++];
            if (!mote.enabled) mote.enabled=true;
            if (mote.sharedMaterial!=material) mote.sharedMaterial=material;
            mote.transform.SetPositionAndRotation(p,view.transform.rotation*Quaternion.Euler(0,0,angle));
            mote.transform.localScale=Vector3.one*size;
        }

        internal void Pose(int i,Vector3 p,Vector3 staffLight,Clip action,float progress,float clock)
        {
            var shadow=contacts[i];
            if (!shadow.gameObject.activeSelf) shadow.gameObject.SetActive(true);
            shadow.position=p+Vector3.up*.009f;
            bool cast=action==Clip.Cast;
            float leap=cast ? Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.30f,.69f,progress)) : 0;
            shadow.localScale=new Vector3(1.33f,.84f,1)*(1-.18f*leap);
            if (!cast && action!=Clip.Pray) return;
            float power=Mathf.SmoothStep(0,1,progress/.4f)*Mathf.SmoothStep(0,1,(1-progress)/.26f);
            var orb=staffLight-view.transform.forward*.056f;
            Glimmer(orb,(cast ? .32f+.41f*leap : .24f)*power,clock*73,cast ? sparks : amber);
            if (cast)
            {
                float burst=Mathf.InverseLerp(.40f,.85f,progress);
                float light=.19f*Mathf.Sin(burst*Mathf.PI);
                for (int j=0;j<14;j++)
                {
                    var delta=Radial(137.51f*j,.36f+j*.026f,Mathf.Sin(j*2.39f)*.54f);
                    Glimmer(orb+delta*burst,light*(.64f+.35f*Mathf.Sin(j)),clock*83+j*72,j%3==0 ? amber : sparks);
                }
            }
            else
            {
                for (int j=0;j<9;j++)
                {
                    float phase=Mathf.Repeat(progress*1.8f+j*.618f,1);
                    var delta=Radial(214*j+phase*41,.49f+.18f*Mathf.Cos(j),.09f+phase*1.41f);
                    Glimmer(p+delta,.14f*power*Mathf.Sin(phase*Mathf.PI),45+12*Mathf.Sin(6*phase),amber);
                }
            }
        }

        internal void Advance(float clock,float focusDistance,float halfSpan)
        {
            for (int j=drawn;j<pool.Count;j++) pool[j].enabled=false;
            drawn=0;
            Shader.SetGlobalFloat(StudyTime,clock);
            Shader.SetGlobalFloat(StudyDistance,focusDistance);
            Shader.SetGlobalFloat(StudySpan,halfSpan);
        }

        public void Dispose()
        {
            RenderSettings.skybox=previousSky;
            if (sun)
            {
                sun.transform.rotation=previousAngle;
                sun.shadows=previousShadows;
            }
            Object.Destroy(root);
            foreach (var thing in owned) Object.Destroy(thing);
        }
    }
}
