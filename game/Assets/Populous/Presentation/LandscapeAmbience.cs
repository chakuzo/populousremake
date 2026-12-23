using System;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class LandscapeAmbience : MonoBehaviour
    {
        // The native mixer keeps the three strongest beds, in this order on a tie.
        internal static readonly string[] Cues = {
            "HELLLAND_AMB_LOOP", "HELLCOAST_AMB_LOOP", "HELLHIGH_LAND_AMB_LOOP", "SPACE_AMB_LOOP",
            "HELLSEA_AMB_LOOP", "SPOT_AMBIENT3", "SPACE_AMB"
        };
        internal static bool IsCue(string key) => Array.IndexOf(Cues,key)>=0;

        private const int Land=0, Coast=1, High=2, Space=3, Sea=4;
        private const int Radius=31, Width=Radius*2+1;
        private readonly float[] depths=new float[Width*Width];
        private readonly byte[] surfaces=new byte[Width*Width];
        private readonly int[] weights=new int[5];
        private readonly AudioSource[] beds=new AudioSource[5];
        private AudioSource spots;
        private IslandSession game;
        private IslandHud hud;
        private Matrix4x4 lastProjection;
        private uint lastRevision;
        private bool globe, sampledGround, visibleTrees;
        private float nextSample;

        internal void Initialize(IslandSession owner,IslandHud controls)
        {
            game=owner;
            hud=controls;
            for (int i=0;i<beds.Length;i++)
            {
                beds[i]=gameObject.AddComponent<AudioSource>();
                beds[i].playOnAwake=false;
            }
            spots=owner.RegisterEffectSource(gameObject.AddComponent<AudioSource>(),.22f);
        }

        private void LateUpdate()
        {
            if (game?.Sim==null) return;
            if (Time.unscaledTime>=nextSample || globe!=hud.WorldView)
            {
                globe=hud.WorldView;
                nextSample=Time.unscaledTime+.22f;
                if (globe)
                {
                    Array.Clear(weights,0,weights.Length);
                    weights[Space]=255;
                    sampledGround=false;
                }
                else
                {
                    var camera=game.Rig.Camera;
                    var projection=camera.projectionMatrix*camera.worldToCameraMatrix;
                    if (!sampledGround || lastRevision!=game.Map.HeightRevision || !projection.Equals(lastProjection))
                    {
                        SampleGround(projection);
                        lastProjection=projection;
                        lastRevision=game.Map.HeightRevision;
                        sampledGround=true;
                    }
                    visibleTrees=HasVisibleTree(camera,game.Rig.Focus);
                }
            }
            float fullVolume=.125f*(game.EffectsVolume/100f);
            for (int i=0;i<beds.Length;i++)
            {
                var voice=beds[i];
                if (weights[i]<=0)
                {
                    if (voice.isPlaying) voice.Stop();
                    continue;
                }
                voice.volume=fullVolume*Mathf.Min(weights[i],256)/256f;
                if (voice.isPlaying) continue;
                voice.clip=game.Art.LandscapeSound(Cues[i]);
                if (voice.clip) voice.Play();
            }
            if ((globe || visibleTrees) && UnityEngine.Random.value<1-Mathf.Pow(127/128f,60*Time.unscaledDeltaTime))
            {
                var spot=game.Art.LandscapeSound(Cues[globe ? 6 : 5]);
                if (spot) spots.PlayOneShot(spot);
            }
        }

        private void SampleGround(Matrix4x4 projection)
        {
            Array.Clear(weights,0,weights.Length);
            Vector2 focus=game.Rig.Focus;
            int x0=Mathf.RoundToInt(focus.x), z0=Mathf.RoundToInt(focus.y);
            float closest=float.PositiveInfinity, farthest=0;
            int count=0;
            // The software renderer counts two near-field triangles per terrain cell.
            // Project their cell centre onto the current Unity view, including the planet's bend.
            for (int z=z0-Radius;z<=z0+Radius;z++)
            for (int x=x0-Radius;x<=x0+Radius;x++)
            {
                int sum=game.Map.GetHeight(x,z)+game.Map.GetHeight(x+1,z)+
                    game.Map.GetHeight(x,z+1)+game.Map.GetHeight(x+1,z+1);
                float dx=x-focus.x,dz=z-focus.y;
                float y=sum*(.25f*WorldMap.HeightScale)-WorldLandscape.Curvature*(dx*dx+dz*dz);
                var clip=projection*new Vector4(x,y,z,1);
                if (clip.w<=0 || Mathf.Abs(clip.x)>clip.w || Mathf.Abs(clip.y)>clip.w) continue;
                depths[count]=clip.w;
                surfaces[count++]=(byte)(sum==0 ? Sea : sum>4*512 ? High : Land);
                closest=Mathf.Min(closest,clip.w);
                farthest=Mathf.Max(farthest,clip.w);
            }
            float middle=(closest+farthest)*.5f;
            int total=0;
            for (int i=0;i<count;i++)
            {
                if (depths[i]>middle) continue;
                weights[surfaces[i]]+=2;
                total+=2;
            }
            if (total>0)
            {
                weights[Coast]=2*Mathf.Min(weights[Land],weights[Sea]);
                weights[Land]=256*weights[Land]/total;
                weights[High]=256*weights[High]/total;
                weights[Sea]=256*weights[Sea]/total;
                int weakest=Land;
                foreach (int index in GroundBeds)
                    if (weights[index]<=weights[weakest]) weakest=index;
                weights[weakest]=0;
            }
        }

        private bool HasVisibleTree(Camera camera,Vector2 focus)
        {
            for (int i=0;i<game.Sim.WoodSources.Count;i++)
            {
                var tree=game.Sim.WoodSources[i];
                if (tree.IsLoose || tree.TreeScale==0) continue;
                float x=WorldMap.Near(tree.X,focus.x),z=WorldMap.Near(tree.Z,focus.y);
                if (Mathf.Abs(x-focus.x)>Radius || Mathf.Abs(z-focus.y)>Radius) continue;
                var view=camera.WorldToViewportPoint(game.WorldPoint(x,z)+Vector3.up);
                if (view.z<=0 || view.x<0 || view.x>1 || view.y<0 || view.y>1) continue;
                return true;
            }
            return false;
        }

        private static readonly int[] GroundBeds={Land,Coast,High,Sea};
    }
}
