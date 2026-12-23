using UnityEngine;

namespace PopulousRemake
{
    public sealed class PopulousCharacterView : MonoBehaviour
    {
        public Camera ViewCamera { get; set; }
        public Vector3 AimPoint => transform.position + Vector3.up * ((isShaman ? 15f : 11f) / CharacterArt.PixelsPerCell);

        internal bool StaffPoint(Vector3 source, out Vector3 tip)
        {
            tip=default;
            if (!isShaman || !rig || !ShowingRig || !figureVisible || !gameObject.activeInHierarchy ||
                (transform.position-source).sqrMagnitude>9) return false;
            tip=rig.StaffLight;
            return true;
        }

        internal void Trace(bool show) { if(rig) rig.Trace(show && ShowingRig && figureVisible); }
        internal WallStance Footing;
        internal MeleeStance Duel;
        internal Vector3 StrikeTail,StaffTail;
        internal float LastStrikeDraw;
        internal FlightPath Flight;
        internal FinalBlow Finish;
        internal Vector3 ContactPoint(CombatAction action) => ShowingRig && rig ? rig.ContactPoint(action) :
            GroundPosition+Vector3.up*.35f;
        internal GroundStride Stride;
        internal PassingStep Passing;
        internal float Flourish => ShowingRig && rig ? rig.Flourish : -1;
        internal IslandSpell CastingSpell;
        internal int InvocationTurns=10;
        internal VesselMotion Crossing;
        internal float LandingPhase=-1;
        internal int Seat;
        internal bool StrikingWall {get;set;}
        internal int WallStrokeStart {get;set;}=-1;
        internal int SetDownTurn;
        internal bool Founding;
        internal Vector3 PutDown;
        internal float PileAngle;
        internal bool PickingUp;
        private float lastStroke=-100;
        internal bool BeganStroke(float time,out Vector3 tip,out float start)
        {
            tip=default;
            start=-100;
            if(!ShowingRig || !rig || !rig.MalletHead(out tip))return false;
            start=rig.LastStroke;
            if(time-start>2 || start<lastStroke+.1f)return false;
            lastStroke=start;
            return true;
        }
        internal float WorkCycle=>ShowingRig && rig ? rig.WorkCycle : -1;
        private CharacterArt art;
        private bool isShaman;
        private UnitRole role;
        private Tribe tribe;
        private Transform billboard;
        private Transform sortingGroup;
        private TribalFigure rig;
        internal TribalFigure Sculpture=>ShowingRig ? rig : null;
        private UnitRole rigRole;
        private Tribe rigTribe;
        private bool figureVisible = true;
        private bool usingRig, cloaked, glass;
        // The final spirit is a camera-facing effect with one image and its mirror
        // for every bearing. The ordinary rig plays the fall and the body's release.
        private bool ShowingRig => usingRig && (IslandHud.Modern || !cloaked && !bloodlust && !glass);
        internal bool OnIsland => figureVisible && gameObject.activeInHierarchy;
        internal void BattleLight(float hit)
        {
            if (ShowingRig && rig) rig.BattleLight(hit,cloaked,glass,bloodlust,Finish.Fade);
        }
        private SpriteRenderer shield, recruitFlash;
        private int recruitTurn=-1;
        private float recruitAge;
        internal Vector3 GroundPosition { get; private set; }
        private SpriteRenderer figure;
        private Material ordinarySprite;
        private bool risingSpirit;
        private CharacterArt.CharacterFrame currentFrame;
        internal void DrawShamanPortrait(Vector2 feet,float pixelSize)
        {
            // The sidebar keeps its own bearing as the world camera turns. The
            // Shaman's actual facing still rotates her portrait during a chant or move.
            int heading=Mathf.RoundToInt(Mathf.Atan2(facing.x,facing.y)*4/Mathf.PI);
            int direction=(5-heading)&7;
            var sprite=art.GetFrame(true,pose,direction,0,-1,out bool mirrored,out _,tribe,drawOverride,role,sequenceIndex).Sprite;
            float w=sprite.rect.width,h=sprite.rect.height;
            var rect=new Rect(feet.x-(mirrored ? w-sprite.pivot.x : sprite.pivot.x)*pixelSize,
                feet.y-(h-sprite.pivot.y)*pixelSize,w*pixelSize,h*pixelSize);
            GUI.DrawTextureWithTexCoords(rect,sprite.texture,new Rect(mirrored ? 1 : 0,0,mirrored ? -1 : 1,1));
        }
        private AudioSource voice;
        private Vector2Int? lastOrder;
        private Vector2 facing = Vector2.down;
        private CharacterPose pose;
        private int drawOverride = -1, fixedFrame=-1;
        private int firstMotionFrame;
        private bool showingOpeningShove;
        private int sequenceIndex, castStartFrame, castFrame = -1;
        private int poseStartTurn;
        private float poseAge, phase = -1f;
        private SpriteRenderer staffArcs;
        private bool stonePrayer;
        private int prayerStart, nextPrayer, prayerSeed;
        private int lastVoicedPrayer = -1;
        internal bool PrayerVoiceDue { get; private set; }
        internal void MarkPrayerVoiced() => lastVoicedPrayer = prayerStart;

