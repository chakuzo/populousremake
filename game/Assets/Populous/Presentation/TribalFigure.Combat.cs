using UnityEngine;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        // Root stores hip pitch, vertical displacement and forward displacement.
        // Arm triples store shoulder pitch, elbow flexion and lateral opening.
        private readonly struct FightKey
        {
            internal readonly Vector3 Root, Chest, LeftArm, RightArm;
            internal readonly Vector2 LeftLeg, RightLeg;

            internal FightKey(Vector3 root, Vector3 chest, Vector3 leftArm, Vector3 rightArm, Vector2 leftLeg, Vector2 rightLeg)
            {
                Root=root; Chest=chest; LeftArm=leftArm; RightArm=rightArm; LeftLeg=leftLeg; RightLeg=rightLeg;
            }

            internal static FightKey Mix(FightKey a,FightKey b,float t) => new FightKey(
                Vector3.Lerp(a.Root,b.Root,t),Vector3.Lerp(a.Chest,b.Chest,t),
                Vector3.Lerp(a.LeftArm,b.LeftArm,t),Vector3.Lerp(a.RightArm,b.RightArm,t),
                Vector2.Lerp(a.LeftLeg,b.LeftLeg,t),Vector2.Lerp(a.RightLeg,b.RightLeg,t));
        }

        private static readonly FightKey Ready=new(new(0,0,0),new(5,0,0),
            new(-12,-31,-16),new(-10,-24,14),new(-7,11),new(-5,9));

        // Draw 120. The waist moves backwards before the two-handed lunge.
        // On the following frame the front knee folds deeply underneath the weight.
        private static readonly FightKey[] ShoveKeys={
            Ready,
            new(new(-7,-.025f,-.19f),new(-8,-13,-5),new(12,-76,-27),new(23,-83,24),new(-27,37),new(-13,18)),
            new(new(-3,-.017f,-.16f),new(6,-8,0),new(-36,-83,-23),new(-29,-90,26),new(-35,46),new(0,18)),
            new(new(8,-.04f,.03f),new(34,-1,0),new(-102,-10,-11),new(-104,-7,13),new(-52,61),new(26,12)),
            new(new(5,-.14f,.15f),new(29,4,3),new(-65,-37,-22),new(-62,-39,19),new(-81,93),new(24,40)),
            new(new(0,-.05f,.09f),new(8,2,2),new(-32,-32,-13),new(-25,-28,11),new(-24,31),new(6,26)),
            Ready
        };

        // Draw 104. The right hand opens behind the hip, crosses the body, then recovers.
        private static readonly FightKey[] StrikeKeys={
            Ready,
            new(new(0,-.05f,-.07f),new(9,52,-9),new(-29,-76,-11),new(54,-10,61),new(-40,50),new(14,28)),
            new(new(5,.005f,.11f),new(15,-39,4),new(8,-68,-38),new(-99,-9,21),new(-36,35),new(16,13)),
            new(new(2,.01f,.11f),new(13,-66,7),new(4,-52,-27),new(-63,-29,-9),new(-26,30),new(15,17)),
            new(new(0,-.01f,.04f),new(6,-22,1),new(-8,-39,-19),new(-25,-41,12),new(-15,21),new(5,14)),
            Ready,Ready
        };

        // Draw 200. The high arc and straight leg are visible side-on. The support
        // foot comes off the ground before the kicking leg settles back by frame five.
        private static readonly FightKey[] KickKeys={
            Ready,
            new(new(-5,.04f,-.02f),new(16,-22,0),new(-11,-68,-36),new(26,-53,53),new(-34,69),new(30,99)),
            new(new(-8,.095f,.07f),new(-6,29,-13),new(21,-57,-57),new(20,-33,53),new(-5,24),new(-139,26)),
            new(new(-13,.11f,.09f),new(-17,70,-16),new(30,-21,-69),new(-12,-28,72),new(15,30),new(-160,7)),
            new(new(-4,.065f,.09f),new(-5,19,-7),new(-4,-52,-31),new(-17,-48,38),new(-11,20),new(-91,13)),
            Ready,Ready
        };

        // Draw 456 is the Shaman's short horizontal arm sweep for both ordinary
        // forearm attacks. Her waist stays within a pixel of its original X.
        private static readonly FightKey[] ShamanSweepKeys={
            Ready,
            new(new(0,-.037f,0),new(12,35,6),new(-37,-26,-20),new(12,-57,32),new(-18,26),new(2,17)),
            new(new(0,.012f,0),new(0,-67,-2),new(2,-27,-42),new(-86,-9,63),new(-12,14),new(5,15)),
            new(new(0,0,-.012f),new(4,-20,0),new(-13,-31,-14),new(-31,-24,31),new(-9,14),new(-4,10))
        };

        private static readonly FightKey[] ShamanKickKeys={
            Ready,
            new(new(-4,.045f,-.025f),new(4,-16,0),new(-23,-36,-30),new(28,-41,28),new(-13,27),new(24,87)),
            new(new(-7,.074f,-.04f),new(-11,18,-6),new(12,-46,-41),new(36,-38,32),new(-7,24),new(-112,14)),
            new(new(-10,.145f,-.066f),new(-17,32,-8),new(23,-39,-46),new(42,-39,33),new(4,35),new(-135,12)),
            new(new(-6,.107f,-.06f),new(-11,14,-3),new(3,-48,-34),new(28,-37,26),new(-2,23),new(-92,17))
        };

        private static readonly FightKey HitBack=new(new(-12,0,-.08f),new(-17,-9,5),
            new(-57,-26,-37),new(-65,-31,45),new(-20,20),new(-9,23));
        private static readonly FightKey[] HurtKeys={
            Ready,Ready,Ready,HitBack,
            new(new(-16,.015f,-.10f),new(-24,-17,5),new(-78,-19,-40),new(-74,-24,43),new(-22,22),new(-6,20)),
            new(new(-13,-.03f,-.17f),new(-14,-11,7),new(-38,-23,-36),new(-35,-35,30),new(-23,33),new(4,21)),
            new(new(-4,-.012f,-.06f),new(-4,0,0),new(-14,-30,-23),new(-23,-28,17),new(-15,18),new(0,17))
        };

        private static readonly FightKey Prone=new(new(-83,-.36f,0),new(-8,-12,21),
            new(-32,-28,-57),new(-14,-14,39),new(-33,40),new(6,9));
        private static readonly FightKey[] CollapseKeys={
            Ready,Ready,Ready,HitBack,
            new(new(-44,-.055f,-.06f),new(-9,-9,9),new(-91,-14,-18),new(-84,-20,26),new(-22,27),new(6,25)),
            new(new(-78,-.24f,-.03f),new(-10,-13,11),new(-60,-24,-59),new(-51,-19,42),new(-17,29),new(19,15)),
            new(new(-89,-.31f,0),new(-8,-11,17),new(-43,-29,-61),new(-22,-20,42),new(-32,49),new(-15,26)),
            Prone
        };

        private static readonly FightKey[] TumbleKeys={
            new(new(69,.045f,0),new(8,8,6),new(-80,-37,-36),new(-28,-27,43),new(13,44),new(28,24)),
            new(new(154,-.035f,0),new(38,3,9),new(-44,-64,-33),new(-48,-67,37),new(-59,107),new(-51,94)),
            new(new(250,-.12f,0),new(8,10,8),new(-51,-41,-46),new(-75,-43,44),new(-13,39),new(-17,49)),
            new(new(322,-.045f,0),new(14,7,2),new(-41,-48,-35),new(-67,-28,35),new(-52,72),new(-23,61)),
            new(new(429,.045f,0),new(8,8,6),new(-80,-37,-36),new(-28,-27,43),new(13,44),new(28,24))
        };

        private static readonly FightKey SpiritOverhead=new(new(0,0,0),new(5,0,0),
            new(-161,-11,-18),new(-161,-11,18),new(-9,16),new(8,6));
        private bool presentingRelease;
        private bool releasedGear;

        private FightKey LeavingBody(int frame,out float height,out float stretch)
        {
            // Draw 360 holds the first five frames near the prone body, then its
            // feet lift 7, 27 and 45 source pixels above the object's position.
            // Draw 320 stays near the follower's feet and stretches vertically.
            float posture;
            if (shaman)
            {
                posture=frame switch { <=0=>0, 1=>.025f, 2 or 3=>.08f, 4=>.14f, 5=>.49f, 6=>.80f, _=>1f };
                height=frame switch { 6=>.05f, 7=>.16f, 8=>.60f, >=9=>1.00f, _=>0 };
                stretch=frame>=7 ? 1.34f : 1;
            }
            else
            {
                posture=frame switch { <=0=>0, 1=>.05f, 2=>.16f, 3=>.46f, _=>1f };
                height=0;
                stretch=frame>=4 ? 1.46f : 1;
            }
            return FightKey.Mix(Prone,SpiritOverhead,posture);
        }

        private void PoseWarriorGear(int draw,int frame,float departure)
        {
            if (draw is 88 or 144 || Crossing!=null && draw==408)
            {
                // The source work frame retains the curved blade behind his back.
                // Both hands are free to bring the stone hatchet down in front.
                var spine=bones[(int)Joint.Chest];
                var sheathed=bones[(int)Joint.RightEquipment];
                sheathed.SetPositionAndRotation(spine.TransformPoint(new Vector3(.125f,.095f,-.086f)),
                    spine.rotation*Quaternion.FromToRotation(new Vector3(0,.159f,.349f),new Vector3(-.15f,-.34f,-.06f)));
                sheathed.localScale=Vector3.one;
                var stowed=bones[(int)Joint.LeftEquipment];
                stowed.localPosition=Vector3.zero;
                stowed.localScale=Vector3.zero;
                releasedGear=true;
                return;
            }
            if (IslandHud.Modern && draw is 304 or 312 or 320)
            {
                float t=draw==304?Ease(.41f,.978f,departure):1;
                float scale=draw==320?1-Ease(0,.23f,departure):1;
                var sword=bones[(int)Joint.RightEquipment];
                var shield=bones[(int)Joint.LeftEquipment];
                void Drop(Transform gear,Vector3 position,Quaternion rotation)
                {
                    var held=gear.parent;
                    var arc=Vector3.up*(.161f*4*t*(1-t));
                    gear.SetPositionAndRotation(Vector3.Lerp(held.position,transform.TransformPoint(position),t)+transform.TransformVector(arc),
                        Quaternion.Slerp(held.rotation,transform.rotation*rotation,t));
                    gear.localScale=Vector3.one*scale;
                }
                Drop(sword,new(.327f,.026f,-.21f),Quaternion.Euler(0,32,90));
                Drop(shield,new(-.40f,.009f-.055f*scale,-.017f),Quaternion.FromToRotation(new(-.79f,0,.61f),Vector3.up));
                releasedGear=true;
                return;
            }
            bool onGround=draw==312 || draw==320;
            bool loose=onGround || (draw==304 && frame>=5);
            if (!loose && !releasedGear) return;
            releasedGear=loose;
            Transform blade=bones[(int)Joint.RightEquipment], guard=bones[(int)Joint.LeftEquipment];
            if (!loose)
            {
                blade.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                guard.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                blade.localScale=guard.localScale=Vector3.one;
                return;
            }
            // The first release drawing still has the Warrior equipment layer.
            // From frame one onward the original uses the same spirit as a Brave.
            bool hidden=draw==320 && frame>0;
            blade.localScale=guard.localScale=hidden ? Vector3.zero : Vector3.one;
            if (hidden) return;
            if (onGround || frame>=7)
            {
                SetGear(blade,new(.41f,.025f,-.08f),Quaternion.Euler(23,79,-5));
                SetGear(guard,new(-.40f,.04f,-.04f),Quaternion.FromToRotation(new(-.75f,.04f,.66f),Vector3.up));
            }
            else if (frame==6)
            {
                SetGear(blade,new(.34f,.27f,.22f),Quaternion.Euler(-54,-22,12));
                SetGear(guard,new(-.36f,.19f,.13f),Quaternion.Euler(32,0,-39));
            }
            else
            {
                SetGear(blade,new(.27f,.53f,.26f),Quaternion.Euler(-91,0,-16));
                SetGear(guard,new(-.29f,.40f,.25f),Quaternion.Euler(-22,-8,5));
            }

            void SetGear(Transform gear,Vector3 localPosition,Quaternion localRotation) =>
                gear.SetPositionAndRotation(transform.TransformPoint(localPosition),transform.rotation*localRotation);
        }

        private GameObject strikeArc;

        private void ShowStrikeArc(CharacterPose pose,int draw,float phase)
        {
            // Only the second impact drawing has a painted movement streak. The
            // Shaman sweeps horizontally at chest height. Followers trace their raised foot.
            bool sweep=shaman && (pose==CharacterPose.Punch || pose==CharacterPose.Push);
            float frame=phase*(shaman ? 3 : 6);
            bool visible=draw<0 && (sweep || (!shaman && pose==CharacterPose.Kick)) && frame>=1.82f && frame<2.65f;
            if (visible && !strikeArc)
            {
                if (!assets.StrikeArc) assets.StrikeArc=MakeStrikeArc(shaman);
                strikeArc=WorkProp("Melee movement streak",Joint.Hip,assets.StrikeArc,assets.Paint,Vector3.zero);
            }
            if (strikeArc && strikeArc.activeSelf!=visible) strikeArc.SetActive(visible);
        }

        private static Mesh MakeStrikeArc(bool horizontal)
        {
            const int sections=12;
            var vertices=new Vector3[2*(sections+1)];var colours=new Color32[vertices.Length];
            var triangles=new int[12*sections];
            var normals=new Vector3[vertices.Length];
            for(int i=0;i<=sections;i++)
            {
                float t=i/(float)sections, width=.017f*Mathf.Sin(t*Mathf.PI);
                float angle=(horizontal ? Mathf.Lerp(-110,119,t) : Mathf.Lerp(-100,125,t))*Mathf.Deg2Rad;
                Vector3 radial=horizontal ? new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle)) :
                    new Vector3(0,-Mathf.Cos(angle),Mathf.Sin(angle));
                Vector3 centre=horizontal ? new Vector3(0,.26f,.035f) : new Vector3(.075f,.025f,0);
                float radius=horizontal ? .405f : .42f;
                vertices[2*i]=centre+(radius-width)*radial;
                vertices[2*i+1]=centre+(radius+width)*radial;
                normals[2*i]=normals[2*i+1]=horizontal ? Vector3.up : Vector3.right;
                colours[2*i]=horizontal ? Ink(0xa5977a) : Ink(0x6e7f68);
                colours[2*i+1]=horizontal ? Ink(0xc6b798) : Ink(0x899b83);
                if(i==sections) continue;
                int a=2*i,b=a+1,c=a+2,d=a+3,j=12*i;
                triangles[j]=a; triangles[j+1]=c; triangles[j+2]=b;
                triangles[j+3]=b; triangles[j+4]=c; triangles[j+5]=d;
                triangles[j+6]=a; triangles[j+7]=b; triangles[j+8]=c;
                triangles[j+9]=b; triangles[j+10]=d; triangles[j+11]=c;
            }
            var mesh=new Mesh {name=horizontal ? "Shaman sweep" : "High kick streak"};
            mesh.vertices=vertices;mesh.colors32=colours;mesh.triangles=triangles;mesh.normals=normals;mesh.RecalculateBounds();
            return mesh;
        }

        private int previousCombatDraw=-1;
        private float combatDrawStart;

        private static FightKey At(FightKey[] frames,float frame)
        {
            float clamped=Mathf.Clamp(frame,0,frames.Length-1);
            int i=Mathf.FloorToInt(clamped);
            return FightKey.Mix(frames[i],frames[Mathf.Min(i+1,frames.Length-1)],Mathf.SmoothStep(0,1,clamped-i));
        }

        // Draw 40 alternates an extended stride and a passing step each turn.
        // The Warrior carries his blade forward on the opposing footfall, then folds
        // the blade back up beside his head while his feet pass.
        private static readonly FightKey[] WarriorGait =
        {
            new(new(0,-.022f,0),new(12,14,-4),new(-29,-58,-17),new(36,-51,14),new(-45,23),new(35,20)),
            new(new(0,.006f,0),new(8,4,1),new(-10,-66,-20),new(-9,-84,19),new(-10,21),new(-21,67)),
            new(new(0,-.022f,0),new(12,-17,4),new(24,-58,-24),new(-45,-25,22),new(35,20),new(-45,23)),
            new(new(0,.006f,0),new(8,-3,-1),new(2,-65,-18),new(2,-83,15),new(-21,67),new(-10,21)),
            new(new(0,-.022f,0),new(12,14,-4),new(-29,-58,-17),new(36,-51,14),new(-45,23),new(35,20))
        };

        private bool FightPose(CharacterPose pose,int draw,float phase,float turn,int spriteFrame,float gaitAge,out FightKey key)
        {
            if (previousCombatDraw!=draw) { previousCombatDraw=draw; combatDrawStart=Mathf.Floor(turn); }
            if (draw==40 && role==UnitRole.Warrior)
            {
                key=At(WarriorGait,spriteFrame>=0 ? spriteFrame+Mathf.Repeat(turn,1) : Mathf.Repeat(gaitAge,4));
                return true;
            }
            if (firewarrior && draw==56)
            {
                key=At(VolleyKeys,Mathf.Clamp(spriteFrame,0,4)+Mathf.Repeat(turn,1));
                return true;
            }
            if (draw is 296 or 584)
            {
                key=At(TumbleKeys,Mathf.Repeat(turn-combatDrawStart,4));
                return true;
            }
            if (draw==128)
            {
                key=HitBack;
                return true;
            }
            if (draw is 152 or 488)
            {
                // The Shaman's four draw-488 side frames all show the same
                // forward-facing horizontal body. Followers change extended limbs in flight.
                float beat=shaman ? 0 : Mathf.Sin((turn-combatDrawStart)*Mathf.PI/2);
                key=new FightKey(new(70,0,0),new(7+beat*8,4,2),new(-53+25*beat,-48,-42),
                    new(-71-24*beat,-30,37),new(21-19*beat,56),new(-16+24*beat,75));
                return true;
            }
            if (draw>=0) { key=default; return false; }
            float actionFrame=spriteFrame>=0 ? spriteFrame+Mathf.Repeat(turn,1) :
                Mathf.Clamp01(phase)*(shaman ? (pose==CharacterPose.Kick ? 4 : 3) : 6);
            switch(pose)
            {
                case CharacterPose.Walk when role==UnitRole.Warrior: key=At(WarriorGait,Mathf.Repeat(gaitAge,4)); return true;
                case CharacterPose.Push: key=At(shaman ? ShamanSweepKeys : ShoveKeys,actionFrame); return true;
                case CharacterPose.Punch: key=At(shaman ? ShamanSweepKeys : StrikeKeys,actionFrame); return true;
                case CharacterPose.Kick: key=At(shaman ? ShamanKickKeys : KickKeys,actionFrame); return true;
                case CharacterPose.Flinch: key=shaman ? Ready : At(HurtKeys,actionFrame); return true;
                case CharacterPose.Pushed: key=shaman ? Ready : HitBack; return true;
                default: key=default; return false;
            }
        }
    }
}
