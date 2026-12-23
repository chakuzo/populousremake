using System.Collections.Generic;
using UnityEngine;

namespace PopulousRemake
{
    // Articulated followers for the modelled four-tribe presentation.
    // Geometry is authored in character space, with +Z facing the target and Y at the soles.
    internal sealed partial class TribalFigure : MonoBehaviour
    {
        private enum Joint
        {
            Hip, Chest, Head, LeftArm, LeftElbow, LeftHand, RightArm, RightElbow, RightHand,
            LeftLeg, LeftKnee, LeftFoot, RightLeg, RightKnee, RightFoot, RightEquipment, LeftEquipment, Count
        }

        private Transform[] bones;
        private readonly Vector3[] rests = new Vector3[StudyJointCount];
        private readonly Bounds[] jointBounds = new Bounds[StudyJointCount];
        private readonly bool[] hasBounds = new bool[StudyJointCount];
        private readonly List<Vector3> hitVertices = new List<Vector3>();
        private int[] triangles;
        private int bakedFrame = -1;
        private UnitRole role;
        private bool shaman => role==UnitRole.Shaman;
        private bool brave => role==UnitRole.Brave;
        private bool spy => role==UnitRole.Spy;
        private bool preacher => role==UnitRole.Preacher;
        private bool firewarrior => role==UnitRole.Firewarrior;
        private float BodyScale => shaman ? (IslandHud.Modern ? .744f : .625f) : brave ? .56f : firewarrior || preacher || spy ? .59f : .615f;
        internal Vector3 ModelScale => casterLook==CasterLook.Coast ? new Vector3(.902f,1,.945f) :
            !shaman && IslandHud.Modern ? new Vector3(.875f,1,.921f) : Vector3.one;
        private Mesh pickMesh;
        private SkinnedMeshRenderer skin;
        private Vector2 heading = Vector2.down;

        internal static TribalFigure Create(Transform parent, UnitRole role, int tribe) =>
            BuildFigure(parent, role, tribe,
                role!=UnitRole.Shaman ? CasterLook.Standard : tribe==0 ? SelectedCaster :
                IslandHud.Modern ? CasterLook.Coast : CasterLook.Standard, false);

        private static TribalFigure BuildFigure(Transform parent, UnitRole role, int tribe, CasterLook look, bool study)
        {
            var root = new GameObject($"Tribe {tribe} {role} mesh").transform;
            root.SetParent(parent, false);
            var rig = root.gameObject.AddComponent<TribalFigure>();
            rig.role=role;
            rig.casterLook=look;
            rig.playerCaster=role==UnitRole.Shaman && tribe==0;
            rig.MakeSkeleton();
            // The mask gallery is in sculpt order. Route each of the four
            // additional tribes to the matching pigment without changing it.
            int mask=tribe switch {4=>5,5=>7,6=>4,7=>6,_=>tribe};
            rig.AcquireSkin(!study && look==CasterLook.Coast ? mask : tribe);
            rig.skin = root.gameObject.AddComponent<SkinnedMeshRenderer>();
            rig.skin.sharedMaterial = rig.assets.Paint;
            rig.skin.bones = rig.bones;
            rig.skin.rootBone = rig.bones[(int)Joint.Hip];
            rig.skin.sharedMesh = rig.assets.Mesh;
            if (look!=CasterLook.Coast && tribe!=0 && tribe!=8 && (look!=CasterLook.Standard || (IslandHud.Modern && !rig.shaman))) rig.Dye(tribe);
            // The skinned bounds are relative to the hip, including when the
            // staff is raised or the torso kneels. Include both heels in picks.
            rig.skin.localBounds = look==CasterLook.Standard && !IslandHud.Modern
                ? new Bounds(new Vector3(0, .55f, 0), new Vector3(1.6f, 1.6f, 1.8f))
                : new Bounds(Vector3.up*.06f, Vector3.one*1.96f);
            // The sprites stand about 30 source pixels high above their pivot, at 48 pixels per cell.
            root.localScale = rig.ModelScale * rig.BodyScale;
            if (!study) rig.MakeShadow();
            return rig;
        }

        private void Bone(Joint id, Joint parent, float x, float y, float z, string name=null)
        {
            var t = new GameObject(name ?? id.ToString()).transform;
            Vector3 rest = new Vector3(x, y, z);
            t.SetParent(id == Joint.Hip ? transform : bones[(int)parent], false);
            t.localPosition = id == Joint.Hip ? rest : rest - rests[(int)parent];
            bones[(int)id] = t;
            rests[(int)id] = rest;
        }

