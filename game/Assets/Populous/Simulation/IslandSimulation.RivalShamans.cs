using System;
using System.Collections.Generic;
using System.IO;

namespace PopulousRemake
{
    internal sealed partial class InfernoOpening
    {
        internal sealed class SpellEntry
        {
            internal int Model,ManaReserve,MinimumPeople;
            internal int LowPopulationRate,HighPopulationRate,Spent,NextRefill;
            internal bool InTown;
        }

        internal (int x,int z)? SpellDefence;
        internal readonly List<SpellEntry> SpellEntries=new();
        internal int BlastInterval,Mana=30000,NextBlast,BucketPopulation;
        internal int DefenceCell=-1,DefenceCount;
        internal DakiniAttackStage AttackStage;
        internal DakiniWarParty AssaultColumn;
        internal readonly List<SimUnit> VeilParty = new();
        internal int VeilDue, VeilEnd, VeilCast;
        internal SimUnit ExpeditionShaman;
        internal bool Assaulting => ExpeditionShaman!=null || AssaultColumn?.Shaman!=null || VeilParty.Count!=0;

        private void ReadShamanOrders(byte[] script)
        {
            int Word(int i)=>BitConverter.ToUInt16(script,2*i);
            int Field(int word,int expected)
            {
                int id=Word(word);
                if (id>=512 || BitConverter.ToInt32(script,8192+8*id)!=expected)
                    throw new InvalidDataException("Unexpected Inferno Shaman script field.");
                return BitConverter.ToInt32(script,8196+8*id);
            }
            // SET INT_ATTR_SHAMEN_BLAST, then optional DO SPELL_DEFENCE and SET_SPELL_ENTRY.
            if (Word(86)!=1007 || Field(87,2)!=1032) throw new InvalidDataException("Missing Shaman Blast rate.");
            BlastInterval=Field(88,0);
            if(Word(89)!=1006 || Word(90)!=1038) return;
            SpellDefence=(Field(91,0)/2,Field(92,0)/2);
            for(int w=94;Word(w)==1006 && Word(w+1)==1108;w+=8)
            {
                int model=Field(w+3,2)-1183;
                int reserve;
                if(model==4 && BitConverter.ToInt32(script,8192+8*Word(w+4))==2)
                {
                    if(Field(w+4,2)!=1052)throw new InvalidDataException("Unexpected Whirlwind cost field.");
                    reserve=90000;
                }
                else reserve=Field(w+4,0);
                SpellEntries.Add(new SpellEntry { Model=model,ManaReserve=reserve,
                    MinimumPeople=Field(w+6,0),InTown=Field(w+7,0)!=0 });
            }
            // The two SET_BUCKET_COUNT_FOR_SPELL blocks follow a test of MY_NUM_PEOPLE.
            // Each block gives a multiplier of the original computer's 64-turn refill.
            for (int w=118;w<4088 && Word(w)!=1019;w++)
            {
                if (Word(w)!=1000 || Word(w+1)!=1013 || Word(w+4)!=1003 ||
                    Word(w+5)!=1006 || Word(w+6)!=1172 || Word(w+7)!=1022) continue;
                if (Field(w+2,2)!=1) throw new InvalidDataException("Unexpected spell reserve population test.");
                BucketPopulation=Field(w+3,0);
                int at=w+8;
                for (int block=0;block<2;block++)
                {
                    while (at+3<4096 && Word(at)==1006 && Word(at+1)==1173)
                    {
                        int model=Field(at+2,2)-1183;
                        var entry=SpellEntries.Find(e=>e.Model==model);
                        if (entry!=null)
                        {
                            if (block==0) entry.LowPopulationRate=Field(at+3,0);
                            else entry.HighPopulationRate=Field(at+3,0);
                        }
                        at+=4;
                    }
                    if (block==0)
                    {
                        if (at+6>=4096 || Word(at)!=1004 || Word(at+1)!=1001 || Word(at+2)!=1003 ||
                            Word(at+3)!=1006 || Word(at+4)!=1172 || Word(at+5)!=1022)
                            throw new InvalidDataException("Missing high-population spell reserve block.");
                        at+=6;
                    }
                }
                break;
            }
            if (SpellEntries.Exists(e=>e.LowPopulationRate<=0 || e.HighPopulationRate<=0))
                throw new InvalidDataException("Missing Inferno defensive spell reserve.");
        }
    }

