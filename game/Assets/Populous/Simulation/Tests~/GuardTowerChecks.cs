using System;
using System.Linq;
using PopulousRemake;

internal static class GuardTowerChecks
{
    private static void Check(bool value,string description)
    {
        if (!value) throw new InvalidOperationException("Guard tower: "+description);
    }

    private static void CheckRoofVolleys()
    {
        foreach (var (tribe,model,range,ridge,visitor,plan) in new[]{
            (Tribe.Blue,1,4,0,false,false),(Tribe.Matak,8,6,0,false,false),
            (Tribe.Chumara,4,4,128,false,false),(Tribe.Blue,4,4,256,false,false),
            (Tribe.Matak,4,7,0,false,false),(Tribe.Chumara,8,4,0,true,false),
            (Tribe.Blue,4,4,0,false,true),(Tribe.Dakini,4,4,0,false,false)})
        {
            var field=new Program.Field(48);
            for(int j=0;j<48;j++)for(int i=0;i<48;i++)field.SetHeight(i,j,128);
            var sim=IslandSimulation.CreateFourTribeMatch(field,6,6,new[]{(6f,7f)},
                new[]{(Tribe.Dakini,UnitRole.Firewarrior,20,18),(Tribe.Dakini,UnitRole.Shaman,38,38)},4752);
            DwellingSite Ready(Tribe owner,int type,int x)
            {
                var roof=sim.PlaceSettlementPlan(owner,type,x,20);
                roof.Construction.Wood=roof.Construction.RequiredWood;
                roof.Construction.Stage=4;
                field.Buildings.SetOccupied(x,20,roof.Construction.ApproachX,roof.Construction.ApproachZ,true,type);
                sim.Tick();
                return roof;
            }
            var tower=Ready(Tribe.Dakini,4,20);
            var gunner=sim.Enemies[0];
            Check(sim.OrderEnterDwelling(gunner,tower),"enter while the hostile roof is outside sight");
            for(int i=0;i<160 && !gunner.InGuardTower;i++)sim.Tick();
            Check(gunner.InGuardTower,"no lookout for roof checks");
            if(ridge>0)for(int j=0;j<48;j++)field.SetHeight(22,j,128+ridge);
            var target=plan ? sim.PlaceSettlementPlan(tribe,model,20+range,20) : Ready(tribe,model,20+range);
            var person=visitor ? sim.AddSettlementBrave(tribe,14,20) : null;
            var launches=new System.Collections.Generic.List<int>();
            bool wrong=false;
            int damage=0;
            sim.FirewarriorFired+=p=>
            {
                if(p!=gunner)return;
                var shot=sim.FirewarriorShots.Last();
                launches.Add(sim.TickNumber);
                wrong|=person==null ? shot.Wall!=target.Walls : shot.Target!=person;
            };
            sim.FirewarriorWallHit+=shot=>{if(shot.Shooter==gunner && damage==0)damage=shot.Wall.Damage;};
            for(int i=0;i<110;i++)
            {
                if(person!=null){person.SetLife(2000);person.X=14;person.Z=20;}
                sim.Tick();
            }
            bool open=range<=6 && ridge<256 && !plan && tribe!=Tribe.Dakini;
            Check(gunner.InGuardTower && !wrong && (open ? launches.Count>=2 && launches.Zip(launches.Skip(1),(a,b)=>b-a).All(d=>d==40) : launches.Count==0),
                $"sentry roof model {model}, tribe {tribe}, range {range}, ridge {ridge}, visitor {visitor}, plan {plan}: {string.Join(',',launches)}");
            Check(damage==(open && !visitor ? 400 : 0),"roof strength or visible visitor priority");
        }
    }