        private void MakeSkeleton()
        {
            int count=casterLook!=CasterLook.Standard ? StudyJointCount :
                role==UnitRole.Warrior || firewarrior || spy || brave ? (int)Joint.Count : (int)Joint.LeftEquipment;
            bool articulated=IslandHud.Modern && !shaman;
            bones=new Transform[count+(articulated?2:0)];
            Bone(Joint.Hip, Joint.Hip, 0, .487f, 0);
            Bone(Joint.Chest, Joint.Hip, 0, .624f, 0);
            Bone(Joint.Head, Joint.Chest, 0, .815f, .008f);
            foreach (int side in new[] { -1, 1 })
            {
                bool l = side < 0;
                Joint shoulder = l ? Joint.LeftArm : Joint.RightArm;
                Joint elbow = l ? Joint.LeftElbow : Joint.RightElbow;
                Joint thigh = l ? Joint.LeftLeg : Joint.RightLeg;
                Joint knee = l ? Joint.LeftKnee : Joint.RightKnee;
                float spread = shaman ? .147f : brave ? .15f : firewarrior || preacher || spy ? .165f : .181f;
                Bone(shoulder, Joint.Chest, side * spread, .758f, 0);
                Bone(elbow, shoulder, side * (spread + .044f), .601f, -.016f);
                Joint hand = l ? Joint.LeftHand : Joint.RightHand;
                Bone(hand, elbow, side * (spread+.056f), .468f, .015f);
                if(articulated)
                    Bone((Joint)(count+(l?1:0)),hand,side*(spread+.056f),.425f,.017f,l?"Left fingers":"Right fingers");
                if (role==UnitRole.Warrior || firewarrior || spy || brave)
                {
                    string item=spy || brave ? (l ? "Tinder" : "Torch flame") : firewarrior ? (l ? "Left palm fire" : "Right palm fire") : (l ? "Guard" : "Blade");
                    Bone(l ? Joint.LeftEquipment : Joint.RightEquipment, hand, side*(spread+.056f), .468f, .015f,item);
                }
                Bone(thigh, Joint.Hip, side * .071f, .469f, 0);
                Bone(knee, thigh, side * .089f, .279f, .022f);
                Bone(l ? Joint.LeftFoot : Joint.RightFoot, knee, side * .101f, .079f, -.006f);
            }
            if (shaman) Bone(Joint.RightEquipment,Joint.RightHand,rests[(int)Joint.RightHand].x,.455f,.033f,"Shaman staff");
            if (casterLook!=CasterLook.Standard)
            {
                Drape(FrontDrape,"Front drape",.398f,.112f);
                Drape(BackDrape,"Back drape",.398f,-.110f);
                Drape(FrontHem,"Front hem",.285f,.136f,FrontDrape);
                Drape(BackHem,"Back hem",.285f,-.132f,BackDrape);
                Bone((Joint)FanLeft,Joint.Head,-.062f,.953f,-.069f,"Left feathers");
                Bone((Joint)FanTop,Joint.Head,0,.995f,-.069f,"Top feathers");
                Bone((Joint)FanRight,Joint.Head,.062f,.953f,-.069f,"Right feathers");
                Bone((Joint)LocksLeft,Joint.Head,-.069f,.925f,-.040f,"Left hair");
                Bone((Joint)LocksRight,Joint.Head,.069f,.925f,-.040f,"Right hair");
            }
            if (preacher) Bone(Joint.RightEquipment,Joint.LeftHand,rests[(int)Joint.LeftHand].x,.468f,.015f,"Sermon book");
        }

        private void Rotate(Joint joint, float x, float y = 0, float z = 0) =>
            bones[(int)joint].localRotation = Quaternion.Euler(x, y, z);

