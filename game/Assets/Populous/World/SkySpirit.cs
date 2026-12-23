using UnityEngine;
using static UnityEngine.Mathf;

namespace PopulousRemake
{
    // Rest locations are in model space with +Z along the muzzle. A single
    // skinned draw covers the body, both continuous sails and the trailing tail.
    internal sealed partial class SkySpirit
    {
        internal const int Chest=0,Throat=1,Skull=2,Jaw=3,Tail=4,
            Left=8,Right=12,Elbow=1,Wrist=2,Talon=3,
            LeftTip=16,RightTip=17,LeftClaw=18,RightClaw=19,LeftFoot=20,RightFoot=21,LeftHand=22,RightHand=23;
        internal static readonly (int parent,Vector3 point)[] Rig={
            (-1,Vector3.zero), (Chest,new Vector3(0,.056f,.237f)),
            (Throat,new Vector3(0,.256f,.604f)), (Skull,new Vector3(0,.211f,.721f)),
            (Chest,new Vector3(0,-.014f,-.319f)), (Tail,new Vector3(0,-.079f,-.731f)),
            (Tail+1,new Vector3(0,-.131f,-1.135f)), (Tail+2,new Vector3(0,-.153f,-1.514f)),
            (Chest,new Vector3(-.18f,.092f,.146f)), (Left,new Vector3(-.533f,.066f,-.097f)),
            (Left+Elbow,new Vector3(-.914f,.114f,.373f)), (Chest,new Vector3(-.146f,-.071f,-.188f)),
            (Chest,new Vector3(.18f,.092f,.146f)), (Right,new Vector3(.533f,.066f,-.097f)),
            (Right+Elbow,new Vector3(.914f,.114f,.373f)), (Chest,new Vector3(.146f,-.071f,-.188f)),
            (Left+Wrist,new Vector3(-1.64f,.078f,.336f)), (Right+Wrist,new Vector3(1.64f,.078f,.336f)),
            (Chest,new Vector3(-.207f,0,.177f)),(Chest,new Vector3(.207f,0,.177f)),
            (Left+Talon,new Vector3(-.176f,-.423f,-.165f)),(Right+Talon,new Vector3(.176f,-.423f,-.165f)),
            (LeftClaw,new Vector3(-.209f,-.293f,.232f)),(RightClaw,new Vector3(.209f,-.293f,.232f))
        };
        private readonly Transform[] joints=new Transform[Rig.Length];
        private readonly SkinnedMeshRenderer skin;
        private readonly MaterialPropertyBlock paint=new();
        private static readonly int Sigil=Shader.PropertyToID("_Sigil"), Heat=Shader.PropertyToID("_Flight");
        private Vector4 response;
        private float roll,previousAge;
        internal SummonedAngel Actor { get; private set; }
        internal Vector3 Sternum=>joints[Chest].position;
        internal Vector3 Muzzle=>Vector3.Lerp(joints[Skull].TransformPoint(new Vector3(0,-.017f,.452f)),
            joints[Jaw].TransformPoint(new Vector3(0,.021f,.353f)),.45f);
        internal Vector3 Grip=>Vector3.Lerp(joints[Skull].TransformPoint(new Vector3(0,-.027f,.344f)),
            joints[Jaw].TransformPoint(new Vector3(0,.009f,.223f)),.46f);
        internal Vector3 Face=>joints[Skull].forward;
        internal void Focus(bool value)
        {
            float sheen=value?1:0;
            if(response.z==sheen)return;
            response.z=sheen;
            paint.SetVector(Heat,response);
            skin.SetPropertyBlock(paint);
        }

        internal SkySpirit(Transform root,Material paint,Mesh mesh)
        {
            for(int i=0;i<Rig.Length;i++)
            {
                var (parent,point)=Rig[i];
                var joint=joints[i]=new GameObject("Drake joint "+i).transform;
                joint.SetParent(parent<0?root:joints[parent],false);
                joint.localPosition=point-(parent<0?Vector3.zero:Rig[parent].point);
            }
            skin=root.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;
            skin.rootBone=root;
            skin.bones=joints;
            skin.sharedMaterial=paint;
            skin.quality=SkinQuality.Bone2;
            // The swept tips can cross the resting bounds on takeoff.
            skin.localBounds=new Bounds(Vector3.zero,Vector3.one*6.1f);
        }

        internal static float WingCycle(float age)=>age*.408f+Sin(age*.138f)*.33f-.72f;
        private static float Ease(float t)=>SmoothStep(0,1,t);

