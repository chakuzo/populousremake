using System;
using PopulousRemake;

internal static class VehicleImpactChecks
{
    internal static void Run()
    {
        foreach (int model in new[]{1,3})
        foreach (int spell in new[]{2,3,4,11})
            Crewed(model,spell);
        foreach (int model in new[]{1,3})
        {
            HostileCrew(model,2);
            HostileCrew(model,5);
            foreach (int spell in new[]{6,7,19,20}) EnchantedCrew(model,spell);
            SermonFromShore(model);
        }
        foreach(int model in new[]{1,3})
        {
            Capture(model);
            if (model==1) EmbarkedVolley(model);
            else foreach (int height in new[]{128,384,768}) EmbarkedVolley(model,height);
            DirectedAttack(model,UnitRole.Firewarrior);
            DirectedAttack(model,UnitRole.Warrior);
        }
        PursueMovingPerson();
        BeachLanding();
        foreach (int model in new[]{1,2}) StrandOnRisingLand(model);
        InterruptedExit(false);
        InterruptedExit(true);
        Refloating();
        DiagonalCoast();
        Empty();
        Console.WriteLine("Vehicle spells passed friendly and hostile Blast, crewed Lightning, Swamp shelter, Insect Plague and Whirlwind ejection, and empty hull decay.");
    }

    private static Program.Field Coast()
    {
        var world=new Program.Field(48){CellNavigation=true};
        for (int z=0;z<48;z++)
        for (int x=0;x<48;x++) if (x<14 || x>=29) world.SetHeight(x,z,96);
        return world;
    }

    private static void Check(bool ok,string detail)
    {
        if (!ok) throw new InvalidOperationException("Vehicle impacts: "+detail);
    }