        private static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        internal void Present(Vector2 facingXZ, CharacterPose pose, float phase, int drawOverride, float turn, int spriteFrame=-1, float workAge=0, float prayerLift=0, float voyageFrame=-1,float gaitAge=0)
        {
            projectionFrame=-1;
            if (facingXZ.sqrMagnitude > .001f) heading=facingXZ;
            float departure=0;
            if(IslandHud.Modern)
            {
                BeginMotion(heading,pose,drawOverride,turn);
                Balance(pose,drawOverride);
                if(drawOverride is 304 or 680 or 320 or 360)
                {
                    // The old eight-frame fall and five-frame release can wrap
                    // before the simulation transitions to the next pose.
                    departure=Mathf.Clamp01((turn-gestureStart)/(drawOverride is 304 or 680 ? 3.84f : 3f));
                    // A soul released from the water skips the prone interval.
                    if (turn-gestureStart<1 && (drawOverride==360 && spriteFrame==9 || drawOverride==320 && spriteFrame==4))
                    {
                        gestureStart=turn-3;
                        departure=1;
                    }
                    spriteFrame=Mathf.FloorToInt(departure*(drawOverride==360?9:drawOverride==320?4:7));
                }
            }
            else transform.localRotation = Quaternion.Euler(0, Mathf.Atan2(heading.x, heading.y) * Mathf.Rad2Deg, 0);
            bakedFrame = -1;
            float cycle = drawOverride==40 && spriteFrame>=0 ? (spriteFrame+Mathf.Repeat(turn,1)+1)*Mathf.PI*.5f :
                pose==CharacterPose.Walk && drawOverride<0 ? (gaitAge+1)*Mathf.PI*.5f :
                turn*Mathf.PI/(brave ? 2f : 5f);
            float stride = Mathf.Sin(cycle);
            float breathe = Mathf.Sin(turn * .21f);
            float p = Mathf.Clamp01(phase);
            float chest = 4 + breathe, twist = 0, roll = 0, dip = 0, lift = 0;
            float head = -chest, headTurn = 0;
            float lArm = -6, rArm = -9, lSpread = shaman ? -15 : -17, rSpread = shaman ? 13 : 16;
            float lElbow = shaman ? -23 : -32, rElbow = shaman ? -20 : -29;
            float lLeg = -5, rLeg = -4, lKnee = 9, rKnee = 8;
            bool struggling=drawOverride is 416 or 616;
            if (drawOverride==408)
            {
                // The passengers sit on the deck, with their heels ahead of the pelvis.
                // On the four original travel frames one knee draws in as the other extends.
                float ride=Mathf.Max(0,voyageFrame);
                dip=WorkCurve(ride,-.36f,-.36f,-.35f,-.36f);
                lLeg=WorkCurve(ride,-77,-83,-92,-70); rLeg=WorkCurve(ride,-88,-72,-76,-92);
                lKnee=WorkCurve(ride,29,9,19,39); rKnee=WorkCurve(ride,14,37,29,11);
                chest=WorkCurve(ride,-5,-3,-6,-4); head=-chest*.7f;
                twist=WorkCurve(ride,-3,3,-2,2);
                lArm=-12; rArm=-13; lElbow=-20; rElbow=-18; lSpread=-23; rSpread=22;
            }
            else if (drawOverride==424 && voyageFrame>=0)
            {
                // The Shaman stands even when all four other passengers are seated.
                chest=3;head=-3;
            }
            else if (pose == CharacterPose.Walk || struggling)
            {
                float panic = struggling ? 1f : 0f;
                float step = stride * (25 + 12 * panic);
                lLeg -= step; rLeg += step;
                lKnee += Mathf.Max(0, -stride) * 33; rKnee += Mathf.Max(0, stride) * 33;
                lArm += step; rArm -= step;
                twist = stride * 7; roll = Mathf.Cos(cycle) * 2;
                dip = -.012f * Mathf.Abs(Mathf.Cos(cycle));
                chest += 6 + 8 * panic;
                lSpread -= 45 * panic; rSpread += 45 * panic;
                lElbow -= 42 * panic; rElbow -= 42 * panic;
            }
            else if (drawOverride == 144)
            {
                // Preached-to followers kneel facing the open book.
                lLeg = rLeg = -61; lKnee = rKnee = 108;
                dip = -.12f; chest = 22 + 2*breathe; head = 6;
                lArm = rArm = -28; lElbow = rElbow = -57;
            }
            else if (pose == CharacterPose.Pray)
            {
                float raised = shaman ? .5f-.5f*Mathf.Cos(turn*.35f) : prayerLift;
                // Knees and shins remain planted as the torso and both arms rise.
                lLeg=rLeg=-35; lKnee=rKnee=123;
                dip=-.259f; chest=Mathf.Lerp(66,1,raised); head=Mathf.Lerp(-30,6,raised);
                lArm=rArm=Mathf.Lerp(-68,-157,raised);
                lElbow=rElbow=Mathf.Lerp(-9,-19,raised);
                lSpread=Mathf.Lerp(-16,-22,raised); rSpread=-lSpread;
            }
            else if (shaman && pose==CharacterPose.Cast && drawOverride<0 && spriteFrame>=0)
            {
                int cast=spriteFrame%12; float fraction=Mathf.Repeat(turn,1);
                dip=CastValue(CastLift,cast,fraction);
                float crouch=Mathf.Max(0,-dip)/.257f;
                chest=4+45*crouch; head=-chest*.5f;
                lLeg=rLeg=-6-71*crouch; lKnee=rKnee=10+107*crouch;
            }
            else if (pose == CharacterPose.Cast)
            {
                float gather = Ease(0, .36f, p) * (1 - Ease(.58f, .9f, p));
                float release = Ease(.32f, .60f, p) * (1 - Ease(.72f, 1, p));
                lArm = -16 - 88 * gather - 29 * release;
                rArm = -18 - 91 * gather - 28 * release;
                lSpread = -14 - 31 * gather; rSpread = 14 + 31 * gather;
                lElbow = rElbow = -28 - 32 * gather + 38 * release;
                chest = -14 * gather + 21 * release; head = -11 * gather;
                twist = -16 * gather + 12 * release; dip = -.023f * gather;
            }
            if (brave || role==UnitRole.Warrior || firewarrior && drawOverride==96)
            {
                ShowWorkProps(drawOverride);
                if (drawOverride is 72 or 80)
                {
                    // The bundle stays against the chest and both elbows stay bent through the gait.
                    chest=-5; twist=0; head=8;
                    lArm=-25; rArm=-27; lElbow=-82; rElbow=-79;
                    lSpread=2; rSpread=-3;
                    if (drawOverride==72)
                    {
                        float step=WorkCurve(workAge,-24,1,24,-1);
                        lLeg=step-5; rLeg=-step-5;
                        lKnee=9+Mathf.Max(0,-step); rKnee=9+Mathf.Max(0,step);
                    }
                }
                else if (drawOverride==88)
                {
                    float frame=spriteFrame>=0 ? spriteFrame+Mathf.Repeat(turn,1) : workAge+3;
                    chest=WorkCurve(frame,2,25,13,0); head=-chest*.6f;
                    twist=WorkCurve(frame,-14,18,5,-16);
                    rArm=WorkCurve(frame,-138,-51,-87,-145);
                    rElbow=WorkCurve(frame,-61,-34,-68,-77);
                    lArm=rArm+8; lElbow=rElbow-4; lSpread=7; rSpread=-5;
                    lLeg=-20; lKnee=29; rLeg=8; rKnee=13; dip=-.025f;
                }
                else if (drawOverride==96)
                {
                    float frame=spriteFrame>=0 ? spriteFrame+Mathf.Repeat(turn,1) : workAge;
                    chest=WorkCurve(frame,36,0,10,13); head=-chest*.7f;
                    dip=WorkCurve(frame,-.157f,0,.127f,.069f);
                    lArm=rArm=WorkCurve(frame,-26,-157,-34,-14);
                    lSpread=-WorkCurve(frame,40,16,76,52); rSpread=-lSpread;
                    lElbow=rElbow=WorkCurve(frame,-66,-14,-7,-15);
                    lLeg=WorkCurve(frame,-50,0,-61,-19); rLeg=WorkCurve(frame,-53,-3,-15,-35);
                    lKnee=WorkCurve(frame,101,3,84,23); rKnee=WorkCurve(frame,104,7,65,52);
                }
            }
            if(!IslandHud.Modern) ShowStrikeArc(pose,drawOverride,p);
            bool falling=drawOverride is 152 or 488;
            float hipPitch=0, wrist=0;
            if (FightPose(pose,drawOverride,p,turn,spriteFrame,gaitAge,out FightKey fight))
            {
                hipPitch=fight.Root.x; dip=fight.Root.y; lift=fight.Root.z;
                chest=fight.Chest.x; twist=fight.Chest.y; roll=fight.Chest.z; head=-chest*.5f; headTurn=-twist*.42f;
                lArm=fight.LeftArm.x; lElbow=fight.LeftArm.y; lSpread=fight.LeftArm.z;
                rArm=fight.RightArm.x; rElbow=fight.RightArm.y; rSpread=fight.RightArm.z;
                lLeg=fight.LeftLeg.x; lKnee=fight.LeftLeg.y; rLeg=fight.RightLeg.x; rKnee=fight.RightLeg.y;
                if (role==UnitRole.Warrior) wrist=Mathf.Clamp(-rArm-rElbow-30,-20,105);
            }
            else if(drawOverride==776)
            {
                chest=-25; head=-13; roll=8; rArm=-22; lArm=-16; rSpread=32; lSpread=-42;
                lLeg=-21; rLeg=12; rKnee=26; dip=-.028f;
            }
            bool collapsed=drawOverride is 304 or 680 or 312 or 352;
            bool released=drawOverride is 320 or 360;
            float releaseHeight=0, releaseStretch=1;
            if (collapsed || released)
            {
                // The prone stage holds a floor pose. The released soul straightens and
                // hangs with feet off the ground, on the shared native ascent clock.
                FightKey bodyPose=drawOverride is 304 or 680 ? CollapseKeys[Mathf.Clamp(spriteFrame,0,7)] : Prone;
                if (IslandHud.Modern)
                {
                    if(released)
                    {
                        float rise=Ease(.02f,1,departure);
                        bodyPose=FightKey.Mix(Prone,SpiritOverhead,rise);
                        releaseHeight=.19f*rise;
                        releaseStretch=1+.11f*rise;
                    }
                    else if(drawOverride is 304 or 680)
                        bodyPose=At(CollapseKeys,Mathf.Lerp(1.72f,7,departure));
                }
                else if (released) bodyPose=LeavingBody(spriteFrame,out releaseHeight,out releaseStretch);
                hipPitch=bodyPose.Root.x;dip=bodyPose.Root.y;lift=bodyPose.Root.z;
                chest=bodyPose.Chest.x;twist=bodyPose.Chest.y;roll=bodyPose.Chest.z;head=-chest*.6f;
                lArm=bodyPose.LeftArm.x;lElbow=bodyPose.LeftArm.y;lSpread=bodyPose.LeftArm.z;
                rArm=bodyPose.RightArm.x;rElbow=bodyPose.RightArm.y;rSpread=bodyPose.RightArm.z;
                lLeg=bodyPose.LeftLeg.x;lKnee=bodyPose.LeftLeg.y;rLeg=bodyPose.RightLeg.x;rKnee=bodyPose.RightLeg.y;
            }
            // The drawing's own vertical offset precedes the native 40-unit ascent.
            if (released || presentingRelease)
            {
                transform.localPosition=Vector3.up*releaseHeight;
                float scale=BodyScale;
                transform.localScale=Vector3.Scale(ModelScale,new Vector3(scale,scale*releaseStretch,scale));
                presentingRelease=released;
            }
            var hip = bones[(int)Joint.Hip];
            hip.localPosition = rests[(int)Joint.Hip] + new Vector3(0, dip, lift);
            Rotate(Joint.Hip, hipPitch, 0, roll * .45f);
            Rotate(Joint.Chest, chest, twist, roll * .55f);
            Rotate(Joint.Head, head, headTurn);
            Rotate(Joint.LeftArm, lArm, 0, lSpread); Rotate(Joint.RightArm, rArm, 0, rSpread);
            Rotate(Joint.LeftElbow, lElbow); Rotate(Joint.RightElbow, rElbow);
            if(role==UnitRole.Warrior) Rotate(Joint.RightHand,wrist);
            Rotate(Joint.LeftLeg, lLeg, 0, falling ? 0 : -4);
            Rotate(Joint.RightLeg, rLeg, 0, falling ? 0 : 4);
            Rotate(Joint.LeftKnee, lKnee); Rotate(Joint.RightKnee, rKnee);
            float ankle=drawOverride==408 ? .9f : .62f;
            Rotate(Joint.LeftFoot, -(lLeg+lKnee)*ankle); Rotate(Joint.RightFoot, -(rLeg+rKnee)*ankle);
            if (IslandHud.Modern)
            {
                Rotate(Joint.LeftHand,0);
                if (role!=UnitRole.Warrior) Rotate(Joint.RightHand,0);
                if(shaman)
                {
                    var stick=bones[(int)Joint.RightEquipment];
                    float staff=drawOverride is 352 or 360 ? 0 : drawOverride==680 ? 1-Ease(.31f,.69f,departure) : 1;
                    stick.localScale=Vector3.one*staff;
                    stick.localRotation=Quaternion.Euler(-15,0,-16);
                }
            }
            else if (shaman) PoseShamanHands(pose,drawOverride,spriteFrame,Mathf.Repeat(turn,1),voyageFrame);
            if (casterLook!=CasterLook.Standard) FollowStep(lLeg,rLeg);
            if(IslandHud.Modern)
                AnimateFigure(pose,drawOverride,turn,phase,gaitAge,workAge,prayerLift,spriteFrame);
            if (role==UnitRole.Warrior) PoseWarriorGear(drawOverride,spriteFrame,departure);
            if (firewarrior) PoseFirewarriorFlames(drawOverride,spriteFrame,turn);
            if (IslandHud.Modern)
            {
                if (drawOverride==88 && hatchet)hatchet.transform.rotation=transform.rotation*toolSwing;
                if (drawOverride is 72 or 80 && bundle)HoldTimber(turn);
                if (!shaman)
                {
                    GestureHands(pose,drawOverride,prayerLift,turn);
                    Emote(pose,drawOverride,turn,phase,prayerLift);
                }
                if (preacher)Book(drawOverride,turn/IslandSimulation.TicksPerSecond);
                if (spy || brave)Tinder(drawOverride,turn-gestureStart);
                if (Crossing!=null || paddle)ShowPaddle(drawOverride);
                if (Outside==WildActivity.Eat || fruit)ShowFruit(drawOverride,turn-gestureStart);
            }
            else
            {
                if (preacher) PoseSermonBook(drawOverride,spriteFrame);
                if (spy || brave) PoseFireStarter(drawOverride,spriteFrame);
            }
            // Native cast uses progressively smaller contact prints as the Shaman leaves the ground.
            bool aloft=shaman && pose==CharacterPose.Cast && drawOverride<0 && spriteFrame is >=3 and <=9;
            float width=aloft ? spriteFrame is >=5 and <=8 ? 9f/21 : 16f/21 : 1;
            if(IslandHud.Modern)
            {
                float contact=shaman?1-Mathf.InverseLerp(.51f,.72f,hip.localPosition.y)*.51f:1;
                PlaceShadow(contact,contact);
            }
            else PlaceShadow(width,aloft ? .5f : 1);
        }

