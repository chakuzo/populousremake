using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorldScenery
    {
        private static Material LoadBraziers(string data, char landscape, List<Object> resources)
        {
            byte[] tiles = File.ReadAllBytes(Path.Combine(data, $"bl320-{landscape}.dat"));
            byte[] blend = File.ReadAllBytes(Path.Combine(data, $"al0-{landscape}.dat"));
            byte[] palette = File.ReadAllBytes(Path.Combine(data, $"pal0-{landscape}.dat"));
            // ANIBL0-0 record 1, sampled once per game turn in the original.
            int[] frames = { 92, 93, 94, 95, 100, 101, 102, 103, 108 };
            var textures = new Texture2DArray(TileSize, TileSize, frames.Length, TextureFormat.RGBA32, false)
            {
                name = "Vault braziers", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            resources.Add(textures);
            var pixels = new Color32[TileSize * TileSize];
            for (int frame = 0; frame < frames.Length; frame++)
            {
                int offset = frames[frame] / 8 * (AtlasWidth * TileSize) + frames[frame] % 8 * TileSize;
                for (int y = 0; y < TileSize; y++)
                for (int x = 0; x < TileSize; x++)
                {
                    int ink = tiles[offset + y * AtlasWidth + x];
                    int colour = blend[(ink | 15) * 256] * 4;
                    pixels[y * TileSize + x] = new Color32(palette[colour], palette[colour + 1],
                        palette[colour + 2], (byte)((ink & 15) * 17));
                }
                textures.SetPixels32(pixels, frame);
            }
            textures.Apply(false, true);
            var material = new Material(Resources.Load<Shader>("VaultBrazier")) { name = "Vault brazier flames" };
            material.SetTexture("_Flames", textures);
            resources.Add(material);
            return material;
        }
    }
}
