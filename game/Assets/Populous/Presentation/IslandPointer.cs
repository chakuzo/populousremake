using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    internal enum PointerState { Arrow, Move, MoveBlocked, Spell, SpellBlocked, SpellOutOfRange, SpellArrowOnly, Worship, Attack, BuildPlan, BuildPlanBlocked, Build, Enter, GrabTerrain, Query, GatherWood, PickUpWood, Guard, Mask, Ignite, Preach }

    internal sealed partial class IslandPointer : IDisposable
    {
        private const int Blast = 41, Swarm = 46, Arrow = 14, Query = 13, SpellArrow = 30, LandBridge = 48, Lightning = 49, Walking = 80, Blocked = 589;
        private readonly Dictionary<int, Texture2D> textures = new Dictionary<int, Texture2D>();
        internal Texture2D Timber => textures[107];
        private const int Pan = 28;
        private readonly Texture2D[] commandDigits = new Texture2D[10];
        private static int PixelScale => Mathf.Max(1, Mathf.RoundToInt(Screen.height / 720f));
        private readonly Dictionary<int, Texture2D> scaledCursors = new Dictionary<int, Texture2D>();
        private Texture2D activeCursor;
        private int cursorScale;

        internal static IslandPointer Load(string directory, char landscapeSet)
        {
            var pointer = new IslandPointer();
            try
            {
                string data = Path.Combine(directory, "data");
                string palette = Path.Combine(data, $"pal0-{landscapeSet}.dat");
                var bank = new OriginalSpriteBank(Path.Combine(data, "point0-0.dat"), palette);
                pointer.LoadTile(bank, Query);
                pointer.LoadTile(bank, Arrow);
                pointer.LoadTile(bank, Pan);
                pointer.LoadTile(bank, LandBridge);
                pointer.LoadTile(bank, Lightning);
                pointer.LoadTile(bank, Blast);
                pointer.LoadTile(bank, Swarm);
                foreach (int glyph in new[] {38,39,40,43,44,45,50,51,52,53,54,55,56,57}) pointer.LoadTile(bank, glyph);
                pointer.LoadTile(bank, 42);
                pointer.LoadTile(bank, 47);
                for (int i = 58; i <= 66; i++) pointer.LoadTile(bank, i);
                for (int i = 90; i < 106; i++) pointer.LoadTile(bank, i);
                for (int i = 106; i < 112; i++) pointer.LoadTile(bank, i);
                for (int i = 0; i < 4; i++)
                {
                    pointer.LoadTile(bank, SpellArrow + i);
                    pointer.LoadTile(bank, Walking + i);
                }
                var effects = new OriginalSpriteBank(Path.Combine(data, "hfx0-0.dat"), palette);
                for (int i = 84; i < 90; i++) pointer.LoadTile(bank, i);
                for (int i = 126; i < 132; i++) pointer.LoadTile(bank, i);
                pointer.LoadTile(effects, Blocked);
                var numberFile=Path.Combine(data,"f00t1-0.dat");
                if (File.Exists(numberFile))
                {
                    var numbers=new OriginalSpriteBank(numberFile,palette);
                    for (int i = 0; i < pointer.commandDigits.Length; i++)
                        pointer.commandDigits[i] = CharacterArt.CreateTileTexture(numbers, 16 + i, "Group count " + i);
                }
                return pointer;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
            {
                pointer.Dispose();
                Debug.LogWarning("Using the system pointer: " + e.Message);
                return null;
            }
        }

        private void LoadTile(OriginalSpriteBank bank, int id)
        {
            bool cursor = id == Query || id == Arrow || id == Pan || (id >= SpellArrow && id < SpellArrow + 4);
            textures.Add(id, CharacterArt.CreateTileTexture(bank, id, $"Original pointer sprite {id}", cursor));
        }

        internal void Draw(Vector2 position, PointerState state, int turn, IslandSpell spellKind = IslandSpell.LandBridge,
            int buildingModel = 7, int commandCount = 0, bool compactCount = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 pixel = new Vector2(Mathf.Floor(position.x), Mathf.Floor(position.y));
            if (!Application.isFocused || pixel.x < 0 || pixel.y < 0 || pixel.x >= Screen.width || pixel.y >= Screen.height)
            {
                Release();
                return;
            }
            if(IslandHud.Modern) { DrawSunCursor(pixel,state,false,spellKind,buildingModel,commandCount); return; }
            int shimmerFrame = (int)(Time.unscaledTimeAsDouble * 30) & 3;
            bool casting = state == PointerState.Spell || state == PointerState.SpellBlocked ||
                state == PointerState.SpellOutOfRange || state == PointerState.SpellArrowOnly;
            int cursorId = state == PointerState.Query ? Query : state == PointerState.GrabTerrain ? Pan : casting ? SpellArrow + shimmerFrame : Arrow;
            SetPointer(cursorId);
            if (state != PointerState.GrabTerrain)
                DrawSprites(pixel, state, turn, shimmerFrame, spellKind, false, buildingModel,commandCount,compactCount);
        }

        private void SetPointer(int id)
        {
            int scale = PixelScale;
            if (cursorScale != scale)
            {
                Release();
                ClearScaledCursors();
                cursorScale = scale;
            }
            Texture2D texture = textures[id];
            if (scale > 1)
            {
                if (!scaledCursors.TryGetValue(id, out Texture2D scaled))
                {
                    var original = texture.GetPixels32();
                    int width = texture.width * scale, height = texture.height * scale;
                    var pixels = new Color32[width * height];
                    for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        pixels[y * width + x] = original[(y / scale) * texture.width + x / scale];
                    scaled = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    scaled.SetPixels32(pixels);
                    scaled.Apply(false, false);
                    scaledCursors.Add(id, scaled);
                }
                texture = scaled;
            }
            if (texture == activeCursor) return;
            Vector2 hotspot = id == Pan ? new Vector2(texture.width / 2, texture.height / 2) : Vector2.zero;
            Cursor.SetCursor(texture, hotspot, CursorMode.Auto);
            activeCursor = texture;
        }

        private void ClearScaledCursors()
        {
            foreach (var cursor in scaledCursors.Values) UnityEngine.Object.Destroy(cursor);
            scaledCursors.Clear();
        }

        // In the original framebuffer the contextual glyphs are drawn before the pointer at the hotspot.
        internal void DrawSprites(Vector2 pixel, PointerState state, int turn, int shimmerFrame,
            IslandSpell spellKind = IslandSpell.LandBridge, bool drawArrow = true, int buildingModel = 7,
            int commandCount = 0, bool compactCount = false)
        {
            if(IslandHud.Modern) { DrawSunCursor(pixel,state,drawArrow,spellKind,buildingModel,commandCount); return; }
            bool showCount = commandCount > 0 && commandDigits[0] &&
                state is PointerState.Move or PointerState.MoveBlocked or PointerState.Worship or PointerState.Attack or
                    PointerState.GatherWood or PointerState.PickUpWood or PointerState.Build or PointerState.Enter;
            int offset = 0, place = 1;
            if (showCount)
            {
                offset = 12;
                int digitAdvance = compactCount ? 4 : 6;
                for (int remaining = commandCount; remaining > 0; remaining /= 10)
                {
                    // The native layout narrows its digit advances at 100 followers.
                    offset += remaining % 10 == 1 ? 2 : digitAdvance;
                    if (remaining >= 10) place *= 10;
                }
            }
            bool spell = state == PointerState.Spell || state == PointerState.SpellBlocked || state == PointerState.SpellOutOfRange;
            if (spell)
            {
                var (glyph, blockX, blockY) = spellKind switch
                {
                    IslandSpell.Blast => (Blast, 11, -7), IslandSpell.Swarm => (Swarm, 18, -8),
                    IslandSpell.Convert => (42, 14, -7),
                    IslandSpell.Hypnotism => (47,12,-6), IslandSpell.Flatten => (51,11,-6),
                    IslandSpell.Whirlwind => (44,13,-7), IslandSpell.Swamp => (53,15,-7),
                    IslandSpell.Erosion => (50,15,-7), IslandSpell.Earthquake => (52,12,-7),
                    IslandSpell.Firestorm => (54,14,-7), IslandSpell.Volcano => (56,15,-6),
                    IslandSpell.GhostArmy => (43,13,-6), IslandSpell.AngelOfDeath => (55,14,-7),
                    IslandSpell.Armageddon => (40,12,-7), IslandSpell.Bloodlust => (38,13,-7), IslandSpell.Teleport => (57,16,-6),
                    IslandSpell.Invisibility => (45,14,-7), IslandSpell.MagicalShield => (39,12,-8),
                    IslandSpell.Lightning => (Lightning, 10, -8), _ => (LandBridge, 14, -7)
                };
                DrawTile(glyph, 0, -16);
                if (state != PointerState.Spell) DrawTile(Blocked, blockX, blockY);
                if (state == PointerState.SpellOutOfRange) DrawTile(Walking + (turn & 3), 31, -16);
            }
            else if (state == PointerState.Move || state == PointerState.MoveBlocked)
            {
                DrawTile(Walking + (state == PointerState.MoveBlocked && !showCount ? 0 : turn & 3), offset, -16);
                if (state == PointerState.MoveBlocked) DrawTile(Blocked, offset-3, -5);
            }
            else if (state == PointerState.Worship)
            {
                int phase = turn % 10;
                DrawTile(126 + (phase < 6 ? phase : 10 - phase), offset, -16);
            }
            else if (state == PointerState.GatherWood) DrawTile(94 + turn % 6, offset, -16);
            else if (state == PointerState.PickUpWood) DrawTile(100 + turn % 6, offset, -16);
            else if (state == PointerState.Attack)
                DrawTile(84 + turn % 6, offset, -16);
            else if (state is PointerState.BuildPlan or PointerState.BuildPlanBlocked)
            {
                DrawTile(buildingModel switch { 1 => 58, 4 => 59, 5 => 62, 6 => 63, 8 => 61,
                    13 => 64, 15 => 65, 17 => 66, _ => 60 }, 0, -16);
                if (state==PointerState.BuildPlanBlocked) DrawTile(Blocked,13,-5);
            }
            else if (state == PointerState.Build)
                DrawTile(106 + turn % 6, offset, -16);
            else if (state == PointerState.Enter)
                DrawTile(90 + turn % 4, offset, -16);
            if (showCount)
            {
                int x = 15;
                for (; place > 0; place /= 10)
                {
                    var digit = commandDigits[commandCount / place % 10];
                    GUI.DrawTexture(new Rect(pixel.x + x * PixelScale, pixel.y - 2 * PixelScale,
                        digit.width * PixelScale, digit.height * PixelScale), digit);
                    x += digit.width;
                }
            }
            if (drawArrow) DrawTile(state == PointerState.Query ? Query : spell || state == PointerState.SpellArrowOnly ? SpellArrow + shimmerFrame : Arrow, 0, 0);

            void DrawTile(int id, int dx, int dy)
            {
                Texture2D texture = textures[id];
                var rect = new Rect(pixel.x + dx * PixelScale, pixel.y + dy * PixelScale, texture.width * PixelScale, texture.height * PixelScale);
                GUI.DrawTexture(rect, texture);
            }
        }

        internal void Release()
        {
            RestoreHardwarePointer();
            if (activeCursor == null) return;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            activeCursor = null;
        }

        public void Dispose()
        {
            Release();
            ClearScaledCursors();
            ClearSunCursors();
            foreach (Texture2D texture in textures.Values) UnityEngine.Object.Destroy(texture);
            foreach (var digit in commandDigits) if (digit) UnityEngine.Object.Destroy(digit);
            textures.Clear();
        }
    }
}
