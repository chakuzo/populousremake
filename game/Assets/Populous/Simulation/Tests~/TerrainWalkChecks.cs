using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PopulousRemake;

internal static class TerrainWalkChecks
{
    internal static void CheckChangedRoutes()
    {
        var field=new Program.Field(32){CellNavigation=true};
        for (int z=0;z<field.Size;z++)
        for (int x=0;x<field.Size;x++) field.SetHeight(x,z,128);
        var person=new SimUnit(UnitRole.Brave,4,6,field.Size){HasDestination=true,GoalX=12,GoalZ=6};
        person.Plan(field,0);
        int crossing=6*field.Size+8;
        bool CrossesBank() => Enumerable.Range(0,person.PreviewStepCount).Any(i=>person.PreviewStep(i)==crossing);
        if (!CrossesBank()) throw new InvalidOperationException("Missing initial straight route.");
        for (int z=6;z<=7;z++)
        for (int x=8;x<=9;x++) field.SetHeight(x,z,0);
        person.Advance(field,person.Role,2,true);
        if (!CrossesBank()) throw new InvalidOperationException("A distant route edge changed before the zone update.");
        for (int t=3;t<=9;t++) person.Advance(field,person.Role,t,false);
        if (CrossesBank() || !person.IsMoving || !person.KeepsDestination(12,6))
            throw new InvalidOperationException("A person failed to go around the new water on the next zone update.");

        var corner=new Program.Field(16){CellNavigation=true};
        (int x,int z)[] neighbours={(0,0),(15,0),(0,15),(15,15)};
        if (neighbours.Any(p=>corner.WalkCell(p.x,p.z).HasLand)) throw new InvalidOperationException("Expected water at the seam.");
        corner.SetHeight(0,0,512);
        if (neighbours.Any(p=>!corner.WalkCell(p.x,p.z).HasLand))
            throw new InvalidOperationException("An edited corner left an outdated cell across the seam.");
    }

    internal static void CheckPartyPaces()
    {
        var field=new Program.Field(128){CellNavigation=true};
        for (int z=0;z<128;z++)
        for (int x=0;x<128;x++) field.SetHeight(x,z,640);
        var sim=IslandSimulation.CreateFourTribeMatch(field,6,4,new[]{(6f,6f)},
            new[]{(Tribe.Dakini,UnitRole.Warrior,6,8),(Tribe.Dakini,UnitRole.Preacher,6,10),
                  (Tribe.Dakini,UnitRole.Spy,6,12),(Tribe.Dakini,UnitRole.Firewarrior,6,14),
                  (Tribe.Dakini,UnitRole.Shaman,80,36)},4752);
        foreach (var recruit in sim.Enemies.Where(p=>p.Role!=UnitRole.Shaman).ToArray())
            sim.ChangeFollowerTribe(recruit,Tribe.Blue);
        var party=sim.Braves.Prepend(sim.Shaman).Where(p=>p.IsAlive).ToArray();
        int[] bases={58,70,59,58,66,55};
        foreach (var person in party)
            if (!sim.Orders.OrderMove(person,54,(int)person.Z)) throw new InvalidOperationException("Party move refused.");
        var prior=new int[party.Length];
        int rolls=0;
        for (int t=1;t<=78;t++)
        {
            sim.Tick();
            for (int i=0;i<party.Length;i++)
            {
                int pace=party[i].RunningPace;
                if (pace<bases[i] || pace>=bases[i]+bases[i]/4)
                    throw new InvalidOperationException($"Invalid running pace {pace} for {party[i].Role} at {t}.");
                if (t==1 || pace==prior[i]) continue;
                if (t!=25 && t!=50 && t!=75) throw new InvalidOperationException($"Running pace changed on stride {t}.");
                rolls++;
            }
            for (int i=0;i<party.Length;i++) prior[i]=party[i].RunningPace;
        }
        if (rolls<12) throw new InvalidOperationException("Party did not renew individual paces.");
    }

