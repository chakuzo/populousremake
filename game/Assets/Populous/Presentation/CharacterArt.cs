using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    public enum CharacterPose { Idle, Walk, Cast, Pray, Push, Punch, Kick, Flinch, Pushed }

    // EE's JSON tables describe a pose as a linked list of indexed sprite layers.
    // Body and shadow layers are shared. Clothing layers are authored per tribe.
    public sealed partial class CharacterArt : IDisposable
    {
        // Calibrated against the Brave and adjacent Vault of Knowledge in World 1.
        internal const float PixelsPerCell = 48f;

        [Serializable] private struct Start { public int Frame, Flipped; }
        [Serializable] private struct Frame { public int FirstElement, Next; }
        [Serializable] private struct Draw { public int Flags; }
        [Serializable] private struct Element { public int ToSprite, X, Y, Next; public Draw u; }
        [Serializable] private class StartsFile { public Start[] vectFrameStarts; }
        [Serializable] private class FramesFile { public Frame[] vectFrames; }
        [Serializable] private class ElementsFile { public Element[] vectElements; }

        internal sealed class CharacterFrame
        {
            internal readonly Sprite Sprite, CastArcs;
            private readonly BitArray body;
            private readonly int width, height;

            internal CharacterFrame(Sprite sprite, BitArray body, int width, int height, Sprite castArcs=null)
            {
                Sprite = sprite;
                CastArcs = castArcs;
                this.body = body;
                this.width = width;
                this.height = height;
            }

            internal bool ContainsBody(int x, int y) =>
                (uint)x < (uint)width && (uint)y < (uint)height && body[y * width + x];
        }

        private readonly Start[] starts;
        private readonly Frame[] frames;
        private readonly Element[] elements;
        private readonly OriginalSpriteBank bank;
        private readonly Dictionary<int, int[]> sequences = new Dictionary<int, int[]>();
        private readonly Dictionary<(int frame, Tribe tribe, UnitRole role), CharacterFrame> sprites = new();
        private readonly bool infernoSoundscape;
        private readonly OriginalVoices voices = new OriginalVoices();
        private readonly Texture2D[] swarmIcons = new Texture2D[3];
        private readonly Texture2D[] convertIcons = new Texture2D[3];
        private readonly Texture2D[] hypnosisIcons = new Texture2D[3], templeIcons = new Texture2D[3];
        private readonly Texture2D[] blastIcons = new Texture2D[3];
        private readonly Texture2D[] bridgeIcons = new Texture2D[3];
        private readonly Texture2D[] lightningIcons = new Texture2D[3];
        private readonly Texture2D[] trainingHutIcons = new Texture2D[3];
        private readonly Texture2D[] dwellingIcons = new Texture2D[3], towerIcons = new Texture2D[3];
        private readonly Dictionary<IslandSpell, Texture2D[]> additionalRunes = new();
        private readonly Texture2D[] boatIcons = new Texture2D[3], balloonIcons = new Texture2D[3], guardPostIcons = new Texture2D[3];
        private readonly Texture2D[] spyHutIcons = new Texture2D[3];
        private readonly Texture2D[] firewarriorHutIcons = new Texture2D[3];
        internal Texture2D GetSettlementIcon(int model, bool pressed) =>
            (model switch { 4 => towerIcons, 5 => templeIcons, 6 => spyHutIcons, 7 => trainingHutIcons, 8 => firewarriorHutIcons, 13 or 14 => boatIcons, 15 or 16 => balloonIcons, 17 => guardPostIcons, _ => dwellingIcons })[pressed ? 2 : 0];

        private CharacterArt(string directory, int levelNumber)
        {
            var data = Path.Combine(directory, "data");
            starts = JsonUtility.FromJson<StartsFile>(File.ReadAllText(Path.Combine(data, "framestarts.json")))?.vectFrameStarts;
            frames = JsonUtility.FromJson<FramesFile>(File.ReadAllText(Path.Combine(data, "frames.json")))?.vectFrames;
            elements = JsonUtility.FromJson<ElementsFile>(File.ReadAllText(Path.Combine(data, "elements.json")))?.vectElements;
            if (starts == null || starts.Length < 784 || frames == null || elements == null)
                throw new InvalidDataException("Missing character animation tables in the Enhanced Edition data folder.");

            // LevelType in the original v2 level header selects one of 36 palettes.
            var header = File.ReadAllBytes(Path.Combine(directory, "levels", $"levl{2000 + levelNumber}.hdr"));
            if (header.Length <= 96 || header[96] >= 36)
                throw new InvalidDataException("Invalid landscape palette in the level header.");
            char suffix = "0123456789abcdefghijklmnopqrstuvwxyz"[header[96]];
            infernoSoundscape = suffix == 'u';
            string palette = Path.Combine(data, $"pal0-{suffix}.dat");
            bank = new OriginalSpriteBank(Path.Combine(data, "HSPR0-0.DAT"), palette);
            LoadSpellArt(Path.Combine(data, "hfx0-0.dat"), palette);
            string lettering = Path.Combine(data, "font3-0.dat");
            if (File.Exists(lettering)) panelLetters=LoadLetters(new OriginalSpriteBank(lettering, palette),letterRects);
            string articleFont=Path.Combine(data,"font4-0.dat");
            if (File.Exists(articleFont)) bookLetters=LoadLetters(new OriginalSpriteBank(articleFont,palette),bookRects);
            string lifeFont=Path.Combine(data,"f00t10-0.dat");
            if (File.Exists(lifeFont)) lifeLetters=LoadLetters(new OriginalSpriteBank(lifeFont,palette),lifeRects);
            string hintFont=Path.Combine(data,"f00t4-0.dat");
            if (File.Exists(hintFont)) hintLetters=LoadLetters(new OriginalSpriteBank(hintFont,palette),hintRects);
            string largeHintFont=Path.Combine(data,"f00t3-0.dat");
            if (File.Exists(largeHintFont)) largeHintLetters=LoadLetters(new OriginalSpriteBank(largeHintFont,palette),largeHintRects);
        }

        public static CharacterArt Load(string gameDirectory, int levelNumber = 1)
        {
            var art = new CharacterArt(gameDirectory, levelNumber);
            try
            {
                art.voices.Load(Path.Combine(gameDirectory, "Sound"), art.infernoSoundscape);
                // Validate both units before the scene accepts this installation.
                art.GetPortrait(true);
                art.GetPortrait(false);
                art.CreateRecruitFlash();
                return art;
            }
            catch
            {
                art.Dispose();
                throw;
            }
        }

        public Texture2D GetPortrait(bool isShaman, bool isDakini = false)
        {
            return GetFrame(isShaman, CharacterPose.Idle, 0, 0f, 0f, out _, out _, isDakini ? Tribe.Dakini : Tribe.Blue).Sprite.texture;
        }

        public Texture2D GetPortrait(UnitRole role)
        {
            return GetFrame(role == UnitRole.Shaman, CharacterPose.Idle, 0, 0f, 0f, out _, out _,
                role: role).Sprite.texture;
        }

        internal AudioClip LandscapeSound(string cue) => voices.Next(cue);
        public AudioClip ShoreAmbience => voices.ShoreAmbience;
        internal IReadOnlyList<string> GameMusic => voices.GameMusic;
        internal IReadOnlyList<string> FightStarts => voices.FightStarts;
        internal IReadOnlyList<string> FightLoops => voices.FightLoops;
        internal Texture2D GetSpellIcon(IslandSpell spell, bool available, bool clicked)
        {
            if (additionalRunes.TryGetValue(spell,out var rune)) return rune[clicked ? 2 : available ? 0 : 1];
            var icons = spell switch
            {
                IslandSpell.Blast => blastIcons, IslandSpell.Lightning => lightningIcons,
                IslandSpell.Swarm => swarmIcons, IslandSpell.Convert => convertIcons, IslandSpell.Hypnotism => hypnosisIcons, _ => bridgeIcons
            };
            return icons[clicked ? 2 : available ? 0 : 1];
        }

        internal Texture2D GetTrainingHutIcon(bool available, bool clicked)
        {
            return trainingHutIcons[clicked ? 2 : available ? 0 : 1];
        }

        internal Texture2D GetTrainingHutIcon(bool armed) => GetTrainingHutIcon(true, armed);

        private void LoadSpellArt(string path, string palette)
        {
            try
            {
                var hud = new OriginalSpriteBank(path, palette);
                LoadPanelArt(hud);
                var blend=Path.Combine(Path.GetDirectoryName(palette),Path.GetFileName(palette).Replace("pal0-","ghost0-"));
                if (File.Exists(blend)) LoadFollowerBlend(hud,File.ReadAllBytes(blend));
                // Available, unavailable and pressed entries from EE 4752's SpellTypeInfo.
                for (int state = 0; state < bridgeIcons.Length; state++)
                {
                    swarmIcons[state] = CreateTileTexture(hud, 358 + state * 18, $"Swarm icon {state}");
                    convertIcons[state] = CreateTileTexture(hud, 370 + state * 18, $"Convert icon {state}");
                    hypnosisIcons[state] = CreateTileTexture(hud, 360 + state * 18, $"Hypnotism icon {state}");
                    boatIcons[state] = CreateTileTexture(hud, 1034 + state * 9, $"Boat hut icon {state}");
                    balloonIcons[state] = CreateTileTexture(hud, 1035 + state * 9, $"Balloon hut icon {state}");
                    guardPostIcons[state] = CreateTileTexture(hud, 1036 + state * 9, $"Guard post icon {state}");
                    spyHutIcons[state] = CreateTileTexture(hud, 1033 + state * 9, $"Spy hut icon {state}");
                    templeIcons[state] = CreateTileTexture(hud, 1032 + state * 9, $"Temple icon {state}");
                    blastIcons[state] = CreateTileTexture(hud, 355 + state * 18, $"Blast icon {state}");
                    bridgeIcons[state] = CreateTileTexture(hud, 365 + state * 18, $"Land Bridge icon {state}");
                    lightningIcons[state] = CreateTileTexture(hud, 356 + state * 18, $"Lightning icon {state}");
                    trainingHutIcons[state] = CreateTileTexture(hud, 1030 + state * 9, $"Warrior Training Hut icon {state}");
                    dwellingIcons[state] = CreateTileTexture(hud, 1028 + state * 9, $"Hut icon {state}");
                    towerIcons[state] = CreateTileTexture(hud, 1029 + state * 9, $"Guard tower icon {state}");
                    firewarriorHutIcons[state] = CreateTileTexture(hud, 1031 + state * 9, $"Firewarrior hut icon {state}");
                }
                foreach (var spell in new[] {IslandSpell.Invisibility, IslandSpell.GhostArmy, IslandSpell.AngelOfDeath, IslandSpell.Flatten,
                    IslandSpell.MagicalShield, IslandSpell.Firestorm, IslandSpell.Volcano, IslandSpell.Earthquake,
                    IslandSpell.Erosion, IslandSpell.Swamp, IslandSpell.Whirlwind, IslandSpell.Armageddon, IslandSpell.Bloodlust, IslandSpell.Teleport})
                {
                    var runes = new Texture2D[3];
                    additionalRunes[spell] = runes;
                    for (int state = 0; state < runes.Length; state++)
                    {
                        int tile = spell switch { IslandSpell.MagicalShield => 408+state,
                            IslandSpell.Armageddon => 354+18*state, IslandSpell.Bloodlust => 411+state,
                            IslandSpell.Teleport => 371+18*state, _ => 353+(int)spell+18*state };
                        runes[state] = CreateTileTexture(hud,tile,$"{spell} icon {state}");
                    }
                }
                LoadLightningArt(hud);
                LoadConvertArt(hud);
                LoadHypnotismArt(hud);
                LoadWindTimberArt(hud);
                string blendFile = Path.GetFileName(palette).Replace("pal0-", "al0-");
                LoadBlastArt(hud, Path.Combine(Path.GetDirectoryName(palette), blendFile));
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                // HUD callers may supply a plain button for installations missing this bank.
            }
        }

        internal static Texture2D CreateTileTexture(OriginalSpriteBank source, int id, string name, bool keepReadable = false)
        {
            var tile = source.GetTile(id);
            return MakeTexture(TilePixels(source, tile), tile.Width, tile.Height, name, keepReadable);
        }

        private static Color32[] TilePixels(OriginalSpriteBank source, OriginalSpriteBank.Tile tile)
        {
            var pixels = new Color32[tile.Indices.Length];
            for (int y = 0; y < tile.Height; y++)
            for (int x = 0; x < tile.Width; x++)
            {
                int index = tile.Indices[y * tile.Width + x];
                if (index >= 0) pixels[(tile.Height - 1 - y) * tile.Width + x] = source.Palette[index];
            }
            return pixels;
        }

        internal AudioClip SelectionVoice(UnitRole role) => voices.Next(role switch
        {
            UnitRole.Shaman => "SHAM_SELECTED", UnitRole.Preacher => "BOW_PRE", UnitRole.Spy => "BOW_SPY", _ => "BOW"
        });
        internal AudioClip MoveVoice(UnitRole role, int count = 1)
        {
            if (role == UnitRole.Shaman) return voices.Next("SHAM_AFFIRM");
            if (role != UnitRole.Spy && role != UnitRole.Preacher) return voices.Next("OK1");
            string family = role == UnitRole.Spy ? "_SPY" : "_PRE";
            string size = count switch { 1 => "OK1", 2 => "OK2", 3 => "OK3", _ => "OK99" };
            var clip = voices.Next(size + family);
            return clip || count == 1 ? clip : voices.Next("OK1" + family);
        }
        internal AudioClip BridgeVoice() => voices.Next("SHAM_BRDGE");
        internal AudioClip BridgeGroundSound() => voices.Next("BUILD_BRIDGE");
        internal AudioClip PrayerVoice() => voices.Next("HEADPRAY");
        internal AudioClip FightSound(string eventName) => voices.Next(eventName);
        internal AudioClip WorkSound(HutWorkAction work) => work switch
        {
            HutWorkAction.Chop => voices.Next("CHOP_WOOD"),
            HutWorkAction.Stomp => voices.Next("STOMP"),
            HutWorkAction.Build => voices.Next("BUILD"),
            _ => null
        };
        internal AudioClip DiscoverySound(DiscoveryCue cue) => voices.Next(cue == DiscoveryCue.Reveal ? "DISCOVERY" : "DISCOVERY_S");

        private static int FirstDirection(bool shaman, CharacterPose pose)
        {
            // Verified with the EE 4752 person-animation setters on both tribes.
            switch (pose)
            {
                case CharacterPose.Walk: return shaman ? 616 : 40;
                case CharacterPose.Cast: return shaman ? 520 : 48;
                case CharacterPose.Pray: return shaman ? 744 : 64;
                case CharacterPose.Push: return shaman ? 456 : 120;
                case CharacterPose.Punch: return shaman ? 456 : 104;
                case CharacterPose.Kick: return shaman ? 552 : 200;
                case CharacterPose.Flinch: return shaman ? 424 : 112;
                case CharacterPose.Pushed: return shaman ? 424 : 128;
                default: return shaman ? 424 : 48;
            }
        }

        internal CharacterFrame GetFrame(bool shaman, CharacterPose pose, int direction, float elapsed, float progress,
                                         out bool mirror, out int index, Tribe tribe = Tribe.Blue, int drawOverride = -1,
                                         UnitRole role = UnitRole.Brave, int frameOverride = -1)
        {
            int first = drawOverride >= 0 ? drawOverride : FirstDirection(shaman, pose);
            // Shaman poses have a separate set of eight directions for each tribe.
            // Braves and Warriors instead select the owning tribe's layers within the same frames.
            if (shaman && first >= 424 && first <= 744) first += 8 * (int)tribe;
            Start start = starts[first + direction];
            mirror = start.Flipped != 0;
            if (!sequences.TryGetValue(start.Frame, out var sequence))
            {
                var chain = new List<int>();
                int cursor = start.Frame;
                do
                {
                    if (cursor <= 0 || cursor >= frames.Length || chain.Count >= 255)
                        throw new InvalidDataException($"Invalid frame chain at animation {first + direction}.");
                    chain.Add(cursor);
                    cursor = frames[cursor].Next;
                } while (cursor != start.Frame && cursor != 0);
                sequence = chain.ToArray();
                sequences.Add(start.Frame, sequence);
            }

            // Ordinary walking advances one source frame each simulation turn.
            // Casts and strikes can supply their own progress or exact frame.
            index = frameOverride >= 0 ? frameOverride % sequence.Length : progress >= 0f
                ? Mathf.Min(sequence.Length - 1, (int)(Mathf.Clamp01(progress) * sequence.Length))
                : (int)(elapsed * (pose == CharacterPose.Idle ? 6f : 12f)) % sequence.Length;
            int frame = sequence[index];
            var key = (frame, tribe, role);
            if (!sprites.TryGetValue(key, out var sprite))
                sprites.Add(key, sprite = ComposeFrame(frame, tribe, role, shaman && first is >=520 and <552));
            return sprite;
        }

        private CharacterFrame ComposeFrame(int frame, Tribe tribe, UnitRole role, bool casting)
        {
            var layers = new List<(Element element, OriginalSpriteBank.Tile tile)>();
            int left = 0, right = 1, top = 0, bottom = 1;
            int count = 0;
            for (int i = frames[frame].FirstElement; i != 0 && i != 65535; i = elements[i].Next)
            {
                if (i < 0 || i >= elements.Length || ++count > 64)
                    throw new InvalidDataException($"Invalid layer chain at frame {frame}.");
                var entry = elements[i];
                int group = (entry.u.Flags >> 4) & 31;
                int version = entry.u.Flags >> 9;
                int id = entry.ToSprite / 8;
                // EE person draw tables 15, 16 and 18 select the specialist equipment.
                // The Firewarrior firing and Preacher book sequences have self-contained frames.
                bool visible = group switch
                {
                    0 => true,
                    1 => version == (int)tribe,
                    2 => (role == UnitRole.Warrior && version == 2) || (role == UnitRole.Firewarrior && version == 1) ||
                         (role == UnitRole.Spy && version == 3),
                    3 => role == UnitRole.Preacher && version == 1,
                    _ => false
                };
                if (id == 0 || entry.ToSprite == 65528 || !visible)
                    continue;
                var tile = bank.GetTile(id);
                layers.Add((entry, tile));
                left = Math.Min(left, entry.X);
                right = Math.Max(right, entry.X + tile.Width);
                top = Math.Min(top, entry.Y);
                bottom = Math.Max(bottom, entry.Y + tile.Height);
            }

            int width = right - left, height = bottom - top;
            if (width > 512 || height > 512 || layers.Count == 0)
                throw new InvalidDataException($"Invalid bounds for character frame {frame}.");
            var pixels = new Color32[width * height];
            var body = new BitArray(pixels.Length);
            Color32[] arcPixels=null;
            foreach (var (entry, tile) in layers)
            {
                var flags = entry.u.Flags;
                bool shadow = (flags >> 4) == 32;
                for (int y = 0; y < tile.Height; y++)
                {
                    int destRow = (bottom - 1 - entry.Y - y) * width + entry.X - left;
                    int srcRow = ((flags & 2) == 0 ? y : tile.Height - 1 - y) * tile.Width;
                    for (int x = 0; x < tile.Width; x++)
                    {
                        int index = tile.Indices[srcRow + ((flags & 1) == 0 ? x : tile.Width - 1 - x)];
                        if (index < 0) continue;
                        int dest = destRow + x;
                        pixels[dest] = shadow ? ApplyShadow(pixels[dest]) : bank.Palette[index];
                        if (!shadow) body[dest] = true;
                        // The cast drawing bakes the electric arcs into the body tile in six purple palette entries.
                        if (casting && !shadow && index>=210 && index<=215)
                        {
                            arcPixels ??= new Color32[pixels.Length];
                            arcPixels[dest]=bank.Palette[index];
                        }
                    }
                }
            }
            var pivot = new Vector2(-left / (float)width, bottom / (float)height);
            var sprite = MakeSprite(pixels, width, height, pivot, PixelsPerCell, $"Original character {frame}");
            var arcs=arcPixels==null ? null : MakeSprite(arcPixels,width,height,pivot,PixelsPerCell,$"Staff arcs {frame}");
            return new CharacterFrame(sprite,body,width,height,arcs);
        }

        private static Color32 ApplyShadow(Color32 pixel)
        {
            if (pixel.a == 0) return new Color32(0, 0, 0, 110);
            return Color32.Lerp(pixel, new Color32(0, 0, 0, 255), 110f / 255f);
        }

        private static Sprite MakeSprite(Color32[] pixels, int width, int height, Vector2 pivot, float pixelsPerUnit, string name)
        {
            var texture = MakeTexture(pixels, width, height, name);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }

        private static Texture2D MakeTexture(Color32[] pixels, int width, int height, string name, bool keepReadable = false)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, !keepReadable);
            return texture;
        }

        private Material spriteSpirit;

        internal Material SpiritMaterial()
        {
            if (spriteSpirit) return spriteSpirit;
            spriteSpirit=new Material(Resources.Load<Shader>("SpiritGlass"));
            var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            spriteSpirit.SetFloat("_SceneColour",pipeline && pipeline.supportsCameraOpaqueTexture ? 1 : 0);
            return spriteSpirit;
        }

        public void Dispose()
        {
            if (spriteSpirit) UnityEngine.Object.Destroy(spriteSpirit);
            DisposePanelArt();
            DisposeSwarmArt();
            DisposeLightningArt();
            DisposeConvertArt();
            DisposeHypnotismArt();
            DisposeBlastArt();
            foreach (var sprite in WindBranchFrames) if (sprite) DestroySprite(sprite);
            if (LooseTimber) DestroySprite(LooseTimber);
            DisposeDiscoveryArt();
            foreach (var frame in sprites.Values)
            {
                DestroySprite(frame.Sprite);
                if (frame.CastArcs) DestroySprite(frame.CastArcs);
            }
            sprites.Clear();
            for (int i = 0; i < bridgeIcons.Length; i++)
            {
                if (swarmIcons[i] != null) UnityEngine.Object.Destroy(swarmIcons[i]);
                if (convertIcons[i] != null) UnityEngine.Object.Destroy(convertIcons[i]);
                if (hypnosisIcons[i] != null) UnityEngine.Object.Destroy(hypnosisIcons[i]);
                foreach (var runes in additionalRunes.Values) if (runes[i] != null) UnityEngine.Object.Destroy(runes[i]);
                if (boatIcons[i]) UnityEngine.Object.Destroy(boatIcons[i]);
                if (guardPostIcons[i]) UnityEngine.Object.Destroy(guardPostIcons[i]);
                if (balloonIcons[i]) UnityEngine.Object.Destroy(balloonIcons[i]);
                if (spyHutIcons[i] != null) UnityEngine.Object.Destroy(spyHutIcons[i]);
                if (templeIcons[i] != null) UnityEngine.Object.Destroy(templeIcons[i]);
                if (blastIcons[i] != null) UnityEngine.Object.Destroy(blastIcons[i]);
                if (bridgeIcons[i] != null) UnityEngine.Object.Destroy(bridgeIcons[i]);
                bridgeIcons[i] = null;
                if (lightningIcons[i] != null) UnityEngine.Object.Destroy(lightningIcons[i]);
                lightningIcons[i] = null;
                if (trainingHutIcons[i] != null) UnityEngine.Object.Destroy(trainingHutIcons[i]);
                if (dwellingIcons[i] != null) UnityEngine.Object.Destroy(dwellingIcons[i]);
                if (towerIcons[i] != null) UnityEngine.Object.Destroy(towerIcons[i]);
                if (firewarriorHutIcons[i] != null) UnityEngine.Object.Destroy(firewarriorHutIcons[i]);
                trainingHutIcons[i] = null;
            }
            voices.Dispose();
        }

        private static void DestroySprite(Sprite sprite)
        {
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }
    }
}
