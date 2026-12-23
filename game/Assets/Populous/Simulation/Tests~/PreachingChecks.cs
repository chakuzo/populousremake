using System;
using System.Linq;
using PopulousRemake;

internal static class PreachingChecks
{
    private static void Check(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException("Preaching: "+message);
    }

    internal static void Run()
    {
        var land=new Program.Field(32);
        for (int z=0; z<32; z++) for (int x=0; x<32; x++) land.SetHeight(x,z,128);
        var sim=IslandSimulation.CreateFourTribeMatch(land,0,4,new[]{(31.25f,4f),(29.25f,4f)},new[]{
            (Tribe.Dakini,UnitRole.Preacher,0,4),(Tribe.Dakini,UnitRole.Firewarrior,0,5),
            (Tribe.Chumara,UnitRole.Warrior,1,4),(Tribe.Matak,UnitRole.Firewarrior,1,4),(Tribe.Dakini,UnitRole.Shaman,12,21)
        },4752);
        var preacher=sim.Enemies[0]; var brave=sim.Braves[0]; var warrior=sim.Enemies[2]; var fire=sim.Enemies[3];
        int spoken=0,converted=0;
        var phrases=new System.Collections.Generic.List<(int turn,int gesture)>();
        sim.SermonSound+=(person,cue)=>{ if (cue=="ENEMY_PREACH") { spoken++; phrases.Add((sim.TickNumber,person.SermonGesture)); } if (cue=="CONVERT") { Check(person.ConversionFlashTurn==sim.TickNumber,"sermon arrival cue"); converted++; } };
        Check(!sim.OrderPreach(brave,1,4),"Brave accepted a preach order");
        sim.Tick();
        Check(preacher.SermonStart==1,"idle Preacher failed to start near foreign followers across the seam");
        for (int i=0; i<30; i++) sim.Tick();
        Check(brave.ListeningTo==preacher && fire.ListeningTo==preacher && warrior.ListeningTo==preacher,"eligible listeners");
        Check(brave.PreachingDraw(sim.TickNumber)==144 && preacher.PreachingDraw(sim.TickNumber) is 168 or 176 or 184 &&
            warrior.ListenerSeat!=fire.ListenerSeat,"kneeling, book or overlapping seats");
        Check(sim.Shaman.ListeningTo==null && sim.Enemies[1].ListeningTo==null && sim.Braves[1].ListeningTo==null &&
            spoken<=1,"immunity, allegiance, sermon radius or sound");
        Check(!sim.OrderMove(brave,25,4) && brave.ListeningTo==preacher,"ordinary orders pulled a person out of the sermon");
        int opening=preacher.SermonStart;
        int[] takeOut={0,1,1,2,2,3,3,0};
        for (int i=0;i<takeOut.Length;i++)
            Check(preacher.PreachingFrame(opening+3+i,160)==takeOut[i],"book opening frame");
        while (sim.TickNumber<opening+270)
        {
            sim.Tick();
            if (preacher.PhraseStart<0) continue;
            int frame=sim.TickNumber-preacher.PhraseStart;
            int draw=preacher.PreachingDraw(sim.TickNumber);
            if (frame<preacher.GestureLength)
                Check(draw==preacher.SermonGesture && preacher.PreachingFrame(sim.TickNumber,draw)==frame,"spoken gesture frames");
            else Check(draw==168 && preacher.PreachingFrame(sim.TickNumber,draw)==(frame-preacher.GestureLength+1)%6,
                "Preacher did not lower the book between phrases");
        }
        Check(spoken>=2 && phrases.Zip(phrases.Skip(1),(a,b)=>(b.turn-a.turn)%16==0 &&
            b.turn-a.turn>=(a.gesture==176 ? 10 : 18)).All(valid=>valid),"native voice opportunity or overlapping gestures");
        while ((warrior.IsAlive || fire.IsAlive) && sim.TickNumber<3600) sim.Tick();
        Check(converted==3 && !brave.IsAlive && !warrior.IsAlive && !fire.IsAlive && sim.Enemies.Any(p=>p.IsAlive && p.Role==UnitRole.Warrior && p.Tribe==Tribe.Dakini) &&
            sim.Enemies.Count(p=>p.IsAlive && p.Role==UnitRole.Firewarrior && p.Tribe==Tribe.Dakini)==2,"specialist ownership or conversion");
        var blue=sim.ChangeFollowerTribe(preacher,Tribe.Blue);
        Check(blue!=null && sim.OrderPreach(blue,24,4),"manual ground command");
        sim.Tick();
        Check(blue.SermonStart>=0 && blue.HasPreachOrder && sim.Enemies.Any(p=>p.ListeningTo==blue),
            "ground command missed the waiting crowd");
        for (int i=0; i<300 && (blue.SermonStart<0 || Math.Abs(blue.X-24)>=.5f); i++) sim.Tick();
        Check(blue.SermonStart>=0 && Math.Abs(blue.X-24)<.5f && sim.OrderStop(blue) && blue.SermonStart<0,"walk to preach or stop");
        var empty=IslandSimulation.CreateFourTribeMatch(land,2,2,new[]{(2f,2f)},new[]{(Tribe.Dakini,UnitRole.Preacher,16,16)},4752);
        var alone=empty.Enemies[0];
        int withoutAudience=0;
        empty.SermonSound+=(person,cue)=>withoutAudience++;
        Check(empty.OrderPreach(alone,16,16),"ground sermon at empty site");
        for (int i=0;i<300;i++) empty.Tick();
        Check(alone.PhraseStart>=0 && withoutAudience==0,"empty sermon must keep gesturing silently");
        foreach(var (x,z) in new[]{(-.75f,0f),(0f,-.75f),(.75f,.5f)})
        {
            var side=IslandSimulation.CreateFourTribeMatch(land,24,24,new[]{(16+x,16+z)},
                new[]{(Tribe.Dakini,UnitRole.Preacher,16,16),(Tribe.Dakini,UnitRole.Warrior,2,2)},4752);
            var speaker=side.Enemies[0];
            for (int i=0;i<9;i++) side.Tick();
            var audience=side.Braves[0];
            float dx=audience.X-speaker.X, dz=audience.Z-speaker.Z;
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            Check(audience.ListeningTo==speaker && length>0 && (dx*speaker.FacingX+dz*speaker.FacingZ)/length>.98f,
                "speaker should turn to face the first occupied seat");
            var ally=side.Enemies[1];
            ally.X=audience.X+.4f; ally.Z=audience.Z;
            for (int i=0;i<20;i++) side.Tick();
            Check(ally.AttackTarget==null && audience.ListeningTo==speaker && !audience.InCombat,
                "idle allies attacked a person attending their own sermon");
            Check(side.OrderTribalAttack(ally,audience),"direct attack on a listener should remain available");
        }
        // The defender waits for the opening shove before its first
        // attack. A Priest arriving then must not reset the pair every turn.
        var crowd=IslandSimulation.CreateFourTribeMatch(land,24,24,new[]{(20f,24f)},new[]{
            (Tribe.Matak,UnitRole.Brave,14,16),(Tribe.Dakini,UnitRole.Warrior,14,16),
            (Tribe.Dakini,UnitRole.Preacher,4,5)},4752);
        crowd.StartInfernoOpponents(Array.Empty<InfernoOpening>());
        var fighter=crowd.Enemies[1];
        var defender=crowd.Enemies[0];
        var helper=crowd.Enemies[2];
        defender.X+=.375f;
        Check(crowd.OrderTribalAttack(fighter,defender),"start a duel before the Priest arrives");
        crowd.Tick();
        Check(defender.TribalFight!=null && !defender.InCombat,"defence during opening windup");
        helper.X=14;
        helper.Z=15;
        Check(crowd.OrderPreach(helper,14,15),"open sermon beside a duel");
        for(int t=0;t<12;t++) crowd.Tick();
        Check(fighter.ContactTurn>0 && defender.ListeningTo==null && defender.TribalFight!=null,
            "sermon repeatedly restarted the opening shove");

        var chase=IslandSimulation.CreateFourTribeMatch(land,26,24,new[]{(16f,16f)},
            new[]{(Tribe.Dakini,UnitRole.Preacher,8,16),(Tribe.Dakini,UnitRole.Warrior,2,2)},4752);
        var missionary=chase.Enemies[0];
        var wanderer=chase.Braves[0];
        Check(chase.OrderTribalAttack(missionary,wanderer) && chase.OrderMove(wanderer,16,25),
            "order on a moving follower");
        for(int i=0;i<240 && wanderer.ListeningTo==null;i++) chase.Tick();
        Check(missionary.Z>19 && wanderer.ListeningTo==missionary,"direct order lost its moving listener");
        for(int i=0;i<180 && missionary.HasPreachOrder;i++) chase.Tick();
        Check(!wanderer.IsAlive && !missionary.HasPreachOrder && missionary.SermonTarget==null,
            "speaker followed a converted target");
        var full=IslandSimulation.CreateFourTribeMatch(land,2,2,
            Enumerable.Range(0,48).Select(i=>(16f+(i%3-1)*.55f,16f+(i/3%3-1)*.55f)).ToArray(),
            new[]{(Tribe.Dakini,UnitRole.Preacher,16,16)},4752);
        var speakerInCentre=full.Enemies[0];
        for(int i=0;i<24;i++) full.Tick();
        var listeners=full.Braves.Where(p=>p.ListeningTo==speakerInCentre).ToArray();
        var rings=listeners.GroupBy(p=>(int)Math.Round(2*Math.Sqrt(Math.Pow(p.ListenerX-16,2)+Math.Pow(p.ListenerZ-16,2))))
            .OrderBy(r=>r.Key).Select(r=>(r.Key,r.Count())).ToArray();
        Check(listeners.Select(p=>p.ListenerSeat).Distinct().Count()==48 &&
            rings.SequenceEqual(new[]{(1,8),(2,16),(3,24)}),"full congregation did not occupy the three measured rings");
        Console.WriteLine("Preaching passed specialist immunity, sound, seating, seam, committed listeners and permanent recruit ownership.");
    }
}
