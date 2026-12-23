using System;
using System.Collections.Generic;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal int YellowStrategyStage { get; private set; }
        internal int GreenStrategyStage { get; private set; }
        private bool matakBorderTowerAttacked, matakTowerMarchUsed;
        private const int MatakStrategyLength=6;
        private int matakTowerWait;
        private int matakPrayerDue=-1;

        private int RoleCount(Tribe tribe,UnitRole role) =>
            enemies.FindAll(p=>p.Tribe==tribe && p.Role==role && p.IsAlive && !p.IsGhost).Count;

        private int HullCount(Tribe tribe) => boats.FindAll(b=>b.Tribe==tribe && b.Model==1 && b.Life>0).Count;

        private DwellingSite NavalYard(Tribe tribe) =>
            dwellings.Find(d=>d.Tribe==tribe && d.Model==13 && d.Complete && !d.Dismantling);

        private int NavalRaidHullCount(Tribe tribe) => NavalYard(tribe)==null ? 0 : HullCount(tribe);

        private void ChumaraStrategy(InfernoOpening plan)
        {
            var tribe=plan.Owner;
            int hulls=NavalRaidHullCount(tribe),spies=RoleCount(tribe,UnitRole.Spy);
            switch (YellowStrategyStage)
            {
                case 0:
                    if (spies<=1 || hulls<=1) return;
                    SendSpy(plan,8);
                    break;
                case 1:
                    if (hulls<=4 || plan.Mana<=SpellCost(7) || RoleCount(tribe,UnitRole.Warrior)<=4 ||
                        RoleCount(tribe,UnitRole.Firewarrior)<=8) return;
                    SendSpy(plan,4);
                    Dispatch(plan,4,byBoat:true,shaman:true,spells:new[]{7,3,3});
                    break;
                case 2:
                    if (hulls<=2 || spies<=2) return;
                    SendSpy(plan,8);
                    SendSpy(plan,7);
                    SendSpy(plan,5);
                    break;
                case 3:
                    if (hulls<=2 || spies<=2) return;
                    SendSpy(plan,3);
                    SendSpy(plan,8);
                    int mana=TribePopulation(Tribe.Dakini)>0 && TribePopulation(Tribe.Matak)>0 ? 500000 : 250000;
                    if (plan.Mana>mana) Dispatch(plan,0,byBoat:true,shaman:true,spells:new[]{7,7,3});
                    break;
                case 4:
                    if (hulls>1 && plan.Mana>SpellCost(7))
                        Dispatch(plan,0,byBoat:true,shaman:true,spells:new[]{7,7,7});
                    break;
            }
            YellowStrategyStage=(YellowStrategyStage+1)%6;
        }

        private void SendSpy(InfernoOpening plan,int model) =>
            Dispatch(plan,1,model,byBoat:true,role:UnitRole.Spy);

        private void MatakStrategy(InfernoOpening plan)
        {
            var tribe=plan.Owner;
            var shrine=plan.Marker(13);
            int blue=PeopleInMarker(Tribe.Blue,shrine,7),green=PeopleInMarker(tribe,shrine,7);
            int warriors=RoleCount(tribe,UnitRole.Warrior),fire=RoleCount(tribe,UnitRole.Firewarrior);
            int erosion=SpellCost(10);
            int waited=matakTowerWait;
            matakTowerWait=0;
            if (blue>green && plan.Mana<erosion)
            {
                if (fire>5 && warriors>5)
                {
                    Dispatch(plan,blue,marker:13);
                    matakPrayerDue=TickNumber+4;
                }
                return;
            }
            switch (GreenStrategyStage)
            {
                case 0:
                    if (!matakBorderTowerAttacked && plan.Mana>erosion)
                    {
                        if (fire<=5 || warriors<=5) return;
                        if (dakiniBuildings.Exists(b=>b.Owner==Tribe.Blue && b.Model==4 && !b.Destroyed &&
                            InsideScriptMarker((36,79),3,b.X,b.Z)))
                        {
                            Dispatch(plan,10,marker:42,via:24,shaman:true,spells:new[]{10},borderMuster:true);
                            matakBorderTowerAttacked=true;
                        }
                        else
                        {
                            // Allow a full cycle to watch the border. Only a continuously
                            // staffed and funded force with no tower to attack can switch
                            // to a village march. A visible tower always takes priority.
                            if (warriors<=7) return;
                            matakTowerWait=Math.Min(waited+1,MatakStrategyLength);
                            if (waited<MatakStrategyLength || !Dispatch(plan,10,4,rallyForVillage:true)) return;
                            matakTowerWait=0;
                        }
                    }
                    else
                    {
                        if (warriors<=7) return;
                        Dispatch(plan,10,4,rallyForVillage:true);
                    }
                    matakPrayerDue=TickNumber+4;
                    break;
                case 1:
                    if (warriors<=6 || plan.Mana<=erosion || NavalRaidHullCount(tribe)<=1 || fire<=5) return;
                    Dispatch(plan,3,13,byBoat:true,role:UnitRole.Firewarrior,shaman:true,spells:new[]{10},allowAlternateBuilding:true);
                    Dispatch(plan,10);
                    break;
                case 2:
                    if (FirestormHeadShots(tribe)>0)
                    {
                        if (warriors<=5) return;
                        Dispatch(plan,16,8,marker:green>blue ? -1 : 13,shaman:true,spells:new[]{8});
                        matakPrayerDue=TickNumber+4;
                    }
                    else if (warriors>7 && plan.Mana>erosion)
                    {
                        Dispatch(plan,12,shaman:true,spells:new[]{10});
                        Dispatch(plan,5,againstShaman:true);
                    }
                    else
                    {
                        if (warriors<=7 || fire<=4) return;
                        Dispatch(plan,10,againstShaman:true);
                    }
                    break;
                case 3:
                    if (PeopleInMarker(Tribe.Blue,plan.Marker(12),12)>4 && warriors>6)
                        Dispatch(plan,12,marker:12);
                    else if (!matakTowerMarchUsed && plan.Mana>erosion)
                    {
                        Dispatch(plan,warriors,4,via:28,viaSecond:29,shaman:true,spells:new[]{10});
                        matakTowerMarchUsed=true;
                    }
                    else
                    {
                        if (NavalRaidHullCount(tribe)<=3 || warriors<=10) return;
                        Dispatch(plan,10,byBoat:true,shaman:true,spells:new[]{10,11,3});
                        Dispatch(plan,12);
                    }
                    break;
                case 4:
                    if (PeopleInMarker(Tribe.Dakini,shrine,7)>green && TribePopulation(tribe)>50)
                        Dispatch(plan,8,marker:13,opponent:Tribe.Dakini);
                    break;
                case 5:
                    int surplus=TribePopulation(tribe)-TribePopulation(Tribe.Blue);
                    if (surplus>0 && plan.Mana>erosion)
                    {
                        Dispatch(plan,surplus,4,shaman:true,spells:new[]{10,3,3});
                        matakPrayerDue=TickNumber+4;
                    }
                    break;
            }
            GreenStrategyStage=(GreenStrategyStage+1)%MatakStrategyLength;
        }
    }
}
