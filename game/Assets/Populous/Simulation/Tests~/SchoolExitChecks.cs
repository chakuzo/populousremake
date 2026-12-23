using System;
using PopulousRemake;

internal static class SchoolExitChecks
{
    private static void Check(bool result,string message)
    {
        if (!result) throw new InvalidOperationException("School doorway: "+message);
    }

    internal static void Run()
    {
        for (int model=5;model<=8;model++)
        for (int orientation=0;orientation<4;orientation++)
        {
            WalkOut(model,orientation);
            WaitingRoom(model,orientation);
        }
        Console.WriteLine("Graduates passed all sixteen school doorways and turns, including a redirected order, rally, stop and map seams.");
    }

    private static void WaitingRoom(int model,int orientation)
    {
        const int size=48,count=15;
        var field=new Program.Field(size);
        for (int z=0;z<size;z++)
        for (int x=0;x<size;x++) field.SetHeight(x,z,128);
        var start=new (float x,float z)[count];
        for (int i=0;i<count;i++) start[i]=(6+i%5,7+i/5);
        var sim=IslandSimulation.CreateFourTribeMatch(field,19,12,start,
            new[]{(Tribe.Dakini,UnitRole.Shaman,25,25)},31);
        var site=sim.PlaceSettlementPlan(Tribe.Blue,model,0,0,orientation);
        var hut=site.Construction;
        hut.Stage=4;
        hut.Wood=800;
        field.Buildings.SetOccupied(0,0,hut.ApproachX,hut.ApproachZ,true,model,orientation);
        sim.Tick();
        // Block the preferred lane on one shore. The line should bend.
        if (orientation==0) field.SetHeight(size-1,size-4,0);
        for (int i=0;i<count;i++) Check(sim.OrderTrain(sim.Braves[i],site),"group training");
        for (int i=0;i<240;i++)
        {
            hut.TrainingMana=0;
            sim.Tick();
        }
        Check(hut.Trainee==sim.Braves[0] && hut.QueuedCount==count-1,"patient first pupil");
        float Apart(SimUnit a,SimUnit b)
        {
            float dx=GridRoutes.Delta(a.X,b.X,size),dz=GridRoutes.Delta(a.Z,b.Z,size);
            return (float)Math.Sqrt(dx*dx+dz*dz);
        }
        for (int i=1;i<count;i++)
        {
            var p=sim.Braves[i];
            Check(!p.IsMoving && p.WorkAction==HutWorkAction.Queue &&
                GridRoutes.WalkHeight(field,GridRoutes.Nearest(p.X,size),GridRoutes.Nearest(p.Z,size))>0,
                $"unstable queue {model}/{orientation} rank {i} at {p.X},{p.Z}");
            for (int j=1;j<i;j++) Check(Apart(p,sim.Braves[j])>.37f,"stacked waiting pupils");
            if (i>1) Check(Apart(p,sim.Braves[i-1])<.47f,"space between pupils");
            float dx=GridRoutes.Delta(hut.X,p.X,size),dz=GridRoutes.Delta(hut.Z,p.Z,size);
            var (fx,fz)=TrainingHut.Facing(orientation,true);
            float side=dx*(-fz)+dz*fx,front=dx*fx+dz*fz;
            float Radius(float x,float z)=>(float)Math.Sqrt(x*x+z*z);
            // Check against physical wall and fence dimensions rather than
            // the outer square of the navigation grid.
            float gap=model switch {
                5 when side<0 && Math.Abs(front-.475f)<.60f => -side-2.15f,
                5 => Radius(side,front-.415f)-1.568f,
                6 => Radius(dx-.5f,dz-.5f)-.795f,
                7 => Radius(side,front)-1.207f,
                _ => Math.Max(Math.Abs(side-.375f)-1.702f,Math.Abs(front-.5f)-1.56f)
            };
            Check(gap>.12f && gap<(model==5?.97f:.5f),
                $"queue left the walls {model}/{orientation} #{i} gap {gap} at {side},{front}");
        }
        Check(sim.OrderStop(sim.Braves[5]),"cancel middle pupil");
        for (int i=0;i<count;i++)
        {
            if (i==5) continue;
            bool passedDoor=false;
            for (int wait=0;wait<120 && hut.Trainee==null;wait++)
            {
                sim.Tick();
                var p=sim.Braves[i];
                if(Math.Abs(GridRoutes.Delta(p.X,hut.SchoolOuterX,size))<.01f &&
                    Math.Abs(GridRoutes.Delta(p.Z,hut.SchoolOuterZ,size))<.01f)passedDoor=true;
                Check(hut.Trainee==null || hut.LeavingPupil==null,"two pupils crossing in doorway");
            }
            if(i==1)Check(passedDoor,$"first in line skipped the actual entrance {model}/{orientation}");
            Check(hut.Trainee==sim.Braves[i],$"lost order {model}/{orientation} rank {i}");
            hut.TrainingMana=site.TrainingCost;
            sim.Tick();
            Check(sim.Braves[i].Role==site.TrainingRole,"missing graduate");
        }
        Check(hut.QueuedCount==0 && sim.Braves[5].Role==UnitRole.Brave,"tail did not drain");
        // Very large groups can wrap past the entrance. No one can take
        // another person's place or obstruct the graduate's way out.
        var line=hut.WaitingLine;
        var places=new (float x,float z)[36];
        for(int i=0;i<places.Length;i++)
        {
            Check(line.Place(field,hut,i+1,out float x,out float z,out _,out _,out int a,out int b) &&
                !field.Buildings.Contains(a,b) && GridRoutes.WalkHeight(field,a,b)>0,"dry waiting lane");
            places[i]=(x,z);
            for(int j=0;j<i;j++)
            {
                float dx=GridRoutes.Delta(places[j].x,x,size),dz=GridRoutes.Delta(places[j].z,z,size);
                Check(dx*dx+dz*dz>.36f*.36f,$"overlapping ranks {i+1}/{j+1} around {model}/{orientation}");
            }
            float ex=GridRoutes.Delta(hut.SchoolOuterX,x,size),ez=GridRoutes.Delta(hut.SchoolOuterZ,z,size);
            Check(ex*ex+ez*ez>.33f*.33f,$"blocked exit {model}/{orientation} at {i+1}");
        }
        for (int i=0;i<120;i++) sim.Tick();
        for (int i=0;i<count;i++)
        for (int j=0;j<i;j++)
            if (i!=5 && j!=5) Check(Apart(sim.Braves[i],sim.Braves[j])>.21f,
                $"graduates stacked {model}/{orientation} at {i},{j}");
    }

