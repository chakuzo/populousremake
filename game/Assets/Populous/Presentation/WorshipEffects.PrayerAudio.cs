using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class WorshipEffects
    {
        private readonly AudioSource[] prayerVoices = new AudioSource[5];
        private readonly SimUnit[] singers = new SimUnit[5];
        private int nextPrayerVoice;

        internal bool TryPlayPrayer(SimUnit person)
        {
            int turn = game.Sim.TickNumber;
            if (panel.WorldView || turn < nextPrayerVoice) return false;
            var focus = game.Rig.Focus;
            var offset = new Vector2(WorldMap.Near(person.X, focus.x) - focus.x,
                                     WorldMap.Near(person.Z, focus.y) - focus.y);
            float gain = .125f * Mathf.Clamp01(1f - offset.magnitude / 20f);
            if (gain <= 0) return false;

            int free = -1;
            for (int i = 0; i < prayerVoices.Length; i++)
            {
                if (prayerVoices[i] && prayerVoices[i].isPlaying)
                {
                    if (singers[i] == person) return false;
                }
                else if (free < 0) free = i;
            }
            if (free < 0) return false;
            var clip = game.Art.PrayerVoice();
            if (!clip) return false;
            var source = prayerVoices[free];
            if (!source) prayerVoices[free] = source = game.RegisterEffectSource(gameObject.AddComponent<AudioSource>());
            var right = game.Rig.Camera.transform.right;
            source.panStereo = Mathf.Clamp((offset.x * right.x + offset.y * right.z) / 10f, -.7f, .7f);
            source.PlayOneShot(clip, gain);
            singers[free] = person;
            nextPrayerVoice = turn + 3;
            return true;
        }
    }
}
