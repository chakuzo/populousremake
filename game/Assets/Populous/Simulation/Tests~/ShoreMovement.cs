using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void Bodyguards()
    {
        using var trial=ShoreRoom.TrainingMatch("Player");
        var (sim,field)=World(trial.Rules);
        var guards=sim.Braves.Take(sim.ActiveBraveCount).ToArray();
        Check(guards.Length>=15,"crowded bodyguard fixture");
        foreach(var p in guards)
            Check(sim.Orders.OrderGuardShaman(p,sim.Shaman),"assign bodyguard");
        float minSpace=100,slowest=100,fastest=0;
        float Distance(float x,float z,SimUnit unit)
        {
            float dx=GridRoutes.Delta(x,unit.X,field.Size),dz=GridRoutes.Delta(z,unit.Z,field.Size);
            return (float)Math.Sqrt(dx*dx+dz*dz);
        }
        for(int t=0;t<300;t++)
        {
            var before=guards.Select(p=>(p.X,p.Z)).ToArray();
            sim.Tick();
            if(t<135)continue;
            for(int i=0;i<guards.Length;i++)
            {
                var p=guards[i];
                Check(p.GuardedShaman==sim.Shaman && p.IsMoving,"lost escort");
                float d=Distance(before[i].X,before[i].Z,p);
                slowest=Math.Min(d,slowest);
                fastest=Math.Max(d,fastest);
                for(int j=0;j<i;j++)minSpace=Math.Min(minSpace,Distance(guards[j].X,guards[j].Z,p));
            }
        }
        Console.WriteLine($"Escort of {guards.Length}, minimum separation {minSpace:F3}, step {slowest:F3}..{fastest:F3}.");
        Check(slowest>.034f && fastest<.043f && minSpace>.48f,"escort spacing or gait");
        int x=(int)sim.Shaman.X,z=(int)sim.Shaman.Z;
        Check(sim.OrderMove(sim.Shaman,x+2,z),"lead the escort");
        sim.Tick();
        Check(guards.All(p=>p.IsMoving),"escorts stopped during the first step");
    }

    private static void GuardCircuit()
    {
        var field=new Program.Field(64);
        for(int z=0;z<64;z++)for(int x=0;x<64;x++)field.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(field,8,8,new[]{(56f,22f),(56f,23f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,32,42)},7319);
        var west=sim.Orders.PlaceSettlementPlan(Tribe.Blue,17,60,22);
        var east=sim.Orders.PlaceSettlementPlan(Tribe.Blue,17,5,22);
        var person=sim.Brave;
        Check(west!=null && east!=null && sim.Orders.OrderEnterDwelling(person,west),"guard the first fire");
        int sectors=0,steps=0;
        for(int t=0;t<282;t++)
        {
            sim.Tick();
            if(t<96)continue;
            float dx=GridRoutes.Delta(west.X,person.X,64),dz=GridRoutes.Delta(west.Z,person.Z,64);
            if(dx*dx+dz*dz>.55f && dx*dx+dz*dz<2.25f)
                sectors|=1<<((dx>0?1:0)+(dz>0?2:0));
            if(person.IsMoving)steps++;
        }
        Check(sim.Orders.QueueAfterCurrent(person,FollowerCommand.AtSettlement(east)) &&
            person.CommandList?.Patrol==true && person.GuardStation==null,"Shift after a direct campfire order must include both fires");
        int turns=0;
        for(int t=0;t<450;t++)
        {
            sim.Tick();
            var post=turns%2==0 ? east : west;
            if(Math.Abs(GridRoutes.Delta(post.X,person.X,64))<1.1f)turns++;
        }
        Check(turns>=6 && person.CommandList?.Patrol==true,"two posts did not loop");
        Check(steps>=175 && sectors==15,$"one fire, active {steps} sectors {sectors}");
        Check(sim.Orders.OrderMove(person,6,17) && person.CommandList==null,"replace a patrol");
        Console.WriteLine($"One post, {steps}/186 steps on all four sides. Two posts, {turns} crossings.");
    }

    private static void ResumeAfterSermon()
    {
        foreach(bool advance in new[]{false,true})
        {
            var field=new Program.Field(64);
            for(int z=0;z<64;z++)for(int x=0;x<64;x++)field.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(field,4,40,new[]{(11f,40f)},new[]{
                (Tribe.Matak,UnitRole.Preacher,8,12),(Tribe.Dakini,UnitRole.Brave,15,12),
                (Tribe.Dakini,UnitRole.Shaman,48,42)},7319);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var priest=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
            var listener=sim.Enemies[1];
            var action=advance ? FollowerAction.Advance : FollowerAction.Walk;
            Check(sim.Orders.IssueCommandList(priest,new[]{new FollowerCommand(action,25,12),
                new FollowerCommand(FollowerAction.Walk,25,21)}),"two-part march");
            for(int t=0;t<140 && listener.ListeningTo==null;t++)sim.Tick();
            Check(listener.ListeningTo==priest && priest.InterruptedMarch.HasValue && !priest.IsMoving,
                $"{action} stopped for an audience");
            int start=priest.SermonStart;
            while(sim.TickNumber<start+45)sim.Tick();
            Check(priest.SermonStart==start && !priest.HasDestination && listener.Conviction>=45,
                $"{action} continued too soon");
            bool resumed=false;
            for(int t=0;t<500;t++)
            {
                sim.Tick();
                if(priest.KeepsDestination(25,12) && !listener.IsAlive)resumed=true;
            }
            Check(resumed && !priest.InterruptedMarch.HasValue && priest.CommandList==null &&
                Math.Abs(priest.X-25)<1.1 && Math.Abs(priest.Z-21)<1.1,
                $"{action} stranded after sermon at {priest.X:F1},{priest.Z:F1}");
        }
    }

    private static void StayForSermon()
    {
        ResumeAfterSermon();
        foreach(bool withdraw in new[]{false,true})
        {
            var field=new Program.Field(64);
            for(int z=0;z<64;z++)for(int x=0;x<64;x++)field.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(field,20,12,new[]{(11f,40f)},new[]{
                (Tribe.Matak,UnitRole.Preacher,15,12),(Tribe.Dakini,UnitRole.Brave,16,12),
                (Tribe.Dakini,UnitRole.Shaman,48,42)},7319);
            sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            var priest=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
            var listener=sim.Enemies[1];
            Check(sim.Orders.OrderGuardShaman(priest,sim.Shaman),"guard with a Priest");
            for(int t=0;t<8 && listener.ListeningTo==null;t++)sim.Tick();
            Check(listener.ListeningTo==priest && priest.GuardedShaman==sim.Shaman,"stop escorting to preach on the way");
            int start=priest.SermonStart;
            Check(sim.Orders.OrderMove(sim.Shaman,31,12),"Shaman moved away");
            for(int t=0;t<45;t++)sim.Tick();
            Check(priest.SermonStart==start && !priest.HasDestination && listener.Conviction>=45,
                "automatic formation interrupted a sermon");
            if(withdraw)
            {
                Check(sim.Orders.OrderMove(priest,5,12),"explicit retreat");
                for(int t=0;t<12;t++)sim.Tick();
                Check(listener.ListeningTo==null && priest.SermonStart<0 && priest.GuardedShaman==null &&
                    (listener.AttackTarget==priest || priest.InCombat || priest.Life<priest.MaxLife),
                    "withdrawal shielded a Priest from the former listener");
                continue;
            }
            while(sim.TickNumber<start+125)sim.Tick();
            Check(!listener.IsAlive && priest.GuardedShaman==sim.Shaman && sim.Braves.Count>=3,"finish conversion");
            for(int t=0;t<170;t++)sim.Tick();
            Check(Math.Abs(priest.X-sim.Shaman.X)<1.5 && priest.SermonStart<0,"resume escort after the sermon");
        }
    }

    private static void ContinuousFlight()
    {
        foreach (bool passenger in new[]{false,true})
        foreach (bool steer in new[]{false,true})
        {
            var field=new Program.Field(64);
            for(int z=0;z<64;z++)for(int x=0;x<64;x++)field.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(field,4,4,new[]{(57f,17f)},
                new[]{(Tribe.Dakini,UnitRole.Brave,32,42)},7319);
            var hull=sim.LaunchVehicle(Tribe.Blue,3,57,17);
            Check(sim.Orders.OrderBoard(sim.Brave,hull),"board a balloon");
            for(int t=0;t<40 && sim.Brave.Boat==null;t++)sim.Tick();
            Check(sim.Brave.Boat==hull,"pilot aboard");
            int start=sim.TickNumber;
            float travelled=0;
            for(int t=0;t<80;t++)
            {
                float before=hull.X;
                int targetZ=steer ? 16+(t/3%3) : 17;
                Check(passenger ? sim.Orders.OrderMove(sim.Brave,16,targetZ) : sim.Orders.OrderBoatMove(hull,16,targetZ),
                    "steer across seam");
                sim.Tick();
                float step=GridRoutes.Delta(before,hull.X,field.Size);
                travelled+=step;
                if(t>6)Check(step>.19f && hull.Speed==110 && hull.TravelStart==start,
                    $"balloon stalled on click {t} after {travelled:F3} cells at {hull.Speed}");
            }
            Check(travelled>15 && sim.Orders.OrderBoatMove(hull,16,17),"preserve cruising speed");
            for(int t=0;t<70;t++)sim.Tick();
            Check(hull.X==16 && hull.Z==17 && hull.Route==null && hull.Speed==0,"stop at final order");
            Check(sim.Orders.OrderDisembark(hull,18,17),"land");
            for(int t=0;t<24 && sim.Brave.Boat!=null;t++)sim.Tick();
            Check(sim.Brave.Boat==null,"pilot could not disembark");
            Console.WriteLine($"Balloon, {(passenger?"rider":"hull")}, steering {steer}, 80 commands, {travelled:F2} cells.");
        }
    }
}