    public sealed partial class IslandSimulation
    {
        private readonly List<(int x,int z,bool inRange)> nearbySpellTargets = new();
        private readonly Dictionary<int,int> spellCellStrength = new();
        private byte[] spellTerritory;
        private static readonly int[] townWidths={5,6,8,8,9,10,10,10,10,10,10};

        internal bool IsSpellTerritory(Tribe tribe,int x,int z) => spellTerritory!=null &&
            (spellTerritory[GridRoutes.Wrap(z,world.Size)*world.Size+GridRoutes.Wrap(x,world.Size)]&(1<<(int)tribe))!=0;

        private void RefreshSpellTerritory(Tribe tribe)
        {
            if (((TickNumber+8*(int)tribe+17)&127)!=0) return;
            foreach (var site in dwellings)
                if (site.Tribe==tribe && site.Construction.Stage>=0 && !site.IsGuardPost)
                    MarkSpellTerritory(site,true);
        }

        private void MarkSpellTerritory(DwellingSite site,bool own)
        {
            if (computerOpenings==null || site.Tribe==Tribe.Blue || !own && spellTerritory==null) return;
            spellTerritory??=new byte[world.Size*world.Size];
            int flag=1<<(int)site.Tribe;
            // The original paints 21 rows on the tribe's land texture. The southern
            // half repeats the middle width before stepping back through the table.
            for (int dz=-10;dz<=10;dz++)
            {
                int width=townWidths[dz<=0 ? dz+10 : 11-dz];
                int z=GridRoutes.Wrap(site.Z+dz,world.Size);
                for (int dx=-width;dx<=width;dx++)
                {
                    int x=GridRoutes.Wrap(site.X+dx,world.Size),i=z*world.Size+x;
                    if (((spellTerritory[i]&flag)!=0)==own || !CanMarkSpellTerritory(x,z)) continue;
                    if (own) spellTerritory[i]|=(byte)flag;
                    else spellTerritory[i]=(byte)(spellTerritory[i]&~flag);
                }
            }
        }

        private bool CanMarkSpellTerritory(int x,int z)
        {
            int east=GridRoutes.Wrap(x+1,world.Size),north=GridRoutes.Wrap(z+1,world.Size);
            if (Math.Max(Math.Max(world.GetHeight(x,z),world.GetHeight(east,z)),
                Math.Max(world.GetHeight(x,north),world.GetHeight(east,north)))>world.WaterHeight) return true;
            return TerrainSurface.HasGroundNearby(world,x,z) && TerrainSurface.HasGroundNearby(world,east,z) &&
                TerrainSurface.HasGroundNearby(world,x,north) && TerrainSurface.HasGroundNearby(world,east,north);
        }

        private int DefensiveRefillInterval(InfernoOpening plan,InfernoOpening.SpellEntry entry)
        {
            return 64*(TribePopulation(plan.Owner)<plan.BucketPopulation ?
                entry.LowPopulationRate : entry.HighPopulationRate);
        }
        private readonly int[] rivalCastTurn={-100,-100,-100,-100};
        internal int RivalCastAge(Tribe tribe)
        {
            int age=TickNumber-rivalCastTurn[(int)tribe];
            return (OnShores || tribe!=Tribe.Blue) && age<CastingTurns ? age : -1;
        }

