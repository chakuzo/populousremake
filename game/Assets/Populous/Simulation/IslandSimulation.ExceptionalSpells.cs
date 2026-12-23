using System;
using System.Linq;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal bool IsBloodlusted;
        internal int BloodlustEnds;

        // Visual timing only. Rebuilt by the spell on replay.
        internal int ArenaArrival=-1, RelocatedTurn=-1;
    }

    public sealed partial class IslandSimulation
    {
        private FollowerSpellCast arenaSpell;
        private ArmageddonFormation arenaFormation;
        private int arenaCastTurn, arenaLastCaster;
        private readonly int[] arenaSupport=new int[ShoreRules.Seats];
        internal bool ArenaFinished { get; private set; }
        internal int ArenaCountdown => (arenaFormation?.BattleTurn ?? TickNumber)-TickNumber;
        internal ArmageddonFormation ArenaRanks => arenaFormation;
        internal bool ArmiesForming => arenaFormation!=null && TickNumber<arenaFormation.BattleTurn;
        internal bool ArmageddonActive => arenaSpell!=null;
        internal int ArenaAge => arenaSpell==null ? -1 : TickNumber-arenaSpell.ImpactTurn;
        internal (int x,int z) ArenaCenter => arenaSpell==null ? default :
            (GridRoutes.Nearest(arenaSpell.X,world.Size),GridRoutes.Nearest(arenaSpell.Z,world.Size));
        internal event Action<FollowerSpellCast> ExceptionalStarted;
        internal int ExceptionalCastAge => lastFollowerModel[(int)Commander] is 18 or 20 or 21 ? FollowerCastAge(Commander) : -1;
        internal CastTarget CheckExceptionalTarget(int model,float x,float z)
        {
            if (!(model is 18 or 20 or 21) || HeadShots(model)==0 || ArmageddonActive) return CastTarget.Blocked;
            return CheckFollowerSpellTarget(model,Shaman,x,z);
        }
        internal bool CastExceptional(int model,float x,float z) => CheckExceptionalTarget(model,x,z)==CastTarget.Available &&
            CastFollowerSpell(model,Tribe.Blue,x,z);

        private void ApplyExceptional(FollowerSpellCast spell)
        {
            if (spell.Model==21)
            {
                var caster=spell.Caster;
                if (!caster.IsAlive) return;
                spell.Meteor.RecordDeparture(world,caster);
                RelocateForSpell(caster,spell.X,spell.Z);
                return;
            }
            arenaSpell=spell;
            shamanReturnTurn=-1;
            for(int i=1;i<tribalReturn.Length;i++)tribalReturn[i]=-1;
            GatherArenaTribes();
            if(OnShores)IndexTribes();
            foreach (var site in dwellings.ToArray())
            {
                bool completed=site.Walls!=null && !site.Walls.Destroyed;
                if (site.IsGuardPost) RemoveGuardPost(site);
                else
                {
                    RemoveSettlement(site);
                    world.Buildings.SetOccupied(site.X,site.Z,0,0,false);
                    if(site.Walls!=null) dakiniBuildings.Remove(site.Walls);
                    if (completed && !TribeDefeated(site.Tribe))
                    {
                        var role=site.TrainingRole ?? UnitRole.Brave;
                        AddSettlementPerson(NewArenaFollower(role,site.Tribe));
                    }
                }
            }
            var people = new[]{Shaman}.Concat(braves).Concat(enemies).Where(p=>p.IsAlive && !p.IsGhost).ToArray();
            Head?.Retire();
            LightningHead?.Retire();
            FirestormHead?.Retire();
            AngelHead?.Retire();
            VolcanoHead?.Retire();
            foreach (var pile in woodSources)
                if (pile.IsLoose)
                {
                    ReleaseTimberCollectors(pile);
                    pile.Wood=0;
                }
            arenaFormation=new ArmageddonFormation(spell.ImpactTurn,people,TribeSlots);
            arenaCastTurn=arenaFormation.BattleTurn+combatRandom.Next(32,64);
        }

        private SimUnit NewArenaFollower(UnitRole role,Tribe tribe)
        {
            var home=tribalHomes[(int)tribe];
            var person=new SimUnit(role,home.x,home.z,world.Size,tribe,this);
            person.SetLife(RollFollowerLife(role));
            return person;
        }

        private void GatherArenaTribes()
        {
            // The controller replaces the people in each tribe with fresh bodies.
            // Living Shamans alone keep their identity and current health.
            foreach (var angel in angels) FellAngel(angel);
            angels.Clear();
            pushes.Clear();
            blastThrows.Clear();
            electrocuted.Clear();
            pendingSouls.Clear();
            drowningPeople.Clear();
            hypnotised.Clear();
            enchanted.Clear();
            ghosts.Clear();
            void Gather(SimUnit person)
            {
                person.CommandList=null;
                person.DrownStart=person.SoulStart=-1;
                person.IsDying=false;
                person.LightningDraw=-1;
                person.LightningBodyHeight=0;
                person.DrowningAttacker=null;
                person.ClearAirMotion();
                if (!person.IsGhost && person.Role==UnitRole.Shaman && !TribeDefeated(person.Tribe))
                {
                    if (!person.IsAlive)
                    {
                        person.SetLife(RollShamanLife());
                        if (person.Tribe!=Tribe.Blue) LivingEnemies++;
                    }
                    var home=tribalHomes[(int)person.Tribe];
                    RelocateForSpell(person,home.x,home.z);
                    return;
                }
                ClearCurrentOrder(person);
                person.Stop();
                person.Life=0;
                person.Boat=null;
            }
            Gather(Shaman);
            foreach (var roster in new[]{braves,enemies})
                for (int i=0;i<roster.Count;i++)
                {
                    var person=roster[i];
                    bool replace=person.IsAlive && !person.IsGhost && person.Role!=UnitRole.Shaman;
                    Gather(person);
                    if (replace) roster[i]=NewArenaFollower(person.Role,person.Tribe);
                }
            foreach (var wild in wildmen) Gather(wild.Body);
            foreach (var boat in boats)
            {
                boat.Life=0;
                boat.Gone=true;
                boat.Route=null;
                boat.Passengers.Clear();
                boat.Landing.Clear();
            }
        }

        private void RelocateForSpell(SimUnit person,float x,float z)
        {
            if (person.Boat!=null)
            {
                person.Boat.Passengers.Remove(person);
                person.Boat.Landing.Remove(person);
                person.Boat=null;
            }
            ClearCurrentOrder(person);
            person.Stop();
            person.RelocatedTurn=TickNumber;
            person.X=GridRoutes.Wrap(x,world.Size);
            person.Z=GridRoutes.Wrap(z,world.Size);
        }

        private bool AdvanceArmageddon()
        {
            if (arenaSpell==null || ArenaFinished) return false;
            int age=TickNumber-arenaSpell.ImpactTurn;
            var (cx,cz)=ArenaCenter;
            bool changed=ArmageddonTerrain.Advance(world,cx,cz,age);
            if (age==0)
            {
                for (int side=0;side<tribalHomes.Length;side++)
                {
                    if (arenaFormation.Shamans[side]==null) continue;
                    var home=tribalHomes[side];
                    ArmageddonTerrain.RaiseHome(world,GridRoutes.Nearest(home.x,world.Size),GridRoutes.Nearest(home.z,world.Size));
                }
                changed=true;
            }
            if (age==2)
                foreach (var wood in woodSources)
                {
                    float dx=GridRoutes.Delta(cx+.5f,wood.X,world.Size),dz=GridRoutes.Delta(cz+.5f,wood.Z,world.Size);
                    if (!wood.IsLoose && dx*dx+dz*dz<=121) IgniteTimber(wood,1);
                }
            void Place(SimUnit person,int side,int slot)
            {
                if (person==null || !person.IsAlive) return;
                var offset=ArmageddonFormation.Offset(side,slot);
                RelocateForSpell(person,cx+offset.x/512f,cz+offset.z/512f);
                Face(person,cx,cz);
            }
            if (age==129)
                for (int side=0;side<TribeSlots;side++) Place(arenaFormation.Shamans[side],side,-1);
            int elapsed=TickNumber-arenaFormation.FirstArrival;
            if (elapsed>=0 && (elapsed&3)==0 && TickNumber<arenaFormation.BattleTurn)
            {
                for (int side=0;side<TribeSlots;side++)
                {
                    bool blue=side==0;
                    if (!blue && elapsed==0) continue;
                    int index=blue ? elapsed/8 : elapsed/4-1;
                    var followers=arenaFormation.Followers[side];
                    if (index<followers.Count)
                    {
                        var member=followers[index];
                        Place(member.person,side,member.slot);
                    }
                }
            }
            if (TickNumber>=arenaFormation.BattleTurn && ((TickNumber-arenaFormation.BattleTurn)&7)==0)
            {
                int tribes=0;
                foreach (var person in braves) if (person.IsAlive && !person.IsGhost) tribes|=1<<(int)person.Tribe;
                foreach (var person in enemies) if (person.IsAlive && !person.IsGhost) tribes|=1<<(int)person.Tribe;
                if (Shaman.IsAlive) tribes|=1;
                ArenaFinished=(tribes&(tribes-1))==0;
                if (ArenaFinished) return changed;
                void Fight(SimUnit person)
                {
                    if (!person.IsAlive || person.InCombat || person.HasAttackOrder || person.ListeningTo!=null ||
                        person.HasPreachOrder || person.SermonStart>=0) return;
                    if (person.Role==UnitRole.Shaman) return;
                    var target=SentryTarget(person,world.Size,followersOnly:true);
                    // A map without its own Shaman can still finish its last opponent.
                    if (target==null && arenaFormation.Shamans[(int)person.Tribe]?.IsAlive!=true)
                        target=SentryTarget(person,world.Size);
                    if(target!=null)OrderTribalAttack(person,target);
                }
                foreach(var ally in braves)Fight(ally);
                foreach(var rival in enemies)Fight(rival);
            }
            if (TickNumber>=arenaCastTurn) CastArenaSpell();
            return changed;
        }

        private void CastArenaSpell()
        {
            arenaCastTurn=TickNumber+combatRandom.Next(32,64);
            Array.Clear(arenaSupport,0,arenaSupport.Length);
            void Count(SimUnit person)
            {
                if (person.IsAlive && !person.IsGhost && person.Role!=UnitRole.Shaman)
                    arenaSupport[(int)person.Tribe]++;
            }
            foreach (var ally in braves) Count(ally);
            foreach (var rival in enemies) Count(rival);
            int weakest=-1;
            var leaders=arenaFormation.Shamans;
            for (int i=0;i<leaders.Length;i++)
                if (leaders[i]?.IsAlive==true && (weakest<0 || arenaSupport[i]<arenaSupport[weakest])) weakest=i;
            if (weakest<0) return;
            for (int step=1;step<=leaders.Length;step++)
            {
                int side=(arenaLastCaster+step)%leaders.Length;
                var caster=leaders[side];
                if (side==weakest || caster?.IsAlive!=true) continue;
                var target=leaders[weakest];
                bool lightning=arenaSupport[weakest]==0;
                if (lightning) BeginLightning(caster,target.X,target.Z,arenaCast:true);
                else BeginBlast(caster,target.X,target.Z,arenaCast:true);
                if (side!=0) rivalCastTurn[side]=TickNumber;
                else if (lightning) lightningStart=TickNumber;
                else lastBlast=TickNumber;
                arenaLastCaster=side;
                return;
            }
        }
    }
}
