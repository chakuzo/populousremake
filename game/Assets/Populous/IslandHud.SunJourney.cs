using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private void DrawSunObjective(float w)
        {
            var sim=game.Sim;
            bool captive=sim.MyShaman.Imprisoned;
            var r=new Rect(w*.5f-137,-4,274,43);
            paint.Frieze(new Rect(w*.5f-182,-11,364,56));
            string title=sim.Prison!=null ? captive?"Free your Shaman":"Shaman rescued":
                sim.LivingEnemies+(sim.LivingEnemies==1?" opponent left":" opponents left");
            paint.Label(r,title,18,sim.Prison!=null&&!captive?Life:Shine,TextAnchor.MiddleCenter,true);
            if(sim.Prison!=null)
            {
                Tip(r,captive?"Prison rescue":"Your Shaman is free",captive?"Click to find the captive.":"Click to find your Shaman.");
                if(Click(r))
                {
                    if (captive)game.Rig.Center(sim.Prison.X,sim.Prison.Z);
                    else game.FocusShaman();
                }
            }
            else Tip(r,"Beach landing","Defeat the red villagers. Right-click to attack.");
        }

        private void DrawSunRescue(Rect deck,DakiniBuilding prison)
        {
            Rect crest=new(deck.x+15,deck.y+29,120,120);
            paint.CrestIcon(crest,0,.77f,false);
            if(Click(crest))game.Rig.Center(prison.X,prison.Z);
            Tip(crest,"Find the Shaman","Centre the camera on the prison.");
            float x=deck.x+144,y=deck.y+17;
            float fraction=prison.Durability/(float)Mathf.Max(1,prison.MaxDurability);
            float w=deck.width-161;
            int num=0;
            foreach(var brave in game.Sim.MyPeople)
                if(brave.IsAlive && brave.BuildingTarget==prison)num++;
            string action=num==0 ? "Drag to select Braves. Right-click the prison." :
               num==1 ? "One Brave is breaking the walls." : $"{num} Braves are breaking the walls.";
            paint.Label(new Rect(x,y,w,34),"Break the prison walls",22,Shine,TextAnchor.MiddleLeft,true);
            paint.Label(new Rect(x,y+35,w,32),action,16,White,TextAnchor.MiddleLeft);
            paint.Label(new Rect(x,y+75,w,23),"Wall strength",14,Silver,TextAnchor.MiddleLeft);
            paint.Label(new Rect(x,y+75,w-2,23),$"{Mathf.CeilToInt(fraction*100)}%",15,White,TextAnchor.MiddleRight);
            paint.Bar(new Rect(x,y+103,w,12),fraction,Fire);
        }

        private void JourneyObjective(Rect status)
        {
            var sim=game.Sim;
            var vault=sim.Vault;
            string goal,detail;
            float progress=-1;
            if(game.ShowMiddleIsland)
            {
                goal=game.ReachedDakiniShore?"Dakini shore reached":"Learn the training hut plan";
                detail="Send your Shaman to the Vault";
                if (vault!=null && vault.HasOrder(sim.MyShaman))
                {
                    detail=game.FollowerActivity(0);
                    progress=vault.Progress/(float)vault.Threshold;
                    if (vault.RewardPending)
                    {
                        goal="Training hut discovered";
                        progress=1-(vault.RewardTurn-sim.TickNumber-game.RenderTurnFraction)/StoneHead.RewardDelay;
                    }
                    else if(sim.MyShaman.InCombat)progress=-1;
                }
            }
            else if(game.Crossed)
            {
                goal="Crossing complete";
                detail=game.IsNetworkGuest || game.IsNetworkHost ? "Your tribe crossed together":"Your tribe reached the far shore";
            }
            else if(sim.HasCastLandBridge)
            {
                goal="Cross to the far shore";
                detail="Send a Brave over the bridge";
            }
            else if(sim.LandBridgeCharges>0)
            {
                goal="Bridge the channel";
                detail=game.IsNetworkGuest?"Your ally casts Land Bridge":"Move your Shaman to the near shore";
            }
            else if(sim.Head is StoneHead head)
            {
                goal="Worship at the Stone Head";
                progress=head.Progress/(float)head.Threshold;
                if(head.RewardPending)
                {
                    goal="Land Bridge discovered";
                    detail="Gathering a charge";
                    progress=1-(head.RewardTurn-sim.TickNumber-game.RenderTurnFraction)/StoneHead.RewardDelay;
                }
                else if(head.Worshippers>0) detail="Praying for Land Bridge";
                else
                {
                    detail=game.IsNetworkHost?"Your ally commands the Brave":"Select a Brave. Right-click the head.";
                    if(progress==0)progress=-1;
                }
            }
            else
            {
                goal="Cross the channel";
                detail=game.IsNetworkGuest?"You command the Brave":"You command the Shaman";
            }
            paint.Label(new Rect(status.x,status.y+3,status.width,34),goal,18,Shine,TextAnchor.MiddleCenter,true);
            paint.Label(new Rect(status.x,status.y+38,status.width,31),detail,15,Silver);
            if(progress>=0)paint.Bar(new Rect(status.x+22,status.y+73,status.width-44,7),progress,Mana);
        }
    }
}
