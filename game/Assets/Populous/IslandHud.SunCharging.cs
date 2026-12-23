using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        // Empty permanent spell slots behave the same from the keyboard and
        // the deck. Fixed rewards in the short islands keep their own rules.
        internal void ChooseSpell(IslandSpell spell,bool shortcut=true)
        {
            AimingAdvance=false;
            if(IslandHud.Modern && Sim.IsFourTribeMatch)
            {
                int id=(int)spell;
                if(!SpellOnIsland(id))return;
                if(Sim.OnShores && ShoreRules.ShrineOnly(id) && Sim.SpellShots(id)==0)
                {
                    hud.VisitTotem(id);
                    return;
                }
                bool armed=Targeting && armedSpell==spell;
                bool empty=Sim.SpellShots(id)==0 && !armed;
                if(!Sim.MyShaman.IsAlive || Sim.SkirmishEnded)
                {
                    if(shortcut)PlayButton(ButtonNote.Reject);
                    return;
                }
                if(empty)
                {
                    if(!hud.CanCharge(id))
                    {
                        PlayButton(ButtonNote.Reject);
                        return;
                    }
                    hud.OpenInfernoTab(1);
                    if(shortcut)PlayButton(ButtonNote.Reject);
                    string status=Sim.IsChargingSpell(id)?hud.ChargeStatus(id):"Right-click to start charging";
                    Message($"{IslandHud.SpellTitle(id)}   /   {status}",showInWorld:true);
                    return;
                }
                if(!armed)hud.OpenInfernoTab(1);
                if(shortcut)PlayButton(armed?ButtonNote.Off:ButtonNote.On);
            }
            if(spell==IslandSpell.Lightning)ToggleLightning();
            else if(spell==IslandSpell.LandBridge)ToggleSpell();
            else ToggleSkirmishSpell(spell);
        }
    }

    internal sealed partial class IslandHud
    {
        internal bool CanCharge(int id)=>!(game.Sim.OnShores && ShoreRules.ShrineOnly(id)) && !SingleUse(id) && !BonusLocked(id,game.Sim.SpellShots(id)) &&
            game.Sim.SpellChargeBalance(id).cost>0;

        internal string ChargeStatus(int id)
        {
            var sim=game.Sim;
            var (mana,cost)=sim.SpellChargeBalance(id);
            var rate=sim.SpellChargeRate();
            int share=rate.slots>0?rate.spellBudget/rate.slots:0;
            if(cost<=0 || rate.slots<=0)return "Waiting for mana";
            // Forecast just this charge at the current split. A surge
            // contributes only until its finite reserve runs out.
            int left=cost-mana;
            int payments=0;
            if(sim.OnShores && sim.ShamanRushRemaining>0)
            {
                int bonus=sim.PendingShamanMana.remaining;
                for(int n=sim.ShamanRushRemaining;n>0 && left>0;n--)
                {
                    int pulse=(bonus+n-1)/n;
                    bonus-=pulse;
                    left-=share+pulse/rate.slots;
                    payments++;
                }
            }
            if(left>0)
            {
                if(share<=0)return "Waiting for mana";
                payments+=(left+share-1)/share;
            }
            float turns=4*payments-sim.TickNumber%4-game.RenderTurnFraction;
            int seconds=Mathf.Max(1,Mathf.CeilToInt(turns/CurrentTurnsPerSecond));
            return $"{100*mana/cost}%    ~{seconds/60}:{seconds%60:00}";
        }
    }
}
