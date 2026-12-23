using System;
using System.IO;
using System.Linq;
using System.Threading;
using PopulousRemake;

internal static class HazardChecks
{
    private static void Check(bool ok,string why)
    {
        if (!ok) throw new InvalidOperationException("Hazards: "+why);
    }

    private static IslandSimulation Open(params (float x,float z)[] village)
    {
        var land=new Program.Field(64);
        for(int z=0;z<64;z++)
        for(int x=0;x<64;x++) land.SetHeight(x,z,256);
        return IslandSimulation.CreateFourTribeMatch(land,40,40,village,new[]{(Tribe.Dakini,UnitRole.Shaman,16,14)},4752);
    }

    private static void Advance(IslandSimulation sim,int turn)
    {
        while(sim.TickNumber<turn) sim.Tick();
    }

    private static void CheckSwampShore()
    {
        var land=new Program.Field(64);
        for (int z=0;z<64;z++)
            for (int x=0;x<64;x++) land.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(land,40,40,new[]{(40f,41f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,3,3)},4752);
        FollowerSpellCast cast=null;
        sim.HazardStarted+=s=>cast=s;
        Check(sim.CastHazard(11,Tribe.Dakini,0,0),"shore spell across the map seam");
        Advance(sim,cast.ImpactTurn);
        var swamp=sim.Hazards.Single();
        for (int z=-3;z<=3;z++)
            for (int x=-3;x<=3;x++) land.SetHeight(GridRoutes.Wrap(x,64),GridRoutes.Wrap(z,64),0);
        // The first vertex supplies shore to four of the nine cells. The second supplies a fifth.
        land.SetHeight(63,63,1);
        land.SetHeight(3,3,1);
        Advance(sim,cast.ImpactTurn+swamp.SwampFirstScan);
        Check(sim.Hazards.Count==1,"five shore cells should support the patch");
        land.SetHeight(3,3,0);
        Advance(sim,sim.TickNumber+3);
        Check(sim.Hazards.Count==1,"a flooded patch vanished between its searches");
        sim.Tick();
        Check(sim.Hazards.Count==0,"four shore cells should lose the flooded patch");
    }

    private static void CheckSwampRemoval()
    {
        IslandSimulation Create()
        {
            var field=new Program.Field(64);
            for (int z=0;z<64;z++)
                for (int x=0;x<64;x++) field.SetHeight(x,z,256);
            var game=IslandSimulation.CreateFourTribeMatch(field,4,4,new[]{(4f,5f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,16,14)},4752);
            game.GrantHeadShot(11);
            game.GrantHeadShot(11);
            game.Orders.Journal=new InfernoJournal(4752,false,new string('A',64));
            return game;
        }
        var sim=Create();
        Check(sim.Orders.CastSpell(11,0,0),"first Blue Swamp");
        Advance(sim,60);
        Check(sim.Orders.CastSpell(11,0,0),"second Blue Swamp");
        Advance(sim,120);
        Check(sim.Hazards.Count==2,"two overlapping patches");
        Check(!sim.Orders.RemoveSwamp(1.5f,0) && !sim.Orders.RemoveSwamp(61.5f,0),
            "four pointer half-cells on either side should miss");
        var first=sim.Hazards[0];
        Check(sim.Orders.RemoveSwamp(62,1) && first.RemovalOrdered && !sim.Hazards[1].RemovalOrdered,
            "edge of selection across the seam should mark the older patch");
        var journal=sim.Orders.Journal;
        journal.SavedTurn=sim.TickNumber;
        journal.SavedState=sim.InfernoStateFingerprint();
        Check(journal.CommandCount==3,"only accepted orders enter the journal");
        string save=Path.Combine(Path.GetTempPath(),"populous-swamp-"+Guid.NewGuid().ToString("N")+".popsave");
        try
        {
            journal.Write(save);
            var restored=Create();
            InfernoJournal.Read(save).Restore(restored,CancellationToken.None);
            Check(restored.Hazards[0].RemovalOrdered && !restored.Hazards[1].RemovalOrdered,"paused removal restored");
            sim.Tick();
            restored.Tick();
            Check(sim.Hazards.Count==1 && sim.Hazards[0]!=first && restored.Hazards.Count==1 &&
                sim.InfernoStateFingerprint()==restored.InfernoStateFingerprint(),"delete on the following turn");
        }
        finally { if (File.Exists(save)) File.Delete(save); }
        Check(sim.CastHazard(11,Tribe.Dakini,20,14),"rival Swamp");
        Advance(sim,200);
        Check(sim.Hazards.Count==2 && !sim.Orders.RemoveSwamp(20,14),"cannot remove another tribe's Swamp");
    }

