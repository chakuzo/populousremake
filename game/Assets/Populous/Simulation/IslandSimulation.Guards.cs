using System;

namespace PopulousRemake
{
    public sealed partial class SimUnit
    {
        internal DwellingSite GuardStation;
        internal int GuardPatrolTurn, GuardPatrolStep;
        internal bool InGuardTower => Sheltered && Residence?.Model==4;
        internal int TowerDeckHeight => !InGuardTower ? 0 : Tribe switch
        {
            Tribe.Blue=>480, Tribe.Dakini=>440, Tribe.Chumara=>432, Tribe.Matak=>500, _=>480
        };
    }

    public sealed partial class IslandSimulation
    {
        private HutPlacementAssessment AssessGuardPost(int x,int z)
        {
            x=GridRoutes.Wrap(x,world.Size); z=GridRoutes.Wrap(z,world.Size);
            var reason=FoundationGround(x,z,false);
            if (GridRoutes.WalkHeight(world,x,z)<=world.WaterHeight+1) reason=HutPlacementReason.Water;
            if (world.Buildings.Contains(x,z) || ReservedForPlan(x,z)) reason|=HutPlacementReason.Occupied;
            return new HutPlacementAssessment(reason==HutPlacementReason.None ? 0 : 1<<4,reason);
        }

        private DwellingSite PlaceGuardPost(Tribe tribe,int x,int z)
        {
            var marker=new TrainingHut(world,GridRoutes.Wrap(x,world.Size),GridRoutes.Wrap(z,world.Size),0,TickNumber,0);
            marker.Stage=4;
            var site=new DwellingSite(tribe,17,marker) { CompletedTurn=TickNumber };
            RegisterSettlement(site);
            return site;
        }

        internal bool RemoveGuardPost(DwellingSite site)
        {
            if (site?.IsGuardPost!=true || site.Tribe!=Commander || !UnregisterSettlement(site)) return false;
            void Release(SimUnit person)
            {
                if (person.GuardStation!=site) return;
                person.GuardStation=null;
                person.EscortStepping=false;
                if (!person.HasAttackOrder) person.Stop();
            }
            Release(Leader);
            foreach (var person in Followers) Release(person);
            return true;
        }

        private bool CanUseSettlement(SimUnit person,DwellingSite site) => person!=null && !SkirmishEnded &&
            person.IsAlive && !person.IsAirborne && !person.InCombat && person.Boat==null &&
            person.Tribe==site.Tribe && InRoster(person) && !CommittedToEncounter(person);

        private bool CanAssignGuard(SimUnit person,DwellingSite site) => CanUseSettlement(person,site) && !person.IsGhost;

        private bool OrderEnterTower(SimUnit person,DwellingSite tower)
        {
            if (!CanAssignGuard(person,tower)) return false;
            if (person.Residence==tower) return true;
            if (tower.Occupants.Count>0) return false;
            PrepareHutOrder(person,tower.Construction);
            person.Residence=tower;
            tower.Occupants.Add(person);
            Work(person,HutWorkAction.WalkToBuild);
            return true;
        }

        internal bool OrderExitTower(SimUnit person)
        {
            if (person?.Residence?.Model!=4) return false;
            ClearCurrentOrder(person);
            person.Stop();
            return true;
        }

        private bool OrderGuardPost(SimUnit person,DwellingSite post)
        {
            if (!CanAssignGuard(person,post)) return false;
            ClearCurrentOrder(person);
            person.GuardStation=post;
            // Stagger a group arriving from one direction around the fire.
            int count=Shaman.GuardStation==post ? 1 : 0;
            foreach(var other in braves)if(other!=person && other.GuardStation==post)count++;
            foreach(var other in enemies)if(other!=person && other.GuardStation==post)count++;
            person.GuardPatrolStep=(int)Math.Round(Math.Atan2(GridRoutes.Delta(post.X,person.X,world.Size),
                GridRoutes.Delta(post.Z,person.Z,world.Size))*1024/Math.PI)+count*782;
            SetMoveGoal(person,post.X,post.Z);
            return true;
        }