    private static void WalkOut(int model,int orientation)
    {
        const int size=48;
        var field=new Program.Field(size);
        for (int z=0;z<size;z++)
        for (int x=0;x<size;x++) field.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(field,8,8,new[]{(5f,5f)},
            new[]{(Tribe.Dakini,UnitRole.Shaman,25,25)},4752);
        var site=sim.PlaceSettlementPlan(Tribe.Blue,model,0,0,orientation);
        Check(site!=null,"seam plan");
        var hut=site.Construction;
        hut.Stage=4;
        hut.Wood=800;
        field.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,model,orientation);
        sim.Tick();
        var pupil=sim.Braves[0];
        pupil.X=hut.ApproachX;
        pupil.Z=hut.ApproachZ;
        Check(sim.Orders.OrderEnterDwelling(pupil,site),"pupil order");
        for (int i=0;i<100 && hut.Trainee==null;i++) sim.Tick();
        Check(hut.Trainee==pupil && Math.Abs(GridRoutes.Delta(pupil.X,hut.ExitX,size))<.011f &&
            Math.Abs(GridRoutes.Delta(pupil.Z,hut.ExitZ,size))<.011f,
            $"inside transfer {model}/{orientation}, actor {pupil.X},{pupil.Z}, target {hut.ExitX},{hut.ExitZ}, action {pupil.WorkAction}");
        bool redirect=model==7 && orientation==0, rally=model==8 && orientation==1, stop=model==6 && orientation==1;
        if (rally) hut.RallyPoint=(44,7);
        hut.TrainingMana=site.TrainingCost;
        sim.Tick();
        var graduate=sim.Braves[0];
        int born=sim.TickNumber;
        Check(graduate!=pupil && !graduate.IsMoving && graduate.DepartingSchool==hut &&
            graduate.X==hut.ExitX && graduate.Z==hut.ExitZ,"idle birth at original centre");
        int firstStep=model==6 && (orientation==0 || orientation==3) ? 4 : 5;
        for (int age=1;age<=firstStep;age++)
        {
            sim.Tick();
            Check(graduate.IsMoving && graduate.PreviewStepCount==0,"walking draw while turning");
            if (age<=3)
            {
                double heading=orientation*Math.PI/2+age*Math.PI/4;
                Check(Math.Abs(graduate.FacingX-Math.Sin(heading))<.001 &&
                      Math.Abs(graduate.FacingZ-Math.Cos(heading))<.001,"quarter-turn facing");
            }
            if (redirect && age==1) Check(sim.OrderMove(graduate,6,42),"redirect during departure");
            bool moved=graduate.X!=hut.ExitX || graduate.Z!=hut.ExitZ;
            Check(moved==(age==firstStep),"first movement at wrong age for "+model+"/"+orientation);
        }
        if (stop)
        {
            Check(sim.OrderStop(graduate) && graduate.DepartingSchool==null && !graduate.IsMoving,"stop during departure");
            float heldX=graduate.X,heldZ=graduate.Z;
            sim.Tick();
            Check(graduate.X==heldX && graduate.Z==heldZ,"resumed a stopped departure");
            return;
        }
        while (graduate.DepartingSchool!=null && sim.TickNumber-born<45) sim.Tick();
        Check(graduate.X==hut.SchoolOuterX && graduate.Z==hut.SchoolOuterZ && graduate.DepartingSchool==null,"missed outer threshold");
        var forward=TrainingHut.Facing(orientation,true);
        int endX=redirect ? 6 : rally ? 44 : GridRoutes.Nearest(hut.SchoolOuterX-forward.z,size);
        int endZ=redirect ? 42 : rally ? 7 : GridRoutes.Nearest(hut.SchoolOuterZ+forward.x,size);
        for(int i=0;i<220 && graduate.HasDestination;i++) sim.Tick();
        Check(!graduate.HasDestination && graduate.X==endX && graduate.Z==endZ,"did not resume outside order for "+model+"/"+orientation);
    }
}