        private void AdvanceRivalShamans()
        {
            if(computerOpenings==null || SkirmishEnded) return;
            int phase=TickNumber&15;
            foreach(var plan in computerOpenings)
            {
                RefreshSpellTerritory(plan.Owner);
                bool survey=plan.SpellEntries.Count>0 && phase==2*(int)plan.Owner+1;
                if (!survey && (phase&3)!=0) continue;
                foreach (var entry in plan.SpellEntries)
                {
                    if (entry.Spent==0 || TickNumber<entry.NextRefill) continue;
                    entry.Spent--;
                    entry.NextRefill=entry.Spent>0 ? entry.NextRefill+DefensiveRefillInterval(plan,entry) : 0;
                }
                if (plan.LastAttack) continue;
                SimUnit shaman=null;
                foreach(var person in enemies)
                {
                    if(!person.IsAlive || person.IsGhost || person.Tribe!=plan.Owner) continue;
                    if(person.Role==UnitRole.Shaman) shaman=person;
                }
                if (survey)
                {
                    SurveyRivalDefence(plan,shaman);
                    continue;
                }
                if(shaman==null || shaman.IsDrowning || shaman.IsAirborne || shaman.GroundShoved || shaman.IsInsideHut && !shaman.InGuardTower ||
                    RivalCastAge(plan.Owner)>=0 || ConvertCastAgeFor(plan.Owner)>=0 ||
                    FollowerCastAge(plan.Owner)>=0) continue;
                if (shaman.Boat!=null || shaman==plan.ExpeditionShaman)
                {
                    // The Matak naval party keeps its order while its Shaman responds
                    // to shore contacts, both aboard and on the way to her shore cast.
                    // Each passenger finishes the jump separately. A Shaman back
                    // on her feet can cast while the last escorts are still landing.
                    if (phase==0 && (shaman.Boat!=null || expeditions.Exists(p=>p.Shaman==shaman &&
                        p.Fleet.Exists(deck=>(deck.Leg==ExpeditionLeg.Landing || deck.Leg==ExpeditionLeg.Overland) &&
                            deck.Riders.Contains(shaman)))))
                        TryDefensiveSpell(plan,shaman);
                    continue;
                }
                if (shaman.InGuardTower)
                {
                    if ((TickNumber&15)!=0 || !TryDefensiveSpell(plan,shaman)) TryCloseRivalBlast(plan,shaman);
                    continue;
                }
                if (shaman==plan.AssaultColumn?.Shaman)
                {
                    var column=plan.AssaultColumn;
                    if (!column.HomeMuster && column.Marker==plan.Marker(15) &&
                        !InsideScriptMarker(column.Marker.Value,8,shaman.X,shaman.Z) && TryCloseRivalBlast(plan,shaman)) continue;
                    if (column.Advancing &&
                        column.ReturnTurn==0 && !shaman.InCombat &&
                        (column.School!=null || column.Marker.HasValue || column.Spell==8 ||
                         column==schoolRaid && column.Spell==4))
                        AdvanceRedSchoolAssault(plan,column);
                    continue;
                }
                if (!shaman.InCombat && !shaman.HasAttackOrder && AdvanceAlarmMarch(plan,shaman)) continue;
                if (!shaman.InCombat && (TickNumber&15)==0 && TryDefensiveSpell(plan,shaman)) continue;
                if (TryCloseRivalBlast(plan,shaman)) continue;
                if(shaman.InCombat || shaman.HasAttackOrder)continue;
                if(plan.Owner==Tribe.Dakini && plan.VeilDue>0 && TickNumber>=plan.VeilDue &&
                    UpdateVeiledWarriors(plan,shaman))continue;
                if((TickNumber&15)!=0)continue;
                if(TickNumber>=80 && plan.WildWalkUntil<TickNumber && plan.SpellDefence is { } post && !shaman.HasDestination && CellDistance(shaman.X,shaman.Z,post.x,post.z)>4)
                    SetMoveGoal(shaman,post.x,post.z);
            }
        }

        private bool TryCloseRivalBlast(InfernoOpening plan,SimUnit shaman)
        {
            if (TickNumber<plan.NextBlast || plan.Mana<SpellCost(2)) return false;
            float range=CurrentSpellRange(12,shaman);
            var close=SentryTarget(shaman,shaman.InGuardTower ? range : Math.Min(4.5f,range));
            if (close==null) return false;
            // A funded Shaman on foot waits for the group order against a mass of
            // approaching followers. In the measured eight-Brave controls neither
            // Dakini nor Matak opened with the isolated-target Blast.
            if (!shaman.InGuardTower && !shaman.InCombat && close.Role!=UnitRole.Shaman &&
                DistanceSquared(shaman,close)>4 && plan.SpellEntries.Exists(entry=>
                    CanFundDefensiveSpell(plan,entry) && entry.Spent<SpellCapacity(entry.Model)))
            {
                int group=0;
                foreach (var unit in close.Tribe==Tribe.Blue ? braves : enemies)
                    if (unit.Tribe==close.Tribe && unit.IsAlive && !unit.IsInsideHut && !unit.IsInvisible &&
                        !unit.IsGhost && DistanceSquared(close,unit)<=9 && ++group>=3) return false;
            }
            if (CastRivalSpell(plan,shaman,2,close.X,close.Z))
                plan.NextBlast=TickNumber+plan.BlastInterval+((TickNumber/4+shaman.MaxLife)&15);
            return true;
        }

