using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        private Texture2D nativeCorners;
        private Color32[] nativeCornerData;
        private byte[] nativeFade;
        private Color32[] slopePalette;
        private int[] treeShadowCells;
        private byte[] treeShadows;
        internal Color32 RadarColour(int x, int z)
        {
            int i = VertexId(x, z);
            var corner = nativeCornerData[i];
            int h = cellColours[i].r + 256 * cellColours[i].g;
            return slopePalette[(nativeFade[h*256 + corner.r] + (corner.g >> 2) * 128) & 8191];
        }

        private void LoadNativeGround(string folder, char set)
        {
            byte[] Read(string stem, int count)
            {
                var data = File.ReadAllBytes(Path.Combine(folder,$"{stem}0-{set}.dat"));
                if (data.Length != count) throw new InvalidDataException($"Unexpected {stem} table for landscape {set}.");
                return data;
            }
            Texture2D Table(string property, int w, int h, TextureFormat format, FilterMode filter)
            {
                var texture = new Texture2D(w,h,format,false,true) { name = property, filterMode = filter, wrapMode = TextureWrapMode.Repeat };
                resources.Add(texture);
                terrain.SetTexture(property,texture);
                return texture;
            }
            var fade = Table("_LandFade",256,1152,TextureFormat.R8,FilterMode.Point);
            nativeFade = Read("bigf",256*1152);
            fade.LoadRawTextureData(nativeFade);
            fade.Apply(false,true);
            var displacement = Table("_LandDisplacement",256,256,TextureFormat.R8,FilterMode.Point);
            globeNoise = Read("disp",65536);
            displacement.LoadRawTextureData(globeNoise);
            displacement.Apply(false,true);
            var cliffs = Read("cliff",8192);
            var palette = Read("pal",1024);
            globeCliffs = cliffs;
            globeShades = Read("fade",64*256);
            for (int i=0;i<256;i++)
                globePalette[i]=new Color32(palette[4*i],palette[4*i+1],palette[4*i+2],255);
            var colors = new Color32[cliffs.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                int p = cliffs[i]*4;
                colors[i] = new Color32(palette[p],palette[p+1],palette[p+2],255);
            }
            var slope = Table("_LandPalette",128,64,TextureFormat.RGBA32,FilterMode.Point);
            slopePalette = colors;
            slope.SetPixels32(colors);
            slope.Apply(false,true);
            nativeCorners = Table("_LandCorners",map.Size,map.Size,TextureFormat.RGBA32,FilterMode.Bilinear);
            nativeCornerData = new Color32[map.Size*map.Size];
            treeShadows = new byte[nativeCornerData.Length];
            treeShadowCells = new int[map.Trees.Count];
            for (int i = 0; i < map.Trees.Count; i++)
            {
                var tree = map.Trees[i];
                int cell = tree.z * map.Size + tree.x;
                treeShadowCells[i] = cell;
                treeShadows[cell]++;
            }
            terrain.EnableKeyword("POPULOUS_LAND_TABLES");
        }

        internal void SetTreeShadow(int tree, WoodSource source)
        {
            if (treeShadowCells == null || tree >= treeShadowCells.Length) return;
            int cell = source.TreeScale > 0 ? source.Z * map.Size + source.X : -1;
            int previous = treeShadowCells[tree];
            if (cell == previous) return;
            if (previous >= 0) treeShadows[previous]--;
            if (cell >= 0) treeShadows[cell]++;
            treeShadowCells[tree] = cell;
            // Felling clears the map's shadow count. Its cached corner shade survives
            // the harvest until a terrain operation next refreshes this vertex.
        }

        private Color32 NativeLightAndSlope(int x,int z)
        {
            int height = map.GetHeight(x,z), low = height, high = height;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int sample = map.GetHeight(x+dx,z+dz);
                low = Mathf.Min(low,sample);
                high = Mathf.Max(high,sample);
            }
            int slope = high == 0 ? 0 : Mathf.Clamp((high-low) >> 3,1,127);
            int light = 128 + 147*(1 + map.GetHeight(x+1,z) + map.GetHeight(x,z+1) - 2*height)/350;
            if (treeShadows[z * map.Size + x] != 0) light += 96;
            return new Color32((byte)Mathf.Clamp(light,0,255),(byte)slope,0,255);
        }
    }
}