    private static void CheckWindBuildings()
    {
        bool lastTurnHit=false;
        foreach (var (model,owner,angle,dx,dz) in new[]{
            (1,Tribe.Blue,0,0,0),(4,Tribe.Dakini,0,0,0),(5,Tribe.Chumara,1,0,0),
            (6,Tribe.Dakini,0,1,0),(6,Tribe.Blue,1,0,1),(8,Tribe.Matak,0,1,-1),
            (7,Tribe.Matak,2,0,0),(15,Tribe.Chumara,1,0,1)})
        {
            var sim=Open((40,41));
            var roof=sim.PlaceSettlementPlan(owner,model,22,18,angle);
            Check(roof!=null,"wind test roof placement");
            var hut=roof.Construction;
            hut.Stage=4; hut.Wood=hut.RequiredWood;
            sim.Tick();
            var wall=roof.Walls;
            Check(wall!=null && wall.EntityCell(64)==(22+dx,18+dz),"wrong map cell for model "+model);
            Advance(sim,model+angle+1);
            FollowerSpellCast cast=null;
            sim.HazardStarted+=spell=>cast=spell;
            Check(sim.CastHazard(4,Tribe.Dakini,22,18),"wind over actual settlement");
            Advance(sim,cast.ImpactTurn);
            var wind=sim.Hazards.Single();
            int hits=0;
            for(int age=1;age<=221;age++)
            {
                bool inCell=age>=17;
                wind.X=22+dx+(inCell ? 0 : 4f);
                wind.Z=18+dz;
                int wood=wall.Wood;
                int outer=wall.Stage;
                sim.Tick();
                if (wood==wall.Wood) continue;
                Check(inCell && age<=200 && wood-wall.Wood==100,"out-of-range, expired or oversized roof loss");
                for(int layer=outer;layer>wall.Stage;layer--)
                    Check(wall.LiftedBy(layer,sim.TickNumber)==wind && wall.StageLossTurn(layer)==sim.TickNumber &&
                        wall.LiftedBy(layer,sim.TickNumber+1)==null,"missing or stale wind layer");
                Check(wind.WindAt(sim.TickNumber)==(wind.X,wind.Z),"wake lost its moving centre");
                if (age==200) lastTurnHit=true;
                hits++;
                wall.Repair(100);
            }
            Check(hits>=20 && hits<=75,"missing or guaranteed wind damage at a settled roof");
        }
        Check(lastTurnHit,"no roof sampled on the last active turn");
    }

    private static void CheckTowerGuard()
    {
        var sim=Open((20,16));
        var guard=sim.Braves[0];
        var roof=sim.PlaceSettlementPlan(Tribe.Blue,4,20,14);
        roof.Construction.Wood=roof.Construction.RequiredWood;
        roof.Construction.Stage=4;
        Check(sim.OrderEnterDwelling(guard,roof),"assign wind test guard");
        for(int i=0;i<140 && !guard.InGuardTower;i++) sim.Tick();
        Check(guard.InGuardTower,"guard on deck");
        FollowerSpellCast cast=null;
        sim.HazardStarted+=s=>cast=s;
        Check(sim.CastHazard(4,Tribe.Dakini,guard.X,guard.Z),"cast on guard");
        Advance(sim,cast.ImpactTurn+1);
        Check(guard.Whirlwind!=null && !guard.InGuardTower && !guard.IsInsideHut && !roof.Walls.Destroyed,
            "Whirlwind pulls the guard from a standing tower");
    }