        private void PlaceHand(bool left,Vector3 target)
        {
            var arm=bones[(int)(left ? Joint.LeftArm : Joint.RightArm)];
            var elbow=bones[(int)(left ? Joint.LeftElbow : Joint.RightElbow)];
            var hand=bones[(int)(left ? Joint.LeftHand : Joint.RightHand)];
            Vector3 shoulder=transform.InverseTransformPoint(arm.position);
            float upper=elbow.localPosition.magnitude,lower=hand.localPosition.magnitude;
            Vector3 axis=(target-shoulder).normalized;
            float reach=Mathf.Clamp((target-shoulder).magnitude,.04f,upper+lower-.0001f);
            float along=(upper*upper-lower*lower+reach*reach)/(2*reach);
            Vector3 outside=new(left ? -.7f : .7f,-.85f,-.2f);
            Vector3 bend=Vector3.ProjectOnPlane(outside,axis).normalized;
            Vector3 joint=shoulder+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            Vector3 desiredElbow=transform.TransformPoint(joint), desiredHand=transform.TransformPoint(shoulder+axis*reach);
            arm.rotation=Quaternion.FromToRotation(elbow.position-arm.position,desiredElbow-arm.position)*arm.rotation;
            elbow.rotation=Quaternion.FromToRotation(hand.position-elbow.position,desiredHand-elbow.position)*elbow.rotation;
        }

