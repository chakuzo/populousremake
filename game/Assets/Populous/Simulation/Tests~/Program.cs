using System;
using System.IO;
using PopulousRemake;

internal static class Program
{
    internal sealed class Field : IPlayfield, ICellNavigation
    {
        private readonly int[,] heights;
        public int Size => heights.GetLength(0);
        public int WaterHeight => 0;
        internal bool CellNavigation;
        private WalkingTerrain walkingTerrain;
        public WalkCell WalkCell(int x,int z) => (walkingTerrain??=new WalkingTerrain(this)).At(x,z);
        public ushort ShoreMask(int x,int z) => (walkingTerrain??=new WalkingTerrain(this)).ShoreMask(x,z);
        public bool UsesCellHeights => CellNavigation;
        public uint FootingRevision=>(uint)Edits;
        public int WalkHeight(int x, int z) => CellNavigation ? WalkCell(x,z).Height : GetHeight(x,z);
        public BuildingPlots Buildings { get; }
        public int Edits { get; private set; }

        public Field(int size)
        {
            heights = new int[size, size];
            Buildings = new BuildingPlots(size);
        }
        public int GetHeight(int x, int z) => heights[x, z];
        public void SetHeight(int x, int z, int height)
        {
            heights[x, z] = height;
            walkingTerrain?.Invalidate(x,z);
            Edits++;
        }
    }

    private static void Check(bool result, string message)
    {
        if (!result)
            throw new InvalidOperationException(message);
    }

    private static void Tick(IslandSimulation sim, int count)
    {
        for (int i = 0; i < count; i++)
            sim.Tick();
    }

    private static void CheckRepeatedShamanOrders()
    {
        var field = new Field(16);
        for (int x = 0; x < field.Size; x++)
            field.SetHeight(x, 4, 80);
        var once = new IslandSimulation(field, 14, 4, 14, 4);
        var repeated = new IslandSimulation(field, 14, 4, 14, 4);
        once.OrderMove(UnitRole.Shaman, 3, 4);
        for (int turn = 0; turn < 55; turn++)
        {
            Check(repeated.OrderMove(UnitRole.Shaman, 3 + field.Size, 4), "Repeated move rejected");
            once.Tick();
            repeated.Tick();
            Check(once.Shaman.X == repeated.Shaman.X && once.Shaman.FacingX == repeated.Shaman.FacingX &&
                  once.Shaman.HasDestination == repeated.Shaman.HasDestination,
                  $"Repeated orders changed the Shaman's stride on turn {turn + 1}");
        }
        Check(Math.Abs(repeated.Shaman.X - 3) < 0.5f && !repeated.Shaman.HasDestination, "Repeated orders missed their goal");
        repeated.OrderMove(UnitRole.Shaman, 3, 4);
        Check(!repeated.Shaman.IsMoving, "Clicking the occupied destination restarted walking");
        repeated.OrderMove(UnitRole.Shaman, 6, 4);
        repeated.Tick();
        repeated.OrderMove(UnitRole.Shaman, 2, 4);
        Tick(repeated, 30);
        Check(Math.Abs(repeated.Shaman.X - 2) < 0.5f, "A new destination could not replace the active move");
    }

    private static void CheckCastTiming()
    {
        var field = new Field(32);
        field.SetHeight(8, 8, 96);
        // Give the caster an elevated triangle so this 8.5-cell spell is in native range.
        field.SetHeight(9, 8, 96);
        field.SetHeight(9, 9, 96);
        var sim = new IslandSimulation(field, 8, 8, 8, 8);
        int edits = field.Edits;
        int releases = 0;
        sim.CastReleased += () =>
        {
            Check(sim.TickNumber == 10, "Native Land Bridge release is ten turns after acceptance");
            releases++;
        };
        Check(sim.CastLandBridge(8, 16.5f), "Long timing fixture cast rejected");
        Tick(sim, 11);
        Check(releases == 1 && field.Edits == edits, "Release or terrain changed before its measured frame");
        sim.Tick();
        Check(field.GetHeight(8, 9) > 0, "A long cast should start changing terrain on turn twelve");
        Tick(sim, 60);
        Check(sim.BridgePhase == SpellPhase.Rising, "Effect ended before its last terrain update");
        sim.Tick();
        Check(sim.BridgePhase == SpellPhase.Idle && releases == 1, "Native effect is deleted 63 turns after release");
    }