    private static void CheckWindExpiry()
    {
        var sim=Open((40,41));
        FollowerSpellCast cast=null;
        sim.HazardStarted+=s=>cast=s;
        Check(sim.CastHazard(4,Tribe.Dakini,20,14),"expiry fixture cast");
        Advance(sim,cast.ImpactTurn);
        var wind=sim.Hazards.Single();
        var dust=wind.Funnel.Dust;
        SimUnit carried=null,late=null,after=null;
        for(int age=0;age<=231;age++)
        {
            if(age>0) sim.Tick();
            int layerCount=Math.Min(16,Math.Max(216-age,0));
            if(age<224)
            {
                Check(wind.Funnel.VisibleLayers==layerCount,"funnel collapse age "+age);
                for(int i=0;i<layerCount;i++)
                {
                    var (x,z,y)=wind.Funnel.Layers[i];
                    Check(y==256+90*(i-(age>200 ? 1 : 0)),"ring altitude");
                    if(i+1==layerCount) continue;
                    var next=wind.Funnel.Layers[i+1];
                    float dx=(x-next.x)*512,dz=(z-next.z)*512;
                    Check(dx>=-20 && dx<=19 && dz>=-20 && dz<=19,"neighbouring ring offsets");
                }
            }
            int visibleDust=Enumerable.Range(0,dust.Length).Count(i=>wind.Funnel.HasDust(i,age));
            Check(visibleDust==Math.Min(Math.Min(8,age),Math.Max(231-age,0)),"dust lifetime at "+age);
            if(age>=1 && age<=215)
            {
                var grit=dust[age%8];
                var layer=wind.Funnel.Layers[0];
                Check(grit.x==GridRoutes.Wrap(layer.x,64) && grit.z==GridRoutes.Wrap(layer.z,64) && grit.altitude==256,
                    "dust left on the ground at the bottom ring");
            }
            if(age>=224)
            {
                Check(sim.Hazards.Count==0 && (sim.HazardForView(cast)!=null)==(age<231),
                    "save restoration can find the remaining dust after the controller expires");
                int restored=0;
                void Restored(FollowerSpellCast spell) { if(spell==cast) restored++; }
                sim.HazardStarted+=Restored;
                sim.ShowRestoredSpells();
                sim.HazardStarted-=Restored;
                Check(restored==(age<231 ? 1 : 0),"restore the visible spell exactly once");
            }
            if(age>=198 && age<=200)
            {
                var step=LandBridgeFlight.OffsetAtAngle(wind.TravelAngle,120);
                float nextX=GridRoutes.Wrap(wind.X+step.x/512f,64),nextZ=GridRoutes.Wrap(wind.Z+step.z/512f,64);
                var person=sim.AddSettlementBrave(Tribe.Blue,GridRoutes.Nearest(nextX,64),GridRoutes.Nearest(nextZ,64));
                if(age==198) carried=person;
                if(age==199)
                {
                    Check(carried.Whirlwind==wind,"late pickup on turn 199");
                    late=person;
                }
                if(age==200)
                {
                    Check(carried.Whirlwind==null && late.Whirlwind==null && carried.IsAirborne && late.IsAirborne,
                        "both the carried and newly encountered people are ejected on turn 200");
                    after=person;
                }
            }
            if(age==201) Check(after.Whirlwind==null && !after.IsAirborne && carried.AirHeight>0 && late.AirHeight>0,
                "no capture during collapse");
        }
    }

