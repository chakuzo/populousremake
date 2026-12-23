using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PopulousRemake
{
    /// <summary>
    /// A subtle grade for the island camera. The command deck and text are
    /// drawn afterwards and stay crisp even when a bolt fills the screen.
    /// </summary>
    internal sealed class SunGrade : System.IDisposable
    {
        private const int Layer=30;
        private readonly GameObject source;
        private readonly VolumeProfile profile;
        private readonly UniversalAdditionalCameraData camera;
        private readonly LayerMask original;
        private readonly Bloom bloom;
        internal void SetGlow(bool enabled) => bloom.active=enabled;
        internal SunGrade(UniversalAdditionalCameraData data)
        {
            camera=data;
            original=data.volumeLayerMask;
            data.volumeLayerMask=1<<Layer;
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name="Amber and sea glass";
            bloom=profile.Add<Bloom>();
            bloom.intensity.Override(.181f);
            bloom.threshold.Override(.991f);
            bloom.scatter.Override(.49f);
            bloom.clamp.Override(4.6f);
            bloom.highQualityFiltering.Override(true);
            var shade=profile.Add<Vignette>();
            shade.color.Override(new Color(.019f,.057f,.118f));
            shade.intensity.Override(.169f);
            shade.smoothness.Override(.39f);
            var film=profile.Add<ColorAdjustments>();
            film.contrast.Override(5.4f);
            film.saturation.Override(-5.5f);
            source=new GameObject("Sky light"){layer=Layer};
            source.transform.SetParent(data.transform,false);
            var volume=source.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=9;
            volume.sharedProfile=profile;
        }
        public void Dispose()
        {
            if(camera)camera.volumeLayerMask=original;
            if(source)Object.Destroy(source);
            if(profile)
            {
                foreach(var setting in profile.components)if(setting)Object.Destroy(setting);
                Object.Destroy(profile);
            }
        }
    }
}
