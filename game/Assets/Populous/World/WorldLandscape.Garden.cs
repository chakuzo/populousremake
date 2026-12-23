using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        private readonly Mesh[] banks=new Mesh[Chunks*Chunks];
        private readonly MeshRenderer[] patches=new MeshRenderer[Chunks*Chunks];
        private readonly bool[] sow=new bool[Chunks*Chunks];
        private IslandCraft brush;
        private RootShade rootShade;
        private Material soil;
        private int nextPatch;
        private static readonly int SurfaceBend=Shader.PropertyToID("_SurfaceBend");

        private void PaintIsland()
        {
            soil=new Material(Resources.Load<Shader>("IslandCraft")){name="Banks, reefs and meadow"};
            soil.SetTexture("_Orchard",Resources.Load<Texture2D>("SunOrchard"));
            soil.SetTexture("_StoneInk",Resources.Load<Texture2D>("CoastEarth"));
            soil.SetTexture("_Workshop",Resources.Load<Texture2D>("CoastThatch"));
            resources.Add(soil);
            brush=new IslandCraft();
            rootShade=new RootShade(terrain,resources);
            for(int i=0;i<banks.Length;i++)
            {
                var t=new GameObject("Undergrowth");
                t.transform.SetParent(chunkTransforms[i],false);
                var layer=new Mesh{name="Island bank "+i,indexFormat=IndexFormat.UInt32};
                resources.Add(layer);banks[i]=layer;
                t.AddComponent<MeshFilter>().sharedMesh=layer;
                patches[i]=t.AddComponent<MeshRenderer>();
                patches[i].sharedMaterial=soil;
                patches[i].shadowCastingMode=ShadowCastingMode.Off;
                Scatter(i);
            }
            rootShade.Paint();
        }
        private void BendGarden()
        {
            soil.SetVector(SurfaceBend,new Vector4(focus.x,focus.y,Curvature,1));
            for(int i=0;i<banks.Length;i++)
            {
                var t=chunkTransforms[i].position;
                float x=t.x+7.5f-focus.x,z=t.z+7.5f-focus.y;
                bool show=x*x+z*z<40*40;
                if(patches[i].enabled!=show)patches[i].enabled=show;
            }
        }
        private void Scatter(int i)
        {
            int x=i%Chunks*ChunkSize,z=i/Chunks*ChunkSize;
            brush.PaintBank(map,hills,courts,x,z,ChunkSize,banks[i],arenaFloor,Residents,rootShade.Begin());
            rootShade.Finish(i);
            sow[i]=false;
        }
        private void Regrow()
        {
            // Terrain itself updates immediately. Limit the decorative cost of
            // moving entire hills to building one visible patch in a frame.
            for(int n=0;n<sow.Length;n++)
            {
                int i=nextPatch;nextPatch=(nextPatch+1)%sow.Length;
                if(!sow[i] || !patches[i].enabled)continue;
                Scatter(i);break;
            }
        }
    }

    internal sealed partial class IslandCraft
    {
        // One continuous curved strip per blade. Neighbouring triangles
        // share both the position and the wind weight at each bend.
        private void Grass(Vector3 origin,float length,Color32 hue,int n,bool blooming)
        {
            float rotation=Rand(0,Tau);
            var root=Tone(hue,.41f);root.a=137;
            for(int j=0;j<n;j++)
            {
                var ray=Around(rotation+j*2.4f);
                var right=Vector3.Cross(ray,Up)*(length*Rand(.052f,.11f));
                var foot=origin+ray*(length*Rand(.032f,.277f))-Up*.018f;
                var travel=(ray*Rand(.226f,.908f)+East*.17f)*length;
                var height=length*Rand(.682f,1.182f);
                var heel=foot+travel*.121f+Up*(height*.502f);
                var bend=foot+travel*.507f+Up*(height*.891f);
                var tip=foot+travel+Up*(height*Rand(.845f,1.127f));
                var twist=ray*right.magnitude*Rand(-.68f,.68f);
                var stalk=Tone(hue,Rand(.642f,.84f));stalk.a=93;
                var fill=Tone(hue,Rand(.958f,1.187f));fill.a=52;
                var lit=Tone(hue,Rand(1.189f,1.415f));lit.a=13;
                Vector3 low=-ray,middle=(-ray+Up*.42f).normalized,edge=(-ray+Up*1.59f).normalized;
                int i=Count;
                V(foot-right*.683f,low,root);
                V(foot+right*.683f,low,root);
                V(heel-right,middle,stalk);
                V(heel+right,middle,Tone(stalk,1.125f));
                V(bend-right*.567f,edge,fill);
                V(bend+right*.567f+twist,edge,Tone(fill,1.126f));
                V(tip+twist,Up,lit);
                Indices(i,i+1,i+2);Indices(i+1,i+3,i+2);
                Indices(i+2,i+3,i+4);Indices(i+3,i+5,i+4);
                Indices(i+4,i+5,i+6);
            }
            if(!blooming)return;
            int floral=n>=6?2:1;
            for(int j=0;j<floral;j++)
            {
                float a=rotation+2.85f*j;
                var side=Around(a);
                float high=(.052f+length)*Rand(.952f,1.371f);
                var p=origin+side*length*.181f-Up*.02f;
                var stem=Up*high+(side*.41f+East*.19f)*length;
                Wildflower(p,stem,a,Rand(.026f,.042f),Rand()>.446f);
            }
        }

        private void Wildflower(Vector3 p,Vector3 stem,float angle,float size,bool ivory)
        {
            var flower=p+stem;
            var baseInk=C(0x33542d,137);var green=C(0x9fb936,26);
            Vector3 normal=(Up+Around(angle)*.62f).normalized;
            Vector3 u=Vector3.Cross(normal,Up).normalized,v=Vector3.Cross(normal,u);
            var gold=C(0xe59825,26);var anther=C(0xffdb64,26);
            var rim=C(ivory?0xfff4d3:0xffc939,26);
            var heart=C(ivory?0xffbe52:0xe5711a,26);
            // Crossed stalks remain legible at grazing angles. The petal
            // cup, nectar disc and top of the stem bend together.
            var right=u*.0038f;
            var across=Vector3.Cross(Up,right);
            Quad(p-right,p+right,flower+right,flower-right,baseInk,green);
            Quad(p-across,p+across,flower+across,flower-across,baseInk,green);
            var centre=flower+normal*(size*.195f);
            for(int i=0;i<5;i++)
            {
                float a=Tau*i/5;
                Vector3 ray=u*Mathf.Cos(a)+v*Mathf.Sin(a);
                Vector3 sideways=Vector3.Cross(normal,ray);
                Vector3 end=flower+size*(ray*.78f+normal*.359f);
                var w=sideways*(size*.371f);
                var crest=end+size*(ray*.246f+normal*.164f);
                Tri(flower,end-w,crest,heart,rim,rim);
                Tri(flower,crest,end+w,heart,rim,rim);
                var inner=flower+ray*(size*.214f)+normal*(size*.072f);
                Tri(inner-w*.434f,inner+w*.434f,centre,gold,gold,anther);
            }
        }

        internal void PaintBank(WorldMap map,Color32[] hills,Vector4[] shrines,int x0,int z0,int size,Mesh layer,Vector2? arena,IslandSimulation sim,List<Vector4> shade)
        {
            points.Clear();normals.Clear();paint.Clear();faces.Clear();foliage?.Clear();
            for(int z=z0;z<z0+size;z++)for(int x=x0;x<x0+size;x++)
            {
                int h=map.GetHeight(x,z);
                if(h<=0)continue;
                bool scorched=sim!=null && sim.IsScorched(x,z);
                // Unit-local seed makes a touched patch reproducible when a
                // spell moves a single vertex in the next clearing.
                int seed=unchecked((x*65881+z*46027)*35697);
                float area=Mathf.PerlinNoise(x*.36f+.47f,z*.36f+.63f);
                int row=z*map.Size,far=(z+1)%map.Size*map.Size,right=(x+1)%map.Size;
                float sw=hills[row+x].a,se=hills[row+right].a,nw=hills[far+x].a,ne=hills[far+right].a;
                for(int j=0;j<3;j++)
                {
                    seed=unchecked(seed*1664525+1013904223);
                    stream=(uint)seed|1;
                    float a=(seed&1023)/1024f,b=((seed>>10)&1023)/1024f;
                    float v=((seed>>20)&1023)/1024f;
                    float px=x+a-.5f,pz=z+b-.5f;
                    float basin=100;
                    if(arena is Vector2 centre)
                    {
                        float dx=WorldMap.Near(px,centre.x)-centre.x;
                        float dz=WorldMap.Near(pz,centre.y)-centre.y;
                        basin=dx*dx+dz*dz;
                        if(basin<40)continue;
                    }
                    float nearest=100;
                    foreach(var court in shrines)
                    {
                        if(court.z<=0)continue;
                        float dx=WorldMap.Near(px,court.x)-court.x;
                        float dz=WorldMap.Near(pz,court.y)-court.y;
                        nearest=Mathf.Min(nearest,dx*dx+dz*dz);
                    }
                    if(nearest<9.61f)continue;
                    float y=map.SurfaceHeight(px,pz);
                    if(y<.052f)continue;
                    float east=map.SurfaceHeight(px+.33f,pz)-map.SurfaceHeight(px-.33f,pz);
                    float north=map.SurfaceHeight(px,pz+.33f)-map.SurfaceHeight(px,pz-.33f);
                    float cliff=east*east+north*north;
                    var ground=new Vector3(px-x0,y,pz-z0);
                    bool fringe=nearest<13.8f;
                    if(j==0 && (cliff>.125f || v>.864f || y<.235f && v<.195f || fringe && v>.7f))
                    {
                        var ink=scorched?C(0x553d42):basin<81?C(0x623e42):y<.22f?C(0x99836c):cliff>.115f?C(0x766c63):C(0x7e7260);
                        float width=(.082f+.159f*v)*Mathf.Lerp(1,2.35f,Mathf.InverseLerp(.058f,.49f,cliff));
                        float tall=cliff>.125f?width*.76f:width*.45f;
                        var root=ground-Up*(tall*.29f);
                        int first=Count;
                        Lump(root,new(width,tall,width*.78f),ink,6,.207f,Quaternion.Euler(0,v*290,0));
                        var side=Around(a*7)*width*.83f;
                        Lump(root+side,new(width*.57f,tall*.76f,width*.46f),Tone(ink,1.14f),5);
                        Patina(first,-3,.95f);
                        shade.Add(new Vector4(root.x,root.z,width*1.357f+.088f,.949f));
                        shade.Add(new Vector4(root.x+side.x,root.z+side.z,width*.91f+.061f,.832f));
                    }
                    if(scorched || basin<80 || cliff>.165f || y<.232f || v>area+.22f && !fringe)continue;
                    float exposure=Mathf.Lerp(Mathf.Lerp(sw,se,a),Mathf.Lerp(nw,ne,a),b)/255;
                    if(exposure>.85f || v+exposure>1)continue;
                    if (j==0 && exposure<.39f && cliff<.055f && (fringe && v>.41f || v<.19f && area>.40f))
                    {
                        float sizeAt=.126f+.20f*a;
                        Underbrush(ground-Up*.022f,sizeAt,5+(seed&3));
                        shade.Add(new Vector4(ground.x,ground.z,sizeAt+.167f,.86f));
                    }
                    var tint=Color32.Lerp(C(0x526834,68),C(0xb4a654,68),area+.17f*b);
                    float height=(.073f+.119f*v)*(fringe?1.22f:1)*(1-exposure*.72f);
                    Grass(ground,height,tint,4+(seed&3),cliff<.069f && (v<.104f || fringe && a<.41f));
                    shade.Add(new Vector4(ground.x+.011f,ground.z+.008f,.077f+height*.619f,.655f));
                }
            }
            layer.Clear();
            layer.SetVertices(points);layer.SetNormals(normals);layer.SetColors(paint);layer.SetTriangles(faces,0);
            FinishLeaves(layer);
            layer.bounds=new Bounds(new Vector3(7.5f,-4,7.5f),new Vector3(18,19,18));
        }
    }
}
