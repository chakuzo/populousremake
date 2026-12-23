using System;
using PopulousRemake;

internal static class BlastChecks
{
    internal static void Run()
    {
        var land = new Program.Field(32);
        for (int z = 0; z < land.Size; z++)
        for (int x = 0; x < land.Size; x++) land.SetHeight(x, z, 128);
        var enemies = new[] { (UnitRole.Warrior, 4, 9), (UnitRole.Brave, 6, 9),
            (UnitRole.Brave, 8, 9), (UnitRole.Shaman, 10, 9) };
        var sim = IslandSimulation.CreateSkirmish(land, enemies, 4752);
        void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("Blast: " + message);
        }
        void Advance(int count)
        {
            for (int i = 0; i < count; i++) sim.Tick();
        }

        var direct = sim.Enemies[0];
        var patrol = new MarkerPatrol(Tribe.Dakini,1,2,new int[4]);
        direct.Patrol=patrol;
        var near = sim.Enemies[1];
        var far = sim.Enemies[2];
        var safe = sim.Enemies[3];
        var scorched = new System.Collections.Generic.List<SimUnit>();
        sim.BlastScorched += scorched.Add;
        BlastShot shot = null;
        sim.BlastStarted += cast => shot = cast;
        Require(!sim.CastBlast(float.NaN, 7) && !sim.CastBlast(13, 7) && sim.BlastCharges == 4, "invalid/out-of-range cast spent a charge");
        Require(sim.CastBlast(36, 9) && shot.TargetX == 4 && shot.TargetZ == 9, "wrapped cast");
        Require(sim.BlastCharges == 3 && !sim.CastBlast(4, 9) && !sim.CastLightning(4, 9) && !sim.CastLandBridge(4, 9), "gesture lock or stock");
        Advance(shot.ImpactTurn - 1);
        Require(!direct.IsAirborne && direct.Life == direct.MaxLife, "early impact");
        Advance(1);
        Require(direct.AirHeight == 328 && direct.AirDraw == 296 && direct.Life == direct.MaxLife - 100, "hostile launch frame");
        Require(near.Life == near.MaxLife - 50 && far.Life == far.MaxLife, "inner wave");
        Require(near.CombatAction == CombatAction.Flinch && !near.InCombat, "nearby survivor did not react");
        Advance(2);
        Require(direct.Life == direct.MaxLife - 200 && direct.AirDraw == 152, "direct damage");
        Require(near.Life == near.MaxLife - 150 && far.Life == far.MaxLife - 100 && safe.Life == safe.MaxLife, "outer waves");
        Require(scorched.Count == 1 && scorched[0] == direct, "only the directly hit enemy should trail fire");
        while (direct.GroundContactTurn < 0 && sim.TickNumber < shot.ImpactTurn + 28) sim.Tick();
        Require(direct.GroundContactTurn == sim.TickNumber && direct.LandingDamage == 700,
            "hard landing was not registered on contact");
        Require(direct.Patrol==patrol,"a hostile Blast erased the standing marker patrol");
        int lifeAtContact = direct.Life;
        Advance(1);
        Require(direct.Life == lifeAtContact - 700 && direct.GroundShoved,
            "hard landing damage on the next turn, with recovery suspended during the slide");
        Require(!direct.IsAirborne && direct.AirDraw == -1 && direct.AirHeight == 0 && direct.Z > 12, "landed at new position");