    // Match clock_and_stride.lua. Allow 20 ticks to turn and settle,
    // then measure actual displacement rather than a velocity field.
    internal static void CheckFlatPace()
    {
        var field=new Program.Field(128){CellNavigation=true};
        for(int z=0;z<128;z++)
        for(int x=0;x<128;x++)field.SetHeight(x,z,384);
        const int samples=128;
        int turns=10*IslandSimulation.TicksPerSecond;
        if(turns!=120 || ShoreLobby.Rate(1)!=.75f || ShoreLobby.Rate(0)!=.5f || ShoreLobby.Rate(2)!=1.5f)
            throw new InvalidOperationException("Unexpected skirmish clock.");
        foreach(var role in new[]{UnitRole.Brave,UnitRole.Shaman,UnitRole.Warrior,
                                  UnitRole.Firewarrior,UnitRole.Preacher,UnitRole.Spy})
        {
            var distances=new float[samples];
            for(int i=0;i<samples;i++)
            {
                var person=new SimUnit(role,53,62,128){HasDestination=true,GoalX=99,GoalZ=62};
                person.Plan(field,0);
                var random=new Random(4752+i);
                float x=0;
                for(int t=1;t<=20+turns;t++)
                {
                    person.Advance(field,role,t,false,random);
                    if(t==20)x=person.X;
                }
                if(!person.HasDestination || Math.Abs(person.Z-62)>.15f)
                    throw new InvalidOperationException($"Invalid lane for {role}.");
                distances[i]=person.X-x;
            }
            float mean=distances.Average();
            // An individual gets new paces along the lane. Check the mean over
            // many rolls, not a particular seed's luck in a ten-second window.
            float expected=role switch
            {
                UnitRole.Brave=>19.30f,UnitRole.Warrior=>16.15f,UnitRole.Firewarrior=>15.05f,
                UnitRole.Spy=>18.20f,_=>15.95f
            };
            if(Math.Abs(mean-expected)>.4f)
                throw new InvalidOperationException($"Unexpected ten-second pace for {role} ({mean:F3}).");
            Console.WriteLine($"{role} mean {mean:F3} cells in 120 turns, range {distances.Min():F3} to {distances.Max():F3} in {samples} trials.");
        }
    }

    // Read the owner's local Script4 capture. Neither levels nor recorded game assets
    // are embedded in the simulation checks.
    internal static void Compare(string terrainLog,string[] movementLogs,bool compareRoutes)
    {
        var field=new Program.Field(128){CellNavigation=true};
        var masks=new int[256,256];
        var heights=new int[256,256];
        int vertices=0,maskCount=0,heightCount=0;
        foreach (string line in File.ReadLines(terrainLog))
        {
            int tag=line.IndexOf("WALK_",StringComparison.Ordinal);
            if (tag<0) continue;
            string[] row=line[tag..].Split(',');
            if (row[0]!="WALK_CELL" && row[0]!="WALK_MASK" && row[0]!="WALK_SUB") continue;
            int z=int.Parse(row[1]),x=int.Parse(row[2]);
            foreach (string sample in row.Skip(3))
            {
                int value=int.Parse(sample.Split('/')[0]);
                switch (row[0])
                {
                    case "WALK_CELL": field.SetHeight(x,z,value);vertices++;break;
                    case "WALK_MASK": masks[x,z]=value;maskCount++;break;
                    case "WALK_SUB": heights[x,z]=value;heightCount++;break;
                }
                x++;
            }
        }
        if (vertices!=128*128 || maskCount!=256*256 || heightCount!=maskCount)
            throw new InvalidDataException("Incomplete WALK_CELL, WALK_MASK or WALK_SUB rows in "+terrainLog);
        for (int z=0;z<256;z++)
        for (int x=0;x<256;x++)
        {
            int mask=TerrainSurface.WalkDirectionMask(field,x,z);
            float fx=(x+.5f)*.5f-.5f,fz=(z+.5f)*.5f-.5f;
            int height=TerrainSurface.SpellAltitude(field,fx,fz);
            if (mask!=masks[x,z] || height!=heights[x,z])
                throw new InvalidOperationException($"Half-cell {x},{z} gave mask {mask} and height {height}; expected {masks[x,z]},{heights[x,z]}.");
        }
        Console.WriteLine("Matched all 65,536 half-cell altitudes and 524,288 original direction tests.");
        foreach (string path in movementLogs)
            if (compareRoutes) CompareRoutes(field,path);
            else CompareSteps(field,path);
    }

