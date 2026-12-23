using UnityEngine;
using Clip = PopulousRemake.TrialMovement.Clip;

namespace PopulousRemake
{
    internal sealed partial class TribalFigure
    {
        private TrialMovement tracks;
        private Quaternion[] previousRotations;
        private Vector3 priorPelvis, previousGround;
        private CharacterPose priorPose;
        private int priorDraw;
        private float lastTurn=-1000f, blendStarted, blendSeconds, stepTime, running, facingAngle, offset;
        private float elapsed, travel, bodySpeed, lean, vigour, gesturePhase, settledSpeed;
        private bool first,risingFromPrayer,blendFeet;
        private float prayerFollow;
        internal bool Founding;
        private bool inCeremony;
        internal float Flourish => shaman && !guardPose && priorPose==CharacterPose.Idle && priorDraw<0 && !flyingPose && blendSeconds<=0
            ? IdleCycle(lastTurn/IslandSimulation.TicksPerSecond) : -1;
        private float IdleCycle(float time) => Mathf.Repeat(time/5+(playerCaster?0:offset),1);

        internal IslandSpell CastingSpell {get;set;}
        internal int InvocationTurns=10;
        private static Clip Invocation(IslandSpell spell) => spell switch
        {
            IslandSpell.Blast => Clip.Hurl,
            IslandSpell.Lightning or IslandSpell.Firestorm => Clip.Tempest,
            IslandSpell.Erosion or IslandSpell.LandBridge or IslandSpell.Earthquake or
                IslandSpell.Flatten or IslandSpell.Volcano => Clip.Fault,
            IslandSpell.Convert or IslandSpell.Invisibility or IslandSpell.Hypnotism or
                IslandSpell.MagicalShield or IslandSpell.Bloodlust => Clip.Bless,
            IslandSpell.AngelOfDeath or IslandSpell.GhostArmy or IslandSpell.Armageddon => Clip.Summon,
            IslandSpell.Whirlwind or IslandSpell.Swarm or IslandSpell.Swamp => Clip.Whorl,
            _ => Clip.Cast
        };

        internal bool StrikingWall {get;set;}
        internal int WallStrokeStart {get;set;}=-1;
        internal MeleeStance Duel;
        internal FlightPath Flight;
        private bool guardPose;
        private float walkHeading, walkTurn, walking;
        internal float WorkCycle {get;private set;}

