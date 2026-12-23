using System;

namespace PopulousRemake
{
    public sealed class StoneHead
    {
        public const int PrayerThreshold = 28;
        public const int RewardDelay = 82;
        // The original display completes a local spell flight in about 26 frames
        // after a six-turn cue. At normal speed and 60 Hz the shot arrives on turn 12.
        internal const int VisibleSpellRewardDelay = 12;
        public const int MaximumCharges = 4;

        private SimUnit[] occupants = new SimUnit[7];
        private bool[] praying = new bool[7];
        private readonly int[] tribeCounts = new int[ShoreRules.Seats];
        internal bool Competitive=>FullStrength>0;
        internal int FullStrength { get; }
        internal int PrayerSeats=>Competitive ? FullStrength : RequiredWorshippers;
        internal bool Contested { get; private set; }
        internal Tribe PrayerLeader { get; private set; }=Tribe.Neutral;
        internal int Attending(Tribe tribe)
        {
            int count=0;
            for(int i=0;i<occupants.Length;i++)if(praying[i] && occupants[i].Tribe==tribe)count++;
            return count;
        }
        private readonly bool faceEast;
        private readonly int repeatThreshold;

        private (int x,int z) Slot(int index)
        {
            if(Competitive)
            {
                // Six kneeling figures fill the front half of a circle. Keep
                // the two centre approaches on distinct navigation cells.
                int places=12,distance=1038;
                while(index>=places){index-=places;places+=4;distance+=382;}
                double spoke=(index/2+.5)*(index%2==0 ? -1 : 1)*(2*Math.PI/places);
                return ((int)Math.Round(distance*Math.Sin(spoke)),(int)Math.Round(-distance*Math.Cos(spoke)));
            }
            // Successive prayer arcs seat 3, 5, 7, 9... people. The original
            // integer angle division and coordinate floor match all 20 measured slots.
            int ring=1;
            while (index>=2*ring+1) { index-=2*ring+1; ring++; }
            int step=(index+1)/2*(index%2==1 ? 1 : -1);
            double angle=(142/ring)*step*Math.PI/1024;
            int radius=192+256*ring;
            int x=(int)Math.Floor(radius*Math.Sin(angle)),z=(int)Math.Floor(-radius*Math.Cos(angle));
            return faceEast ? (z,-x) : (x,z);
        }
        private int nextPrayerTick;
        private int rewardTurn = -1;
        private int activatedTurn;
        internal bool UseVisibleAwardTiming { get; set; }
        private int releaseTurn = -1;
        public int X { get; }
        public int Z { get; }
        public int Threshold { get; private set; }
        public int RequiredWorshippers { get; }
        // Unlimited heads have no occurrence counter.
        public int? RemainingActivations { get; private set; }
        public bool Depleted => RemainingActivations == 0;
        public int SinkDepth { get; private set; }
        public bool Removed => SinkDepth >= 600;
        internal int ReturnTurn {get; private set;} = -1;
        internal void StartRest(int turn) => ReturnTurn=turn+IslandSimulation.TotemRestTurns;

        internal bool Renew(int turn)
        {
            if(ReturnTurn<0 || turn<ReturnTurn)return false;
            ReturnTurn=rewardTurn=releaseTurn=-1;
            RemainingActivations=1;
            PrayerLeader=RewardOwner=Tribe.Neutral;
            Worshippers=Progress=SinkDepth=0;
            Contested=false;
            nextPrayerTick=turn;
            return true;
        }
        public int Progress { get; private set; }
        public int Worshippers { get; private set; }
        internal Tribe RewardOwner { get; private set; }
        public bool RewardPending => rewardTurn >= 0;
        internal int RewardTurn => rewardTurn;
        internal int? DiscoveryTurn => RewardPending ? activatedTurn : (int?)null;

        internal StoneHead(int x, int z, int threshold = PrayerThreshold, int? activations = null,
                           int requiredWorshippers = 1, bool faceEast = false, int reactivation = 1, int fullStrength = 0)
        {
            X = x;
            Z = z;
            FullStrength=fullStrength;
            int fullRate = Competitive ? FullStrength : requiredWorshippers * requiredWorshippers;
            Threshold = threshold * fullRate;
            repeatThreshold = (threshold + reactivation / 4) * fullRate;
            this.faceEast=faceEast;
            RequiredWorshippers = requiredWorshippers;
            RemainingActivations = activations;
        }