        private int SpellTargetCell(float x,float z) =>
            GridRoutes.Nearest(z,world.Size)*world.Size+GridRoutes.Nearest(x,world.Size);

        private bool InsideDefenceReport(int x,int z,int otherX,int otherZ) =>
            Math.Abs(GridRoutes.Delta(x,otherX,world.Size))<=4 && Math.Abs(GridRoutes.Delta(z,otherZ,world.Size))<=4;

        private int DefenceScanOrder(int x,int z,int otherX,int otherZ)
        {
            int dx=(int)GridRoutes.Delta(x,otherX,world.Size),dz=(int)GridRoutes.Delta(z,otherZ,world.Size);
            int radius=Math.Max(Math.Abs(dx),Math.Abs(dz));
            // Each square ring starts at (-r,+r), then travels east, south, west and north.
            int edge=dz==radius ? dx+radius : dx==radius ? 3*radius-dz :
                dz==-radius ? 5*radius-dx : 7*radius+dz;
            return 4*radius*(radius-1)+edge;
        }

        private void SurveyRivalDefence(InfernoOpening plan,SimUnit shaman)
        {
            plan.DefenceCell=-1;
            plan.DefenceCount=0;
            if (shaman==null || shaman.IsDrowning || shaman.IsInsideHut && !shaman.InGuardTower) return;
            float reach=CurrentSpellRange(24,shaman);
            int originX=GridRoutes.Nearest(shaman.X,world.Size),originZ=GridRoutes.Nearest(shaman.Z,world.Size);
            // The report counts a 9-by-9 square even when part of it extends out of cast range.
            int area=(int)Math.Ceiling(reach)+4;
            nearbySpellTargets.Clear();
            void Consider(SimUnit unit)
            {
                if (unit.Tribe==plan.Owner || unit.DisplayTribe==plan.Owner || unit.IsInvisible || unit.IsInsideHut ||
                    unit.IsGhost || unit.Boat!=null || !unit.IsAlive && unit.LightningDraw<0) return;
                int x=GridRoutes.Nearest(unit.X,world.Size),z=GridRoutes.Nearest(unit.Z,world.Size);
                if (Math.Abs(GridRoutes.Delta(originX,x,world.Size))<=area && Math.Abs(GridRoutes.Delta(originZ,z,world.Size))<=area)
                    nearbySpellTargets.Add((x,z,DistanceSquared(shaman,unit)<=reach*reach));
            }
            Consider(Shaman);
            foreach(var p in braves) Consider(p);
            foreach(var p in enemies) Consider(p);
            int firstOrder=int.MaxValue;
            foreach(var p in nearbySpellTargets)
            {
                if (!p.inRange) continue;
                int group=0;
                foreach(var other in nearbySpellTargets)
                    if (InsideDefenceReport(p.x,p.z,other.x,other.z)) group++;
                int order=DefenceScanOrder(originX,originZ,p.x,p.z);
                if (group<plan.DefenceCount || group==plan.DefenceCount && order>=firstOrder) continue;
                firstOrder=order;
                plan.DefenceCount=group;
                plan.DefenceCell=p.z*world.Size+p.x;
            }
        }

        private bool CanFundDefensiveSpell(InfernoOpening plan,InfernoOpening.SpellEntry entry)
        {
            int committed=0;
            if (plan.ExpeditionShaman!=null)
            {
                var party=expeditions.Find(p=>p.Shaman==plan.ExpeditionShaman);
                if (party!=null) committed=ExpeditionMana(party);
            }
            return plan.Mana>=committed+entry.ManaReserve+SpellCost(entry.Model);
        }