        private SimUnit SentryTarget(SimUnit guard,float radius,bool towerVolley=false,bool followersOnly=false,bool groundVolley=false,DwellingSite houseWatch=null)
        {
            SimUnit nearest=null;
            bool embarked=guard.Boat!=null;
            float best=embarked || towerVolley || groundVolley || houseWatch!=null ? float.MaxValue : radius*radius;
            void Consider(SimUnit person)
            {
                if (!person.IsAlive || (followersOnly && person.Role==UnitRole.Shaman) || person.IsDisguised || Allied(person.Tribe,guard.Tribe) ||
                    person.ListeningTo!=null && Allied(person.ListeningTo.Tribe,guard.Tribe) ||
                    person.IsInsideHut || person.IsInvisible || (!embarked && !towerVolley && !groundVolley && person.Boat!=null)) return;
                if ((towerVolley || groundVolley || houseWatch!=null) && person.IsDrowning) return;
                if (houseWatch!=null && (person.BuildingTarget==houseWatch.Walls || person.IsAirborne)) return;
                if (groundVolley && (person.IsAirborne || !CanFireFromGround(guard,person.X,person.Z,(int)(person.Boat?.PassengerHeight ?? person.AirHeight)))) return;
                if (embarked && guard.Boat.IsBalloon)
                {
                    if (!CanFireFromBasket(guard,person)) return;
                }
                else if ((embarked || towerVolley || houseWatch!=null) && !InSightSquare(guard,person,radius)) return;
                if (towerVolley && !SentryHasClearShot(guard,person.X,person.Z,(int)(person.Boat?.PassengerHeight ?? person.AirHeight))) return;
                float d=DistanceSquared(guard,person);
                if ((towerVolley || groundVolley) && nearest!=null && nearest.HasSpecialAttacker!=person.HasSpecialAttacker)
                {
                    if (person.HasSpecialAttacker) return;
                }
                else if (d>best) return;
                nearest=person; best=d;
            }
            Consider(Shaman);
            foreach (var ally in braves) Consider(ally);
            foreach (var rival in enemies) Consider(rival);
            return nearest;
        }

        private bool SentryHasClearShot(SimUnit guard,float x,float z,int lift=0)
        {
            float dx=GridRoutes.Delta(guard.X,x,world.Size),dz=GridRoutes.Delta(guard.Z,z,world.Size);
            int origin=TerrainSurface.SpellAltitude(world,guard.X,guard.Z);
            if(OnShores)origin+=guard.TowerDeckHeight;
            return VolleyLineClear(guard.X,guard.Z,dx,dz,origin,lift);
        }

        private bool TryAutomaticVolley(SimUnit guard,DwellingSite tower)
        {
            bool ground=tower==null;
            float radius=ground ? GroundVolleyRange(guard) : TowerVolleyRadius(tower);
            var person=SentryTarget(guard,radius,towerVolley:!ground,groundVolley:ground);
            if (person!=null)
            {
                if (ground && !guard.Sheltered)
                {
                    guard.BuildingTarget=null;
                    guard.AttackTarget=person;
                    guard.Stop();
                }
                Face(guard,person.X,person.Z);
                ReleaseVolley(guard,person,null);
                return true;
            }
            DakiniBuilding target=null;
            float nearest=float.MaxValue;
            foreach (var roof in raisedBuildings)
            {
                if (roof.Destroyed || Allied(roof.Owner,guard.Tribe)) continue;
                var aim=roof.ShotTarget;
                if (ground ? !CanFireFromGround(guard,aim.x,aim.z) : !InSightSquare(guard,aim.x,aim.z,radius)) continue;
                float distance=CellDistance(guard.X,guard.Z,aim.x,aim.z);
                if (target!=null && target.HasSpecialAttacker!=roof.HasSpecialAttacker)
                {
                    if (roof.HasSpecialAttacker) continue;
                }
                else if (distance>=nearest) continue;
                if (!ground && !SentryHasClearShot(guard,aim.x,aim.z)) continue;
                target=roof;
                nearest=distance;
            }
            if (target==null) return false;
            if (ground && !guard.Sheltered)
            {
                guard.AttackTarget=null;
                guard.BuildingTarget=target;
                guard.Stop();
            }
            var spot=target.ShotTarget;
            Face(guard,spot.x,spot.z);
            ReleaseVolley(guard,null,null,target);
            return true;
        }

        internal event Action<DwellingSite> GuardTowerAlarm;
        private DwellingSite ringingTower;
        private int bellTurn=-64, remainingBells;
        internal DwellingSite RingingTower => ringingTower!=null && TickNumber-bellTurn<32 &&
            dwellings.Contains(ringingTower) ? ringingTower : null;

