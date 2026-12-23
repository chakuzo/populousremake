using UnityEngine;
using UnityEngine.InputSystem;
using static PopulousRemake.SunPaint;

namespace PopulousRemake
{
    internal enum ButtonNote { Press, On, Off, Reject }

    public sealed partial class IslandSession
    {
        private readonly AudioClip[] buttonNotes=new AudioClip[4];
        private AudioSource buttonSource;
        private double lastButtonTime=-1;

        // A quiet wooden attack and a ceramic overtone. Keep the envelope short
        // enough for quick consecutive orders; only the positive latch rings on.
        private static AudioClip MakeButtonNote(ButtonNote note)
        {
            const int rate=24000;
            bool latch=note==ButtonNote.On, bad=note==ButtonNote.Reject;
            float pitch=note switch { ButtonNote.On=>810, ButtonNote.Off=>472, ButtonNote.Reject=>162, _=>337 };
            var data=new float[latch?4080:bad?3264:2424];
            uint state=84283;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate;
                state=unchecked(state*1664525+1013904223);
                float noise=(state>>8)*(1f/8388608f)-1;
                float phi=2*Mathf.PI*pitch*t;
                float hit=noise*.105f*Mathf.Exp(-t*460);
                float foundation=.44f*Mathf.Sin(phi+.64f*Mathf.Sin(49*t))*Mathf.Exp(-t*(bad?41:78));
                float ring=.22f*Mathf.Sin(phi*(bad?1.12f:2.37f))*Mathf.Exp(-t*(latch?33:72));
                float body=.21f*Mathf.Sin(phi*.54f)*Mathf.Exp(-t*81);
                data[i]=(hit+foundation+ring+body)*Mathf.Min(1,i/27f)*Mathf.Min(1,(data.Length-1-i)/141f);
            }
            var sound=AudioClip.Create("Interface "+note,data.Length,1,rate,false);
            sound.SetData(data,0);
            return sound;
        }

        internal void PlayButton(ButtonNote note=ButtonNote.Press)
        {
            if(!IslandHud.Modern || !island || EffectsVolume==0 || MasterVolume==0)return;
            double now=Time.unscaledTimeAsDouble;
            if(now-lastButtonTime<.04)return;
            lastButtonTime=now;
            if(!buttonSource)
            {
                buttonSource=RegisterEffectSource(island.AddComponent<AudioSource>(),.22f);
                buttonSource.spatialBlend=0;
                buttonSource.ignoreListenerPause=true;
            }
            var clip=buttonNotes[(int)note]??=MakeButtonNote(note);
            buttonSource.PlayOneShot(clip);
        }

        private void DisposeButtons()
        {
            foreach(var c in buttonNotes) if(c)Destroy(c);
        }
    }

    internal sealed partial class IslandHud
    {
        private struct HoverState { internal Rect box; internal float glow,last; }
        private readonly HoverState[] hoverTrail=new HoverState[8];

        // Only the last few touched widgets need animation. Never create an
        // entry per screen position when a list scrolls or the window resizes.
        private float Warmth(Rect r,bool hot)
        {
            if(!Painting)return 0;
            float now=Time.unscaledTime;
            int bucket=0;
            for(int i=0;i<hoverTrail.Length;i++)
            {
                ref var s=ref hoverTrail[i];
                if(s.box==r)
                {
                    if(s.glow<=0 && !hot)return 0;
                    float elapsed=Mathf.Max(0,now-s.last);
                    s.glow=Mathf.MoveTowards(s.glow,hot ? 1:0,elapsed*(hot?11f:6.2f));
                    s.last=now;
                    return s.glow;
                }
                if(hoverTrail[bucket].glow>s.glow ||
                    hoverTrail[bucket].glow==s.glow && hoverTrail[bucket].last>s.last)bucket=i;
            }
            if(!hot)return 0;
            hoverTrail[bucket]=new HoverState { box=r, glow=.17f,last=now };
            return .17f;
        }

        private static bool Pressing(bool hot) => hot && Mouse.current?.leftButton.isPressed==true;

        private bool Click(Rect rect,bool active=true,ButtonNote sound=ButtonNote.Press)
        {
            // Keep the control ID stable between press and release even if a
            // selection, charge or pause changes availability underneath it.
            if(!GUI.Button(rect,GUIContent.none,GUIStyle.none) || Event.current.button!=0)return false;
            game.PlayButton(active?sound:ButtonNote.Reject);
            return active;
        }
    }
}