    private static void Crewed(int model,int spell)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Coast(),10,10,new[]{(12f,10f),(12f,11f)},
            new[]{(Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var boat=sim.LaunchVehicle(Tribe.Blue,model,model==1 ? 14 : 12,10);
        foreach (var p in sim.Braves) Check(sim.OrderBoard(p,boat),"boarding");
        for (int n=0;n<260 && boat.Passengers.Count<2;n++) sim.Tick();
        Check(boat.Passengers.Count==2,"crew at departure");
        while (sim.TickNumber<349) sim.Tick();
        int life=sim.Braves[0].Life;
        float x=boat.X,h=boat.AirHeight,peak=h,extent=0;
        sim.GrantHeadShot(spell);
        bool accepted=spell==2 ? sim.CastBlast(x,boat.Z) : spell==3 ? sim.CastLightning(x,boat.Z) :
            sim.CastHazard(spell,x,boat.Z);
        Check(accepted,$"spell {spell} at model {model} ({x},{boat.Z}), Shaman at ({sim.Shaman.X},{sim.Shaman.Z}), range {sim.BlastRange}, stock {sim.SpellShots(spell)}, blast check {sim.CheckBlastTarget(x,boat.Z)} and ended {sim.SkirmishEnded}");
        for (int n=0;n<95;n++)
        {
            sim.Tick();
            peak=Math.Max(peak,boat.AirHeight);
            extent=Math.Max(extent,Math.Abs(GridRoutes.Delta(x,boat.X,48)));
        }
        Console.WriteLine($"model {model} spell {spell}: initial height {h:F0}, peak {peak:F0}, travel {extent:F2}, crew {boat.Passengers.Count}.");
        if (spell==11) Check(boat.Passengers.Count==2 && sim.Braves[0].Life>=life,"Swamp leaves crew aboard");
        else if (spell==4) Check(boat.Passengers.Count==0 && peak>h+100,"Whirlwind separates riders and throws hull");
        else
        {
            Check(extent>(model==1 ? 5 : 1.25f) && peak>h+(model==1 ? 1200 : 120),"visible hull flight");
            if (spell==2)
            {
                Check(boat.Passengers.Count==2 && sim.Braves[0].Life>=life && boat.Life==5000,"friendly Blast carries both riders safely");
                Check(sim.OrderBoatMove(boat,20,11),"accepts voyage again");
            }
            else Check(boat.Passengers.Count==0 && !sim.Braves[0].IsAlive && !sim.Braves[1].IsAlive,"Lightning struck occupied cell");
        }
    }

    private static void HostileCrew(int model,int spell)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Coast(),10,10,new[]{(7f,8f)},
            new[]{(Tribe.Matak,UnitRole.Brave,12,10),(Tribe.Matak,UnitRole.Brave,12,11),
                  (Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var boat=sim.LaunchVehicle(Tribe.Matak,model,model==1 ? 14 : 12,10);
        var first=sim.Enemies[0];
        var second=sim.Enemies[1];
        Check(sim.OrderBoard(first,boat) && sim.OrderBoard(second,boat),"hostile boarding");
        for (int n=0;n<200 && boat.Passengers.Count<2;n++) sim.Tick();
        Check(boat.Passengers.Count==2,"hostile crew ready");
        int initial=first.Life,lowest=initial;
        bool carried=false,ejected=false;
        sim.GrantHeadShot(spell);
        Check(spell==2 ? sim.CastBlast(boat.X,boat.Z) : sim.CastSwarm(boat.X,boat.Z),"hostile aim");
        for(int n=0;n<90;n++)
        {
            sim.Tick();
            lowest=Math.Min(lowest,first.Life);
            carried|=boat.IsThrown && first.Boat==boat && second.Boat==boat &&
                Math.Abs(GridRoutes.Delta(first.X,boat.X,48))<1 && Math.Abs(GridRoutes.Delta(second.Z,boat.Z,48))<1;
            ejected|=first.Boat==null && first.IsAirborne;
        }
        if (spell==2) Check(carried && boat.Passengers.Count==2 && lowest<initial,"Blast injures the hostile crew and carries it with the hull");
        else Check(ejected && boat.Passengers.Count==0 && lowest<initial,"insects force the hostile crew out");
    }

    private static void EnchantedCrew(int model,int spell)
    {
        bool hostile=spell==7;
        var sim=IslandSimulation.CreateFourTribeMatch(Coast(),6,8,new[]{(11f,10f),(11f,11f)},
            new[]{(Tribe.Matak,UnitRole.Brave,hostile?12:35,10),(Tribe.Matak,UnitRole.Brave,hostile?12:35,11),
                  (Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var boat=sim.LaunchVehicle(hostile?Tribe.Matak:Tribe.Blue,model,model==1?14:12,10);
        var first=hostile ? sim.Enemies[0] : sim.Braves[0];
        var second=hostile ? sim.Enemies[1] : sim.Braves[1];
        Check(sim.OrderBoard(first,boat) && sim.OrderBoard(second,boat),"enchantment crew boarding");
        for(int i=0;i<180 && boat.Passengers.Count<2;i++) sim.Tick();
        Check(boat.Passengers.Count==2,"enchantment subjects aboard");
        sim.Shaman.X=11; sim.Shaman.Z=10;
        sim.GrantHeadShot(spell);
        Check(spell switch
        {
            7 => sim.CastHypnotism(boat.X,boat.Z), 20 => sim.CastExceptional(20,boat.X,boat.Z),
            _ => sim.CastEnchantment(spell,boat.X,boat.Z)
        },"aimed at occupied vessel");
        for(int i=0;i<24;i++) sim.Tick();
        if (hostile)
        {
            int count=0;
            foreach (var p in sim.Braves) if (sim.IsHypnotised(p) && p.Boat==null) count++;
            Check(boat.Tribe==Tribe.Matak && boat.Passengers.Count==0 && count==2,"hypnosis takes riders out and leaves hull ownership intact");
        }
        else
        {
            bool HasEffect(SimUnit p) => spell==6 ? p.IsInvisible : spell==19 ? p.IsShielded : p.IsBloodlusted;
            Check(first.Boat==boat && second.Boat==boat && HasEffect(first) && HasEffect(second),
                "friendly enchantment retained both riders and affected them aboard");
        }
    }

    private static void SermonFromShore(int model)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Coast(),4,4,new[]{(6f,28f)},
            new[]{(Tribe.Dakini,UnitRole.Preacher,12,10),(Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var priest=sim.Enemies[0];
        var listener=sim.Brave;
        var vessel=sim.LaunchVehicle(Tribe.Dakini,model,model==1 ? 14 : 12,10);
        Check(sim.OrderBoard(priest,vessel),"Preacher boarded");
        for (int i=0;i<120 && priest.Boat==null;i++) sim.Tick();
        Check(priest.Boat==vessel,"Preacher reached craft");
        listener.X=13; listener.Z=10;
        for (int i=0;i<120;i++)
        {
            sim.Tick();
            Check(priest.SermonStart<0 && listener.ListeningTo==null,"seated Preacher started a sermon");
        }
        Check(sim.OrderPreach(priest,11,10),"ordered Preacher to land for a sermon");
        for (int i=0;i<300 && priest.SermonStart<0;i++) sim.Tick();
        Check(priest.Boat==null && priest.SermonStart>=0,$"Preacher opened the book after landing: model {model}, position {priest.X},{priest.Z}, sermon {priest.SermonStart}/{priest.HasPreachOrder}, aboard {priest.Boat!=null}, alive {priest.IsAlive}, moving {priest.HasDestination}, drowning {priest.IsDrowning}, combat {priest.InCombat}, listener {listener.ListeningTo==priest}, ended {sim.SkirmishEnded}");

        sim=IslandSimulation.CreateFourTribeMatch(Coast(),4,4,new[]{(12f,10f)},
            new[]{(Tribe.Dakini,UnitRole.Preacher,6,28),(Tribe.Matak,UnitRole.Brave,35,28)},4752);
        listener=sim.Brave;
        priest=sim.Enemies[0];
        vessel=sim.LaunchVehicle(Tribe.Blue,model,model==1 ? 14 : 12,10);
        Check(sim.OrderBoard(listener,vessel),"listener boarded");
        for (int i=0;i<120 && listener.Boat==null;i++) sim.Tick();
        priest.X=13; priest.Z=10;
        Check(listener.Boat==vessel && sim.OrderPreach(priest,13,10),"shore preacher addressed occupied craft");
        for (int i=0;i<240;i++)
        {
            sim.Tick();
            Check(listener.IsAlive && listener.Boat==vessel && listener.ListeningTo==null,"seated follower attended a ground sermon");
        }
        Check(sim.Orders.OrderReleaseCrew(vessel,false),"listener jumped ashore");
        for (int i=0;i<150 && listener.ListeningTo==null;i++) sim.Tick();
        Check(listener.ListeningTo==priest,"released follower can attend on shore");
    }

    private static void Capture(int model)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Coast(),8,4,new[]{(12f,10f)},
            new[]{(Tribe.Matak,UnitRole.Brave,12,11),(Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var boat=sim.LaunchVehicle(Tribe.Matak,model,model==1 ? 14 : 12,10);
        Check(sim.Orders.OrderBoard(sim.Braves[0],boat),"order board on an empty foreign hull");
        Check(boat.Tribe==Tribe.Matak,"ownership before arrival");
        for(int i=0;i<80 && boat.Passengers.Count==0;i++) sim.Tick();
        Check(boat.Tribe==Tribe.Blue && boat.Passengers.Contains(sim.Braves[0]),"first rider captures boat");
        Check(!sim.OrderBoard(sim.Enemies[0],boat),"enemy cannot embark while occupied");
        Check(sim.Orders.OrderBoatMove(boat,20,10),"claimed craft can sail");
    }

    private static void EmbarkedVolley(int model,int height=0)
    {
        var world=Coast();
        if (model==3)
            for(int z=0;z<world.Size;z++) for(int x=0;x<world.Size;x++) world.SetHeight(x,z,height);
        var sim=IslandSimulation.CreateFourTribeMatch(world,36,36,new[]{(36f,35f)},
            new[]{(Tribe.Dakini,UnitRole.Firewarrior,12,10),(Tribe.Matak,UnitRole.Brave,34,36)},4752);
        var shooter=sim.Enemies[0]; var enemy=sim.Enemies[1];
        int port=model==1 ? 14 : 12, radius=model==1 ? 4 : height==128 ? 6 : height==384 ? 7 : 8;
        var boat=sim.LaunchVehicle(Tribe.Dakini,model,port,10);
        Check(sim.OrderBoard(shooter,boat),"Firewarrior embarkation");
        for(int i=0;i<120 && shooter.Boat==null;i++) sim.Tick();
        Check(shooter.Boat==boat,"Firewarrior at station");
        while (sim.TickNumber<300) sim.Tick();
        enemy.X=port-radius-1;enemy.Z=10;
        int fired=0,first=-1,second=-1,altitude=0;
        sim.FirewarriorFired+=p=>
        {
            if(p!=shooter) return;
            if(first<0) first=sim.TickNumber; else if(second<0) second=sim.TickNumber;
            fired++;
            altitude=sim.FirewarriorShots[sim.FirewarriorShots.Count-1].Altitude;
        };
        for(int i=0;i<75;i++)
        {
            enemy.X=port-radius-1;enemy.Z=10;
            sim.Tick();
        }
        Check(fired==0,$"model {model} over {height} holds fire at {radius+1} cells, observed {fired} volleys");
        int health=enemy.Life;
        for(int i=0;i<80 && fired<2;i++)
        {
            enemy.X=port-radius;enemy.Z=10+radius;
            sim.Tick();
            if(first==sim.TickNumber)
                Check(altitude==TerrainSurface.SpellAltitude(world,shooter.X,shooter.Z)+(int)boat.PassengerHeight+16 &&
                    shooter.FirewarriorDraw(first)==56,"release from seat");
        }
        Check(fired==2 && second-first>=32 && second-first<=(model==1 ? 32 : 48) && enemy.Life<health && shooter.Boat==boat && boat.Route==null,$"two volleys at the {radius}-cell corner with height {height}, turns {first},{second}, target {enemy.Life} from {health}");
    }

    private static void DirectedAttack(int model,UnitRole role)
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Coast(),6,4,new[]{(3f,2f)},
            new[]{(Tribe.Dakini,role,12,10),(Tribe.Matak,UnitRole.Brave,37,34)},4752);
        var rider=sim.Enemies[0]; var target=sim.Enemies[1];
        int port=model==1 ? 14 : 12;
        var boat=sim.LaunchVehicle(Tribe.Dakini,model,port,10);
        Check(sim.OrderBoard(rider,boat),"assault embarkation");
        for(int i=0;i<120 && rider.Boat==null;i++) sim.Tick();
        Check(rider.Boat==boat,"assault rider ready");
        target.X=port-7;target.Z=10;
        Check(sim.OrderTribalAttack(rider,target),"attack issued from craft");
        int initial=target.Life,first=-1,second=-1,third=-1;
        sim.FirewarriorFired+=p=>
        {
            if (p!=rider) return;
            if (first<0) first=sim.TickNumber; else if(second<0) second=sim.TickNumber; else if(third<0) third=sim.TickNumber;
        };
        for(int i=0;i<170 && target.IsAlive;i++)
        {
            target.X=port-7;target.Z=10;sim.Tick();
        }
        if (model==3 && role==UnitRole.Firewarrior)
            Check(rider.Boat==boat && boat.X<port-4 && first>0 && second-first==26 && third-second==28 && target.Life<initial,
                $"balloon closes and fires from its basket on {first}, {second}, {third}");
        else Check(rider.Boat==null && target.Life<initial,"passenger lands and attacks on foot");
    }

    private static void PursueMovingPerson()
    {
        var world=new Program.Field(64);
        for(int z=0;z<world.Size;z++)
            for(int x=0;x<world.Size;x++) world.SetHeight(x,z,384);
        var sim=IslandSimulation.CreateFourTribeMatch(world,4,3,new[]{(4f,4f)},
            new[]{(Tribe.Dakini,UnitRole.Firewarrior,24,24),(Tribe.Matak,UnitRole.Brave,53,52)},4752);
        var gunner=sim.Enemies[0];
        var target=sim.Enemies[1];
        var balloon=sim.LaunchVehicle(gunner.Tribe,3,24,24);
        Check(sim.OrderBoard(gunner,balloon),"gunner boards for a moving target");
        while (sim.TickNumber<300) sim.Tick();
        target.X=30;target.Z=24;
        Check(sim.OrderTribalAttack(gunner,target),"person targeted from balloon");
        int shots=0;
        sim.FirewarriorFired+=person=>{ if (person==gunner) shots++; };
        float minX=float.MaxValue,maxX=float.MinValue,minZ=float.MaxValue,maxZ=float.MinValue;
        for(int i=0;i<450;i++)
        {
            // The target walks six cells east, then holds. Keeping him alive lets the full turn develop.
            target.X=30+Math.Min(6,i/16f);
            target.Z=24;
            target.Life=target.MaxLife;
            sim.Tick();
            if (i<200) continue;
            minX=Math.Min(minX,balloon.X);maxX=Math.Max(maxX,balloon.X);
            minZ=Math.Min(minZ,balloon.Z);maxZ=Math.Max(maxZ,balloon.Z);
        }
        Check(gunner.Boat==balloon && shots>=8 && minX<36 && maxX>36 &&
            maxX-minX>.7f && maxZ-minZ>.4f,
            $"gunner followed six cells and flew past the target, {shots} volleys, X {minX}..{maxX} Z {minZ}..{maxZ}");
    }

    private static void BeachLanding()
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Coast(),10,10,new[]{(12f,10f)},
            new[]{(Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var boat=sim.LaunchVehicle(Tribe.Blue,1,14,10);
        Check(sim.OrderBoard(sim.Braves[0],boat),"beaching setup");
        for(int n=0;n<200 && boat.Passengers.Count==0;n++) sim.Tick();
        sim.GrantHeadShot(2);
        Check(boat.Passengers.Count==1 && sim.CastBlast(14+1f/512,10),"shoreward strike");
        bool aloft=false,braked=false,thrownFromDeck=false;
        for(int n=0;n<80;n++)
        {
            int speed=Math.Abs(boat.ImpactX);
            sim.Tick();
            aloft|=boat.AirHeight>1000;
            thrownFromDeck|=boat.AirHeight>100 && boat.Stranded && sim.Brave.Boat==null && sim.Brave.IsAirborne;
            if(aloft && speed>100 && boat.AirHeight==0 && boat.X<13)
                braked|=Math.Abs(boat.ImpactX)==speed-100;
        }
        Check(thrownFromDeck && braked && !boat.IsThrown && boat.X<13,"rider thrown when crossing dry land, hull braked at touchdown");
    }

    private static void StrandOnRisingLand(int model)
    {
        var field=Coast();
        var sim=IslandSimulation.CreateFourTribeMatch(field,11,10,new[]{(12f,10f),(12f,10f)},
            new[]{(Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var hull=sim.LaunchVehicle(Tribe.Blue,model,14,10);
        var balloon=sim.LaunchVehicle(Tribe.Blue,3,14,10);
        var crew=sim.Braves[0];
        Check(sim.OrderBoard(crew,hull) && sim.OrderBoard(sim.Braves[1],balloon),"boat and balloon boarding");
        for(int i=0;i<100 && (crew.Boat==null || balloon.Passengers.Count==0);i++) sim.Tick();
        int life=crew.Life;
        sim.GrantHeadShot(12);
        Check(hull.Passengers.Count==1 && balloon.Passengers.Count==1 && sim.CastLandBridge(14,10),
            "regular Land Bridge at two crewed craft");
        while(!hull.Stranded && sim.TickNumber<190) sim.Tick();
        int start=sim.TickNumber,stock=sim.SpellShots(2),remaining=hull.Life;
        Check(hull.Stranded && remaining>=160 && remaining<=287 && crew.Boat==null && crew.IsAirborne &&
            crew.Life==life && crew.AirDraw==40 && balloon.Passengers.Count==1 && !balloon.Stranded,
            "emerging coastline ejected a healthy boat rider while the balloon hovered");
        Check(!hull.CanEmbark(Tribe.Blue) && !sim.OrderBoard(sim.Shaman,hull) && !sim.OrderBoatMove(hull,18,10),
            "grounded boat is unavailable to crew");
        BlastShot burst=null;
        sim.BlastStarted+=b=> { if(b.GroundBurst) burst=b; };
        while(hull.Life>0 && sim.TickNumber<=start+remaining) sim.Tick();
        Check(hull.Life==0 && hull.DyingSince==start+remaining && !hull.Gone && burst==null,
            "one hull point lost per stranded turn");
        var bystander=sim.Enemies[0];
        bystander.X=hull.X+1; bystander.Z=hull.Z;
        int hit=-1;
        sim.BlastThrowStarted+=p=>{if (p==bystander && hit<0) hit=sim.TickNumber;};
        sim.Tick();
        Check(hull.Gone && burst!=null && burst.Owner==hull.Tribe && burst.TargetX==hull.X && burst.TargetZ==hull.Z,
            "owned wreck burst on the turn after collapse");
        for(int i=0;i<6;i++) sim.Tick();
        Check(sim.SpellShots(2)==stock && hit==burst.ImpactTurn,"wreck threw the nearby enemy without spending a Shaman charge");
        Console.WriteLine($"Boat {model} stranded on turn {start} with {remaining} life and burst at {hull.DyingSince+1}.");
    }

    private static void InterruptedExit(bool volley)
    {
        var field=Coast();
        var sim=IslandSimulation.CreateFourTribeMatch(field,10,10,new[]{(5f,35f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,12,10),(Tribe.Matak,UnitRole.Firewarrior,36,25)},4752);
        var rider=sim.Enemies[0];
        var shooter=sim.Enemies[1];
        var boat=sim.LaunchVehicle(Tribe.Dakini,1,14,10);
        Check(sim.OrderBoard(rider,boat),"rider before interrupted exit");
        while(rider.Boat==null && sim.TickNumber<100) sim.Tick();
        Check(rider.Boat==boat,"occupied hull before interrupted exit");
        int life=rider.Life;
        if (volley)
        {
            shooter.X=11;shooter.Z=10;
            Check(sim.OrderFirewarriorAttack(shooter,rider),"volley aimed at crew");
            while(sim.FirewarriorShots.Count==0 && sim.TickNumber<140) sim.Tick();
            Check(sim.FirewarriorShots.Count>0,"launched volley");
        }
        else
        {
            BlastShot shot=null;
            sim.BlastStarted+=s=>shot=s;
            sim.GrantHeadShot(2);
            Check(sim.CastBlast(14,10),"Blast aimed at crew");
            while(sim.TickNumber<shot.ImpactTurn-2) sim.Tick();
        }
        for(int z=8;z<=15;z++)for(int x=14;x<=20;x++) field.SetHeight(x,z,96);
        sim.Tick();
        Check(boat.Stranded && rider.Boat==null && rider.IsAirborne && rider.AirDraw==40,
            "rider jumped before the incoming shot");
        int limit=sim.TickNumber+8;
        while(rider.Life==life && sim.TickNumber<limit) sim.Tick();
        Check(rider.Life<life,"enemy follow-up connected during crew ejection");
        sim.Tick();
        Check(rider.IsAirborne && rider.AirDraw==152,
            $"hostile {(volley ? "volley" : "Blast")} takes over mid-jump, draw {rider.AirDraw}, height {rider.AirHeight}");
    }

    private static void Refloating()
    {
        var field=Coast();
        var sim=IslandSimulation.CreateFourTribeMatch(field,11,10,new[]{(12f,10f)},
            new[]{(Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var hull=sim.LaunchVehicle(Tribe.Blue,1,14,10);
        // All four vertices under the boat are still at zero. The dry edge of
        // the coast tile starts 128 raw units into this cell from the west.
        hull.X=13.75f;
        Check(!TerrainSurface.BoatOnLand(field,hull.X,hull.Z),"quarter-cell wet boundary");
        hull.X-=1f/512;
        Check(TerrainSurface.BoatOnLand(field,hull.X,hull.Z) &&
            TerrainSurface.SpellAltitude(field,hull.X,hull.Z)==0,"original dry mask reaches flat water");
        sim.Tick();
        Check(hull.Stranded,"flat coastal point can strand an empty boat");
        for(int z=8;z<=12;z++) field.SetHeight(13,z,0);
        int previous=hull.Life;
        sim.Tick();
        Check(!hull.Stranded && hull.Life==previous-1 && hull.CanEmbark(Tribe.Blue),"refloated when the coast receded");
        Check(sim.OrderBoard(sim.Brave,hull),"surviving craft can be claimed again");
        for(int i=0;i<110 && sim.Brave.Boat==null;i++) sim.Tick();
        Check(sim.Brave.Boat==hull && hull.Life==5000,"refloated boat aboard at full life");
    }

    private static void DiagonalCoast()
    {
        var field=new Program.Field(16);
        foreach (bool reverse in new[]{false,true})
        {
            field.SetHeight(7,reverse ? 10 : 7,32);
            field.SetHeight(10,reverse ? 7 : 10,32);
            Check(TerrainSurface.BoatOnLand(field,8.25f,8) && !TerrainSurface.BoatOnLand(field,8.25f-1f/512,8),
                "the original diagonal coast mask covers its eastern quarter at mid-height");
            Check(!TerrainSurface.BoatOnLand(field,8,8),"water through the centre of a diagonal coastal tile");
            field.SetHeight(7,reverse ? 10 : 7,0);
            field.SetHeight(10,reverse ? 7 : 10,0);
        }
    }

    private static void Empty()
    {
        var sim=IslandSimulation.CreateFourTribeMatch(Coast(),8,10,new[]{(12f,10f)},
            new[]{(Tribe.Matak,UnitRole.Brave,35,28)},4752);
        var boat=sim.LaunchVehicle(Tribe.Blue,1,14,10);
        var balloon=sim.LaunchVehicle(Tribe.Blue,3,12,10);
        for(int n=0;n<5000;n++) sim.Tick();
        Check(boat.Life==0 && balloon.Life==0 && !boat.Gone && !balloon.Gone,"five thousand empty turns");
        Check(!sim.OrderBoard(sim.Braves[0],boat),"cannot board a sinking boat");
        float initial=balloon.AirHeight;
        for(int n=0;n<9;n++) sim.Tick();
        Check(balloon.Gone && balloon.AirHeight==initial+720 && boat.AirHeight==-72 && !boat.Gone,"dying balloon rises and boat sinks");
        for(int n=9;n<24;n++) sim.Tick();
        Check(boat.Gone && boat.AirHeight==-192,"boat disappears after 24 turns");
    }
}