        private int projectionFrame=-1;
        private Matrix4x4 projection;
        private Rect viewport, projected;
        private Vector3 projectedRoot;
        private bool anyProjected;

        // Reject a distant cursor against a conservative sphere first.
        // In clip space the four edges of the cursor's padded square are
        // planes. Their distances stay valid at wide FOVs and near the eye.
        internal bool NearPointer(Camera camera,Vector2 pointer,float padding)
        {
            if(!camera || !gameObject.activeInHierarchy)return false;
            var area=camera.pixelRect;
            if(area.width<1 || area.height<1)return false;
            var m=camera.projectionMatrix*camera.worldToCameraMatrix;
            var centre=transform.position;
            float x=(pointer.x-area.x)*2/area.width-1;
            float y=(pointer.y-area.y)*2/area.height-1;
            var v=m*new Vector4(centre.x,centre.y,centre.z,1);
            float r=BodyScale*2.95f;
            float depth=Mathf.Max(0,v.w+r);
            return Mathf.Abs(v.x-x*v.w)<=r*(Mathf.Abs(m.m00)+Mathf.Abs(m.m01)+Mathf.Abs(m.m02)+Mathf.Abs(x))+2*padding*depth/area.width &&
                Mathf.Abs(v.y-y*v.w)<=r*(Mathf.Abs(m.m10)+Mathf.Abs(m.m11)+Mathf.Abs(m.m12)+Mathf.Abs(y))+2*padding*depth/area.height;
        }

