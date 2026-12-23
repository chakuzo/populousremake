using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // DoorwayClashTurn is the time of contact inside a dwelling, not the
    // time the order was given. The defender follows six turns later.
    internal static class DoorwayClash
    {
        internal static bool Ejected(SimUnit person,out DwellingSite site)
        {
            site=person.InterruptedSettlement;
            return person.DoorwayClashTurn>=0 && person.IsAlive && !person.GroundShoved && !person.IsAirborne &&
                site!=null && (site.IsHouse || person.Relief is ReliefStage.Evict or ReliefStage.StormTower) &&
                person.DrivenOut && site.Walls?.Destroyed==false;
        }

        internal static void Pose(SimUnit person,float turn,ref Vector2 facing,ref CharacterPose pose,ref float phase)
        {
            var house=person.InterruptedSettlement;
            if(house==null || !house.IsHouse && person.Relief is not (ReliefStage.Evict or ReliefStage.StormTower) ||
                person.IsAirborne || person.GroundShoved || !person.IsAlive)return;
            float age=turn-person.DoorwayClashTurn;
            var door=new ReliefDoor(house);
            var outwards=new Vector2(door.OutX,door.OutZ);
            if(!person.DrivenOut)
            {
                if(age < -3 || age>=6.5f)return;
                facing=outwards;
                pose=CharacterPose.Push;
                phase=Clamp01((age+3)*.13f);
            }
            else if(age>=.9f && age<10.6f)
            {
                // Keep looking at the opponent while the simulated body
                // moves backwards through the threshold. No extra impulse.
                facing=-outwards;
                pose=CharacterPose.Pushed;
                phase=Clamp01((age-.9f)*.109f);
            }
        }

        internal static Quaternion Jolted(float age)
        {
            // Rotation is local to the house, so the roof initially yields
            // toward the door in all four orientations.
            float t=Clamp01(age/11f);
            float envelope=(1-t)*(1-t);
            return Quaternion.Euler(6.8f*Sin(age*1.13f)*envelope,0,-2.44f*Sin(age*1.57f)*envelope);
        }
    }

    internal sealed partial class SunMagic
    {
        private void AtDoor(SimUnit person)
        {
            if(!DoorwayClash.Ejected(person,out var site))return;
            float age=now-person.DoorwayClashTurn;
            if(age<.6f || age>15)return;
            var door=new ReliefDoor(site);
            var p=Ground(door.GateX,door.GateZ);
            if(!InView(p,.21f))return;
            int seed=site.X*73+site.Z*137;
            var front=new Vector3(door.OutX,0,door.OutZ);
            var side=new Vector3(door.OutZ,0,-door.OutX);
            // Plaster dust at the posts, a scuff where the heels land and a
            // small amount of loose thatch. Reconstructed directly from time.
            if(age<9.6f)for(int sign=-1;sign<=1;sign+=2)
                Dust(Project(p+side*(sign*.28f)-front*.74f),age-.6f,seed+sign,.28f,false);
            if(age>=6)Dust(Project(p+front*.21f),age-6,seed+27,.38f,false);
            for(int i=0;i<11;i++)
            {
                float t=(age-1.1f-Noise(seed+i)*1.8f)/(7+4*Noise(seed+37*i));
                if(t<0 || t>=1)continue;
                float drift=(Noise(seed+19*i)-.5f)*1.62f;
                float h=1.13f+.54f*Noise(seed+i+7);
                var q=p+front*(t*(.63f+Noise(seed+23*i))-.64f)+side*(drift*(.63f+t*.78f))+
                    Y*(h*(1-t*t)+.54f*t*(1-t));
                float a=seed+i*2.17f+13*t;
                var u=right*Cos(a)+up*Sin(a);
                var v=up*Cos(a)-right*Sin(a);
                Tile(q,u*.055f,v*.014f,Sand,SmoothStep(0,1,Min(t,1-t)*6)*.93f,7,.97f);
            }
        }
    }
}
