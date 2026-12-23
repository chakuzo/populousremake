using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        // Keep the playfield clear between orders. Show the selected leader's
        // remaining stops while editing the list and briefly after each edit.
        private void DrawQueuedOrders(float w,float h,float scale)
        {
            var keys=Keyboard.current;
            bool editing=keys!=null && (keys.shiftKey.isPressed || keys.ctrlKey.isPressed);
            float age=Time.unscaledTime-game.LastQueueChange;
            if(!editing && age>1.17f)return;
            var p=game.SelectedUnit;
            var list=p.CommandList;
            if(list==null)return;
            var legs=list.Steps;
            int start=list.Current.Guard ? list.StartOfGuardRun(list.Index) : list.Index;
            int length=legs.Length-start;
            float a=editing?1:1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.73f,1.17f,age));
            for(int i=start;i<legs.Length;i++)
            {
                var leg=legs[i];
                if(leg.Action is not (FollowerAction.Walk or FollowerAction.Patrol or FollowerAction.Advance))continue;
                var pt=game.Rig.Camera.WorldToScreenPoint(game.WorldPoint(leg.X,leg.Z));
                if(pt.z<=0)continue;
                var pin=GuiPixel(pt,scale);
                if(pin.x<9 || pin.x>w-9 || pin.y<58 || pin.y>h-199)continue;
                var chip=pin-Vector2.up*24;
                Color ink=leg.Action==FollowerAction.Advance?StrikeRed:leg.Guard?Mana:i==list.Index?CommandGreen:Shine;
                Tint(new Rect(pin.x-1,pin.y-16,2,16),Texture2D.whiteTexture,Fade(Obsidian,.78f*a));
                Tint(new Rect(pin.x-.5f,pin.y-16,1,15),Texture2D.whiteTexture,Fade(ink,a));
                Tint(Centre(chip,22),paint.Disk,Fade(Obsidian,.88f*a));
                Tint(Centre(chip,22),paint.Edge,Fade(ink,a));
                paint.Label(Centre(chip,21),(i-start+1).ToString(),14,Fade(White,a));
            }
            string label=p.Advancing ? "Advance" : list.Patrol ? "Patrol" : list.CanRelease ? "Guard   [N]" : "Orders";
            Rect strip=new(w-177,h-161,162,39);
            Tint(In(strip,-5),paint.Glint,Fade(Obsidian,a));
            Box(strip,Fade(Deep,a*.96f));
            Tint(new Rect(strip.x,strip.y,strip.width,3),paint.Glint,Fade(Shine,a));
            paint.Label(new Rect(strip.x+4,strip.y,99,38),label,15,Fade(White,a));
            paint.Label(new Rect(strip.x+102,strip.y,53,38),$"{length} / 8",16,Fade(Shine,a));
        }
    }
}
