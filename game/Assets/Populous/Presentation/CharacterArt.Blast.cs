using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class CharacterArt
    {
        internal readonly Sprite[] HomeSparkles = new Sprite[16], WaterSplash=new Sprite[16];
        internal readonly Sprite[] FirestormSmoke = new Sprite[8], VolcanoLava = new Sprite[14], VolcanoPlume = new Sprite[16];
        internal readonly Sprite[] TowerSmoke = new Sprite[16], TowerPuff = new Sprite[16];
        internal readonly Sprite[] WhirlwindLayers = new Sprite[16];
        internal readonly Sprite[] WindDust = new Sprite[1];
        internal readonly Sprite[] SwampReeds = new Sprite[12], SwampMist = new Sprite[10];
        internal readonly Sprite[] AngelOrb = new Sprite[14];
        internal readonly Sprite[] AngelBreath = new Sprite[12];
        internal readonly Sprite[] GhostDispersal=new Sprite[16];
        internal readonly Color32[] GhostDispersalTint=new Color32[4];
        internal readonly Sprite[] VolcanoBomb = new Sprite[8];
        internal readonly Sprite[] FirewarriorFire = new Sprite[4];
        internal readonly Sprite[] BlastFire = new Sprite[16];
        internal readonly Sprite[] BlastExplosion = new Sprite[9];

        private void LoadBlastArt(OriginalSpriteBank source, string blendTable)
        {
            // In HFX the top nibble chooses a colour ramp and the bottom nibble
            // selects coverage over the destination. An ordinary palette lookup
            // turns white-hot fire dark brown. Sample each ramp at full coverage.
            byte[] blend = File.ReadAllBytes(blendTable);
            if (blend.Length != 65536) throw new InvalidDataException("Invalid spell blend table.");
            LoadBuildingDust(source);
            // The bright core is two-thirds down each 100-pixel frame. The native
            // base anchor lifts it over the stone ring, above the terrain depth.
            LoadSequence(HomeSparkles,1288,0f);
            LoadSequence(WaterSplash,1304);
            LoadSequence(TowerSmoke,1329,0f);
            LoadSequence(TowerPuff,1385,0f);
            LoadSequence(FirestormSmoke,1369);
            LoadSequence(VolcanoLava,1180);
            LoadSequence(VolcanoBomb,1248);
            LoadSequence(VolcanoPlume,1224);
            LoadSequence(WhirlwindLayers,1136);
            LoadSequence(WindDust,1152);
            // The ten mist frames contain only ramp-two ink 33..37. These five coverages
            // fit the installed blend table over the captured Inferno ground palette.
            byte[] mistOpacity=QualitySettings.activeColorSpace==ColorSpace.Linear
                ? new byte[] {0,3,11,18,30,42} : new byte[] {0,6,22,33,52,69};
            LoadSequence(SwampMist,1574,0f,opacity:mistOpacity);
            for (int i=0;i<SwampReeds.Length;i++)
            {
                var reed=source.GetTile(537+i);
                SwampReeds[i]=MakeSprite(TilePixels(source,reed),reed.Width,reed.Height,
                    new Vector2(.5f,0),PixelsPerCell,"Swamp reed "+(537+i));
            }
            LoadSequence(AngelOrb,1210);
            LoadSequence(AngelBreath,1108);
            // All sixteen effect-32 tiles use ramp two. The original shifts its
            // ramp by +2, -2, -1 or +1 according to the owner of the image.
            GhostDispersalTint[(int)Tribe.Blue]=source.Palette[blend[0x4f00]];
            GhostDispersalTint[(int)Tribe.Dakini]=source.Palette[blend[0x0f00]];
            GhostDispersalTint[(int)Tribe.Chumara]=source.Palette[blend[0x1f00]];
            GhostDispersalTint[(int)Tribe.Matak]=source.Palette[blend[0x3f00]];
            LoadSequence(GhostDispersal,1401,0f,true);
            LoadSequence(FirewarriorFire, 1120);
            LoadSequence(BlastFire, 1123);
            LoadSequence(BlastExplosion, 1099, 0f);
            LoadSequence(DiscoveryHalo, 1417);
            LoadDiscoveryGlyphs(source);

            void LoadSequence(Sprite[] frames, int first, float pivotY = .5f, bool coverageOnly=false, byte[] opacity=null)
            {
                for (int i = 0; i < frames.Length; i++)
                {
                    var tile = source.GetTile(first + i);
                    var pixels = new Color32[tile.Indices.Length];
                    for (int y = 0; y < tile.Height; y++)
                    for (int x = 0; x < tile.Width; x++)
                    {
                        int ink = tile.Indices[y * tile.Width + x];
                        if (ink < 0) continue;
                        Color32 color = coverageOnly ? new Color32(255,255,255,255) : source.Palette[blend[(ink | 15) * 256]];
                        int level=ink & 15;
                        color.a=opacity!=null && level<opacity.Length ? opacity[level] : (byte)(level*17);
                        pixels[(tile.Height - y - 1) * tile.Width + x] = color;
                    }
                    frames[i] = MakeSprite(pixels, tile.Width, tile.Height, new Vector2(.5f, pivotY),
                        PixelsPerCell, $"HFX {first + i}");
                }
            }
        }

        private Material blastImpact;
        internal Material BlastImpactMaterial()
        {
            if (!blastImpact) blastImpact = new Material(Resources.Load<Shader>("BlastImpact"));
            return blastImpact;
        }

        private void DisposeBlastArt()
        {
            if (blastImpact) Object.Destroy(blastImpact);
            foreach (var sprite in HomeSparkles) if (sprite) DestroySprite(sprite);
            foreach (var sprite in WaterSplash) if (sprite) DestroySprite(sprite);
            foreach (var sprite in BuildingSmoke) if (sprite != null) DestroySprite(sprite);
            foreach (var sprite in BuildingDust) if (sprite != null) DestroySprite(sprite);
            foreach (var bank in new[] {FirestormSmoke,VolcanoLava,VolcanoPlume,VolcanoBomb,TowerSmoke,TowerPuff,GhostDispersal,SwampMist})
                foreach (var sprite in bank) if (sprite) DestroySprite(sprite);
            foreach (var sprite in WhirlwindLayers) if (sprite!=null) DestroySprite(sprite);
            foreach (var sprite in WindDust) if (sprite!=null) DestroySprite(sprite);
            foreach (var sprite in SwampReeds) if (sprite!=null) DestroySprite(sprite);
            foreach (var sprite in AngelOrb) if (sprite!=null) DestroySprite(sprite);
            foreach (var sprite in AngelBreath) if (sprite!=null) DestroySprite(sprite);
            foreach (var sprite in FirewarriorFire) if (sprite != null) DestroySprite(sprite);
            foreach (var sprite in BlastFire) if (sprite != null) DestroySprite(sprite);
            foreach (var sprite in BlastExplosion) if (sprite != null) DestroySprite(sprite);
        }
    }
}
