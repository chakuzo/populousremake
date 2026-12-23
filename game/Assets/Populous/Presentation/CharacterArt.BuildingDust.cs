using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        internal readonly Sprite[] BuildingDust = new Sprite[8];
        internal readonly Sprite[] BuildingSmoke = new Sprite[16];

        private void LoadBuildingDust(OriginalSpriteBank bank)
        {
            // TDI_DAMAGED_BLDG_SMOKE uses a dark opacity mask and a 64-count loop.
            for (int i = 0; i < BuildingSmoke.Length; i++)
            {
                var tile = bank.GetTile(1345 + i);
                var pixels = new Color32[tile.Width * tile.Height];
                for (int y = 0; y < tile.Height; y++)
                for (int x = 0; x < tile.Width; x++)
                {
                    int ink = tile.Indices[y * tile.Width + x];
                    if (ink >= 0)
                        pixels[(tile.Height - 1 - y) * tile.Width + x] =
                            new Color32(24, 21, 24, (byte)((ink & 15) * 24));
                }
                BuildingSmoke[i] = MakeSprite(pixels, tile.Width, tile.Height, new Vector2(.5f, 0),
                    PixelsPerCell, $"Building smoke {1345 + i}");
            }
            for (int i = 0; i < BuildingDust.Length; i++)
            {
                var tile = bank.GetTile(314 + i);
                // TDI_SPRITE_F4_D1 uses the ordinary indexed sprite. Feeding
                // these palette indices into the alpha/tint table produces a purple disc.
                var pixels=TilePixels(bank,tile);
                for (int n=0;n<pixels.Length;n++) pixels[n].a=(byte)(pixels[n].a/3);
                BuildingDust[i] = MakeSprite(pixels, tile.Width, tile.Height, new Vector2(.5f, .5f),
                    PixelsPerCell, $"Building dust {314 + i}");
            }
        }
    }
}
