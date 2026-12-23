using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private readonly SpellKeys draftKeys=new();
        private SystemPage keyParent;
        private int listening=-1,conflict=-1,proposedCode;
        private string keyHint;
        private bool keyWarning;

        private void ShortcutButton(Rect panel)
        {
            if(!SunKey(new Rect(panel.xMax-166,panel.y+26,131,40),"Spell keys",false,true,16))return;
            draftKeys.CopyFrom(game.Shortcuts);
            keyParent=systemPage;
            systemPage=SystemPage.SpellKeys;
            FinishBinding();
        }

        private void FinishBinding(string message=null)
        {
            listening=conflict=-1;
            proposedCode=0;
            keyHint=message;
            keyWarning=false;
        }

        private void LeaveSpellKeys(bool save)
        {
            if(save)
            {
                game.Shortcuts.CopyFrom(draftKeys);
                game.Shortcuts.Save();
            }
            FinishBinding();
            systemPage=keyParent;
        }

        private void ChooseBinding(int id)
        {
            FinishBinding();
            listening=id;
        }

        private void TakeBinding(int code)
        {
            draftKeys.Assign(listening,code);
            string name=SpellTitle(listening);
            FinishBinding(code==0?name+" shortcut cleared.":name+"   /   "+draftKeys.Label(listening));
        }

        private void KeyWarning(string message)
        {
            keyHint=message;
            keyWarning=true;
            game.PlayButton(ButtonNote.Reject);
        }

        // Capture before title, window and gameplay shortcuts. No gameplay
        // action is sent by a key which was meant to edit a binding.
        internal bool CaptureSpellKey(Keyboard keyboard)
        {
            if(systemPage!=SystemPage.SpellKeys)return false;
            if(keyboard==null || !Application.isFocused)
            {
                if(listening>=2)FinishBinding();
                return true;
            }
            if(keyboard.escapeKey.wasPressedThisFrame)
            {
                if(listening>=2)FinishBinding();
                else LeaveSpellKeys(false);
                return true;
            }
            if(listening<2)return true;
            if(keyboard.backspaceKey.wasPressedThisFrame || keyboard.deleteKey.wasPressedThisFrame)
            {
                TakeBinding(0);
                return true;
            }
            if(conflict>=2 && keyboard.enterKey.wasPressedThisFrame)
            {
                TakeBinding(proposedCode);
                return true;
            }
            foreach(var control in keyboard.allKeys)
            {
                if(!control.wasPressedThisFrame)continue;
                var key=control.keyCode;
                if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or
                    Key.LeftAlt or Key.RightAlt or Key.LeftMeta or Key.RightMeta)continue;
                int code=SpellKeys.Chord(key,keyboard.ctrlKey.isPressed,keyboard.shiftKey.isPressed);
                conflict=-1;
                if(!SpellKeys.Available(code) || keyboard.altKey.isPressed ||
                    keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed)
                {
                    KeyWarning("That key is reserved. Try J, Shift + O, Ctrl + K or a number pad key.");
                    break;
                }
                int owner=draftKeys.Owner(code);
                if(owner>=2 && owner!=listening)
                {
                    conflict=owner;
                    proposedCode=code;
                    keyWarning=false;
                    keyHint=draftKeys.Label(owner)+" belongs to "+SpellTitle(owner)+".";
                }
                else TakeBinding(code);
                break;
            }
            return true;
        }

        private void DrawSunBindings(float x,float y)
        {
            var r=SunWindow(x,y,668,707,"Spell keys");
            bool held=draftKeys.OnRelease;
            if(SunKey(new Rect(r.x+38,r.y+89,292,42),"Click to cast",!held,true,17))draftKeys.OnRelease=false;
            if(SunKey(new Rect(r.x+338,r.y+89,292,42),"Release to cast",held,true,17))draftKeys.OnRelease=true;
            string detail=draftKeys.OnRelease?"Hold a spell key to aim. Release to cast. Right-click to cancel.":
                "Press a spell key, then left-click a target. Right-click to cancel.";
            paint.Label(new Rect(r.x+15,r.y+133,638,31),detail,16,Silver);

            const int top=169;
            for(int index=0;index<PrimarySpells.Length;index++)
            {
                int id=PrimarySpells[index];
                var row=new Rect(r.x+27+311*(index/10),r.y+top+40*(index%10),303,39);
                bool pending=listening==id;
                if(pending || Hot(row))Box(row,Tone(0x415176,pending?.65f:.34f));
                else if((index&1)==0)Box(row,Tone(0x263450,.39f));
                var icon=new Rect(row.x+5,row.y+3,33,33);
                SpellPicture(icon,id,1);
                paint.Bevel(icon,Color.white);
                paint.Label(new Rect(row.x+46,row.y,154,39),SpellTitle(id),16,
                    pending?Shine:White,TextAnchor.MiddleLeft);
                var cap=new Rect(row.xMax-101,row.y+2,97,35);
                paint.Plate(cap,Warmth(row,Hot(row)),Pressing(Hot(row)),false,pending);
                paint.Label(cap,pending?"Press key":draftKeys.Label(id)??"\u2014",15,
                    pending?Shine:draftKeys.Has(id)?White:Ash);
                if(Click(row))
                {
                    if(pending)FinishBinding();
                    else ChooseBinding(id);
                }
            }

            float info=r.y+573;
            if(conflict>=2)
            {
                paint.Label(new Rect(r.x+31,info,354,42),keyHint,16,Shine,TextAnchor.MiddleLeft);
                bool swap=listening>=2 && draftKeys.Has(listening);
                if(SunKey(new Rect(r.x+386,info,127,41),swap?"Swap":"Reassign",true,true,16))
                    TakeBinding(proposedCode);
                if(SunKey(new Rect(r.x+519,info,120,41),"Cancel",false,true,16))FinishBinding();
            }
            else
            {
                string hint=keyHint??(listening>=2?"Press a key for "+SpellTitle(listening)+" or Backspace to clear. Esc cancels.":
                    "Choose a spell to bind a key. Changes take effect when you apply.");
                paint.Label(new Rect(r.x+19,info,630,42),hint,16,keyWarning?Fire:listening>=2?Shine:Silver);
            }
            SunDivider(x,r.y+622,266);
            if(SunKey(new Rect(r.x+29,r.y+637,118,44),"Back",false,true,17))LeaveSpellKeys(false);
            if(SunKey(new Rect(r.x+155,r.y+637,137,44),"Clear keys",false,true,16))
            {
                draftKeys.CopyFrom(new SpellKeys());
                FinishBinding("All keys cleared. Click a spell to cast.");
            }
            if(SunKey(new Rect(r.x+300,r.y+637,187,44),"Bind all 20",false,true,17))
            {
                draftKeys.Preset(true);
                FinishBinding("All spells assigned. Shift selects most of the lower row.");
            }
            if(SunKey(new Rect(r.x+495,r.y+637,144,44),"Apply",true,listening<2,18))LeaveSpellKeys(true);
        }
    }
}
