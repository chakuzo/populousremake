using System;

namespace PopulousRemake
{
    public sealed partial class IslandSimulation
    {
        // Spell IDs and per-shot costs read from the EE 4752 Inferno player.
        private static readonly (int model, int cost, int cap, int optimalSeconds)[] PermanentSpellCosts =
            {
                (2,10000,4,30), (3,80000,4,180), (4,90000,3,180), (5,40000,4,45), (6,50000,4,120),
                (7,85000,3,240), (8,400000,2,180), (9,18000,4,60), (10,210000,2,240), (11,100000,3,180),
                (12,70000,4,180), (13,510000,1,300), (14,175000,2,240), (15,125000,3,240), (16,800000,1,300),
                (17,10000,4,300), (19,60000,4,120)
            };
        private int[] spellMana => Book.Mana;
        private int[] headShots => Book.Gifts;
        private int chargingMask { get=>Book.Charging; set=>Book.Charging=value; }
        private int chargingBeforeFocus { get=>Book.BeforeFocus; set=>Book.BeforeFocus=value; }
        internal int LastShamanManaUse => Book.LastAward;
        private readonly ManaAward[] shamanAwards = new ManaAward[4];
        private readonly int[] pupilShares = new int[4];

        private struct ManaAward
        {
            internal int Amount, FirstPayment, Rate, Pulses;
            internal int NextPulse=>Pulses==0 ? 0 : Amount/Pulses+(Amount%Pulses==0 ? 0 : 1);
        }

        // The bar previews the transfer that already exists in the rules.
        // A queued award is separate from the income currently reaching runes.
        internal (int remaining,int firstPayment,int rate) PendingShamanMana
        {
            get
            {
                ref var award=ref shamanAwards[(int)Commander];
                return (award.Amount,award.FirstPayment,OnShores ? award.NextPulse : award.Rate);
            }
        }

        internal const int ShamanRushPulses=12*TicksPerSecond/4;
        internal int ShamanRushRemaining=>shamanAwards[(int)Commander].Pulses;

        private void StartSpellCharging()
        {
            SoulDeparted += TransferShamanMana;
            if(OnShores)books=new SpellBook[TribeSlots];
            for(int i=0;i<books.Length;i++)
            {
                var book=books[i]??=new SpellBook();
                book.Mana=new int[22];
                book.Gifts=new int[22];
                book.Ready[12]=0;
                book.Charging = (1 << 2) | (1 << 17);
            }
        }

        // Optional solo opening. After setup every spell pays, recharges and
        // reaches its cap exactly the same way as in a regular bonus match.
        internal void StartingSpells(bool bonus,bool fullSpellbook)
        {
            if(OnShores || !bonus && !fullSpellbook)return;
            GrantHeadShot(18);
            GrantHeadShot(20);
            GrantHeadShot(21);
            if(fullSpellbook)
                foreach(var entry in PermanentSpellCosts)
                    ChangeSpellShots(entry.model,entry.cap-SpellShots(entry.model));
        }

        internal bool IsChargingSpell(int model) =>
            spellMana != null && model >= 0 && model < spellMana.Length && (chargingMask & (1 << model)) != 0;

        internal bool SetSpellCharging(int model, bool enable)
        {
            if (spellMana == null || SpellCost(model) == 0 || OnShores && ShoreRules.ShrineOnly(model) || SkirmishEnded) return false;
            chargingBeforeFocus = -1;
            if (enable) chargingMask |= 1 << model;
            else chargingMask &= ~(1 << model);
            return true;
        }

        internal bool FocusSpellCharging(int model)
        {
            if (spellMana == null || SpellCost(model) == 0 || OnShores && ShoreRules.ShrineOnly(model) || SkirmishEnded) return false;
            int focus = 1 << model;
            if (chargingMask != focus)
            {
                chargingBeforeFocus = chargingMask;
                chargingMask = focus;
            }
            else if (chargingBeforeFocus >= 0)
            {
                chargingMask = chargingBeforeFocus;
                chargingBeforeFocus = -1;
            }
            return true;
        }