        private int TowerSentryRadius(DwellingSite tower,UnitRole role)
        {
            int basis=role switch { UnitRole.Warrior or UnitRole.Firewarrior=>8, UnitRole.Spy=>10, _=>5 };
            int height=TerrainSurface.SpellAltitude(world,tower.X,tower.Z);
            return basis+basis*Math.Max(0,height)/2048;
        }

        private int TowerVolleyRadius(DwellingSite tower)
        {
            int height=TerrainSurface.SpellAltitude(world,tower.X,tower.Z);
            // Living targets crossed the edge of the square at heights 256, 384, 640 and 896.
            return 6+VolleyElevationBonus(height);
        }

        private bool InsideSentryArea(SimUnit person,int x,int z,int radius)
        {
            int dx=(int)GridRoutes.Delta(x,GridRoutes.Nearest(person.X,world.Size),world.Size);
            int dz=(int)GridRoutes.Delta(z,GridRoutes.Nearest(person.Z,world.Size),world.Size);
            return dx*dx+dz*dz<(radius+1)*(radius+1);
        }

        private bool SpotsIntruder(DwellingSite tower)
        {
            if (tower.Tribe!=Viewer || tower.Garrison is not {} guard) return false;
            int radius=TowerSentryRadius(tower,guard.Role);
            foreach (var visitor in OtherPeople)
            {
                if (visitor.IsAlive && !visitor.IsDrowning && !visitor.IsInsideHut && !visitor.IsInvisible &&
                    !Allied(visitor.Tribe,tower.Tribe) && !visitor.IsDisguised && InsideSentryArea(visitor,tower.X,tower.Z,radius)) return true;
            }
            return false;
        }

        private void AdvanceTowerAlarms()
        {
            if ((TickNumber&31)!=0) return;
            if (remainingBells==0 || !dwellings.Contains(ringingTower))
            {
                ringingTower=null;
                foreach (var site in dwellings)
                    if (SpotsIntruder(site)) { ringingTower=site; break; }
                if (ringingTower==null) { remainingBells=0; return; }
                // A single sighting in a 24-turn visit produced three 32-turn calls.
                remainingBells=3;
            }
            remainingBells--;
            bellTurn=TickNumber;
            GuardTowerAlarm?.Invoke(ringingTower);
        }

        private void AdvanceGuardTower(DwellingSite tower)
        {
            var guard=tower.Garrison;
            if (guard==null)
            {
                if (!OnShores && computerOpenings!=null && tower.Tribe!=Tribe.Blue && tower.Occupants.Count==0 &&
                    (TickNumber&31)==0) AssignRivalTower(tower);
                return;
            }
            guard.X=GridRoutes.Wrap(tower.X+.125f,world.Size); guard.Z=tower.Z;
            if (guard.Role is UnitRole.Shaman or UnitRole.Spy or UnitRole.Preacher || (TickNumber&3)!=0) return;
            if (guard.Role==UnitRole.Firewarrior)
            {
                if (TickNumber>=guard.NextFireTurn) TryAutomaticVolley(guard,tower);
                return;
            }
            var target=SentryTarget(guard,guard.Role==UnitRole.Brave ? 2.5f : 3.5f);
            if (target==null || OnShores && target.BuildingTarget==tower.Walls) return;
            OrderExitTower(guard);
            if (OrderTribalAttack(guard,target)) guard.GuardStation=tower;
        }

        private void AssignRivalTower(DwellingSite tower)
        {
            var plan=OpeningFor(tower.Tribe);
            if (plan==null || plan.LastAttack) return;
            if (IsSpellDefenceTower(plan,tower))
            {
                if (plan.Assaulting || plan.AlarmMarchTurn>=0) return;
                OrderTowerSpecialist(tower,UnitRole.Shaman);
                return;
            }
            if (tower.FrontierIndex>=0) return;
            UnitRole role=tower.Tribe==Tribe.Chumara ? UnitRole.Firewarrior : UnitRole.Preacher;
            int earliest=tower.Tribe==Tribe.Dakini ? 3032 : tower.Tribe==Tribe.Chumara ? 3208 : 3216;
            if (TickNumber<earliest) return;
            OrderTowerSpecialist(tower,role);
        }

