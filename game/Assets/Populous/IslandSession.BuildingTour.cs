using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        // Bookmarks into the real seeded match. The inspection camera never
        // issues orders or moves, upgrades or spawns a simulated building.
        private static readonly (string name,float x,float z,float height,float yaw,float pitch,float distance)[] reviewStops=
        {
            ("Coastal village",30.77f,36.2f,.747f,24,34,23.7f),
            ("Small house",26,37,.472f,34,27,6.69f),
            ("Medium house",26,37,.568f,34,27,6.69f),
            ("Large house",26,37,.609f,34,27,6.69f),
            ("Guard Tower",27,34,1.229f,11,22,7.85f),
            ("Warrior Hut",30,38,1.422f,-18,26,9.26f),
            ("Temple",38,32.96f,.696f,72,21,9.32f),
            ("Fire Warrior Hut",34.375f,37.34f,.749f,37,24,8.297f),
            ("Spy Hut",24.5f,28.5f,.591f,-77,24,5.77f),
            ("Boat Hut",29,22.34f,.367f,33,27,9.04f),
            ("Balloon Hut",26,43,.314f,23,30,8.82f)
        };

        private int reviewStop=-1;
        private bool reviewCaption,reviewStarted;
        private (Vector2 focus,float heading,float distance) returnView;

        private void BeginBuildingTour()
        {
            if(reviewStarted || !IslandHud.Modern || IsReferenceRun || !CanPauseSolo ||
                Array.IndexOf(Environment.GetCommandLineArgs(),"--building-tour")<0)return;
            reviewStarted=reviewCaption=true;
            if(!SoloPaused)ToggleSoloPause();
            StopCameraFollow();
            ReleasePointer();
            UpdateHover(Vector2.zero,false);
            returnView=(Rig.Focus,Rig.Heading,Rig.SaveDistance);
            CameraOnly=Rig.KeepForeground=true;
            ReviewBuilding(0);
            Debug.Log("Coastal village building tour ready.");
        }

        private void ReviewBuilding(int index)
        {
            reviewStop=(index+reviewStops.Length)%reviewStops.Length;
            var stop=reviewStops[reviewStop];
            landscape.HomeSample=reviewStop is >=1 and <=3 ? reviewStop : 0;
            Rig.FocusBuilding(stop.x,stop.z,stop.height,stop.yaw,stop.pitch,stop.distance);
            Rig.Position(landscape);
        }

        private bool ReadBuildingTour(Keyboard keys)
        {
            if(!Application.isFocused)return true;
            if(Cursor.visible)Cursor.visible=false;
            if(keys==null)return true;
            bool play=keys.pKey.wasPressedThisFrame;
            if(play || keys.escapeKey.wasPressedThisFrame)
            {
                reviewStop=-1;
                landscape.HomeSample=0;
                Rig.LeaveBuilding(returnView.focus,returnView.heading,returnView.distance);
                ShowInterface();
                Rig.Position(landscape);
                if(play && SoloPaused)ToggleSoloPause();
                return true;
            }
            if(keys.f10Key.wasPressedThisFrame)reviewCaption=!reviewCaption;
            if(keys.homeKey.wasPressedThisFrame)ReviewBuilding(0);
            else if(keys.tabKey.wasPressedThisFrame)ReviewBuilding(reviewStop+(keys.shiftKey.isPressed?-1:1));
            else if(keys.digit0Key.wasPressedThisFrame)ReviewBuilding(10);
            else for(int i=0;i<9;i++)
                if(keys[(Key)((int)Key.Digit1+i)].wasPressedThisFrame)ReviewBuilding(1+i);
            return true;
        }
    }

    public sealed partial class WorldLandscape
    {
        internal int HomeSample;
        internal int DisplayModel(DwellingSite site) =>
            HomeSample!=0 && site is { X:26,Z:37,Tribe:Tribe.Blue,IsHouse:true } ? HomeSample : site.Model;
    }

    internal sealed partial class IslandCamera
    {
        private float? reviewHeight;
        private float reviewPitch;

        internal void FocusBuilding(float x,float z,float height,float bearing,float pitch,float zoom)
        {
            CancelPointerGestures();
            Center(x,z);
            reviewHeight=height;
            reviewPitch=pitch;
            followingGround=false;
            Heading=bearing;
            distance=targetDistance=zoom;
        }

        internal void LeaveBuilding(Vector2 focus,float heading,float zoom)
        {
            FocusBuilding(focus.x,focus.y,0,heading,0,zoom);
            reviewHeight=null;
        }

        private void OrbitBuilding(Keyboard keys,Mouse mouse,float wheel,float dt)
        {
            float speed=(keys?.shiftKey.isPressed==true?91:52)*dt;
            if(keys!=null)
            {
                Heading+=TurnKeys(keys)*speed;
                reviewPitch=Mathf.Clamp(reviewPitch+TiltKeys(keys)*36*dt,14,68);
            }
            if(mouse!=null && (mouse.leftButton.isPressed || mouse.middleButton.isPressed))
            {
                var drag=mouse.delta.ReadValue();
                Heading+=drag.x*.211f;
                reviewPitch= Mathf.Clamp(reviewPitch-drag.y*.156f,14,68);
            }
            targetDistance=Mathf.Clamp(targetDistance*Mathf.Pow(.89f,wheel),3.6f,38);
            distance=Mathf.Lerp(distance,targetDistance,1-Mathf.Exp(-17*dt));
        }
    }

    internal sealed partial class IslandHud
    {
        internal void DrawBuildingTour(int index,string title)
        {
            if(!Painting)return;
            paint??=new SunPaint();
            paint.ReadyLetters();
            float scale=Mathf.Clamp(Mathf.Min(Screen.width/1280f,Screen.height/720f),.56f,3);
            var old=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float mid=Screen.width/(2*scale),bottom=Screen.height/scale;
            // Small enough to keep the forecourt and doorway unobstructed.
            var bar=new Rect(mid-344,bottom-76,688,60);
            Box(In(bar,-2),Tone(0x18100a,.86f));
            Box(bar,Tone(0x291b11,.94f));
            Rim(bar,Tone(0xc3965b),1.16f);
            Rim(In(bar,3),Tone(0x6c4d2f));
            var name=new Rect(bar.x,bar.y+4,bar.width,28);
            paint.Label(name,title,21,Shine,TextAnchor.MiddleCenter,true);
            float half=paint.Measure(title,22)*.5f+18;
            for(int side=-1;side<=1;side+=2)
            {
                float start=mid+side*half;
                Line(new Vector2(start,name.center.y),new Vector2(mid+side*242,name.center.y),Metal);
                for(int i=0;i<2;i++)
                    Line(new Vector2(start,name.center.y),new Vector2(start+side*5,name.center.y+4*(i==0?1:-1)),Gilt,2);
            }
            paint.Label(new Rect(bar.x+8,bar.y+4,81,28),index==0?"HOME":$"{index:00} / 10",14,Bone);
            paint.Label(new Rect(bar.xMax-99,bar.y+4,90,28),"F10   Hide",13,Bone);
            paint.Label(new Rect(bar.x,bar.y+30,bar.width,24),
                "Tab   Next      1–0   Jump      Home   Village      Arrows / Drag   Orbit      Wheel   Zoom      Esc   Return      P   Play",14,White);
            GUI.matrix=old;
        }
    }
}