        public void Initialize(CharacterArt art, bool isShaman, Tribe tribe = Tribe.Blue)
        {
            this.art = art;
            this.isShaman = isShaman;
            role = isShaman ? UnitRole.Shaman : UnitRole.Brave;
            this.tribe = tribe;
            billboard = new GameObject("Billboard").transform;
            billboard.SetParent(transform, false);
            figure = billboard.gameObject.AddComponent<SpriteRenderer>();
            ordinarySprite=figure.sharedMaterial;
            figure.spriteSortPoint = SpriteSortPoint.Pivot;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            Refresh();
        }

        public void SetRole(UnitRole role, bool modelled = false, Tribe? paintedTribe = null)
        {
            if (paintedTribe.HasValue) tribe=paintedTribe.Value;
            isShaman = role == UnitRole.Shaman;
            this.role = role;
            bool enable = modelled && (isShaman || role is UnitRole.Brave or UnitRole.Warrior or UnitRole.Firewarrior or UnitRole.Preacher or UnitRole.Spy);
            if (enable && (!rig || rigRole!=role || rigTribe!=tribe || rig.CasterChanged))
            {
                if (rig) { rig.gameObject.SetActive(false); Destroy(rig.gameObject); }
                rig=TribalFigure.Create(transform,role,(int)tribe);
                rigRole=role;
                rigTribe=tribe;
            }
            else if (enable==usingRig) return;
            usingRig = enable;
            UpdateVisibility();
        }