        internal bool SetAllSpellCharging(bool enabled, bool includeGhost)
        {
            if (spellMana == null || SkirmishEnded) return false;
            chargingBeforeFocus = -1;
            chargingMask = 0;
            if (enabled)
                foreach (var spell in PermanentSpellCosts)
                    if ((spell.model != 9 || includeGhost) && (!OnShores || !ShoreRules.ShrineOnly(spell.model)))
                        chargingMask |= 1 << spell.model;
            return true;
        }

        internal float SpellRecharge(int model)
        {
            var (mana,cost)=SpellChargeBalance(model);
            return cost>0 ? (float)mana/cost : 0;
        }

        internal (int mana,int cost) SpellChargeBalance(int model)
        {
            int cost=OnShores && ShoreRules.ShrineOnly(model) ? 0 : SpellCost(model);
            return (spellMana!=null && cost>0 ? spellMana[model] : 0,cost);
        }

        internal int SpellShots(int model) => (uint)model<Book.Ready.Length ? Book.Ready[model] : 0;

        // Includes the final payment for a successful bridge landing.
        internal event System.Action<Tribe,int> SpellSpent;

        internal bool SpendSpellShot(int model)
        {
            if (SpellShots(model) == 0) return false;
            if (HeadShots(model)>0) headShots[model]--;
            ChangeSpellShots(model, -1);
            SpellSpent?.Invoke(Commander,model);
            return true;
        }

        internal int HeadShots(int model) => headShots!=null && (uint)model<headShots.Length ? headShots[model] : 0;

        // A Stone Head grants ready casts immediately, including spells which this level
        // cannot charge. Awards beyond the usable cap do not reappear after a cast.
        internal void GrantHeadShot(int model)
        {
            if (headShots==null || SkirmishEnded || SpellShots(model)>=SpellCapacity(model)) return;
            headShots[model]++;
            ChangeSpellShots(model,1);
        }

        private static int SpellCost(int model)
        {
            foreach (var spell in PermanentSpellCosts) if (spell.model == model) return spell.cost;
            return 0;
        }

        internal int SpellCapacity(int model)
        {
            if (OnShores && (!Shores.Training && ShoreRules.BonusOnly(model) || !Shores.Map.Totems && ShoreRules.ShrineOnly(model))) return 0;
            if (model==18) return 1;
            if (model==20 || model==21) return 4;
            foreach (var spell in PermanentSpellCosts) if (spell.model == model) return spell.cap;
            return 0;
        }

        private void ChangeSpellShots(int model,int amount) => Book.Ready[model]+=amount;

        private InfernoOpening OpeningFor(Tribe tribe)
        {
            if (computerOpenings!=null)
                foreach (var plan in computerOpenings)
                    if (plan.Owner==tribe) return plan;
            return null;
        }

        private void TransferShamanMana(SimUnit victim)
        {
            if (victim.Role!=UnitRole.Shaman || victim.IsGhost) return;
            // Resolve credit before touching balances. A self-inflicted swamp
            // or an accident leaves the entire mana ledger alone.
            if(victim.FatalAttacker is not Tribe assailant ||
                !ActiveTribe(assailant) || Allied(assailant,victim.Tribe))
            {
                if(!TribeDefeated(victim.Tribe))
                    Report?.Invoke(new IslandReport(IslandEvent.Shaman,TickNumber,victim.Tribe,victim.X,victim.Z));
                return;
            }
            int stored=0;
            if (OnShores || victim.Tribe==Tribe.Blue)
            {
                using var authority=As(victim.Tribe);
                // The attacker receives a quarter of the combined balance. The original
                // rounds each rune's deduction separately and leaves its ready casts alone.
                foreach (var spell in PermanentSpellCosts)
                {
                    int amount=spellMana[spell.model];
                    stored+=amount;
                    spellMana[spell.model]-=amount/4;
                }
            }
            else
            {
                var opening=OpeningFor(victim.Tribe);
                if (opening!=null)
                {
                    stored=opening.Mana;
                    opening.Mana-=stored/4;
                }
            }
            // A skirmish kill still costs the victim only a quarter of
            // unfinished charges. Guarantee a useful reward even very early.
            int reward=OnShores ? Math.Max(stored/4,4*SpellCost(2)) : stored/4;
            if(!TribeDefeated(victim.Tribe))
                Report?.Invoke(new IslandReport(IslandEvent.Shaman,TickNumber,victim.Tribe,victim.X,victim.Z,
                    victor:assailant,mana:reward));
            if (reward==0) return;
            ref var award=ref shamanAwards[(int)assailant];
            award.Amount+=reward;
            if (OnShores)
            {
                // Spend the award over twelve seconds of active charging.
                // A second kill tops up the stream without a new delay.
                award.FirstPayment=TickNumber+4-TickNumber%4;
                award.Pulses=ShamanRushPulses;
                return;
            }
            // A short soul flight on the rendered clock. Keep this deterministic
            // even without a display. The 1,000-turn fallback only occurred
            // in the reference runs that never presented a frame.
            award.FirstPayment=TickNumber+11;
            award.Rate=Math.Min(1500,Math.Max(1,award.Amount/24));
        }