        internal bool TryGetScreenBounds(Camera camera, out Rect bounds)
        {
            bounds=default;
            if (!camera || !gameObject.activeInHierarchy)return false;
            var screen=camera.pixelRect;
            var vp=camera.projectionMatrix*camera.worldToCameraMatrix;
            Vector3 root=transform.position;
            if(projectionFrame==Time.frameCount && projection.Equals(vp) && viewport==screen && projectedRoot.Equals(root))
            {
                bounds=projected;
                return anyProjected;
            }
            projectionFrame=Time.frameCount;
            projection=vp;
            viewport=screen;
            projectedRoot=root;
            float x0=float.MaxValue,y0=float.MaxValue,x1=float.MinValue,y1=float.MinValue;
            for(int i=0;i<bones.Length;i++)
            {
                if(!hasBounds[i])continue;
                var box=jointBounds[i];
                var lo=box.min;
                var hi=box.max;
                // Project the eight corners of the same animated joint boxes
                // as the overlap picker, avoiding a native call per corner.
                var m=vp*bones[i].localToWorldMatrix;
                for(int k=0;k<8;k++)
                {
                    float x=(k&1)==0 ? lo.x:hi.x;
                    float y=(k&2)==0 ? lo.y:hi.y;
                    float z=(k&4)==0 ? lo.z:hi.z;
                    float w=x*m.m30+y*m.m31+z*m.m32+m.m33;
                    if(w<=0)continue;
                    float s=(x*m.m00+y*m.m01+z*m.m02+m.m03)/w;
                    float t=(x*m.m10+y*m.m11+z*m.m12+m.m13)/w;
                    if(s<x0)x0=s;
                    if(s>x1)x1=s;
                    if(t<y0)y0=t;
                    if(t>y1)y1=t;
                }
            }
            anyProjected=x0<=x1;
            if(anyProjected)
            {
                float w=screen.width*.5f,h=screen.height*.5f;
                bounds=Rect.MinMaxRect(screen.x+(1+x0)*w,screen.y+(1+y0)*h,
                    screen.x+(1+x1)*w,screen.y+(1+y1)*h);
            }
            projected=bounds;
            return anyProjected;
        }

