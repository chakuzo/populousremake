using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        internal StoneHead AngelHead { get; private set; }
        internal StoneHead VolcanoHead { get; private set; }
        internal event Action<Tribe,int> ShrineClaimed;
        internal StoneHead Shrine(int model)=>model switch
        {
            EightShores.Angel=>AngelHead, EightShores.Volcano=>VolcanoHead, _=>null
        };
        internal StoneHead StoneAt(WorshipSite site)=>site switch
        {
            WorshipSite.LandBridge=>Head, WorshipSite.Lightning=>LightningHead,
            WorshipSite.Firestorm=>FirestormHead, WorshipSite.Angel=>AngelHead,
            WorshipSite.Volcano=>VolcanoHead, _=>null
        };
        internal static int StoneReward(WorshipSite site)=>site switch
        {
            WorshipSite.LandBridge=>12, WorshipSite.Lightning=>3, WorshipSite.Firestorm=>8,
            WorshipSite.Angel=>EightShores.Angel, WorshipSite.Volcano=>EightShores.Volcano, _=>0
        };
        internal bool HoldsReward(Tribe tribe,StoneHead head)
        {
            if(!OnShores || (uint)tribe>=books.Length || head==null)return false;
            int model=head==AngelHead?EightShores.Angel:head==VolcanoHead?EightShores.Volcano:0;
            return model!=0 && books[(int)tribe].Gifts?[model]>0;
        }

        internal bool Claimed(Tribe tribe,int model) => Shrine(model) is {} head &&
            (HoldsReward(tribe,head) || head.Depleted && !head.RewardPending && head.RewardOwner==tribe);

        internal const int TotemMinimum=3,TotemCapacity=6;
        internal const int TotemRestTurns=8*60*ShoreRules.NormalTurnsPerSecond;
        internal static int TotemPulses(int model)=>TotemMinutes(model)*60*ShoreRules.NormalTurnsPerSecond/4;
        internal static int TotemMinutes(int model)=>model==EightShores.Angel?3:2;

        private void StartShrines()
        {
            if(!Shores.Map.Totems)return;
            StoneHead Monument(int model)
            {
                var p=Shores.Map.Shrine(model);
                int pulses=TotemPulses(model);
                return new StoneHead(p.x,p.z,pulses,1,TotemMinimum,fullStrength:TotemCapacity)
                    { UseVisibleAwardTiming=true };
            }
            AngelHead=Monument(EightShores.Angel);
            VolcanoHead=Monument(EightShores.Volcano);
        }

        private StoneHead ShrineOrder(SimUnit unit)
        {
            if (AngelHead?.HasOrder(unit)==true) return AngelHead;
            if (VolcanoHead?.HasOrder(unit)==true) return VolcanoHead;
            if (FirestormHead?.HasOrder(unit)==true) return FirestormHead;
            return null;
        }

        private bool NearShrine(SimUnit person,StoneHead head,float radius)
        {
            float x=GridRoutes.Delta(head.X,person.X,world.Size),z=GridRoutes.Delta(head.Z,person.Z,world.Size);
            return x*x+z*z<=radius*radius;
        }

        internal bool ShrineOpposed(StoneHead head,Tribe leader)
        {
            bool Threat(SimUnit person) =>
                person.IsAlive && !person.IsGhost && !person.IsDrowning && !person.IsAirborne && person.Boat==null &&
                !person.IsInsideHut && !person.IsInvisible && !person.IsDisguised && person.ListeningTo==null &&
                !Allied(person.Tribe,leader) && NearShrine(person,head,3.7f);
            if (Threat(Shaman)) return true;
            foreach (var p in braves) if (Threat(p)) return true;
            foreach (var p in enemies) if (Threat(p)) return true;
            return false;
        }

        private void ReturnToShrine(SimUnit unit)
        {
            if (unit.InterruptedShrine is not { } head) return;
            if (!unit.IsAlive || head.Depleted || unit.IsInsideHut || unit.Boat!=null || ArmageddonActive)
            {
                unit.InterruptedShrine=null;
                return;
            }
            if (unit.TribalFight!=null || !CanAttend(unit) || unit.ListeningTo!=null || HoldingPlayerCast(unit)) return;
            if (unit.HasAttackOrder)
            {
                if (unit.AttackTarget==null || NearShrine(unit.AttackTarget,head,6f)) return;
                CancelAttack(unit);
                unit.Stop();
            }
            if (unit.SermonStart>=0 && HasSermonAudience(unit)) return;
            unit.InterruptedShrine=null;
            using var authority=As(unit.Tribe);
            head.Order(this,unit);
        }

        private void ResolveShrine(StoneHead head,int model)
        {
            if(head==null)return;
            if(head.Renew(TickNumber) && stewards!=null)
                foreach(var controller in stewards)controller?.RevisitTotem(model);
            if(head.Tick(TickNumber,world.Size,this))
            {
                using var authority=As(head.RewardOwner);
                GrantHeadShot(model);
                head.StartRest(TickNumber);
                ShrineClaimed?.Invoke(head.RewardOwner,model);
                Report?.Invoke(new IslandReport(IslandEvent.Totem,TickNumber,head.RewardOwner,head.X,head.Z,model));
            }
            EmitHeadDiscovery(head);
        }
    }
}
