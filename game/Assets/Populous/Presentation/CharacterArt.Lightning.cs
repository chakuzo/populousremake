using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        internal readonly Sprite[] LightningSparks = new Sprite[8];
        internal readonly Sprite[] LightningCloud = new Sprite[8];
        internal AudioClip LightningCue(string key) => voices.Next(key);

        private void LoadLightningArt(OriginalSpriteBank source)
        {
            for (int i = 0; i < LightningSparks.Length; i++)
            {
                var tile = source.GetTile(322 + i);
                LightningSparks[i] = MakeSprite(TilePixels(source, tile), tile.Width, tile.Height,
                    new Vector2(.5f, .5f), PixelsPerCell, $"Lightning spark {i}");
            }
            var opacity = new byte[16];
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < opacity.Length; i++)
            {
                float coverage = i / 15f;
                opacity[i] = (byte)Mathf.RoundToInt(255 * (linear ? Mathf.GammaToLinearSpace(coverage) : coverage));
            }
            for (int i = 0; i < LightningCloud.Length; i++)
            {
                var tile = source.GetTile(1361 + i);
                var pixels = new Color32[tile.Indices.Length];
                // Across all eight HFX frames, indices 33..47 encode 1..15 steps of
                // white opacity. The original hardware blended them in display space.
                for (int y = 0; y < tile.Height; y++)
                for (int x = 0; x < tile.Width; x++)
                {
                    int index = tile.Indices[y * tile.Width + x];
                    if (index < 0) continue;
                    pixels[(tile.Height - y - 1) * tile.Width + x] =
                        new Color32(255, 255, 255, opacity[index & 15]);
                }
                LightningCloud[i] = MakeSprite(pixels, tile.Width, tile.Height,
                    new Vector2(.5f, 0), PixelsPerCell, $"Lightning cloud {i}");
            }
        }

        private void DisposeLightningArt()
        {
            foreach (var spark in LightningSparks)
                if (spark != null) DestroySprite(spark);
            foreach (var cloud in LightningCloud)
                if (cloud != null) DestroySprite(cloud);
        }
    }
}
