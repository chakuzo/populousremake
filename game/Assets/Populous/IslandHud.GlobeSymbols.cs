using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        // Pixel footprints measured on the original 800x600 globe.
        private static readonly string[][] GlobeGlyphs =
        {
            new[]{"  ###  "," #+++# ","#+++++#","#+++++#","#+++++#"," #+++# ","  ###  "},
            new[]{" ### ","#+++#","#+++#","#+++#"," ### "},
            new[]{"   #   ","  #+#  "," #+++# ","#+++++#"," #+++# ","  #+#  ","   #   "},
            new[]{"########","#++++++#","#++++++#","#++++++#","#++++++#","#++++++#","#++++++#","########"},
            new[]{"  ####  ","  #++#  ","########","#+#++#+#","#+#++#+#","########","  #++#  ","  ####  "},
            new[]{"    #    ","    ##   ","   #+#   ","   #++#  ","  #+++#  ","  #++++# "," #+++++# "," #++++++#","#########"},
            new[]{"   #   ","   ##  ","  #+#  ","  #++# "," #+++# "," #++++#","#######"}
        };

        private static readonly Color32[] GlobeInks =
        {
            new Color32(51,63,203,255),new Color32(163,19,0,255),new Color32(163,119,19,255),
            new Color32(35,139,79,255),new Color32(125,108,124,255),new Color32(47,171,99,255)
        };
        private readonly Dictionary<int,Texture2D> globeGlyphTextures=new();

        private void GlobeGlyph(Vector2 center,int shape,int colour)
        {
            int key=shape*GlobeInks.Length+colour;
            if (!globeGlyphTextures.TryGetValue(key,out var glyph))
            {
                var mask=GlobeGlyphs[shape];
                int width=mask[0].Length,height=mask.Length;
                var pixels=new Color32[width*height];
                for (int y=0;y<height;y++)
                for (int x=0;x<width;x++)
                {
                    char c=mask[y][x];
                    if (c!=' ') pixels[(height-1-y)*width+x]=c=='+' ? GlobeInks[colour] : new Color32(11,15,11,255);
                }
                glyph=new Texture2D(width,height,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point };
                glyph.SetPixels32(pixels); glyph.Apply(false,true);
                globeGlyphTextures.Add(key,glyph);
            }
            float scale=Screen.height/(600f*Scale);
            var size=new Vector2(glyph.width,glyph.height)*scale;
            GUI.DrawTexture(new Rect(center-size*.5f,size),glyph);
        }
    }
}
