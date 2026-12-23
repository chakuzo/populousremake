using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class OriginalVoices : IDisposable
    {
        private readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>
        {
            { "SHAM_SELECTED", new List<AudioClip>() },
            { "ZOOMIN", new List<AudioClip>() },
            { "ZOOMOUT", new List<AudioClip>() },
            { "SHAM_BRDGE", new List<AudioClip>() },
            { "ESHAM_BRDGE", new List<AudioClip>() },
            { "SHAM_INSECT", new List<AudioClip>() },
            { "ESHAM_INSECT", new List<AudioClip>() },
            { "SHAM_ERODE", new List<AudioClip>() },
            { "ESHAM_ERODE", new List<AudioClip>() },
            { "SP_ERODE", new List<AudioClip>() },
            { "SHAM_QUAKE", new List<AudioClip>() },
            { "ESHAM_QUAKE", new List<AudioClip>() },
            { "SP_QUAKE", new List<AudioClip>() },
            { "LANDSPLIT", new List<AudioClip>() },
            { "VOLCANO_FIRE", new List<AudioClip>() },
            { "ONFIRE", new List<AudioClip>() },
            { "SHAM_FSTORM", new List<AudioClip>() },
            { "ESHAM_FSTORM", new List<AudioClip>() },
            { "SP_FIRESTORM", new List<AudioClip>() },
            { "SHAM_VOLCANO", new List<AudioClip>() },
            { "ESHAM_VOLCANO", new List<AudioClip>() },
            { "SP_VOLC_START", new List<AudioClip>() },
            { "SP_VOLC_RISE", new List<AudioClip>() },
            { "SHOT_VOLCANO", new List<AudioClip>() },
            { "SHAM_FLATTEN", new List<AudioClip>() },
            { "ESHAM_FLATTEN", new List<AudioClip>() },
            { "SP_FLATTEN", new List<AudioClip>() },
            { "SHAM_INVIS", new List<AudioClip>() },
            { "ESHAM_INVIS", new List<AudioClip>() },
            { "SHAM_WRATH", new List<AudioClip>() },
            { "ESHAM_WRATH", new List<AudioClip>() },
            { "SP_WRATH", new List<AudioClip>() },
            { "SHAM_BLOODLUST", new List<AudioClip>() },
            { "ESHAM_BLOODLUST", new List<AudioClip>() },
            { "SHAM_TELEPORT", new List<AudioClip>() },
            { "ESHAM_TELEPORT", new List<AudioClip>() },
            { "SHAM_SHIELD", new List<AudioClip>() },
            { "ESHAM_SHIELD", new List<AudioClip>() },
            { "INVIS", new List<AudioClip>() },
            { "SHAM_WIND", new List<AudioClip>() },
            { "ESHAM_WIND", new List<AudioClip>() },
            { "SP_WHIRLWIND", new List<AudioClip>() },
            { "SHAM_SWAMP", new List<AudioClip>() },
            { "ESHAM_SWAMP", new List<AudioClip>() },
            { "SP_SWAMP", new List<AudioClip>() },
            { "GHOST_DIE", new List<AudioClip>() },
            { "ESHAMAN_DIE", new List<AudioClip>() },
            { "W_SPLASH", new List<AudioClip>() },
            { "REIN_BUILD", new List<AudioClip>() },
            { "DROWN", new List<AudioClip>() },
            { "SHAM_GHOST", new List<AudioClip>() },
            { "ESHAM_GHOST", new List<AudioClip>() },
            { "SP_GHOST", new List<AudioClip>() },
            { "SHAM_ANGEL", new List<AudioClip>() },
            { "ESHAM_ANGEL", new List<AudioClip>() },
            { "SP_ANGEL", new List<AudioClip>() },
            { "ANGEL_APPEAR", new List<AudioClip>() },
            { "ANGEL_WINGFLAP", new List<AudioClip>() },
            { "ANGEL_BLAST", new List<AudioClip>() },
            { "ANGEL_FALL", new List<AudioClip>() },
            { "ANGEL_LAND", new List<AudioClip>() },
            { "INVIS_OFF", new List<AudioClip>() },
            { "HYPNOTISE", new List<AudioClip>() },
            { "SHAM_HYPNO", new List<AudioClip>() },
            { "ESHAM_HYPNO", new List<AudioClip>() },
            { "SHAM_CONVERT", new List<AudioClip>() },
            { "ESHAM_CONVERT", new List<AudioClip>() },
            { "CONVERT_WILD", new List<AudioClip>() },
            { "CONVERT", new List<AudioClip>() },
            { "HEADPRAY", new List<AudioClip>() },
            { "PREACH", new List<AudioClip>() },
            { "ENEMY_PREACH", new List<AudioClip>() },
            { "SET_ALIGHT", new List<AudioClip>() },
            { "BOW_PRE", new List<AudioClip>() },
            { "OK1_PRE", new List<AudioClip>() }, { "OK2_PRE", new List<AudioClip>() },
            { "OK3_PRE", new List<AudioClip>() }, { "OK99_PRE", new List<AudioClip>() },
            { "BOW_SPY", new List<AudioClip>() },
            { "OK1_SPY", new List<AudioClip>() },
            { "OK2_SPY", new List<AudioClip>() }, { "OK3_SPY", new List<AudioClip>() },
            { "OK99_SPY", new List<AudioClip>() },
            { "SP_INSECT", new List<AudioClip>() },
            { "SHAM_BLAST", new List<AudioClip>() },
            { "ESHAM_BLAST", new List<AudioClip>() },
            { "EXPLOSION_1", new List<AudioClip>() },
            { "SHAM_LGHTNG", new List<AudioClip>() },
            { "ESHAM_LGHTNG", new List<AudioClip>() },
            { "SP_LIGHTNING", new List<AudioClip>() },
            { "SP_BLAST", new List<AudioClip>() },
            { "DISCOVERY", new List<AudioClip>() },
            { "DISCOVERY_S", new List<AudioClip>() },
            { "PUSH", new List<AudioClip>() },
            { "INFO_DROP", new List<AudioClip>() },
            { "INFO_BOUNCE", new List<AudioClip>() },
            { "CHOP_WOOD", new List<AudioClip>() },
            { "WOOD_STRESS", new List<AudioClip>() },
            { "BLDG_EXPLODE", new List<AudioClip>() },
            { "BRANCH_BREAK", new List<AudioClip>() },
            { "SHRAPNEL", new List<AudioClip>() },
            { "STOMP", new List<AudioClip>() },
            { "BUILD", new List<AudioClip>() },
            { "PUNCH", new List<AudioClip>() },
            { "SWORD", new List<AudioClip>() },
            { "LIFT_WOOD", new List<AudioClip>() },
            { "DROP_WOOD", new List<AudioClip>() },
            { "FLESH_HIT", new List<AudioClip>() },
            { "FIGHT_ALARM", new List<AudioClip>() },
            { "FLESH_OUCH", new List<AudioClip>() },
            { "DIE", new List<AudioClip>() },
            { "SHAMAN_DIE", new List<AudioClip>() },
            { "INTO_AIR", new List<AudioClip>() },
            { "BUILD_BRIDGE", new List<AudioClip>() },
            { "SP_LND_BRDGE", new List<AudioClip>() },
            { "BOW", new List<AudioClip>() },
            { "SHAM_AFFIRM", new List<AudioClip>() },
            { "OK1", new List<AudioClip>() }
        };
        private readonly Dictionary<string, int> next = new Dictionary<string, int>();
        private bool varySpellSamples;
        internal AudioClip ShoreAmbience { get; private set; }
        internal readonly List<string> GameMusic = new List<string>();
        internal readonly List<string> FightStarts = new List<string>();
        internal readonly List<string> FightLoops = new List<string>();

        private static bool Optional(string key) =>
            key == "SP_LND_BRDGE" ||
            key is "ESHAM_BRDGE" or "ESHAM_ERODE" or "ESHAM_QUAKE" or "ESHAM_FSTORM" or "ESHAM_VOLCANO" ||
            key is "ESHAM_FLATTEN" or "ESHAM_WRATH" or "ESHAM_BLOODLUST" or "ESHAM_TELEPORT" ||
            key is "BLDG_EXPLODE" or "BRANCH_BREAK" or "SHRAPNEL" ||
            key is "LIFT_WOOD" or "DROP_WOOD" or "SWORD" or "FLESH_HIT" or "FLESH_OUCH" ||
            key is "ZOOMIN" or "ZOOMOUT" or "SHAM_WRATH" or "SP_WRATH" or "SHAM_TELEPORT" or "SHAM_BLOODLUST" ||
            key is "SHAM_ERODE" or "SP_ERODE" or "SHAM_QUAKE" or "SP_QUAKE" or "LANDSPLIT" or "VOLCANO_FIRE" or "ONFIRE" ||
            key is "SHAM_WIND" or "ESHAM_WIND" or "SP_WHIRLWIND" or "SHAM_SWAMP" or "ESHAM_SWAMP" or "SP_SWAMP" ||
            key is "ESHAMAN_DIE" or "W_SPLASH" or "REIN_BUILD" or "DROWN" or "GHOST_DIE" or "SHAM_GHOST" or "ESHAM_GHOST" or "SP_GHOST" or "SHAM_ANGEL" or "ESHAM_ANGEL" or "SP_ANGEL" or "ANGEL_APPEAR" or "ANGEL_WINGFLAP" or "ANGEL_BLAST" or "ANGEL_FALL" or "ANGEL_LAND" ||
            key == "SHAM_FSTORM" || key == "SP_FIRESTORM" || key == "SHAM_VOLCANO" ||
            key == "SP_VOLC_START" || key == "SP_VOLC_RISE" || key == "SHOT_VOLCANO" || key == "SHAM_FLATTEN" || key == "SP_FLATTEN" || key == "SHAM_INVIS" || key == "ESHAM_INVIS" || key == "SHAM_SHIELD" || key == "ESHAM_SHIELD" || key == "INVIS" || key == "INVIS_OFF" || key == "HYPNOTISE" || key == "SHAM_HYPNO" || key == "ESHAM_HYPNO" ||
            key == "SEA_AMB_LOOP" || key == "SHAM_AFFIRM" || key == "OK1" ||
            key == "SHAM_CONVERT" || key == "ESHAM_CONVERT" || key == "CONVERT_WILD" || key == "CONVERT" ||
            key == "HEADPRAY" || key == "PREACH" || key == "ENEMY_PREACH" || key == "SET_ALIGHT" ||
            key is "BOW_PRE" or "OK1_PRE" or "OK2_PRE" or "OK3_PRE" or "OK99_PRE" or "BOW_SPY" or "OK1_SPY" or "OK2_SPY" or "OK3_SPY" or "OK99_SPY" ||
            key is "ESHAM_BLAST" or "ESHAM_LGHTNG" or "ESHAM_INSECT" ||
            key == "SHAM_INSECT" || key == "SP_INSECT" || key == "SHAM_BLAST" || key == "EXPLOSION_1" || key == "SHAM_LGHTNG" || key == "SP_LIGHTNING" || key == "SP_BLAST" ||
            key == "DISCOVERY" || key == "DISCOVERY_S" || key == "FIGHT_ALARM" || key == "PUSH" || key == "PUNCH" ||
            key == "DIE" || key == "SHAMAN_DIE" || key == "INTO_AIR" ||
            key is "INFO_DROP" or "INFO_BOUNCE" || key == "CHOP_WOOD" || key == "WOOD_STRESS" || key == "STOMP" || key == "BUILD";

        internal static IReadOnlyList<string> MenuTracks(string folder)
        {
            using var sounds = new OriginalVoices();
            sounds.Load(folder, false, musicOnly:true);
            return sounds.GameMusic;
        }

        internal void Load(string folder, bool infernoSoundscape, bool musicOnly=false)
        {
            varySpellSamples = infernoSoundscape;
            bool landscape = infernoSoundscape && !IslandHud.Modern;
            if (landscape)
                foreach (string cue in LandscapeAmbience.Cues) clips.Add(cue,new List<AudioClip>());
            foreach (string line in File.ReadLines(Path.Combine(folder, "sounds.txt")))
            {
                int colon = line.IndexOf(':');
                if (colon < 0) continue;
                string key = line.Substring(0, colon).Trim();
                if (musicOnly && key != "MUSIC_GAME") continue;
                List<string> tracks = key switch
                {
                    "MUSIC_GAME" => GameMusic,
                    "MUSIC_FIGHT_START" => FightStarts,
                    "MUSIC_FIGHT" => FightLoops,
                    _ => null
                };
                bool music = tracks != null;
                bool optional = Optional(key) || landscape && LandscapeAmbience.IsCue(key);
                if (infernoSoundscape && key == "SEA_AMB_LOOP") continue;
                if (!clips.TryGetValue(key, out var variants) && !optional && !music) continue;
                foreach (var name in line.Substring(colon + 1).Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (name != Path.GetFileName(name) || !name.EndsWith(music ? ".ogg" : ".wav", StringComparison.OrdinalIgnoreCase))
                    {
                        if (music) tracks.Add(null);
                        if (optional || music) continue;
                        throw new InvalidDataException("Expected a local WAV filename in sounds.txt.");
                    }
                    string path = Path.Combine(folder, name);
                    if (music)
                    {
                        // Preserve the variant index across the two percussion lists.
                        tracks.Add(File.Exists(path) ? path : null);
                        continue;
                    }
                    try
                    {
                        if (key == "SEA_AMB_LOOP")
                        {
                            ShoreAmbience ??= ReadWave(path);
                            break;
                        }
                        variants.Add(ReadWave(path));
                    }
                    catch (Exception ex) when (optional && (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException))
                    {
                        // Accept installations that only have some of the optional cues.
                    }
                }
            }
            if (musicOnly) return;
            foreach (var entry in clips)
            {
                if (entry.Value.Count == 0 && !Optional(entry.Key) && !LandscapeAmbience.IsCue(entry.Key))
                    throw new InvalidDataException($"Missing Enhanced Edition sound event {entry.Key}.");
                next[entry.Key] = 0;
            }
        }

        internal AudioClip Next(string key)
        {
            var variants = clips[key];
            if (variants.Count == 0) return null;
            // Consecutive Inferno casts can choose the same incantation, crack or explosion.
            if (varySpellSamples && (key.StartsWith("ESHAM_", StringComparison.Ordinal) ||
                key.StartsWith("SHAM_", StringComparison.Ordinal) && key != "SHAM_SELECTED" && key != "SHAM_AFFIRM" ||
                key is "SP_BLAST" or "SP_LIGHTNING" or "EXPLOSION_1" or "SHAM_AFFIRM" || key.StartsWith("OK", StringComparison.Ordinal)))
                return variants[UnityEngine.Random.Range(0,variants.Count)];
            // A sermon phrase or ground-hazard sample can repeat immediately.
            if (key is "HEADPRAY" or "PREACH" or "ENEMY_PREACH" or "SP_SWAMP" or "SP_WHIRLWIND" || LandscapeAmbience.IsCue(key)) return variants[UnityEngine.Random.Range(0,variants.Count)];
            var index = next[key];
            next[key] = (index + 1) % variants.Count;
            return variants[index];
        }

        private static AudioClip ReadWave(string path)
        {
            var data = File.ReadAllBytes(path);
            using var reader = new BinaryReader(new MemoryStream(data), Encoding.ASCII);
            string ChunkName() => Encoding.ASCII.GetString(reader.ReadBytes(4));
            if (ChunkName() != "RIFF") throw new InvalidDataException($"Expected RIFF in {path}.");
            reader.ReadUInt32();
            if (ChunkName() != "WAVE") throw new InvalidDataException($"Expected WAVE in {path}.");
            ushort channels = 0;
            int rate = 0, offset = 0, length = 0;
            var stream = reader.BaseStream;
            while (stream.Position + 8 <= data.Length)
            {
                string name = ChunkName();
                int size = reader.ReadInt32();
                int start = (int)stream.Position;
                if (size < 0 || size > data.Length - start) throw new InvalidDataException($"Truncated WAV in {path}.");
                if (name == "fmt ")
                {
                    if (size < 16 || reader.ReadUInt16() != 1) throw new InvalidDataException($"Expected PCM audio in {path}.");
                    channels = reader.ReadUInt16();
                    rate = reader.ReadInt32();
                    reader.ReadUInt32(); // byte rate
                    reader.ReadUInt16(); // block align
                    if (reader.ReadUInt16() != 16) throw new InvalidDataException($"Expected 16-bit audio in {path}.");
                }
                else if (name == "data") { offset = start; length = size; }
                stream.Position = (long)start + size + (size & 1);
            }
            if (channels == 0 || channels > 8 || rate <= 0 || length == 0 || length % (2 * channels) != 0)
                throw new InvalidDataException($"Invalid PCM format in {path}.");
            var samples = new float[length / 2];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = BitConverter.ToInt16(data, offset + i * 2) / 32768f;
            var clip = AudioClip.Create(Path.GetFileNameWithoutExtension(path), samples.Length / channels, channels, rate, false);
            if (clip.SetData(samples, 0)) return clip;
            UnityEngine.Object.Destroy(clip);
            throw new InvalidDataException($"Unity could not load the PCM samples in {path}.");
        }

        public void Dispose()
        {
            if (ShoreAmbience != null) UnityEngine.Object.Destroy(ShoreAmbience);
            ShoreAmbience = null;
            foreach (var variants in clips.Values)
            {
                foreach (var clip in variants) UnityEngine.Object.Destroy(clip);
                variants.Clear();
            }
        }
    }
}