    // Compare the first uninterrupted walking leg of each accepted native order.
    // Weight orders equally so a single person spending a long time on a cliff
    // cannot dominate a group of shorter routes.
    private static void CompareRoutes(Program.Field field,string path)
    {
        List<int> route=null;
        int accepted=0,unrouted=0,compared=0,steps=0;
        double squaredError=0,sumRms=0;
        void FinishLeg()
        {
            if (steps>0)
            {
                sumRms+=Math.Sqrt(squaredError/steps);
                compared++;
            }
            steps=0;
            squaredError=0;
            route=null;
        }

        const string tag="NAV4752 ";
        foreach (string line in File.ReadLines(path))
        {
            int offset=line.IndexOf(tag,StringComparison.Ordinal);
            if (offset<0) continue;
            string payload=line[(offset+tag.Length)..];
            if (payload.StartsWith("ORDER,",StringComparison.Ordinal))
            {
                FinishLeg();
                string[] order=payload.Split(',');
                if (order[9]!="1") continue;
                accepted++;
                route=GridRoutes.Find(field,int.Parse(order[4]),int.Parse(order[5]),int.Parse(order[6]),int.Parse(order[7]));
                if (route==null) unrouted++;
            }
            else if (route!=null && route.Count>=2 && payload.StartsWith("STEP,",StringComparison.Ordinal))
            {
                string[] step=payload.Split(',');
                if (step[6]!="10")
                {
                    if (steps>0) FinishLeg();
                    continue;
                }
                float x=int.Parse(step[4])/512f-.5f,z=int.Parse(step[5])/512f-.5f;
                squaredError+=SquaredRouteDistance(route,field.Size,x,z);
                steps++;
            }
        }
        FinishLeg();
        if (compared==0) throw new InvalidDataException("No routed walking legs in "+path);
        Console.WriteLine($"{path}: mean route RMS {sumRms/compared:F3} cells over {compared}/{accepted} accepted orders, {unrouted} unreachable.");
    }

    private static double SquaredRouteDistance(List<int> route,int size,float x,float z)
    {
        double best=double.PositiveInfinity;
        for (int i=1;i<route.Count;i++)
        {
            int a=route[i-1],b=route[i];
            double dx=GridRoutes.Delta(a%size,b%size,size),dz=GridRoutes.Delta(a/size,b/size,size);
            double px=GridRoutes.Delta(a%size,x,size),pz=GridRoutes.Delta(a/size,z,size);
            double fraction=Math.Clamp((px*dx+pz*dz)/(dx*dx+dz*dz),0,1);
            double ex=px-fraction*dx,ez=pz-fraction*dz;
            best=Math.Min(best,ex*ex+ez*ez);
        }
        return best;
    }

    private static void CompareSteps(Program.Field field,string path)
    {
        int[] previous=null;
        string previousTrial=null;
        int measured=0,exact=0;
        double error=0;
        const string tag="NAV4752 STEP,";
        foreach (string line in File.ReadLines(path))
        {
            int start=line.IndexOf(tag,StringComparison.Ordinal);
            if (start<0) continue;
            string[] columns=line[(start+tag.Length)..].Split(',');
            string trial=columns[0]+"/"+columns[1];
            int[] row=columns.Skip(2).Select(int.Parse).ToArray();
            if (previousTrial==trial && previous[3]==10 && row[3]==10 && row[6]>=40)
            {
                int dx=Delta(row[9],row[1]),dz=Delta(row[10],row[2]);
                // Ignore arrivals and discontinuities such as teleporting a captured actor.
                if ((long)dx*dx+(long)dz*dz>=110*110 && Math.Abs(Delta(row[1],previous[1])-row[7])<=1 &&
                    Math.Abs(Delta(row[2],previous[2])-row[8])<=1)
                {
                    int heading=row[5]&2047;
                    int stride=TerrainSurface.WalkingStride(field,previous[1]/512f-.5f,previous[2]/512f-.5f,heading,row[6]);
                    var motion=LandBridgeFlight.OffsetAtAngle(heading,stride);
                    int ex=motion.x-row[7],ez=motion.z-row[8];
                    measured++;
                    if (ex==0 && ez==0) exact++;
                    error+=Math.Sqrt(ex*ex+ez*ez);
                }
            }
            previous=row;
            previousTrial=trial;
        }
        if (measured==0) throw new InvalidDataException("No walking turns in "+path);
        Console.WriteLine($"{Path.GetFileName(path)}: {exact}/{measured} two-axis velocities exact; mean error {error/measured:F2} raw units.");
    }

    private static int Delta(int to,int from) => ((to-from+32768)&65535)-32768;
}
