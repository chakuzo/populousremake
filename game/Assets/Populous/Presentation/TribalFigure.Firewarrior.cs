using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // HSPR draw 56 lasts five turns. Both bolts leave on frame zero. The palms
        // are forward of the face at release, then the hips retreat and hands rise.
        private static readonly FightKey[] VolleyKeys={
            new(new(4,-.197f,-.04f),new(12,3,0),new(-64,-20,26),new(-65,-22,-29),new(-31,103),new(-53,58)),
            new(new(2,-.199f,-.065f),new(8,1,0),new(-67,-26,26),new(-68,-27,-27),new(-34,108),new(-59,50)),
            new(new(-1,-.184f,-.11f),new(5,-1,0),new(-65,-35,28),new(-66,-36,-29),new(-40,111),new(-66,41)),
            new(new(-3,-.207f,-.15f),new(3,-1,0),new(-65,-43,30),new(-66,-44,-29),new(-40,115),new(-68,27)),
            new(new(-1,-.184f,-.11f),new(5,-1,0),new(-65,-35,28),new(-66,-36,-29),new(-40,111),new(-66,41))
        };

        private MaterialPropertyBlock fireProperties;
        private float showingVolleyFlash;

        internal bool PalmLights(out Vector3 left,out Vector3 right,out float heat)
        {
            left=right=default;
            heat=0;
            if (!firewarrior || !isActiveAndEnabled) return false;
            Transform a=bones[(int)Joint.LeftEquipment],b=bones[(int)Joint.RightEquipment];
            if(a.localScale.y<.05f || b.localScale.y<.05f)return false;
            // Use the same two sockets as the moving emissive cores in the skin.
            left=a.TransformPoint(Vector3.up*.074f);
            right=b.TransformPoint(Vector3.up*.074f);
            heat=Mathf.Min(1,(a.localScale.y+b.localScale.y)*.5f)+showingVolleyFlash;
            return true;
        }

        private void PoseFirewarriorFlames(int draw,int frame,float turn)
        {
            // In draw 304 the light dwindles through frames three to five. There
            // are no burning palms on the prone or released follower.
            float size=draw is 312 or 320 || Crossing!=null && draw==408 ? 0 : draw==304 ? Mathf.Clamp01((6-frame)/3f) : 1;
            Transform left=bones[(int)Joint.LeftEquipment],right=bones[(int)Joint.RightEquipment];
            FloatFlame(left,turn,size);
            FloatFlame(right,turn+2,size);
            float flash=IslandHud.Modern
                ? (draw==56?.26f*Gesture(frame+Mathf.Repeat(turn,1),0,.5f,.96f,2.63f):0)
                : draw==56 && frame==1 ? 1 : 0;
            if (flash!=showingVolleyFlash)
            {
                showingVolleyFlash=flash;
                fireProperties ??= new MaterialPropertyBlock();
                fireProperties.SetFloat("_VolleyFlash",flash);
                skin.SetPropertyBlock(fireProperties);
            }
        }

        private void FloatFlame(Transform flame,float turn,float size)
        {
            float beat=Mathf.Sin(turn*Mathf.PI/2f);
            float reach=IslandHud.Modern ? 1.32f : 1;
            flame.localScale=new Vector3(.92f+.08f*beat,1-.14f*beat,.96f+.04f*beat)*(size*reach);
            flame.rotation=transform.rotation*Quaternion.Euler(0,turn*18f,0);
        }

        private static void FirewarriorHelmet(Carver m)
        {
            var dark=Ink(0x514b36);var horn=Ink(0x847b51);var ridge=Ink(0xb3a77a);
            m.Loft(Joint.Head,dark,10,S(.085f,.112f,.095f,0,-.012f),S(.103f,.132f,.112f,0,-.009f),
                S(.148f,.126f,.11f),S(.181f,.087f,.085f));
            m.Loft(Joint.Head,horn,10,S(.125f,.134f,.118f),S(.168f,.114f,.105f),
                S(.187f,.075f,.083f),S(.197f,.023f,.046f));
            // A sloping brow and blunt, hooked nose distinguish the side-on head.
            Vector3 brow=new(0,.154f,.110f),snout=new(0,.083f,.176f),tip=new(0,.052f,.155f);
            for (int side=-1;side<=1;side+=2)
            {
                Vector3 eye=new(side*.09f,.09f,.078f), cheek=new(side*.052f,.064f,.111f);
                m.Panel(Joint.Head,horn,brow,eye,cheek,snout);
                m.Panel(Joint.Head,ridge,brow,snout,snout+Vector3.up*.012f,brow+Vector3.up*.009f);
                m.Face(Joint.Head,dark,cheek,tip,snout);
                HelmetHorn(m,side);
            }
        }

        private static void HelmetHorn(Carver m,int side)
        {
            Vector3[] path={
                new(side*.095f,.140f,-.02f),new(side*.157f,.137f,-.031f),
                new(side*.212f,.161f,-.035f),new(side*.221f,.201f,-.032f),
                new(side*.204f,.232f,-.017f),new(side*.178f,.237f,0)
            };
            float[] radius={.048f,.039f,.03f,.022f,.012f,.001f};
            const int facets=6;
            Vector3 Rim(int i,int j)
            {
                Vector3 along=(path[Mathf.Min(i+1,path.Length-1)]-path[Mathf.Max(0,i-1)]).normalized;
                Vector3 across=Vector3.Cross(along,Vector3.forward).normalized;
                Vector3 depth=Vector3.Cross(along,across).normalized;
                float angle=j*(2*Mathf.PI/facets);
                return path[i]+radius[i]*(Mathf.Cos(angle)*across+Mathf.Sin(angle)*depth);
            }
            for (int i=0;i<path.Length-1;i++)
            {
                var colour=Ink(i<2 ? 0x6d6346 : i<4 ? 0x95895e : 0xc2b78a);
                for (int j=0;j<facets;j++)
                    m.Face(Joint.Head,colour,Rim(i,j),Rim(i,j+1),Rim(i+1,j+1),Rim(i+1,j));
            }
        }

        private static void FirewarriorPalm(Carver m,Joint joint,int side)
        {
            static Color32 Fire(int rgb)
            {
                var tint=Ink(rgb);
                tint.a=0; // Unlit fire in the common figure material.
                return tint;
            }
            var orange=Fire(0xfb8b0b);var yellow=Fire(0xffd34b);var core=Fire(0xfff7ad);
            Vector3 flame=new(side*.005f,-.013f,.016f);
            const int facets=7;
            Vector3 Rim(int i,float radius,float height)
            {
                float a=i*2*Mathf.PI/facets;
                return flame+new Vector3(Mathf.Sin(a)*radius,height,Mathf.Cos(a)*radius);
            }
            for (int i=0;i<facets;i++)
            {
                Vector3 bottom=flame+new Vector3(.009f,-.061f,.008f);
                m.Face(joint,orange,bottom,Rim(i+1,.06f,-.025f),Rim(i,.06f,-.025f));
                m.Face(joint,i%3==0 ? core : yellow,Rim(i,.06f,-.025f),Rim(i+1,.06f,-.025f),
                    Rim(i+1,.071f,.01f),Rim(i,.071f,.01f));
                Vector3 tip=Rim(i,.032f,.056f+.039f*(i%2));
                m.Panel(joint,i%2==0 ? orange : core,Rim(i,.071f,.01f),Rim(i+1,.071f,.01f),tip,flame+Vector3.up*.026f);
            }
            m.Ball(joint,yellow,side*.083f,.073f,0,.01f,.018f,.01f,4);
            m.Ball(joint,orange,-side*.065f,.087f,.015f,.008f,.013f,.008f,4);
        }
    }
}
