using System;
using System.Collections.Generic;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private string MatchKind=>Room.Rules.Training?"Training":Room.Watching?"AI match":
            Room.Online?"LAN match":"Solo skirmish";

        private enum HarbourMode { Solo, Host, Join }
        private HarbourMode harbourMode;
        private string shoreName,shoreKey="",shoreAddress,shorePort=ShoreRules.DefaultPort.ToString();
        private List<string> shoreInterfaces;
        private int shoreInterface;
        private string shoreProblem;
        private bool fieldFocus,selectAddress;
        private float copiedUntil;
        private ShoreRoom Room=>game.Table;
        internal void ShoreError(string message)=>shoreProblem=message;
        internal void ResetShoreWindows()
        {
            StopBrowsing();
            shoreKey="";
            fieldFocus=selectAddress=viewKey=false;
            savedUntil=0;
            restoreSlot=0;
            savingShores=pausedForSave=pausedOffline=false;
            seedEntry=null;
            shoreProblem=null;
            harbourMode=HarbourMode.Solo;
            ClearCampDrag();
            shoreChoices=ShoreChoice.None;
            shoreConfirm=ShoreConfirm.None;
            shoreText="";
            speaking=teamSpeech=selectSpeech=false;
            shoreLogOffset=0;
            shoreLogRevision=-1;
            shoreRows.Clear();
            showPingUntil=0;
            copiedUntil=0;
        }

        internal void HarbourBack()
        {
            if(campSource>=0){ClearCampDrag();return;}
            if(shoreChoices!=ShoreChoice.None){shoreChoices=ShoreChoice.None;return;}
            if(shoreConfirm!=ShoreConfirm.None){shoreConfirm=ShoreConfirm.None;return;}
            if(Room!=null)
            {
                if(Room.Online && Room.IsHost && Room.Lobby.PresentMask!=1)shoreConfirm=ShoreConfirm.Close;
                else game.ReturnToTitle();
            }
        }

        private void ReadPlayerName()
        {
            if(shoreName!=null)return;
            shoreName=PlayerPrefs.GetString("ShoreName","Player");
            shoreAddress=PlayerPrefs.GetString("ShoreAddress","");
        }

        internal void StartSoloSkirmish()
        {
            ReadPlayerName();
            restoreSlot=0;
            BeginRoom(HarbourMode.Solo);
        }

        private void OpenLanForm(bool host)
        {
            ReadPlayerName();
            if(host)
            {
                shoreInterfaces=ShoreWire.Addresses();
                shoreInterface=0;
            }
            harbourMode=host?HarbourMode.Host:HarbourMode.Join;
            shoreKey="";
            shoreProblem=null;
            viewKey=false;
            selectAddress=!host;
            systemPage=SystemPage.Lan;
        }

        private void CloseLanForm()
        {
            StopBrowsing();
            shoreKey="";
            viewKey=fieldFocus=selectAddress=false;
            shoreProblem=null;
            systemPage=restoreSlot>0?SystemPage.Library:SystemPage.Game;
            restoreSlot=0;
        }

        private void BeginRoom(HarbourMode mode)
        {
            string name=ShoreRules.Tidy(shoreName);
            if(mode==HarbourMode.Solo && name.Length==0)name="Player";
            if(name.Length==0){shoreProblem="Choose a player name first.";return;}
            IShoreWire wire=null;
            try
            {
                var archive=restoreSlot>0?ShoreArchive.Read(ShorePath(restoreSlot)):null;
                if(mode==HarbourMode.Host)
                    wire=ShoreWire.Listen(shoreInterfaces[shoreInterface]+":"+shorePort,advertiseRoom);
                else if(mode==HarbourMode.Join)
                    wire=ShoreWire.Join(shoreAddress);
                var table=new ShoreRoom(wire,name,mode==HarbourMode.Solo ? "" : shoreKey);
                if(archive!=null)table.LoadMatch(archive);
                else if(table.IsHost)
                {
                    // A first solo match should be playable on foot without
                    // making the host reconfigure a full-sized LAN room.
                    if(mode==HarbourMode.Solo)
                    {
                        table.SetMap(new ShoreMap(ShoreLayout.Crown,ShoreScale.Compact,4));
                        table.SetSlot(1,ShorePlayer.Easy);
                    }
                    // Only the host rolls this. Peers and saves get the same byte.
                    table.Lobby.OpeningOffset=UnityEngine.Random.Range(0,ShoreRules.OpeningCount);
                }
                game.SitAt(table);
                if(mode!=HarbourMode.Solo)
                {
                    PlayerPrefs.SetString("ShoreName",name);
                    if(mode==HarbourMode.Join)PlayerPrefs.SetString("ShoreAddress",table.Address);
                    PlayerPrefs.Save();
                }
                if(Event.current!=null)GUI.FocusControl(null);
            }
            catch(Exception e) when(e is SocketException or InvalidOperationException || ShoreArchive.IsSaveError(e))
            {
                wire?.Dispose();
                shoreProblem=e is SocketException
                    ? "That address or port isn't available. Try a different one." : e.Message;
            }
        }

        private void DrawHarbour(float w,float h)
        {
            DrawDawn(w,h);
            if(Room.Stage==ShoreStage.Lobby && !Room.Reconnecting)DrawRoom(w,h);
            else
            {
                Box(new Rect(0,0,w,h),Tone(0x030914,.64f));
                float x=w*.5f,y=h*.51f;
                bool failed=Room.Stage==ShoreStage.Failed,loading=Room.Stage==ShoreStage.Loading && !Room.Reconnecting;
                var panel=SunWindow(x,y,640,326,failed?"Room unavailable":loading?"Loading match":
                    Room.Reconnecting?"Rejoining the room":"Joining the room");
                if(loading)
                {
                    int n=0;
                    var draft=Room.Rules;
                    for(int i=0;i<8;i++)
                    {
                        if(draft[i].Player!=ShorePlayer.Human)continue;
                        bool ready=Room.Loaded(i);
                        var p=new Vector2(x+(n-(draft.Humans-1)*.5f)*61,y+5);
                        ClanMask(p,40,draft[i].Clan,ready);
                        if(!ready)Tint(Centre(p,40),paint.Disk,Fade(Deep,.57f));
                        n++;
                    }
                    paint.Label(new Rect(x-290,y-64,580,38),Room.NeedsWorld?"Raising the island…":Room.Rebuilding?
                        $"Restoring match   ·   {100L*Room.Turn/Mathf.Max(1,Room.Lobby.ResumeTurn)}%":"Waiting for the other tribes…",19,White);
                }
                else paint.Label(new Rect(x-275,y-75,550,126),Room.Status,19,failed?Fire:Silver,TextAnchor.MiddleCenter,false,true,true);
                if(SunKey(new Rect(x-124,panel.yMax-73,248,44),failed?"Return":"Cancel",false,true,17))HarbourBack();
            }
            if(shoreConfirm!=ShoreConfirm.None)DrawShoreConfirm(w,h);
        }

        private void DrawShoreEntrance(float w,float h)
        {
            float x=w*.726f,y=h*.5f-325;
            bool host=harbourMode==HarbourMode.Host;
            Tint(new Rect(x-480,y-100,960,870),paint.Falloff,Tone(0x020912,.9f));
            paint.Emblem(new Rect(x-44,y-15,88,80));
            paint.Label(new Rect(x-270,y+61,540,31),"P O P U L O U S   R E M A K E",18,Shine,TextAnchor.MiddleCenter,true);
            paint.Label(new Rect(x-346,y+83,692,86),host?"Host a LAN game":"Join a LAN game",53,Tone(0xffe3a4),TextAnchor.MiddleCenter,true);
            SunDivider(x,y+180,249);
            paint.Label(new Rect(x-300,y+186,600,36),restoreSlot>0?"Host a saved match   ·   "+ClockTime(shoreSlots[restoreSlot].Turn):host?"Create a room on this network":"Join a room on this network",19,White);
            float row=y+245;
            paint.Label(new Rect(x-224,row,134,44),"Player name",17,Silver,TextAnchor.MiddleLeft);
            shoreName=EditSunField(new Rect(x-96,row,318,44),"shore-name",shoreName,ShoreRules.NameLimit,ref fieldFocus);
            row+=59;
            paint.Label(new Rect(x-224,row,130,42),host?"Your address":"Host address",17,Silver,TextAnchor.MiddleLeft);
            if(host)
            {
                bool multiple=shoreInterfaces.Count>1;
                if(SunKey(new Rect(x-96,row,220,42),shoreInterfaces[shoreInterface]+(multiple?"   ›":""),false,multiple,17))
                    shoreInterface=(shoreInterface+1)%shoreInterfaces.Count;
                shorePort=EditSunField(new Rect(x+133,row,89,42),"shore-port",shorePort,5,ref fieldFocus);
            }
            else
            {
                shoreAddress=EditSunField(new Rect(x-96,row,243,42),"shore-address",shoreAddress,32,ref selectAddress);
                if(SunKey(new Rect(x+153,row,69,42),"Paste",false,true,16))
                    shoreAddress=ShoreRules.Tidy(GUIUtility.systemCopyBuffer,32);
            }
            row+=59;
            paint.Label(new Rect(x-224,row,130,42),"Room key",17,Silver,TextAnchor.MiddleLeft);
            shoreKey=EditSunField(new Rect(x-96,row,243,42),"shore-key",shoreKey,24,ref fieldFocus,!viewKey);
            if(SunKey(new Rect(x+153,row,69,42),viewKey?"Hide":"Show",false,true,16))
                viewKey=!viewKey;
            if(shoreKey.Length==0 && GUI.GetNameOfFocusedControl()!="shore-key")
                paint.Label(new Rect(x-82,row,280,42),"Optional",16,Ash,TextAnchor.MiddleLeft);
            if(host && shoreInterfaces[shoreInterface]!="127.0.0.1")
            {
                var listed=new Rect(x-221,row+52,443,37);
                var box=new Rect(listed.x+1,listed.y+7,22,22);
                Box(box,Obsidian);Rim(box,Hot(listed)?Shine:Metal);
                if(advertiseRoom)paint.Jewel(box.center,18,Shine);
                paint.Label(new Rect(x-183,row+52,412,37),"Show my name and room on the LAN",17,White,TextAnchor.MiddleLeft);
                if(Click(listed))advertiseRoom=!advertiseRoom;
            }
            else paint.Label(new Rect(x-265,row+49,530,34),host?"This address only works on this computer.":
                "Rejoin with your previous name and the same address.",16,Silver);
            if(!host)NearbyRooms(w,h);
            if(SunEntry(x,row+109,host?restoreSlot>0?"Open saved room":"Open room":"Join room",true))BeginRoom(harbourMode);
            else if(SunEntry(x,row+183,"Back"))CloseLanForm();
            if(!string.IsNullOrEmpty(shoreProblem))
                paint.Label(new Rect(x-300,y+644,600,52),shoreProblem,17,Fire,TextAnchor.MiddleCenter,false,true,true);
        }
    }
}