    internal static void Run()
    {
        var sim=Open((20,14),(21,14),(22,14));
        var first=sim.Braves[0]; var protectedFollower=sim.Braves[1];protectedFollower.IsShielded=true;
        FollowerSpellCast cast=null;
        sim.HazardStarted+=s=>cast=s;
        Check(sim.CheckHazardTarget(11,40,40)==IslandSimulation.CastTarget.Blocked &&
              sim.SpellCapacity(11)==3 && sim.SpellCapacity(4)==3,"native ledger and cap");
        Check(sim.CastHazard(11,Tribe.Dakini,20,14),"cast");
        Advance(sim,cast.ImpactTurn);
        var swamp=sim.Hazards.Single();
        Check(first.IsAlive && (swamp.X,swamp.Z)==(20f,14f),"arrival");
        Advance(sim,cast.ImpactTurn+swamp.SwampFirstScan);
        Check(!first.IsAlive && !protectedFollower.IsAlive && sim.Braves[2].IsAlive &&
              first.SwampDraw(sim.TickNumber)==304 && swamp.Remaining==8,"drown, reach and shield");
        Advance(sim,first.SwampDeath+6);
        Check(first.SwampDraw(sim.TickNumber)==312,"second drowning sequence");
        var nearby=Enumerable.Range(0,12).Select(i=>sim.AddSettlementBrave(Tribe.Dakini,20,14)).ToList();
        sim.Tick();
        Check(nearby.All(p=>p.IsAlive),"a visitor drowned between the four-turn searches");
        sim.Tick();
        Check(sim.Hazards.Count==0 && nearby.Count(p=>p.IsAlive)==4,"ten-life capacity and friendly fire");

        CheckSwampShore();
        CheckSwampRemoval();

        sim=Open((20,14),(20,14));
        var victim=sim.Braves[0]; var shield=sim.Braves[1];shield.IsShielded=true;
        sim.HazardStarted+=s=>cast=s;
        Check(sim.CastHazard(4,Tribe.Dakini,20,14),"wind cast");
        Advance(sim,cast.ImpactTurn+1);
        int life=victim.Life;
        Check(victim.Whirlwind!=null && victim.IsAirborne && victim.AirDraw==152 &&
              shield.Whirlwind==null && !shield.IsAirborne && !sim.OrderMove(victim,10,10),
              "capture, immunity and command lock");
        int release=victim.WindRelease;
        var wind=victim.Whirlwind;
        // The center of each carried pose follows the current funnel, including across the map seam.
        (int x,int z)[] recordedOrbit={(7,10),(-11,23),(-40,6),(-37,-39),(15,-65),(75,-27),(73,56),(-8,106),
            (-105,58),(-119,-63),(-14,-147),(124,-100),(165,54),(48,180),(-134,150),(-212,-32),(-96,-207),(127,-205)};
        float previousHeight=0;
        while(sim.TickNumber<release)
        {
            int phase=19-(release-sim.TickNumber);
            var (dx,dz)=recordedOrbit[phase-1];
            Check((int)Math.Round(GridRoutes.Delta(wind.X,victim.X,64)*512)==dx &&
                (int)Math.Round(GridRoutes.Delta(wind.Z,victim.Z,64)*512)==dz,"native carried pose "+phase);
            int minimum=(phase*1440+18)/19-38;
            Check(victim.AirHeight>=Math.Max(previousHeight,minimum) &&
                victim.AirHeight<=Math.Max(previousHeight,minimum+75),"native lift band "+phase);
            previousHeight=victim.AirHeight;
            sim.Tick();
        }
        Advance(sim,release);
        Check(victim.Whirlwind==null && victim.IsAirborne && victim.Life==life && victim.AirHeight>1000,"launch");
        float highest=victim.AirHeight;
        while(victim.IsAlive && victim.IsAirborne && sim.TickNumber<release+50)
        {
            sim.Tick(); highest=Math.Max(highest,victim.AirHeight);
        }
        Check(highest>1800 && Math.Abs(victim.Life-Math.Max(0,life-700))<=4 && shield.Life==shield.MaxLife,
              $"ballistic arc and native minus-700 landing (peak {highest}, hp {victim.Life}/{life}, shield {shield.Life}/{shield.MaxLife}, airborne {victim.IsAirborne})");
        Advance(sim,cast.ImpactTurn+224);
        Check(sim.Hazards.Count==0,"expired vortex");
        CheckWindExpiry();
        CheckTowerGuard();
        CheckWindBuildings();
        Console.WriteLine("Swamp and Whirlwind passed original range, ten victims, friendly fire, shielding, buildings, release, fall damage and duration.");
    }
}