        internal bool HitsBody(Ray ray)
        {
            if (!gameObject.activeInHierarchy) return false;
            if (casterLook!=CasterLook.Standard && !skin.bounds.IntersectRay(ray)) return false;
            if (pickMesh == null) pickMesh = new Mesh { name = "Picking mesh" };
            if (bakedFrame != Time.frameCount)
            {
                // With our scaled rig, the default bake already shrinks the vertices.
                // Restore rig-local coordinates before testing a ray in that same space.
                skin.BakeMesh(pickMesh,true);
                pickMesh.GetVertices(hitVertices);
                bakedFrame = Time.frameCount;
            }
            Vector3 o = transform.InverseTransformPoint(ray.origin);
            Vector3 dir = transform.InverseTransformVector(ray.direction);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = hitVertices[triangles[i]], e1 = hitVertices[triangles[i+1]]-a, e2 = hitVertices[triangles[i+2]]-a;
                Vector3 h = Vector3.Cross(dir,e2);
                float det = Vector3.Dot(e1,h);
                if (Mathf.Abs(det) < .0000001f) continue;
                Vector3 s = o-a;
                float u = Vector3.Dot(s,h)/det;
                if (u < 0 || u > 1) continue;
                Vector3 q = Vector3.Cross(s,e1);
                float v = Vector3.Dot(dir,q)/det;
                if (v >= 0 && u+v <= 1 && Vector3.Dot(e2,q)/det >= 0) return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            ReleaseSkin();
            if (pickMesh != null) Destroy(pickMesh);
            if (shadowMesh != null) Destroy(shadowMesh);
        }
    }
}