    private static void CheckVolleyChoices()
    {
        foreach(var (tower,roof,manual,marked,expected) in new[]{
            (true,true,false,"","NFNN"),(true,true,false,"N","FNNN"),(true,true,false,"F","NNNN"),
            (true,false,false,"","NFNN"),(false,false,false,"","NFNN"),(false,true,false,"","NFNN"),
            (false,false,true,"","NNNN"),(false,true,true,"","NNNN")})
        {
            var field=new Program.Field(48);
            for(int z=0;z<48;z++)for(int x=0;x<48;x++)field.SetHeight(x,z,128);
            var sim=IslandSimulation.CreateFourTribeMatch(field,5,5,new[]{(5f,6f)},new[]{
                (Tribe.Dakini,UnitRole.Firewarrior,20,20),(Tribe.Chumara,UnitRole.Spy,41,40),
                (Tribe.Matak,UnitRole.Spy,40,40),(Tribe.Dakini,UnitRole.Shaman,35,39)},4752);
            var gunner=sim.Enemies[0];var nearer=sim.Enemies[1];var farther=sim.Enemies[2];
            DwellingSite Ready(Tribe owner,int x)
            {
                var site=sim.PlaceSettlementPlan(owner,4,x,20);
                site.Construction.Wood=site.Construction.RequiredWood;site.Construction.Stage=4;
                field.Buildings.SetOccupied(x,20,site.Construction.ApproachX,site.Construction.ApproachZ,true,4);
                sim.Tick();return site;
            }
            if(tower)
            {
                var own=Ready(Tribe.Dakini,20);gunner.X=20;gunner.Z=18;
                Check(sim.OrderEnterDwelling(gunner,own),"two-target garrison order");
                for(int i=0;i<100 && !gunner.InGuardTower;i++)sim.Tick();
                Check(gunner.InGuardTower,"two-target lookout failed to enter");
            }
            gunner.NextFireTurn=sim.TickNumber+8;
            var near=roof ? Ready(Tribe.Chumara,23).Walls : null;
            var far=roof ? Ready(Tribe.Matak,16).Walls : null;
            if(roof){ near.HasSpecialAttacker=marked=="N";far.HasSpecialAttacker=marked=="F"; }
            else { nearer.X=23;nearer.Z=20;farther.X=16;farther.Z=20; }
            if(manual)Check(roof ? sim.Orders.OrderBuildingAttack(gunner,near) : sim.OrderTribalAttack(gunner,nearer),
                "two-target explicit order");
            else sim.StartInfernoOpponents(Array.Empty<InfernoOpening>());
            string sequence="";
            int last=-1;
            sim.FirewarriorFired+=p=>
            {
                if(p!=gunner)return;
                var q=sim.FirewarriorShots.Last();
                sequence+=roof ? q.Wall==near ? "N" : q.Wall==far ? "F" : "?" :
                    q.Target==nearer ? "N" : q.Target==farther ? "F" : "?";
                int t=sim.TickNumber;
                Check(last<0 || t-last==(tower?40:manual?28:32),"multi-target cadence "+sequence+" "+(t-last));
                last=t;
            };
            for(int i=0;i<150 && sequence.Length<4;i++)
            {
                if(!roof){nearer.X=23;nearer.Z=20;nearer.SetLife(3000);farther.X=16;farther.Z=20;farther.SetLife(3000);}
                sim.Tick();
            }
            Check(sequence==expected,$"two-target sequence {sequence}, expected {expected}, tower {tower}, roof {roof}, manual {manual}, marked {marked}");
            if(manual && !roof)Check(!nearer.HasSpecialAttacker,"a direct person order marked its victim for other attackers");
        }
    }

