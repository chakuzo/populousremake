using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    public sealed partial class WorldLandscape
    {
        private Texture2D faultMask;
        private byte[] faultPixels;
        private readonly List<int> paintedFaults=new();
        private int lastFaultTurn=-1;
        private string lavaFolder;

        // The island can remain unbuildable long after the molten front has
        // passed. Keep a separate scar until the simulation releases the site.
        private static byte Magma(IslandSimulation.LandDamage damage,int turn)
        {
            int from=turn-damage.HotFrom, after=turn-damage.HotUntil;
            if(from<0)return (byte)Mathf.Max(0,130+from*38);
            if(after<0)return (byte)Mathf.Min(255,208+from*19);
            return (byte)Mathf.RoundToInt(202*Mathf.SmoothStep(1,0,after/23f));
        }

        private void RegrowField(int cell)
        {
            int x=cell%WorldMap.Width,z=cell/WorldMap.Width;
            sow[(z/ChunkSize)*Chunks+x/ChunkSize]=true;
        }
        internal Vector3 EarthquakeOffset { get; private set; }

        private void UpdateFaultGround(IslandSimulation sim,int turn,float fraction)
        {
            float shake=Mathf.Max(sim.QuakeShake(focus.x,focus.y),sim.VolcanoShake(focus.x,focus.y));
            float time=turn+fraction;
            EarthquakeOffset=new Vector3(Mathf.Sin(time*2.53f),Mathf.Sin(time*3.17f),Mathf.Cos(time*2.81f))*(shake*.33f);
            if (lavaFolder==null || lastFaultTurn==turn || (sim.ScorchedGround.Count==0 && paintedFaults.Count==0)) return;
            bool modern=IslandHud.Modern;
            int stride=modern ? 4 : 1;
            if (!faultMask)
            {
                if(!IslandHud.Modern)
                {
                    byte[] tiles=File.ReadAllBytes(Path.Combine(lavaFolder,"alavaa.dat"));
                    if (tiles.Length!=64*64*32) throw new InvalidDataException("Unexpected original lava texture bank size.");
                    // The texture animates sixteen intensity levels. The software-rendered
                    // Inferno flow concentrates on orange and ochre, with darker floating crust.
                    int[] ramp={235,122,123,123,124,124,153,153,152,154,126,237,135,134,133,131};
                    var colours=new Color32[tiles.Length];
                    for (int i=0;i<tiles.Length;i++) colours[i]=globePalette[ramp[tiles[i]&15]];
                    var lava=new Texture2D(64,64*32,TextureFormat.RGBA32,false,false){name="Inferno lava"};
                    lava.SetPixels32(colours);lava.Apply(false,true);
                    resources.Add(lava);
                    terrain.SetTexture("_LavaTexture",lava);
                }
                faultMask=new Texture2D(map.Size,map.Size,modern ? TextureFormat.RGBA32 : TextureFormat.R8,false,true){name="Damaged ground"};
                faultPixels=new byte[map.Size*map.Size*stride];
                resources.Add(faultMask);
                terrain.SetTexture("_FaultMask",faultMask);
                terrain.SetInteger("_HasFaults",1);
            }
            bool dirty=false;
            for (int i=paintedFaults.Count-1;i>=0;i--)
            {
                int cell=paintedFaults[i];
                if (sim.ScorchedGround.ContainsKey(cell)) continue;
                System.Array.Clear(faultPixels,cell*stride,stride);
                if(modern)RegrowField(cell);
                paintedFaults.RemoveAt(i);
                dirty=true;
            }
            foreach (var cell in sim.ScorchedGround)
            {
                var damage=cell.Value;
                int at=cell.Key*stride;
                if(faultPixels[at+stride-1]==0)
                {
                    paintedFaults.Add(cell.Key);
                    if(modern)RegrowField(cell.Key);
                }
                if(!modern)
                {
                    byte heat=(byte)(turn>=damage.HotFrom && turn<damage.HotUntil ? 255 : 1);
                    if(faultPixels[at]==heat)continue;
                    faultPixels[at]=heat;
                }
                else
                {
                    // R and G bracket the current turn. A records occupancy so
                    // a cooling or newly forming cell never enters the list twice.
                    byte start=Magma(damage,turn),end=Magma(damage,turn+1);
                    byte ash=(byte)Mathf.Clamp((damage.FertileAt-turn)*4,48,255);
                    if(faultPixels[at]==start && faultPixels[at+1]==end && faultPixels[at+2]==ash)continue;
                    faultPixels[at]=start;
                    faultPixels[at+1]=end;
                    faultPixels[at+2]=ash;
                    faultPixels[at+3]=255;
                }
                dirty=true;
            }
            if (dirty)
            {
                faultMask.LoadRawTextureData(faultPixels);
                faultMask.Apply(false,false);
            }
            lastFaultTurn=turn;
        }
    }
}