        public bool HasOrder(SimUnit unit) => unit != null && Array.IndexOf(occupants, unit) >= 0;
        public bool IsPraying(SimUnit unit)
        {
            if (unit == null) return false;
            int i = Array.IndexOf(occupants, unit);
            return i >= 0 && praying[i];
        }

        internal int PrayingTribes
        {
            get
            {
                int mask=0;
                for (int i=0;i<occupants.Length;i++)
                    if (praying[i]) mask|=1<<(int)occupants[i].Tribe;
                return mask;
            }
        }

        // Keep our own followers first for selection, then add allied voices.
        internal void GetPrayerSide(System.Collections.Generic.List<SimUnit> people,IslandSimulation sim)
        {
            people.Clear();
            for(int i=0;i<occupants.Length;i++)
                if(praying[i] && occupants[i].Tribe==sim.Viewer)people.Add(occupants[i]);
            if(!Competitive)return;
            for(int i=0;i<occupants.Length;i++)
                if(praying[i] && occupants[i].Tribe!=sim.Viewer && sim.Allied(sim.Viewer,occupants[i].Tribe))
                    people.Add(occupants[i]);
        }

        internal void GetLocalWorshippers(System.Collections.Generic.List<SimUnit> people,Tribe viewer=Tribe.Blue)
        {
            people.Clear();
            for (int i=0;i<occupants.Length && people.Count<PrayerSeats;i++)
                if (praying[i] && occupants[i].Tribe==viewer) people.Add(occupants[i]);
        }

        internal bool Order(IslandSimulation sim, SimUnit unit)
        {
            if (unit==null || !sim.ActiveTribe(unit.Tribe) || Depleted ||
                Competitive && sim.HoldsReward(unit.Tribe,this)) return false;
            if (HasOrder(unit)) return true;
            if(Competitive)
            {
                int reserved=0;
                foreach(var other in occupants)
                    if(other is {IsAlive:true} && sim.Allied(unit.Tribe,other.Tribe) && ++reserved>=FullStrength)
                        return false;
            }
            int i = Array.IndexOf(occupants, null);
            if (i<0)
            {
                i=occupants.Length;
                Array.Resize(ref occupants,i*2);
                Array.Resize(ref praying,i*2);
            }
            var slot=Slot(i);
            float x = X + slot.x / 512f, z = Z + slot.z / 512f;
            if (!sim.MoveToWorshipSlot(unit, (int)Math.Floor(x + .5f), (int)Math.Floor(z + .5f))) return false;
            occupants[i] = unit;
            return true;
        }

        internal void StartClaimed(Tribe owner)
        {
            RewardOwner=owner;
            Retire();
        }

        internal void Retire()
        {
            Array.Clear(occupants,0,occupants.Length);
            Array.Clear(praying,0,praying.Length);
            Worshippers=Progress=0;
            ReturnTurn=rewardTurn=releaseTurn=-1;
            RemainingActivations=0;
            SinkDepth=600;
        }

        internal void Cancel(SimUnit unit)
        {
            int i = Array.IndexOf(occupants, unit);
            if (i < 0) return;
            occupants[i] = null;
            if (praying[i]) Worshippers--;
            praying[i] = false;
        }

