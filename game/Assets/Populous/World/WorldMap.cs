using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    /// <summary>A classic level, in wrapped map cells and unsigned game-height units.</summary>
    public sealed partial class WorldMap : IPlayfield, ICellNavigation
    {
        const int ClassicWidth = 128;
        // Unity displays one map at a time. Static projection helpers use only
        // the active view. Constructing a preview or replay cannot change it.
        internal static int Width { get; private set; } = ClassicWidth;
        internal void ActivateView() => Width = Size;
        // Rendered ground picks and airborne followers in the original use the same vertical scale.
        internal const float HeightScale = 0.00382f;
        const int SampleCount = ClassicWidth * ClassicWidth;
        const int ThingOffset = SampleCount * 5 + 4 * 16 + 3;
        const int ThingCount = 2000;
        const int ThingSize = 55;

        readonly ushort[] heights;
        readonly List<Vector2Int> braves = new List<Vector2Int>();
        readonly List<Vector2Int> heads = new List<Vector2Int>();
        internal readonly List<(int x, int z, int wood)> Trees = new List<(int, int, int)>();
        internal TrainingHutPlacement HutPlacement { get; private set; }
        readonly Dictionary<Vector2Int, WorshipTrigger> worshipTriggers = new Dictionary<Vector2Int, WorshipTrigger>();
        internal readonly List<LevelObject> Objects = new List<LevelObject>();
        internal event Action<int, int> HeightChanged;
        internal uint HeightRevision { get; private set; }
        public int Size { get; }
        public int WaterHeight => 0;
        public BuildingPlots Buildings { get; }

        private WorldMap(int size = ClassicWidth)
        {
            Size = size;
            heights = new ushort[size * size];
            Buildings = new BuildingPlots(size);
        }
        public Vector2Int ShamanSpawn { get; private set; }
        public Vector2Int BraveSpawn => braves[0];
        public IReadOnlyList<Vector2Int> BraveSpawns => braves;
        public IReadOnlyList<Vector2Int> StoneHeads => heads;
        internal Vector2Int? LandBridgeHead { get; private set; }
        internal Vector2Int? LightningHead { get; private set; }
        internal Vector2Int? FirestormHead { get; private set; }
        internal Vector2Int FirestormMarker { get; private set; }
        internal Vector2Int? WarriorVault { get; private set; }
        internal Vector2Int? VaultGuardSpawn { get; private set; }
        internal readonly List<(int model, int x, int z)> DakiniBuildings = new List<(int, int, int)>();
        internal readonly List<(UnitRole role, int x, int z)> DakiniVillage = new List<(UnitRole, int, int)>();
        internal readonly List<(Tribe tribe, UnitRole role, int x, int z)> Opponents = new();
        internal readonly List<(float x, float z)> Wildmen = new();
        internal WorshipTrigger GetWorshipTrigger(Vector2Int cell) => worshipTriggers[cell];
        internal char LandscapeSet { get; private set; }
        internal int ObjectBank { get; private set; }
        private bool cellNavigation;
        private WalkingTerrain walkingTerrain;
        WalkCell ICellNavigation.WalkCell(int x,int z) => (walkingTerrain??=new WalkingTerrain(this)).At(x,z);
        ushort ICellNavigation.ShoreMask(int x,int z) => (walkingTerrain??=new WalkingTerrain(this)).ShoreMask(x,z);
        bool ICellNavigation.UsesCellHeights => cellNavigation;
        uint ICellNavigation.FootingRevision => HeightRevision;
        int ICellNavigation.WalkHeight(int x, int z) => cellNavigation ? ((ICellNavigation)this).WalkCell(x,z).Height : GetHeight(x,z);

        public static WorldMap Load(string gameDirectory, int levelNumber = 1)
        {
            string stem = Path.Combine(gameDirectory, "levels", $"levl{2000 + levelNumber}");
            byte[] data = File.ReadAllBytes(stem + ".dat");
            byte[] header = File.ReadAllBytes(stem + ".hdr");
            // The original V2 layout has three byte grids after the 16-bit altitude
            // grid, four player records, sunlight, 2000 packed things and 50 access records.
            if (data.Length != ThingOffset + ThingCount * ThingSize + 150 || header.Length < 98)
                throw new InvalidDataException($"Level {levelNumber} requires a classic V2 level and its header.");
            const string names = "0123456789abcdefghijklmnopqrstuvwxyz";
            if (header[96] >= names.Length)
                throw new InvalidDataException($"Level {levelNumber} has an unknown landscape set.");
            var map = new WorldMap { LandscapeSet = names[header[96]], ObjectBank = header[97] };
            map.HutPlacement = new TrainingHutPlacement(map);
            for (int i = 0; i < SampleCount; i++)
                map.heights[i] = ReadWord(data, 2 * i);
            var dormantHeads = new HashSet<int>();
            if (levelNumber==23)
                for (int i=0;i<ThingCount;i++)
                {
                    int record=ThingOffset+i*ThingSize;
                    if (data[record]!=6 || data[record+1]!=6) continue;
                    for (int link=0;link<10;link++)
                    {
                        int next=ReadWord(data,record+13+link*2)-1;
                        if ((uint)next>=ThingCount) continue;
                        int linked=ThingOffset+next*ThingSize;
                        if (data[linked]==9 && data[linked+1]==5) dormantHeads.Add(next);
                    }
                }
            bool hasShaman = false;
            var dakiniBraves = new List<Vector2Int>();
            for (int i = 0; i < ThingCount; i++)
            {
                int off = ThingOffset + i * ThingSize;
                byte model = data[off];
                byte type = data[off + 1];
                byte owner = data[off + 2];
                if (dormantHeads.Contains(i)) continue;
                int x = ReadWord(data, off + 3);
                int z = ReadWord(data, off + 5);
                var cell = new Vector2Int(x >> 9, z >> 9);
                if (type == 1 && model == 1 && (owner == 255 || owner == 8))
                    map.Wildmen.Add((x / 512f - .5f, z / 512f - .5f));
                if (type != 0) map.HutPlacement.AddLevelObject(type, model, owner, cell.x, cell.y);
                if (type == 5 && model >= 1 && model <= 6)
                    map.Trees.Add((cell.x, cell.y, 400));
                if (type == 1 && owner == 0)
                {
                    if (model == 7)
                    {
                        map.ShamanSpawn = cell;
                        hasShaman = true;
                    }
                    if (model == 2)
                        map.braves.Add(cell);
                }
                if (type == 5 && model == 9)
                    map.heads.Add(cell);
                if (type == 1 && owner == 1 && model == 2)
                    dakiniBraves.Add(cell);
                if (type == 1 && owner >= 1 && owner <= 3 && (model == 2 || model == 3 || model == 7))
                {
                    var role = model == 7 ? UnitRole.Shaman : model == 3 ? UnitRole.Warrior : UnitRole.Brave;
                    map.Opponents.Add(((Tribe)owner, role, cell.x, cell.y));
                    if (owner == 1) map.DakiniVillage.Add((role, cell.x, cell.y));
                }
                if (type == 2 && owner == 1 && (model == 3 || model == 7))
                    map.DakiniBuildings.Add((model, cell.x, cell.y));
                if ((levelNumber==1 || levelNumber==23) && type==6 && model==6)
                    map.ReadWorshipTrigger(data, off, cell);
                if (type == 2 || (type == 5 && ((model >= 1 && model <= 6) || model == 9)))
                {
                    // Actors use cell-centered coordinates. Buildings can also be centered between cells.
                    var position = new Vector2(x / 512f - 0.5f, z / 512f - 0.5f);
                    if (type==2 && model==19) position=(Vector2)cell-new Vector2(34,34)/512f;
                    int angle = type == 2 ? ReadWord(data, off + 7) : ReadWord(data, off + 10);
                    if (type == 2)
                        map.Buildings.Add(cell.x, cell.y, angle);
                    map.Objects.Add(new LevelObject(type, model, owner, position, angle * (360f / 2048f)));
                }
            }
            if (!hasShaman || map.braves.Count == 0)
                throw new InvalidDataException($"Level {levelNumber} is missing a blue Shaman or Brave.");
            if (levelNumber != 1)
            {
                map.cellNavigation = true;
                TerrainSurface.PrepareCoast(map);
                if (!map.Objects.Exists(item=>item.Type==2 && item.Model==19 && item.Cell==map.ShamanSpawn))
                    map.AddReincarnationStones(map.ShamanSpawn, Tribe.Blue);
                foreach (var person in map.Opponents)
                    if (person.role == UnitRole.Shaman) map.AddReincarnationStones(new Vector2Int(person.x,person.z),person.tribe);
                return map;
            }
            if (!map.LandBridgeHead.HasValue || !map.heads.Contains(map.LandBridgeHead.Value))
                throw new InvalidDataException("World 1 is missing its Land Bridge Stone Head.");
            if (!map.LightningHead.HasValue || !map.heads.Contains(map.LightningHead.Value) ||
                !map.WarriorVault.HasValue || !map.Objects.Exists(item =>
                    item.Type == 2 && item.Model == 18 && item.Cell == map.WarriorVault.Value))
                throw new InvalidDataException("World 1 is missing its Lightning Stone Head or Warrior Training Hut Vault.");
            int entranceX = map.WarriorVault.Value.x, entranceZ = map.WarriorVault.Value.y;
            if (map.Buildings.Redirect(ref entranceX, ref entranceZ))
            {
                var entrance = new Vector2Int(entranceX, entranceZ);
                if (dakiniBraves.Contains(entrance))
                {
                    map.VaultGuardSpawn = entrance;
                    map.DakiniVillage.RemoveAll(p => p.role == UnitRole.Brave && p.x == entrance.x && p.z == entrance.y);
                }
            }
            TerrainSurface.PrepareWorldOne(map, map.ShamanSpawn.x, map.ShamanSpawn.y);
            map.AddReincarnationStones(map.ShamanSpawn, Tribe.Blue);
            return map;
        }

        private void AddReincarnationStones(Vector2Int home, Tribe tribe)
        {
            for (int i = 0; i < 8; i++)
            {
                int degrees = (7 - i) * 45;
                float angle = degrees * Mathf.Deg2Rad;
                var offset = new Vector2Int(Mathf.RoundToInt(3 * Mathf.Sin(angle)), Mathf.RoundToInt(3 * Mathf.Cos(angle)));
                Objects.Add(new LevelObject(5, 12, (int)tribe, home + offset, degrees, 37 + 2 * i + i % 2));
            }
        }

        // The V2 trigger stores up to ten one-based links to the things it activates.
        // A discovery carries the reward type and model. The visible monument sits in the trigger's cell.
        void ReadWorshipTrigger(byte[] data, int off, Vector2Int cell)
        {
            int triggerType = data[off + 7];
            if (triggerType != 0 && triggerType != 4) return;
            for (int i = 0; i < 10; i++)
            {
                int link = ReadWord(data, off + 13 + 2 * i);
                if (link == 0) continue;
                if (link > ThingCount)
                    throw new InvalidDataException("World 1 contains an invalid trigger link.");
                int target = ThingOffset + (link - 1) * ThingSize;
                if (data[target] != 2 || data[target + 1] != 6) continue;
                int kind = data[target + 7], model = data[target + 8];
                if (triggerType == 0 && kind == 11 && model == 12) LandBridgeHead = cell;
                else if (triggerType == 0 && kind == 11 && model == 3) LightningHead = cell;
                else if (triggerType == 4 && kind == 2 && model == 7) WarriorVault = cell;
                else if (triggerType==0 && kind==11 && model==8)
                {
                    FirestormHead=cell;
                    FirestormMarker=new Vector2Int(ReadWord(data,target+3)>>9,ReadWord(data,target+5)>>9);
                }
                else continue;
                worshipTriggers.Add(cell, new WorshipTrigger(ReadWord(data, off + 11),
                    (short)ReadWord(data, off + 33), (sbyte)data[off + 10], ReadWord(data,off + 37)));
            }
        }

        internal readonly struct WorshipTrigger
        {
            public readonly int RequiredWorshippers, PrayerTime, Occurrences, Reactivation;

            public WorshipTrigger(int requiredWorshippers, int prayerTime, int occurrences, int reactivation)
            {
                RequiredWorshippers = requiredWorshippers;
                PrayerTime = prayerTime;
                Occurrences = occurrences;
                Reactivation = reactivation;
            }
        }

        static ushort ReadWord(byte[] data, int offset) => (ushort)(data[offset] | (data[offset + 1] << 8));
        int Index(int x, int z) => GridRoutes.Wrap(x, Size) + Size * GridRoutes.Wrap(z, Size);
        public int GetHeight(int x, int z) => heights[Index(x, z)];
        internal ushort[] CopyHeights() => (ushort[])heights.Clone();

        public void SetHeight(int x, int z, int height)
        {
            int i = Index(x, z);
            ushort value = (ushort)Mathf.Clamp(height, 0, ushort.MaxValue);
            if (heights[i] == value)
                return;
            heights[i] = value;
            walkingTerrain?.Invalidate(i%Size,i/Size);
            HeightRevision++;
            HeightChanged?.Invoke(i % Size, i / Size);
        }

        public static float Near(float value, float anchor) =>
            anchor + Mathf.Repeat(value - anchor + Width * 0.5f, Width) - Width * 0.5f;

        public float SurfaceHeight(float x, float z) => TerrainSurface.Sample(this, x, z) * HeightScale;

        internal readonly struct LevelObject
        {
            public readonly int Type, Model, Owner, AppearTurn;
            public readonly Vector2 Position;
            // Floor after restoring the actor-to-grid half-cell offset. Vaults sit at half coordinates.
            public Vector2Int Cell => Vector2Int.FloorToInt(Position + Vector2.one * .5f);
            public readonly float Angle;
            public LevelObject(int type, int model, int owner, Vector2 position, float angle, int appearTurn = 0)
            {
                Type = type;
                Model = model;
                Owner = owner;
                Position = position;
                Angle = angle;
                AppearTurn = appearTurn;
            }
        }
    }
}
