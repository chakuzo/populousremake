using System;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private enum SystemPage { Closed, Game, Save, Load, Library, Options, Sound, Controls, Map, Training, Lan, Restart, MainMenu, Quit, Display, SpellKeys }
        private SystemPage systemPage;
        private bool pausedForSystemMenu;
        private int systemSlot;
        private string slotName;
        private string slotMessage;
        private bool focusSlotName;
        private bool loadFromMap;
        private GUIStyle slotText;
        private readonly (string name,int turn)?[] slotList=new (string,int)?[IslandSession.NamedInfernoSlots+1];
        internal bool PausedForSystemMenu => pausedForSystemMenu;
        internal bool SystemMenuOpen => systemPage!=SystemPage.Closed;

        private string VerdictTitle => game.Sim.SkirmishWon ? "Level Complete" : "Level Failed";

        private static Rect VerdictRect()
        {
            // The two 19-pixel lines keep their size at both 640x480 and 800x600.
            float s=Scale;
            return new Rect((Screen.width/2-76)/s,(Mathf.Floor(Screen.height*7f/8)-17)/s,152/s,38/s);
        }

        private void DrawInfernoVerdict()
        {
            var hit=VerdictRect();
            if(game.Sim.TickNumber%12>=6 || game.SoloPaused)
            {
                var line=new Rect(hit.x,hit.y,hit.width,hit.height/2);
                DrawLine(line,VerdictTitle);
                line.y+=line.height;
                DrawLine(line,"Press Space Bar");
            }
            if(GUI.Button(hit,GUIContent.none,GUIStyle.none))OpenSystemMenu();

            void DrawLine(Rect rect,string caption)
            {
                if(!game.Art.DrawVerdictLine(rect,caption,1/Scale))
                    Text(rect,caption,13,Paper,true,false,TextAnchor.MiddleCenter);
            }
        }

        internal void ShowLoadMessage(string detail)
        {
            if(systemPage is SystemPage.Load or SystemPage.Map)slotMessage=detail;
        }

        internal void OpenSystemMenu()
        {
            if(game.Sim==null || (!Modern && (!game.Sim.IsFourTribeMatch || !game.CanPauseSolo)))return;
            HoldMenuPause();
            systemPage=SystemPage.Game;
            game.StopCameraFollow();
        }

        private void HoldMenuPause()
        {
            if(Room!=null)
            {
                if(!Room.Online && !Room.Paused && Room.Stage==ShoreStage.Playing)
                {
                    Room.TogglePause();
                    pausedOffline=true;
                }
                return;
            }
            if(game.SoloPaused || !game.CanPauseSolo)return;
            game.ToggleSoloPause();
            pausedForSystemMenu=true;
        }

        private void CloseSystemMenu(bool resume)
        {
            if(pausedOffline && resume && Room?.Paused==true)Room.TogglePause();
            pausedOffline=false;
            shoreConfirm=ShoreConfirm.None;
            AtTitle=false;
            systemPage=SystemPage.Closed;
            if(pausedForSystemMenu && resume && game.SoloPaused)game.ToggleSoloPause();
            pausedForSystemMenu=false;
            if(Modern) {ShowModeSwitch=false;ShowControls=false;}
            focusSlotName=false;
            loadFromMap=false;
        }

        internal bool BackFromSystemMenu()
        {
            if(!SystemMenuOpen)return false;
            if(savingShores){CloseShoreBook();return true;}
            if(shoreConfirm!=ShoreConfirm.None){shoreConfirm=ShoreConfirm.None;return true;}
            if(systemPage==SystemPage.Lan)CloseLanForm();
            else if(systemPage==SystemPage.SpellKeys)LeaveSpellKeys(false);
            else if(systemPage==SystemPage.Game && AtTitle)systemPage=SystemPage.Quit;
            else if(systemPage==SystemPage.Game)CloseSystemMenu(true);
            else if(systemPage==SystemPage.Load && loadFromMap)
            {
                if(ShowModeSwitch)systemPage=SystemPage.Map;
                else {CloseSystemMenu(true);ShowModeSwitch=true;}
                loadFromMap=false;
            }
            else if(systemPage is SystemPage.Sound or SystemPage.Controls or SystemPage.Display)
            {
                ShowControls=false;
                systemPage=controlsFromTitle?SystemPage.Game:SystemPage.Options;
                controlsFromTitle=false;
            }
            else
            {
                if(systemPage==SystemPage.Map)ShowModeSwitch=false;
                if(systemPage==SystemPage.Library)CloseShoreBook();
                systemPage=SystemPage.Game;
                focusSlotName=false;
            }
            return true;
        }

        private void ChooseSystemSlot(bool save)
        {
            systemPage=save ? SystemPage.Save : SystemPage.Load;
            slotMessage=null;
            for(int i=0;i<slotList.Length;i++)slotList[i]=game.InfernoSlotInfo(i);
            systemSlot=save ? Array.FindIndex(slotList,1,info=>!info.HasValue) : Array.FindIndex(slotList,info=>info.HasValue);
            if(systemSlot<0)systemSlot=save?1:0;
            UpdateSlotName(save);
        }

        private void UpdateSlotName(bool save)
        {
            slotName=slotList[systemSlot]?.name;
            if(string.IsNullOrEmpty(slotName))slotName=save ? $"Inferno {systemSlot}" : string.Empty;
            focusSlotName=save;
            slotMessage=null;
        }

        private bool SystemButton(Rect rect,string caption)
        {
            bool hit=PanelButton(rect,false,GUI.enabled);
            Inscription(Inset(rect,4),caption,true);
            return hit;
        }

        private void DrawSystemMenu(float width,float height)
        {
            if(systemPage==SystemPage.Options || systemPage==SystemPage.Sound)
            {
                DrawSystemOptions(width,height);
                return;
            }
            if(systemPage==SystemPage.Controls)
            {
                DrawControls(width,height);
                if(!ShowControls)systemPage=SystemPage.Options;
                return;
            }
            if(systemPage==SystemPage.Map)
            {
                DrawModeSwitch(width,height);
                if(!ShowModeSwitch && systemPage==SystemPage.Map)systemPage=SystemPage.Game;
                return;
            }
            if(systemPage is SystemPage.Load or SystemPage.Save)
            {
                DrawSystemSlots(width,height);
                return;
            }
            bool confirming=systemPage is SystemPage.Restart or SystemPage.Quit;
            float boxHeight=confirming?119:266;
            var box=new Rect((width-265)/2,(height-boxHeight)/2,265,boxHeight);
            DrawPanelStone(box,700);
            Inscription(new Rect(box.x+8,box.y+7,box.width-16,22),confirming ?
                (systemPage==SystemPage.Restart?"Restart level?":"Quit game?") :
                game.Sim.SkirmishEnded ? VerdictTitle : "Game menu",true);
            if(confirming)
            {
                Inscription(new Rect(box.x+8,box.y+34,box.width-16,20),"Unsaved progress will be lost.",true);
                if(SystemButton(new Rect(box.x+10,box.y+73,116,28),"Cancel"))systemPage=SystemPage.Game;
                else if(SystemButton(new Rect(box.x+137,box.y+73,118,28),"OK"))
                {
                    var action=systemPage;
                    CloseSystemMenu(true);
                    if(action==SystemPage.Restart)game.Restart();else Application.Quit();
                }
                return;
            }
            bool Row(int index,string name) => SystemButton(new Rect(box.x+17,box.y+34+index*32,231,28),name);
            if(Row(0,game.Sim.SkirmishEnded ? "View island" : "Continue game"))CloseSystemMenu(true);
            else if(Row(1,"Load game"))ChooseSystemSlot(false);
            else if(Row(2,"Save game"))ChooseSystemSlot(true);
            else if(Row(3,"Options"))systemPage=SystemPage.Options;
            else if(Row(4,"Restart level"))systemPage=SystemPage.Restart;
            else if(Row(5,"Quit level")) {systemPage=SystemPage.Map;ShowModeSwitch=true;}
            else if(Row(6,"Quit game"))systemPage=SystemPage.Quit;
        }

        private void DrawSystemOptions(float width,float height)
        {
            bool sound=systemPage==SystemPage.Sound;
            float w=sound?370:265,h=sound?204:190;
            var box=new Rect((width-w)/2,(height-h)/2,w,h);
            DrawPanelStone(box,700);
            Inscription(new Rect(box.x+8,box.y+8,w-16,22),sound?"Sound options":"Options",true);
            if(sound)DrawSoundPreferences(box.x,box.y+38);
            else
            {
                if(SystemButton(new Rect(box.x+17,box.y+36,w-34,28),"Sound options"))systemPage=SystemPage.Sound;
                if(SystemButton(new Rect(box.x+17,box.y+70,w-34,28),"Controls")) {ShowControls=true;systemPage=SystemPage.Controls;}
                if(SystemButton(new Rect(box.x+17,box.y+104,w-34,28),"Quick menu")) {systemPage=SystemPage.Closed;showInfernoMenu=true;}
            }
            if(SystemButton(new Rect(box.x+17,box.yMax-41,w-34,28),"Back"))BackFromSystemMenu();
        }

        private void DrawSystemSlots(float width,float height)
        {
            bool save=systemPage==SystemPage.Save;
            int first=save ? 1 : 0;
            var box=new Rect((width-330)/2,(height-391)/2,330,391);
            DrawPanelStone(box,700);
            Inscription(new Rect(box.x+8,box.y+8,314,22),save?"Save game":"Load game",true);
            for(int i=first;i<slotList.Length;i++)
            {
                var row=new Rect(box.x+14,box.y+34+(i-first)*29,302,26);
                var info=slotList[i];
                DrawButtonFrame(row,i==systemSlot,save || info.HasValue);
                string name=i==0 ? "Last quicksave" : info.HasValue ? info.Value.name : "Empty";
                bool enabled=GUI.enabled;
                GUI.enabled=enabled && (save || info.HasValue);
                if(GUI.Button(row,GUIContent.none,GUIStyle.none)) {systemSlot=i;UpdateSlotName(save);}
                GUI.enabled=enabled;
                Text(new Rect(row.x+7,row.y,row.width-96,row.height),name,13,
                    info.HasValue || i==systemSlot ? Ink : new Color32(82,49,15,255),false,false,TextAnchor.MiddleLeft);
                if(info.HasValue)
                    Text(new Rect(row.xMax-87,row.y,81,row.height),$"Turn {info.Value.turn:N0}",12,Ink,false,false,TextAnchor.MiddleRight);
            }
            if(save)
            {
                var field=new Rect(box.x+72,box.y+277,244,27);
                Inscription(new Rect(box.x+14,field.y,55,field.height),"Name",true);
                DrawButtonFrame(field,false,true);
                if(slotText==null)
                {
                    slotText=new GUIStyle(GUIStyle.none) {alignment=TextAnchor.MiddleLeft,fontSize=14,padding=new RectOffset(7,7,2,2)};
                    slotText.normal.textColor=slotText.focused.textColor=slotText.hover.textColor=slotText.active.textColor=Ink;
                }
                GUI.SetNextControlName("inferno-slot-name");
                slotName=GUI.TextField(field,slotName??string.Empty,32,slotText);
                if(focusSlotName && Event.current.type==EventType.Repaint)
                {
                    GUI.FocusControl("inferno-slot-name");
                    if(GUIUtility.keyboardControl!=0)
                        ((TextEditor)GUIUtility.GetStateObject(typeof(TextEditor),GUIUtility.keyboardControl)).SelectAll();
                    focusSlotName=false;
                }
                if(slotMessage==null && slotList[systemSlot].HasValue)
                    slotMessage="Saving replaces the selected game.";
            }
            if(slotMessage!=null)Text(new Rect(box.x+12,box.y+306,306,38),slotMessage,13,Paper,false,true,TextAnchor.MiddleCenter);
            if(SystemButton(new Rect(box.x+14,box.yMax-44,140,29),"Back")) {BackFromSystemMenu();return;}
            bool previous=GUI.enabled;
            GUI.enabled=previous && (save ? !string.IsNullOrWhiteSpace(slotName) : slotList[systemSlot].HasValue);
            bool enter=GUI.enabled && Event.current.type==EventType.KeyDown &&
                (Event.current.keyCode==KeyCode.Return || Event.current.keyCode==KeyCode.KeypadEnter);
            if(enter)Event.current.Use();
            if(SystemButton(new Rect(box.xMax-153,box.yMax-44,139,29),save?"OK":"Load") || enter)
            {
                if(save)
                {
                    if(game.SaveInfernoSlot(systemSlot,slotName.Trim()))CloseSystemMenu(true);
                    else slotMessage=game.Notice;
                }
                else if(!game.LoadInfernoSlot(systemSlot))slotMessage=game.Notice;
            }
            GUI.enabled=previous;
        }
    }
}
