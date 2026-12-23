using System;
using System.IO;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private readonly ShoreArchive[] shoreSlots=new ShoreArchive[ShoreArchive.Slots+1];
        private readonly bool[] damagedSlots=new bool[ShoreArchive.Slots+1];
        private int shoreSlot,restoreSlot;
        private bool savingShores,pausedForSave,focusMatchName;
        private string matchName,saveIssue;
        private float savedUntil;
        private string ShorePath(int i)=>ShoreArchive.Location(game.ShoreFolder,i);

        private static string ClockTime(int turn)
        {
            int seconds=turn/ShoreLobby.NormalTurnsPerSecond;
            return $"{seconds/60:00}:{seconds%60:00}";
        }

        internal void OpenShoreBook(bool save)
        {
            restoreSlot=0;
            savingShores=save;
            if(save)
            {
                pausedForSave=!Room.Paused;
                if(pausedForSave)Room.TogglePause();
            }
            else systemPage=SystemPage.Library;
            int empty=0,newest=0;
            for(int i=1;i<shoreSlots.Length;i++)
            {
                var path=ShorePath(i);
                damagedSlots[i]=false;
                shoreSlots[i]=null;
                if(!File.Exists(path) && !File.Exists(path+".bak"))
                {
                    if(empty==0)empty=i;
                    continue;
                }
                try
                {
                    var info=shoreSlots[i]=ShoreArchive.Read(path,true);
                    if(newest==0 || info.Saved>shoreSlots[newest].Saved)newest=i;
                }
                catch(Exception e) when(ShoreArchive.IsSaveError(e)){damagedSlots[i]=true;}
            }
            SelectShoreSlot(save ? empty==0?1:empty : newest);
        }

        private void SelectShoreSlot(int i)
        {
            shoreSlot=i;
            saveIssue=shoreProblem=null;
            if(!savingShores)return;
            matchName=shoreSlots[i]?.Title??(MatchKind+"   "+ClockTime(Room.Turn));
            focusMatchName=true;
        }

        private void CloseShoreBook()
        {
            if(pausedForSave && Room?.Paused==true)Room.TogglePause();
            savingShores=pausedForSave=focusMatchName=false;
            saveIssue=null;
            if(AtTitle)systemPage=SystemPage.Game;
            restoreSlot=0;
        }

        private void OpenSavedGames()
        {
            ReadPlayerName();
            OpenShoreBook(false);
            // Start on the tab with saves when only the original map has any.
            if(shoreSlot==0 && !Array.Exists(damagedSlots,value=>value))
            {
                for(int slot=0;slot<slotList.Length;slot++)
                    if(game.HasSlot(slot)){ChooseSystemSlot(false);break;}
            }
        }

        private void OpenSelectedMatch(bool host)
        {
            restoreSlot=shoreSlot;
            if(host)OpenLanForm(true);
            else BeginRoom(HarbourMode.Solo);
        }

        private void ReadSaveKeys(int direction,bool enter,bool switchTab)
        {
            bool matches=systemPage==SystemPage.Library;
            if(switchTab)
            {
                if(matches)ChooseSystemSlot(false);
                else OpenShoreBook(false);
                return;
            }
            if(direction!=0)
            {
                int count=matches?shoreSlots.Length:slotList.Length;
                int index=matches?shoreSlot:systemSlot;
                for(int n=0;n<count;n++)
                {
                    index=(index+direction+count)%count;
                    if(matches?shoreSlots[index]==null:!slotList[index].HasValue)continue;
                    if(matches)SelectShoreSlot(index);
                    else {systemSlot=index;UpdateSlotName(false);}
                    break;
                }
            }
            if(!enter)return;
            if(matches)
            {
                if(shoreSlots[shoreSlot] is {} slot)OpenSelectedMatch(slot.Rules.Humans>1);
            }
            else if(slotList[systemSlot].HasValue && !game.LoadInfernoSlot(systemSlot))slotMessage=game.Notice;
        }

        private bool ChangeSaveTab(Rect panel,bool matches)
        {
            float width=(panel.width-70)*.5f;
            var left=new Rect(panel.x+30,panel.y+93,width,43);
            var right=new Rect(panel.center.x+5,left.y,width,43);
            if(SunKey(left,"Skirmish, LAN & training",matches,true,16) && !matches)
            {
                OpenShoreBook(false);
                return true;
            }
            if(SunKey(right,"Original maps",!matches,true,16) && matches)
            {
                ChooseSystemSlot(false);
                return true;
            }
            return false;
        }

        private void DrawShoreBook(float x,float y)
        {
            bool save=savingShores;
            var r=SunWindow(x,y,646,676,save?"Save match":"Load game",
                save?MatchKind+"    ·    "+ClockTime(Room.Turn)+"    ·    Paused":null);
            if(!save && ChangeSaveTab(r,true))return;
            for(int i=1;i<shoreSlots.Length;i++)
            {
                var row=new Rect(r.x+31,r.y+(save?121:146)+(i-1)*(save?59:55),r.width-62,save?55:52);
                var entry=shoreSlots[i];
                bool active=save||entry!=null;
                if(Click(row,active))SelectShoreSlot(i);
                bool chosen=i==shoreSlot;
                Box(row,chosen?Tone(0x51412a):active && Hot(row)?Shell:Tone(0x090f1a,.78f));
                if(chosen || active && Hot(row))Rim(row,chosen?Shine:Metal);
                paint.Label(new Rect(row.x+7,row.y,41,55),i.ToString("00"),16,chosen?Shine:Gilt);
                string caption=entry?.Title??(damagedSlots[i]?"Damaged or incompatible save":"Empty slot");
                float size=Mathf.Clamp(339*18/Mathf.Max(1,paint.Measure(caption,18)),13,18);
                paint.Label(new Rect(row.x+54,row.y,350,entry==null?55:32),caption,size,
                    chosen?Shine:entry!=null?White:Ash,TextAnchor.MiddleLeft);
                if(entry==null)continue;
                var rules=entry.Rules;
                string mode=entry.Draft.Watching?"AI match":rules.Training?"Training":rules.Humans==1?"Solo":$"LAN   ·   {rules.Humans} players";
                paint.Label(new Rect(row.x+55,row.y+28,356,24),
                    mode+"   ·   "+rules.ActiveCount+" tribes"+(entry.Previous?"   ·   Backup":""),14,Silver,TextAnchor.MiddleLeft);
                paint.Label(new Rect(row.xMax-180,row.y,161,32),ClockTime(entry.Turn),18,White,TextAnchor.MiddleRight);
                paint.Label(new Rect(row.xMax-184,row.y+28,165,24),entry.Saved.ToLocalTime().ToString("dd MMM yyyy  HH:mm"),14,Silver,TextAnchor.MiddleRight);
            }
            var chosenSlot=shoreSlots[shoreSlot];
            bool network=chosenSlot!=null && chosenSlot.Rules.Humans>1;
            if(save)
            {
                paint.Label(new Rect(r.x+31,r.y+487,82,42),"Name",17,White,TextAnchor.MiddleLeft);
                matchName=EditSunField(new Rect(r.x+108,r.y+487,r.width-139,42),"shore-slot-name",matchName,32,ref focusMatchName);
            }
            else
            {
                string hint=chosenSlot==null?"Save a running match from the Escape menu.":
                    network?"Reopen the room for the saved players, or let the computer control their tribes in solo play.":
                    "The match opens paused. Press P to resume.";
                paint.Label(new Rect(r.x+34,r.y+481,r.width-68,55),hint,17,White,TextAnchor.MiddleCenter,false,true,true);
            }
            string line=saveIssue??shoreProblem??(save?(chosenSlot!=null || damagedSlots[shoreSlot]?
                "Replace this slot and keep the previous good save as a backup.":"The match will be saved on this PC."):
                chosenSlot?.Previous==true?"The main save is damaged. The previous save will be used.":"");
            paint.Label(new Rect(r.x+31,r.y+537,r.width-62,46),line,15,Shine,TextAnchor.MiddleCenter,false,true,true);
            float bottom=r.yMax-81;
            if(SunKey(new Rect(r.x+31,bottom,151,49),"Back",false,true,18))
            {
                CloseShoreBook();
                return;
            }
            if(save)
            {
                bool valid=ShoreRules.Tidy(matchName,32).Length>0;
                if(SunKey(new Rect(r.xMax-289,bottom,258,49),chosenSlot==null?"Save match":"Replace save",true,valid,18))
                {
                    try
                    {
                        Room.SaveMatch(ShorePath(shoreSlot),matchName);
                        savedUntil=Time.unscaledTime+3;
                        CloseShoreBook();
                    }
                    catch(Exception e) when(ShoreArchive.IsSaveError(e) || e is InvalidOperationException)
                    {
                        saveIssue=e is InvalidDataException?e.Message:"Unable to write this save. Check disk space and permissions.";
                    }
                }
                return;
            }
            if(network && SunKey(new Rect(r.x+198,bottom,190,49),"Resume solo",false,true,17)
                || !network && SunKey(new Rect(r.xMax-284,bottom,253,49),"Resume match",true,chosenSlot!=null,18))
                OpenSelectedMatch(false);
            else if(network && SunKey(new Rect(r.xMax-242,bottom,211,49),"Host saved game",true,true,17))
                OpenSelectedMatch(true);
        }
    }
}
