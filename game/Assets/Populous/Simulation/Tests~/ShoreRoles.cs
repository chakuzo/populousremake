using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void PriestAndShaman()
    {
        // A passing leader is immune to preaching. She can still be
        // intercepted and pinned in a real exchange at close range.
        foreach(string trial in new[]{"passing","ordered","defending","sermon","nearby","distant","allied","hold","march"})
        {
            var roster=Roster(3);
            if(trial=="allied")
            {
                roster[0]=roster[0].With(team:1);
                roster[1]=roster[1].With(team:1);
            }
            var (sim,_)=World(new ShoreRules(roster,training:true));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            for(int t=0;t<60;t++)sim.Tick();
            var priest=sim.Enemies.First(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Preacher);
            var leader=sim.Shaman;
            var where=ShoreMap.Classic.Camp(6);
            int x=where.x,z=where.z;
            (priest.X,priest.Z)=(x,z);
            (leader.X,leader.Z)=(x,z+1);
            if(trial=="passing" || trial=="march")
            {
                (leader.X,leader.Z)=(x-3,z+1);
                Check(sim.Orders.OrderMove(leader,x+4,z+1),"Shaman passes the Priest");
            }
            if(trial=="ordered" || trial=="march")
            {
                sim.SetViewer(priest.Tribe);
                Check(trial=="ordered" ? sim.Orders.OrderAttack(priest,leader) :
                    sim.Orders.OrderMove(priest,x-4,z),"Priest order against a Shaman");
            }
            if(trial=="defending")Check(sim.Orders.OrderAttack(leader,priest),"challenge the Priest");
            if(trial=="nearby")leader.X=x-2.5f;
            if(trial=="distant")leader.X=x-6.5f;
            if(trial=="hold")priest.HoldingGround=true;
            if(trial=="sermon")
            {
                var listener=sim.Braves.First(p=>p.IsAlive);
                (listener.X,listener.Z)=(x+1,z);
                for(int t=0;t<15;t++)sim.Tick();
                Check(listener.ListeningTo==priest && priest.SermonStart>=0 && !leader.InCombat,
                    "passing leader drew Priest away from his audience");
                Check(sim.Orders.OrderAttack(leader,priest),"challenge a speaking Priest");
            }
            if(trial is "allied" or "hold" or "distant")
            {
                if(trial=="allied")(leader.X,leader.Z)=(x+.2f,z);
                for(int t=0;t<50;t++)sim.Tick();
                Check(!priest.HasAttackOrder && !priest.InCombat && !leader.InCombat,"invalid pursuit, "+trial);
                continue;
            }
            bool contact=false,returned=false,stuck=false;
            sim.MeleeStrike+=(a,b,damage,_)=>{
                if(damage<=0)return;
                if(a==priest && b==leader)contact=true;
                if(b==priest && a==leader)returned=true;
            };
            for(int t=0;t<170 && !(contact && returned);t++)
            {
                sim.Tick();
                if(leader.InCombat && priest.InCombat && !stuck)
                {
                    stuck=true;
                    var walker=sim.MyShaman==leader?leader:priest;
                    Check(sim.Orders.OrderMove(walker,x-6,z) && walker.InCombat && walker.AfterFight!=null,
                        "ordinary walk should wait for the duel");
                }
                Check(leader.ListeningTo==null,"Priest converted a Shaman");
            }
            Check(contact && returned && stuck,
                $"Priest duel {trial} contact {contact} reply {returned} held {stuck} at {priest.X}/{leader.X}");
        }
        Console.WriteLine("Priest intercepted and fought a Shaman. Sermon, hold, distance and ally exceptions passed.");
    }

    private static void HighGroundSermon()
    {
        foreach(bool tower in new[]{false,true})
        {
            var (sim,world)=World(new ShoreRules(Roster(2),training:true));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            for(int i=0;i<60;i++)sim.Tick();
            var priest=sim.MyPeople.First(p=>p.Role==UnitRole.Preacher && !p.IsInsideHut);
            var listener=sim.Enemies.First(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Brave && !p.IsInsideHut);
            sim.SetViewer(Tribe.Dakini);
            Check(sim.Orders.HoldGround(listener),"station listener");
            sim.SetViewer(Tribe.Blue);
            var (x,z)=sim.Shores.Map.Camp(6);
            if(tower)
            {
                var site=sim.Dwellings.Single(d=>d.Model==4 && d.Tribe==Tribe.Blue);
                Check(sim.Orders.ReleaseSettlementOccupant(site,site.Garrison) &&
                    sim.Orders.OrderEnterDwelling(priest,site),"bring priest to tower");
                for(int t=0;t<280 && !priest.InGuardTower;t++)sim.Tick();
                Check(priest.InGuardTower,"preacher on deck");
                (x,z)=(site.X,site.Z);
            }
            else
            {
                Check(sim.Orders.HoldGround(priest),"station hill priest");
                (priest.X,priest.Z)=(x,z);
            }
            void Slope(int top,bool wall=false)
            {
                for(int dx=-2;dx<=2;dx++)
                for(int dz=-6;dz<=2;dz++)
                    world.SetHeight(x+dx,z+dz,dz>=0?top:wall && dz==-2?896:128);
            }
            float reach=tower?4.25f:3.25f;
            (listener.X,listener.Z)=(x,z-reach);
            Slope(128);
            sim.Tick();
            Check(listener.ListeningTo==null,"low ground bonus");
            Slope(384,true);
            sim.Tick();
            Check(listener.ListeningTo==null,"preached over an intervening peak");
            Slope(384);
            for(int i=0;i<6;i++)sim.Tick();
            Check(listener.ListeningTo==priest && listener.Conviction>0 &&
                Math.Abs(listener.Z-z+reach)<.01f && priest.InGuardTower==tower,
                $"downhill sermon from tower {tower}, at {priest.X},{priest.Z} to {listener.X},{listener.Z}");
            Slope(128);
            sim.Tick();
            Check(listener.ListeningTo==null && listener.Conviction==0,"lost high ground");
        }
        Console.WriteLine("Priests reached the valley on foot and from a hilltop tower. A ridge blocked the sermon.");
    }

    private static void Callings()
    {
        HighGroundSermon();
        static int Trial(int speakers)
        {
            var field=new Program.Field(64);
            for(int z=0;z<64;z++)for(int x=0;x<64;x++)field.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(field,5,5,new[]{(4f,5f)},new[]{
                (Tribe.Matak,UnitRole.Preacher,25,22),(Tribe.Matak,UnitRole.Preacher,25,23),
                (Tribe.Dakini,UnitRole.Brave,31,23),(Tribe.Dakini,UnitRole.Warrior,32,23),
                (Tribe.Dakini,UnitRole.Shaman,40,43)},4317);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var brave=sim.Enemies[2];
            var warrior=sim.Enemies[3];
            var speakersHere=sim.Enemies.Take(speakers).Select(p=>sim.ChangeFollowerTribe(p,Tribe.Blue)).ToArray();
            if (speakers==1)sim.Enemies[1].X=11;
            brave.IsInvisible=true;
            foreach(var priest in speakersHere)
            {
                Check(sim.Orders.OrderAttack(priest,warrior),"send Priest to gathering");
            }
            foreach(var priest in speakersHere)priest.IsInvisible=true;
            int start=-1;
            for(int i=0;i<240;i++)
            {
                sim.Tick();
                if(i==22)
                {
                    speakersHere[0].IsInvisible=false;
                    Check(sim.OrderTribalAttack(warrior,speakersHere[0]),"challenge Priest");
                    speakersHere[0].IsInvisible=true;
                }
                Check(speakersHere.All(p=>p.IsAlive && p.Life==p.MaxLife && !p.InCombat),"punched through a sermon");
                if(warrior.ListeningTo!=null && start<0)start=sim.TickNumber;
                if(start>=0 && sim.TickNumber==start+22)
                {
                    Check(brave.ListeningTo!=null && warrior.PreachingDraw(sim.TickNumber)==144 &&
                        brave.PreachingDraw(sim.TickNumber)==144,$"visible kneeling and invisible listener, {speakers} @ {sim.TickNumber}, Warrior {warrior.X} draw {warrior.PreachingDraw(sim.TickNumber)}, Brave {brave.X} draw {brave.PreachingDraw(sim.TickNumber)}, Priest {speakersHere[0].X}");
                    Check(speakersHere.All(p=>!p.IsInvisible && p.SermonStart>=0),"invisible speaker");
                    Check(!sim.OrderTribalAttack(warrior,speakersHere[0]),"listening Warrior broke free");
                    var leader=sim.Enemies.Single(p=>p.Tribe==warrior.Tribe && p.Role==UnitRole.Shaman);
                    Check(!sim.OrderGuardShaman(warrior,leader) && warrior.ListeningTo!=null,
                        "escort assignment stole a listener");
                }
                if(!warrior.IsAlive && !brave.IsAlive)break;
            }
            Check(start>=0 && !warrior.IsAlive && !brave.IsAlive && sim.Braves.Any(p=>p.Role==UnitRole.Warrior && p.IsAlive),
                "conversion by "+speakers+" speakers, started at "+start);
            Check(sim.Braves.Any(p=>p.Role==UnitRole.Warrior && p.SteadfastUntil>sim.TickNumber),
                "new convert left open to an immediate rival conversion");
            return sim.TickNumber-start+1;
        }
        int solo=Trial(1),duet=Trial(2);
        Console.WriteLine($"Both a Warrior and an invisible Brave joined after {solo} turns with one speaker, {duet} with two.");
        Check(duet<solo*.72f,"shared preaching");

        var (game,_)=World(new ShoreRules(Roster(3),training:true));
        var spy=game.MyPeople.First(p=>p.Role==UnitRole.Spy);
        var actor=game.Enemies.First(p=>p.Tribe==Tribe.Dakini && p.Role==UnitRole.Warrior);
        var priest=game.Enemies.First(p=>p.Tribe==Tribe.Chumara && p.Role==UnitRole.Preacher);
        var sentry=game.Enemies.First(p=>p.Tribe==Tribe.Chumara && p.Role==UnitRole.Warrior);
        Check(game.Orders.OrderAttack(spy,actor),"copy Warrior");
        for(int t=0;t<15;t++)game.Tick();
        Check(spy.IsDisguised && spy.DisplayRole(Tribe.Chumara)==actor.Role && spy.DisplayRole(game.Viewer)==actor.Role &&
            spy.DisplayTribe==actor.Tribe && !spy.HasAttackOrder,"masked as the wrong person");
        var where=ShoreMap.Classic.Camp(6);
        (spy.X,spy.Z)=(where.x,where.z);
        (priest.X,priest.Z)=(where.x+.7f,where.z);
        (sentry.X,sentry.Z)=(where.x,where.z+1);
        for(int t=0;t<30;t++)game.Tick();
        Check(spy.IsDisguised && spy.ListeningTo==null && !spy.InCombat && !sentry.HasAttackOrder,
            $"a third tribe saw through the disguise, masked {spy.IsDisguised}, listener {spy.ListeningTo?.Tribe}, fighting {spy.InCombat}, guard {sentry.AttackTarget?.Tribe}, spy life {spy.Life}");
        game.SetViewer(Tribe.Chumara);
        Check(game.Orders.OrderAttack(priest,spy),"preach to a suspect");
        game.Tick();
        Check(!spy.IsDisguised && spy.ListeningTo==priest,"explicit sermon missed the Spy");
        Console.WriteLine("A copied Warrior passed a third tribe's Priest and Warrior. An explicit sermon exposed the Spy.");

        PriestAndShaman();
        LastSentry();
        CastAcrossCliff(false);
        CastAcrossCliff(true);
    }

    private static void CastAcrossCliff(bool rim)
    {
        var (game,field)=World(new ShoreRules(Roster(2,2)));
        for(int i=0;i<90;i++)game.Tick();
        var attacker=game.Shaman;
        var target=game.LeaderOf(Tribe.Dakini);
        int c=field.Size/2;
        for(int z=-8;z<=8;z++)
        for(int x=-28;x<=8;x++)
            field.SetHeight(c+x,c+z,Math.Abs(x)<=2 && Math.Abs(z)<=2?720:112);
        (attacker.X,attacker.Z)=(c-24,c);
        (target.X,target.Z)=(c,c);
        if(rim)attacker.X=c-game.LightningRange-.5f;
        float start=attacker.X,range=game.LightningRange;
        LightningStrike released=null;
        game.LightningStarted+=strike=>released=strike;
        game.GrantHeadShot(3);
        Check(GridRoutes.Find(field,(int)start,c,c,c)==null &&
            game.CheckPlayerSpellTarget(3,c,c)==IslandSimulation.CastTarget.OutOfRange,"isolated ledge beyond Lightning range");
        Check(game.Orders.OrderAttack(attacker,target) && attacker.IsWaitingForRoute,"blocked melee order to a cliff");
        Check(game.SetSteward(Tribe.Blue,ShorePlayer.Medium),"recover a blocked attack");
        game.SetViewer(Tribe.Dakini);
        for(int n=0;n<460 && target.IsAlive;n++)game.Tick();
        Check(!target.IsAlive && attacker.X>c-20 && attacker.X<c-2 && game.StrategyOf(Tribe.Blue).casts>0,
            $"attacker failed to cast from the bank, X {attacker.X}, target life {target.Life}, moving {attacker.IsMoving}");
        if(rim)
        {
            Check(released!=null && Math.Abs(released.SourceX-start)<.01f &&
                released.TargetX-start<=range && c-released.TargetX>.4f,
                "must use a reachable impact point at the spell boundary");
            Console.WriteLine("A paid Lightning at the range boundary caught the stationary rival just beyond it.");
        }
        else Console.WriteLine("A Shaman walked into range to strike a rival on an isolated ledge.");
    }

    private static void LastSentry()
    {
        var (game,_)=World(new ShoreRules(Roster(2),training:true));
        Check(game.SetSteward(Tribe.Dakini,ShorePlayer.Human),"stand down invading tribe");
        var spy=game.MyPeople.First(p=>p.Role==UnitRole.Spy);
        var worker=game.MyPeople.First(p=>p.Role==UnitRole.Brave);
        var intruder=game.Enemies.First(p=>p.Role==UnitRole.Warrior);
        game.DamagePerson(game.Shaman,game.Shaman.Life,attacker:Tribe.Dakini);
        foreach(var person in game.MyPeople.ToArray())
            if(person!=spy && person!=worker)game.DamagePerson(person,person.Life,attacker:Tribe.Dakini);
        Check(game.Orders.OrderAttack(spy,intruder),"sentry adopts a disguise");
        for(int n=0;n<18;n++)game.Tick();
        var camp=ShoreMap.Classic.Camp(0);
        (spy.X,spy.Z)=(camp.x-2,camp.z);
        (intruder.X,intruder.Z)=(camp.x+2,camp.z);
        intruder.HoldingGround=true;
        (worker.X,worker.Z)=(camp.x,camp.z+10);
        Check(game.SetSteward(Tribe.Blue,ShorePlayer.Hard),"sentry command");
        game.SetViewer(Tribe.Dakini);
        for(int n=0;n<16;n++)game.Tick();
        Check(spy.IsDisguised && !spy.InCombat,"exposed a Spy while other defenders remained");
        game.DamagePerson(worker,worker.Life,attacker:Tribe.Dakini);
        for(int n=0;n<84 && !spy.InCombat;n++)game.Tick();
        Check(!spy.IsDisguised && spy.InCombat && spy.AttackTarget==intruder,
            $"last sentry hid in camp, masked {spy.IsDisguised}, target {spy.AttackTarget?.Role}, alive {spy.IsAlive}");
        Console.WriteLine("The disguised Spy stayed hidden until it became the last defender, then engaged the intruder.");
    }
}