    internal static void Run()
    {
        CoastalVolleyChecks.Run();
        CheckRoofVolleys();
        CheckVolleyChoices();
        CheckSermons();
        CheckTowerPreaching();
        CheckTowerVolleys();
        var world=new Program.Field(64) {CellNavigation=true};
        for (int z=0;z<64;z++) for (int x=0;x<64;x++) world.SetHeight(x,z,256);
        var sim=IslandSimulation.CreateFourTribeMatch(world,12,16,new[]{(12f,16f),(13f,16f),(11f,15f)},
            new[]{(Tribe.Dakini,UnitRole.Firewarrior,40,40),(Tribe.Matak,UnitRole.Brave,48,48)},4752);
        sim.StartDwellings(new[]{(13,18,500)});
        var tower=sim.PlaceSettlementPlan(Tribe.Blue,4,12,13);
        Check(tower.Construction.ExitX==12 && tower.Construction.ExitZ==12.25f &&
            tower.Construction.ApproachX==12 && tower.Construction.ApproachZ==12,"original northern tower entrance");
        foreach (var brave in sim.Braves) Check(sim.OrderBuild(brave,tower),"Brave cannot build a tower");
        void Until(Func<bool> condition,int turns,string step)
        {
            int end=sim.TickNumber+turns;
            while (!condition() && sim.TickNumber<end) sim.Tick();
            Check(condition(),step+" at turn "+sim.TickNumber);
        }
        Until(()=>tower.Complete,3000,"tower incomplete");
        Check(tower.Wood==500 && tower.Beds==1,"tower timber or capacity");
        Check(sim.OrderEnterDwelling(sim.Shaman,tower) && !sim.OrderEnterDwelling(sim.Brave,tower),"reservation");
        Until(()=>tower.Garrison==sim.Shaman,200,"Shaman did not enter the tower");
        Check(sim.LightningRange==16 && sim.LandBridgeRange==6826/512f,"native raised range on height 256");
        BlastShot towerBlast=null;
        sim.BlastStarted+=shot=>towerBlast=shot;
        Check(sim.CastBlast(tower.X+7,tower.Z) && towerBlast?.SourceAltitude==832,"Blast at tower-only range from floor 256 and deck 480");
        for(int i=0;i<30;i++)sim.Tick();
        Check(tower.Garrison==sim.Shaman,"casting displaced the garrison");
        var calls=new System.Collections.Generic.List<int>();
        sim.GuardTowerAlarm+=source=>{Check(source==tower,"wrong ringing tower");calls.Add(sim.TickNumber);};
        var visitor=sim.Enemies[1];
        while((sim.TickNumber&31)!=1) sim.Tick();
        visitor.X=tower.X+5; visitor.Z=tower.Z+4;
        for(int i=0;i<32;i++) sim.Tick();
        Check(calls.Count==0,"outside the Shaman's radius at altitude 256");
        visitor.Z=tower.Z+3;
        visitor.IsInvisible=true;
        for(int i=0;i<32;i++) sim.Tick();
        Check(calls.Count==0,"a concealed arrival sounded a fresh alarm");
        visitor.IsInvisible=false;
        Until(()=>calls.Count>0,32,"visible intruder did not ring the tower");
        visitor.X=visitor.Z=48;
        Check(sim.RingingTower==tower,"lost the active camera target");
        for(int i=0;i<95;i++)sim.Tick();
        Check(calls.Count==3 && calls[0]%32==0 && calls[1]==calls[0]+32 && calls[2]==calls[0]+64,
            "a single sighting must ring three times");
        sim.Tick();
        Check(calls.Count==3 && sim.RingingTower==null,"an expired alarm kept the shortcut");
        Check(sim.OrderExitTower(sim.Shaman) && tower.Garrison==null && sim.LightningRange==12,"exit and ground range");

        var shooter=sim.ChangeFollowerTribe(sim.Enemies[0],Tribe.Blue);
        Check(sim.OrderEnterDwelling(shooter,tower),"Firewarrior order");
        Until(()=>tower.Garrison==shooter,900,"Firewarrior did not reach the tower");
        var foe=sim.Enemies[1];
        foe.X=tower.X+3;foe.Z=tower.Z;
        int firstShot=-1;
        sim.FirewarriorFired+=person=>{if(person==shooter && firstShot<0)firstShot=sim.TickNumber;};
        Until(()=>firstShot>=0,24,"no sentry volley at a visible target");
        var shot=sim.FirewarriorShots.First(b=>b.Shooter==shooter);
        Check(shot.Altitude==752 && shooter.InGuardTower,"volley origin or unexpected exit");
        int before=foe.Life;
        Until(()=>foe.Life<before,25,"sentry volley missed stationary target");
        Check(sim.OrderMove(shooter,19,17) && tower.Garrison==null,"right-click move must release the garrison");

        var post=sim.PlaceSettlementPlan(Tribe.Blue,17,23,19);
        Check(post!=null && post.Complete && post.Wood==0 && !world.Buildings.Contains(23,19),"post consumes timber or blocks a path");
        Check(sim.PlaceSettlementPlan(Tribe.Blue,17,23,19)==null,"duplicate post");
        Check(sim.OrderEnterDwelling(sim.Brave,post),"assigning a guard to the marker");
        Until(()=>Math.Abs(sim.Brave.X-post.X)<2 && Math.Abs(sim.Brave.Z-post.Z)<2,300,"guard did not reach marker");
        Check(!sim.Brave.IsInsideHut && sim.OrderMove(sim.Brave,20,16) && sim.Brave.GuardStation==null,"guard reassignment");
        Console.WriteLine("Guard towers passed one-person capacity, tower casting and retained occupancy, raised sentry volley, release and zero-wood Guard Post orders.");
    }

    private static (IslandSimulation sim,DwellingSite tower,SimUnit guard,SimUnit visitor)
        OccupiedTower(UnitRole role,UnitRole visitorRole,int height)
    {
        var world=new Program.Field(64) {CellNavigation=true};
        for (int z=0;z<64;z++) for(int x=0;x<64;x++) world.SetHeight(x,z,height);
        var sim=IslandSimulation.CreateFourTribeMatch(world,48,48,new[]{(48f,49f)},
            new[]{(Tribe.Dakini,role,18,16),(Tribe.Matak,visitorRole,40,40)},4752);
        sim.StartDwellings(Array.Empty<(int,int,int)>());
        var tower=sim.PlaceSettlementPlan(Tribe.Dakini,4,18,18);
        tower.Construction.Wood=tower.Construction.RequiredWood;
        tower.Construction.Stage=4;
        var guard=sim.Enemies[0];
        var visitor=sim.ChangeFollowerTribe(sim.Enemies[1],Tribe.Blue);
        Check(sim.OrderEnterDwelling(guard,tower),"enter the tower fixture");
        while (sim.TickNumber<90 && tower.Garrison!=guard) sim.Tick();
        Check(tower.Garrison==guard,"sentry never reached the deck");
        return (sim,tower,guard,visitor);
    }

