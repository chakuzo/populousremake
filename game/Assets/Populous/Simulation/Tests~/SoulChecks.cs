using System;
using System.Collections.Generic;
using System.Linq;
using PopulousRemake;

internal static class SoulChecks
{
    internal static void Run()
    {
        var world=new Program.Field(48);
        for(int z=0;z<48;z++) for(int x=0;x<48;x++) world.SetHeight(x,z,x>=30 && z<16 ? 0 : 160);
        var sim=IslandSimulation.CreateFourTribeMatch(world,5,8,new[]{(7f,8f),(7f,9f)},new[]{
            (Tribe.Dakini,UnitRole.Shaman,20,20),(Tribe.Dakini,UnitRole.Brave,20,21)},4752);
        var follower=sim.Braves[0];var shaman=sim.Enemies[0];
        var worker=sim.Braves[1];worker.X=30;worker.Z=11;
        world.SetHeight(31,12,12); // Navigable three-unit cell, at its sea-level corner.
        int departures=0,entry=0,home=-1;
        sim.SoulDeparted+=p=>departures++;
        sim.DrowningStarted+=p=>entry++;
        sim.ReincarnationStarted+=(tribe,x,z)=>{if(tribe==Tribe.Dakini && x==20 && z==20)home=sim.TickNumber;};
        void Advance(int turn){while(sim.TickNumber<turn)sim.Tick();}
        void Check(bool ok,string why){if(!ok)throw new Exception("Inferno soul: "+why);}
        sim.DamagePerson(follower,follower.Life);
        shaman.X=35;shaman.Z=8;shaman.FacingX=1;shaman.FacingZ=0;
        Advance(1);
        Check(departures==1 && follower.SpiritDraw(1)==304,"missing collapse");
        Check(follower.SpiritFrame(1,.9f)==2 && follower.SpiritFrame(2,.8f)==4 &&
            follower.SpiritFrame(3,.9f)==7 && follower.SpiritFrame(4,.3f)==0,
            "corpse skipped the original eight display frames");
        Check(!worker.IsDrowning && worker.IsAlive,"walkable shoreline corner drowned a worker");
        Check(entry==1 && shaman.IsDrowning && shaman.SpiritDraw(1)==616,"water entry");
        Advance(5);Check(follower.SpiritDraw(5)==312 && shaman.SpiritHeight(5,0)==-64,"prone or sinking pose");
        Advance(16);Check(shaman.IsAlive && shaman.X>36,"16-turn water drift");
        Advance(17);Check(!shaman.IsAlive && departures==1,"death boundary");
        Advance(18);Check(departures==2 && shaman.SpiritDraw(18)==360 && shaman.SpiritHeight(18,0)==40,"water skips land corpse");
        Advance(49);Check(shaman.SpiritHeight(49,0)==1280 && shaman.SpiritDraw(49)==360,"water soul ascent");
        Advance(50);Check(shaman.SpiritDraw(50)==-1,"water soul hidden");
        Advance(132);Check(follower.SpiritDraw(132)==312,"premature ground ascent");
        Advance(133);Check(follower.SpiritDraw(133)==320 && follower.SpiritFrame(133,.9f)==2 &&
            follower.SpiritFrame(134,.9f)==4 && follower.SpiritFrame(135,.65f)==1,"ground release display cycle");
        Advance(136);Check(follower.SpiritHeight(136,0)==40 && follower.SpiritFrame(136)==4,"follower rising at wrong rate");
        Advance(167);Check(follower.SpiritHeight(167,0)==1280 && follower.SpiritDraw(167)==320,"end of ground ascent");
        Advance(168);Check(follower.SpiritDraw(168)==-1,"ground soul hidden");
        Advance(345);Check(home==345 && !shaman.IsAlive,"reincarnation wave");
        Advance(350);Check(shaman.IsAlive && shaman.X==20 && shaman.Z==20 && shaman.SoulStart==-1 && departures==2,"water reincarnation and cleanup");
        foreach (var pattern in new[]{"sea","flat","checker","pit","dry"}) CheckReturnGround(pattern);
        CheckReturnGround("sea",eliminateMatak:true);
        Console.WriteLine("Four tribal circles restored their opening terrain, including the submerged map seam, the dry control and the final repair turn.");
        Console.WriteLine("Inferno souls passed ground collapse, 32-turn ascent, 16-turn drowning, death notification, home wave and water reincarnation.");
    }
    private static void CheckReturnGround(string pattern,bool eliminateMatak=false)
    {
        const int size=80;
        var field=new Program.Field(size);
        for (int z=0;z<size;z++)
        for (int x=0;x<size;x++) field.SetHeight(x,z,320);
        var homes=new[]{(0,0),(20,20),(40,40),(60,60)};
        int[] dry={320,64,512,64};
        int[] low=pattern=="flat" ? new[]{255,257,128,360} : new[]{0,64,201,499};
        int Wrap(int x) => (x+size)%size;
        var rivals=new List<(Tribe,UnitRole,int,int)>();
        for (int i=0;i<4;i++)
        {
            var (x,z)=homes[i];
            for (int dz=-7;dz<=7;dz++)
            for (int dx=-7;dx<=7;dx++) field.SetHeight(Wrap(x+dx),Wrap(z+dz),dry[i]);
            if (i==0) continue;
            rivals.Add(((Tribe)i,UnitRole.Shaman,x,z));
            rivals.Add(((Tribe)i,UnitRole.Brave,x+9,z));
        }
        var sim=IslandSimulation.CreateFourTribeMatch(field,0,0,new[]{(9f,0f)},rivals,4752);
        sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        void Advance(int turn) { while (sim.TickNumber<turn) sim.Tick(); }
        var shamans=sim.Enemies.Where(p=>p.Role==UnitRole.Shaman).Prepend(sim.Shaman).ToArray();
        Advance(97);
        foreach (var p in shamans) sim.DamagePerson(p,p.Life);
        if (eliminateMatak)
        {
            var last=sim.Enemies.Single(p=>p.Tribe==Tribe.Matak && p.Role==UnitRole.Brave);
            sim.DamagePerson(last,last.Life);
        }
        Advance(530);
        int Initial(int i,int dx,int dz) => pattern switch
        {
            "sea" => 0,
            "checker" => low[i]+((dx+dz)&1)*140,
            "pit" when dx!=0 || dz!=0 => 440,
            "dry" => dry[i],
            _ => low[i]
        };
        for (int i=0;i<4;i++)
        for (int dz=-7;dz<=7;dz++)
        for (int dx=-7;dx<=7;dx++)
        {
            var (x,z)=homes[i];
            int h=Initial(i,dx,dz);
            field.SetHeight(Wrap(x+dx),Wrap(z+dz),h);
        }
        for (int turn=559;turn<=581;turn++)
        {
            Advance(turn);
            for (int i=0;i<4;i++)
            {
                var (x,z)=homes[i];
                var p=shamans[i];
                if (p.IsAlive!=(turn>=565 && !(eliminateMatak && i==3)) || p.IsDrowning || (p.IsAlive && (p.X!=x || p.Z!=z)))
                    throw new InvalidOperationException($"Unexpected {p.Tribe} return in {pattern} on turn {turn}.");
                for (int dz=-4;dz<=5;dz++)
                for (int dx=-4;dx<=5;dx++)
                {
                    int h=field.GetHeight(Wrap(x+dx),Wrap(z+dz));
                    bool cleared=turn>=563 && !(eliminateMatak && i==3) &&
                        (dx-.5f)*(dx-.5f)+(dz-.5f)*(dz-.5f)<=19;
                    int expected=cleared ? dry[i] : Initial(i,dx,dz);
                    if (h!=expected) throw new InvalidOperationException(
                        $"{pattern} {p.Tribe} return ground on turn {turn} at ({dx},{dz}) was {h}, expected {expected}.");
                }
            }
            if (pattern=="dry" && turn==580) field.SetHeight(0,0,64);
        }
        if (pattern=="dry")
        {
            field.SetHeight(0,0,64);
            Advance(582);
            if (field.GetHeight(0,0)!=64) throw new InvalidOperationException("The circle kept repairing after turn 581.");
        }
        Advance(585);
        var visible=sim.ReincarnationsSince(sim.TickNumber-25).ToArray();
        if (visible.Length!=(eliminateMatak ? 3 : 4) || visible.Any(w=>w.start!=560) ||
            visible.Where((w,i)=>(int)w.owner!=i).Any() ||
            !visible.Select(w=>(w.x,w.z)).SequenceEqual(homes.Take(visible.Length).Select(h=>((float)h.Item1,(float)h.Item2))))
            throw new InvalidOperationException("Restored home waves lost their original start turn or location.");
        Advance(586);
        if (sim.ReincarnationsSince(sim.TickNumber-25).Any()) throw new InvalidOperationException("Expired waves remained visible.");
        Advance(925);
        if (shamans.Any(p=>!(eliminateMatak && p.Tribe==Tribe.Matak) && (!p.IsAlive || p.IsDrowning))) throw new InvalidOperationException("The home submerged a returning Shaman.");
    }

}
