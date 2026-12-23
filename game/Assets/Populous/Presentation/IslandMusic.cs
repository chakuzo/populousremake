using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace PopulousRemake
{
    internal sealed class IslandMusic : MonoBehaviour
    {
        private enum BattleActivity { Quiet, Approach, Fighting }

        private IslandSession session;
        private AudioSource output, percussion;
        private AudioClip clip;
        private readonly List<(AudioClip approach,AudioClip fighting)> drumParts = new();
        private readonly List<AudioClip> loadedClips = new();
        private UnityWebRequest request;
        private bool inferno, partsReady;
        private int sampledTurn = -1, style = -1;
        private BattleActivity activity;
        private double changeAfter;
        private bool changePending;

        internal void Initialize(IslandSession game, int volume, bool enabled)
        {
            session = game;
            inferno = game.Sim?.IsFourTribeMatch == true;
            output = gameObject.AddComponent<AudioSource>();
            output.playOnAwake = false;
            output.loop = true;
            output.priority = 32;
            if (inferno)
            {
                percussion = gameObject.AddComponent<AudioSource>();
                percussion.playOnAwake = false;
            }
            SetMix(volume, enabled);
            try
            {
                var tracks = game.Art?.GameMusic ?? OriginalVoices.MenuTracks(Path.Combine(game.Folder, "Sound"));
                StartCoroutine(Load(game.Art, tracks));
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not read the installed music list. Check the game folder.");
            }
        }

        internal void SetMix(int volume, bool enabled)
        {
            // Restore the original Unity score on every modern island. Keep
            // the reference mix available for classic audio comparisons.
            const float referenceGain = .022f;
            float level = volume / 100f;
            float gain = (inferno && !IslandHud.Modern ? referenceGain : .35f) * level;
            output.mute = !enabled;
            output.volume = gain;
            if (percussion == null) return;
            percussion.mute = !enabled;
            // Keep battle drums at their own level when the melody comes up.
            percussion.volume = .8f * referenceGain * level;
        }

        private IEnumerator Load(CharacterArt art, IReadOnlyList<string> tracks)
        {
            // The earlier player opened with the first available MUSIC_GAME
            // track. Fall through to the next entry on a partial installation.
            int first = inferno && !IslandHud.Modern && tracks.Count > 0 ? UnityEngine.Random.Range(0, tracks.Count) : 0;
            for (int i = 0; i < tracks.Count; i++)
            {
                string path = tracks[(first + i) % tracks.Count];
                yield return LoadTrack(path, true, loaded => clip = loaded);
                if (clip == null) continue;
                output.clip = clip;
                output.Play();
                Debug.Log($"Playing original game music {clip.name} ({clip.channels} channels at {clip.frequency} Hz).");
                break;
            }
            if (!inferno) yield break;
            for (int i = 0; i < Math.Min(art.FightStarts.Count, art.FightLoops.Count); i++)
            {
                string intro = art.FightStarts[i], loop = art.FightLoops[i];
                if (intro == null || loop == null) continue;
                AudioClip approach = null, fighting = null;
                yield return LoadTrack(intro, false, loaded => approach = loaded);
                yield return LoadTrack(loop, false, loaded => fighting = loaded);
                if (approach != null && fighting != null) drumParts.Add((approach, fighting));
            }
            partsReady = drumParts.Count > 0;
        }

        private IEnumerator LoadTrack(string path, bool stream, Action<AudioClip> receive)
        {
            if (path == null) yield break;
            request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path), AudioType.OGGVORBIS);
            ((DownloadHandlerAudioClip)request.downloadHandler).streamAudio = stream;
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
            {
                var loaded = DownloadHandlerAudioClip.GetContent(request);
                if (loaded != null)
                {
                    loaded.name = Path.GetFileName(path);
                    loadedClips.Add(loaded);
                    receive(loaded);
                }
            }
            request.Dispose();
            request = null;
        }

        private void LateUpdate()
        {
            if (!partsReady || session.Sim == null) return;
            var sim = session.Sim;
            if (sim.TickNumber != sampledTurn)
            {
                sampledTurn = sim.TickNumber;
                var next = ActivityOf(sim.MyShaman);
                for (int i = 0; i < sim.MyPeople.Count && next != BattleActivity.Fighting; i++)
                {
                    var other = ActivityOf(sim.MyPeople[i]);
                    if (other > next) next = other;
                }
                if (next != activity && !(activity == BattleActivity.Fighting && next == BattleActivity.Approach))
                    SetActivity(next);
            }
            if (changePending && Time.unscaledTimeAsDouble >= changeAfter) PlayPendingPart();
        }

        private static BattleActivity ActivityOf(SimUnit person)
        {
            if (!person.IsAlive) return BattleActivity.Quiet;
            if (person.TribalFight != null) return BattleActivity.Fighting;
            return person.HasAttackOrder || person.BuildingTarget != null ? BattleActivity.Approach : BattleActivity.Quiet;
        }

        private void SetActivity(BattleActivity next)
        {
            activity = next;
            changePending = true;
            if (next == BattleActivity.Approach)
            {
                if (style < 0) style = UnityEngine.Random.Range(0, drumParts.Count);
                changeAfter = Time.unscaledTimeAsDouble + 2.5;
            }
            else if (next == BattleActivity.Fighting)
            {
                if (style < 0) style = 0;
                changeAfter = Time.unscaledTimeAsDouble + .25;
            }
        }

        private void PlayPendingPart()
        {
            // Finish a sounding bar before changing it. The original allows
            // the final 50 milliseconds for the handoff to the next recording.
            if (percussion.isPlaying && (!percussion.loop || percussion.clip.length - percussion.time > .05f)) return;
            var pair = drumParts[style];
            percussion.clip = activity == BattleActivity.Fighting ? pair.fighting : pair.approach;
            percussion.loop = activity != BattleActivity.Quiet;
            percussion.Play();
            changePending = false;
        }

        private void OnDestroy()
        {
            request?.Dispose();
            foreach (var loaded in loadedClips) Destroy(loaded);
        }
    }
}
