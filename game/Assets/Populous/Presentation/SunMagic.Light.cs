using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        // Share strong emitters between the island, characters and architecture.
        // One small list covers a storm, even if hundreds of embers are visible.
        private const int Hearths=6;
        private readonly Vector4[] hearthPoint=new Vector4[Hearths];
        private readonly Vector4[] hearthHue=new Vector4[Hearths];
        private readonly float[] importance=new float[Hearths];
        private int lights;
        private static readonly int PointId=Shader.PropertyToID("_HearthPoint");
        private static readonly int HueId=Shader.PropertyToID("_HearthHue");
        private static readonly int CountId=Shader.PropertyToID("_HearthCount");

        private void Shine(Vector3 p,float size,Color hue,float alpha)
        {
            float reach=Clamp(.31f+size*1.68f,.68f,4.3f);
            float power=Min(1.94f,alpha)*Min(1.42f,size)*.418f;
            float rank=reach*power;
            if(rank<.018f)return;
            int slot=lights;
            int dimmest=0;
            for(int i=0;i<lights;i++)
            {
                // Stacked embers and the core of a spell share a single pool of light.
                if((p-(Vector3)hearthPoint[i]).sqrMagnitude<.215f*reach*reach)
                {
                    if(importance[i]>=rank)return;
                    slot=i;
                    break;
                }
                if(importance[i]<importance[dimmest])dimmest=i;
            }
            if(slot>=Hearths)
            {
                if(importance[dimmest]>=rank)return;
                slot=dimmest;
            }
            if(slot==lights)lights++;
            importance[slot]=rank;
            hearthPoint[slot]=new Vector4(p.x,p.y,p.z,1/(reach*reach));
            hearthHue[slot]=new Vector4(hue.r,hue.g,hue.b,1)*power;
        }

        private void PublishLights()
        {
            Shader.SetGlobalInteger(CountId,lights);
            if(lights==0)return;
            Shader.SetGlobalVectorArray(PointId,hearthPoint);
            Shader.SetGlobalVectorArray(HueId,hearthHue);
        }

        private void OnDisable()=>Shader.SetGlobalInteger(CountId,0);
    }
}
