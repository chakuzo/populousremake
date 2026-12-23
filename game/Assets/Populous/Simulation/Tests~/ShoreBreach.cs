using System;
using System.Linq;
using PopulousRemake;

internal static partial class ShoreChecks
{
    private static void BreachTower()
    {
        foreach(var trial in new[]{"ranged","guard","leader","sermon","challenge","cancel","interrupted"})
        {
            var (sim,field)=World(new ShoreRules(Roster(2),training:true));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            var tower=sim.Dwellings.Single(d=>d.Model==4 && d.Tribe==Tribe.Blue);
            for(int t=0;t<90;t++)sim.Tick();
            var gate=new ReliefDoor(tower);
            var home=ShoreMap.Classic.Camp(6);
            var guard=trial switch {
                "guard"=>sim.MyPeople.First(p=>p.Role==UnitRole.Warrior),
                "leader"=>sim.Leader,
                "sermon" or "challenge"=>sim.MyPeople.First(p=>p.Role==UnitRole.Preacher),
                _=>tower.Garrison
            };
            if(tower.Garrison!=guard)Check(sim.Orders.ReleaseSettlementOccupant(tower,tower.Garrison),"make room in tower");
            foreach(var p in sim.MyPeople.Append(sim.Leader))
            {
                if(p==guard || p.Sheltered)continue;
                sim.Orders.OrderStop(p);
                (p.X,p.Z)=home;
                sim.Orders.HoldGround(p);
            }
            if(!guard.InGuardTower)
            {
                sim.Orders.OrderStop(guard);
                (guard.X,guard.Z)=(tower.Construction.ApproachX,tower.Construction.ApproachZ);
                Check(sim.Orders.OrderEnterDwelling(guard,tower),"assign sentry");
                for(int t=0;t<45 && guard!=tower.Garrison;t++)sim.Tick();
            }
            Check(tower.Garrison==guard,"sentry missing "+trial);
            sim.SetViewer(Tribe.Dakini);
            var invader=trial=="challenge" ? sim.Leader : sim.MyPeople.First(p=>p.Role==UnitRole.Warrior);
            sim.Orders.OrderStop(invader);
            invader.X=tower.Construction.ApproachX;
            invader.Z=tower.Construction.ApproachZ;
            int wood=tower.Walls.Wood;
            Check(trial=="leader" ? sim.Orders.OrderAttack(invader,guard) : sim.Orders.OrderBuildingAttack(invader,tower.Walls),
                "cannot target occupied tower "+trial);
            int enter=-1,firstOut=-1,lastOut=-1,clash=-1;
            bool seized=false;
            float Along(SimUnit p)=>GridRoutes.Delta(tower.X,p.X,field.Size)*gate.OutX+GridRoutes.Delta(tower.Z,p.Z,field.Size)*gate.OutZ;
            for(int t=0;t<135;t++)
            {
                sim.Tick();
                if(invader.ListeningTo==guard)seized=true;
                if(trial=="sermon")continue;
                if(trial=="cancel" && t==2)
                {
                    Check(sim.Orders.OrderMove(invader,tower.Construction.ApproachX,tower.Construction.ApproachZ),
                        "withdraw before crossing threshold");
                    Check(tower.Garrison==guard && invader.DoorwayClashTurn<0 && !invader.DoorStep,"prematurely removed occupant");
                    break;
                }
                if(invader.DoorwayClashTurn>=0 && enter<0)
                {
                    Check(tower.Garrison==null && guard.DrivenOut && !invader.DrivenOut &&
                        invader.DoorwayClashTurn==guard.DoorwayClashTurn && Math.Abs(Along(invader))<.1f,
                        "actor did not reach the tower interior "+trial);
                    enter=t;
                    if(trial=="interrupted")sim.DamagePerson(invader,invader.Life,attacker:Tribe.Blue);
                }
                if(enter<0)continue;
                if(Along(guard)>.65f && firstOut<0)firstOut=t;
                if(Along(invader)>.65f && lastOut<0)lastOut=t;
                if(guard.InCombat && invader.InCombat && guard.AttackTarget==invader && invader.AttackTarget==guard)
                {
                    clash=t;
                    break;
                }
            }
            if(trial=="sermon")Check(seized && tower.Garrison==guard && !invader.IsAlive && tower.Walls.Wood==wood,"tower sermon");
            else if(trial=="interrupted")Check(enter>=0 && guard.IsAlive && guard.DoorwayClashTurn<0 &&
                (guard.InGuardTower || !field.Buildings.Contains(GridRoutes.Nearest(guard.X,field.Size),GridRoutes.Nearest(guard.Z,field.Size))),
                "survivor trapped inside tower after interruption");
            else if(trial!="cancel")
                Check(enter>=0 && firstOut>=enter+8 && lastOut>firstOut && clash>=lastOut && tower.Walls.Wood==wood &&
                    !guard.InGuardTower && !invader.IsInsideHut && !seized,
                    $"{trial} enter {enter} out {firstOut}/{lastOut} combat {clash}, guard {Along(guard)} invader {Along(invader)} sermon {seized}");
        }
        Console.WriteLine("Occupied tower, conversion, door entry, delayed ejection, exterior melee, cancelled and interrupted breaches passed.");
    }

    private static void BrokenGround()
    {
        foreach(var test in new[]{"slope","split","lift","water","quake"})
        {
            var (sim,field)=World(new ShoreRules(Roster(2),training:true));
            sim.SetSteward(Tribe.Dakini,ShorePlayer.Human);
            var house=sim.Dwellings.First(d=>d.Tribe==Tribe.Blue && d.IsHouse);
            var roof=house.Walls;
            var hut=house.Construction;
            for(int t=0;t<60;t++)sim.Tick();
            for(int i=0;i<hut.Ground.width*hut.Ground.depth;i++)
            {
                if((hut.Ground.points&(1UL<<i))==0)continue;
                int x=hut.PointX(i,field.Size),z=hut.PointZ(i,field.Size);
                bool right=GridRoutes.Delta(house.X,x,field.Size)>=0;
                int h=test switch
                {
                    "lift"=>532,"split"=>right?336:96,"water"=>right?1:85,"slope"=>right?193:140,_=>128
                };
                field.SetHeight(x,z,h);
            }
            if(test!="quake")
            {
                roof.SettleGround(field,sim.TickNumber,out _,checkSupport:true);
                Check((roof.CollapseTurn>0)==(test is "split" or "water"),"footing "+test);
                continue;
            }
            int falls=0;
            sim.FoundationGaveWay+=wall=>{if(wall==roof)falls++;};
            (sim.Shaman.X,sim.Shaman.Z)=(hut.ApproachX,hut.ApproachZ);
            Check(sim.Orders.CastSpell(14,house.X,house.Z),"open fault under house");
            // The seeded fault removes just one row of four out of sixteen
            // foundation points. Mean-height checks used to leave it afloat.
            for(int t=0;t<165;t++)sim.Tick();
            Check(roof.Destroyed && !sim.Dwellings.Contains(house) && roof.LastVisualLossTurn==roof.CollapseTurn &&
                falls==1 && roof.CollapseStage>=0 && !field.Buildings.Contains(house.X,house.Z),
                $"lost footing, falls {falls} turn {roof.CollapseTurn} loss {roof.LastVisualLossTurn}");
        }
        Console.WriteLine("Stable grade and plateau survived. Split and washed-out plots failed. Earthquake released a whole building and cleared its plot once.");
    }
}