    private static void CheckSermons()
    {
        foreach (var role in new[]{UnitRole.Brave,UnitRole.Warrior,UnitRole.Spy,UnitRole.Firewarrior,UnitRole.Preacher})
        {
            var (sim,tower,guard,preacher)=OccupiedTower(role,UnitRole.Preacher,256);
            preacher.X=19;preacher.Z=18;preacher.SetLife(1070);
            Check(sim.OrderPreach(preacher,19,18),"open a sermon next to the tower");
            int end=sim.TickNumber+36;
            while(sim.TickNumber<end && guard.ListeningTo!=preacher && !guard.InCombat) sim.Tick();
            if(role==UnitRole.Preacher)
                Check(guard.InGuardTower && !guard.InCombat && !preacher.InCombat &&
                    guard.ListeningTo==null && preacher.ListeningTo==null,"Preachers should neither fight nor convert each other");
            else Check(!guard.InGuardTower && guard.ListeningTo==preacher,$"{role} failed to hear the opposing Preacher");
        }
    }

    private static void CheckTowerPreaching()
    {
        foreach(var (height,dx,dz,heard) in new[]{(64,-2,2,true),(256,2,0,true),(1024,2,2,true),(256,3,0,true),(256,1,-3,true),(256,3,2,false),(256,0,-4,false)})
        {
            var (sim,tower,preacher,visitor)=OccupiedTower(UnitRole.Preacher,UnitRole.Brave,height);
            int entry=sim.TickNumber;
            int opening=-1,voices=0;
            sim.SermonSound+=(p,cue)=>{if(p==preacher) voices++;};
            while(sim.TickNumber<entry+32)
            {
                sim.Tick();
                if(opening<0 && preacher.PreachingDraw(sim.TickNumber)==160) opening=sim.TickNumber-entry;
            }
            Check(opening==3 && voices==0 && tower.Garrison==preacher,"unstaffed audience or late book opening on deck");
            visitor.X=tower.X+dx;visitor.Z=tower.Z+dz;
            for(int j=0;j<6 && visitor.ListeningTo==null;j++)
            {
                sim.OrderStop(visitor);
                visitor.X=tower.X+dx;visitor.Z=tower.Z+dz;
                sim.Tick();
            }
            Check((visitor.ListeningTo==preacher)==heard && preacher.InGuardTower,$"deck sermon at ({dx},{dz}), height {height}");
            if(!heard) continue;
            float sx=visitor.ListenerX-preacher.X,sz=visitor.ListenerZ-preacher.Z;
            float radius=(float)Math.Sqrt(sx*sx+sz*sz);
            Check(radius>=.99f && radius<=1.51f && sx*dx+sz*dz>0,"listener did not sit outside the tower on the visitor's bearing");
        }
    }

    private static void CheckTowerVolleys()
    {
        foreach(var (height,dx,dz,role,damage) in new[]{
            (255,7,0,UnitRole.Brave,0),(256,7,7,UnitRole.Brave,500),(256,-7,0,UnitRole.Warrior,118),
            (383,8,0,UnitRole.Spy,0),(384,8,0,UnitRole.Spy,500),(639,9,0,UnitRole.Brave,0),
            (640,9,0,UnitRole.Brave,500),(895,10,0,UnitRole.Brave,0),(896,10,0,UnitRole.Brave,500)})
        {
            var (sim,tower,guard,visitor)=OccupiedTower(UnitRole.Firewarrior,role,height);
            visitor.X=tower.X+dx;visitor.Z=tower.Z+dz;
            visitor.SetLife(1400);
            int fired=-1,loss=0;
            sim.FirewarriorFired+=p=>{if(p==guard) fired=sim.TickNumber;};
            sim.FirewarriorHit+=p=>{if(p==visitor) loss=1400-p.Life;};
            int end=sim.TickNumber+40;
            while(sim.TickNumber<end && loss==0)
            {
                sim.Tick();
                if (fired==sim.TickNumber) Check(sim.OrderExitTower(guard),"release a sentry with a volley in flight");
            }
            Check(loss==damage && (fired>=0)==(damage>0),$"tower volley at height {height}, offset ({dx},{dz}), lost {loss}");
        }
    }
}
