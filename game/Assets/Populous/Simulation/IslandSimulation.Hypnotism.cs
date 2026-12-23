using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    internal sealed class FollowerSpellCast
    {
        internal readonly int Model;
        internal readonly Tribe Owner;
        internal readonly SimUnit Caster;
        internal SpellMeteor Meteor;
        internal readonly int StartTurn;
        internal int ImpactTurn => StartTurn+Flight.ReleaseTurn;
        internal int PulseTurn => ImpactTurn + (Model switch
        {
            4 or 11 or 18 => 0,
            7 or 9 => 5,
            13 when Meteor!=null && Meteor.BreakTurn!=int.MaxValue => Meteor.BreakTurn+1-ImpactTurn,
            13 or 21 => SpellMeteor.ArrivalDelay(Model,Meteor?.ControllerAltitude ?? Flight.TargetAltitude),
            _ => 1
        });
        internal float X { get; private set; }
        internal float Z { get; private set; }
        internal readonly LandBridgeFlight Flight;
        internal bool MadeFollowersInvisible;

        internal FollowerSpellCast(int model, IPlayfield world, SimUnit caster, float x, float z, int turn)
        {
            Model = model;
            Owner = caster.Tribe;
            Caster = caster;
            StartTurn = turn;
            X = GridRoutes.Wrap(x, world.Size);
            Z = GridRoutes.Wrap(z, world.Size);
            Flight=new LandBridgeFlight(world,caster,X,Z,TerrainSurface.SpellAltitude(world,X,Z));
        }

        internal void Deflect(int size,float dx,float dz)
        {
            Flight.Deflect(X,Z,dx,dz);
            X=GridRoutes.Wrap(X+dx,size);
            Z=GridRoutes.Wrap(Z+dz,size);
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<FollowerSpellCast> followerCasts = new List<FollowerSpellCast>();
        private readonly Dictionary<SimUnit,(Tribe original,int expires)> hypnotised =
            new Dictionary<SimUnit,(Tribe,int)>();
        private readonly List<SimUnit> expiringHypnosis = new List<SimUnit>();
        private readonly int[] lastFollowerCast = { -100, -100, -100, -100 };
        private readonly int[] lastFollowerModel = new int[4];
        private int hypnosisSerial;
        internal event Action<FollowerSpellCast> HypnotismStarted;
        internal event Action<FollowerSpellCast> EnchantmentStarted;
        internal float HypnotismRange => CurrentSpellRange(16);
        internal float EnchantmentRange => CurrentSpellRange(16);
        internal int HypnotismCastAge => HypnotismCastAgeFor(Commander);
        internal int EnchantmentCastAge => EnchantmentCastAgeFor(Commander);
        internal int HypnotismCastAgeFor(Tribe tribe) => lastFollowerModel[(int)tribe] == 7 ? FollowerCastAge(tribe) : -1;
        internal int EnchantmentCastAgeFor(Tribe tribe) => lastFollowerModel[(int)tribe] is 6 or 19 ? FollowerCastAge(tribe) : -1;
        private int FollowerCastAge(Tribe tribe)
        {
            int age = TickNumber - lastFollowerCast[(int)tribe];
            return age < CastingTurns ? age : -1;
        }
        internal bool IsHypnotised(SimUnit follower) => follower != null && hypnotised.ContainsKey(follower);
        internal int HypnosisEnds(SimUnit follower) => follower!=null && hypnotised.TryGetValue(follower,out var active)
            ? active.expires : -1;

        internal CastTarget CheckHypnotismTarget(float x, float z) => CheckFollowerSpellTarget(7,Leader,x,z);
        internal CastTarget CheckEnchantmentTarget(int model, float x, float z) => model == 6 || model == 19 ?
            CheckFollowerSpellTarget(model,Leader,x,z) : CastTarget.Blocked;

        private CastTarget CheckFollowerSpellTarget(int model, SimUnit caster, float x, float z,bool followup=false)
        {
            if (!IsFourTribeMatch || SkirmishEnded || caster == null || !caster.IsAlive || caster.CannotCastFromBody ||
                caster.GroundShoved ||
                (!followup && (RivalCastAge(caster.Tribe)>=0 || FollowerCastAge(caster.Tribe)>=0)) ||
                ConvertCastAgeFor(caster.Tribe) >= 0 || float.IsNaN(x) || float.IsInfinity(x) ||
                float.IsNaN(z) || float.IsInfinity(z)) return CastTarget.Blocked;
            if (caster == Leader && (IsShamanCasting || SpellShots(model) <= Book.Reserved[model])) return CastTarget.Blocked;
            float dx = GridRoutes.Delta(caster.X,x,world.Size), dz = GridRoutes.Delta(caster.Z,z,world.Size);
            int range=model switch { 13=>12, 18=>32, 21=>256, _=>16 };
            float radius = CurrentSpellRange(range,caster);
            return dx*dx + dz*dz <= radius*radius ? CastTarget.Available : CastTarget.OutOfRange;
        }

        internal bool CastHypnotism(float x, float z) => CastFollowerSpell(7,Commander,x,z);
        internal bool CastHypnotism(Tribe tribe, float x, float z) => CastFollowerSpell(7,tribe,x,z);
        internal bool CastEnchantment(int model, float x, float z) => CastEnchantment(model,Commander,x,z);
        internal bool CastEnchantment(int model, Tribe tribe, float x, float z) =>
            (model == 6 || model == 19) && CastFollowerSpell(model,tribe,x,z);

        private bool CastFollowerSpell(int model, Tribe tribe, float x, float z,bool followup=false)
        {
            var caster = tribe == Tribe.Blue ? Shaman : enemies.Find(p => p.Tribe == tribe && !p.IsGhost && p.Role == UnitRole.Shaman && p.IsAlive);
            if (CheckFollowerSpellTarget(model,caster,x,z,followup) != CastTarget.Available) return false;
            BeginMobileCast(caster,x,z);
            if (caster == Leader) Book.Reserved[model]++;
            lastFollowerCast[(int)tribe] = TickNumber;
            lastFollowerModel[(int)tribe] = model;
            var spell = new FollowerSpellCast(model,world,caster,x,z,TickNumber);
            FollowDeck(caster,spell.Flight,spell.X,spell.Z);
            followerCasts.Add(spell);
            ReportCast(caster,model,x,z);
            if (model == 7) HypnotismStarted?.Invoke(spell);
            else if (model is 4 or 11) HazardStarted?.Invoke(spell);
            else if (model is 9 or 13) SummonStarted?.Invoke(spell);
            else if (model is 18 or 20 or 21) ExceptionalStarted?.Invoke(spell);
            else EnchantmentStarted?.Invoke(spell);
            return true;
        }

        private void AdvanceFollowerSpells()
        {
            AdvanceEnchantmentTimers();
            if (hypnotised.Count != 0)
            {
                expiringHypnosis.Clear();
                foreach (var pair in hypnotised)
                    if (!pair.Key.IsAlive || TickNumber >= pair.Value.expires) expiringHypnosis.Add(pair.Key);
                foreach (var follower in expiringHypnosis)
                {
                    if (follower.IsAlive) ChangeFollowerTribe(follower,hypnotised[follower].original);
                    else hypnotised.Remove(follower);
                }
            }
            for (int i = 0; i < followerCasts.Count;)
            {
                var spell = followerCasts[i];
                if (TickNumber==spell.ImpactTurn && spell.Model==4 &&
                    TryShieldDeflection(spell.Owner,spell.X,spell.Z,out var direction))
                {
                    spell.Deflect(world.Size,direction.dx,direction.dz);
                    i++;
                    continue;
                }
                if (TickNumber == spell.ImpactTurn && spell.Model is 13 or 21) StartSpellMeteor(spell);
                if (TickNumber == spell.ImpactTurn)
                {
                    DeliverShot(spell.Owner,spell.Model);
                }
                if (TickNumber < spell.PulseTurn || spell.Model==13 && spell.Meteor?.BreakTurn==int.MaxValue) { i++; continue; }
                ApplyFollowerSpell(spell);
                followerCasts.RemoveAt(i);
            }
        }

        private void ApplyFollowerSpell(FollowerSpellCast spell)
        {
            if (spell.Model is 4 or 11) { StartHazard(spell); return; }
            if (spell.Model is 9 or 13) { ApplySummon(spell); return; }
            if (spell.Model is 18 or 21) { ApplyExceptional(spell); return; }
            int sx = GridRoutes.Nearest(spell.X,world.Size), sz = GridRoutes.Nearest(spell.Z,world.Size);
            var candidates = new List<(SimUnit follower,float distance,int slot)>();
            void Consider(SimUnit unit)
            {
                if (!unit.IsAlive || unit.IsGhost || unit.Role == UnitRole.Shaman ||
                    (unit.IsInsideHut && !(spell.Model==19 && unit.InGuardTower))) return;
                if (spell.Model == 7 ? Allied(unit.Tribe,spell.Owner) || unit.IsInvisible :
                    unit.Tribe != spell.Owner || (spell.Model == 6 ? unit.IsInvisible : spell.Model==20 ? unit.IsBloodlusted : unit.IsShielded)) return;
                int x = GridRoutes.Nearest(unit.X,world.Size), z = GridRoutes.Nearest(unit.Z,world.Size);
                if (Math.Abs(GridRoutes.Delta(sx,x,world.Size)) > 1 || Math.Abs(GridRoutes.Delta(sz,z,world.Size)) > 1) return;
                float dx = GridRoutes.Delta(unit.X,spell.X,world.Size), dz = GridRoutes.Delta(unit.Z,spell.Z,world.Size);
                candidates.Add((unit,dx*dx+dz*dz,candidates.Count));
            }
            foreach (var unit in braves) Consider(unit);
            foreach (var unit in enemies) Consider(unit);
            spell.MadeFollowersInvisible = spell.Model == 6 && candidates.Count > 0;
            candidates.Sort((a,b) => a.distance != b.distance ? a.distance.CompareTo(b.distance) : a.slot.CompareTo(b.slot));
            for (int i = 0; i < Math.Min(6,candidates.Count); i++)
            {
                var follower = candidates[i].follower;
                if (spell.Model != 7)
                {
                    ApplyEnchantment(follower,spell.Model);
                    continue;
                }
                Tribe home = hypnotised.TryGetValue(follower,out var previous) ? previous.original : follower.Tribe;
                var replacement = ChangeFollowerTribe(follower,spell.Owner);
                if (replacement!=null)
                {
                    replacement.SpellContactTurn=TickNumber;
                    replacement.SpellContactModel=7;
                }
                if (replacement != null && home != spell.Owner)
                    hypnotised[replacement] = (home,TickNumber + 439 - (hypnosisSerial++ & 7));
            }
        }

        // Both preaching and hypnosis create a new Thing. Retired slots keep UI group indices stable.
        internal SimUnit ChangeFollowerTribe(SimUnit follower, Tribe owner)
        {
            if (!IsFourTribeMatch || follower == null || !InRoster(follower) || !follower.IsAlive ||
                (OnShores && TribeDefeated(owner)) || Allied(follower.Tribe,owner) || follower.IsGhost || follower.Role == UnitRole.Shaman) return null;
            var replacement = new SimUnit(follower.Role,follower.X,follower.Z,world.Size,owner);
            replacement.SetLife(follower.MaxLife);
            replacement.Life = follower.Life;
            replacement.FacingX = follower.FacingX;
            replacement.FacingZ = follower.FacingZ;
            ClearCurrentOrder(follower);
            ClearBuildingAttack(follower);
            follower.Stop();
            follower.Life = 0;
            follower.IsDying = false;
            ReleaseDeadTarget(Shaman,follower);
            foreach (var unit in braves) ReleaseDeadTarget(unit,follower);
            foreach (var unit in enemies) ReleaseDeadTarget(unit,follower);
            hypnotised.Remove(follower);
            if (follower.Tribe != Tribe.Blue) LivingEnemies--;
            AddSettlementPerson(replacement);
            return replacement;
        }

        private bool TribeCanRecover(bool blue)
        {
            foreach (var pair in hypnotised)
                if (pair.Key.IsAlive && (pair.Value.original == Tribe.Blue) == blue) return true;
            return false;
        }
    }
}