        sim = IslandSimulation.CreateSkirmish(land, enemies, 4752);
        var friendly = sim.Braves[0];
        scorched.Clear();
        sim.BlastScorched += scorched.Add;
        sim.BlastStarted += cast => shot = cast;
        Require(sim.CastBlast(friendly.X, friendly.Z), "friendly direct cast");
        Advance(shot.ImpactTurn);
        Require(!friendly.IsAirborne && friendly.AirHeight == 0, "friendly moved before the third wave");
        Advance(2);
        Require(!scorched.Contains(friendly), "friendly throw trailed fire");
        Require(friendly.Life == friendly.MaxLife && friendly.AirHeight == 328 && !sim.OrderMove(friendly, 8, 8), "friendly throw and movement lock");
        sim.SetCoopRoster(true);
        Advance(25);
        Require(!sim.IsSkirmish && sim.BlastCharges == 0 && !friendly.IsAirborne &&
                friendly.AirHeight == 0 && friendly.AirDraw == -1 && !sim.CastBlast(4, 7), "skirmish effect crossed into co-op");

        sim = IslandSimulation.CreateSkirmish(land, enemies, 4752);
        for (int i = 0; i < 4; i++)
        {
            Require(sim.CastBlast(sim.Shaman.X, sim.Shaman.Z), "self-cast rejected");
            Advance(32);
        }
        Require(sim.Shaman.Life == sim.Shaman.MaxLife && sim.Shaman.X == 4 && sim.Shaman.Z == 7 &&
                !sim.CastBlast(4, 7) && sim.BlastCharges == 0, "caster immunity or exhausted stock");
        CheckMovingBlast();
        CheckBlastCasualties();
        BlastOrderChecks.Run();
        foreach (int vessel in new[]{1,3})
            foreach (int life in new[]{25,75,125,175,2400}) CheckPassengerBlast(vessel,life);
        Console.WriteLine("Blast casualties passed the original three-pulse ground trajectories, terminal slide, soul timing and two-contact vessel exits.");
        CheckBlastFlight();
        CheckEmbarkedBlast(false);
        CheckEmbarkedBlast(true);
        CheckSeaCast();
        CheckBlastOffsets(land);
        CheckBlastFootprint(land);
        CheckMeleePushes();
        Console.WriteLine("Blast passed release, impact waves, throws, friendly contact, wrapped aim, spell stock and session reset.");
    }

    private static void CheckBlastCasualties()
    {
        foreach (int offset in new[]{0,512,1024,1600})
        {
            (float x,float z,float height)[] livingPath=null;
            foreach (int startingLife in new[]{4000,25,75,110,220})
            {
                var land=new Program.Field(32);
                for (int z=0;z<32;z++)
                    for (int x=0;x<32;x++) land.SetHeight(x,z,640);
                var sim=IslandSimulation.CreateFourTribeMatch(land,10,14,new[]{(6f,6f)},
                    new[]{(Tribe.Dakini,UnitRole.Brave,13,14),(Tribe.Dakini,UnitRole.Brave,25,23)},4752);
                sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
                var victim=sim.Enemies[0];
                victim.SetLife(startingLife);
                victim.X=13+offset/512f;
                int departed=-1,deaths=0;
                sim.SoulDeparted+=p=>{if (p==victim) departed=sim.TickNumber;};
                sim.UnitDied+=p=>{if (p==victim) deaths++;};
                if (sim.SpellShots(2)==0) sim.GrantHeadShot(2);
                BlastShot shot=null;
                sim.BlastStarted+=s=>shot=s;
                if (!sim.Orders.CastSpell(2,13,14)) throw new Exception("Blast casualty cast");
                while (sim.TickNumber<shot.ImpactTurn-1) sim.Tick();
                victim.Stop();
                victim.GroundVelocityX=victim.GroundVelocityZ=0;
                victim.X=13+offset/512f;victim.Z=14;
                var path=new (float x,float z,float height)[46];
                int death=-1,settled=-1;
                for (int i=0;i<path.Length;i++)
                {
                    sim.Tick();
                    path[i]=(victim.X,victim.Z,victim.AirHeight);
                    if (!victim.IsAlive && death<0) death=sim.TickNumber;
                    if (settled<0 && !victim.IsAirborne && !victim.GroundShoved && i>=2) settled=sim.TickNumber;
                    if (startingLife!=4000 && offset<1600 && (settled<0 || settled==sim.TickNumber) && path[i]!=livingPath[i])
                        throw new Exception($"Fatal Blast {offset}/{startingLife} at +{i}: {path[i]}, survivor {livingPath[i]}");
                }
                if (startingLife==4000) { livingPath=path;continue; }
                if (offset==0 && (path[0]!=(13+382/512f,14,328) || path[1]!=(13+764/512f,14,664) ||
                    path[2]!=(13+1146/512f,14,950) || path[14]!=(13+3270/512f,14,0) ||
                    path[18]!=(13+3654/512f,14,0) || departed!=shot.ImpactTurn+19))
                    throw new Exception($"Centred Blast differs from the Enhanced Edition arc at {startingLife} HP, "+Timing());
                if (offset==512 && startingLife<200 && (path[0]!=(13+688/512f,14,52) ||
                    path[2]!=(13+1364/512f,14,0) || departed!=shot.ImpactTurn+8))
                    throw new Exception($"One-cell fatal Blast differs from Enhanced Edition, "+Timing());
                if (offset==1024 && startingLife<=110)
                {
                    int t=startingLife<=75 ? 2 : 3;
                    if (departed!=shot.ImpactTurn+t || path[2].x!=13+1192/512f)
                        throw new Exception($"Last Blast pulse missed the departing soul, x={512*(path[2].x-13)}, "+Timing());
                }
                else if (offset>=1024 || (offset==512 && startingLife==220))
                {
                    if (death>=0 && (departed!=death+1 || deaths!=1)) throw new Exception($"Outlying Blast soul {Timing()}");
                }
                else if (death<0 || deaths!=1 || settled<death || departed!=settled+1 || (offset==0 && settled-death<2))
                    throw new Exception($"Interrupted fatal Blast {Timing()}");
                string Timing() => $"{offset}/{startingLife}: death {death}, settled {settled}, soul {departed}, losses {deaths}.";
            }
        }
    }

    private static void CheckPassengerBlast(int model,int life)
    {
        var field=new Program.Field(64){CellNavigation=true};
        for(int z=0;z<64;z++)
            for(int x=0;x<64;x++) field.SetHeight(x,z,x>=22 && x<=32 ? 0 : 256);
        var sim=IslandSimulation.CreateFourTribeMatch(field,35,26,new[]{(40f,40f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,33,25),(Tribe.Dakini,UnitRole.Brave,33,24)},4752);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var rider=sim.Enemies[0];var other=sim.Enemies[1];
        var hull=sim.LaunchVehicle(Tribe.Dakini,model,31,25);
        foreach (var p in new[]{rider,other})
            if (!sim.OrderBoard(p,hull)) throw new Exception("Blast controls could not order crew to board.");
        for (int i=0;i<180 && hull.Passengers.Count<2;i++) sim.Tick();
        if (hull.Passengers.Count!=2) throw new Exception("Blast control crew failed to embark.");
        rider.SetLife(life);other.SetLife(2400);
        if (sim.SpellShots(2)==0) sim.GrantHeadShot(2);
        BlastShot shot=null;
        sim.BlastStarted+=s=>shot=s;
        if (!sim.Orders.CastSpell(2,hull.X,hull.Z)) throw new Exception("Cast on crew refused.");
        int hit=-1,soul=-1;
        sim.SoulDeparted+=p=>{if (p==rider) soul=sim.TickNumber;};
        for (int i=0;i<80;i++)
        {
            sim.Tick();
            if ((life==75 || life==175) && soul>=0 && sim.TickNumber>=soul && sim.TickNumber<=soul+4)
            {
                int age=sim.TickNumber-soul;
                if (rider.WaterSoul || (age<4 ? rider.SpiritHeight(sim.TickNumber,0)<=0 || rider.SpiritDraw(sim.TickNumber)!=304
                    : rider.SpiritHeight(sim.TickNumber,0)!=0 || rider.SpiritDraw(sim.TickNumber)!=312))
                    throw new Exception($"Vessel {model}, {life} HP: airborne collapse age {age} at height {rider.SpiritHeight(sim.TickNumber,0)}.");
            }
            if (rider.IsAlive || hit>=0) continue;
            hit=sim.TickNumber;
            bool caught=(life%100)<50;
            if (hull.Passengers.Contains(rider) || rider.Boat!=null ||
                (caught ? !rider.IsAirborne || rider.AirDraw!=152 : rider.IsAirborne))
                throw new Exception($"Vessel {model}, {life} HP on fatal contact {hit}: aboard {rider.Boat!=null}, airborne {rider.IsAirborne}, draw {rider.AirDraw}");
        }
        if (other.Boat!=hull || !other.IsAlive || other.Life==2400 ||
            (life==2400 ? hit!=-1 || rider.Boat!=hull :
                hit<shot.ImpactTurn || soul<=hit || ((life%100)<50 ? soul-hit<5 : soul!=hit+1)))
            throw new Exception($"Vessel {model}, {life} HP: hit {hit}, impact {shot.ImpactTurn}, soul {soul}, other {other.Life}/{other.Boat!=null}.");
    }

    private static void CheckMovingBlast()
    {
        foreach(int offset in new[]{0,512})
        foreach(var (vx,vz,pace,faceX,faceZ,dx,dz) in new[]{
            (-80,0,0,0,1,382,0), (0,88,0,0,1,382,174), (80,0,0,0,1,382,0),
            (0,0,75,0,1,0,382), (0,0,1,-1,0,-382,0), (82,0,82,1,0,382,0),
            (-89,0,89,-1,0,-382,0), (0,87,87,0,1,0,382)
        })
        {
            var field=new Program.Field(64);
            for(int z=0;z<64;z++)for(int x=0;x<64;x++)field.SetHeight(x,z,640);
            var sim=IslandSimulation.CreateSkirmish(field,new[]{(UnitRole.Brave,31,35)},4752);
            var p=sim.Enemies[0];sim.Shaman.X=28;sim.Shaman.Z=35;
            BlastShot shot=null;sim.BlastStarted+=s=>shot=s;
            sim.CastBlast(31,35);while(sim.TickNumber<shot.ImpactTurn-1)sim.Tick();
            if (pace>0)
            {
                p.GoalX=31+faceX*5;p.GoalZ=35+faceZ*5;p.HasDestination=true;
                p.Plan(field,sim.TickNumber);
                p.Advance(field,p.Role,sim.TickNumber,false,new Random(4752));
                if (p.RunningPace<=0) throw new Exception("The Blast control failed to begin its stride.");
            }
            p.X=31+offset/512f;p.Z=35;
            p.FacingX=faceX;p.FacingZ=faceZ;p.GroundVelocityX=vx;p.GroundVelocityZ=vz;
            float x0=p.X,z0=p.Z;sim.Tick();
            int horizontal=offset==0 ? dx : Displaced(vx+89);
            int lateral=offset==0 ? dz : Displaced(vz);
            if (Math.Round((p.X-x0)*512)!=horizontal || Math.Round((p.Z-z0)*512)!=lateral ||
                p.AirHeight!=(offset==0?328:52))
                throw new Exception($"Walking Blast at {offset}, stride {vx}/{vz}, pace {pace}: delta {(p.X-x0)*512}/{(p.Z-z0)*512}, expected {horizontal}/{lateral}.");
        }
        static int Displaced(int speed)
        {
            speed=Math.Max(-192,Math.Min(192,speed));
            return speed+Math.Sign(speed)*Math.Max(0,Math.Abs(speed)-2);
        }
    }

    private static void CheckBlastFlight()
    {
        // Coastal EE cast from (4864, 299, -2304) to (6656, 0, -1792).
        var coast = new Program.Field(32);
        for (int z = 8; z <= 9; z++)
        for (int x = 8; x <= 9; x++) coast.SetHeight(x, z, 203);
        var shot = new BlastShot(coast, 0, 8, 8, 3.5f, 1);
        var first = shot.PositionAtAge(7);
        if (shot.SourceAltitude != 299 || shot.TargetAltitude != 0 || shot.ImpactTurn != 9 ||
            (first.x - 8) * 512 != 913 || first.altitude != 142 || (first.z - 8) * 512 != 258 ||
            shot.PositionAtAge(8) != (11.5f, 9f, 0))
            throw new Exception($"Blast coastal trajectory: {(first.x-8)*512},{first.altitude},{(first.z-8)*512}");
    }

    private static void CheckEmbarkedBlast(bool shamanPilots)
    {
        void Expect(bool ok,string what)
        {
            if (!ok) throw new Exception($"Embarked Blast ({(shamanPilots ? "pilot" : "passenger")}): {what}");
        }
        var land=new Program.Field(128);
        for(int z=0;z<128;z++)
        for(int x=0;x<128;x++) land.SetHeight(x,z,320);
        var sim=IslandSimulation.CreateFourTribeMatch(land,12,11,new[]{(11f,11f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,60,60)},4752);
        var brave=sim.Braves[0];
        var shaman=sim.Shaman;
        sim.GrantHeadShot(12);
        Expect(sim.CanCastLandBridge(15,12),"Land Bridge available on the ground");
        var vessel=sim.LaunchVehicle(Tribe.Blue,3,12,12);
        Expect(sim.BlastRange*512==3216,"original ground range");
        foreach(var rider in new[]{brave,shaman})
        {
            Expect(sim.Orders.OrderBoard(rider,vessel),"board order");
            for(int i=0;i<120 && rider.Boat==null;i++) sim.Tick();
            Expect(rider.Boat==vessel,"boarding");
        }
        var pilot=shamanPilots ? shaman : brave;
        Expect(!sim.Orders.CastSpell(12,15,12) && sim.SpellShots(12)==1,"Land Bridge blocked aboard");
        Expect(sim.Orders.OrderMove(pilot,40,12),"voyage order");
        for(int i=0;i<20 && vessel.Speed!=110;i++) sim.Tick();
        Expect(vessel.Passengers[0]==pilot && vessel.Speed==110,"commanding rider at the helm");
        // Original over a level 320 surface: basket 519, Shaman 579, Blast range 3840.
        vessel.AirHeight=199;
        Expect(sim.BlastRange*512==3840,"range from the basket");
        BlastShot shot=null;
        sim.BlastStarted+=s=>shot=s;
        if (sim.SpellShots(2)==0) sim.GrantHeadShot(2);
        Expect(sim.Orders.CastSpell(2,shaman.X,shaman.Z+7.25f),"newly reachable target");
        Expect(shot!=null && shot.SourceAltitude==675,"windup deck position");
        for(int i=0;i<BlastShot.LaunchAge-1;i++) sim.Tick();
        float releaseX=shaman.X,releaseZ=shaman.Z;
        int releaseY=TerrainSurface.CasterAltitude(land,shaman)+96;
        Expect(shot.SourceX==releaseX && shot.SourceZ==releaseZ && shot.SourceAltitude==releaseY,
               "launch at the rider's last position before the shot appears");
        Expect(shamanPilots ? vessel.Speed<30 : vessel.Speed==110,"only the pilot coasts through a cast");
        for(int i=0;i<190 && vessel.Route!=null;i++) sim.Tick();
        Expect(vessel.X==40 && vessel.Z==12 && shaman.Boat==vessel,"resumes the original voyage");
    }

    private static void CheckSeaCast()
    {
        var sea=new Program.Field(32);
        for(int z=0;z<32;z++)
        for(int x=0;x<16;x++) sea.SetHeight(x,z,64);
        var sim=IslandSimulation.CreateFourTribeMatch(sea,15,10,new[]{(13f,10f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,3,22)},4752);
        var boat=sim.LaunchVehicle(Tribe.Blue,1,17,10);
        sim.OrderBoard(sim.Shaman,boat);
        for(int i=0;i<80 && sim.Shaman.Boat==null;i++) sim.Tick();
        sim.GrantHeadShot(12);
        if (sim.Shaman.Boat!=boat || sim.BlastRange*512!=2556 || sim.Orders.CastSpell(12,14,10) || sim.SpellShots(12)!=1)
            throw new Exception("Original boat deck: Blast radius 2556 at Y=48, Land Bridge rejected with its stock intact.");
    }

    private static void CheckBlastOffsets(Program.Field land)
    {
        // A stationary hostile, a caster three cells west and a single ground cast.
        // Native distances and first-turn displacement are raw units (512 per cell).
        foreach (var sample in new[] {
            (0, 0, 382, 328, 0),
            (128, 0, 382, 288, 0), (-128, 0, -382, 288, 0),
            (256, 0, 236, 92, 0), (512, 0, 176, 52, 0), (-512, 0, -176, 52, 0),
            (0, 512, 0, 52, 176), (180, 180, 334, 248, 334) })
        {
            var (offsetX, offsetZ, moveX, rise, moveZ) = sample;
            var sim = IslandSimulation.CreateSkirmish(land, new[] { (UnitRole.Brave, 7, 7) }, 4752);
            var target = sim.Enemies[0];
            target.X += offsetX / 512f;
            target.Z += offsetZ / 512f;
            float x = target.X, z = target.Z;
            BlastShot shot = null;
            sim.BlastStarted += cast => shot = cast;
            var landings = new System.Collections.Generic.List<(int tick,float x,float z,int altitude)>();
            sim.PersonLanded += (px,pz,h) => landings.Add((sim.TickNumber,px,pz,h));
            if (!sim.CastBlast(7, 7) || shot.ImpactTurn != 9 || shot.SourceAltitude != 224 || shot.TargetAltitude != 128)
                throw new Exception("Blast release or flight across three cells");
            do sim.Tick(); while (sim.TickNumber < shot.ImpactTurn);
            if (Math.Abs((target.X - x) * 512 - moveX) > 4 ||
                Math.Abs((target.Z - z) * 512 - moveZ) > 4 || Math.Abs(target.AirHeight - rise) > 2)
                throw new Exception($"Blast offset {offsetX},{offsetZ}: displacement {(target.X-x)*512},{target.AirHeight},{(target.Z-z)*512}");
            if (offsetX == 180)
            {
                // On an unobstructed level landing the native diagonal trace hit
                // ground at +17 and had moved 2,196 raw units along each axis.
                while (target.GroundContactTurn < 0 && sim.TickNumber < 23) sim.Tick();
                if (sim.TickNumber != 17 || Math.Abs((target.X - x) * 512 - 2196) > 6 ||
                    Math.Abs((target.Z - z) * 512 - 2196) > 6)
                    throw new Exception($"Diagonal Blast landed at {sim.TickNumber}, {(target.X-x)*512},{(target.Z-z)*512}");
                if (!landings.Contains((sim.TickNumber,target.X,target.Z,128)))
                    throw new Exception("Blast landing did not mark the impact point for its delayed dust");
            }
            if (offsetX == 512)
            {
                sim.Tick();
                if (Math.Abs((target.X - x) * 512 - 484) > 4 || Math.Abs(target.AirHeight - 66) > 3)
                    throw new Exception("Blast second wave did not add momentum at the new position");
                sim.Tick();
                if (!target.IsAirborne || Math.Abs((target.X - x) * 512 - 856) > 6)
                    throw new Exception("Blast third wave stopped the one-cell throw");
                sim.Tick();
                float atContact = target.X;
                sim.Tick();
                if (target.IsAirborne || target.X <= atContact || target.LandingDamage != 0)
                    throw new Exception("A short throw should slide after a soft landing");
            }
        }
    }

    private static void CheckBlastFootprint(Program.Field land)
    {
        // Two people straddle the asymmetric end of the native first-wave spiral.
        var people = new[] { (UnitRole.Brave, 6, 9), (UnitRole.Brave, 8, 9) };
        var sim = IslandSimulation.CreateSkirmish(land, people, 4752);
        sim.CastBlast(7, 7);
        for (int t = 0; t < 9; t++) sim.Tick();
        if (sim.Enemies[0].Life != sim.Enemies[0].MaxLife || sim.Enemies[1].Life != sim.Enemies[1].MaxLife - 50)
            throw new Exception("First Blast wave did not end at the measured signed corner");

        // The same spell landed a cell east and two south of the native hut in
        // both probes. Five occupied plot cells took damage and the center was spared.
        foreach (bool lightning in new[] { false, true })
        {
            sim = IslandSimulation.CreateSkirmish(land, people, 4752, new[] { (3, 7, 9) });
            if (lightning) sim.CastLightning(8, 7);
            else sim.CastBlast(8, 7);
            var site = sim.DakiniBuildings[0];
            for (int i = 0; i < 40 && site.Damage == 0; i++) sim.Tick();
            if (site.Damage < 199 || site.Damage > 200)
                throw new Exception($"Signed plot overlap for {(lightning ? "Lightning" : "Blast")} produced {site.Damage}");
        }
    }

    private static void CheckMeleePushes()
    {
        foreach (int drop in new[] { 0, 2000, 3000 })
        {
            var land = new Program.Field(32);
            for (int z = 0; z < land.Size; z++)
            for (int x = 0; x < land.Size; x++)
                land.SetHeight(x, z, z <= 8 ? 3000 : 3000 - drop);
            var sim = IslandSimulation.CreateSkirmish(land, new[] { (UnitRole.Shaman, 3, 8) }, 4752);
            var warrior = sim.Braves[0];
            var chief = sim.Enemies[0];
            // Approach from the high side. Both are in genuine attack contact and
            // the same opening push now encounters either plateau, cliff or water.
            warrior.Z = 7.75f;
            chief.Z = 7.98f;
            if (!sim.OrderAttack(warrior, chief)) throw new Exception("Opening melee order rejected");
            bool pushed = false, airborne = false;
            int movingTurns = 0;
            float firstZ = chief.Z;
            for (int i = 0; i < 50; i++)
            {
                float oldX = chief.X, oldZ = chief.Z;
                sim.Tick();
                pushed |= chief.CombatAction == CombatAction.Pushed;
                airborne |= chief.AirHeight > 0 && chief.AirDraw == 488;
                if (chief.X != oldX || chief.Z != oldZ) movingTurns++;
                if (movingTurns > 0 && !chief.GroundShoved && !chief.IsAirborne && chief.GroundContactTurn < 0) break;
            }
            if (!pushed || chief.Z <= firstZ || airborne != (drop != 0))
                throw new Exception($"Shove at drop {drop}: {movingTurns} movement turns, final Z {chief.Z}, airborne {airborne}");
            if (drop == 0 && (movingTurns < 2 || chief.Life != chief.MaxLife))
                throw new Exception("Level opening shove should slide over successive turns without injury");
            if (drop == 2000 && (chief.MaxLife - chief.Life < 668 || !chief.IsAlive))
                throw new Exception("Cliff impact did not damage the surviving Shaman");
            if (drop == 3000 && (chief.IsAlive || !sim.SkirmishEnded || sim.LivingEnemies != 0))
                throw new Exception("Water landing did not end the skirmish");
        }
        Console.WriteLine("Warrior and Shaman: opening push, level ground, airborne pose, cliff injury and water landing passed.");
    }
}