        private void BeginMotion(Vector2 facing,CharacterPose pose,int draw,float turn)
        {
            // Simulation movement has already been interpolated onto the island.
            // Drive the feet from this distance, including on diagonal paths.
            float dt=(turn-lastTurn)/IslandSimulation.TicksPerSecond;
            var here=transform.parent.position;
            Vector3 delta=here-previousGround;
            delta.x=WorldMap.Near(here.x,previousGround.x)-previousGround.x;
            delta.z=WorldMap.Near(here.z,previousGround.z)-previousGround.z;
            travel=new Vector2(delta.x,delta.z).magnitude;
            first=lastTurn<0 || dt<0 || dt>.45f || travel>1.1f;
            bool guard=pose==CharacterPose.Idle && draw<0 && Duel.Guard;
            bool flight=Flight.Gripped || Flight.Tumble && !Duel.Skidding && draw is -1 or 584 or 296 or 152 or 488 or 128;
            bool newPose=Flight.Gripped!=inJaws || Founding!=inCeremony || flight!=flyingPose || !flight && (pose!=priorPose || draw!=priorDraw || guardPose!=guard);
            if(inCeremony && !Founding && !first)
            {
                // An order can interrupt the turn at any angle. Transfer its
                // heading from the animated hips to the root *before* taking
                // the transition pose. The standing foot stays in world space.
                var hip=bones[0];
                Vector3 sight=hip.localRotation*Vector3.forward;
                float angle=Mathf.Atan2(sight.x,sight.z)*Mathf.Rad2Deg;
                var undo=Quaternion.Euler(0,-angle,0);
                hip.localRotation=undo*hip.localRotation;
                hip.localPosition=undo*hip.localPosition;
                facingAngle+=angle;
                transform.localRotation=Quaternion.Euler(0,facingAngle,0);
            }
            inCeremony=Founding;
            flyingPose=flight;
            inJaws=Flight.Gripped;
            guardPose=guard;
            if(tracks==null)
            {
                tracks=new TrialMovement();
                previousRotations=new Quaternion[bones.Length];
                offset=Mathf.Repeat(here.x*.38823f+here.z*.7258f,1);
                vigour=.92f+.16f*offset;
            }
            float goal=Founding ? 0 : Mathf.Atan2(facing.x,facing.y)*Mathf.Rad2Deg;
            if(first)
            {
                lastTurn=turn;
                facingAngle=walkHeading=goal;
                walking=walkTurn=0;
                stepTime=offset;
                blendSeconds=bodySpeed=settledSpeed=running=lean=dt=travel=0;
            }
            if(first || newPose)
            {
                leftSupport=rightSupport=default;
                risingFromPrayer=!first && priorPose==CharacterPose.Pray && priorDraw<0 &&
                    (pose==CharacterPose.Walk || pose==CharacterPose.Idle);
                blendFeet=!first && draw<0 && priorDraw<0 && pose is (CharacterPose.Walk or CharacterPose.Idle) &&
                    priorPose is (CharacterPose.Idle or CharacterPose.Walk or CharacterPose.Pray);
                if(blendFeet)
                {
                    startLeft=CurrentFoot(Joint.LeftFoot);
                    startRight=CurrentFoot(Joint.RightFoot);
                }
                if(!first && pose==CharacterPose.Walk && priorPose!=CharacterPose.Walk)
                {
                    stepTime=risingFromPrayer?.188f:(offset>.5f?.5f:0)+.117f+.12f*Mathf.Repeat(2*offset,1);
                    walking=walkTurn=running=bodySpeed=settledSpeed=0;
                }
            }
            if(newPose && !first)
            {
                priorPelvis=bones[0].localPosition;
                for(int i=0;i<bones.Length;i++)previousRotations[i]=bones[i].localRotation;
                blendStarted=turn;
                blendSeconds=draw==144?.303f : priorDraw==144 && draw<0 && pose is CharacterPose.Idle or CharacterPose.Walk?.276f :
                    shaman && pose==CharacterPose.Pray?.42f :
                    risingFromPrayer?(shaman?.32f:.219f) :
                    pose==CharacterPose.Pray || priorPose==CharacterPose.Pray?.245f :
                    draw is 296 or 584 or 488 or 152 or 56 or 304 or 680 || pose is CharacterPose.Flinch or CharacterPose.Pushed?.044f :
                    shaman && pose is CharacterPose.Punch or CharacterPose.Push or CharacterPose.Kick?.083f:
                    pose is CharacterPose.Punch or CharacterPose.Kick or CharacterPose.Push?.066f:.132f;
            }
            if(dt>0)
            {
                bool engaged=Duel.Guard || Duel.Skidding;
                float k=1-Mathf.Exp(-dt*(engaged?34:18));
                // Resolve the 12 Hz tangent on broad, continuous walking turns.
                // Bypass this filter on an about-face or a break into a run.
                bool arc=pose==CharacterPose.Walk && !newPose && bodySpeed<1.85f &&
                    Mathf.Abs(Mathf.DeltaAngle(walkHeading,goal))<28;
                walkHeading=arc?Mathf.LerpAngle(walkHeading,goal,1-Mathf.Exp(-dt*17)):goal;
                float angle=Mathf.DeltaAngle(facingAngle,walkHeading);
                float sweep=dt*(engaged?1380:735);
                float dyaw=Mathf.Clamp(angle*k,-sweep,sweep);
                facingAngle+=dyaw;
                walkTurn=Mathf.Lerp(walkTurn,Mathf.Clamp(dyaw/dt,-95,95),1-Mathf.Exp(-dt*9));
                lean=Mathf.Lerp(lean,Mathf.Clamp(angle*.105f,-7,7),k);
                float speed=travel/BodyScale/dt;
                bodySpeed=Mathf.Lerp(bodySpeed,speed,1-Mathf.Exp(-dt*22));
                if(pose==CharacterPose.Walk || draw is 40 or 72 or 416 or 616)
                {
                    settledSpeed=Mathf.Lerp(settledSpeed,bodySpeed,1-Mathf.Exp(-6*dt));
                    float fast=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.49f,2.29f,bodySpeed));
                    running=Mathf.MoveTowards(running,fast,dt*7.5f);
                    // Ordinary walking has its own timing and contact path. Leave
                    // sprint, carrying, swimming and the staff gait independent.
                    float walk=!shaman && draw<0 && pose==CharacterPose.Walk
                        ? Ease(.19f,.58f,bodySpeed)*(1-Ease(1.20f,1.84f,bodySpeed)) : 0;
                    walking=Mathf.MoveTowards(walking,walk,dt*6);
                    float advance=Mathf.Min(2.13f*dt,travel/BodyScale/StrideLength);
                    stepTime=Mathf.Repeat(stepTime+advance,1);
                }
            }
            elapsed=Mathf.Max(dt,0);
            transform.localRotation=Quaternion.Euler(0,facingAngle,0);
            if(first || newPose)gesturePhase=-1;
            if(first || draw!=priorDraw)gestureStart=Mathf.Floor(turn);
            lastTurn=turn;previousGround=here;
            priorDraw=draw;priorPose=pose;
        }

        private void AnimateFigure(CharacterPose pose,int draw,float turn,float phase,float age,float workAge,float prayer,int frame)
        {
            float time=turn/IslandSimulation.TicksPerSecond;
            bool special=draw>=0;
            if(inJaws)HeldAloft(turn);
            else if(LandingPhase>=0)StepAshore(LandingPhase);
            else if(flyingPose)Toss();
            else if(Founding)ReadTrack(Clip.Founding,turn/53f);
            else if(Outside==WildActivity.Eat && draw==16)EatFruit(turn-gestureStart,time);
            else if(Outside==WildActivity.Drink && draw==32)TakeWater(turn-gestureStart,time);
            else if(Outside==WildActivity.Watch && !special && pose==CharacterPose.Idle)LookAround(time);
            else if(shaman && StrikingWall && draw==424)
            {
                WorkCycle=Mathf.Repeat(WallStrokeStart>=0 ? (turn-WallStrokeStart)/10f : turn/10f+offset,1);
                Clash(CharacterPose.Punch,WorkCycle,age,frame,turn);
            }
            else if(GroundLoad || LowerLoad>0 || draw is 72 or 80 && turn<pickupEnd)
                Haul(turn,draw);
            else if((!special && pose==CharacterPose.Walk) || draw is 40 or 72)
                Travel(draw,time);
            else if(!special && pose==CharacterPose.Pray)
            {
                if(shaman)ReadTrack(Clip.Pray,0);
                else Entreat(prayer,time);
            }
            else if(shaman && pose==CharacterPose.Cast && (!special || draw==424))
            {
                // The opening rite begins on a carry-over frame. New spell
                // gestures use the simulation release clock, with sub-turn motion.
                float t=Mathf.Clamp01(phase+Mathf.Repeat(turn,1)/InvocationTurns);
                if(phase<0)t=Mathf.Repeat(age/12,1);
                if(gesturePhase<0 || t<gesturePhase-.4f)gesturePhase=t;
                else gesturePhase=Mathf.Max(gesturePhase,t);
                ReadTrack(Invocation(CastingSpell),gesturePhase);
            }
            else if(!special && pose==CharacterPose.Idle)
            {
                if(guardPose)Clash(CharacterPose.Idle,0,age,frame,turn);
                else if(shaman)ReadTrack(Clip.Idle,IdleCycle(time));
                else Rest(time);
            }
            else if(draw==88 || draw==96 && !shaman) WorkBeat(draw,workAge,turn,frame);
            else if(draw==56 && firewarrior)ThrowFire(Mathf.Max(0,frame)+Mathf.Repeat(turn,1));
            else if(draw==136 && (brave || spy))Kindling(turn-gestureStart);
            else if(preacher && draw is 160 or 168 or 176 or 184) TellStory(draw,turn-gestureStart,time);
            else if(draw is 416 or 616)Struggle(time,draw);
            else if(draw==48)Rest(time);
            else if(draw==144) ListenToSermon(time);
            else if(draw==80) Carry(time);
            else if(draw==424 && shaman && Crossing!=null)Lookout(time);
            else if(draw==424 && shaman)ReadTrack(pose==CharacterPose.Pray?Clip.Pray:Clip.Idle,0);
            else if(draw==408 && Crossing!=null)Row(time);
            else if(draw==408) Ride(time);
            else if(!special && pose is CharacterPose.Punch or CharacterPose.Kick or CharacterPose.Push or CharacterPose.Flinch or CharacterPose.Pushed)
                Clash(pose,phase,age,frame,turn);

            if(draw is 304 or 680 or 312 or 352 or 320 or 360)RestOnGround();

            // Snapshot on state changes only. Cross-fade against the exact
            // displayed pose so repeated commands never restart from bind pose.
            if(blendSeconds>0)
            {
                float t=(turn-blendStarted)/(blendSeconds*IslandSimulation.TicksPerSecond);
                if(t>=1)blendSeconds=0;
                else
                {
                    t=Mathf.SmoothStep(0,1,t);
                    var endL=blendFeet?CurrentFoot(Joint.LeftFoot):default;
                    var endR=blendFeet?CurrentFoot(Joint.RightFoot):default;
                    bones[0].localPosition=Vector3.Lerp(priorPelvis,bones[0].localPosition,t);
                    int joints=shaman?bones.Length:15;
                    for(int i=0;i<joints;i++)
                        bones[i].localRotation=Quaternion.SlerpUnclamped(previousRotations[i],bones[i].localRotation,t);
                    if(risingFromPrayer)
                    {
                        // Lead with a shoulder, then transfer weight onto the
                        // forward knee. The trailing toes must clear the ground.
                        float rise=4*t*(1-t);
                        var hip=bones[0];
                        hip.localPosition+=new Vector3(.023f*rise,.017f*rise,.012f*rise);
                        bones[(int)Joint.Chest].localRotation*=Quaternion.Euler(8*rise,-9*rise,4*rise);
                    }
                    if(blendFeet)
                    {
                        var l=Transition(startLeft,endL,risingFromPrayer?Mathf.InverseLerp(.14f,1,t):t,risingFromPrayer?.025f:0);
                        var r=Transition(startRight,endR,risingFromPrayer?Mathf.InverseLerp(0,.69f,t):t,risingFromPrayer?.048f:0);
                        Plant(l,r,terrain:false);
                    }
                }
            }
            if(inJaws)
            {
                // Pin the ribs between the jaws through pose transitions.
                Vector3 chest=Vector3.Lerp(bones[(int)Joint.Chest].position,bones[(int)Joint.Head].position,.27f);
                bones[0].position+=Flight.Grip-chest;
            }
        }

        private void ReadTrack(Clip action,float cycle)
        {
            tracks.At(action,cycle);
            bones[0].localPosition=tracks.Root;
            int n=shaman?bones.Length:15;
            for(int i=0;i<n;i++)bones[i].localRotation=tracks.Pose[i];
        }

        private void Rest(float time)
        {
            float t=(time*(.92f+.19f*offset)+offset*2.8f)*2.34f;
            float breath=Mathf.Sin(t), shift=Mathf.Sin(.55f*t), look=Mathf.Sin(.39f*t);
            float load=role==UnitRole.Warrior?1:0;
            bones[0].localPosition=rests[0]+new Vector3(.011f*shift,-.013f+.0038f*breath,0);
            Rotate(Joint.Hip,0,shift*2.8f);
            Rotate(Joint.Chest,4+1.65f*breath+3*load,shift*3,-2*shift);
            Rotate(Joint.Head,-4-breath,11*look*look*look-4*shift,shift);
            Rotate(Joint.LeftArm,-4+shift,-3,-7+1.4f*breath-load*5);
            Rotate(Joint.RightArm,-6-2*shift,3,8+1.5f*breath+load*4);
            Rotate(Joint.LeftElbow,preacher?-63:-19-35*load+4*breath);
            Rotate(Joint.RightElbow,-23-30*load+4.3f*Mathf.Cos(t));
            Rotate(Joint.LeftLeg,-8-1.3f*shift,0,-3);
            Rotate(Joint.RightLeg,-6-1.3f*shift,0,3);
            Rotate(Joint.LeftKnee,13+1.4f*shift);
            Rotate(Joint.RightKnee,11-1.4f*shift);
            Plant(new(-.112f,Sole,.034f,0,-8),new(.112f,Sole,-.046f,0,9));
        }
        private void ListenToSermon(float time)
        {
            // Sit back onto the heels. The two shins lie nearly flat,
            // and the hands come together as the head drops for a bow.
            float t=time*2.26f+offset*6.28f;
            float bow=Ease(-.62f,.98f,Mathf.Sin(t));
            float nod=Mathf.Sin(t*2+.43f);
            float sway=Mathf.Sin(.63f*t);
            float hips=.184f+.012f*bow;
            bones[0].localPosition=new Vector3(.007f*sway,hips,-.058f+.033f*bow);
            Rotate(Joint.Hip,0,0,0);
            float thighs=-44+5*bow;
            Rotate(Joint.LeftLeg,thighs,3,-3);
            Rotate(Joint.RightLeg,thighs,-3,3);
            Rotate(Joint.LeftKnee,91-thighs);
            Rotate(Joint.RightKnee,91-thighs);
            Rotate(Joint.LeftFoot,-30);
            Rotate(Joint.RightFoot,-30);
            Rotate(Joint.Chest,19+39*bow+2*nod,3*sway,1.5f*sway);
            Rotate(Joint.Head,-21+25*bow+3*nod,-4*sway,-2*sway);
            float spread=.106f-.082f*bow;
            float level=.421f-.175f*bow+.012f*nod;
            float reach=.222f+.075f*bow;
            ReachAcross(Joint.LeftArm,new Vector3(-spread,level,reach)*BodyScale,new Vector3(-.81f,-1,-.31f),1);
            ReachAcross(Joint.RightArm,new Vector3(spread,level,reach)*BodyScale,new Vector3(.81f,-1,-.31f),1);
            Rotate(Joint.LeftHand,-5-29*bow,-11-19*bow,-23*bow);
            Rotate(Joint.RightHand,-5-29*bow,11+19*bow,23*bow);
        }

        private void Entreat(float lift,float time)
        {
            float drift=Mathf.Sin(3.7f*time+offset*6.28f);
            // The worship clock supplies an eased envelope. Easing it a
            // second time made the wrists jerk at the middle of the bow.
            if(first || blendStarted==lastTurn)prayerFollow=lift;
            else prayerFollow=Mathf.Lerp(prayerFollow,lift,1-Mathf.Exp(-elapsed*17));
            float body=.03f+.94f*lift;
            float arms=.42f*lift+.58f*prayerFollow;
            float opening=4*arms*(1-arms);
            float delay=(prayerFollow-lift)*16;
            float breath=Mathf.Sin(time*2.29f+offset*5);
            bones[0].localPosition=new Vector3(.005f*drift,.233f,-.094f);
            Rotate(Joint.Hip,0,0,0);
            Rotate(Joint.LeftLeg,-31,3,-2); Rotate(Joint.RightLeg,-31,-3,2);
            Rotate(Joint.LeftKnee,135); Rotate(Joint.RightKnee,135);
            Rotate(Joint.LeftFoot,-36); Rotate(Joint.RightFoot,-36);
            Rotate(Joint.Chest,61-55*body+1.7f*drift,drift*3,-2.7f*breath);
            Rotate(Joint.Head,-29+17*body+2*drift-1.7f*delay,3*drift);
            float raise=-57-(81+4*vigour)*arms;
            float spread=13+11*body+8*opening;
            Rotate(Joint.LeftArm,raise-4*drift-delay,-3,-spread-2*breath);
            Rotate(Joint.RightArm,raise+4*drift+delay,3,spread-2*breath);
            Rotate(Joint.LeftElbow,-12-8*arms-4*drift-12*opening);
            Rotate(Joint.RightElbow,-13-9*arms+4*drift-9*opening);
            Rotate(Joint.LeftHand,11*arms+delay,-17*arms,-6*breath);
            Rotate(Joint.RightHand,13*arms+delay,18*arms,6*breath);
        }


        private void Carry(float time)
        {
            float bump=Mathf.Sin(time*6)*1.4f;
            Rotate(Joint.Chest,-5+bump);
            Rotate(Joint.Head,5-.55f*bump,0,0);
            Rotate(Joint.LeftArm,-26,0,2);
            Rotate(Joint.RightArm,-27,0,-3);
            Rotate(Joint.LeftElbow,-82);
            Rotate(Joint.RightElbow,-79);
        }

        private void Ride(float time)
        {
            float swing=Mathf.Sin(time*2.9f+offset*5.5f);
            Rotate(Joint.Chest,-6+swing*2.4f,4*swing,-3*swing);
            Rotate(Joint.Head,6-swing*2,-6*swing);
            Rotate(Joint.LeftArm,-9,0,-19);
            Rotate(Joint.RightArm,-14,0,19);
        }

        private static float Gesture(float u,float a,float b,float c,float d) =>
            Ease(a,b,u)*(1-Ease(c,d,u));

        private void WorkBeat(int draw,float workAge,float turn,int frame)
        {
            float u=Mathf.Repeat(((frame>=0 ? Mathf.FloorToInt(turn) : Mathf.FloorToInt(workAge))+
                Mathf.Repeat(turn,1))/8f+offset,1);
            if((Felling || Joinery) && draw==88)u=ChopPhase(turn,workAge);
            if(StrikingWall && WallStrokeStart>=0)u=Mathf.Repeat((turn-WallStrokeStart)/8f,1);
            WorkCycle=u;
            float swing=Gesture(u,.01f,.32f,.36f,.57f);
            float hit=Gesture(u,.35f,.535f,.60f,.94f);
            if(draw==88)
            {
                // Both hands lead the head of the tool, then drop the shoulder
                // through contact. The pause at the bottom reads at match zoom.
                bones[0].localPosition=rests[0]+new Vector3(.023f*swing,-.04f-.042f*hit,.04f*hit-.027f*swing);
                Rotate(Joint.Chest,13-18*swing+34*hit,-12-26*swing+34*hit,-4*swing+6*hit);
                Rotate(Joint.Head,-9+15*swing-13*hit,12+16*swing-26*hit);
                Rotate(Joint.RightArm,-71-83*swing+19*hit,0,-7);
                Rotate(Joint.LeftArm,-63-75*swing+19*hit,0,11);
                Rotate(Joint.RightElbow,-32-40*swing+17*hit);
                Rotate(Joint.LeftElbow,-37-40*swing+17*hit);
                Rotate(Joint.LeftLeg,-25-16*hit,0,-5);
                Rotate(Joint.RightLeg,6-8*hit,0,4);
                Rotate(Joint.LeftKnee,38+19*hit);
                Rotate(Joint.RightKnee,23+16*hit);
                Rotate(Joint.LeftFoot,-13);
                Rotate(Joint.RightFoot,-22);
            }
            else
            {
                float hop=Gesture(u,.20f,.39f,.41f,.55f);
                float coil=Gesture(u,0,.12f,.15f,.33f);
                float low=coil+hit;
                bones[0].localPosition=rests[0]+new Vector3(0,-.025f-.105f*low+.132f*hop,0);
                Rotate(Joint.Chest,9+24*low-12*hop);Rotate(Joint.Head,-5-12*low);
                Rotate(Joint.LeftLeg,-20-42*low-36*hop,0,-7);Rotate(Joint.LeftKnee,33+62*low+46*hop);
                Rotate(Joint.RightLeg,-10-30*low+11*hop,0,5);Rotate(Joint.RightKnee,19+64*low+14*hop);
                Rotate(Joint.LeftFoot,-19+27*hop);Rotate(Joint.RightFoot,-19+12*hop);
                Rotate(Joint.RightArm,-24-108*swing,0,19+40*hop);
                Rotate(Joint.LeftArm,-26-104*swing,0,-19-39*hop);
                Rotate(Joint.LeftElbow,-41-18*coil);Rotate(Joint.RightElbow,-46-13*coil);
                Plant(new(-.12f,Sole+hop*.094f,.054f,0,-9),new(.12f,Sole+hop*.101f,-.074f,0,8));
            }
            if(draw==88)
            {
                Plant(new(-.121f,Sole,.103f,0,-5),new(.108f,Sole,-.092f,0,19));
                if(hatchet)Builder(swing,hit);
            }
        }

        private void Clash(CharacterPose action,float phase,float age,int frame,float turn)
        {
            // Each contact has a gather, a short extension and a weight transfer.
            // Shortened and interrupted moves blend out from the displayed pose.
            bool flinch=action is CharacterPose.Flinch or CharacterPose.Pushed;
            float u=phase>=0?Mathf.Clamp01(phase):Mathf.Clamp01((frame>=0?frame+Mathf.Repeat(turn,1):age)/6f);
            if(shaman && !flinch)
            {
                StaffExchange(action,u,turn);
                return;
            }
            float gather=Gesture(u,0,.20f,.23f,.46f);
            float impact=Gesture(u,.23f,.46f,.53f,.845f);
            float recovery=Gesture(u,.54f,.72f,.75f,1);
            float hip=0,twist=0,bend=7,roll=0,root=-.026f,thrust=.01f;
            float left=-17,right=-18,lElbow=-53,rElbow=-47,lOpen=-15,rOpen=18;
            float lLeg=-22,rLeg=1,lKnee=27,rKnee=16;
            float support=-4;
            if(action==CharacterPose.Idle)
            {
                float prep=Duel.Prepare;
                float step=Mathf.Sin(turn*1.07f+6.28f*offset);
                float bounce=.5f+.5f*step;
                hip=-2-6*prep;twist=12+4*step+15*prep;
                roll=3*step-5*prep;
                bend+=2+6*bounce-3*prep;
                root-=.012f+.023f*bounce+.035f*prep;
                thrust+=.019f*step-.044f*prep;
                left-=11+9*bounce+13*prep;right+=2+20*prep;
                lElbow-=24-5*step;rElbow-=36+11*bounce;
                lOpen+=7;rOpen-=8;
            }
            else if(flinch)
            {
                float back=action==CharacterPose.Pushed?1-.54f*Ease(.33f,1,u):Gesture(u,.224f,.453f,.52f,1.08f);
                float low=Gesture(u,.423f,.72f,.78f,1.12f);
                if(action==CharacterPose.Pushed && Duel.Skidding)low+=.48f*Gesture(u,.04f,.265f,.43f,1);
                hip=-13*back;twist=-14*back;
                roll=7*back;
                root-=.057f*low;thrust-=.112f*back;
                bend-=27*back-10*low;left-=43*back;right-=50*back;lOpen-=27*back;rOpen+=25*back;
                lLeg-=17*low;rLeg-=28*low;rKnee+=47*low;
            }
            else if(action==CharacterPose.Push)
            {
                hip=6*impact-3*gather;bend+=19*impact-10*gather;
                root-=.036f*gather+.047f*impact+.023f*recovery;
                thrust+=.145f*impact-.089f*gather+.045f*recovery;
                twist=-12*gather+3*impact;
                lOpen+=18*impact;rOpen-=23*impact;
                left+=20*gather-100*impact-13*recovery;right+=24*gather-97*impact-16*recovery;
                lElbow+=46*impact-30*gather;rElbow+=41*impact-29*gather;
                lLeg-=18*gather+33*impact;lKnee+=24*gather+37*impact;rLeg+=18*impact;
            }
            else if(action==CharacterPose.Kick)
            {
                float knee=Gesture(u,.05f,.309f,.54f,.852f);
                float kick=Gesture(u,.287f,.435f,.46f,.681f);
                hip=-9*kick;bend+=8*gather-18*kick;roll-=12*kick;
                twist=21*gather-29*kick;
                root+=.024f*kick-.038f*gather-.029f*recovery;thrust+=.139f*kick-.058f*gather;
                rLeg-=62*knee+36*kick;
                rKnee+=78*knee-72*kick;
                lLeg+=13*kick;lKnee-=11*kick;support+=9*kick;
                left-=14*knee;right+=15*gather+28*kick;lOpen-=9*knee;rOpen+=29*knee;
                lElbow-=19*knee;rElbow+=31*kick;
            }
            else
            {
                float cut=Gesture(u,.139f,.38f,.403f,.696f);
                twist=32*gather-48*cut-7*recovery;roll=-6*gather+5*cut;
                hip=5*cut;root-=.045f*gather+.014f*cut;
                bend+=6*gather+8*cut;
                thrust+=.153f*cut-.043f*gather+.018f*recovery;
                left-=23*gather-7*cut;right+=26*gather-74*cut;
                lElbow-=26*gather+28*cut;rElbow-=27*gather-47*cut;
                rOpen+=6*gather-8*cut;lOpen-=5*cut;
                lLeg-=17*gather+9*cut;lKnee+=24*gather+8*cut;rLeg+=14*cut;
            }
            // A hit during another action still jars the upper body.
            // Keep the foot plant and the contact hand constrained below.
            float check=flinch ? 0 : Duel.Recoil*(1-.47f*impact);
            bend-=16*check;
            twist-=13*check;
            roll+=7*check;
            root-=.038f*check;
            thrust-=.045f*check;
            bones[0].localPosition=rests[0]+new Vector3(0,root,thrust);
            Rotate(Joint.Hip,hip,twist*.26f,roll*.31f);
            Rotate(Joint.Chest,bend,.74f*twist,roll*.69f);
            Rotate(Joint.Head,-.61f*bend-16*check,-twist*.65f+17*check,-roll*.6f-8*check);
            Rotate(Joint.LeftArm,left,0,lOpen); Rotate(Joint.RightArm,right,0,rOpen);
            Rotate(Joint.LeftElbow,lElbow);Rotate(Joint.RightElbow,rElbow);
            Rotate(Joint.LeftLeg,lLeg,0,-5); Rotate(Joint.RightLeg,rLeg,0,6);
            Rotate(Joint.LeftKnee,lKnee);Rotate(Joint.RightKnee,rKnee);
            Rotate(Joint.LeftFoot,support);Rotate(Joint.RightFoot,action==CharacterPose.Kick?16*impact:-17);
            bool singleSupport=action==CharacterPose.Kick;
            if(singleSupport)bones[0].localPosition+=Vector3.left*(.086f*Gesture(u,.02f,.32f,.54f,.87f));
            float toe=Ease(.03f,.074f,thrust);
            var rearFoot=new Step(.132f,Sole+.058f*toe,-.082f+.034f*toe,29*toe,12);
            float release=singleSupport?Gesture(u,.133f,.291f,.601f,.765f):0;
            var thigh=bones[(int)Joint.RightLeg];
            var kneeBone=bones[(int)Joint.RightKnee];
            var ankle=bones[(int)Joint.RightFoot];
            Quaternion a=thigh.localRotation,b=kneeBone.localRotation,c=ankle.localRotation;
            float stride=action==CharacterPose.Punch?Gesture(u,.027f,.307f,.58f,.987f):0;
            float lift=action==CharacterPose.Punch?Gesture(u,.03f,.16f,.18f,.30f)+.66f*Gesture(u,.675f,.795f,.806f,.96f):0;
            var leadFoot=new Step(-.121f,Sole+.036f*lift,.084f+.077f*stride,-8*lift,-11);
            if(action==CharacterPose.Pushed && Duel.Skidding)
            {
                float heel=Gesture(u,.03f,.213f,.252f,.51f);
                float catchUp=Gesture(u,.23f,.43f,.52f,.9f);
                rearFoot=new Step(.141f,Sole+.079f*heel,-.083f-.132f*heel,14*heel,9);
                leadFoot=new Step(-.134f,Sole+.067f*catchUp,.083f+.063f*heel-.04f*catchUp,-17*heel+13*catchUp,-9);
            }
            float settle=singleSupport?.023f*Gesture(u,.575f,.645f,.67f,.739f):0;
            Plant(leadFoot,rearFoot.Lift(.029f*release+settle),release>.999f);
            if(release>0 && release<=.999f)
            {
                thigh.localRotation=Quaternion.Slerp(thigh.localRotation,a,release);
                kneeBone.localRotation=Quaternion.Slerp(kneeBone.localRotation,b,release);
                ankle.localRotation=Quaternion.Slerp(ankle.localRotation,c,release);
            }
            if(!shaman && !flinch)ProtectFace(action,u,turn);
            Connect(action,u);
            if(shaman)
            {
                GripStaff(new Vector3(.157f,.427f+.034f*gather,.11f),new Vector3(.82f,.48f,-.31f),.52f);
                if(casterLook!=CasterLook.Standard)FollowStep(lLeg,rLeg);
            }
            else if(role==UnitRole.Warrior)Rotate(Joint.RightHand,-12+39*impact);
        }
    }
}
