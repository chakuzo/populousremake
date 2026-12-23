using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // Training uses ordinary homes, routes, graduates and prayer rewards.
        // Nothing is replenished after the opening. Saves replay the same camp.
        private void StartPracticeCamps(EightShores map)
        {
            for(int i=0;i<TribeSlots;i++)
            {
                if(!Shores[i].Active)continue;
                var tribe=(Tribe)i;
                using var authority=As(tribe);
                int start=Shores[i].Start;
                var home=Shores.Map.Camp(start);
                // Leave a clear exit facing the water for boat building.
                void Raise(int model,int across,int inland)
                {
                    var anchor=Shores.Map.Camp(start,across,inland);
                    var site=PracticePlot(map,tribe,anchor,home,model);
                    var hut=site.Construction;
                    for(int p=0;p<hut.Graders.Length;p++)
                        if((hut.Ground.points&(1UL<<p))!=0)
                            world.SetHeight(hut.PointX(p,world.Size),hut.PointZ(p,world.Size),hut.GradingTarget(p));
                    // Keep the eaves free of overhanging trees. Regrowth will
                    // search for a free cell outside occupied ground as usual.
                    foreach(var tree in woodSources)
                    {
                        if(Math.Abs(tree.X-site.X)>3 || Math.Abs(tree.Z-site.Z)>3)continue;
                        bool overlap=false;
                        BuildingPlots.VisitFootprint(model,hut.Orientation,(dx,dz)=>
                            overlap|=Math.Abs(tree.X-site.X-dx)<=1 && Math.Abs(tree.Z-site.Z-dz)<=1);
                        if(!overlap)continue;
                        tree.Wood=0;
                        tree.SaplingTurn=2500;
                    }
                    hut.Wood=hut.RequiredWood;
                    hut.Stage=4;
                    hut.FoundationReadyTurn=0;
                    world.Buildings.SetOccupied(hut.X,hut.Z,hut.ApproachX,hut.ApproachZ,true,model,hut.Orientation);
                    MarkSpellTerritory(site,true);
                }

                Raise(5,0,6);
                Raise(8,-6,0);
                Raise(7,6,0);
                Raise(1,-5,-5);
                Raise(1,5,-5);
                Raise(1,-5,5);
                Raise(6,5,5);
                Raise(4,0,-5);
            }
            // Finish all the roofs through the regular construction path so
            // residents, attacks, job queues and building groups can use them.
            AdvanceDwellings();
            foreach(var site in dwellings)
            {
                using var authority=As(site.Tribe);
                var hut=site.Construction;
                var role=site.TrainingRole ?? (site.IsHouse ? UnitRole.Brave : UnitRole.Firewarrior);
                var person=new SimUnit(role,hut.ApproachX,hut.ApproachZ,world.Size,site.Tribe,this);
                person.SetLife(RollFollowerLife(role));
                AddSettlementPerson(person);
                Face(person,Leader.X,Leader.Z);
                if(site.IsHouse || site.Model==4)OrderEnterDwelling(person,site);
            }
            foreach(var entry in PermanentSpellCosts)
                if(ShoreRules.ShrineOnly(entry.model))
                {
                    Shrine(entry.model).StartClaimed(Tribe.Blue);
                    Shrine(entry.model).StartRest(TickNumber);
                    GrantHeadShot(entry.model);
                }
                else ChangeSpellShots(entry.model,entry.cap-SpellShots(entry.model));
            GrantHeadShot(18);
            GrantHeadShot(20);
            GrantHeadShot(21);
        }

        private DwellingSite PracticePlot(EightShores map,Tribe tribe,(int x,int z) anchor,(int x,int z) home,int model)
        {
            int dx=anchor.x-home.x,dz=anchor.z-home.z;
            int facing=Math.Abs(dx)>Math.Abs(dz)?(dx>0?1:3):(dz>0?0:2);
            // Start at the designed plot, moving a few cells if the footprint
            // would trap a wild group or cut off a neighbour's doorway.
            for(int d=0;d<=25;d++)
            for(int z=-5;z<=5;z++)
            for(int x=-5;x<=5;x++)
            {
                if(x*x+z*z!=d)continue;
                int cx=anchor.x+x,cz=anchor.z+z;
                for(int j=0;j<4;j++)
                {
                    int angle=(facing+(j==2?3:j==3?2:j))&3;
                    if(AssessSettlementPlan(tribe,model,cx,cz,angle).BlockedCells!=0)continue;
                    bool taken=false;
                    BuildingPlots.VisitFootprint(model,angle,(u,v)=>taken|=map.Wanderers.Contains((cx+u,cz+v)));
                    if(taken || !KeepsVillageAccess(tribe,model,cx,cz,angle))continue;
                    return CreateSettlementSite(tribe,model,cx,cz,angle);
                }
            }
            throw new InvalidOperationException($"No training plot near {anchor} for building {model}.");
        }
    }
}
