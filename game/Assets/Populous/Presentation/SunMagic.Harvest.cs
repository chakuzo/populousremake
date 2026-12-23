using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    internal sealed partial class SunMagic
    {
        private struct Stroke
        {
            public WoodSource Source;
            public Transform Trunk;
            public Vector3 Hit,Away;
            public float At;
            public int Seed;
        }
        private struct Tipping
        {
            public WoodSource Source;
            public Transform Crown;
            public Quaternion Rest;
            public Vector3 Size,Axis,Towards;
            public float At;
        }
        private readonly List<Stroke> strikes=new();
        private readonly List<Tipping> felled=new();

        private void Hew(PopulousCharacterView worker,WoodSource tree,Vector3 head,float contact)
        {
            var p=Ground(tree.X,tree.Z);
            var away=worker.GroundPosition-p;
            away.y=0;
            away=away.normalized;
            game.FieldAudio.Play(BattlefieldMix.Cue.Timber,game.Art.WorkSound(HutWorkAction.Chop),
                tree.X,tree.Z,game.Sim.OnShores?.135f:.331f);
            var trunk=island.TapTrunk(tree,-away,contact);
            if(!trunk)return;
            var chip=Vector3.ClampMagnitude(head-p,.53f);
            chip.y=Clamp(chip.y,.078f,.43f);
            strikes.Add(new Stroke { Source=tree,Trunk=trunk,Hit=chip,Away=away,At=contact,
                Seed=tree.X*19+tree.Z*371+RoundToInt(23*contact) });
        }

        private void TapWall(PopulousCharacterView worker,Vector3 head,float contact)
        {
            var p=worker.GroundPosition;
            var away=p-head;
            away.y=0;
            game.FieldAudio.Play(BattlefieldMix.Cue.Timber,game.Art.WorkSound(HutWorkAction.Build),
                p.x,p.z,game.Sim.OnShores?.073f:.107f);
            // Store a wrapped ground anchor and height, so the dust follows
            // camera turns without following the tool on its way back up.
            head.y-=Ground(head.x,head.z).y;
            strikes.Add(new Stroke {Hit=head,Away=away.normalized,At=contact,
                Seed=RoundToInt(17*p.x+53*p.z+19*contact)});
        }

        private void GatherWood()
        {
            for(int i=strikes.Count-1;i>=0;i--)
            {
                var cut=strikes[i];
                float age=now-cut.At;
                if(age>18) { strikes.RemoveAt(i);continue; }
                var source=cut.Source;
                if(source==null)
                {
                    if(age>=8) { strikes.RemoveAt(i);continue; }
                    var point=Ground(cut.Hit.x,cut.Hit.z)+Y*cut.Hit.y;
                    if(age>=0 && InView(point,.18f))
                    {
                        Dust(point,age,cut.Seed,.23f,false);
                        Shavings(point,cut,age);
                    }
                    continue;
                }
                Vector3 origin=Ground(source.X,source.Z);
                if(age<0 || !InView(origin,.22f))continue;
                if(source.Wood<100 && (source.SaplingTurn>=0 || !sim.IsFourTribeMatch) && age<12)SetFalling(cut);
                if(age<8)Shavings(origin+cut.Hit,cut,age);
                ShedLeaves(origin,cut,age);
            }
            FallenBranches();
        }

        private void Shavings(Vector3 point,Stroke cut,float age)
        {
            var side=Vector3.Cross(cut.Away,Y);
            float t=age/8;
            int flakes=cut.Source==null?3:6;
            for(int i=0;i<flakes;i++)
            {
                int k=cut.Seed+i*37;
                Vector3 outwards=side*((i%2==0?-1:1)*(.28f+Noise(k)*.32f))+cut.Away*(.085f+.14f*Noise(k+4));
                var p=point+outwards*t+Y*(t*(.333f+.71f*Noise(k+1))-1.35f*t*t);
                p.y=Max(p.y,Project(p,.011f).y);
                float angle=i+age*(.631f+.27f*Noise(k+7));
                var sliver=side*Cos(angle)+Y*Sin(angle);
                var colour=Color.Lerp(Sienna,new Color(.97f,.61f,.242f),Noise(k+3));
                float life=Fade((t-.58f)*2.4f);
                var edge=sliver*(.021f+.029f*Noise(k+11));
                var width=(cut.Away*Sin(.71f*angle)+Vector3.Cross(sliver,cut.Away)*Cos(.71f*angle))*.014f;
                Facet(p-edge,p+edge+width,p-width,colour,life);
                Facet(p-edge,p-width,p+edge+width,colour,life);
            }
        }

        private void ShedLeaves(Vector3 p,Stroke cut,float age)
        {
            for(int i=0;i<3;i++)
            {
                int seed=cut.Seed+i*27;
                float t=(age-.35f-Noise(seed)*2.11f)/14.8f;
                if(t<0 || t>=1)continue;
                float a=6*Noise(seed+4)+i*2.4f;
                var side=Radial(a);
                var q=p+side*(.19f+.24f*Noise(seed+6)+.27f*t)+Radial(a+13*t)*(.09f*t);
                q.y=Project(q,.012f).y+(1-t)*(.69f+Noise(seed+2)*.37f)+.09f*Sin(17*t)*t*(1-t);
                var front=(side*Cos(12*t)+Y*Sin(12*t))*.065f;
                var across=Vector3.Cross(side,Y)*.035f;
                var green=Color.Lerp(new Color(.048f,.269f,.031f),new Color(.58f,.65f,.079f),Noise(seed+8));
                float fade=Out(t*6)*Fade((t-.73f)*3.7f);
                Facet(q+front,q+across,q-front,green,fade);
                Facet(q-front,q-across,q+front,green,fade);
                Facet(q-front,q+across,q+front,green,fade);
                Facet(q+front,q-across,q-front,green,fade);
            }
        }

        // Only a render mesh falls. The harvested tree loses its timber
        // collider, shade and reserved space on the simulation turn.
        private void SetFalling(Stroke cut)
        {
            foreach(var tree in felled)if(tree.Source==cut.Source)return;
            if(!cut.Trunk || cut.Trunk.gameObject.activeSelf || cut.Away.sqrMagnitude<.5f)return;
            var stem=new GameObject("Falling crown");
            stem.transform.SetParent(transform,false);
            stem.AddComponent<MeshFilter>().sharedMesh=cut.Trunk.GetComponent<MeshFilter>().sharedMesh;
            stem.AddComponent<MeshRenderer>().sharedMaterial=cut.Trunk.GetComponent<MeshRenderer>().sharedMaterial;
            var dir=Quaternion.AngleAxis(26,Y)*(-cut.Away);
            felled.Add(new Tipping { Source=cut.Source, Crown=stem.transform, Rest=cut.Trunk.rotation,
                Size=cut.Trunk.localScale, Axis=Vector3.Cross(Y,dir), Towards=dir, At=now });
            game.FieldAudio.Play(BattlefieldMix.Cue.Timber,game.Art.FightSound("WOOD_STRESS"),
                cut.Source.X,cut.Source.Z,game.Sim.OnShores?.071f:.157f);
        }

        private void FallenBranches()
        {
            for(int i=felled.Count-1;i>=0;i--)
            {
                var tree=felled[i];
                float t=now-tree.At;
                if(t>=15)
                {
                    Destroy(tree.Crown.gameObject);
                    felled.RemoveAt(i);
                    continue;
                }
                float progress=Clamp01(t/8.4f);
                float settle=Max(0,t-8.4f);
                float angle=82*progress*progress-8*Sin(1.31f*settle)*Exp(-.84f*settle);
                var p=Ground(tree.Source.X,tree.Source.Z);
                tree.Crown.SetPositionAndRotation(p-Y*(settle*.045f),Quaternion.AngleAxis(angle,tree.Axis)*tree.Rest);
                tree.Crown.localScale=tree.Size*SmoothStep(1,.018f,settle/6.6f);
                if(settle>0)Dust(Project(p+tree.Towards*.67f),settle*1.43f,tree.Source.X+137*tree.Source.Z,.66f,false);
            }
        }
    }
}
