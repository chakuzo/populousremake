using System;
using PopulousRemake;

internal static class WildSpellChecks
{
    private static void Expect(bool ok,string detail)
    {
        if(!ok) throw new InvalidOperationException("Spell panic: "+detail);
    }

    private static void Hold(WildPerson person)
    {
        person.Activity=WildActivity.Watch;
        person.ChangesAt=int.MaxValue;
    }

    private static void MeteorPanic()
    {
        var land=new Program.Field(64);
        for(int z=0;z<64;z++) for(int x=0;x<64;x++) land.SetHeight(x,z,384);
        var sim=IslandSimulation.CreateFourTribeMatch(land,14,20,new[]{(4f,15f)},
            new[]{(Tribe.Chumara,UnitRole.Brave,45,30)},4752);
        var witnesses=new (float,float)[16];
        Array.Fill(witnesses,(40f,15f));
        sim.StartWildmen(witnesses);
        foreach(var p in sim.Wildmen) Hold(p);
        FireDisasterCast cast=null;
        sim.FireDisasterStarted+=c=>cast=c;
        sim.GrantHeadShot(8);
        sim.Tick();
        Expect(sim.CastFireDisaster(8,20,20),"Firestorm cast");
        while(sim.TickNumber<80 && (cast.Meteors.Count==0 || cast.Meteors[0].Land==int.MaxValue)) sim.Tick();
        Expect(cast.Meteors.Count>0 && cast.Meteors[0].Land==sim.TickNumber,"first meteor landed");
        var rock=cast.Meteors[0];
        int x0=GridRoutes.Nearest(rock.X,64),z0=GridRoutes.Nearest(rock.Z,64);
        for(int i=0;i<witnesses.Length;i++)
        {
            sim.Wildmen[i].X=x0+(i==15 ? 5.51f : 4f);
            sim.Wildmen[i].Z=z0+(i==15 ? 0 : 3);
        }
        sim.Tick();sim.Tick();
        foreach(var p in sim.Wildmen) Expect(!p.Body.IsPanicking,"early reaction");
        sim.Tick();
        int count=0;
        WildPerson runner=null;
        foreach(var p in sim.Wildmen)
        {
            if(!p.Body.IsPanicking) continue;
            count++; runner=p;
            Expect(p.PresentedDraw==0 && p.Body.PanicUntil==sim.TickNumber+64 && p.Body.Life==32,"running pose, fear timer and life");
        }
        Expect(count==5 && !sim.Wildmen[15].Body.IsPanicking,"five nearby people and the control beyond the storm");
        float startX=runner.X,startZ=runner.Z;
        sim.Tick();
        Expect(Math.Abs(runner.X-startX)+Math.Abs(runner.Z-startZ)>.20f,"frightened neutral moves");
    }

    private static void AngelPanic()
    {
        var land=new Program.Field(64);
        for(int z=0;z<64;z++) for(int x=0;x<64;x++) land.SetHeight(x,z,384);
        var sim=IslandSimulation.CreateFourTribeMatch(land,15,20,new[]{(3f,15f)},
            new[]{(Tribe.Dakini,UnitRole.Brave,20,20),(Tribe.Dakini,UnitRole.Brave,44,35)},4752);
        sim.StartWildmen(new[]{(21f,20f),(22f,20f)});
        foreach(var p in sim.Wildmen) Hold(p);
        sim.GrantHeadShot(13);
        sim.Tick();
        Expect(sim.CastSummon(13,Tribe.Blue,20,20),"Angel cast");
        for(int i=0;i<200 && (sim.Angels.Count==0 || sim.Angels[0].CapturedAt<0);i++) sim.Tick();
        Expect(sim.Angels.Count>0 && sim.Angels[0].CapturedAt==sim.TickNumber,"Angel caught the victim");
        var near=sim.Wildmen[0];var far=sim.Wildmen[1];
        Expect(near.Body.IsPanicking && !far.Body.IsPanicking && far.PresentedDraw!=0,"two distances from the capture");
        int until=near.Body.PanicUntil;
        while(sim.TickNumber<until-1) sim.Tick();
        Expect(near.Body.IsPanicking && near.IsWild && near.PresentedDraw==0,"flight from the Angel dive");
        sim.Tick();
        Expect(!near.Body.IsPanicking && !far.Body.IsPanicking,"recovered after 64 turns");
    }

