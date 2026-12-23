using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        internal string FollowerActivity(int index)
        {
            var unit = UnitAt(index);
            if (IsNetworkHost || IsNetworkGuest)
            {
                // Practice snapshots carry movement and bridge casting, but no settlement orders.
                if (unit == Sim.MyShaman && Sim.IsShamanCasting) return "Casting Land Bridge";
                if (unit.IsWaitingForRoute) return "Waiting for a route";
                return unit.IsMoving ? "Walking" : "Standing";
            }

            if (!unit.IsAlive)
            {
                if (unit == Sim.MyShaman && Sim.ShamanReturnTurn is int returning)
                {
                    int seconds = Mathf.CeilToInt((returning - Sim.TickNumber) / (float)IslandSimulation.TicksPerSecond);
                    return $"Returns in {seconds}s";
                }
                return "Follower lost";
            }
            if (unit.IsDrowning) return "Drowning";
            if (unit.IsAirborne) return "Knocked into the air";
            if (unit.IsPanicking) return "Fleeing";
            if (unit.InCombat) return unit.AttackTarget!=null ? $"Fighting {unit.AttackTarget.Tribe} {unit.AttackTarget.Role}" : "Fighting";
            if(IslandHud.Modern)
            {
                if(unit.Imprisoned)return "Imprisoned";
                if(unit==Sim.MyShaman && Sim.IsShamanCasting && spellLight)
                {
                    var spell=spellLight.Gesture(unit.Tribe);
                    if(spell!=default)return "Casting "+IslandHud.SpellTitle((int)spell);
                }
                if(unit.SermonStart>=0)return "Preaching";
                if(unit.HasPreachOrder)return "Moving to preach";
                if(unit.ListeningTo!=null)return "Listening to a preacher";
                if(unit.SabotageTarget!=null)return unit.SabotageArrival<0?"Moving to sabotage":"Sabotaging";
                if(unit.InterrogateTarget!=null)return "Investigating a follower";
                if(unit.ArsonWood!=null)return "Setting fire to wood";
                if(unit.Sheltered && unit.Residence?.IsHouse==true)return "At home";
                if(unit.BuildingTarget!=null && !unit.IsWaitingForRoute)
                {
                    var site=unit.BuildingTarget;
                    string name=site.Model==7?"Warrior hut":site.Name;
                    if(site.IsMarkedPlan)return "Removing a plan";
                    if(unit.AtBuilding || (unit.Role==UnitRole.Firewarrior && !unit.IsMoving))
                        return "Attacking "+name;
                    return "Approaching "+name;
                }
            }
            if (unit.InGuardTower) return "In guard tower";
            if (unit.Boat!=null) return unit.Boat.IsBalloon?"In balloon":"Aboard boat";
            if (unit.BoardingBoat!=null) return "Boarding";
            if (unit.GuardedShaman!=null) return "Guarding Shaman";
            if (unit==Sim.MyShaman && Sim.ApproachingSpell) return "Moving into range";
            if(Sim.AngelHead?.HasOrder(unit)==true)
                return Sim.AngelHead.IsPraying(unit)?"Praying for Death Angel":"To Death Angel totem";
            if(Sim.VolcanoHead?.HasOrder(unit)==true)
                return Sim.VolcanoHead.IsPraying(unit)?"Praying for Volcano":"To Volcano totem";
            if (Sim.FirestormHead?.HasOrder(unit)==true)
                return Sim.FirestormHead.IsPraying(unit)?"Praying for Firestorm":"To Stone Head";
            if (unit == Sim.MyShaman && Sim.IsShamanCasting)
                return Sim.IsSwarmCasting ? "Casting Swarm" : Sim.IsBlastCasting ? "Casting Blast" :
                    Sim.IsLightningCasting ? "Casting Lightning" : Sim.BridgePhase!=SpellPhase.Idle?"Casting Land Bridge":"Casting a spell";
            if (unit.IsWaitingForRoute) return "Waiting for a route";

            if (unit.BuildingTarget != null)
                return unit.AtBuilding ? $"Dismantling {unit.BuildingTarget.Name}" : $"Approaching {unit.BuildingTarget.Name}";
            if (unit.HasAttackOrder && unit.AttackTarget != null) return $"Pursuing {unit.AttackTarget.Tribe} {unit.AttackTarget.Role}";
            if (Sim.Head?.HasOrder(unit) == true)
                return Sim.Head.IsPraying(unit) ? "Praying for Land Bridge" : "To first Stone Head";
            if (Sim.LightningHead?.HasOrder(unit) == true)
                return Sim.LightningHead.IsPraying(unit) ? "Praying for Lightning" : "To second Stone Head";
            if (Sim.Vault?.HasOrder(unit) == true)
            {
                if (Sim.Vault.IsPraying(unit)) return "Learning at the Vault";
                if (Sim.Vault.IsInside(unit) || Sim.Vault.RewardPending || Sim.Vault.PlanUnlocked) return "At the Vault";
                return "To the Vault";
            }

            if(IslandHud.Modern)
            {
                if(unit.GuardStation!=null)return unit.IsMoving?"To guard post":"Standing guard";
                if(unit.IsPrayingToShaman && Sim.MyPeopleCount>1)return "Praying to the shaman";
                if(unit.WorkAction==HutWorkAction.Train && unit.HutOrder!=null)
                    return unit.HutOrder.PlanModel switch
                    {
                        5=>"Training as a Preacher",6=>"Training as a Spy",8=>"Training as a Firewarrior",
                        _=>"Training as a Warrior"
                    };
                if(unit.WorkAction==HutWorkAction.Build && unit.HutOrder!=null)
                    return unit.HutOrder.PlanModel switch
                    {
                        4=>"Building a guard tower",5=>"Building a temple",6=>"Building a Spy hut",
                        7 or 0=>"Building a Warrior hut",8=>"Building a Firewarrior hut",
                        13 or 14=>"Building a boat hut",15 or 16=>"Building a balloon hut",
                        17=>"Raising a guard post",_=>"Building a hut"
                    };
                switch(unit.WorkAction)
                {
                    case HutWorkAction.EnterHome:return "Returning home";
                    case HutWorkAction.WalkToHammer:
                    case HutWorkAction.EnterHouseToBuild:return "To the build site";
                    case HutWorkAction.LeaveForTimber:return "Going for wood";
                    case HutWorkAction.LeaveBuiltHouse:return "Leaving the hut";
                    case HutWorkAction.WaitOutsideHouse:return "Waiting at the entrance";
                    case HutWorkAction.VacatePlot:
                    case HutWorkAction.StepAsideAtDoor:
                    case HutWorkAction.ClearFriendlyPerson:return "Making room";
                }
            }
            if (unit.ShowingBundle) return "Carrying wood";
            switch (unit.WorkAction)
            {
                case HutWorkAction.Queue: return "Queued for training";
                case HutWorkAction.Train: return "Training in hut";
                case HutWorkAction.WalkToTree: return "Going for wood";
                case HutWorkAction.Chop: return unit.Source?.IsLoose == true ? "Collecting wood" : "Chopping wood";
                case HutWorkAction.Carry: return "Carrying wood";
                case HutWorkAction.WalkToBuild:
                case HutWorkAction.WalkToGround:
                case HutWorkAction.WalkToWall: return "To the build site";
                case HutWorkAction.Stomp: return "Preparing the site";
                case HutWorkAction.WaitForWork: return "Waiting at build site";
                case HutWorkAction.Build: return "Building the hut";
                default: return unit.IsMoving ? "Walking" : "Idle";
            }
        }
    }
}