        private int CollectShamanMana(Tribe tribe)
        {
            ref var award=ref shamanAwards[(int)tribe];
            if (award.Amount==0 || TickNumber<award.FirstPayment) return 0;
            int payment=Math.Min(award.Amount,award.Rate);
            award.Amount-=payment;
            return payment;
        }

        // Display only. Income and spell spending have no cap at this mark.
        internal const int FullIncomeBar=(30+48*15)*320/256;
        internal static float IncomeGauge(int ordinary)=>Math.Min(1f,Math.Max(0,ordinary)/(float)FullIncomeBar);

        private int TribalIncome(Tribe tribe,bool humanRate=false)
        {
            int raw=0;
            void Count(SimUnit person)
            {
                if (person.Tribe!=tribe || person.IsGhost || (!person.IsAlive && person.SoulStart<=TickNumber)) return;
                if (person.Role==UnitRole.Shaman) raw+=30;
                else if (!EarningWorkMana(person)) raw+=4;
                else raw+=person.Role==UnitRole.Brave ? 15 : 5;
            }
            if (tribe==Tribe.Blue)
            {
                Count(Shaman);
                for (int i=0;i<ActiveBraveCount;i++) Count(braves[i]);
            }
            else foreach (var person in enemies) Count(person);
            return OnShores || humanRate || tribe==Tribe.Blue ? raw*320/256 : raw*128/256;
        }

        // EE distinguishes an active order from incidental contact. An idle balloon
        // passenger and a fighter pulled into melee without an order earn the idle rate.
        private bool EarningWorkMana(SimUnit person)
        {
            if (person.HutOrder!=null || person.ManualTimber || person.GuardedShaman!=null ||
                person.GuardStation!=null || person.Patrol!=null || person.CommandList?.Current.Guard==true ||
                person.BoardingBoat!=null || HasWorshipOrder(person)) return true;
            if (person.HasAttackOrder && !person.DefendingMelee || person.BuildingTarget!=null) return true;
            if (person.SermonStart>=0 && HasSermonAudience(person)) return true;
            if (person.Boat is {} vessel) return person.VehicleSeat==0 && vessel.Route!=null;
            return person.HasDestination && !person.InCombat;
        }

        private (int used,int share) SchoolMana(Tribe tribe,int available,bool reserveForSpells)
        {
            int pupils=0;
            foreach (var site in dwellings)
                if (site.Tribe==tribe && site.Construction.Trainee is { IsGhost:false }) pupils++;
            if (pupils==0) return (0,0);
            int share=(reserveForSpells ? available/2 : available)/pupils;
            int used=0;
            foreach (var site in dwellings)
                if (site.Tribe==tribe && site.Construction.Trainee is { IsGhost:false })
                    used+=Math.Min(share,site.TrainingCost/32);
            return (used,share);
        }

        internal (int income,int slots,int optimal,int spellBudget,int perPupil) SpellChargeRate() =>
            ChargeRate(TribalIncome(Commander));

        private (int income,int slots,int optimal,int spellBudget,int perPupil) ChargeRate(int income)
        {
            int slots=0, largestCost=0, idealSeconds=1;
            foreach (var spell in PermanentSpellCosts)
            {
                if (!IsChargingSpell(spell.model) || SpellShots(spell.model)>=spell.cap) continue;
                slots++;
                if (spell.cost<=largestCost) continue;
                largestCost=spell.cost; idealSeconds=spell.optimalSeconds;
            }
            var school=SchoolMana(Commander,income,slots>0);
            int idealSchool=school.share==0 ? 0 : income/2;
            int optimal=slots==0 ? 0 : largestCost*slots/(3*idealSeconds)+idealSchool;
            return (income,slots,optimal,income-school.used,school.share);
        }