    private static void CheckStoppingMoves()
    {
        var field = new Field(32);
        for (int x = 2; x <= 8; x++) field.SetHeight(x, 4, 80);
        field.SetHeight(13, 4, 80);
        var sim = new IslandSimulation(field, 8, 4, new[] { (7f, 4f), (6f, 4f) });
        var stopped = sim.Brave;
        var crossing = sim.Braves[1];
        Check(!sim.CanStopOrder(stopped) && !sim.OrderStop(null), "Idle or missing follower accepted Stop");
        Check(sim.OrderMove(stopped, 13, 4) && sim.OrderMove(crossing, 13, 4) &&
              stopped.IsWaitingForRoute && crossing.IsWaitingForRoute, "Expected two held routes");
        Check(sim.CanStopOrder(stopped) && sim.OrderStop(stopped) && !sim.OrderStop(stopped),
            "Stop did not clear exactly one waiting order");
        Check(sim.IsIdleBrave(stopped) && crossing.IsWaitingForRoute, "Stop disturbed another follower");
        Check(sim.CastLandBridge(13, 4) && !sim.OrderStop(sim.Shaman), "Stop interrupted the casting gesture");
        Tick(sim, 280);
        Check(stopped.X == 7 && stopped.Z == 4 && !stopped.HasDestination && crossing.X == 13 && crossing.Z == 4,
            "A stopped order retried when the crossing opened, or a teammate lost their order");
        Check(sim.OrderMove(stopped, 13, 4), "Stopped follower rejected a new order");
        Tick(sim, 2);
        float xAtStop = stopped.X, zAtStop = stopped.Z;
        Check(xAtStop != MathF.Round(xAtStop) && sim.OrderStop(stopped), "Mid-stride stop unavailable");
        Tick(sim, 140);
        Check(stopped.X == xAtStop && stopped.Z == zAtStop && !stopped.IsMoving, "Stopped follower drifted");
        Check(sim.OrderMove(stopped, 13, 4), "Original goal could not be reissued");
        Tick(sim, 100);
        Check(stopped.X == 13 && stopped.Z == 4, "Follower failed to finish the reissued move");
        sim.OrderMove(crossing, 7, 4);
        sim.SetCoopRoster(true);
        Check(!sim.OrderStop(crossing) && crossing.HasDestination, "Inactive roster member accepted Stop");
        Console.WriteLine("Stop: held route cleared for 280 turns while a teammate crossed, " +
            $"mid-stride position ({xAtStop:F4},{zAtStop:F4}) held for 140 turns and a new order reached its goal.");
    }

