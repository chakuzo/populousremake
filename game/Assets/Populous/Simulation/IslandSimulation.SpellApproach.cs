using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        private sealed class SpellApproach
        {
            internal int Model, NextSearchTurn;
            internal float X, Z;
            internal bool AutoCast;
            internal SummonedAngel Dragon;
            internal SimBoat Vessel;
            internal System.Collections.Generic.List<int> Course;
        }

        private SpellApproach spellApproach { get=>Book.Approach; set=>Book.Approach=value; }
        internal bool ApproachingSpell => spellApproach!=null;

        internal CastTarget CheckPlayerSpellTarget(int model,float x,float z) => model switch
        {
            2 => CheckBlastTarget(x,z),
            3 => CheckLightningTarget(x,z),
            4 or 11 => CheckHazardTarget(model,x,z),
            5 => CheckSwarmTarget(x,z),
            6 or 19 => CheckEnchantmentTarget(model,x,z),
            7 => CheckHypnotismTarget(x,z),
            8 or 16 => CheckFireDisaster(model,x,z),
            9 or 13 => CheckSummonTarget(model,x,z),
            10 or 14 => CheckGroundSpellTarget(model,x,z),
            12 => CheckLandBridgeTarget(x,z),
            15 => CheckFlattenTarget(x,z),
            17 => CheckConvertTarget(x,z),
            18 or 20 or 21 => CheckExceptionalTarget(model,x,z),
            _ => CastTarget.Blocked
        };

        private static int PlayerRangeFactor(int model) => model switch
        {
            2 or 13 or 16 => 12,
            3 or 5 => 24,
            12 => 20,
            17 or 18 => 32,
            21 => 256,
            _ => 16
        };

        internal float PlayerSpellRange(int model) => CurrentSpellRange(PlayerRangeFactor(model));

        internal bool CanApproachSpell(SimUnit caster) => IsFourTribeMatch &&
            CanPreviewWalk(caster,leaveTower:true) && !caster.IsAirborne && !caster.GroundShoved &&
            (caster.Boat==null || OnShores && !caster.Boat.IsThrown && CanOrderBoat(caster.Boat));

        private bool ApproachPlayerSpell(int model,float x,float z,bool autoCast,SummonedAngel dragon=null)
        {
            if (!CanApproachSpell(Leader) || float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z) ||
                CheckPlayerSpellTarget(model,x,z)!=CastTarget.OutOfRange) return false;
            ClearCurrentOrder(Leader);
            Leader.CommandList=null;
            spellApproach=new SpellApproach {Model=model,X=GridRoutes.Wrap(x,world.Size),Z=GridRoutes.Wrap(z,world.Size),AutoCast=autoCast,Dragon=dragon,Vessel=Leader.Boat};
            RouteToSpell(spellApproach);
            return true;
        }

        private void RouteToSpell(SpellApproach order)
        {
            int size=world.Size, tx=GridRoutes.Nearest(order.X,size), tz=GridRoutes.Nearest(order.Z,size);
            if(order.Vessel is {} vessel)
            {
                var course=vessel.IsBalloon ? new System.Collections.Generic.List<int>{tz*size+tx} :
                    SearchWater(vessel,null,out _,order);
                if(course==null || course.Count==0){spellApproach=null;return;}
                // This is an explicit change of course. A shot that was
                // already in range never enters this path.
                foreach(var p in vessel.Passengers)
                {
                    if(p!=Leader)CancelPassengerTask(p);
                    p.CommandList=null;
                }
                vessel.Landing.Clear();
                SetVoyage(vessel,course);
                order.Course=vessel.Route;
                order.NextSearchTurn=TickNumber+12;
                return;
            }
            Leader.ResolveRoute(world,tx,tz,out int start,out int destination);
            int gx=destination%size, gz=destination/size;
            if (GridRoutes.WalkHeight(world,gx,gz)>world.WaterHeight && CanReachCell(Leader,gx,gz))
            {
                SetMoveGoal(Leader,gx,gz);
                return;
            }

            // Sea and rival islands are valid spell targets. Walk up to a reachable bank
            // and keep the actual cursor coordinates, even if the charge cannot yet reach.
            int bank=FindCastingBank(start,PlayerRangeFactor(order.Model),order.X,order.Z,out int nearest,out bool precise);
            WalkToCastingBank(Leader,bank>=0 ? bank : nearest,precise);
        }

        private int FindCastingBank(int start,int factor,float tx,float tz,out int nearest,out bool precise)
        {
            int closest=start,edge=-1;
            float best=float.PositiveInfinity,margin=-1;
            int bank=GridRoutes.NearestReachable(world,start,(x,z)=>
            {
                float d=CellDistance(tx,tz,x,z);
                if (d<best) { best=d; closest=z*world.Size+x; }
                // Normal shaman movement can stop up to half a cell from centre.
                // Prefer that margin. When only the very edge of a bank can reach,
                // remember the best exact cast, including the terrain height there.
                float range=SpellRangeAt(factor,x,z);
                float safe=range-0.5f;
                if (d<=safe*safe) return true;
                if (d<=range*range)
                {
                    float available=range-(float)Math.Sqrt(d);
                    if (available>margin) { margin=available; edge=z*world.Size+x; }
                }
                return false;
            });
            nearest=closest;
            precise=bank<0 && edge>=0;
            return precise ? edge : bank;
        }

        private void WalkToCastingBank(SimUnit caster,int cell,bool precise)
        {
            int x=cell%world.Size,z=cell/world.Size;
            if (precise && caster.AlreadyAtGoal(x,z) && (caster.X!=x || caster.Z!=z)) caster.Stop();
            SetMoveGoal(caster,x,z);
            if (precise && caster.HasDestination) caster.FinishCastingStep=true;
        }

        private void AdvancePlayerSpellApproach(bool terrainChanged)
        {
            var order=spellApproach;
            if (order==null) return;
            var vessel=order.Vessel;
            if (!Leader.IsAlive || Leader.IsDying || Leader.Boat!=vessel || SkirmishEnded ||
                vessel!=null && (vessel.IsThrown || vessel.Life<=0 || vessel.Route!=null && vessel.Route!=order.Course))
            {
                spellApproach=null;
                return;
            }
            if (terrainChanged) order.NextSearchTurn=0;
            if ((TickNumber&3)!=0) return;
            bool retarget=false;
            if(order.Dragon is {} dragon)
            {
                if(!dragon.Alive)
                {
                    StopCastVoyage(order);
                    spellApproach=null;
                    Leader.Stop();
                    return;
                }
                retarget=CellDistance(order.X,order.Z,dragon.X,dragon.Z)>1;
                order.X=dragon.X;
                order.Z=dragon.Z;
            }
            var status=CheckPlayerSpellTarget(order.Model,order.X,order.Z);
            if (status==CastTarget.Available)
            {
                StopCastVoyage(order);
                spellApproach=null;
                Leader.Stop();
                Face(Leader,order.X,order.Z);
                if (order.AutoCast && order.Dragon!=null) AimLightning(order.X,order.Z,order.Dragon);
                else if (order.AutoCast) CastModel(order.Model,order.X,order.Z);
            }
            else if (status==CastTarget.OutOfRange && (retarget || (vessel==null ? !Leader.IsMoving : vessel.Route==null)) && TickNumber>=order.NextSearchTurn)
            {
                order.NextSearchTurn=TickNumber+(order.Dragon==null ? 128 : 12);
                RouteToSpell(order);
            }
            else if(status==CastTarget.Blocked && vessel!=null && !Casting(Leader))
            {
                StopCastVoyage(order);
                spellApproach=null;
            }
        }

        private static void StopCastVoyage(SpellApproach order)
        {
            if(order?.Vessel is not {} vessel || vessel.Route!=order.Course)return;
            vessel.Route=null;
            vessel.Speed=0;
        }
    }
}
