using System;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        private byte[] globeNoise, globeShades, globeCliffs, globeTexels;
        private bool[] globeCells;
        private uint globePaintRevision;
        private readonly Color32[] globePalette = new Color32[256];

        internal Texture2D LoadGlobeRim(string directory)
        {
            var path=Path.Combine(directory,"data","WLD_BACK.DAT");
            if (!File.Exists(path)) return null;
            byte[] source=File.ReadAllBytes(path);
            if (source.Length!=640*480) return null;
            var colours=new Color32[source.Length];
            for (int y=0;y<480;y++)
            for (int x=0;x<640;x++)
            {
                int colour=source[y*640+x];
                if (colour!=160) colours[(479-y)*640+x]=globePalette[colour];
            }
            var rim=new Texture2D(640,480,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point };
            rim.SetPixels32(colours); rim.Apply(false,true);
            return rim;
        }

        internal Color32 GlobeColour(float x,float z,byte lighting)
        {
            if (globeTexels==null)
            {
                globeTexels=new byte[map.Size*map.Size*64];
                globeCells=new bool[map.Size*map.Size];
            }
            if (globePaintRevision!=map.HeightRevision)
            {
                Array.Clear(globeCells,0,globeCells.Length);
                globePaintRevision=map.HeightRevision;
            }
            int tx=GridRoutes.Wrap(Mathf.FloorToInt((x+.5f)*8),map.Size*8);
            int tz=GridRoutes.Wrap(Mathf.FloorToInt((z+.5f)*8),map.Size*8);
            int cell=(tz>>3)*map.Size+(tx>>3);
            if (!globeCells[cell])
            {
                PaintGlobeCell(tx>>3,tz>>3);
                globeCells[cell]=true;
            }
            return globePalette[globeShades[lighting*256+globeTexels[tz*map.Size*8+tx]]];
        }

        private void PaintGlobeCell(int x,int z)
        {
            int a=VertexId(x,z), b=VertexId(x+1,z), c=VertexId(x,z+1), d=VertexId(x+1,z+1);
            Vector3 Corner(int i)
            {
                var n=nativeCornerData[i];
                int alt=map.GetHeight(i%map.Size,i/map.Size)+(n.g==0 ? 75 : 150);
                return new Vector3(Mathf.Min(1022,alt),n.r,n.g);
            }
            Vector3 sw=Corner(a),se=Corner(b),nw=Corner(c),ne=Corner(d);
            for (int j=0;j<8;j++)
            {
                var v=Vector3.Lerp(sw,nw,j/8f);
                var step=(Vector3.Lerp(se,ne,j/8f)-v)*.125f;
                int tz=z*8+j;
                for (int i=0;i<8;i++,v+=step)
                {
                    int tx=x*8+i;
                    int noise=unchecked((sbyte)globeNoise[((tz*4)&255)*256+((tx*4)&255)]);
                    int h=(int)v.x;
                    int row=Mathf.Clamp(h+((Mathf.Clamp(3*h-64,320,1024)*noise)>>10),0,1151);
                    int luma=Mathf.Clamp((int)v.y+(noise>>2),0,255);
                    int index=(globeCliffs.Length-1)&(nativeFade[row*256+luma]+(((int)v.z>>2)*128));
                    globeTexels[tz*map.Size*8+tx]=globeCliffs[index];
                }
            }
        }

    }
}