    private static void CheckIdleGroupMove()
    {
        var field = new Field(32);
        for (int x = 2; x <= 8; x++) field.SetHeight(x, 4, 80);
        for (int x = 13; x <= 15; x++) field.SetHeight(x, 4, 80);
        field.SetHeight(12, 3, 80); // Diagonally adjacent but separated by water.
        field.SetHeight(13, 5, 400);
        var spawns = new[] { (7f, 4f), (6f, 4f), (5f, 4f), (4f, 4f), (3f, 4f), (8f, 4f) };
        var sim = new IslandSimulation(field, 8, 4, spawns);
        var walker = sim.Braves[4];
        var waiting = sim.Braves[5];
        Check(sim.OrderMove(walker, 2, 4) && sim.OrderMove(waiting, 15, 4), "Failed to set up existing orders");
        Check(!sim.TryOrderIdleBraves(13, 3, out int ordered) && ordered == 0, "Group accepted a water target");
        Check(sim.TryOrderIdleBraves(13 + field.Size, 4, out ordered) && ordered == 4, "Wrong idle group size");
        int[] expectedX = { 13, 14, 15, 13 };
        for (int i = 0; i < expectedX.Length; i++)
            Check(sim.Braves[i].IsWaitingForRoute && sim.Braves[i].GoalX == expectedX[i] && sim.Braves[i].GoalZ == 4,
                "Group assigned a duplicate early, crossed blocked terrain, or placed a unit across the water");
        Check(walker.IsMoving && walker.GoalX == 2 && waiting.IsWaitingForRoute && waiting.GoalX == 15 &&
              !sim.Shaman.HasDestination, "Group interrupted an existing order or moved the Shaman");
        Check(sim.TryOrderIdleBraves(14, 4, out ordered) && ordered == 0, "Group reused busy Braves");
        Check(sim.CastLandBridge(13, 4), "Group test could not raise a crossing");
        Tick(sim, 320);
        for (int i = 0; i < expectedX.Length; i++)
            Check(!sim.Braves[i].HasDestination && sim.Braves[i].X == expectedX[i] && sim.Braves[i].Z == 4,
                "Brave failed to use the new bridge to reach its assigned cell");

        var seam = new Field(16);
        foreach (int x in new[] { 0, 15, 14 }) seam.SetHeight(x, 4, 80);
        var wrapped = new IslandSimulation(seam, 0, 4, new[] { (14f, 4f), (14f, 4f) });
        Check(wrapped.TryOrderIdleBraves(0, 4, out ordered) && ordered == 2 &&
              wrapped.Braves[1].GoalX == 15 && wrapped.Braves[1].GoalZ == 4, "Group did not spread across the map seam");
        Console.WriteLine("Idle group move: four Braves waited for a bridge and reached a three-cell landing. " +
                          "Wet, cliff, diagonal, busy-order and wrapped-map cases passed.");
    }

