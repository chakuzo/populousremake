using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        internal readonly Sprite[] DiscoveryGlyphs = new Sprite[4];
        internal readonly Sprite[] DiscoveryHalo = new Sprite[16];

        private void LoadDiscoveryGlyphs(OriginalSpriteBank source)
        {
            Load(WorshipSite.Firestorm,1064);
            Load(WorshipSite.LandBridge, 1068);
            Load(WorshipSite.Lightning, 1059);
            Load(WorshipSite.Vault, 1077);

            void Load(WorshipSite site, int id)
            {
                var tile = source.GetTile(id);
                DiscoveryGlyphs[(int)site] = MakeSprite(TilePixels(source, tile), tile.Width, tile.Height,
                    new Vector2(.5f, .5f), PixelsPerCell, $"Discovery {site}");
            }
        }

        private void DisposeDiscoveryArt()
        {
            foreach (var sprite in DiscoveryGlyphs) if (sprite != null) DestroySprite(sprite);
            foreach (var sprite in DiscoveryHalo) if (sprite != null) DestroySprite(sprite);
        }
    }
}
