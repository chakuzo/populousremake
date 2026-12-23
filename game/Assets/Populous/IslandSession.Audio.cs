using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class IslandSession
    {
        internal int MasterVolume { get; private set; }
        internal int MusicVolume { get; private set; }
        internal int EffectsVolume { get; private set; }
        internal bool MusicEnabled { get; private set; }

        internal BattlefieldMix FieldAudio {get; private set;}
        private IslandMusic music;
        private AudioSource eventSource;
        private double nextEventCue;

        internal void NotifyIslandEvent()
        {
            if(!island || Art==null || RestoringSpellViews || Table?.CatchingUp==true ||
                Table?.Rebuilding==true || Time.unscaledTimeAsDouble<nextEventCue ||
                MasterVolume==0 || EffectsVolume==0)return;
            var clip=Art.FightSound("INFO_DROP") ?? Art.FightSound("INFO_BOUNCE");
            if(!clip){PlayButton(ButtonNote.On);return;}
            if(!eventSource)
            {
                eventSource=RegisterEffectSource(island.AddComponent<AudioSource>(),.35f);
                eventSource.spatialBlend=0;
            }
            nextEventCue=Time.unscaledTimeAsDouble+Mathf.Max(.9f,clip.length);
            eventSource.PlayOneShot(clip);
        }
        private readonly List<(AudioSource source, float baseVolume)> effectSources = new();
        private readonly List<(AudioSource source, float x, float z)> spellSounds = new();
        private bool audioSettingsDirty;
        private int lastAngelSoundTurn;

        private void LoadAudioSettings()
        {
            MasterVolume = ReadVolume("GameMasterVolume");
            MusicVolume = ReadVolume("GameMusicVolume");
            EffectsVolume = ReadVolume("GameEffectsVolume");
            MusicEnabled = PlayerPrefs.GetInt("GameMusicEnabled", 1) != 0;
            AudioListener.volume = MasterVolume / 100f;
        }

        private static int ReadVolume(string key) => Mathf.Clamp(PlayerPrefs.GetInt(key, 100), 0, 100);

        internal void SetMasterVolume(int percent)
        {
            percent = Mathf.Clamp(percent, 0, 100);
            if (MasterVolume == percent) return;
            MasterVolume = percent;
            AudioListener.volume = percent / 100f;
            StoreAudioSetting("GameMasterVolume", percent);
        }

        internal void SetMusicVolume(int percent)
        {
            percent = Mathf.Clamp(percent, 0, 100);
            if (MusicVolume == percent) return;
            MusicVolume = percent;
            if (music != null) music.SetMix(percent, MusicEnabled);
            StoreAudioSetting("GameMusicVolume", percent);
        }

        internal void SetMusicEnabled(bool enabled)
        {
            if (MusicEnabled == enabled) return;
            MusicEnabled = enabled;
            if (music != null) music.SetMix(MusicVolume, enabled);
            StoreAudioSetting("GameMusicEnabled", enabled ? 1 : 0);
            SaveAudioSettings();
        }

        internal void SetEffectsVolume(int percent)
        {
            percent = Mathf.Clamp(percent, 0, 100);
            if (EffectsVolume == percent) return;
            EffectsVolume = percent;
            float scale = percent / 100f;
            foreach (var (source, baseVolume) in effectSources)
                if (source != null) source.volume = baseVolume * scale;
            FieldAudio?.Update(true);
            StoreAudioSetting("GameEffectsVolume", percent);
        }

        internal AudioSource RegisterEffectSource(AudioSource source, float baseVolume = 1f)
        {
            // Spell emitters live only for the duration of their effect.
            effectSources.RemoveAll(entry => entry.source == null);
            effectSources.Add((source, baseVolume));
            source.playOnAwake = false;
            source.volume = baseVolume * (EffectsVolume / 100f);
            return source;
        }

        internal void PlayIncantation(Tribe owner, string spell, float x, float z, int startTurn)
        {
            if (RestoringSpellViews || startTurn != Sim.TickNumber) return;
            string bank = (owner == Sim.Viewer ? "SHAM_" : "ESHAM_") + spell;
            var clip=Art.FightSound(bank);
            if(FieldAudio!=null)FieldAudio.Play(BattlefieldMix.Cue.Voice,clip,x,z,.56f);
            else PlaySpellSound(clip,owner,x,z,.56f);
        }

        internal void PlayIncantation(Tribe owner, string spell, LandBridgeFlight flight, int startTurn)
        {
            var origin = flight.LaunchPoint;
            PlayIncantation(owner, spell, origin.x, origin.z, startTurn);
        }

        // One channel per sounding sample lets a launch, impact and voice overlap with
        // independent pitch and position. The sound can finish after the spell mesh expires.
        internal void PlaySpellSound(AudioClip clip, Tribe owner, float x, float z, float gain, float pitch = 1f)
        {
            if (!clip || !Sim.IsFourTribeMatch && !SpellAudible(owner, x, z)) return;
            if(FieldAudio!=null)
            {
                FieldAudio.Play(BattlefieldMix.Cue.Spell,clip,x,z,gain,pitch);
                return;
            }
            int index = 0;
            while (index < spellSounds.Count && spellSounds[index].source.isPlaying) index++;
            AudioSource source;
            if (index == spellSounds.Count)
            {
                source = island.AddComponent<AudioSource>();
                source.playOnAwake = false;
                if (!Sim.IsFourTribeMatch) RegisterEffectSource(source);
                spellSounds.Add((source, x, z));
            }
            else
            {
                source = spellSounds[index].source;
                spellSounds[index] = (source, x, z);
            }

            source.pitch = pitch;
            if (Sim.IsFourTribeMatch)
            {
                PositionSpellSound(source, x, z);
                gain *= 1.08f * SpellPanHeadroom;
            }
            source.PlayOneShot(clip, gain);
        }

        private void UpdateSpellSounds()
        {
            FieldAudio?.Update();
            if (!Sim.IsFourTribeMatch) return;
            int now=Sim.TickNumber;
            if (now!=lastAngelSoundTurn)
            {
                foreach (var angel in Sim.Angels)
                {
                    int age=now-angel.Born;
                    int before=lastAngelSoundTurn-angel.Born;
                    void Sound(string cue,float level,float pitch=1) =>
                        PlaySpellSound(Art.FightSound(cue),angel.Tribe,angel.X,angel.Z,level,pitch);
                    bool Passed(int turn)=>turn>lastAngelSoundTurn && turn<=now;
                    if(angel.Departing)
                    {
                        if(Passed(angel.DiedAt+1))Sound("ANGEL_BLAST",.39f,1.04f);
                        if(Passed(angel.DiedAt+8))Sound("ANGEL_WINGFLAP",.63f,1.18f);
                        continue;
                    }
                    if(!angel.Alive)
                    {
                        if(Passed(angel.DiedAt))Sound("ANGEL_FALL",.72f,.81f);
                        if(Passed(angel.DiedAt+15))
                            Sound(Map.SurfaceHeight(angel.X,angel.Z)<.015f?"W_SPLASH":"ANGEL_LAND",.73f,.83f);
                        continue;
                    }
                    int Downstroke(int t)=>Mathf.FloorToInt((SkySpirit.WingCycle(t)-1.68f)/(2*Mathf.PI));
                    if(Downstroke(age)>Downstroke(before) && angel.Hunt.Current!=AngelHunt.Phase.Dive)
                        Sound("ANGEL_WINGFLAP",angel.CapturedAt>=0?.64f:.49f,.88f);
                    if(Passed(angel.CapturedAt))
                        Sound(angel.Hunt.RoofPickup?"WOOD_STRESS":"INTO_AIR",.51f,.91f);
                    if(Passed(angel.BiteTurn))Sound("FLESH_HIT",.58f,.74f);
                    int ignition=angel.Fire.Start;
                    if(Passed(ignition))Sound("ANGEL_BLAST",.67f,.84f);
                    if(Passed(ignition+5))Sound("ANGEL_BLAST",.44f,1.06f);
                }
                lastAngelSoundTurn=now;
            }
            foreach (var (source, x, z) in spellSounds)
                if (source.isPlaying) PositionSpellSound(source, x, z);
        }

        // Reserve enough source gain for the loud channel of a fully panned mono clip.
        private const float SpellPanHeadroom = 1.21f;

        internal void PositionSpellSound(AudioSource source, float x, float z, float gain = 1f)
        {
            if (!Sim.IsFourTribeMatch) return;
            if(FieldAudio!=null)
            {
                FieldAudio.Follow(source,x,z,gain);
                return;
            }
            var focus = Rig.Focus;
            float dx = WorldMap.Near(x, focus.x) - focus.x;
            float dz = WorldMap.Near(z, focus.y) - focus.y;
            float angle = Rig.Heading * Mathf.Deg2Rad;
            float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            float side = dx * cos - dz * sin;
            // At opening zoom the loudest area is about eight cells behind the
            // focus. A spell behind the listener fades faster than one ahead.
            float depth = dx * sin + dz * cos + 8.5f;
            float scaledDepth = depth * (depth < 0 ? 1.5f : .95f);
            float distance = Mathf.Sqrt(side * side + scaledDepth * scaledDepth);
            float falloff = 1f / (1f + .4f * Mathf.Max(0, distance - 6f));
            falloff *= Mathf.Lerp(.935f, 1f, Mathf.InverseLerp(6f, 8.5f, distance));
            falloff *= Mathf.Clamp01((32f - distance) / 8f);

            float radiusSq = side * side + depth * depth;
            float direction = Mathf.Abs(side) / Mathf.Sqrt(Mathf.Max(.001f, radiusSq));
            float balance = Mathf.Sign(side) * Mathf.Min(.66f * direction, Mathf.Abs(side) / Mathf.Sqrt(radiusSq + 64f));
            // The original splits linear amplitude between channels. Unity
            // uses constant-power panning. Adjust both controls to reproduce it.
            float power = 1f + balance * balance;
            float pan = 2f * balance / power;
            float volume = EffectsVolume / 100f * gain * falloff * Mathf.Sqrt(power) / SpellPanHeadroom;
            float blend = source.isPlaying && EffectsVolume > 0 ? 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime) : 1f;
            source.panStereo = Mathf.Lerp(source.panStereo, pan, blend);
            source.volume = Mathf.Lerp(source.volume, volume, blend);
        }

        private void StoreAudioSetting(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            audioSettingsDirty = true;
            CancelInvoke(nameof(SaveAudioSettings));
            Invoke(nameof(SaveAudioSettings), .5f);
        }

        private void SaveAudioSettings()
        {
            if (!audioSettingsDirty) return;
            PlayerPrefs.Save();
            audioSettingsDirty = false;
        }
    }
}
