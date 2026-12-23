using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        internal readonly Sprite[] HypnotismFrames = new Sprite[16];
        internal readonly Sprite[,] ShieldFrames = new Sprite[4,15];
        private static readonly int[] ShieldPaletteStart = { 216,240,232,224 };

        private void LoadHypnotismArt(OriginalSpriteBank bank)
        {
            for (int t=0;t<4;t++)
            for (int frame=0;frame<15;frame++)
            {
                var tile = bank.GetTile(1538+frame);
                var pixels = new Color32[tile.Width*tile.Height];
                for (int y=0;y<tile.Height;y++)
                for (int x=0;x<tile.Width;x++)
                {
                    int ink=tile.Indices[y*tile.Width+x];
                    if (ink<0) continue;
                    int intensity=ink & 15;
                    var colour=bank.Palette[ShieldPaletteStart[t]+Mathf.Clamp((intensity+3)/2,1,6)];
                    colour.a=(byte)Mathf.Min(255,88+intensity*17);
                    pixels[(tile.Height-1-y)*tile.Width+x]=colour;
                }
                ShieldFrames[t,frame]=MakeSprite(pixels,tile.Width,tile.Height,new Vector2(.5f,.4f),
                    PixelsPerCell,"Magical Shield "+t+"/"+frame);
            }
            for (int i=0; i<HypnotismFrames.Length; i++)
            {
                var tile = bank.GetTile(1264+i);
                HypnotismFrames[i] = MakeSprite(TilePixels(bank,tile),tile.Width,tile.Height,
                    new Vector2(.5f,.5f),PixelsPerCell,"Hypnotism "+i);
            }
        }

        private void DisposeHypnotismArt()
        {
            foreach (var frame in ShieldFrames) if (frame != null) DestroySprite(frame);
            foreach (var frame in HypnotismFrames) if (frame != null) DestroySprite(frame);
        }
    }
}
