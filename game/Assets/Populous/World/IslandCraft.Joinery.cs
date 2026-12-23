using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class IslandCraft
    {
        // The four pane corners encode a local square for PaintWood. A screen
        // keeps its light even when a building turns or rocks under a blow.
        private const int PaneCorner=164;
        private void WindowFrame(Vector3 p,Vector3 outwards,float w,float h,bool broad=false)
        {
            Vector3 side=Vector3.Cross(Up,outwards);
            Vector3 a=side*w,b=Up*h;
            var lip=p+outwards*.058f;
            var rail=lip+outwards*.028f;
            Box(p,side*(w+.047f),Up*(h+.055f),outwards*.05f,Rosewood);
            int i=Count;
            void Pane(Vector3 corner,int n)=>V(corner,outwards,C(0xffbd75,(byte)(PaneCorner+n)));
            Pane(lip-a-b,0);Pane(lip+a-b,1);Pane(lip+a+b,3);Pane(lip-a+b,2);
            Indices(i,i+1,i+2);Indices(i,i+2,i+3);

            // A recessed light behind a square timber casing, with an
            // overhanging sill and a small carved bracket on either side.
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector3 post=rail+side*(sign*(w+.017f));
                Box(post,side*.022f,Up*(h+.019f),outwards*.035f,Cedar);
                Box(post+outwards*.037f+Up*(h-.036f),side*.021f,Up*.019f,outwards*.006f,Gold);
                Vector3 u=post-Up*(h+.045f)-side*(sign*.023f);
                Tri(u-Up*.071f-outwards*.031f,u+outwards*.056f,u-outwards*.031f,Oak);
            }
            var wood=side*(w+.067f);
            Box(rail-b-Up*.033f,wood,Up*.027f,outwards*.071f,Cedar);
            Box(rail-b-Up*.014f,wood+side*.012f,Up*.012f,outwards*.085f,Oak);
            Box(rail+b+Up*.02f,wood,Up*.026f,outwards*.052f,Cedar);
            Box(rail+b+Up*.028f+outwards*.053f,wood,Up*.007f,outwards*.005f,Brass);
            int divisions=broad?4:2;
            for(int k=1;k<divisions;k++)
            {
                Vector3 bar=lip+side*(w*(2f*k/divisions-1))+outwards*.013f;
                Box(bar,side*.014f,b,outwards*.019f,Cedar);
            }
            Box(lip+outwards*.024f-b*.346f,a,Up*.013f,outwards*.016f,Oak);
            // Matched half-diamonds leave the warmest part of each pane open.
            for(int k=0;k<divisions;k++)
            {
                Vector3 left=lip+b*.964f+side*(w*(2f*k/divisions-1))+outwards*.008f;
                Vector3 right=left+2*a/divisions;
                Vector3 tip=(left+right)*.5f-b*.448f;
                Tri(left,tip,right,Cedar,Oak,Cedar);
                Tri(Vector3.Lerp(left,right,.186f)+outwards*.002f,
                    Vector3.Lerp(tip,(left+right)*.5f,.30f)+outwards*.002f,
                    Vector3.Lerp(left,right,.814f)+outwards*.002f,Brass,Gold,Brass);
            }
        }
    }
}
