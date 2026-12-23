using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // The field is a stereo stage seen from the camera. Music, orders, bells,
    // the UI and local ambience have their own sources outside this budget.
    internal sealed class BattlefieldMix
    {
        internal enum Cue { Blow, Blade, Pain, Fall, Thrown, Splash, Fire, Volley, Impact, Timber, Splinter, Collapse, Work, Preach, Spell, Voice }
        private struct Voice
        {
            public AudioSource Source;
            public AudioClip Sample;
            public Cue Sound;
            public Vector2 Origin;
            public float Level, Pan;
            public double Start, Expires;
        }

        private const int Crew=11, Magic=6, Calls=3;
        private readonly Voice[] voices=new Voice[Crew+Magic+Calls];
        private readonly IslandSession game;
        private int take;
        private double nextMix;

        internal BattlefieldMix(IslandSession session, Transform parent)
        {
            game=session;
            var field=new GameObject("Battlefield");
            field.transform.SetParent(parent,false);
            for(int i=0;i<voices.Length;i++)
            {
                var channel=field.AddComponent<AudioSource>();
                channel.playOnAwake=false;
                channel.priority=i<Crew ? 172 : i<Crew+Magic ? 115 : 64;
                voices[i].Source=channel;
            }
        }

        private float Position(Vector2 origin, bool far, out float balance)
        {
            var rig=game.Rig;
            var focus=rig.Focus;
            var direction=rig.Camera.transform.right;
            float x=WorldMap.Near(origin.x,focus.x)-focus.x;
            float z=WorldMap.Near(origin.y,focus.y)-focus.y;
            float width=Clamp(9f/rig.ZoomScale,5,17);
            float reach=width+(far?18:11);
            float side=(direction.x*x+direction.z*z)/width;
            balance=.88f*side/Sqrt(.76f+side*side);
            float distance=Sqrt(x*x+z*z);
            float edge=Clamp01(1-distance/reach);
            return edge*(1+.48f*(1-edge));
        }

        internal void Follow(AudioSource source,float x,float z,float gain)
        {
            float f=Position(new Vector2(x,z),true,out float pan);
            float blend=source.isPlaying && game.EffectsVolume>0?1-Exp(-14*Time.unscaledDeltaTime):1;
            source.panStereo=Lerp(source.panStereo,pan,blend);
            source.volume=Lerp(source.volume,gain*f*(game.EffectsVolume*.0079f),blend);
        }

        // Sustained cries should never form an unbroken loop. A flurry of
        // hand strikes or a rolling barrage still needs a much quicker beat.
        private static float Spacing(Cue cue) => cue switch
        {
            Cue.Thrown or Cue.Fire or Cue.Fall => .32f,
            Cue.Pain or Cue.Preach => .21f,
            Cue.Work or Cue.Timber => .075f,
            Cue.Splinter => .135f,
            Cue.Collapse => .3f,
            Cue.Impact or Cue.Volley => .097f,
            Cue.Spell or Cue.Voice => .061f,
            _ => .053f
        };

        internal void Play(Cue cue,AudioClip sample,float x,float z,float level,float pitch=1)
        {
            if(!sample || game.EffectsVolume==0 || level<=0)return;
            bool voice=cue==Cue.Voice, spell=cue==Cue.Spell || voice;
            Vector2 point=new(x,z);
            float gain=Position(point,spell,out float pan);
            if(gain<.012f)return;
            double now=Time.unscaledTimeAsDouble;
            int first=voice ? Crew+Magic : spell ? Crew : 0;
            int end=voice ? voices.Length : spell ? Crew+Magic : Crew;
            int slot=-1,similar=0,sounding=0;
            // One launch per cluster. A second party on the other side
            // of the screen can answer immediately in the other channel.
            for(int i=first;i<end;i++)
            {
                ref var other=ref voices[i];
                if(!other.Sample || now>=other.Expires)
                {
                    if(slot<0)slot=i;
                    continue;
                }
                sounding++;
                if(other.Sound!=cue || spell && other.Sample!=sample)continue;
                similar++;
                float delay=Abs(pan-other.Pan)>.71f ? 0 : Spacing(cue);
                if(now-other.Start<delay)return;
            }
            int limit=cue is Cue.Thrown or Cue.Fall or Cue.Fire or Cue.Collapse ? 2 : 3;
            if(slot<0 || similar>=limit)return;

            ref var v=ref voices[slot];
            // Keep nearby solitary sounds strong and leave headroom for
            // simultaneous effects without pulling down the music or UI.
            float reserve=spell?.79f:.91f;
            float duck=1f/Sqrt(1+similar*.81f+sounding*(spell?.16f:.115f));
            if(!spell)
            {
                take=(take+5)%7;
                pitch*=.969f+.011f*take;
            }
            v.Start=now;
            v.Expires=now+sample.length/Max(.2f,pitch)+.046f;
            v.Origin=point;
            v.Sound=cue;
            v.Sample=sample;
            v.Pan=pan;
            v.Level=reserve*duck*level;
            var source=v.Source;
            source.pitch=pitch;
            source.volume=v.Level*gain*(game.EffectsVolume*.01f);
            source.panStereo=pan;
            source.clip=sample;
            source.Play();
        }

        internal void Update(bool force=false)
        {
            double now=Time.unscaledTimeAsDouble;
            if(!force && now<nextMix)return;
            nextMix=now+1.0/50;
            for(int i=0;i<voices.Length;i++)
            {
                ref var v=ref voices[i];
                if(!v.Sample)continue;
                if(now>=v.Expires)
                {
                    v.Sample=null;
                    continue;
                }
                float gain=Position(v.Origin,i>=Crew,out float pan);
                var source=v.Source;
                float volume=v.Level*gain*(game.EffectsVolume*.01f);
                source.volume=force?volume:Lerp(source.volume,volume,.32f);
                source.panStereo=v.Pan=Lerp(v.Pan,pan,.32f);
            }
        }
    }
}