    private static void CheckCrossing(Field field, int sx, int sz, int bx, int bz, int tx, int tz, bool nativeShore = false)
    {
        var sim = new IslandSimulation(field, sx, sz, bx, bz);
        int outsideShore = nativeShore ? field.GetHeight(4, 121) : 0;
        Check(sim.OrderMove(UnitRole.Brave, tx, tz), "A dry destination must accept a move order");
        Tick(sim, 20);
        Check(sim.Brave.IsWaitingForRoute && sim.Brave.X == bx && sim.Brave.Z == bz, "Brave crossed open water");
        Check(sim.CanCastLandBridge(sx, sz) && !sim.CastLandBridge(sx + 12, sz), "Cast range differs near the Shaman");
        Check(sim.LandBridgeCharges == 1, "Rejected cast consumed the charge");
        int start = sim.TickNumber;
        int release = -1;
        int events = 0;
        sim.CastReleased += () => { release = sim.TickNumber - start; events++; };
        int edits = field.Edits;
        Check(sim.CastLandBridge(tx, tz), "Crossing should be in range");
        Check(!sim.CastLandBridge(tx, tz) && sim.LandBridgeCharges == 1, "Incorrect pending Land Bridge charge");
        Tick(sim, sim.WindupTicks - 1);
        Check(field.Edits == edits && events == 0 && sim.LandBridgeCharges == 1,
            "Terrain, sound or charge changed before release");
        int firstRoute = -1;
        int firstOpen = -1;
        int firstEdit = -1;
        for (int i = 0; i < 300 && sim.Brave.HasDestination; i++)
        {
            sim.Tick();
            int age = sim.TickNumber - start;
            if (age == sim.WindupTicks) Check(sim.LandBridgeCharges == 0, "Land Bridge did not debit at release");
            if (nativeShore)
            {
                int count = Math.Max(0, Math.Min(62, age - 9));
                int waterRise = count + Math.Max(0, count - 34);
                int shoreRise = count + Math.Max(0, count - 54);
                for (int z = 116; z <= 119; z++)
                    Check(field.GetHeight(4, z) == waterRise, $"Wrong shore centerline at age {age}, z={z}");
                Check(field.GetHeight(4, 120) == 20 + shoreRise, $"Wrong far shore at age {age}");
                Check(field.GetHeight(4, 114) == 50 && field.GetHeight(4, 115) == 35 &&
                      field.GetHeight(4, 121) == (age >= 10 ? 1 : outsideShore),
                      "Bridge profile or the one-unit far-shore fringe differs");
                Check(sim.IsShamanCasting == (age < 11), "Near-shore Shaman should be free at +11");
            }
            if (firstEdit < 0 && edits < field.Edits)
                firstEdit = sim.TickNumber - start;
            if (firstOpen < 0 && GridRoutes.Find(field, bx, bz, tx, tz) != null)
                firstOpen = age;
            if (sim.Brave.IsMoving && firstRoute < 0)
                firstRoute = sim.TickNumber - start;
            int gx = GridRoutes.Nearest(sim.Brave.X, field.Size);
            int gz = GridRoutes.Nearest(sim.Brave.Z, field.Size);
            Check(field.GetHeight(gx, gz) > field.WaterHeight, "Brave entered a submerged cell");
        }
        Check(events == 1 && release == sim.WindupTicks, "Release event fired on the wrong turn");
        Check(firstEdit >= release + 2, "Terrain changed before the measured frame");
        if (nativeShore)
            Check(release == 8 && firstEdit == 10 && firstOpen >= 11 && firstOpen <= 14,
                  "Native near-shore release, first edit or route availability differs");
        Check(firstRoute >= firstOpen && firstOpen > release, "Pending move resumed before the crossing opened");
        Check(!sim.Brave.HasDestination && sim.Brave.X == tx && sim.Brave.Z == tz, "Brave did not reach its original goal");
        int arrival = sim.TickNumber - start;
        Tick(sim, IslandSimulation.RiseTicks);
        Check(sim.BridgePhase == SpellPhase.Idle && field.Edits > edits, "Cast failed to settle");
        Console.WriteLine($"Crossing ({sx},{sz}) -> ({tx},{tz}): release +{release}, first height change +{firstEdit}, route open +{firstOpen}, walking +{firstRoute}, arrival +{arrival} turns.");
    }

    private static Field ReadWorld1(string path)
    {
        var world = new Field(128);
        using var reader = new BinaryReader(File.OpenRead(path));
        for (int z = 0; z < 128; z++)
        for (int x = 0; x < 128; x++)
            world.SetHeight(x, z, reader.ReadUInt16());
        const int thingOffset = 128 * 128 * 5 + 4 * 16 + 3;
        int shamanX = -1, shamanZ = -1;
        for (int i = 0; i < 2000; i++)
        {
            reader.BaseStream.Position = thingOffset + 55 * i;
            int model = reader.ReadByte(), type = reader.ReadByte(), owner = reader.ReadByte();
            int x = reader.ReadUInt16() >> 9, z = reader.ReadUInt16() >> 9;
            if (type == 2) world.Buildings.Add(x, z, reader.ReadUInt16());
            if (type == 1 && model == 7 && owner == 0) { shamanX = x; shamanZ = z; }
        }
        if (shamanX < 0) throw new InvalidDataException("Missing blue Shaman.");
        TerrainSurface.PrepareWorldOne(world, shamanX, shamanZ);
        return world;
    }

    private static void CheckSpawnCast(Field world)
    {
        var sim = new IslandSimulation(world, 8, 107, 7, 107);
        Check(sim.CastLandBridge(5, 115), "Long spawn shot rejected");
        Check(sim.WindupTicks == 10, "Long spawn shot should release at +10");
        for (int age = 1; age <= 74; age++)
        {
            sim.Tick();
            int expected = 35 + Math.Max(0, Math.Min(55, age - 11));
            Check(world.GetHeight(4, 115) == expected, $"Long spawn shot sample differs at +{age}");
            Check(world.GetHeight(4, 114) == 50 && world.GetHeight(4, 116) == 0,
                  "Long spawn shot extended past the observed side of the cast");
        }
    }

