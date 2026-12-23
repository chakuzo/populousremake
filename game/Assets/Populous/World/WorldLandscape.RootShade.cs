using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        // Short-range shade for the decorative tufts, flowers, rocks and
        // shrubs. Share a single map across the island. Repainting a bank
        // uploads only that bank and one cell of overlap on every edge.
        private sealed class RootShade
        {
            const int Samples=16, Edge=ChunkSize*Samples;
            static int Width=>WorldMap.Width*Samples;
            const int Patch=Edge+2*Samples;
            private readonly Texture2D field,stamp;
            private readonly byte[] bytes=new byte[Patch*Patch];
            private readonly List<Vector4>[] ink=new List<Vector4>[Chunks*Chunks];
            private List<Vector4> next=new(800);
            private bool ready;

            internal RootShade(Material land,List<Object> resources)
            {
                field=new Texture2D(Width,Width,TextureFormat.R8,false,true)
                {
                    name="Ground beneath meadow plants",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat
                };
                field.Apply(false,true);
                stamp=new Texture2D(Patch,Patch,TextureFormat.R8,false,true){name="Meadow shade brush"};
                land.SetTexture("_Roots",field);
                resources.Add(field);
                resources.Add(stamp);
            }

            internal List<Vector4> Begin()
            {
                next.Clear();
                return next;
            }

            internal void Finish(int bank)
            {
                var previous=ink[bank];
                if(previous!=null && next.Count==previous.Count)
                {
                    int n=0;
                    while(n<next.Count && next[n]==previous[n])n++;
                    if(n==next.Count)return;
                }
                ink[bank]=next;
                next=previous??new List<Vector4>(800);
                if(ready)Upload(bank);
            }

            internal void Paint()
            {
                for(int i=0;i<ink.Length;i++)Upload(i);
                ready=true;
            }

            private void Upload(int bank)
            {
                int x=bank%Chunks,z=bank/Chunks;
                System.Array.Clear(bytes,0,bytes.Length);
                // Redraw neighbours in the shared margin so removing a tuft
                // never erases the shade of a rock across a chunk boundary.
                for(int v=-1;v<=1;v++)
                for(int u=-1;u<=1;u++)
                {
                    var group=ink[((z+v+Chunks)%Chunks)*Chunks+(x+u+Chunks)%Chunks];
                    foreach(var dot in group)
                    {
                        float px=dot.x+u*ChunkSize+.5f;
                        float pz=dot.y+v*ChunkSize+.5f;
                        if(px< -2 || px>ChunkSize+2 || pz< -2 || pz>ChunkSize+2)continue;
                        Mark((px+1)*Samples-.5f,(pz+1)*Samples-.5f,dot.z*Samples,dot.w);
                    }
                }
                stamp.LoadRawTextureData(bytes);
                stamp.Apply(false,false);
                int left=(x*Edge-Samples+Width)%Width,bottom=(z*Edge-Samples+Width)%Width;
                int w=Min(Patch,Width-left),h=Min(Patch,Width-bottom);
                Copy(0,0,w,h,left,bottom);
                if(w<Patch)Copy(w,0,Patch-w,h,0,bottom);
                if(h<Patch)Copy(0,h,w,Patch-h,left,0);
                if(w<Patch && h<Patch)Copy(w,h,Patch-w,Patch-h,0,0);
            }

            private void Copy(int x,int y,int w,int h,int left,int bottom)=>
                Graphics.CopyTexture(stamp,0,0,x,y,w,h,field,0,0,left,bottom);

            private void Mark(float x,float y,float r,float strength)
            {
                int x0=Max(0,CeilToInt(x-r)),x1=Min(Patch-1,FloorToInt(x+r));
                int y0=Max(0,CeilToInt(y-r)),y1=Min(Patch-1,FloorToInt(y+r));
                float scale=1/(r*r);
                for(int j=y0;j<=y1;j++)
                {
                    float rest=1-(j-y)*(j-y)*scale;
                    for(int i=x0;i<=x1;i++)
                    {
                        float amount=rest-(i-x)*(i-x)*scale;
                        if(amount<=0)continue;
                        int slot=j*Patch+i;
                        int value=RoundToInt(amount*amount*strength*255);
                        if(value>bytes[slot])bytes[slot]=(byte)value;
                    }
                }
            }
        }
    }
}
