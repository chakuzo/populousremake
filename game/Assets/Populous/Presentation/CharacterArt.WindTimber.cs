using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        internal readonly Sprite[] WindBranchFrames = new Sprite[9];
        internal Sprite LooseTimber { get; private set; }
        private OriginalSpriteBank.Tile looseTimberTile;

        internal bool HitsLooseTimber(float x, float y)
        {
            int column = Mathf.FloorToInt(x * PixelsPerCell + looseTimberTile.Width * .5f);
            int row = looseTimberTile.Height - 1 - Mathf.FloorToInt(y * PixelsPerCell);
            return (uint)column < looseTimberTile.Width && (uint)row < looseTimberTile.Height &&
                looseTimberTile.Indices[row * looseTimberTile.Width + column] >= 0;
        }

        private void LoadWindTimberArt(OriginalSpriteBank effects)
        {
            looseTimberTile = effects.GetTile(23);
            LooseTimber = MakeSprite(TilePixels(effects, looseTimberTile), looseTimberTile.Width,
                looseTimberTile.Height, new Vector2(.5f, 0), PixelsPerCell, "Loose timber 23");
            for (int frame = 0; frame < WindBranchFrames.Length; frame++)
            {
                int index = 1584 + frame;
                var tile = effects.GetTile(index);
                // HFX 1584 and a substituted one-pixel sprite share the same bottom scanline.
                WindBranchFrames[frame] = MakeSprite(TilePixels(effects, tile), tile.Width, tile.Height,
                    new Vector2(.5f, 0), PixelsPerCell, $"Tumbling branch {index}");
            }
        }
    }
}
