using System;
using System.Net.Sockets;
using UnityEngine;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal sealed partial class IslandHud
    {
        private ShoreDirectory nearby;
        private bool advertiseRoom=true,discoveryFailed,viewKey;
        private int roomPage;

        private void StopBrowsing()
        {
            nearby?.Dispose();
            nearby=null;
            roomPage=0;
            discoveryFailed=false;
        }

        internal void PumpDirectory(double time)
        {
            if(nearby==null)return;
            if(Room!=null || harbourMode!=HarbourMode.Join){StopBrowsing();return;}
            try{nearby.Pump(time);}
            catch(Exception e) when(e is SocketException or NotSupportedException or NotImplementedException)
            {
                StopBrowsing();discoveryFailed=true;
            }
        }

        private void FindRooms()
        {
            StopBrowsing();
            nearby=new ShoreDirectory();
            try{nearby.Open();}
            catch(Exception e) when(e is SocketException or NotSupportedException or NotImplementedException)
            {
                StopBrowsing();discoveryFailed=true;
            }
        }

        private void NearbyRooms(float w,float h)
        {
            var panel=SunWindow(w*.262f,h*.5f,560,510,"LAN rooms");
            float x=panel.x+31,y=panel.y+85;
            var rooms=nearby?.Rooms;
            int count=rooms?.Count??0;
            if(count==0)
            {
                string prompt=discoveryFailed ? "Room search is unavailable. Enter the host’s address to join directly." :
                    nearby==null ? "Find rooms shared by hosts on this local network." : "Looking for rooms…";
                paint.Label(new Rect(x+38,y+82,422,94),prompt,22,discoveryFailed?Fire:White,TextAnchor.MiddleCenter,false,true,true);
                if(!discoveryFailed)
                    paint.Label(new Rect(x+42,y+190,414,74),nearby==null ?
                        "You can also join with an address." :
                        "A private network or a different subnet can hide rooms. You can still join by address.",
                        17,Silver,TextAnchor.MiddleCenter,false,true,true);
            }
            else
            {
                int pages=(count+4)/5;
                roomPage=Mathf.Clamp(roomPage,0,pages-1);
                for(int i=0;i<5 && roomPage*5+i<count;i++)
                {
                    var room=rooms[roomPage*5+i];
                    var r=new Rect(x,y+i*61,498,57);
                    bool chosen=room.Address==shoreAddress;
                    bool over=Hot(r);
                    Box(r,chosen?Tone(0x433621):over?Tone(0x203448):Tone(0x09121f));
                    if(chosen||over)Rim(r,chosen?Shine:Metal);
                    paint.Jewel(new Vector2(x+21,r.center.y),17,room.Open==0?Ash:room.Locked?Shine:Life);
                    paint.Label(new Rect(x+42,r.y+2,286,27),room.Host,18,White,TextAnchor.MiddleLeft);
                    paint.Label(new Rect(x+42,r.y+27,290,25),room.Address,16,Silver,TextAnchor.MiddleLeft);
                    string seats=room.Open==0?"Full":room.Open==1?"1 open seat":room.Open+" open seats";
                    paint.Label(new Rect(x+330,r.y+2,152,27),seats,17,room.Open==0?Silver:Shine,TextAnchor.MiddleRight);
                    string players=room.Humans==1?"1 player":room.Humans+" players";
                    paint.Label(new Rect(x+307,r.y+27,175,25),players+(room.Locked?"  ·  Key":""),15,Silver,TextAnchor.MiddleRight);
                    if(Click(r,room.Open>0))
                    {
                        if(!chosen)shoreKey="";
                        shoreAddress=room.Address;
                        selectAddress=false;
                        shoreProblem=null;
                        GUI.FocusControl(room.Locked?"shore-key":null);
                    }
                }
                if(pages>1)
                {
                    if(SunKey(new Rect(x+7,y+317,110,37),"Previous",false,roomPage>0,16))roomPage--;
                    if(SunKey(new Rect(x+381,y+317,110,37),"Next",false,roomPage+1<pages,16))roomPage++;
                    paint.Label(new Rect(x+127,y+319,238,34),(roomPage+1)+" / "+pages,16,Silver);
                }
                else paint.Label(new Rect(x,y+310,498,40),"Choose a room, then select Join room.",16,Silver);
            }
            if(SunKey(new Rect(x+129,y+355,240,44),nearby==null?"Find rooms":"Stop searching",false,true,17))
            {
                if(nearby==null)FindRooms();
                else StopBrowsing();
            }
        }
    }
}