        private bool TryDefensiveSpell(InfernoOpening plan,SimUnit shaman)
        {
            if (plan.DefenceCell<0) return false;
            int x=plan.DefenceCell%world.Size,z=plan.DefenceCell/world.Size;
            bool inTown=IsSpellTerritory(plan.Owner,x,z);
            int people=0;
            spellCellStrength.Clear();
            void Count(SimUnit unit)
            {
                if (unit.IsInvisible || unit.IsInsideHut || unit.IsGhost || unit.Boat!=null ||
                    !unit.IsAlive && unit.LightningDraw<0 || CellDistance(x,z,unit.X,unit.Z)>64) return;
                int cell=SpellTargetCell(unit.X,unit.Z);
                bool hostile=unit.Tribe!=plan.Owner && unit.DisplayTribe!=plan.Owner;
                bool counts=!inTown || unit.Role is UnitRole.Warrior or UnitRole.Firewarrior or UnitRole.Preacher or UnitRole.Shaman;
                if (hostile && counts && InsideDefenceReport(x,z,cell%world.Size,cell/world.Size)) people++;
                if (!unit.IsAlive) return;
                spellCellStrength.TryGetValue(cell,out int strength);
                spellCellStrength[cell]=strength+(hostile ? 1 : -1);
            }
            Count(Shaman);
            foreach(var p in braves) Count(p);
            foreach(var p in enemies) Count(p);
            foreach (var entry in plan.SpellEntries)
            {
                if(entry.InTown!=inTown || !CanFundDefensiveSpell(plan,entry) || entry.Spent>=SpellCapacity(entry.Model) ||
                    people<entry.MinimumPeople || !RivalSpellInRange(shaman,entry.Model,x,z)) continue;
                int tx=x,tz=z,bestCell=plan.DefenceCell;
                if (entry.Model==3 || entry.Model==4)
                {
                    // Lightning and Whirlwind can strike a completed building or an
                    // area containing a cell with more than five enemies net of allies.
                    bool dense=false;
                    foreach (var cell in spellCellStrength)
                        if (cell.Value>5 && CellDistance(tx,tz,cell.Key%world.Size,cell.Key/world.Size)<=64)
                        { dense=true; break; }
                    if (!dense)
                    {
                        DwellingSite target=null;
                        float closest=float.MaxValue;
                        foreach (var site in dwellings)
                        {
                            if (site.Tribe==plan.Owner || !site.Complete || site.Walls?.Destroyed!=false) continue;
                            float d=CellDistance(tx,tz,site.X,site.Z);
                            if (d<closest && d<=64 && (entry.Model==3 || RivalSpellInRange(shaman,entry.Model,site.X,site.Z)))
                            { target=site;closest=d; }
                        }
                        if (target==null) continue;
                        tx=target.X;tz=target.Z;
                    }
                }
                else if (entry.Model==7)
                {
                    int peak=0;
                    foreach (var cell in spellCellStrength)
                    {
                        if (cell.Value<=peak || CellDistance(tx,tz,cell.Key%world.Size,cell.Key/world.Size)>16) continue;
                        peak=cell.Value;bestCell=cell.Key;
                    }
                    if (peak==0) continue;
                    tx=bestCell%world.Size;tz=bestCell/world.Size;
                }
                // The first Lightning on Matak's voyage targeted a Dakini hut 13
                // cells away. The contact that triggered it was inside her 10-cell range.
                if (!CastRivalSpell(plan,shaman,entry.Model,tx,tz,contact:entry.Model==3 ? (x,z) : null)) continue;
                if (entry.Spent++==0) entry.NextRefill=TickNumber+DefensiveRefillInterval(plan,entry);
                return true;
            }
            return false;
        }

