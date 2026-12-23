using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        private static readonly int SunAim=Shader.PropertyToID("_SunAim");

        private void SetAimShape(int id, IslandSimulation.CastTarget? state)
        {
            // Show the area used for the first impact or the initial search.
            // A travelling or scattered effect is marked only at its origin.
            // Box masks use the grid's nearest-cell convention, not the
            // fractional position of the mouse.
            (float radius,int shape) area=id switch
            {
                3 when Residents?.IsFourTribeMatch==true => (LightningStrike.DirectRadius,0),
                2 or 3 => (1280f/512f,0),          // impulse falloff
                6 or 7 or 11 or 19 or 20 => (1.5f,1),
                17 => (WildConversion.Radius,0),
                8 => (FireDisasterCast.StormRadius,0),
                15 => (3,3),                      // Flatten, clipped corners
                18 => (0,4),                      // all tribes
                _ => (.49f,0)
            };
            int availability=state==null?0:state==IslandSimulation.CastTarget.Available?1:
                state==IslandSimulation.CastTarget.OutOfRange?-1:-2;
            terrain.SetVector(SunAim,new Vector4(area.radius,area.shape,availability,Time.unscaledTime));
        }
    }
}
