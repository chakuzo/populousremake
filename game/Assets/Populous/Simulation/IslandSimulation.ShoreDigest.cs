using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // Fixed iteration order and raw single-precision coordinates. Never
        // include camera, selection, sound, interpolation or local alarms.
        internal ulong ShoreDigest()
        {
            ulong hash=14695981039346656037UL;
            void Add(int v)=>hash=unchecked((hash^(uint)v)*1099511628211UL);
            void Value(float v)=>Add(BitConverter.SingleToInt32Bits(v));
            void Person(SimUnit p)
            {
                Add((int)p.Tribe);Add((int)p.Role);Add(p.Life);Add(p.MaxLife);
                if(!p.IsAlive)return;
                Value(p.X);Value(p.Z);Value(p.FacingX);Value(p.FacingZ);
                Add(p.GoalX);Add(p.GoalZ);Add(p.RunningPace);Add(p.NextStrike);
                Add((p.HasDestination?1:0)|(p.IsGhost?2:0)|(p.IsAirborne?4:0)|(p.IsDrowning?8:0)|
                    (p.InCombat?16:0)|(p.HoldingGround?32:0)|(p.IsInsideHut?64:0)|(p.IsInvisible?128:0)|
                    (p.GuardedShaman==null?0:p.AwaitShamanReturn?512:256)|(p.AtSchoolFront?1024:0)|(p.SeekingCamp?2048:0));
                Add((int)p.CombatAction);Add(p.StrikeDue);Add(p.Conviction);Add(p.SteadfastUntil);
                Add(p.DoorwayClashTurn);Add((int)p.Relief);
                if (p.Role==UnitRole.Spy)
                {
                    Add((int)p.DisguiseRole);Add((int)p.IntendedRole);Add((int)p.IntendedDisguise);Add(p.DisguiseReady);
                }
                Add((int)p.DisplayTribe);Add(p.CommandList?.Index??-1);Add(p.CommandList?.Steps.Length??0);
                if(p.AfterFight is {} plan)
                {
                    Add((int)p.AfterFightOwner);Add(plan.Gather?1:0);Add(plan.Steps.Length);
                    foreach(var step in plan.Steps){Add((int)step.Action);Add(step.X);Add(step.Z);}
                }
                Add(p.Residence?.Serial??0);Add(p.BuildingTarget?.Settlement?.Serial??0);
                if(p.Role==UnitRole.Preacher){Add(p.SermonStart);Add(p.StaggeredUntil);Add(p.ResumeSermonsAt);}
                Add(p.Conviction);Add(p.NextFireTurn);Add(p.MarchAfterVolley);
                Add((int)p.WorkAction);Add(p.WoodCarrying);Add(p.NearbyWorkUntil);Add(p.VillageIdleTurns);Value(p.AirHeight);
                if(p.SkyTarget!=null)Add(p.SkyTarget.Id);
                if(p.AttackTarget!=null)Add(Orders.UnitId(p.AttackTarget));
            }
            void ShrineState(StoneHead head)
            {
                if(head==null){Add(-1);return;}
                Add(head.Progress);Add(head.PrayingTribes);Add(head.Worshippers);
                Add(head.RewardTurn);Add(head.ReturnTurn);Add(head.SinkDepth);Add((int)head.RewardOwner);
            }
            Add(Shores.Map.Code);Add(Shores.Seed);Add(Shores.OpeningOffset);Add(Shores.Training?1:0);Add(TickNumber);Add(defeatedTribes);Add(WinningSide);
            for(int i=0;i<TribeSlots;i++)
            {
                Add((int)Shores[i].Player);Add(Shores[i].Team);Add(Shores[i].Start);Add(Shores[i].Clan);
                if(!Shores[i].Active)continue;
                Add((int)StewardOf((Tribe)i));
                stewards[i]?.IncludeDecisions(Add);
                var b=books[i];
                Add(b.Charging);Add(b.Age);Add((int)b.Phase);Add(b.Approach?.Model??0);
                Add(i==0?shamanReturnTurn:tribalReturn[i]);Add(shamanAwards[i].Amount);Add(shamanAwards[i].Pulses);Add(shamanAwards[i].FirstPayment);
                for(int j=2;j<b.Ready.Length;j++)
                {
                    Add(b.Ready[j]);Add(b.Reserved[j]);Add(b.Gifts[j]);Add(b.Mana[j]);
                }
            }
            Person(Shaman);
            Add(braves.Count);foreach(var p in braves)Person(p);
            Add(enemies.Count);foreach(var p in enemies)Person(p);
            foreach(var p in wildmen){Add(p.Body.Life);Value(p.X);Value(p.Z);}
            Add(settlementSerial);
            foreach(var site in dwellings)
            {
                Add(site.Serial);Add((int)site.Tribe);Add(site.Model);Add(site.X);Add(site.Z);
                Add(site.Stage);Add(site.Orientation);Add(site.Wood);Add(site.Occupants.Count);
                Add(site.WorkerCount);Add(site.Growth);Add(site.Walls?.Damage??0);
                if(site.IsHouse)
                {
                    Add(site.Construction.ApproachX);Add(site.Construction.ApproachZ);
                    Add(site.Construction.SealedHouse?1:0);
                }
                Add(site.RepairDelay);Add(site.RepairLossTurn);
                Add(site.Construction.TrainingMana);Add(site.Construction.QueuedCount);
                Add(site.Construction.RallyToShaman ? -2 : site.Construction.RallyPoint?.x??-1);
                Add(site.Construction.RallyPoint?.z??-1);
            }
            foreach(var boat in boats)
            {
                Add((int)boat.Tribe);Add(boat.Life);Add(boat.Passengers.Count);
                Value(boat.X);Value(boat.Z);Value(boat.AirHeight);
                foreach(var p in boat.Passengers) { Add(Orders.UnitId(p)); Add(p.VehicleSeat); }
                Add(boat.Landing.Count);
                foreach(var p in boat.Landing) Add(Orders.UnitId(p));
                Add(boat.Route==null?-1:VoyageDestination(boat));
                Add(Orders.UnitId(boat.Pickup));
                if(boat.Landing.Count>0){Add(boat.InlandX);Add(boat.InlandZ);Add(boat.BeachX);Add(boat.BeachZ);}
            }
            foreach(var wood in woodSources)
            {
                Add(wood.X);Add(wood.Z);Add(wood.Wood);Add(wood.Reserved);Add(wood.BurnTurn);
            }
            foreach(var angel in angels)
            {
                Add(angel.Id);Value(angel.X);Value(angel.Z);Value(angel.Altitude);Add(angel.Life);Add(angel.Facing);
                Add((int)angel.Hunt.Current);Add(angel.Hunt.Since);Add(angel.Kills);Add(angel.CapturedAt);
                Add(Orders.UnitId(angel.Target));Add(Orders.UnitId(angel.LastGunner));Add(angel.Rival?.Id??-1);
            }
            Add(blastShots.Count);Add(pendingLightning.Count);Add(hazards.Count);Add(fireDisasters.Count);
            ShrineState(AngelHead);ShrineState(VolcanoHead);
            for(int z=0;z<world.Size;z++)for(int x=0;x<world.Size;x++)Add(world.GetHeight(x,z));
            return hash;
        }

        // A missed inspection or a different boarding plan can affect the
        // next orders long before it produces different unit positions.
        private sealed partial class ShoreSteward
        {
            internal void IncludeDecisions(Action<int> add)
            {
                add(campSlot);add((int)opponent);add(NextDecision);add(opening?1:0);
                add(nextTown);add(nextPlan);add(nextSchool);add(nextPrayer);add(nextRaid);
                add(nextHit);add(nextSpell);add(lastTactic);add(nextRecall);add(nextRefuge);add(lookAgain);
                add(nextRound);add(routeStep);add(nextWatch);add(watchUntil);add(watch?.Serial??-1);
                add(inspections);add(visits.Count);
                foreach(var v in visits)
                {
                    add(sim.Orders.UnitId(v.Visitor));add(v.LastSeen);add(v.Checked?1:0);add(v.Challenge?1:0);
                }
                add(Raids);add(bridging?1:0);add(useShips?1:0);add(nextCrossing);add(nextHarbour);add(airliftUntil);
                add(bridgeTries);add(bridgeSide);add(bridgeSince);
                add(sim.boats.IndexOf(tender));add(pickupUntil);
                add(sim.boats.IndexOf(transport));add(muster);add(firstShip);add(shrineTried);
                add(pilgrims?1:0);add(angelShort);add(volcanoShort);
                add(flotilla.Count);
                foreach(var boat in flotilla)add(sim.boats.IndexOf(boat));
                add(cutOff.Count);
                foreach(var trip in cutOff){add(sim.boats.IndexOf(trip.boat));add(trip.until);}
                foreach(var tribe in seen)
                {
                    add(tribe.People);add(tribe.Warriors);add(tribe.Preachers);add(tribe.Ranged);
                    add(tribe.Houses);add(tribe.Towers);add(tribe.Schools);
                }
            }
        }
    }
}