        private void OrderTowerSpecialist(DwellingSite tower,UnitRole role,bool replaceGuard=false)
        {
            SimUnit nearest=null;
            float best=float.MaxValue;
            foreach (var unit in enemies)
            {
                if (unit.Role!=role || !CanAssignGuard(unit,tower) || unit.HutOrder!=null || unit.IsInsideHut ||
                    unit.HasAttackOrder || unit.GuardStation!=null || unit.GuardedShaman!=null || unit.ListeningTo!=null) continue;
                float d=CellDistance(unit.X,unit.Z,tower.X,tower.Z);
                if (d>=best || !CanReachCell(unit,tower.Construction.ApproachX,tower.Construction.ApproachZ)) continue;
                nearest=unit; best=d;
            }
            if (nearest==null) return;
            if (replaceGuard && tower.Garrison is {} current) OrderExitTower(current);
            OrderEnterTower(nearest,tower);
        }

        private void AdvanceGuardOrder(SimUnit guard)
        {
            var site=guard.GuardStation;
            if(site?.IsGuardPost==true)guard.EscortStepping=false;
            else if((TickNumber&7)!=0)return;
            if (guard.SermonStart>=0 || guard.HasAttackOrder || guard.InCombat || guard.IsAirborne || guard.IsInsideHut ||
                guard.OrderSuspended || ResumeAfterPanic && guard.GroundShoved) return;
            if (site==null)
            {
                if (guard.IsAlive && guard.CommandList is { Patrol:false } commands && commands.Current.Action==FollowerAction.Patrol)
                    AdvanceGuardArea(guard,commands.Current.X,commands.Current.Z);
                return;
            }
            if (!guard.IsAlive || guard.Tribe!=site.Tribe || !dwellings.Contains(site))
            {
                guard.GuardStation=null;
                return;
            }
            if (site.Model==4)
            {
                if (site.Occupants.Count==0) OrderEnterTower(guard,site);
                else guard.GuardStation=null;
                return;
            }
            AdvanceGuardArea(guard,site.X,site.Z);
        }

        private void AdvanceGuardArea(SimUnit guard,int centerX,int centerZ)
        {
            if (CellDistance(guard.X,guard.Z,centerX,centerZ)>4)
            {
                if (!guard.IsMoving) SetMoveGoal(guard,centerX,centerZ);
                return;
            }
            if ((TickNumber&7)==0 && guard.Role!=UnitRole.Preacher && guard.Role!=UnitRole.Shaman &&
                !(OnShores && guard.Role==UnitRole.Firewarrior))
            {
                var site=guard.GuardStation;
                var target=SentryTarget(guard,4);
                if (target!=null && Reachable(guard,target) && OrderTribalAttack(guard,target))
                {
                    guard.GuardStation=site;
                    return;
                }
            }
            if (guard.GuardStation?.IsGuardPost==true)
            {
                if(TickNumber<guard.MarchAfterVolley)return;
                // Follow the circumference in short strides, without stopping at
                // compass points. Omit a blocked sector when a post is by a wall.
                for (int i=0;i<16;i++)
                {
                    guard.GuardPatrolStep=(guard.GuardPatrolStep+(i==0?WatchStep(1):128))&2047;
                    double angle=guard.GuardPatrolStep*(Math.PI/1024);
                    float px=centerX+(float)Math.Sin(angle),pz=centerZ+(float)Math.Cos(angle);
                    int gx=GridRoutes.Nearest(px,world.Size),gz=GridRoutes.Nearest(pz,world.Size);
                    if(!GridRoutes.CanTraverse(world,centerX,centerZ,gx,gz))continue;
                    WalkToGuardPosition(guard,px,pz);
                    return;
                }
                guard.Stop();
                return;
            }
            if (guard.IsMoving || guard.SermonStart>=0 || TickNumber<guard.GuardPatrolTurn) return;
            // A CMD_GUARD_AREA assigned to the post keeps walking inside its local guard area.
            int step=guard.GuardPatrolStep++&3;
            int x=GridRoutes.Wrap(centerX+(step==0 ? 1 : step==2 ? -1 : 0),world.Size);
            int z=GridRoutes.Wrap(centerZ+(step==1 ? 1 : step==3 ? -1 : 0),world.Size);
            guard.GuardPatrolTurn=TickNumber+48;
            if (CanReachCell(guard,x,z)) SetMoveGoal(guard,x,z);
        }
    }
}
