using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // Solve in the model frame so a camera orbit, world wrap or change
        // of tribe can't alter the stance. Coordinates refer to the ankle.
        private const float Sole = .079f;
        private const float Reach = .394f;

        private readonly struct Step
        {
            internal readonly Vector3 Target;
            internal readonly float Pitch,Yaw;
            internal Step(float x,float y,float z,float tilt=0,float turn=0)
            { Target=new(x,y,z);Pitch=tilt;Yaw=turn; }
            internal Step Lift(float y)=>new(Target.x,Target.y+y,Target.z,Pitch,Yaw);
        }

        private struct FootContact
        {
            internal Vector2 Place,Drag;
            internal float Heading,YawOffset;
            internal bool Planted;
        }
        private FootContact leftSupport,rightSupport;

        private Step Support(Step foot,ref FootContact contact,float phase,float stance,float pivot)
        {
            // A single anchor in world space covers the stance phase. Turning
            // the pelvis should rotate over the shoe, without dragging the
            // supporting ankle out from under the knee.
            Vector2 drift=Vector2.zero;
            float yaw=foot.Yaw;
            if(phase<stance)
            {
                // Lock the footprint. During toe-off the ankle itself must
                // keep moving or the toes slide backwards across the floor.
                Vector3 predicted=transform.TransformPoint(foot.Target-Vector3.forward*pivot);
                if(!contact.Planted)
                {
                    contact.Place=new Vector2(predicted.x,predicted.z);
                    contact.Heading=facingAngle+foot.Yaw;
                    contact.Planted=true;
                }
                Vector3 delta=new(WorldMap.Near(contact.Place.x,predicted.x)-predicted.x,0,
                    WorldMap.Near(contact.Place.y,predicted.z)-predicted.z);
                if(delta.sqrMagnitude>1e-10f)
                {
                    var local=transform.InverseTransformVector(delta);
                    drift=Vector2.ClampMagnitude(new Vector2(local.x,local.z),Mathf.Lerp(.048f,.10f,walking));
                }
                contact.Drag=drift;
                contact.YawOffset=Mathf.Clamp(Mathf.DeltaAngle(facingAngle+yaw,contact.Heading),-32,32)*walking;
                yaw+=contact.YawOffset;
            }
            else
            {
                contact.Planted=false;
                float end=stance+(1-stance)*.48f;
                float release=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(stance,end,phase));
                drift=contact.Drag*release;
                yaw+=contact.YawOffset*(1-Ease(stance,stance+(1-stance)*.87f,phase));
            }
            if(walking>0)
            {
                float a=yaw*Mathf.Deg2Rad;
                drift.x+=pivot*walking*Mathf.Sin(a);
                drift.y+=pivot*walking*(Mathf.Cos(a)-1);
            }
            return new Step(foot.Target.x+drift.x,foot.Target.y,foot.Target.z+drift.y,foot.Pitch,yaw);
        }

        private Step startLeft,startRight;
        private Step CurrentFoot(Joint ankle)
        {
            var bone=bones[(int)ankle];
            var p=transform.InverseTransformPoint(bone.position);
            var v=transform.InverseTransformDirection(bone.forward);
            return new Step(p.x,p.y,p.z,Mathf.Asin(Mathf.Clamp(-v.y,-1,1))*Mathf.Rad2Deg,
                Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg);
        }

        // Blending bent-knee rotations on their own swings the foot through
        // the ground. Blend the shoe paths instead and solve for the knee.
        private static Step Transition(Step from,Step to,float t,float lift)
        {
            float roll=Mathf.LerpAngle(from.Pitch,to.Pitch,t);
            float yaw=Mathf.LerpAngle(from.Yaw,to.Yaw,t);
            var point=Vector3.Lerp(from.Target,to.Target,t);
            float r=roll*Mathf.Deg2Rad;
            float limit=.077f*Mathf.Cos(r)+(roll>0?.115f:-.056f)*Mathf.Sin(r);
            float floor=Mathf.Lerp(Mathf.Min(0,from.Target.y-Sole),Mathf.Min(0,to.Target.y-Sole),t);
            float y=Mathf.Max(point.y+lift*(4*t*(1-t)),limit+floor);
            return new Step(point.x,y,point.z,roll,yaw);
        }

        private void Plant(Step left,Step right,bool kicking=false,bool terrain=true,bool striding=false)
        {
            // Tilt compensation follows each patch of land independently. In
            // seats, towers or when displayed on the model stage, keep it flat.
            var hip=bones[(int)Joint.Hip];
            if(terrain && island!=null)
            {
                Vector3 baseAt=transform.position;
                float h=island.WorldPoint(baseAt.x,baseAt.z).y;
                if(Mathf.Abs(baseAt.y-h)<.07f)
                {
                    float Contact(Step foot)
                    {
                        Vector3 q=transform.TransformPoint(foot.Target);
                        return Mathf.Clamp((island.WorldPoint(q.x,q.z).y-h)/BodyScale,-.064f,.078f);
                    }
                    float a=Contact(left),b=kicking?a:Contact(right);
                    left=left.Lift(a);
                    right=right.Lift(b);
                    hip.localPosition+=Vector3.up*(.5f*(a+b));
                }
            }

            var root=hip.localPosition;
            Quaternion orientation=hip.localRotation;
            Vector3 l=root+orientation*(rests[(int)Joint.LeftLeg]-rests[0]);
            Vector3 r=root+orientation*(rests[(int)Joint.RightLeg]-rests[0]);
            float drop=LowerBy(l-left.Target,striding);
            if(!kicking)drop=Mathf.Max(drop,LowerBy(r-right.Target,striding));
            if(drop>0)
            {
                Vector3 correction=new(0,Mathf.Min(.079f,drop),0);
                hip.localPosition=root-correction;
                l-=correction;r-=correction;
            }
            FitLeg(-1,l,left,orientation);
            if(!kicking)FitLeg(1,r,right,orientation);
        }

        private void RestOnGround()
        {
            // Tilted heels used to clip through land during the fall. Keep the
            // lowest shoe clear without changing the simulation's ascent.
            float height=0;
            void Heel(Joint foot)
            {
                var actor=bones[(int)foot];
                float y0=transform.InverseTransformPoint(actor.TransformPoint(0,-.075f,-.058f)).y;
                float y1=transform.InverseTransformPoint(actor.TransformPoint(0,-.075f,.111f)).y;
                height=Mathf.Min(height,Mathf.Min(y0,y1));
            }
            Heel(Joint.LeftFoot);
            Heel(Joint.RightFoot);
            // The cloak, tied hair, plume and the back of the kilt can
            // extend past the boot line when the shoulders roll over.
            void Edge(Joint bone,Vector3 rest)
            {
                int i=(int)bone;
                var p=bones[i].TransformPoint(rest-rests[i]);
                height=Mathf.Min(height,transform.InverseTransformPoint(p).y-.002f);
            }
            if(spy)Edge(Joint.Hip,new(.023f,.384f,-.23f));
            else if(firewarrior)Edge(Joint.Head,new(-.001f,1.066f,-.171f));
            else if(brave)Edge(Joint.Head,new(-.157f,.92f,-.135f));
            if(shaman || role==UnitRole.Warrior)
                height-=.0075f*Ease(38,74,Quaternion.Angle(Quaternion.identity,bones[0].localRotation));
            if(height<0)bones[0].localPosition-=Vector3.up*height;
        }

        private static float LowerBy(Vector3 span,bool striding)
        {
            // Soften the last part of knee extension on uneven ground. A
            // fully straight leg otherwise snaps back as the heel lands.
            float limit=Reach;
            if(striding)
            {
                const float begin=.367f,margin=.021f;
                if(span.sqrMagnitude<=begin*begin)return 0;
                limit=begin+margin*(1-Mathf.Exp((begin-span.magnitude)/margin));
            }
            if(span.sqrMagnitude<=limit*limit || span.y<0)return 0;
            return Mathf.Max(0,span.y-Mathf.Sqrt(Mathf.Max(0,limit*limit-span.x*span.x-span.z*span.z)));
        }

        private void FitLeg(int side,Vector3 from,Step foot,Quaternion pelvis)
        {
            int leg=side>0?(int)Joint.RightLeg:(int)Joint.LeftLeg;
            Vector3 upper=rests[leg+1]-rests[leg];
            Vector3 shin=rests[leg+2]-rests[leg+1];
            Vector3 delta=foot.Target-from;
            float dist=delta.magnitude;
            if(dist<.001f)return;
            Vector3 axis=delta/dist;
            float length=Mathf.Clamp(dist,.045f,upper.magnitude+shin.magnitude-.00004f);
            float along=(length*length+upper.sqrMagnitude-shin.sqrMagnitude)/(2*length);
            Vector3 bend=Vector3.ProjectOnPlane(new Vector3(side*.11f,0,1),axis).normalized;
            Vector3 knee=axis*along+bend*Mathf.Sqrt(Mathf.Max(0,upper.sqrMagnitude-along*along));
            var thighTurn=Quaternion.FromToRotation(upper,knee);
            var calfTurn=Quaternion.FromToRotation(shin,axis*length-knee);
            bones[leg].localRotation=Quaternion.Inverse(pelvis)*thighTurn;
            bones[leg+1].localRotation=Quaternion.Inverse(thighTurn)*calfTurn;
            bones[leg+2].localRotation=Quaternion.Inverse(calfTurn)*Quaternion.Euler(foot.Pitch,foot.Yaw,0);
        }
    }
}