    internal static void Run()
    {
        foreach(int model in new[]{2,3,4,5,11,14,16,17})
        {
            var land=new Program.Field(64);
            for (int z=0;z<64;z++)
            for (int x=0;x<64;x++) land.SetHeight(x,z,384);
            var sim=IslandSimulation.CreateFourTribeMatch(land,14,20,new[]{(12f,14f)},
                new[]{(Tribe.Dakini,UnitRole.Shaman,40,35),(Tribe.Dakini,UnitRole.Brave,42,36)},4752);
            sim.StartWildmen(new[]{(20f,20f),(model==3?21.35f:21f,20f),(40f,28f)});
            foreach(var person in sim.Wildmen) {person.Activity=WildActivity.Watch;person.ChangesAt=int.MaxValue;}
            sim.GrantHeadShot(model);
            sim.Tick();
            bool accepted=model switch {
                2=>sim.CastBlast(20,20),3=>sim.CastLightning(20,20),4 or 11=>sim.CastHazard(model,20,20),
                5=>sim.CastSwarm(20,20),14=>sim.CastGroundSpell(model,20,20),
                16=>sim.CastFireDisaster(model,20,20),17=>sim.CastConvert(20,20),_=>false};
            void Check(bool ok,string detail)
            {
                if (!ok) throw new InvalidOperationException($"Wildmen and spell {model}, turn {sim.TickNumber}: {detail}");
            }
            Check(accepted,"cast from the Shaman");
            var first=sim.Wildmen[0];var edge=sim.Wildmen[1];var control=sim.Wildmen[2];
            int burnStart=-1,burnLife=0,ignitedLife=0;
            float peak=0,outerPeak=0;
            bool electrocuted=false;
            while (sim.TickNumber<260)
            {
                sim.Tick();
                peak=Math.Max(peak,Math.Max(first.Body.AirHeight,first.Body.LightningBodyHeight));
                outerPeak=Math.Max(outerPeak,edge.Body.AirHeight);
                if (first.Body.LightningDraw==248) electrocuted=true;
                if (first.Body.GroundFire!=null && burnStart<0)
                {burnStart=sim.TickNumber;ignitedLife=first.Body.Life;}
                if (sim.TickNumber==burnStart+1) burnLife=first.Body.Life;
            }
            Check(control.IsWild && control.Body.Life==32 && sim.LivingEnemies==2,"distant neutral and rival population");
            switch(model)
            {
                case 2:
                    Check(first.IsWild && edge.IsWild && first.Body.Life==32 && peak>100 && outerPeak>0,"neutral blast impulse without hostile-wave damage");break;
                case 3:
                    Check(!first.IsWild && electrocuted && peak==536 && edge.IsWild && edge.Body.Life==32 && outerPeak>0,"lethal central strike and surviving electrical shockwave");break;
                case 4: Check(peak>700 && !first.IsWild,"tornado carried and dropped a Wildman");break;
                case 5: case 11: Check(!first.IsWild && !edge.IsWild,"occupied cells consumed both neutral witnesses");break;
                case 14: case 16:
                    Check(burnStart>=0 && ignitedLife==32 && burnLife==31 && !first.IsWild,"a 32-life neutral burned one point per turn");break;
                case 17:
                    Check(!first.IsWild && !edge.IsWild && sim.Braves.Count==3,"conversion created two living tribal Braves");break;
            }
        }
        MeteorPanic();
        AngelPanic();
        Console.WriteLine("Wildmen passed Firestorm and Angel panic, wrapped-map spells, separate neutral and tribe counts, blast, direct and adjacent lightning, whirlwind, insects, swamp, fissure, volcano and conversion.");
    }
}