        internal void Fly(SummonedAngel actor,float age,int clan)
        {
            float now=age+actor.Born;
            int started=actor.Hunt.Since;
            var state=actor.Hunt.Current;
            float elapsed=now-started;
            float bank=Clamp(DeltaAngle(actor.PreviousFacing*360f/2048,actor.Facing*360f/2048),-18,18);
            float dt=age-previousAge;
            if(Actor!=actor || dt<0 || dt>4)
            {
                Actor=actor;
                Color c=IslandCraft.Clan(clan);
                paint.SetVector(Sigil,new Vector4(c.r,c.g,c.b,1));
                roll=bank;
                response=default;
            }
            else roll=Lerp(roll,bank,1-Exp(-.54f*dt));
            previousAge=age;

            float held=actor.CapturedAt<0?-100:now-actor.CapturedAt;
            float dive=state==AngelHunt.Phase.Dive?elapsed:
                held>=0?10+held:state==AngelHunt.Phase.Recover?32+elapsed:-30;
            float folding=Ease(dive/3.6f)*Ease((9-dive)/4);
            float flare=Ease((dive-5)/4.8f)*Ease((16-dive)/6);
            float reach=Ease((dive-4)/5)*Ease((17-dive)/6);
            float hoist=Ease((dive-10)/6)*Ease((32-dive)/8);
            float clamping=Ease((dive-9)/2.1f)*Ease((34-dive)/3);
            float launch=Ease((dive-27)/3.7f)*Ease((36-dive)/3);
            float birth=1-Ease(age/10);
            float losing=actor.Alive || actor.Departing?0:Ease((now-actor.DiedAt)/10);
            float ascent=actor.Departing?Ease((now-actor.DiedAt-2)/12):0;
            float since=now-actor.Fire.Start;
            float fire=Ease((since+1)/3)*Ease((15-since)/4);
            float bite=now-actor.BiteTurn;
            float lunge=Ease((bite+.5f)/1.8f)*Ease((7-bite)/5);
            float hurt=Ease(1-(now-actor.HitTurn)/4);
            float opening=Max(fire,Max(lunge,flare*(1-clamping)));
            float look=state==AngelHunt.Phase.Circle?Ease(elapsed/5):state==AngelHunt.Phase.Dive?1-Ease(elapsed/4):0;

            // Slow glides alternate with a loaded downstroke. The airfoil
            // flexes progressively from the upper arm through the fingertips.
            float phase=WingCycle(age);
            float beat=Sin(phase),sweep=Cos(phase-.42f);
            float glide=Ease((age-17)/7)*Ease((Cos(age*.149f-.87f)-.18f)/.77f)*(1-hoist);
            float effort=(1-.69f*glide*(1-ascent))*(1-.92f*folding)*(1-.72f*flare)*(1-.97f*losing);
            float bankAngle=roll*(1-.67f*flare);
            float climb=-16*birth+18*folding+11*reach-13*hoist+6*launch;
            float fade=actor.Alive?0:actor.Departing?Ease((now-actor.DiedAt-7)/14):Ease((now-actor.DiedAt-16)/9);
            float scale=1-.67f*(1-Ease(age/6))-.99f*fade;
            var chest=joints[Chest];
            chest.localScale=Vector3.one*scale;
            chest.localPosition=new Vector3(0,Sin(phase-1.28f)*.084f*effort+.216f*birth-.023f+.076f*hurt,
                .212f*lunge+.131f*launch-.06f*hurt);
            chest.localRotation=Quaternion.Euler(-5+4*sweep*effort+climb-6*hurt,
                3*Sin(phase*.39f),-bankAngle*1.12f+2*Sin(phase*.43f)+losing*59);
            joints[Throat].localRotation=Quaternion.Euler(5*Sin(phase-1.2f)*effort+8*look+17*reach+12*hoist-10*launch+6*lunge,
                bankAngle*.42f,bankAngle*.41f);
            joints[Skull].localRotation=Quaternion.Euler(9-6*sweep*effort+13*look+5*reach+5*hoist-13*fire+14*losing,
                3*Sin(phase*.37f)+bankAngle*.29f,bankAngle*.42f);
            joints[Jaw].localRotation=Quaternion.Euler(2+2*beat+32*opening+11*clamping+6*birth+17*losing,0,0);
            for(int i=0;i<4;i++)
            {
                float sway=Sin(phase*.512f-i*.74f);
                joints[Tail+i].localRotation=Quaternion.Euler(
                    (5+i*1.56f)*Sin(phase*.73f-i*.63f-.61f)+losing*8-climb*(.45f-i*.13f),
                    (9+i*2.6f)*sway-bankAngle*.44f,6*Sin(phase*.31f+i));
            }
            for(int i=0;i<2;i++)
            {
                int sign=i==0?-1:1,arm=i==0?Left:Right;
                float fold=.5f+.5f*Cos(phase-.37f);
                float flap=11+34*beat*effort+14*birth+32*flare+(hoist+birth)*beat*6-bankAngle*.21f*sign;
                joints[arm].localRotation=Quaternion.Euler(5*sweep,sign*(3+9*fold*effort+26*folding+26*losing),sign*Lerp(flap,-18,losing));
                joints[arm+Elbow].localRotation=Quaternion.Euler(-8*beat*effort,sign*(-15*fold*effort-16*folding),
                    sign*(10*Sin(phase-.72f)*effort+11*folding+24*losing));
                joints[arm+Wrist].localRotation=Quaternion.Euler(2+9*beat*effort,
                    sign*(26*fold*effort-3+52*folding+43*losing),
                    sign*(20*Sin(phase-1.21f)*effort-8-18*folding-7*flare-27*losing));
                joints[i==0?LeftTip:RightTip].localRotation=Quaternion.Euler(6*beat*effort,sign*(9*fold+11*folding),
                    sign*(16*Sin(phase-1.54f)*effort-4-18*losing));
                float hang=Max(losing,Max(hoist*.76f,reach));
                joints[arm+Talon].localRotation=Quaternion.Euler(62+5*beat-69*hang,sign*11,sign*(12-10*hang));
                joints[i==0?LeftFoot:RightFoot].localRotation=Quaternion.Euler(29-51*hang,0,sign*8);
                joints[i==0?LeftClaw:RightClaw].localRotation=Quaternion.Euler(41+6*beat-72*reach-23*hoist-14*lunge,
                    sign*3,sign*(13+8*reach));
                joints[i==0?LeftHand:RightHand].localRotation=Quaternion.Euler(26+14*beat-61*reach,0,sign*12);
            }
            response.x=Max(fire,ascent);
            response.y=hurt;
            response.w=losing;
            paint.SetVector(Heat,response);
            skin.SetPropertyBlock(paint);
        }
    }
}
