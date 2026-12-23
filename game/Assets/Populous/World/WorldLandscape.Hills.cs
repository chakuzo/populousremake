using UnityEngine;

namespace PopulousRemake
{
    // Safe to call when baking a room preview on a worker. Keep this
    // separate from WorldLandscape and its static shader property IDs.
    internal static class HillSurface
    {
        internal static float StoneCover(float height,float dx,float dz)
        {
            const float half=WorldMap.HeightScale*.5f;
            float grade=Mathf.Sqrt(dx*dx+dz*dz)*half;
            float summit=Mathf.SmoothStep(0,1,(height-411)/376);
            float scarp=Mathf.SmoothStep(0,1,(grade-.305f+summit*.102f)/.372f);
            return scarp+(1-scarp)*summit;
        }
    }

    public sealed partial class WorldLandscape
    {
        // One texel per height vertex. All three cameras sample the same
        // exposed rock, including the flattening of a ridge by a spell.
        // R stores the altitude, GB the central differences, A the fraction
        // of bare ground. The signed coastline remains a separate field.
        private Color32[] hills;
        internal Texture2D HillsTexture { get; private set; }

        private Color32 HillVertex(int x,int z)
        {
            int h=map.GetHeight(x,z);
            int dx=map.GetHeight(x+1,z)-map.GetHeight(x-1,z);
            int dz=map.GetHeight(x,z+1)-map.GetHeight(x,z-1);
            byte Gradient(int d)=>(byte)Mathf.Clamp(128+d/4,0,255);
            return new Color32((byte)Mathf.Min(255,(h+2)/4),Gradient(dx),Gradient(dz),
                (byte)Mathf.RoundToInt(255*HillSurface.StoneCover(h,dx,dz)));
        }

        private void MakeHills()
        {
            int n=map.Size;
            hills=new Color32[n*n];
            HillsTexture=new Texture2D(n,n,TextureFormat.RGBA32,false,true)
            {
                name="Meadow and stone",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear
            };
            resources.Add(HillsTexture);
            terrain.SetTexture("_Hills",HillsTexture);
            for(int z=0,i=0;z<n;z++)
                for(int x=0;x<n;x++)hills[i++]=HillVertex(x,z);
            UploadHills();
        }

        private void UploadHills()
        {
            HillsTexture.SetPixelData(hills,0);
            HillsTexture.Apply(false,false);
        }
    }
}
