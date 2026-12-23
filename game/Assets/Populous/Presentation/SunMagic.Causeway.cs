using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        // A bridge can consider hundreds of vertices on each turn. Respond to
        // the filtered change, not to the area of the spell. The guest receives
        // the same vertex and original height as the local game.
        private readonly List<(int vertex,int turn,float strength,float damp)> raised=new(96);
        internal void ClearBridgeSpray()=>raised.Clear();

        internal void DisplaceSoil(int turn,int vertex,int before,int after)
        {
            int drop=Abs(after-before);
            if(drop==0 || raised.Count>=512)return;
            float damp=1-SmoothStep(0,1,InverseLerp(6,89,Min(before,after)-game.Map.WaterHeight));
            float force=Clamp01(drop*.128f+damp*.49f);
            if(force<.32f && Noise(vertex*31+turn)>.31f)return;
            raised.Add((vertex,turn,force,damp));
        }

        private void DrawBridgeSpray()
        {
            for(int i=raised.Count-1;i>=0;i--)
            {
                var puff=raised[i];
                int key=puff.vertex*29+puff.turn*7;
                float t=(now-puff.turn)/(5.3f+Noise(key)*3.28f);
                if(t>=1)
                {
                    raised[i]=raised[^1];
                    raised.RemoveAt(raised.Count-1);
                    continue;
                }
                if(t<0)continue;
                float x=puff.vertex%game.Map.Size+TerrainSurface.VertexOffset;
                float z=puff.vertex/game.Map.Size+TerrainSurface.VertexOffset;
                var ground=Ground(x,z);
                if(!InView(ground,.08f))continue;
                float height=puff.strength*4*t*(1-t);
                float veil=Fade(t*t*t)*Out(t*9);
                bool spray=puff.damp>.48f;
                for(int j=0;j<(spray?5:3);j++)
                {
                    int seed=key+j*23;
                    var side=Radial(Noise(seed+6)*Tau);
                    var point=ground+side*(.064f+(.142f+Noise(seed+2)*.41f)*t);
                    float h=.19f+.39f*Noise(seed+7);
                    var q=Project(point,.027f+h*height);
                    if(spray)
                    {
                        var back=side*.039f+Y*(.097f*h*(2.8f-5.6f*t));
                        Ray(q,q-back,.014f,.004f,Ice,veil*.86f,.09f*veil);
                        Glow(q,.021f,Salt,veil*.77f,1);
                    }
                    else
                    {
                        float angle=Tau*Noise(seed+13)+t*4;
                        float rock=(.013f+Noise(seed+12)*.026f)*Out(puff.strength+.12f);
                        var u=(right*Cos(angle)+up*Sin(angle))*rock;
                        var v=(up*Cos(angle)-right*Sin(angle))*(rock*.71f);
                        Tile(q,u,v,new Color(.214f,.102f,.043f),veil,7,1);
                        Tile(q+v*.43f,u*.77f,v*.59f,Sand,veil*.72f,7,1);
                    }
                }
            }
        }
    }
}
