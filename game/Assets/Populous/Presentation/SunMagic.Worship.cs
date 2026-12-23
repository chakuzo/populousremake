using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private void DrawShrines()
        {
            if(sim.Head!=null) Chant(sim.Head,Sun);
            if(sim.LightningHead!=null) Chant(sim.LightningHead,Ice);
            if(sim.FirestormHead!=null) Chant(sim.FirestormHead,Flame);
            if(sim.AngelHead!=null)Beacon(sim.AngelHead,Ice);
            if(sim.VolcanoHead!=null)Beacon(sim.VolcanoHead,Flame);
            if(sim.Vault is KnowledgeVault vault && !vault.Removed && !vault.PlanUnlocked)
            {
                var p=Ground(vault.X,vault.Z);
                if (!NearShrine(p)) return;
                var open=vault.DiscoveryTurn;
                float fraction=vault.Progress/(float)vault.Threshold;
                var hue=new Color(.07f,.98f,.71f);
                var crystal=p+Y*(2.947f+.205f*fraction+.067f*Sin(now*.121f));
                Glow(crystal,.62f,hue,.5f);
                Star(crystal,.36f+fraction*.36f,Milk,.71f,now*.076f);
                if(open.HasValue || fraction>0)
                    Incense(p,crystal,hue,fraction,open,1.99f);
            }
        }
        private void Beacon(StoneHead head,Color hue)
        {
            if(head.Removed)return;
            Chant(head,hue);
            if(head.RewardPending || head.Depleted)return;
            Vector3 floor=Ground(head.X,head.Z);
            if(!NearShrine(floor))return;
            var summit=floor+Y*(2.1f+.048f*Sin(now*.14f));
            Glow(summit,.47f,hue,.64f);
            Star(summit,.13f,Milk,.86f,now*.046f);
        }

        private bool NearShrine(Vector3 p)
        {
            var v=lens.WorldToViewportPoint(p+Y);
            return v.z>0 && v.x>-.17f && v.x<1.17f && v.y>-.38f && v.y<1.17f;
        }
        private void Chant(StoneHead head,Color hue)
        {
            if(head.Removed || (!head.RewardPending && head.Worshippers==0))return;
            Vector3 p=Ground(head.X,head.Z);
            if(!NearShrine(p))return;
            float fraction=Clamp01(head.Progress/(float)head.Threshold);
            Incense(p,p+Y*1.68f,hue,fraction,head.DiscoveryTurn,1.04f);
        }

        private void Incense(Vector3 p,Vector3 crown,Color hue,float fraction,int? born,float radius)
        {
            var age=born.HasValue?now-born.Value:-1;
            float level=age>=0 ? Lerp(1,.27f,Out(age/22)) : .18f+fraction*.76f;
            var high=crown+Y*(.48f+.12f*Sin(now*.233f));
            float pulse=.92f+.1f*Cos(now*.59f);
            Glow(high,.58f*level+.19f,hue,level*.81f*pulse);
            Star(high,.107f+level*.37f,Milk,.88f*pulse,now*.17f);
            for(int k=0;k<28;k++)
            {
                float t=Repeat(now*(.021f+Noise(k)*.016f)+Noise(k+103),1);
                var offset=Radial(k*2.39996f+t*3.15f+now*.024f);
                float f=Sin(t*PI);
                var q=Vector3.Lerp(p,high,t)+offset*(radius*(1-t*t)*(.78f+.29f*Noise(k+59)));
                Ray(q-Y*.025f,q+Y*f*.13f,.024f,.006f,hue,level*f*.96f,.02f);
                if((k&3)==1)Star(q,.116f*f,Milk,level*f);
            }
            if (age<0 || age>20)return;
            float fade=Fade(age/20);
            float height=1.8f+Out(age/12)*3;
            var crest=high+Y*height;
            Ray(high,crest,.43f*fade,.04f,hue,.82f*fade,0);
            Ray(crown,crest,.087f*fade,.015f,Milk,.84f*fade,0);
            Glow(high,.97f*fade,Milk,fade);
            Burst(high,age,104,hue,Milk,1.39f,26,.46f);
        }
    }
}