        public void SetPose(Vector3 groundPosition, Vector2 facingXZ, CharacterPose state, float phase = -1f,
                            int drawOverride = -1, HutWorkAction work = HutWorkAction.None,
                            bool carryingWood = false, int castAge = -1, float turn = 0, int spriteFrame=-1,float workAge=0, bool atStone=false, int volleyAge=-1, float voyageFrame=-1, bool openingShove=false)
        {
            GroundPosition = groundPosition;
            if (recruitTurn>=0) recruitAge = turn-recruitTurn;
            transform.position = groundPosition;
            if (facingXZ.sqrMagnitude > .0001f) facing = facingXZ;
            if (drawOverride < 0 && role == UnitRole.Brave && !Duel.Guard && state is CharacterPose.Idle or CharacterPose.Walk)
            {
                if (carryingWood || work == HutWorkAction.Carry)
                    drawOverride = state == CharacterPose.Walk ? 72 : 80;
                else if (work == HutWorkAction.Chop || work == HutWorkAction.Build) drawOverride = 88;
                else if (work == HutWorkAction.Stomp) drawOverride = 96;
            }
            int tick = Mathf.FloorToInt(turn);
            bool newPose = pose != state || this.drawOverride != drawOverride || turn < poseStartTurn ||
                           openingShove != showingOpeningShove;
            if (newPose)
            {
                int priorAge = Mathf.Max(0,tick-1-poseStartTurn);
                int priorFrame = pose==CharacterPose.Walk ? (firstMotionFrame+priorAge)%4 :
                    showingOpeningShove ? (firstMotionFrame+priorAge)%6 :
                    pose==CharacterPose.Idle && this.drawOverride<0 ? (priorAge/2)%4 : sequenceIndex;
                firstMotionFrame = openingShove ? (priorFrame+1)%6 :
                    state==CharacterPose.Walk && showingOpeningShove ? (priorFrame+1)%4 : 0;
                poseStartTurn = tick;
            }
            showingOpeningShove=openingShove;
            poseAge = Mathf.Max(0, turn-poseStartTurn);
            if (openingShove)
            {
                // Only the sprite carries a walking frame into the push. The
                // articulated shove builds toward the actual release turn.
                spriteFrame=(firstMotionFrame+(int)poseAge)%6;
                if(!IslandHud.Modern || !ShowingRig) phase=(spriteFrame+Mathf.Repeat(turn,1))/6f;
            }
            else if (state==CharacterPose.Walk && drawOverride<0 && firstMotionFrame!=0)
                spriteFrame=(firstMotionFrame+(int)poseAge)%4;
            float prayerLift = 0;
            PrayerVoiceDue = false;
            if (state==CharacterPose.Pray && !isShaman && drawOverride<0)
            {
                if (newPose || stonePrayer!=atStone || nextPrayer==0 || tick<prayerStart)
                {
                    prayerStart = nextPrayer = tick;
                    lastVoicedPrayer = -1;
                    prayerSeed = Mathf.RoundToInt(groundPosition.x*512) ^ (Mathf.RoundToInt(groundPosition.z*512)<<7) ^ tick;
                    stonePrayer = atStone;
                }
                // At ordinary game speed all five active frames last one turn. Head
                // worshippers hold the bowed frame longer than followers around a Shaman.
                while (tick>=nextPrayer)
                {
                    prayerStart=nextPrayer;
                    prayerSeed=unchecked(prayerSeed*1664525+1013904223);
                    int variation=(int)((uint)prayerSeed>>16);
                    nextPrayer+=5+(atStone ? 9+(variation&15) : 5+(variation&7));
                }
                float age=turn-prayerStart;
                PrayerVoiceDue = atStone && age < 5 && lastVoicedPrayer != prayerStart;
                spriteFrame=age<5 ? 1+Mathf.FloorToInt(age) : 0;
                if (IslandHud.Modern)
                {
                    float length=Mathf.Clamp((nextPrayer-prayerStart)*.96f,9,18);
                    float t=Mathf.Clamp01(age/length);
                    prayerLift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.015f,.43f,t))*
                        (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,1,t)));
                }
                else prayerLift=PrayerElevation(spriteFrame,age-Mathf.Floor(age));
            }
            if (role==UnitRole.Brave && spriteFrame<0)
            {
                int age=Mathf.FloorToInt(workAge);
                if (drawOverride==88) spriteFrame=(age+3)&3;
                if (drawOverride==96 || drawOverride==72) spriteFrame=age&3;
            }
            if (voyageFrame>=0 && drawOverride is 408 or 424)
                spriteFrame=Mathf.FloorToInt(voyageFrame)%(drawOverride==408 ? 4 : 5);
            if (drawOverride==136) spriteFrame=Mathf.Min(11,(int)poseAge/2);
            if (drawOverride==56 && role==UnitRole.Firewarrior)
                spriteFrame=Mathf.Clamp(volleyAge>=0 ? volleyAge : (int)poseAge,0,4);
            // The original Shaman carries her prior idle or walking frame into Blast or Swarm and
            // advances one frame per turn around the twelve-frame directional sequence.
            if (castAge >= 0 && castFrame < 0) castStartFrame = sequenceIndex + 1;
            castFrame = castAge >= 0 ? castStartFrame + castAge : -1;
            pose = state;
            this.drawOverride = drawOverride;
            fixedFrame=spriteFrame;
            this.phase = phase;
            if (ShowingRig && figureVisible)
            {
                int modelFrame=spriteFrame;
                if (isShaman && state==CharacterPose.Cast)
                    modelFrame=castFrame>=0 ? castFrame%12 : phase>=0 ? Mathf.Min(11,(int)(phase*12)) : sequenceIndex%12;
                float gaitAge=state==CharacterPose.Walk ? firstMotionFrame+poseAge : poseAge;
                rig.CastingSpell=CastingSpell;
                rig.InvocationTurns=InvocationTurns;
                rig.Founding=Founding && state==CharacterPose.Cast && drawOverride<0;
                rig.StrikingWall=StrikingWall;
                rig.WallStrokeStart=WallStrokeStart;
                rig.Crossing=Crossing;
                rig.LandingPhase=LandingPhase;
                rig.Seat=Seat;
                rig.Joinery=work==HutWorkAction.Build && drawOverride==88;
                rig.Felling=!PickingUp && work==HutWorkAction.Chop && drawOverride==88;
                rig.GroundLoad=IslandHud.Modern && PickingUp && drawOverride==88;
                rig.LowerLoad=IslandHud.Modern && SetDownTurn>0 && drawOverride is 72 or 80 ?
                    Mathf.Clamp01(1-(SetDownTurn-turn)/9f):0;
                rig.PutDown=PutDown;
                rig.PileAngle=PileAngle;
                rig.Duel=Duel;
                rig.Flight=Flight;
                rig.Present(facing,pose,phase,drawOverride,turn,modelFrame,rig.Joinery?poseAge:workAge,prayerLift,voyageFrame,gaitAge);
            }
        }

        private static float PrayerElevation(int frame,float fraction)
        {
            // Original draw 64 repeats the overhead pose on frames two through four.
            float Height(int index) => index is 1 or 5 ? .40f : index is >=2 and <=4 ? 1 : 0;
            return Mathf.SmoothStep(Height(frame),Height(frame==0 || frame==5 ? 0 : frame+1),fraction);
        }

        internal void ShowFigure(bool visible)
        {
            if (figureVisible == visible) return;
            figureVisible = visible;
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            bool modelVisible=ShowingRig;
            billboard.gameObject.SetActive(figureVisible && !modelVisible);
            if (rig) rig.gameObject.SetActive(figureVisible && modelVisible);
            if (staffArcs && (!figureVisible || !modelVisible || !isShaman)) staffArcs.enabled=false;
        }

        private bool bloodlust;

        internal void SetEnchantment(SimUnit unit,int turn,Tribe viewer)
        {
            recruitTurn = unit.IsAlive && !unit.IsInsideHut && !unit.IsInvisible ? unit.ConversionFlashTurn : -1;
            bool faded=unit.IsAlive && unit.IsInvisible && unit.Tribe==viewer;
            bool rising=Finish.Rise>0 || unit.SoulStart>=0 && !unit.IsAlive && turn>=unit.SoulStart+(unit.WaterSoul ? 0 : 135);
            bool ghost=(unit.IsGhost && unit.Tribe==viewer) || rising;
            if (faded!=cloaked || ghost!=glass || rising!=risingSpirit || unit.IsBloodlusted!=bloodlust)
            {
                if (rising!=risingSpirit) figure.sharedMaterial=rising ? art.SpiritMaterial() : ordinarySprite;
                risingSpirit=rising;
                cloaked=faded; glass=ghost; bloodlust=unit.IsBloodlusted;
                // Native local ghosts add DF_GLASS (16384) to the normal figure draw flags.
                figure.color=new Color(1,bloodlust ? .49f : 1f,bloodlust ? .45f : 1f,cloaked ? .16f : glass && !risingSpirit ? .52f : 1f);
                UpdateVisibility();
            }
            bool shielding = unit.IsAlive && unit.IsShielded && !unit.IsInsideHut && !unit.IsInvisible;
            if (!shielding || IslandHud.Modern)
            {
                if (shield) shield.enabled=false;
                return;
            }
            if (!shield)
            {
                shield = new GameObject("Magical shield").AddComponent<SpriteRenderer>();
                shield.transform.SetParent(transform,false);
            }
            shield.enabled=true;
            shield.sprite=art.ShieldFrames[(int)unit.Tribe,turn%15];
            if (ViewCamera)
            {
                var cam=ViewCamera.transform;
                shield.transform.SetPositionAndRotation(transform.position+Vector3.up*.1f-cam.forward*.04f,cam.rotation);
            }
        }

        public void PlaySelectionVoice()
        {
            var clip=art.SelectionVoice(role);
            if (clip) voice.PlayOneShot(clip, isShaman ? 1f : .5f);
        }
        internal void AcknowledgeMove(Vector2Int cell)
        {
            if (lastOrder == cell) return;
            lastOrder = cell;
            if (voice.isPlaying) return;
            AudioClip clip = art.MoveVoice(role);
            if (clip != null) voice.PlayOneShot(clip);
        }
        internal void PlayShamanOrderVoice()
        {
            var clip = art.MoveVoice(UnitRole.Shaman);
            if (clip) voice.PlayOneShot(clip, 1.1f);
        }

        public void PlayCastVoice()
        {
            if (isShaman) voice.PlayOneShot(art.BridgeVoice(), .56f);
        }

        internal void PlayBridgeGround() => voice.PlayOneShot(art.BridgeGroundSound(), .41f);

        private void LateUpdate()
        {
            Refresh();
            if (IslandHud.Modern || recruitTurn<0 || recruitAge<0 || recruitAge>=CharacterArt.RecruitFlashTicks || !figureVisible || !ViewCamera)
            {
                if (recruitFlash) recruitFlash.enabled=false;
                return;
            }
            if (!recruitFlash)
            {
                recruitFlash=new GameObject("Recruitment flare").AddComponent<SpriteRenderer>();
                recruitFlash.transform.SetParent(transform,false);
            }
            var cam=ViewCamera.transform;
            float age=recruitAge/CharacterArt.RecruitFlashTicks;
            var centre=GroundPosition+Vector3.up*(.39f+.32f*age)-cam.forward*.28f;
            recruitFlash.transform.SetPositionAndRotation(centre,cam.rotation);
            recruitFlash.sprite=art.RecruitFlash[(int)(age*art.RecruitFlash.Length)];
            recruitFlash.enabled=true;
        }

        private void Refresh()
        {
            // The 3D Shaman also follows the directional drawing clock. Entering a cast carries the prior frame.
            bool modelledShaman=figureVisible && isShaman && ShowingRig;
            if (art == null || !billboard.gameObject.activeSelf && !modelledShaman) return;
            if (!ViewCamera) ViewCamera = Camera.main;
            if (!ViewCamera) return;
            var cam = ViewCamera.transform;
            billboard.rotation = cam.rotation;
            // Pull the painted ground shadow just above the height mesh.
            billboard.position = BillboardPosition(cam.forward);
            var forward = new Vector2(cam.forward.x, cam.forward.z).normalized;
            var right = new Vector2(forward.y, -forward.x);
            float angle = Mathf.Atan2(Vector2.Dot(facing, right), -Vector2.Dot(facing, forward));
            int direction = Mathf.RoundToInt(angle * 4f / Mathf.PI) & 7;
            currentFrame = art.GetFrame(isShaman, pose, direction, poseAge / IslandSimulation.TicksPerSecond, phase,
                out bool mirror, out sequenceIndex, tribe, drawOverride, role, fixedFrame>=0 ? fixedFrame : castFrame);
            figure.sprite = currentFrame.Sprite;
            figure.flipX = mirror;
            bool arcing=!IslandHud.Modern && modelledShaman && pose==CharacterPose.Cast && currentFrame.CastArcs;
            if (arcing)
            {
                if (!staffArcs)
                {
                    var layer=new GameObject("Staff lightning").transform;
                    layer.SetParent(transform,false);
                    staffArcs=layer.gameObject.AddComponent<SpriteRenderer>();
                    staffArcs.spriteSortPoint=SpriteSortPoint.Pivot;
                }
                staffArcs.transform.SetPositionAndRotation(billboard.position-cam.forward*.12f,cam.rotation);
                staffArcs.sprite=currentFrame.CastArcs;staffArcs.flipX=mirror;
            }
            if (staffArcs) staffArcs.enabled=arcing;
        }

        internal Vector3 BillboardPosition(Vector3 cameraForward) =>
            GroundPosition + (Vector3.up * 1.75f - cameraForward * 1.5f) / CharacterArt.PixelsPerCell;

        internal Vector3 SpritePivot => ShowingRig ? GroundPosition : sortingGroup != null ? sortingGroup.position : billboard.position;

        internal void SetSortingGroup(Transform group, Transform island, int slot)
        {
            if (group != sortingGroup)
            {
                sortingGroup = group;
                transform.SetParent(group != null ? group : island, true);
                figure.sortingOrder = group != null ? -slot : 0;
            }
            else if (group == null) return;
            // Moving the group's sorting pivot must not move the actors it contains.
            transform.position = GroundPosition;
        }

        internal bool HitsBody(Ray ray)
        {
            if (ShowingRig) return figureVisible && rig.HitsBody(ray);
            if (!figureVisible || currentFrame==null) return false;
            // HitTest has already accepted the padded bounds. Intersect the actual
            // displayed quad to resolve overlaps, including when the camera orbits.
            var plane = new Plane(billboard.forward, billboard.position);
            if (!plane.Raycast(ray, out float distance)) return false;
            Vector2 local = billboard.InverseTransformPoint(ray.GetPoint(distance));
            if (figure.flipX) local.x = -local.x;
            Vector2 texel = local * CharacterArt.PixelsPerCell + currentFrame.Sprite.pivot;
            return currentFrame.ContainsBody(Mathf.FloorToInt(texel.x), Mathf.FloorToInt(texel.y));
        }

        public bool HitTest(Camera camera, Vector2 screenPoint, float paddingPixels = 4f)
        {
            if (ShowingRig && (!figureVisible || !rig.NearPointer(camera,screenPoint,paddingPixels)))return false;
            if (!TryGetScreenBounds(camera, out var bounds)) return false;
            return screenPoint.x >= bounds.xMin - paddingPixels && screenPoint.x <= bounds.xMax + paddingPixels &&
                screenPoint.y >= bounds.yMin - paddingPixels && screenPoint.y <= bounds.yMax + paddingPixels;
        }

        internal bool TryGetScreenBounds(Camera camera, out Rect screenBounds)
        {
            screenBounds = default;
            if (ShowingRig) return figureVisible && rig.TryGetScreenBounds(camera, out screenBounds);
            if (!figure || !figure.gameObject.activeInHierarchy || !figure.sprite || !camera) return false;
            var bounds = figure.sprite.bounds;
            Vector3 lo = bounds.min, hi = bounds.max;
            if (figure.flipX) { float left = -hi.x; hi.x = -lo.x; lo.x = left; }
            var leftBottom = camera.WorldToScreenPoint(billboard.TransformPoint(lo));
            var rightTop = camera.WorldToScreenPoint(billboard.TransformPoint(hi));
            if (leftBottom.z <= 0 || rightTop.z <= 0) return false;
            screenBounds = Rect.MinMaxRect(leftBottom.x, leftBottom.y, rightTop.x, rightTop.y);
            return true;
        }
    }
}