        internal bool Tick(int turn, int worldSize,IslandSimulation sim=null)
        {
            bool grant = turn == rewardTurn;
            if (grant) rewardTurn = -1;
            if (Depleted)
            {
                // Rise during the final four seconds. Orders become valid
                // only when the head is back at its original height.
                SinkDepth = ReturnTurn>0 && ReturnTurn-turn<=36 ?
                    Math.Max(0,(ReturnTurn-turn)*600/36) : Math.Min(600,SinkDepth+3);
                // The native trigger disappears on activation. The people complete
                // their prayer command the following turn, before discovery arrives.
                if (turn == releaseTurn)
                {
                    for (int i = 0; i < occupants.Length; i++)
                    {
                        occupants[i]?.Stop();
                        occupants[i] = null;
                        praying[i] = false;
                    }
                    Worshippers = 0;
                }
                return grant;
            }
            for (int i = 0; i < occupants.Length; i++)
            {
                var unit = occupants[i];
                if (unit!=null && (!unit.IsAlive || unit.HasAttackOrder || unit.SermonStart>=0 || unit.ListeningTo!=null || unit.InCombat || unit.IsAirborne || unit.GroundShoved || unit.IsDrowning || unit.IsPanicking))
                {
                    if (praying[i]) Worshippers--;
                    praying[i] = false;
                    continue;
                }
                if (unit == null || unit.HasDestination || praying[i]) continue;
                var slot=Slot(i);
                float x = X + slot.x / 512f, z = Z + slot.z / 512f;
                float dx = GridRoutes.Delta(unit.X, x, worldSize), dz = GridRoutes.Delta(unit.Z, z, worldSize);
                float distance = (float)Math.Sqrt(dx * dx + dz * dz);
                float step = (unit.Role == UnitRole.Shaman ? 64.5f : 78f) / 512f;
                if (distance > step)
                {
                    unit.FacingX = dx / distance;
                    unit.FacingZ = dz / distance;
                    unit.X = GridRoutes.Wrap(unit.X + unit.FacingX * step, worldSize);
                    unit.Z = GridRoutes.Wrap(unit.Z + unit.FacingZ * step, worldSize);
                    continue;
                }
                unit.X = GridRoutes.Wrap(x, worldSize);
                unit.Z = GridRoutes.Wrap(z, worldSize);
                float radius = (float)Math.Sqrt(slot.x * slot.x + slot.z * slot.z);
                unit.FacingX = -slot.x / radius;
                unit.FacingZ = -slot.z / radius;
                praying[i] = true;
                Worshippers++;
            }
            if (turn >= nextPrayerTick)
            {
                if (Worshippers>0)
                {
                    Array.Clear(tribeCounts,0,tribeCounts.Length);
                    for (int i=0;i<occupants.Length;i++) if(praying[i]) tribeCounts[(int)occupants[i].Tribe]++;
                    int leader=0;
                    for (int i=1;i<tribeCounts.Length;i++) if(tribeCounts[i]>tribeCounts[leader]) leader=i;
                    int strength=RequiredWorshippers*RequiredWorshippers;
                    if(Competitive)
                    {
                        // Allies can supply the three voices together. The largest
                        // contingent earns the single charge. Ties go to the first
                        // occupied slot, independent of player number.
                        for(int i=0;i<occupants.Length;i++)
                            if(praying[i] && tribeCounts[(int)occupants[i].Tribe]==tribeCounts[leader])
                            { leader=(int)occupants[i].Tribe; break; }
                        Contested=sim?.ShrineOpposed(this,(Tribe)leader)==true;
                        int voices=tribeCounts[leader];
                        for(int i=0;i<tribeCounts.Length;i++)
                        {
                            if(i==leader || tribeCounts[i]==0)continue;
                            if(sim?.Allied((Tribe)i,(Tribe)leader)==true)voices+=tribeCounts[i];
                            else Contested=true;
                        }
                        if(Contested || voices<RequiredWorshippers)
                        {
                            nextPrayerTick=turn+4;
                            if(!Contested)Progress=Math.Max(0,Progress-FullStrength);
                            return grant;
                        }
                        // A rival cannot inherit the previous tribe's progress.
                        if(PrayerLeader!=Tribe.Neutral && (Tribe)leader!=PrayerLeader &&
                            sim?.Allied(PrayerLeader,(Tribe)leader)!=true)Progress=0;
                        PrayerLeader=(Tribe)leader;
                        strength=Math.Min(FullStrength,voices);
                    }
                    int missing = Competitive ? 0 : Math.Max(0, RequiredWorshippers - tribeCounts[leader]);
                    int divisor = (1 + missing) * (1 + missing);
                    Progress += strength / divisor;
                    if (Progress>=Threshold)
                    {
                        Progress = 0;
                        Threshold = repeatThreshold;
                        RewardOwner=(Tribe)leader;
                        activatedTurn = turn;
                        rewardTurn = turn + (UseVisibleAwardTiming && (Competitive || RewardOwner==Tribe.Blue) ?
                            VisibleSpellRewardDelay : RewardDelay);
                        if (RemainingActivations.HasValue && --RemainingActivations == 0)
                        {
                            SinkDepth = 3;
                            releaseTurn = turn + 1;
                        }
                    }
                }
                else
                {
                    Contested=false;
                    if (Progress>0) Progress=Math.Max(0,Progress-(Competitive ? FullStrength : RequiredWorshippers*RequiredWorshippers));
                }
                nextPrayerTick = turn + 4;
            }
            return grant;
        }
    }
}