        private void AdvanceSpellCharging()
        {
            if (spellMana == null || SkirmishEnded) return;
            bool incomeTurn=TickNumber==1 || TickNumber%4==0;
            if(OnShores)
            {
                for(int i=0;i<TribeSlots;i++)
                {
                    if(!Shores[i].Active || TribeDefeated((Tribe)i))continue;
                    using var authority=As((Tribe)i);
                    AdvanceBook(incomeTurn);
                }
                return;
            }
            for (int i=1;i<4;i++)
            {
                var tribe=(Tribe)i;
                int available=CollectShamanMana(tribe);
                // All four players receive the human opening allocation before the CPU turns on.
                if (incomeTurn) available+=TribalIncome(tribe,humanRate:TickNumber==1);
                var opening=OpeningFor(tribe);
                if (opening!=null)
                {
                    available+=opening.PendingTreasuryGrant;
                    opening.PendingTreasuryGrant=0;
                }
                var school=available>0 ? SchoolMana(tribe,available,true) : (used:0,share:0);
                pupilShares[i]=school.share;
                if (opening!=null) opening.Mana=Math.Min(1000000,opening.Mana+available-school.used);
            }
            AdvanceBook(incomeTurn);
        }

        private void AdvanceBook(bool incomeTurn)
        {
            int transfer=OnShores ? 0 : CollectShamanMana(Commander);
            int income=transfer;
            if (incomeTurn) income+=TribalIncome(Commander);
            pupilShares[(int)Commander]=0;
            if (income==0 && !(OnShores && incomeTurn && ShamanRushRemaining>0)) return;
            var budget=ChargeRate(income);
            pupilShares[(int)Commander]=budget.perPupil;
            if (transfer>0)
            {
                // A full spellbook with no pupils discards this turn's income.
                // Give the HUD a pulse only for an actual increase in allocation.
                var regular=ChargeRate(income-transfer);
                if (income-budget.spellBudget>regular.income-regular.spellBudget ||
                    budget.slots>0 && budget.spellBudget/budget.slots>regular.spellBudget/budget.slots)
                    Book.LastAward=TickNumber;
            }
            if (budget.slots==0) return;
            int share=((TickNumber==1 ? 30000 : 0)+budget.spellBudget)/budget.slots;
            foreach (var spell in PermanentSpellCosts)
            {
                int shots = SpellShots(spell.model);
                if (!IsChargingSpell(spell.model) || shots >= spell.cap) continue;
                ApplyCharge(spell.model,spell.cost,spell.cap,shots,share);
            }
            if (OnShores && ShamanRushRemaining>0) SpendRush(budget.slots);
        }

        private void ApplyCharge(int model,int cost,int cap,int shots,int share)
        {
            int amount=spellMana[model]+share;
            int gained=Math.Min(cap-shots,amount/cost);
            if (gained!=0) ChangeSpellShots(model,gained);
            spellMana[model]=shots+gained==cap ? 0 : amount-gained*cost;
        }

        private void SpendRush(int slots)
        {
            ref var award=ref shamanAwards[(int)Commander];
            if (TickNumber<award.FirstPayment) return;
            // This part feeds spells only. Keep unspent mana when the
            // book is full or the player switches off all charging.
            int pulse=award.NextPulse, left=pulse;
            while (left>0 && slots>0)
            {
                int count=slots;
                slots=0;
                foreach (var spell in PermanentSpellCosts)
                {
                    if (left==0) break;
                    int model=spell.model,shots=SpellShots(model);
                    if (!IsChargingSpell(model) || shots>=spell.cap) continue;
                    int room=(spell.cap-shots)*spell.cost-spellMana[model];
                    int take=Math.Min(room,(left+count-1)/count);
                    ApplyCharge(model,spell.cost,spell.cap,shots,take);
                    left-=take;
                    count--;
                    if (take<room) slots++;
                }
            }
            if (left==pulse) return;
            Book.LastAward=TickNumber;
            award.Amount-=pulse-left;
            if (award.Amount==0) award.Pulses=0;
            else if (left==0) award.Pulses--;
        }
    }
}