        private void AdvanceRedSchoolAssault(InfernoOpening plan,DakiniWarParty column)
        {
            var shaman=column.Shaman;
            var site=column.School;
            if (TickNumber>=column.AssaultEnd || column.Shots==0)
            {
                if (column==schoolRaid && column.Shots==0 && site!=null)
                {
                    // Once she has spent the two school-assault spells, the
                    // original Shaman returns independently of her escorts.
                    column.Members.Remove(shaman);
                    column.Shaman=null;
                    SetMoveGoal(shaman,plan.TowerX,plan.TowerZ);
                }
                column.School=null;
                column.NextSpell=column.Spells.Length;
                return;
            }
            if (column==schoolRaid && column.Spell==4 &&
                (site?.Walls?.Destroyed!=false || !dwellings.Contains(site)))
            {
                site=FindSchoolRaidTarget(column.Area.x,column.Area.z);
                column.School=site;
                if (site==null) return;
            }
            if (site!=null && (site.Walls?.Destroyed!=false || !dwellings.Contains(site)))
            {
                column.School=null;
                column.NextSpell=column.Spells.Length;
                return;
            }
            var target=column.Marker ?? (site!=null ? (site.X,site.Z) : column.Area);
            int x=target.x,z=target.z;
            if (column.Spell==8)
            {
                var building=FindFirestormTarget(shaman,target.x,target.z);
                if (building!=null && CastRivalSpell(plan,shaman,8,building.X,building.Z))
                {
                    column.NextSpell++;
                    return;
                }
            }
            else
            {
                int model=column.Spell;
                if (column.Marker.HasValue)
                {
                    var foe=LocalRaidTarget(shaman,x,z,7);
                    if (foe!=null) { x=GridRoutes.Nearest(foe.X,world.Size); z=GridRoutes.Nearest(foe.Z,world.Size); }
                }
                if (RivalSpellInRange(shaman,model,x,z))
                {
                    if (CastRivalSpell(plan,shaman,model,x,z)) column.NextSpell++;
                    return;
                }
            }
            if (site!=null)
            {
                x=site.Construction.ApproachX;
                z=site.Construction.ApproachZ;
            }
            if (!shaman.HasDestination && !shaman.IsWaitingForRoute) SetMoveGoal(shaman,x,z);
        }

        private DwellingSite FindSchoolRaidTarget(float x,float z)
        {
            DwellingSite nearest=null;
            float best=float.MaxValue;
            foreach (var building in dwellings)
            {
                if (building.Tribe!=Tribe.Blue || !building.Complete || building.IsGuardPost ||
                    building.Walls?.Destroyed!=false) continue;
                if (building.Model==8) return building;
                float distance=CellDistance(building.X,building.Z,x,z);
                if (distance>=best) continue;
                nearest=building;best=distance;
            }
            return nearest;
        }

        private DakiniBuilding FindFirestormTarget(SimUnit caster,int x,int z)
        {
            // A Warrior School alone retained the shot, even with eight extra
            // Braves. A school and one house five cells apart drew Firestorm.
            int buildings=0;
            DakiniBuilding target=null;
            float best=float.MaxValue;
            foreach (var site in dakiniBuildings)
            {
                if (site.Owner!=Tribe.Blue || site.Destroyed || site.Model==17 ||
                    CellDistance(x,z,site.X,site.Z)>64) continue;
                buildings++;
                if (!RivalSpellInRange(caster,8,site.X,site.Z)) continue;
                float distance=CellDistance(x,z,site.X,site.Z);
                if (distance>=best) continue;
                best=distance;
                target=site;
            }
            return buildings>=2 ? target : null;
        }