    private static void Main(string[] args)
    {
        bool offline=args.Length>0 && args[0]=="--offline";
        if (offline) args=args[1..];
        if (args.Length==1 && args[0]=="--flat-pace")
        {
            TerrainWalkChecks.CheckFlatPace();
            return;
        }
        if (args.Length>=2 && (args[0]=="--terrain-walk" || args[0]=="--terrain-routes" && args.Length>=3))
        {
            TerrainWalkChecks.Compare(args[1],args[2..],args[0]=="--terrain-routes");
            return;
        }
        if (args.Length>=1 && args.Length<=2 && args[0]=="--prison-rescue")
        {
            PrisonChecks.Run(args.Length==2 ? args[1] : null);
            return;
        }
        if (args.Length>0 && args[0]=="--shores") { ShoreChecks.Run(args); return; }
        if (args.Length==1 && args[0]=="--flatten") { FlattenChecks.Run(); return; }
        if (args.Length==1 && args[0]=="--return-ground") { SoulChecks.Run(); return; }
        if (args.Length==2 && args[0]=="--blast-landings") { BlastLandingChecks.Run(args[1]); return; }
        if (args.Length==1 && args[0]=="--tribal-melee") { TribalMeleeChecks.Run(); return; }
        if (args.Length==2 && args[0]=="--melee-cliffs") { TribalMeleeChecks.CheckCliffDuels(args[1]); return; }
        if (args.Length == 1 && args[0] == "--exceptional-spells")
        {
            ExceptionalSpellChecks.Run();
            return;
        }
        if (args.Length == 1 && args[0] == "--ground-spells")
        {
            GroundSpellChecks.Run();
            return;
        }
        if ((args.Length==1 || args.Length==2) && args[0] == "--settlement-assault")
        {
            if (args.Length==2) BuildingAttackChecks.Run(()=>ReadWorld1(args[1]));
            SettlementAssaultChecks.Run();
            ResidentDefenceChecks.Run();
            return;
        }
        if ((args.Length==3 || args.Length==4) && args[0]=="--inferno-temple-opening")
        {
            using var trace=args.Length==4 ? new System.IO.StreamWriter(args[3]) : null;
            TempleOpeningChecks.Compare(args[1], args[2], trace);
            return;
        }
        if (args.Length==2 && args[0]=="--inferno-paid-orders")
        {
            SpellManaChecks.CompareBlueOrders(args[1]);
            return;
        }
        if (args.Length==2 && args[0]=="--inferno-spell-approach")
        {
            SpellApproachChecks.Run(args[1]);
            return;
        }
        if ((args.Length==2 || args.Length==3) && args[0]=="--inferno-early-assault")
        {
            using var trace=args.Length==3 ? new System.IO.StreamWriter(args[2]) : null;
            SpellManaChecks.CompareEarlyAssault(args[1],trace);
            return;
        }
        if (args.Length==2 && args[0]=="--inferno-shaman-mana")
        {
            SpellManaChecks.CompareRivalAward(args[1]);
            return;
        }
        if (args.Length == 2 && args[0] == "--inferno-transport")
        {
            BoatChecks.Run(args[1]);
            return;
        }
        if (args.Length == 2 && args[0] == "--inferno-spies")
        {
            SpyChecks.Fleet(args[1],true);
            SpyChecks.Fleet(args[1],false);
            return;
        }
        if (args.Length == 2 && args[0] == "--inferno-elimination")
        {
            EliminationChecks.Run(args[1]);
            return;
        }
        if (args.Length == 1 && args[0] == "--dismantle")
        {
            DismantlingChecks.Run();
            return;
        }
        if (args.Length == 1 && args[0] == "--shaman-guard")
        {
            EscortChecks.Run();
            return;
        }
        if (args.Length == 1 && args[0] == "--guard-towers")
        {
            GuardTowerChecks.Run();
            return;
        }
        if (args.Length == 1 && args[0] == "--follower-commands")
        {
            FollowerCommandChecks.Run(); return;
        }
        if (args.Length == 3 && args[0] == "--inferno-save")
        {
            InfernoSaveChecks.Run(args[1],args[2]);
            return;
        }
        if (args.Length==1 && args[0]=="--inferno-blue-builders")
        {
            MilitaryChecks.TimberOnTemplePlan(); return;
        }
        if (args.Length==2 && args[0]=="--inferno-blue-plots")
        {
            InfernoChecks.ReincarnationPlots(args[1]); return;
        }
        if (args.Length==2 && args[0]=="--inferno-rival-strategies")
        {
            InfernoStrategyChecks.Run(args[1]); return;
        }
        if (args.Length==2 && args[0]=="--inferno-alarm-decoys")
        {
            RivalVillageChecks.GhostAlarm(args[1]); return;
        }
        if (args.Length==2 && args[0]=="--inferno-village-recovery")
        {
            InfernoVillageRecoveryChecks.Run(args[1]); return;
        }
        if (args.Length==2 && args[0]=="--inferno-frontier")
        {
            InfernoFrontierChecks.Run(args[1]); return;
        }
        if (args.Length==2 && args[0]=="--inferno-last-attack")
        {
            InfernoLastAttackChecks.Run(args[1]); return;
        }
        if (args.Length==2 && args[0]=="--inferno-late-raids")
        {
            InfernoLateRaidChecks.Run(args[1]); return;
        }
        if (args.Length==2 && args[0]=="--inferno-shrine-raid")
        {
            InfernoWorshipChecks.Raid(args[1]); return;
        }
        if (args.Length==2 && args[0]=="--inferno-tribal-worship")
        {
            InfernoWorshipChecks.Tribal(args[1]);
            return;
        }
        if (args.Length==2 && args[0]=="--inferno-ambush")
        {
            RivalVillageChecks.Ambush(args[1]);
            return;
        }
        if (args.Length==2 && args[0]=="--inferno-muster")
        {
            RivalVillageChecks.Muster(args[1]);
            return;
        }
        if (args.Length>=3 && args.Length<=5 && args[0]=="--inferno-sortie")
        {
            RivalVillageChecks.Sortie(args[1],int.Parse(args[2]),args.Length>=4 ? int.Parse(args[3]) : 4752, args.Length==5 ? args[4] : null);
            return;
        }
        if (args.Length == 2 && args[0] == "--inferno-patrols")
        {
            RivalVillageChecks.Patrols(args[1]);
            return;
        }
        if (args.Length == 2 && args[0] == "--inferno-alarm")
        {
            RivalVillageChecks.Alarm(args[1]);
            return;
        }
        if (args.Length == 2 && args[0] == "--inferno-sermons")
        {
            RivalVillageChecks.Run(args[1]);
            return;
        }
        if (args.Length == 2 && args[0] == "--inferno-shamans")
        {
            RivalShamanChecks.Run(args[1]);
            return;
        }
        if (args.Length>=4 && args.Length<=6 && args[0]=="--inferno-match" && (args.Length==4 || args[4]=="temples" || args[4]=="coastal"))
        {
            using var output = new StreamWriter(new FileStream(args[3],FileMode.CreateNew)) { AutoFlush=true };
            InfernoMatchChecks.Play(args[1],int.Parse(args[2]),output,templesFirst:args.Length>=5 && args[4]=="temples",
                seed:args.Length==6 ? int.Parse(args[5]) : 4752,coastal:args.Length>=5 && args[4]=="coastal");
            return;
        }
        if (args.Length==2 && args[0]=="--inferno-village")
        {
            InfernoChecks.Village(args[1]);
            return;
        }
        if (args.Length==1 && args[0]=="--retraining") {RetrainingChecks.Run();return;}
        if (args.Length==1 && args[0]=="--timber-spells") {TimberSpellChecks.Run();return;}
        if (args.Length==1 && args[0]=="--vehicle-impacts") {VehicleImpactChecks.Run();return;}
        if (args.Length==1 && args[0]=="--wild-spells") {WildSpellChecks.Run();return;}
        if (args.Length==2 && args[0]=="--inferno-wildmen")
        {
            ConvertChecks.WildOpening(args[1]);
            return;
        }
        if (args.Length==2 && args[0]=="--inferno-convert")
        {
            InfernoChecks.ConvertOpening(args[1]);
            return;
        }
        if (args.Length == 4 && args[0] == "--inferno-trace")
        {
            using var output = new StreamWriter(new FileStream(args[3], FileMode.CreateNew));
            InfernoChecks.Run(args[1], int.Parse(args[2]), output);
            return;
        }
        if (args.Length > 0 && args[0] == "--melee-trace")
        {
            MeleeContactTrace.Write(args);
            return;
        }
        InstallationChecks.Run();
        Check(GridRoutes.Wrap(-0.000001f,128)==0f && GridRoutes.Wrap(-0.25f,128)==127.75f,
            "Floating-point world wrapping must stay below size at the seam.");
        CheckRepeatedShamanOrders();
        WalkPreviewChecks.Run();
        CheckStoppingMoves();
        CheckIdleGroupMove();
        FollowerCommandChecks.Run();
        WorshipChecks.Run();
        InfernoWorshipChecks.Run();
        LightningChecks.Run();
        CheckCastTiming();
        var islands = new Field(32);
        for (int x = 0; x < 32; x++)
        for (int z = 0; z < 32; z++)
            if (z <= 8 || (z >= 13 && z <= 18))
                islands.SetHeight(x, z, 80);
        CheckCrossing(islands, 8, 8, 7, 8, 8, 14);

        var rotatedSeam = new Field(32);
        rotatedSeam.SetHeight(30, 7, 35);
        rotatedSeam.SetHeight(3, 7, 20);
        var seamCast = new IslandSimulation(rotatedSeam, 30, 7, 30, 7);
        Check(seamCast.CastLandBridge(3, 7), "Eastward wrapped cast rejected");
        Tick(seamCast, 80);
        Check(rotatedSeam.GetHeight(30, 7) == 35 && rotatedSeam.GetHeight(4, 7) == 0,
              "Rotating the cast changed its endpoint footprint");
        foreach (int x in new[] { 31, 0, 1, 2, 3 })
            Check(rotatedSeam.GetHeight(x, 7) == 90, "Wrapped eastward cast omitted a centerline cell");
        Check(seamCast.OrderMove(UnitRole.Shaman, 3, 7), "Shaman could not walk the wrapped bridge");
        Tick(seamCast, 1);
        Check(seamCast.Shaman.X > 30 && seamCast.Shaman.X < 30.2f,
              "Shaman did not begin walking onto the raised bridge");

        var seam = new Field(32);
        seam.SetHeight(31, 5, 30);
        seam.SetHeight(0, 5, 30);
        var sim = new IslandSimulation(seam, 0, 5, 31, 5);
        Check(sim.OrderMove(UnitRole.Brave, 0, 5), "Wrapped order rejected");
        Tick(sim, 10);
        Check(sim.Brave.X == 0 && !sim.Brave.HasDestination, "Brave took the long way around the seam");
        seam.SetHeight(1, 6, 30);
        sim.OrderMove(UnitRole.Brave, 1, 6);
        Check(sim.Brave.IsWaitingForRoute, "Diagonal crossed a submerged corner");
        seam.SetHeight(1, 5, 400);
        sim.OrderMove(UnitRole.Brave, 1, 5);
        Check(sim.Brave.IsWaitingForRoute, "Sheer cliff admitted a path");

        if (args.Length > 0)
        {
            BridgeChecks.Run(() => ReadWorld1(args[0]));
            var world1 = ReadWorld1(args[0]);
            SkirmishChecks.Run(() => ReadWorld1(args[0]));
            BuildingAttackChecks.Run(() => ReadWorld1(args[0]));
            MiddleIslandChecks.Run(() => ReadWorld1(args[0]));
            TrainingHutPlacementChecks.Run(() => ReadWorld1(args[0]), args[0]);
            TrainingHutChecks.Run(() => ReadWorld1(args[0]));
            VaultGuardChecks.Run(() => ReadWorld1(args[0]));
            MiddleIslandChecks.CheckFromStartingIsland(ReadWorld1(args[0]));
            RosterChecks.Run(world1, args[0]);
            long openingHash = 0;
            for (int z = 0; z < world1.Size; z++)
            for (int x = 0; x < world1.Size; x++)
                openingHash = (openingHash * 31 + world1.GetHeight(x, z)) % 2147483647;
            Check(openingHash == 1626647313, "Starting terrain differs from the original 16,384-vertex World 1 capture.");
            NavigationChecks.Run(world1, "navigation-4752.csv", 20, 0.30, 0.65);
            NavigationChecks.Run(world1, "navigation-holdout-4752.csv", 10, 0.75, 1.75);
            NavigationChecks.CheckWaitingOrders(() => ReadWorld1(args[0]));
            var walk = new IslandSimulation(world1, 8, 107, 7, 107);
            walk.OrderMove(UnitRole.Shaman, 4, 115);
            Tick(walk, 300);
            Check(Math.Abs(walk.Shaman.X - 4) < 0.5f && Math.Abs(walk.Shaman.Z - 115) < 0.5f,
                  "Shaman could not reach World 1 shore");
            CheckCrossing(world1, 4, 115, 7, 107, 4, 120, true);
            CheckSpawnCast(ReadWorld1(args[0]));
            string inferno=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])),"levl2023.dat");
            if (File.Exists(inferno))
            {
                BlastLandingChecks.Run(inferno);
                TribalMeleeChecks.CheckCliffDuels(inferno);
                SpellManaChecks.CompareRivalAward(inferno);
                SpellApproachChecks.Run(inferno);
            }
        }
        TerrainWalkChecks.CheckChangedRoutes();
        TerrainWalkChecks.CheckPartyPaces();
        BlastChecks.Run();
        SwarmChecks.Run();
        ConvertChecks.Run();
        WildSpellChecks.Run();
        PreachingChecks.Run();
        SpyChecks.Run();
        TimberSpellChecks.Run();
        SpellManaChecks.Run();
        HazardChecks.Run();
        DeckSpellChecks.Run();
        SummonChecks.Run();
        TribalMeleeChecks.Run();
        ManualTimberChecks.Run();
        HypnotismChecks.Run();
        FlattenChecks.Run();
        FireDisasterChecks.Run();
        GroundSpellChecks.Run();
        DismantlingChecks.Run();
        EscortChecks.Run();
        SettlementAssaultChecks.Run();
        ResidentDefenceChecks.Run();
        EnchantmentChecks.Run();
        DwellingChecks.Run();
        DwellingGrowthChecks.Run();
        GuardTowerChecks.Run();
        ExceptionalSpellChecks.Run();
        BoatChecks.Run(args.Length>0 ? Path.Combine(Path.GetDirectoryName(args[0]),"levl2023.dat") : null);
        PrisonChecks.Run();
        InfernoChecks.Reincarnation();
        SoulChecks.Run();
        MilitaryChecks.Run();
        RetrainingChecks.Run();
        SchoolExitChecks.Run();
        if (offline)
        {
            Console.WriteLine("Offline simulation checks passed.");
            return;
        }
        LanChecks.Run();
        Console.WriteLine("Simulation and LAN checks passed.");
    }
}