        // CP 023 follows the school attack with five invisible Warriors targeting the Blue
        // Shaman once it has more than six Warriors. In the measured raid the cast was on
        // the Red party at the tower on the return march, far from the original school.
        private bool UpdateVeiledWarriors(InfernoOpening plan, SimUnit shaman)
        {
            var party=plan.VeilParty;
            if(party.Count==0)
            {
                if(plan.Mana<SpellCost(6))return false;
                foreach(var unit in enemies)
                {
                    if(unit.Role!=UnitRole.Warrior || !AvailableSoldier(unit,plan.Owner) || OnDakiniSortie(unit))continue;
                    party.Add(unit);
                    if(party.Count==5)break;
                }
                if(party.Count==0)return false;
                int x=plan.TowerX,z=plan.TowerZ;
                world.Buildings.Redirect(ref x,ref z);
                foreach(var unit in party)
                {
                    unit.Patrol=null;
                    SetMoveGoal(unit,x,z);
                }
                SetMoveGoal(shaman,x,z);
                plan.VeilEnd=TickNumber+768;
                plan.VeilCast=0;
            }
            if(plan.VeilCast!=0)
            {
                // Two native ambush controls issued CMD_ATTACK_TARGET 20 turns after the spell callback.
                if(TickNumber<plan.VeilCast+20)return true;
                foreach(var unit in party)
                    if(unit.IsAlive && unit.Tribe==plan.Owner && Shaman.IsAlive)OrderTribalAttack(unit,Shaman);
            }
            else if(TickNumber<plan.VeilEnd || shaman.IsMoving)
            {
                SimUnit gathered=VeilTarget(plan,shaman);
                if(gathered!=null && CastRivalSpell(plan,shaman,6,gathered.X,gathered.Z)) plan.VeilCast=TickNumber;
                return true;
            }
            party.Clear();
            plan.VeilDue=0;
            shaman.Stop();
            return false;
        }

        private SimUnit VeilTarget(InfernoOpening plan,SimUnit shaman)
        {
            // In three isolated CP attacks all five Warriors stood around the tower
            // before the cast. In a complete match the walking Shaman instead cloaked a
            // group of four returning Firewarriors on the road to the rendezvous.
            SimUnit first=null;
            bool together=true;
            foreach (var person in plan.VeilParty)
            {
                if (!person.IsAlive || person.Tribe!=plan.Owner) continue;
                if (person.HasDestination || person.InCombat || person.IsAirborne || person.IsInsideHut) together=false;
                if (first==null) first=person;
                else if (DistanceSquared(first,person)>1) together=false;
            }
            if (together && first!=null && DistanceSquared(shaman,first)<=4) return first;
            if (schoolRaid.ReturnTurn==0) return null;
            foreach (var member in schoolRaid.Members)
            {
                if (member.Role!=UnitRole.Firewarrior || !member.IsAlive || DistanceSquared(shaman,member)>4) continue;
                int nearby=0;
                foreach (var other in schoolRaid.Members)
                    if (other.IsAlive && other.Role==UnitRole.Firewarrior && DistanceSquared(member,other)<=4) nearby++;
                if (nearby>=4) return member;
            }
            return null;
        }

        private static int RivalRangeFactor(int model) => model==2 ? 12 : model is 3 or 5 ? 24 : 16;

        private bool RivalSpellInRange(SimUnit caster,int model,float x,float z)
        {
            float radius=CurrentSpellRange(RivalRangeFactor(model),caster);
            return CellDistance(caster.X,caster.Z,x,z)<=radius*radius;
        }

        internal event Action<Tribe,int,float,float> RivalSpellCast;

        private bool CastRivalSpell(InfernoOpening plan,SimUnit shaman,int model,float x,float z,bool followup=false,
            (int x,int z)? contact=null)
        {
            if (model==4 && plan.Mana<SpellCost(model)) return false;
            if(!RivalSpellInRange(shaman,model,contact?.x ?? x,contact?.z ?? z)) return false;
            x=GridRoutes.Nearest(x,world.Size);z=GridRoutes.Nearest(z,world.Size);
            if (model==8)
            {
                if (FirestormHeadShots(plan.Owner)<=0 ||
                    fireDisasters.Exists(cast=>cast.Fire.Owner==plan.Owner && cast.ImpactTurn>TickNumber)) return false;
                BeginFireDisaster(model,shaman,x,z);
            }
            else if(model==10)BeginGroundSpell(model,shaman,x,z);
            else if(model==2)BeginBlast(shaman,x,z);
            else if(model==3)BeginLightning(shaman,x,z);
            else if(model==5)BeginSwarm(shaman,x,z);
            else if(!CastFollowerSpell(model,plan.Owner,x,z,followup))return false;
            rivalCastTurn[(int)plan.Owner]=TickNumber;
            if (model!=8) plan.Mana=Math.Max(0,plan.Mana-SpellCost(model));
            RivalSpellCast?.Invoke(plan.Owner,model,x,z);
            return true;
        }
    }
}
